namespace Bit.Belemetry;

/// <summary>The browser script (<c>bit-belemetry.js</c>): what it instruments and how it ships records.</summary>
public sealed class BelemetryBrowserOptions
{
    /// <summary>Whether the browser script runs at all. Defaults to <see langword="true"/>.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>How browser records leave the page. Defaults to <see cref="BelemetryBrowserTransport.Auto"/>.</summary>
    public BelemetryBrowserTransport Transport { get; set; } = BelemetryBrowserTransport.Auto;

    /// <summary>Whether URL changes made only to the fragment (<c>#...</c>) count as page views. Defaults to <see langword="false"/>.</summary>
    public bool TrackHashChanges { get; set; }

    /// <summary>
    /// Whether the time spent on each page is recorded, as a <c>browser.page_visit_time</c> event carrying
    /// <c>page.visit.duration</c> (milliseconds) when the next page view starts or the page is hidden (Application
    /// Insights shows it as the <c>PageVisitTime</c> event). Defaults to <see langword="false"/>.
    /// </summary>
    public bool TrackPageVisitTime { get; set; }

    /// <summary>
    /// Route templates (<c>/orders/{id:int}</c>, relative to the app's base path) that page views are matched against, as
    /// the Blazor router matches them, besides the ones <see cref="DiscoverPageRoutes"/> finds. A page view carries the
    /// template of the route its path matches as <c>url.template</c> - or, when none matches, its path with the segments
    /// that look like ids replaced (<c>/orders/{n}</c>) - so the views of one page share one name. Defaults to none.
    /// </summary>
    public List<string> PageRoutes { get; } = [];

    /// <summary>
    /// Whether the <c>@page</c> routes of the app's components are added to <see cref="PageRoutes"/>: those of the
    /// <see cref="PageRouteAssemblies"/>, or without any, of the entry assembly and of the component libraries it
    /// references (a server's client project, a shared page library). Found once, by reflection, as the Blazor router
    /// finds them. Defaults to <see langword="true"/>.
    /// </summary>
    public bool DiscoverPageRoutes { get; set; } = true;

    /// <summary>
    /// The assemblies whose <c>@page</c> routes <see cref="DiscoverPageRoutes"/> reads, exactly - the router's
    /// <c>AppAssembly</c> and <c>AdditionalAssemblies</c> (and a server's <c>AddAdditionalAssemblies</c>). Without any
    /// (the default), discovery starts from the entry assembly and follows its references to component libraries: close
    /// to the router's list, but a library's own pages count even when the router was not given it, and an app without
    /// an entry assembly (.NET for Android) starts from its loaded assemblies instead. Code only: not bound from
    /// configuration.
    /// </summary>
    public List<System.Reflection.Assembly> PageRouteAssemblies { get; } = [];

    /// <summary>The DOM events recorded as interactions. Defaults to <c>click</c>.</summary>
    public List<string> InteractionEvents { get; } = ["click"];

    /// <summary>
    /// Whether the visible text of the clicked element is recorded (truncated to <see cref="MaxInteractionTextLength"/>).
    /// Defaults to <see langword="false"/> because text can contain personal data; prefer <c>data-bit-belemetry-name</c>.
    /// Input values are never read.
    /// </summary>
    public bool CaptureInteractionText { get; set; }

    /// <summary>The maximum length of recorded element text. Defaults to 64.</summary>
    public int MaxInteractionTextLength { get; set; } = 64;

    /// <summary>
    /// Whether three clicks on one element within a second also emit a <c>browser.rage_click</c> event (feature
    /// <see cref="BelemetryFeatures.Interactions"/>) - the frustration signal of a user who expected something to
    /// happen. Once per burst; the clicks themselves are still recorded. Defaults to <see langword="true"/>.
    /// </summary>
    public bool TrackRageClicks { get; set; } = true;

    /// <summary>Whether web vitals (LCP, INP, CLS, FCP, TTFB) are recorded. Defaults to <see langword="true"/>.</summary>
    public bool WebVitals { get; set; } = true;

    /// <summary>Whether the initial document load is recorded as a span with navigation-timing events. Defaults to <see langword="true"/>.</summary>
    public bool DocumentLoad { get; set; } = true;

    /// <summary>Whether every resource fetched by the page (scripts, styles, images) is recorded as a span. Defaults to <see langword="false"/>.</summary>
    public bool ResourceTiming { get; set; }

    /// <summary>Whether main-thread tasks longer than 50 ms are recorded. Defaults to <see langword="false"/>.</summary>
    public bool LongTasks { get; set; }

    /// <summary>Whether <c>fetch</c> calls are recorded as dependency spans. Defaults to <see langword="true"/>.</summary>
    public bool Fetch { get; set; } = true;

    /// <summary>Whether <c>XMLHttpRequest</c> calls are recorded as dependency spans. Defaults to <see langword="true"/>.</summary>
    public bool Xhr { get; set; } = true;

    /// <summary>
    /// Where a W3C <c>traceparent</c> header is added to fetch/XHR calls, so the browser span and the server span
    /// join one trace: <c>same-origin</c>, <c>*</c>, or regular expressions matched against the absolute URL.
    /// Defaults to <c>same-origin</c>. Cross-origin targets must allow the header (CORS).
    /// </summary>
    public List<string> PropagateTraceContextTo { get; } = ["same-origin"];

    /// <summary>Regular expressions of URLs never recorded as dependencies. Defaults to the Blazor framework routes.</summary>
    public List<string> IgnoreUrls { get; } = ["/_framework/", "/_blazor", "/_content/"];

    /// <summary>
    /// Regular expressions of JS error messages never recorded. Defaults to the benign <c>ResizeObserver loop</c>
    /// warnings and to <c>Script error.</c> - what the browser reports, with no stack or location, for an error in a
    /// cross-origin script loaded without CORS: nothing in it can be acted on.
    /// </summary>
    public List<string> IgnoreErrorMessages { get; } = ["ResizeObserver loop", @"^Script error\.?$"];

    /// <summary>Whether <c>console</c> calls are recorded as logs. Defaults to <see langword="false"/>.</summary>
    public bool CaptureConsole { get; set; }

    /// <summary>The console levels recorded when <see cref="CaptureConsole"/> is on. Defaults to <c>error</c> and <c>warn</c>.</summary>
    public List<string> ConsoleLevels { get; } = ["error", "warn"];

    /// <summary>How long without activity ends a session. Defaults to 30 minutes.</summary>
    public TimeSpan SessionInactivityTimeout { get; set; } = TimeSpan.FromMinutes(30);

    /// <summary>The maximum length of a session. Defaults to 24 hours.</summary>
    public TimeSpan SessionMaxDuration { get; set; } = TimeSpan.FromHours(24);

    /// <summary>
    /// The fraction of sessions whose browser telemetry is recorded (decided once per session), errors included. Each
    /// record of a kept session counts for the ones dropped (<see cref="BelemetryLogRecord.SamplingRatio"/>); Application
    /// Insights counts an item in whole numbers, so <c>1 / N</c> (0.5, 0.25, 0.1, ...) keeps its counts exact. To keep
    /// every error while sampling the rest, use <see cref="RecordSampleRatio"/> instead. Defaults to 1.0.
    /// </summary>
    public double SessionSampleRatio { get; set; } = 1.0;

    /// <summary>
    /// The fraction of the browser records of a kept session that are recorded, besides those always kept: errors,
    /// failed spans (error status, or an exception on them), spans lasting <see cref="SlowSpanThreshold"/> or longer,
    /// and poor web vitals. A record with a trace id is decided on it, as <see cref="BelemetrySampler.ShouldSample(string, double)"/>
    /// decides, so the page keeps whole traces, and a service sampling at the same ratio with <see cref="BelemetrySampler"/>
    /// keeps its part of the same requests; one without (page views, clicks, web vitals, events) is decided on its
    /// session id, so a session keeps all of them or none. Each record kept counts for the ones dropped, as with
    /// <see cref="SessionSampleRatio"/>; the two combine. The script's <c>setSampler</c> can override the decision per
    /// record. Defaults to 1.0.
    /// </summary>
    public double RecordSampleRatio { get; set; } = 1.0;

    /// <summary>
    /// With <see cref="RecordSampleRatio"/> below 1, a browser span (a fetch or XHR call, the document load, ...) lasting this
    /// long or longer is always recorded. <see cref="TimeSpan.Zero"/> turns the rule off. Defaults to 3 seconds.
    /// </summary>
    public TimeSpan SlowSpanThreshold { get; set; } = TimeSpan.FromSeconds(3);

    /// <summary>The maximum number of records the script holds; the oldest are dropped past it. Defaults to 1024.</summary>
    public int MaxQueueSize { get; set; } = 1024;

    /// <summary>The maximum number of records per request. Defaults to 100.</summary>
    public int MaxBatchSize { get; set; } = 100;

    /// <summary>How often the script exports. Defaults to 5 seconds (it also exports when the page is hidden).</summary>
    public TimeSpan FlushInterval { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>
    /// On Blazor Server with the <see cref="BelemetryBrowserTransport.Relay"/> transport, the most records one circuit
    /// may relay per minute on average (at least 1); the excess is dropped. The page is untrusted there and the queue it
    /// relays into serves every user. On top of it a circuit may send a burst of <see cref="MaxQueueSize"/> plus
    /// <see cref="BelemetryConsentOptions.PendingLimit"/> records - a full queue and what a consent decision releases.
    /// Defaults to 3000.
    /// </summary>
    public int MaxRelayedPerMinute { get; set; } = 3000;

    /// <summary>
    /// On Blazor Server with the <see cref="BelemetryBrowserTransport.Relay"/> transport, the most bytes of JSON one relay
    /// call from the page may carry: the script sends a larger batch in parts, and drops a record that alone is larger
    /// (<c>size_limit</c>). Each call is one message of the circuit's connection, which closes on a message over the hub's
    /// <c>MaximumReceiveMessageSize</c> (32 KB by default), so keep it well below that - raise both together. Zero or less
    /// sends every batch whole. Defaults to 16384.
    /// </summary>
    public int MaxRelayMessageBytes { get; set; } = 16 * 1024;

    /// <summary>Whether the script writes its own diagnostics to <c>console.debug</c>. Defaults to <see langword="false"/>.</summary>
    public bool Debug { get; set; }
}
