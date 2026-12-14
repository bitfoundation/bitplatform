namespace Bit.Belemetry;

/// <summary>Exports over OTLP: HTTP with protobuf or JSON payloads, or gRPC.</summary>
/// <param name="ratioAttribute">
/// Whether a record may get <see cref="BelemetryOtlpSampling.RatioAttribute"/>: false when privacy blocks that key, as
/// the serializers add it after privacy ran. A span's tracestate threshold is no attribute and is written either way.
/// </param>
internal sealed class BelemetryOtlpExporter(BelemetryOtlpExporterOptions options, BelemetryMetricTemporality temporality, string name, bool ratioAttribute = true) : IBelemetryHttpExporter
{
    /// <summary>The content type of a gRPC request; the sender frames and sends it over HTTP/2.</summary>
    internal const string GrpcContentType = "application/grpc";

    private const string TracesPath = "v1/traces";
    private const string LogsPath = "v1/logs";
    private const string MetricsPath = "v1/metrics";
    private const string TracesMethod = "opentelemetry.proto.collector.trace.v1.TraceService/Export";
    private const string LogsMethod = "opentelemetry.proto.collector.logs.v1.LogsService/Export";
    private const string MetricsMethod = "opentelemetry.proto.collector.metrics.v1.MetricsService/Export";

    public string Name { get; } = name;

    public TimeSpan Timeout => options.Timeout;

    internal BelemetryOtlpExporterOptions Options => options;

    public IReadOnlyDictionary<string, string> Headers => options.Headers;

    public BelemetrySeverity? MinimumSeverity { get; } = BelemetryLogger.ToMinimumSeverity(options.MinimumLogLevel);

    public TimeSpan? MetricsExportInterval => options.Signals.HasFlag(BelemetrySignals.Metrics) ? options.MetricsExportInterval : null;

    public IEnumerable<BelemetryHttpRequest> CreateRequests(BelemetryBatch batch)
    {
        var protocol = options.Protocol;
        var json = protocol == BelemetryOtlpProtocol.HttpJson;
        var contentType = protocol == BelemetryOtlpProtocol.Grpc ? GrpcContentType : json ? "application/json" : "application/x-protobuf";

        if (batch.Spans.Count > 0 && options.Signals.HasFlag(BelemetrySignals.Traces))
        {
            yield return Create(Resolve(options.TracesEndpoint, options.Endpoint, protocol, BelemetrySignals.Traces), contentType,
                json ? BelemetryOtlpJsonSerializer.SerializeTraces(batch, ratioAttribute) : BelemetryOtlpProtobufSerializer.SerializeTraces(batch, ratioAttribute), batch.Spans.Count);
        }

        if (batch.Logs.Count > 0 && options.Signals.HasFlag(BelemetrySignals.Logs))
        {
            yield return Create(Resolve(options.LogsEndpoint, options.Endpoint, protocol, BelemetrySignals.Logs), contentType,
                json ? BelemetryOtlpJsonSerializer.SerializeLogs(batch, ratioAttribute) : BelemetryOtlpProtobufSerializer.SerializeLogs(batch, ratioAttribute), batch.Logs.Count);
        }

        // A delta export leaves out the points with nothing new in the interval: with none left, there is nothing to send.
        if (options.Signals.HasFlag(BelemetrySignals.Metrics) && BelemetryOtlpMetricPoints.Count(batch.Metrics, temporality) is var points and > 0)
        {
            yield return Create(Resolve(options.MetricsEndpoint, options.Endpoint, protocol, BelemetrySignals.Metrics), contentType,
                json ? BelemetryOtlpJsonSerializer.SerializeMetrics(batch, temporality) : BelemetryOtlpProtobufSerializer.SerializeMetrics(batch, temporality),
                points);
        }
    }

    public int CountItems(BelemetryBatch batch) =>
        (options.Signals.HasFlag(BelemetrySignals.Traces) ? batch.Spans.Count : 0)
        + (options.Signals.HasFlag(BelemetrySignals.Logs) ? batch.Logs.Count : 0)
        + (options.Signals.HasFlag(BelemetrySignals.Metrics) ? BelemetryOtlpMetricPoints.Count(batch.Metrics, temporality) : 0);

    public bool PostsTo(string url) =>
        (options.Signals.HasFlag(BelemetrySignals.Traces) && url == Resolve(options.TracesEndpoint, options.Endpoint, options.Protocol, BelemetrySignals.Traces))
        || (options.Signals.HasFlag(BelemetrySignals.Logs) && url == Resolve(options.LogsEndpoint, options.Endpoint, options.Protocol, BelemetrySignals.Logs))
        || (options.Signals.HasFlag(BelemetrySignals.Metrics) && url == Resolve(options.MetricsEndpoint, options.Endpoint, options.Protocol, BelemetrySignals.Metrics));

    public ValueTask PrepareAsync(HttpRequestMessage message, CancellationToken cancellationToken) => ValueTask.CompletedTask;

    public bool IsRetryable(int statusCode) => BelemetryHttpSender.IsOtlpRetryable(statusCode);

    public string? DescribePartialSuccess(string? mediaType, ReadOnlySpan<byte> body, out long rejected)
    {
        rejected = 0;
        return body.IsEmpty ? null : BelemetryOtlpPartialSuccess.Describe(body, json: mediaType?.Contains("json", StringComparison.OrdinalIgnoreCase) is true, out rejected);
    }

    public BelemetryHttpRequest? GetRetryForPartialSuccess(BelemetryHttpRequest request, int statusCode, string? responseBody, out int rejected)
    {
        // OTLP partial success means the server already decided which items it rejected and why; the spec says
        // the client must not retry them. DescribePartialSuccess reports them.
        rejected = 0;
        return null;
    }

    private BelemetryHttpRequest Create(string url, string contentType, byte[] body, int count)
    {
        return new BelemetryHttpRequest
        {
            Exporter = Name,
            Url = url,
            ContentType = contentType,
            ContentEncoding = options.Compression == BelemetryCompression.Gzip ? "gzip" : null,
            Body = body,
            Count = count,
        };
    }

    /// <summary>
    /// The URL of one signal. Over HTTP a signal-specific endpoint is used as-is and otherwise the signal path is
    /// appended to the base endpoint, as <c>OTEL_EXPORTER_OTLP_ENDPOINT</c> is defined to behave. Over gRPC both are
    /// base addresses that the service method is appended to.
    /// </summary>
    internal static string Resolve(Uri? signalEndpoint, Uri? baseEndpoint, BelemetryOtlpProtocol protocol, BelemetrySignals signal)
    {
        var grpc = protocol == BelemetryOtlpProtocol.Grpc;
        var path = signal switch
        {
            BelemetrySignals.Traces => grpc ? TracesMethod : TracesPath,
            BelemetrySignals.Logs => grpc ? LogsMethod : LogsPath,
            _ => grpc ? MetricsMethod : MetricsPath,
        };

        if (signalEndpoint is not null && grpc is false) return signalEndpoint.ToString();

        var root = (signalEndpoint ?? baseEndpoint ?? DefaultEndpoint(protocol)).ToString();
        return root.EndsWith('/') ? root + path : root + "/" + path;
    }

    /// <summary>The OTLP default ports: 4318 for HTTP, 4317 for gRPC.</summary>
    internal static Uri DefaultEndpoint(BelemetryOtlpProtocol protocol) =>
        protocol == BelemetryOtlpProtocol.Grpc ? new Uri("http://localhost:4317") : new Uri("http://localhost:4318");
}
