namespace Bit.Belemetry;

/// <summary>
/// Settings of the Azure Monitor (Application Insights) exporter, which posts to the ingestion endpoint
/// (<c>/v2.1/track</c>) directly, so page views, requests, dependencies, exceptions and custom events land in their
/// usual Application Insights tables without a collector in between.
/// </summary>
public sealed class BelemetryAzureMonitorExporterOptions
{
    /// <summary>
    /// The Application Insights connection string
    /// (<c>InstrumentationKey=...;IngestionEndpoint=https://...;LiveEndpoint=https://...</c>).
    /// Defaults to <c>APPLICATIONINSIGHTS_CONNECTION_STRING</c> when set (outside the browser).
    /// </summary>
    public string? ConnectionString { get; set; }

    /// <summary>
    /// Supplies a Microsoft Entra ID access token (scope <c>https://monitor.azure.com//.default</c>) sent as
    /// <c>Authorization: Bearer</c>, for resources with local authentication disabled. Belemetry takes no
    /// dependency on Azure.Identity: pass e.g. <c>ct =&gt; credential.GetTokenAsync(...)</c>.
    /// </summary>
    /// <remarks>An exporter with a token provider is never handed to the browser script.</remarks>
    public Func<CancellationToken, ValueTask<string?>>? AccessTokenProvider { get; set; }

    /// <summary>
    /// Whether to send <c>ai.location.ip = 0.0.0.0</c> so the ingestion service does not derive the user's location
    /// from the client IP address. Defaults to <see langword="true"/>.
    /// </summary>
    public bool MaskIp { get; set; } = true;

    /// <summary>The request-body compression. Defaults to none.</summary>
    public BelemetryCompression Compression { get; set; } = BelemetryCompression.None;

    /// <summary>The maximum time one export request may take. Defaults to 30 seconds.</summary>
    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Whether to stream Live Metrics (requests, dependencies, exceptions, CPU and memory, plus the sample telemetry
    /// and custom charts configured in the portal, once per second while someone watches the Live Metrics blade). Not
    /// available in the browser. Defaults to <see langword="false"/>.
    /// </summary>
    public bool EnableLiveMetrics { get; set; }

    /// <summary>Whether the browser script exports to Application Insights too (with <see cref="BelemetryBrowserTransport.Direct"/>). Defaults to <see langword="true"/>.</summary>
    public bool IncludeInBrowser { get; set; } = true;

    /// <summary>The signals sent to Application Insights. Defaults to all three.</summary>
    public BelemetrySignals Signals { get; set; } = BelemetrySignals.All;

    /// <summary>
    /// How often this exporter sends metrics, when it should send them less often than they are collected
    /// (<see cref="BelemetryMetricsOptions.ExportInterval"/>). Application Insights stores every metric point it receives
    /// as a row of <c>customMetrics</c> and bills by the data it ingests, so sending every 5 minutes instead of every
    /// minute stores as few as a fifth of the rows, while an OTLP exporter to a dashboard stays at the collection's
    /// interval. The collections in between are merged, one point per series (a metric and an attribute set): the sums,
    /// histogram counts and sums add up, the smallest and largest measurement are those of the whole interval, and a
    /// gauge keeps its newest value (the values in between are not sent) - so the counts and sums stay complete. A flush
    /// sends what is merged so far; a process ended without one (killed, or crashed) loses what is pending, up to this
    /// interval of metrics.
    /// <see langword="null"/> (the default), or an interval no longer than
    /// <see cref="BelemetryMetricsOptions.ExportInterval"/>, sends every collection.
    /// </summary>
    public TimeSpan? MetricsExportInterval { get; set; }

    /// <summary>
    /// The least severe log level this exporter receives from the .NET pipeline (its own logs and the records the
    /// browser relays); plain log records below it are left out of this exporter's batches only. Events - page views,
    /// interactions, web vitals, custom events, exceptions - are not logs to a log level and always pass, as do spans
    /// and metrics. <see langword="null"/> (the default) sends every collected record. Use it when Application Insights
    /// should get warnings and errors only while an OTLP backend gets everything, as a per-provider logging level would
    /// with two logging providers.
    /// </summary>
    public Microsoft.Extensions.Logging.LogLevel? MinimumLogLevel { get; set; }
}
