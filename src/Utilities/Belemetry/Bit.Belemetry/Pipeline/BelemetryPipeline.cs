using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Bit.Belemetry;

/// <summary>
/// The .NET side of Belemetry: gates records on consent, applies privacy rules and processors, queues them, and
/// exports them on a timer. Hosts the collectors when <see cref="BelemetrySettings.CollectDotnet"/> is on, and is
/// also the export engine for browser records relayed to .NET.
/// </summary>
/// <remarks>
/// Everything runs on async loops - never on a dedicated thread - because browser WebAssembly has exactly one.
/// </remarks>
internal sealed class BelemetryPipeline : IAsyncDisposable
{
    private readonly object _lock = new();
    private readonly LinkedList<Entry> _queue = new();
    private readonly List<Entry> _pending = [];
    private readonly SemaphoreSlim _exportLock = new(1, 1);
    private readonly SemaphoreSlim _signal = new(0, 1);
    private readonly CancellationTokenSource _stopping = new();
    private readonly IServiceProvider _services;
    private readonly BelemetryConsentState _consent;
    private readonly BelemetryPrivacy _privacy;
    private readonly BelemetryErrorLimiter? _errors;
    private readonly System.Collections.Concurrent.ConcurrentDictionary<IBelemetryProcessor, byte> _failedProcessors = new(ReferenceEqualityComparer.Instance);

    // The exceptions logged while a span was current, by its span id, until the span ends (PrepareExceptionEvents). A
    // span that never reaches the pipeline (not recorded, filtered) leaves its entry behind, so the map is bounded.
    private const int MaxLoggedSpans = 256;
    private const int MaxLoggedPerSpan = 16;
    private readonly Dictionary<string, List<BelemetryLoggedException>> _loggedExceptions = new(StringComparer.Ordinal);

    private readonly object _exportersLock = new();
    private BelemetryExporterSet? _exporters;
    private BelemetryActivityCollector? _activities;
    private BelemetryMeterCollector? _meters;
    private BelemetryAspNetCoreRequests? _requests;
    private ILogger? _diagnostics;
    private Task? _loop;
    private int _started;
    private int _disposed;
    private int _queuedSpans;
    private int _queuedLogs;
    private int _exitHolds;
    private Task _storeCleared = Task.CompletedTask;

    public BelemetryPipeline(BelemetrySettings settings, BelemetryConsentState consent, IServiceProvider services)
    {
        Settings = settings;
        _consent = consent;
        _services = services;
        _privacy = new BelemetryPrivacy(settings.Options.Privacy);

        // One user's app floods only its own queue and backend quota; a server's errors are every user's, and a cap
        // there would hide real failures under load.
        _errors = settings.IsServer ? null : new BelemetryErrorLimiter(settings.Options.Errors);
        _consent.Changed += OnConsentChanged;
        Diagnostics = new BelemetryDiagnosticHub(settings, consent, services);
        UnhandledExceptions = new BelemetryUnhandledExceptions(this);
    }

    public BelemetrySettings Settings { get; }

    /// <summary>The diagnostic timelines (<see cref="BelemetryOptions.Diagnostics"/>), fed by every record this pipeline accepts.</summary>
    public BelemetryDiagnosticHub Diagnostics { get; }

    /// <summary>Whether the collectors are running.</summary>
    public bool IsCollecting => _started == 1 && Settings.CollectDotnet && Settings.HasExporters;

    internal BelemetryExporterSet Exporters
    {
        get
        {
            if (Volatile.Read(ref _exporters) is { } exporters) return exporters;

            // Built once, though the export loop and an app's first flush may ask for it together: it keeps the metrics
            // an exporter has pending for a later send, which a second set would lose.
            lock (_exportersLock)
            {
                return _exporters ??= new BelemetryExporterSet(Settings, _services, this);
            }
        }
    }

    /// <summary>The user's revokes: a batch built before a revoke of one of its features goes no further.</summary>
    internal BelemetryRevocations Revocations { get; } = new();

    /// <summary>
    /// Completes once the store is cleared after the last revoke. Set before the revoke is counted, so a resend pass
    /// whose mark counts a revoke waits for its clearing rather than loading the requests it is about to remove.
    /// </summary>
    internal Task StoreCleared => Volatile.Read(ref _storeCleared);

    /// <summary>
    /// Records the exceptions nothing caught: from the process-wide events once <see cref="Start"/> subscribed it
    /// (<see cref="BelemetryErrorOptions.CaptureUnhandledExceptions"/>), and from the app (<see cref="Belemetry.TrackBitBelemetryUnhandledException"/>).
    /// </summary>
    internal BelemetryUnhandledExceptions UnhandledExceptions { get; }

    /// <summary>Belemetry's own health metrics (the <c>Bit.Belemetry</c> meter).</summary>
    internal BelemetrySelfTelemetry Self { get; } = new();

    /// <summary>
    /// Raised for every record accepted into the queue (Live Metrics). Off a server it is raised under the queue's lock: a
    /// revoke takes the exceptions and the user ids off the records still queued under that lock, so a handler reads the
    /// record before any revoke changes it, and a consent mark it takes counts every revoke the record missed. A handler
    /// is quick, and never enqueues. A server's consent is its operator's - nothing changes a queued record there - so it
    /// is raised outside the lock.
    /// </summary>
    internal event Action<object>? RecordAccepted;

    /// <summary>Starts the collectors and the export loop. Idempotent.</summary>
    public void Start()
    {
        if (Interlocked.Exchange(ref _started, 1) == 1) return;
        if (Settings.Options.Enabled is false) return;

        // Diagnostics work without any exporter: the timeline is local until a capture is exported on purpose.
        Diagnostics.Start();

        // Before the exporters are checked: the diagnostic timeline alone wants the unhandled exceptions too.
        if (BelemetryUnhandledExceptions.AppliesTo(Settings, Diagnostics.Enabled)) UnhandledExceptions.Subscribe();
        if (Settings.HasExporters is false) return;

        if (Settings.CollectDotnet)
        {
            if ((Settings.ConfiguredFeatures & BelemetryFeatures.Traces) != 0) _activities = new BelemetryActivityCollector(Settings, this);
            // No Sentry exporter sends a metric: with nothing else, every interval's collection would be thrown away.
            if ((Settings.ConfiguredFeatures & BelemetryFeatures.Metrics) != 0 && Settings.ExportsSentryOnly is false) _meters = new BelemetryMeterCollector(Settings);

            if (_activities is not null && Settings.IsServer && CanRecord(BelemetryFeatures.Traces))
            {
                // Without these the Microsoft.AspNetCore request spans would carry no method, route or status.
                BelemetryAspNetCoreRequests.EnableNativeTags();
                _requests = new BelemetryAspNetCoreRequests();
            }
        }

        // The loop outlives whoever started it - the first resolution of the logger factory, which can happen on a
        // MAUI/WPF/WinForms UI thread or inside a request. Started as is, every await in it would resume on that
        // thread's SynchronizationContext (serialization, gzip and file I/O on the UI thread) and carry its ambient
        // state for good (Activity.Current, AsyncLocal values). With the flow suppressed it carries none of that state.
        // SuppressFlow throws when the flow is suppressed already - and then nothing is captured anyway.
        if (ExecutionContext.IsFlowSuppressed())
        {
            _loop = StartLoop();
        }
        else
        {
            using (ExecutionContext.SuppressFlow())
            {
                _loop = StartLoop();
            }
        }
    }

    /// <summary>
    /// Task.Run gives the loop a thread-pool thread, off any UI thread. Not in the browser: with WasmEnableThreads that
    /// is a worker thread, where JS interop - the request store hands undelivered requests to the script - is not
    /// allowed. Started in place, it stays on the thread that started it, the one there is without threads.
    /// </summary>
    private Task StartLoop() => OperatingSystem.IsBrowser() ? RunAsync(_stopping.Token) : Task.Run(() => RunAsync(_stopping.Token));

    /// <summary>
    /// Whether a record of <paramref name="feature"/> may be produced now. With <paramref name="allowPending"/>, records
    /// of features the user has not decided on yet count as producible (they are held until the decision).
    /// </summary>
    public bool CanRecord(BelemetryFeatures feature, bool allowPending = false)
    {
        if ((Settings.ConfiguredFeatures & feature) == 0) return false;

        // The server pipeline serves every user at once, so it answers to operator configuration, not user consent.
        if (Settings.IsServer) return (Settings.Options.Server.Features & feature) != 0;

        if (_consent.IsGranted(feature)) return true;
        return allowPending && _consent.IsDecided is false;
    }

    /// <summary>
    /// Whether a log message must not render the value of <paramref name="key"/>: a blocked or redacted attribute, or a
    /// user id the record will not carry because the user has not granted <see cref="BelemetryFeatures.UserTracking"/>.
    /// </summary>
    internal bool HidesValue(string key) =>
        _privacy.HidesValue(key) || (Settings.IsServer is false && _consent.IsGranted(BelemetryFeatures.UserTracking) is false && IsUserId(key));

    /// <summary>Whether <paramref name="key"/> is one of the user ids, which only <see cref="BelemetryFeatures.UserTracking"/> lets a record carry.</summary>
    internal static bool IsUserId(string key) => key is BelemetrySemanticConventions.EndUserPseudoId or BelemetrySemanticConventions.UserId;

    /// <summary>
    /// The features the browser script is told a request's records belong to (<see cref="BelemetryHttpRequest.Features"/>):
    /// <see cref="BelemetryFeatures.UserTracking"/> only while it is granted, as the records carry no user id otherwise,
    /// and the script would give up every request of a page that never granted it.
    /// </summary>
    internal BelemetryFeatures BrowserFeatures(BelemetryFeatures features) =>
        _consent.IsGranted(BelemetryFeatures.UserTracking) ? features : features & ~BelemetryFeatures.UserTracking;

    /// <param name="span">The span.</param>
    /// <param name="resource">Its resource; the .NET side's when null.</param>
    /// <param name="relayed">Relayed by the browser script, which applied the user's consent and the error limits already.</param>
    public void Enqueue(BelemetrySpan span, BelemetryResource? resource = null, bool relayed = false)
    {
        var export = Settings.HasExporters && (relayed || CanRecord(span.Feature, allowPending: true));
        var diagnose = relayed is false && Diagnostics.Enabled && Diagnostics.CanRecordFor(span.Feature);
        if (export is false && diagnose is false) return;

        _privacy.Apply(span);
        BelemetryValueLimit.Apply(span, Settings.Options.MaxValueLength);
        var userIds = Settings.IsServer is false && Enrich(span, relayed);

        foreach (var processor in Settings.Options.Processors)
        {
            try
            {
                if (processor.OnSpan(span) is false)
                {
                    Self.Dropped("filtered", span: true);
                    return;
                }
            }
            catch (Exception ex)
            {
                // A faulty processor is skipped for this record rather than breaking the pipeline.
                ReportProcessorFailure(processor, ex);
            }
        }

        if (export)
        {
            if (relayed is false) PrepareExceptionEvents(span);

            // The page applied its consent and the error limits to a relayed span, but the configuration still decides,
            // as in Relay: a page can be anything that speaks the interop protocol.
            else if ((Settings.ConfiguredFeatures & BelemetryFeatures.Errors) == 0) RemoveExceptionEvents(span);

            // Sentry alone sends only the exceptions recorded on a span: one without any goes nowhere.
            if (Settings.ExportsSentryOnly is false || HasExceptionEvents(span)) Add(new Entry(span, resource ?? Settings.Resource, span.Feature, PreConsented: relayed, userIds));
        }
        if (diagnose) Diagnostics.OnSpan(span, relayed);
    }

    /// <summary>
    /// Applies to the exceptions recorded on a span (<see cref="BelemetrySpanEvent.IsException"/>) what applies to every
    /// error record: without <see cref="BelemetryFeatures.Errors"/> they are taken off the span, as their type, message
    /// and stack are what that feature covers; and, for an exporter that sends them as items of their own, one logged
    /// under the span already is not sent again (<see cref="BelemetrySpanEvent.LoggedAs"/>) and the error limits apply
    /// to the rest (<see cref="BelemetrySpanEvent.Limited"/>). Not for a relayed span: the page applied both.
    /// </summary>
    private void PrepareExceptionEvents(BelemetrySpan span)
    {
        var logged = TakeLoggedExceptions(span.SpanId);
        if (HasExceptionEvents(span) is false) return;

        if (CanRecord(BelemetryFeatures.Errors, allowPending: true) is false)
        {
            RemoveExceptionEvents(span);
            return;
        }

        foreach (var spanEvent in span.Events)
        {
            // A stack trace alone is Errors data, but no error record of its own: neither matched nor limited.
            if (spanEvent.IsException is false || spanEvent.Attributes.HasException is false) continue;

            var index = logged?.FindIndex(l => l.Matches(spanEvent.Attributes)) ?? -1;
            if (index >= 0)
            {
                // The log record took its place under the error limits already - even one dropped since, which then
                // stands for nothing (IsDropped) and leaves the exception to the span.
                spanEvent.LoggedAs = logged![index];
                logged.RemoveAt(index);
            }
            else if (_errors?.ShouldRecord(span, spanEvent) is false)
            {
                spanEvent.Limited = true;
            }
        }
    }

    /// <summary>Keeps <paramref name="logged"/>, logged under the span <paramref name="spanId"/>, until that span ends.</summary>
    private void RememberLoggedException(string spanId, BelemetryLoggedException logged)
    {
        lock (_loggedExceptions)
        {
            if (_loggedExceptions.TryGetValue(spanId, out var list) is false)
            {
                // Full only of spans that never ended here: forgetting them costs at worst an exception sent twice.
                if (_loggedExceptions.Count >= MaxLoggedSpans) _loggedExceptions.Clear();
                _loggedExceptions[spanId] = list = [];
            }

            if (list.Count < MaxLoggedPerSpan) list.Add(logged);
        }
    }

    /// <summary>The exceptions logged under the span <paramref name="spanId"/>, which has ended; null when none.</summary>
    private List<BelemetryLoggedException>? TakeLoggedExceptions(string spanId)
    {
        // Read without the lock first: almost every span ends with nothing logged under it.
        if (_loggedExceptions.Count == 0) return null;

        lock (_loggedExceptions)
        {
            return _loggedExceptions.Remove(spanId, out var list) ? list : null;
        }
    }

    /// <summary>Whether the span carries an exception (<see cref="BelemetrySpanEvent.IsException"/>).</summary>
    private static bool HasExceptionEvents(BelemetrySpan span)
    {
        foreach (var spanEvent in span.Events)
        {
            if (spanEvent.IsException) return true;
        }
        return false;
    }

    /// <summary>Takes the exceptions (<see cref="BelemetrySpanEvent.IsException"/>) off the span; its other events stay.</summary>
    private static void RemoveExceptionEvents(BelemetrySpan span) => span.Events.RemoveAll(static e => e.IsException);

    /// <param name="log">The log record.</param>
    /// <param name="resource">Its resource; the .NET side's when null.</param>
    /// <param name="relayed">Relayed by the browser script, which applied the user's consent and the error limits already.</param>
    public void Enqueue(BelemetryLogRecord log, BelemetryResource? resource = null, bool relayed = false) => Enqueue(log, resource, relayed, export: true);

    /// <param name="log">The log record.</param>
    /// <param name="resource">Its resource; the .NET side's when null.</param>
    /// <param name="relayed">Relayed by the browser script, which applied the user's consent and the error limits already.</param>
    /// <param name="export">Whether the record may be exported; false for an entry produced for the diagnostic timeline alone (below the export's level).</param>
    internal void Enqueue(BelemetryLogRecord log, BelemetryResource? resource, bool relayed, bool export)
    {
        export = export && Settings.HasExporters && (relayed || CanRecord(log.Feature, allowPending: true));
        var diagnose = relayed is false && Diagnostics.Enabled && Diagnostics.CanRecordFor(log.Feature);
        if (export is false && diagnose is false) return;

        // The error limits protect the diagnostic timeline as much as the export: a loop that keeps throwing is one event per window.
        if (relayed is false && log.Feature == BelemetryFeatures.Errors && _errors?.ShouldRecord(log) is false)
        {
            Self.Dropped("error_limit", span: false);
            return;
        }

        _privacy.Apply(log);
        BelemetryValueLimit.Apply(log, Settings.Options.MaxValueLength);
        var userIds = Settings.IsServer is false && Enrich(log, relayed);

        foreach (var processor in Settings.Options.Processors)
        {
            try
            {
                if (processor.OnLog(log) is false)
                {
                    Self.Dropped("filtered", span: false);
                    return;
                }
            }
            catch (Exception ex)
            {
                // A faulty processor is skipped for this record rather than breaking the pipeline.
                ReportProcessorFailure(processor, ex);
            }
        }

        // Sentry alone sends only an exception or a plain log at its level: a page view, a web vital, a custom event or a
        // lower log goes nowhere.
        if (export && Settings.ExportsSentryOnly && BelemetrySentryEnvelopeSerializer.IsCandidate(log, Settings.SentryMinimumSeverity) is false) export = false;

        if (export)
        {
            // Logged and recorded on the span too (LogError(ex) and Activity.AddException(ex)): one failure, one error item.
            // Not remembered when no span could take it: their spans would never come for it. The entry carries it, to
            // say when the record is dropped before any exporter had it (Drop).
            var logged = relayed is false && log.SpanId is not null && log.HasException && CanRecord(BelemetryFeatures.Traces, allowPending: true)
                ? BelemetryLoggedException.Of(log)
                : null;

            Add(new Entry(log, resource ?? Settings.Resource, log.Feature, PreConsented: relayed, userIds, logged));
            if (logged is not null) RememberLoggedException(log.SpanId!, logged);
        }
        if (diagnose) Diagnostics.OnLog(log, relayed);
    }

    /// <summary>
    /// Accepts a batch the browser script relayed (its consent was already applied in the page). With a
    /// <paramref name="source"/>, the page's rate limit applies and its resource is reused across batches.
    /// </summary>
    public void Relay(BelemetryRelayBatch batch, BelemetryRelaySource? source = null)
    {
        if (Settings.Options.Enabled is false || Settings.HasExporters is false) return;

        var budget = int.MaxValue;
        if (source?.Limiter is { } limiter)
        {
            var logCount = Math.Min(BelemetryRelayConverter.MaxRecordsPerBatch, batch.Logs?.Count ?? 0);
            var spanCount = Math.Min(BelemetryRelayConverter.MaxRecordsPerBatch, batch.Spans?.Count ?? 0);
            budget = limiter.Take(logCount + spanCount);
            if (budget < logCount + spanCount)
            {
                if (source.Dropped == 0) LogDiagnostic(null, "A page relays more records than its rate limit allows; the excess is dropped.", LogLevel.Warning);
                source.Dropped += logCount + spanCount - budget;
                Self.Dropped("relay_limit", span: false, Math.Max(0, logCount - budget));
                Self.Dropped("relay_limit", span: true, Math.Min(spanCount, logCount + spanCount - budget));
            }
            if (budget == 0) return;
        }

        var resource = RelayResource(batch, source);

        var ratio = RelayedSessionRatio(batch.SessionRatio);

        // Logs first: errors, page views and events are worth more than dependency spans when the budget runs out. A
        // feature the configuration switched off is dropped even though the page says it consented: a page can be
        // anything that speaks the interop protocol.
        foreach (var log in BelemetryRelayConverter.ToLogs(batch, ratio))
        {
            if (budget-- <= 0) return;
            if ((Settings.ConfiguredFeatures & log.Feature) == 0 || IsSampledOut(log.Attributes, ratio, span: false)) continue;
            log.SamplingRatio = RelayedRecordRatio(log.SamplingRatio);
            Enqueue(log, resource, relayed: true);
        }

        foreach (var span in BelemetryRelayConverter.ToSpans(batch, ratio))
        {
            if (budget-- <= 0) return;
            if ((Settings.ConfiguredFeatures & span.Feature) == 0 || IsSampledOut(span.Attributes, ratio, span: true)) continue;
            span.SamplingRatio = RelayedRecordRatio(span.SamplingRatio);
            Enqueue(span, resource, relayed: true);
        }
    }

    /// <summary>
    /// The ratio a relayed record counts at: the one the page kept it at (its session's and its record sampling, from
    /// <see cref="BelemetryBrowserOptions.RecordSampleRatio"/>, its keep rules or the page's own sampler). On a server a
    /// page is untrusted, so it is never below <see cref="BelemetryBrowserOptions.SessionSampleRatio"/> times
    /// <see cref="BelemetryBrowserOptions.RecordSampleRatio"/>, the smallest this configuration keeps a record at: a
    /// record may then count for less than it stands for, never for more.
    /// </summary>
    private double RelayedRecordRatio(double pageRatio)
    {
        if (Settings.IsServer is false) return pageRatio;

        var browser = Settings.Options.Browser;
        var floor = Normalized(browser.SessionSampleRatio) * Normalized(browser.RecordSampleRatio);
        return Math.Max(pageRatio, floor);

        // A ratio that samples nothing out (1 or more, not a number) counts as 1, as the script reads it. One of 0 or
        // less keeps nothing, so whatever a page relays at all must count at least as itself.
        static double Normalized(double ratio) => ratio is > 0 and < 1 ? ratio : 1;
    }

    /// <summary>
    /// The ratio relayed records were sampled at: the one the page says it sampled its sessions at (an Auto app's page
    /// keeps the configuration of the side that started it first), else <see cref="BelemetryBrowserOptions.SessionSampleRatio"/>.
    /// On a server a page is untrusted, and a tiny ratio would make each of its records count as thousands, so there it
    /// is never below the configured one.
    /// </summary>
    private double RelayedSessionRatio(double? pageRatio)
    {
        var configured = Settings.Options.Browser.SessionSampleRatio;
        var ratio = pageRatio is > 0 and <= 1 ? pageRatio.Value : configured;
        return Settings.IsServer && configured > ratio ? configured : ratio;
    }

    /// <summary>
    /// Whether a relayed record's <c>session.id</c> is one <paramref name="ratio"/> does not keep, counted as
    /// <c>sampled_out</c>: the page did not sample at that ratio, and its records would count for sessions that were
    /// never dropped. A record without one (blocked by privacy) is taken as it is.
    /// </summary>
    private bool IsSampledOut(BelemetryAttributes attributes, double ratio, bool span)
    {
        if (ratio >= 1 || attributes.GetString(BelemetrySemanticConventions.SessionId) is not { } sessionId || BelemetrySampler.IsSessionSampled(sessionId, ratio)) return false;

        Self.Dropped("sampled_out", span);
        return true;
    }

    // The resource keys that say which service a record belongs to.
    private static readonly string[] _serviceIdentity =
    [
        BelemetrySemanticConventions.ServiceName, BelemetrySemanticConventions.ServiceNamespace,
        BelemetrySemanticConventions.ServiceVersion, BelemetrySemanticConventions.DeploymentEnvironmentName,
    ];

    private BelemetryResource RelayResource(BelemetryRelayBatch batch, BelemetryRelaySource? source)
    {
        var key = batch.Resource is null ? string.Empty : string.Join('\u0001', batch.Resource.Select(p => p.Key + '\u0002' + p.Value.GetRawText()));
        if (source is { Resource: { } cached } && source.ResourceKey == key) return cached;

        var browser = BelemetryRelayConverter.ToAttributes(batch.Resource);
        BelemetryResource resource;
        if (Settings.IsServer)
        {
            // Anyone can open a server's pages: a page describes itself (browser, language, its tab's instance id), but
            // which service it belongs to is the server's to say. And the server's own host, process and cloud
            // attributes describe the server, not the page, so they are not added - as with the Direct transport.
            resource = new BelemetryResource();
            foreach (var name in _serviceIdentity) resource.Attributes.Set(name, Settings.Resource.Attributes[name]);
            foreach (var (attribute, value) in browser)
            {
                if (Array.IndexOf(_serviceIdentity, attribute) < 0) resource.Attributes.Set(attribute, value);
            }
        }
        else
        {
            // WebAssembly and Hybrid: the page runs on the device the process describes.
            resource = Settings.Resource.Merge(browser);
        }

        if (source is not null)
        {
            source.ResourceKey = key;
            source.Resource = resource;
        }

        return resource;
    }

    /// <summary>
    /// Exports everything queued (and, with <paramref name="includeMetrics"/>, collects and exports metrics, with what every
    /// exporter has pending of the earlier collections, whatever its own interval) now.
    /// </summary>
    public async Task FlushAsync(bool includeMetrics, CancellationToken cancellationToken)
    {
        if (Settings.HasExporters is false) return;

        while (await ExportQueuedAsync(cancellationToken)) { }
        if (includeMetrics) await ExportMetricsAsync(BelemetryTime.NowUnixNano(), flush: true, cancellationToken);
    }

    /// <summary>
    /// Takes everything queued and serializes it for the HTTP exporters, synchronously - for the browser to send with
    /// <c>keepalive</c> while the page unloads, when async .NET work would never complete.
    /// </summary>
    public List<BelemetryHttpRequest> DrainForUnload()
    {
        var requests = new List<BelemetryHttpRequest>();
        if (Settings.HasExporters is false) return requests;

        List<Entry> entries;
        lock (_lock)
        {
            entries = TakeReady(int.MaxValue);
        }

        // Each exporter's metrics, with what one at an interval of its own has pending: as on a flush, since the page
        // may not come back.
        var exporters = Exporters.HttpExporters;
        var metrics = new List<BelemetryMetric>?[exporters.Count];
        if (_meters is not null)
        {
            var mark = Revocations.Mark(BelemetryFeatures.Metrics | BelemetryFeatures.UserTracking);
            var collection = CanRecord(BelemetryFeatures.Metrics) ? RunMetricProcessors(_meters.Collect()) : [];
            var now = BelemetryTime.NowUnixNano();

            // The collection reset every instrument's deltas: the exporters that are not HTTP exporters get it too, or
            // they would miss its interval - the drain runs on every page hide, not only on unload.
            if (collection.Count > 0 && Exporters.HasOtherExporters) _ = ExportDrainedMetricsAsync(collection, mark);

            for (var i = 0; i < exporters.Count; i++)
            {
                if (Exporters.TakeMetrics(i, collection, mark, _meters.StartTimeUnixNano, now, flush: true) is not { } exported) continue;

                // Revoked after the mark: counted as the exports count a batch withdrawn before its requests.
                if (exported.Mark.IsWithdrawn)
                {
                    Self.Exported(exporters[i].Name, "withdrawn", exporters[i].CountItems(new BelemetryBatch(Settings.Resource, metrics: exported.Metrics)));
                    continue;
                }

                metrics[i] = exported.Metrics;
            }
        }

        // The browser sends these with keepalive, so they carry the exporter's headers - and the features of their
        // records, as the page may have revoked one that .NET has not heard of yet.
        var features = BrowserFeatures(FeaturesOf(entries, metrics: metrics.Any(m => m is { Count: > 0 })));
        foreach (var batch in BuildBatches(entries))
        {
            foreach (var exporter in exporters)
            {
                requests.AddRange(exporter.CreateRequests(BelemetryExporterSet.WithMinimumSeverity(batch, exporter.MinimumSeverity)).Select(r => r.ForBrowser(exporter.Headers, features)));
            }
        }

        for (var i = 0; i < exporters.Count; i++)
        {
            if (metrics[i] is not { Count: > 0 } exported) continue;
            requests.AddRange(exporters[i].CreateRequests(new BelemetryBatch(Settings.Resource, metrics: exported)).Select(r => r.ForBrowser(exporters[i].Headers, features)));
        }

        return requests;
    }

    /// <summary>
    /// Hands the unload drain's metric collection to the exporters besides the HTTP ones, under the export lock as every
    /// export: started by the synchronous drain and not awaited, it runs synchronously as far as those exporters do.
    /// </summary>
    private async Task ExportDrainedMetricsAsync(List<BelemetryMetric> metrics, BelemetryConsentMark mark)
    {
        try
        {
            var cancellationToken = _stopping.Token;
            await _exportLock.WaitAsync(cancellationToken);
            try
            {
                using var _ = BelemetrySuppression.Begin();
                await Exporters.ExportMetricsToOtherExportersAsync(Settings.Resource, metrics, mark, cancellationToken);
            }
            finally
            {
                _exportLock.Release();
            }
        }
        catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException)
        {
            // The pipeline stopped: nothing is exported any more.
        }
    }

    /// <summary>
    /// Saves what is queued for later, synchronously, as the process ends (<see cref="BelemetryUnhandledExceptions"/>):
    /// nothing async completes then. Off the browser it goes to the file store - only with
    /// <see cref="BelemetryFeatures.Persistence"/>, as any undelivered request - and the next launch sends it with the
    /// rest of the store. In WebAssembly the page outlives the .NET runtime, so it goes to the script as the unload drain
    /// sends it (fetch, retry and the page's own persistence). Records held for a consent decision stay in memory: they
    /// never go on the wire or on disk.
    /// </summary>
    internal void PersistForExit()
    {
        if (Settings.HasExporters is false) return;

        if (Settings.IsBrowser)
        {
            // JS interop starts the script's call synchronously in WebAssembly: its requests are on their way before
            // the runtime stops.
            if (_services.GetService<BelemetryBrowserBridgeRegistry>()?.SendRequests is { } send && DrainForUnload() is { Count: > 0 } requests)
            {
                _ = send(requests);
            }
            return;
        }

        if (Exporters.Store is not BelemetryFileRequestStore store || CanRecord(BelemetryFeatures.Persistence) is false) return;

        List<Entry> entries;
        BelemetryConsentMark mark;
        lock (_lock)
        {
            entries = TakeReady(int.MaxValue);

            // Under the lock, with the take, as for an export: a revoke from here on withdraws what is saved.
            mark = Revocations.Mark(FeaturesOf(entries));
        }

        // Bounded as the export loop's batches are: one request of a long queue could outgrow the store, which would then
        // evict it whole, the crash with it. Built oldest first, so the requests' times keep the records' order.
        var size = Math.Max(1, Settings.Options.Batch.MaxBatchSize);
        var created = new List<(IBelemetryHttpExporter Exporter, BelemetryHttpRequest Request, bool Newest)>();
        for (var start = 0; start < entries.Count; start += size)
        {
            var count = Math.Min(size, entries.Count - start);
            var newest = start + count == entries.Count;
            foreach (var batch in BuildBatches(entries.GetRange(start, count)))
            {
                foreach (var exporter in Exporters.HttpExporters)
                {
                    foreach (var request in exporter.CreateRequests(BelemetryExporterSet.WithMinimumSeverity(batch, exporter.MinimumSeverity)))
                    {
                        created.Add((exporter, request, newest));
                    }
                }
            }
        }

        // Saved newest first: a store too full for them all makes room by evicting its older files and, past those, by
        // dropping the oldest of these - never the newest, which hold the crash's own record, queued last.
        var saved = new List<BelemetryHttpRequest>();
        for (var i = created.Count - 1; i >= 0 && mark.IsWithdrawn is false; i--)
        {
            var (exporter, request, newest) = created[i];
            try
            {
                if (store.SaveNow(request, keep: saved) is false && newest is false)
                {
                    store.DeleteNow(request);
                    Self.Exported(exporter.Name, "failed", request.Count);
                    continue;
                }

                saved.Add(request);
                Self.Exported(exporter.Name, "stored", request.Count);
            }
            catch (Exception ex)
            {
                LogDiagnostic(ex, "Persisting a request as the process ends failed; it is dropped.");
            }
        }

        // A revoke meanwhile clears the store, maybe before these landed.
        if (mark.IsWithdrawn || CanRecord(BelemetryFeatures.Persistence) is false)
        {
            foreach (var request in saved) store.DeleteNow(request);
        }
    }

    /// <summary>
    /// Keeps the exports from taking anything off the queue until <see cref="EndExitHold"/>, so the record of a crash
    /// queued meanwhile is there for <see cref="PersistForExit"/>: taken by an export, it would be in a request the ending
    /// process never completes - neither delivered nor saved. Nothing waits on it; a process that goes on after all
    /// exports what is left once it is released.
    /// </summary>
    internal void BeginExitHold() => Interlocked.Increment(ref _exitHolds);

    /// <summary>Releases <see cref="BeginExitHold"/>.</summary>
    internal void EndExitHold() => Interlocked.Decrement(ref _exitHolds);

    /// <summary>
    /// The features of queued records (and of metrics), with <see cref="BelemetryFeatures.UserTracking"/>: any of them
    /// may carry the user ids, so a revoke of it withdraws them too. And with <see cref="BelemetryFeatures.Errors"/> for
    /// a span that carries exceptions, which are records of that feature.
    /// </summary>
    private static BelemetryFeatures FeaturesOf(List<Entry> entries, bool metrics = false)
    {
        var features = BelemetryFeatures.UserTracking | (metrics ? BelemetryFeatures.Metrics : BelemetryFeatures.None);
        foreach (var entry in entries)
        {
            features |= entry.Feature;
            if (entry.Record is BelemetrySpan { Events.Count: > 0 } span && HasExceptionEvents(span)) features |= BelemetryFeatures.Errors;
        }
        return features;
    }

    /// <returns>Whether the record may carry the user ids: <see cref="BelemetryFeatures.UserTracking"/> was granted.</returns>
    private bool Enrich(object record, bool relayed)
    {
        var attributes = record is BelemetrySpan span ? span.Attributes : ((BelemetryLogRecord)record).Attributes;

        // After the privacy rules, which leave the ids alone - except an id the operator blocked, which is not added.
        if (_consent.SessionId is { } sessionId && _privacy.IsBlocked(BelemetrySemanticConventions.SessionId) is false)
        {
            attributes.SetIfAbsent(BelemetrySemanticConventions.SessionId, sessionId);
        }

        if (_consent.IsGranted(BelemetryFeatures.UserTracking))
        {
            if (_consent.PseudoId is { } pseudoId && _privacy.IsBlocked(BelemetrySemanticConventions.EndUserPseudoId) is false)
            {
                attributes.SetIfAbsent(BelemetrySemanticConventions.EndUserPseudoId, pseudoId);
            }

            if (_consent.UserId is { } userId && _privacy.IsBlocked(BelemetrySemanticConventions.UserId) is false)
            {
                attributes.SetIfAbsent(BelemetrySemanticConventions.UserId, userId);
            }

            return true;
        }

        if (relayed is false) RemoveUserIds(record);
        return false;
    }

    /// <summary>
    /// Takes the user ids off a record: its attributes, those of a span's events and links, and a log message that
    /// renders one, which falls back to its template.
    /// </summary>
    private static void RemoveUserIds(object record)
    {
        if (record is BelemetrySpan span)
        {
            RemoveUserIds(span.Attributes);
            foreach (var e in span.Events) RemoveUserIds(e.Attributes);
            foreach (var link in span.Links) RemoveUserIds(link.Attributes);
        }
        else
        {
            var log = (BelemetryLogRecord)record;
            RemoveUserIds(log.Attributes);
            if (log.BodyTemplate is { } template) log.Body = template;
        }
    }

    private static void RemoveUserIds(BelemetryAttributes attributes)
    {
        attributes.Remove(BelemetrySemanticConventions.EndUserPseudoId);
        attributes.Remove(BelemetrySemanticConventions.UserId);
    }

    private void Add(Entry entry)
    {
        var signal = false;

        lock (_lock)
        {
            // Under the lock, as a revoke of UserTracking takes the ids off the queued records: a record enriched while it
            // was granted cannot slip into the queue with them just after one. A relayed record had the page's consent applied.
            if (entry.UserIds && entry.PreConsented is false && _consent.IsGranted(BelemetryFeatures.UserTracking) is false)
            {
                RemoveUserIds(entry.Record);
            }

            var held = entry.PreConsented is false && Settings.IsServer is false && _consent.IsGranted(entry.Feature) is false;

            // The exceptions on a span are Errors records (PrepareExceptionEvents): before a decision on Errors the span
            // waits with them; decided against meanwhile, they come off it.
            if (held is false && entry.PreConsented is false && Settings.IsServer is false && entry.Record is BelemetrySpan { Events.Count: > 0 } span
                && _consent.IsGranted(BelemetryFeatures.Errors) is false && HasExceptionEvents(span))
            {
                if (_consent.IsDecided) RemoveExceptionEvents(span);
                else held = true;
            }

            if (held)
            {
                // Not decided yet: keep it in memory - never on the wire, never on disk - until the user chooses.
                if (Settings.Options.Consent.PendingLimit <= 0)
                {
                    Drop(entry, "pending_full");
                    return;
                }
                if (_pending.Count >= Settings.Options.Consent.PendingLimit)
                {
                    Drop(_pending[0], "pending_full");
                    _pending.RemoveAt(0);
                }
                _pending.Add(entry);
                return;
            }

            AddToQueue(entry);
            signal = _queuedSpans + _queuedLogs >= Settings.Options.Batch.MaxBatchSize;
            if (Settings.IsServer is false) RecordAccepted?.Invoke(entry.Record);
        }

        if (Settings.IsServer) RecordAccepted?.Invoke(entry.Record);
        if (signal) Signal();
    }

    private void AddToQueue(Entry entry)
    {
        var max = Math.Max(1, Settings.Options.Batch.MaxQueueSize);
        var isSpan = entry.Record is BelemetrySpan;

        if ((isSpan ? _queuedSpans : _queuedLogs) >= max)
        {
            // Drop the oldest record of the same signal: fresh data is worth more than stale data.
            for (var node = _queue.First; node is not null; node = node.Next)
            {
                if ((node.Value.Record is BelemetrySpan) == isSpan)
                {
                    _queue.Remove(node);
                    if (isSpan) _queuedSpans--; else _queuedLogs--;
                    Drop(node.Value, "queue_full");
                    break;
                }
            }
        }

        _queue.AddLast(entry);
        if (isSpan) _queuedSpans++; else _queuedLogs++;
    }

    /// <summary>
    /// Counts a record dropped before any exporter had it - and, for an exception logged under a span, says so to that
    /// span (<see cref="BelemetryLoggedException.IsDropped"/>), which then sends the exception itself.
    /// </summary>
    private void Drop(Entry entry, string reason)
    {
        Self.Dropped(reason, entry.Record is BelemetrySpan);
        entry.Logged?.Drop();
    }

    private List<Entry> TakeReady(int max)
    {
        var taken = new List<Entry>(Math.Min(max, _queue.Count));
        while (taken.Count < max && _queue.First is { } node)
        {
            _queue.RemoveFirst();
            if (node.Value.Record is BelemetrySpan) _queuedSpans--; else _queuedLogs--;
            taken.Add(node.Value);
        }
        return taken;
    }

    private void OnConsentChanged(BelemetryFeatures previous, BelemetryFeatures current)
    {
        if (Settings.IsServer) return;

        var revoked = previous & ~current;
        TaskCompletionSource? cleared = null;
        List<Entry>? released = null;
        lock (_lock)
        {
            if (revoked != BelemetryFeatures.None)
            {
                // Before the revoke is counted: a resend pass that counts it waits for the store to be cleared.
                cleared = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                Volatile.Write(ref _storeCleared, cleared.Task);

                // Under the lock, with the purge: a batch taken from the queue before it is the one that escaped it.
                Revocations.Revoke(revoked);

                for (var node = _queue.First; node is not null;)
                {
                    var next = node.Next;
                    if ((node.Value.Feature & revoked) != 0)
                    {
                        _queue.Remove(node);
                        if (node.Value.Record is BelemetrySpan) _queuedSpans--; else _queuedLogs--;
                        Drop(node.Value, "consent_revoked");
                    }
                    node = next;
                }
            }

            if (_consent.IsDecided)
            {
                var errors = _consent.IsGranted(BelemetryFeatures.Errors);
                foreach (var entry in _pending)
                {
                    if (_consent.IsGranted(entry.Feature) is false)
                    {
                        Drop(entry, "not_consented");
                        continue;
                    }

                    // A span held for its exceptions goes without them when Errors was not granted.
                    if (errors is false && entry.Record is BelemetrySpan span) RemoveExceptionEvents(span);
                    AddToQueue(entry);
                    (released ??= []).Add(entry);
                }
                _pending.Clear();
            }

            if ((revoked & BelemetryFeatures.UserTracking) != 0)
            {
                foreach (var entry in _queue.Concat(_pending)) RemoveUserIds(entry.Record);
            }

            if ((revoked & BelemetryFeatures.Errors) != 0)
            {
                // The spans stay (their feature is another one); the exceptions recorded on them were Errors records.
                foreach (var entry in _queue.Concat(_pending))
                {
                    if (entry.Record is BelemetrySpan span) RemoveExceptionEvents(span);
                }
            }

            // Accepted into the queue now, as by Add - under the lock, like there (never on a server, which returned above).
            if (released is not null && RecordAccepted is { } accepted)
            {
                foreach (var entry in released) accepted(entry.Record);
            }
        }

        // The metrics exporters keep for a later send went with the revoked consent too, as the queued records did.
        if ((revoked & (BelemetryFeatures.Metrics | BelemetryFeatures.UserTracking)) != 0) _exporters?.DropWithdrawnMetrics();

        if (cleared is not null) _ = ClearStoreAsync(cleared);
        Signal();
    }

    private async Task ClearStoreAsync(TaskCompletionSource cleared)
    {
        try
        {
            if (Exporters.Store is { } store) await store.ClearAsync();
        }
        catch (Exception ex)
        {
            LogDiagnostic(ex, "Clearing the persisted telemetry failed.");
        }
        finally
        {
            cleared.TrySetResult();
        }
    }

    private async Task RunAsync(CancellationToken stopping)
    {
        // Said here rather than in Start(), which runs while the logger factory is still being built. A warning, not a
        // diagnostic: it is a misconfiguration that loses a whole signal without any other symptom.
        if (_meters is not null && Settings.Meters.Count > 0 && Settings.MetricsSupported is false)
        {
            LogDiagnostic(null, "System.Diagnostics.Metrics is turned off in this app (MetricsSupport=false), so no Meter records anything and no metrics are exported. " +
                                "The WebAssembly SDK defaults to that; the Bit.Belemetry package turns it back on unless the project sets it, or references Bit.Belemetry as a project rather than a package. " +
                                "Set <MetricsSupport>true</MetricsSupport> in the project file, or remove BelemetryFeatures.Metrics from BelemetryOptions.Features to silence this warning.",
                          LogLevel.Warning);
        }

        // Misconfigurations the settings found while resolving the options (an exporter the host cannot use, ...):
        // settings have no logger of their own, and like the metrics warning above these deserve a Warning.
        foreach (var warning in Settings.StartupWarnings) LogDiagnostic(null, warning, LogLevel.Warning);

        var options = Settings.Options;
        var flushInterval = options.Batch.FlushInterval > TimeSpan.Zero ? options.Batch.FlushInterval : TimeSpan.FromSeconds(5);
        var retryInterval = options.Persistence.RetryInterval > TimeSpan.Zero ? options.Persistence.RetryInterval : TimeSpan.FromMinutes(1);

        // On the clock of the collector's start, which the exporters' own metric intervals are measured from: the nth
        // collection is then never before n intervals after it.
        var metricsInterval = BelemetryTime.ToNanoseconds(Settings.MetricsInterval);
        var nextMetrics = BelemetryTime.NowUnixNano() + metricsInterval;
        var nextRetry = DateTime.UtcNow + TimeSpan.FromSeconds(10);

        Exporters.StartLiveMetrics(stopping);

        while (stopping.IsCancellationRequested is false)
        {
            try
            {
                await _signal.WaitAsync(flushInterval, stopping);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            try
            {
                while (await ExportQueuedAsync(stopping)) { }

                if (_meters is not null && BelemetryTime.NowUnixNano() is var now && now >= nextMetrics)
                {
                    nextMetrics = now + metricsInterval;
                    await ExportMetricsAsync(now, flush: false, stopping);
                }

                if (DateTime.UtcNow >= nextRetry)
                {
                    nextRetry = DateTime.UtcNow + retryInterval;
                    await Exporters.RetryStoredAsync(CanRecord(BelemetryFeatures.Persistence), stopping);
                }
            }
            catch (OperationCanceledException) when (stopping.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                LogDiagnostic(ex, "The export loop failed; it continues with the next interval.");
            }
        }
    }

    /// <summary>Exports one batch of queued records; returns whether more are waiting.</summary>
    private async Task<bool> ExportQueuedAsync(CancellationToken cancellationToken)
    {
        List<Entry> entries;
        bool more;
        BelemetryConsentMark mark;
        lock (_lock)
        {
            // Read under the lock: a crash's record, queued after the hold began, is never taken here (BeginExitHold).
            if (Volatile.Read(ref _exitHolds) > 0) return false;

            entries = TakeReady(Math.Max(1, Settings.Options.Batch.MaxBatchSize));
            more = _queue.Count > 0;

            // Under the lock, with the take: a revoke from here on is one these records escaped the purge of.
            mark = Revocations.Mark(FeaturesOf(entries));
        }

        if (entries.Count == 0) return false;

        foreach (var batch in BuildBatches(entries))
        {
            await ExportAsync(batch, mark, cancellationToken);
        }

        return more;
    }

    /// <summary>
    /// Collects the metrics and exports them to every exporter, except one with an interval of its own, which merges the
    /// collection into what it has pending and sends that once its interval has passed - or, with <paramref name="flush"/>,
    /// now. <paramref name="nowUnixNano"/> is the time on the clock the collections are scheduled by.
    /// </summary>
    internal async Task ExportMetricsAsync(long nowUnixNano, bool flush, CancellationToken cancellationToken)
    {
        if (_meters is null) return;

        // The collection under the export lock too: the exporters' pending sets take the collections in the order they
        // were made, so the newest values are the newest collection's.
        await _exportLock.WaitAsync(cancellationToken);
        try
        {
            // Before the grant is read, to take the user ids off and to send at all: a revoke after it withdraws the batch.
            var mark = Revocations.Mark(BelemetryFeatures.Metrics | BelemetryFeatures.UserTracking);
            var metrics = RunMetricProcessors(_meters.Collect());

            // Collected either way so the delta intervals stay aligned; only sent, or kept for a later send, when consented.
            if (CanRecord(BelemetryFeatures.Metrics) is false) metrics = [];

            // Not around the collection, whose observable instruments' measurements the suppression would drop.
            using var _ = BelemetrySuppression.Begin();
            await Exporters.ExportMetricsAsync(Settings.Resource, metrics, mark, _meters.StartTimeUnixNano, nowUnixNano, flush, cancellationToken);
        }
        finally
        {
            _exportLock.Release();
        }
    }

    private List<BelemetryMetric> RunMetricProcessors(List<BelemetryMetric> metrics)
    {
        // Consent's to add, as on spans and logs: without UserTracking a measurement's user id is dropped.
        var userIds = Settings.IsServer || _consent.IsGranted(BelemetryFeatures.UserTracking);
        foreach (var metric in metrics)
        {
            foreach (var point in metric.Points)
            {
                _privacy.ApplyToAttributes(point.Attributes);
                if (userIds is false) RemoveUserIds(point.Attributes);
            }
        }

        if (Settings.Options.Processors.Count == 0) return metrics;

        return metrics.Where(metric => Settings.Options.Processors.All(p =>
        {
            try
            {
                return p.OnMetric(metric);
            }
            catch (Exception ex)
            {
                ReportProcessorFailure(p, ex);
                return true;
            }
        })).ToList();
    }

    /// <summary>
    /// Says once per processor that it threw: silently, a broken enrichment or filter would look like data that is
    /// just not there. Once, because it runs for every record and would otherwise flood the log it is reported to.
    /// </summary>
    private void ReportProcessorFailure(IBelemetryProcessor processor, Exception exception)
    {
        if (_failedProcessors.TryAdd(processor, 0) is false) return;
        LogDiagnostic(exception, $"The processor {processor.GetType().FullName} threw; it is skipped for every record it throws on (only this first failure is logged).", LogLevel.Warning);
    }

    private async Task ExportAsync(BelemetryBatch batch, BelemetryConsentMark mark, CancellationToken cancellationToken)
    {
        await _exportLock.WaitAsync(cancellationToken);
        try
        {
            using var _ = BelemetrySuppression.Begin();
            await Exporters.ExportAsync(batch, mark, cancellationToken);
        }
        finally
        {
            _exportLock.Release();
        }
    }

    private static IEnumerable<BelemetryBatch> BuildBatches(List<Entry> entries)
    {
        // Records relayed from different browsers carry different resources; OTLP and Azure both group per resource.
        foreach (var group in entries.GroupBy(e => e.Resource))
        {
            var spans = group.Select(e => e.Record).OfType<BelemetrySpan>().ToList();
            var logs = group.Select(e => e.Record).OfType<BelemetryLogRecord>().ToList();
            yield return new BelemetryBatch(group.Key, spans, logs);
        }
    }

    private void Signal()
    {
        try
        {
            if (_signal.CurrentCount == 0) _signal.Release();
        }
        catch (SemaphoreFullException)
        {
            // Already signalled.
        }
    }

    /// <summary>
    /// Warns, once, when route discovery found no route at all, or could not read an assembly's references and may have
    /// missed the pages of the libraries it references (<see cref="BelemetrySettings.TakeNoPageRoutesWarning"/>).
    /// </summary>
    internal void WarnIfNoPageRoutes()
    {
        if (Settings.TakeNoPageRoutesWarning() is false) return;
        var someFound = Settings.PageRoutesIncomplete;
        LogDiagnostic(null, (someFound
                                ? "Some @page routes may be missing (Browser.DiscoverPageRoutes): the references of an assembly could not be read (NativeAOT keeps no metadata of them), " +
                                  "so the component libraries it references were not searched, and their page views are named after their paths with the ids replaced "
                                : "No @page routes were found (Browser.DiscoverPageRoutes), so page views are named after their paths with the ids replaced ") +
                            "(url.template /orders/{n}, not /orders/{id:int}). List the router's assemblies in Browser.PageRouteAssemblies, or the routes in Browser.PageRoutes.",
                      LogLevel.Warning);
    }

    /// <summary>Logs at Debug, or at Information with <see cref="BelemetryOptions.Debug"/>.</summary>
    internal void LogDiagnostic(Exception? exception, string message) =>
        LogDiagnostic(exception, message, Settings.Options.Debug ? LogLevel.Information : LogLevel.Debug);

    internal void LogDiagnostic(Exception? exception, string message, LogLevel level)
    {
        try
        {
            // Resolved lazily: the logger factory depends on this pipeline through the logger provider, so taking
            // ILogger in the constructor would be a cycle.
            _diagnostics ??= _services.GetService<ILoggerFactory>()?.CreateLogger(BelemetryLogger.DiagnosticsCategory);
            _diagnostics?.Log(level, exception, "{Message}", message);
        }
        catch
        {
            // Diagnostics must never fail the pipeline.
        }
    }

    public async ValueTask DisposeAsync()
    {
        // Idempotent: a host may dispose the container while the app disposes the pipeline it resolved itself.
        if (Interlocked.Exchange(ref _disposed, 1) == 1) return;

        UnhandledExceptions.Dispose();
        _consent.Changed -= OnConsentChanged;
        Diagnostics.Dispose();
        _activities?.Dispose();
        _requests?.Dispose();

        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            await FlushAsync(includeMetrics: true, timeout.Token);
        }
        catch
        {
            // Best effort on shutdown.
        }

        _meters?.Dispose();
        await _stopping.CancelAsync();
        if (_loop is not null)
        {
            try
            {
                await _loop;
            }
            catch
            {
                // Already stopping.
            }
        }

        if (_exporters is not null) await _exporters.DisposeAsync();
        Self.Dispose();
        _stopping.Dispose();
    }

    /// <param name="Record">The span or log record.</param>
    /// <param name="Resource">Its resource.</param>
    /// <param name="Feature">Its consent feature.</param>
    /// <param name="PreConsented">Relayed by the browser script, which applied the page's consent.</param>
    /// <param name="UserIds">Enriched while <see cref="BelemetryFeatures.UserTracking"/> was granted: it may carry the user ids.</param>
    /// <param name="Logged">For a log record of an exception logged under a span: what that span matches it by (<see cref="Drop"/>).</param>
    private sealed record Entry(object Record, BelemetryResource Resource, BelemetryFeatures Feature, bool PreConsented, bool UserIds, BelemetryLoggedException? Logged = null);
}
