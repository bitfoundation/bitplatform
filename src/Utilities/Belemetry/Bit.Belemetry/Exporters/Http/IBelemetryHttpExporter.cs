namespace Bit.Belemetry;

/// <summary>An exporter that ships batches as HTTP requests through the shared <see cref="BelemetryHttpSender"/>.</summary>
internal interface IBelemetryHttpExporter
{
    /// <summary>The name stored requests refer to, so a replay finds the exporter's current headers.</summary>
    string Name { get; }

    /// <summary>Serializes a batch into one request per signal it sends.</summary>
    IEnumerable<BelemetryHttpRequest> CreateRequests(BelemetryBatch batch);

    /// <summary>
    /// The items the requests of <see cref="CreateRequests"/> would carry for <paramref name="batch"/> (the sum of their
    /// <see cref="BelemetryHttpRequest.Count"/>), without serializing it: the self-telemetry of a batch withdrawn before.
    /// </summary>
    int CountItems(BelemetryBatch batch);

    /// <summary>
    /// Whether this exporter, as configured now, posts to <paramref name="url"/>: a stored request for another address
    /// is dropped rather than sent there with the current headers.
    /// </summary>
    bool PostsTo(string url);

    /// <summary>The headers every request carries; applied at send time, never persisted.</summary>
    IReadOnlyDictionary<string, string> Headers { get; }

    /// <summary>Last-minute changes to the message, e.g. a bearer token.</summary>
    ValueTask PrepareAsync(HttpRequestMessage message, CancellationToken cancellationToken);

    /// <summary>
    /// The items of a partial-success response worth retrying, as a new request; null when none are.
    /// <paramref name="rejected"/> is how many items the response refused for good (dropped, not retried).
    /// </summary>
    BelemetryHttpRequest? GetRetryForPartialSuccess(BelemetryHttpRequest request, int statusCode, string? responseBody, out int rejected);

    /// <summary>Whether an HTTP error status is transient for this backend (retried, then persisted) rather than final (dropped).</summary>
    bool IsRetryable(int statusCode);

    /// <summary>
    /// What a successful response says the backend nevertheless rejected (an OTLP <c>partial_success</c>), for the
    /// diagnostics, with the number of items it rejected; null (and 0) when nothing was. <paramref name="body"/> is the
    /// bare message (a gRPC frame is removed).
    /// </summary>
    string? DescribePartialSuccess(string? mediaType, ReadOnlySpan<byte> body, out long rejected);

    /// <summary>The maximum time one request may take.</summary>
    TimeSpan Timeout { get; }

    /// <summary>The least severe log record this exporter receives; null sends every record.</summary>
    BelemetrySeverity? MinimumSeverity { get; }

    /// <summary>
    /// How often this exporter sends metrics, when it sends any and was given an interval of its own (an
    /// exporter's <c>MetricsExportInterval</c>); null sends them at every collection.
    /// </summary>
    TimeSpan? MetricsExportInterval { get; }
}
