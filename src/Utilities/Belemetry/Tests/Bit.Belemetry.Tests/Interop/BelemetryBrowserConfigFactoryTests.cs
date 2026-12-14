using System.Text.RegularExpressions;

namespace Bit.Belemetry.Tests.Interop;

[TestClass]
public class BelemetryBrowserConfigFactoryTests
{
    private const string ConnectionString = "InstrumentationKey=00000000-0000-0000-0000-000000000001;IngestionEndpoint=https://westeurope-5.in.applicationinsights.azure.com/;LiveEndpoint=https://westeurope.livediagnostics.monitor.azure.com/";

    private static JsonElement Render(Action<BelemetryOptions>? configure = null, bool webHost = false)
    {
        var settings = TestHost.CreateSettings(configure, webHost);
        using var document = JsonDocument.Parse(BelemetryBrowserConfigFactory.ToJson(BelemetryBrowserConfigFactory.Create(settings)));
        return document.RootElement.Clone();
    }

    /// <summary>A settings object with the library defaults (only the service identity and env vars pinned).</summary>
    private static void LibraryDefaults(BelemetryOptions o)
    {
        o.ServiceName = "MyApp";
        o.ServiceVersion = "1.0.0";
        o.Environment = "Production";
        o.UseEnvironmentVariables = false;
        o.Consent.Persist = true;
        o.Persistence.Enabled = true;
        o.Browser.Transport = BelemetryBrowserTransport.Direct;
    }

    private static string[] Keys(JsonElement element) => element.EnumerateObject().Select(p => p.Name).ToArray();

    [TestMethod]
    public void PageRoutes_AreListed_TheConfiguredFirst_OnceEach_AndOnlyForPageViews()
    {
        var config = Render(o =>
        {
            LibraryDefaults(o);
            o.Browser.PageRoutes.AddRange(["/orders/{id:int}", " /orders ", "/Orders/{ID:int}", "", "/Route-Test/Orders"]);
            o.Browser.DiscoverPageRoutes = true;
            o.Browser.PageRouteAssemblies.Add(typeof(Pipeline.BelemetryPageRoutesTests).Assembly);
        });
        var routes = Routes(config.GetProperty("pageViews").GetProperty("routes"));
        CollectionAssert.AreEqual(new[] { "/orders/{id:int}", "/orders", "/Route-Test/Orders" }, routes.Take(3).ToArray());
        CollectionAssert.IsSubsetOf(new[] { "/route-test/orders/{id:int}", "/route-test/users/{name}" }, routes.Skip(3).ToArray(), "The discovered routes follow the configured ones.");
        Assert.AreEqual(routes.Length, routes.Distinct(StringComparer.OrdinalIgnoreCase).Count(), "A discovered route configured already is listed once.");

        // A repeated start (a script started already) gets the configured routes and the assemblies' only: no scan of the app's references.
        var settings = TestHost.CreateSettings(o =>
        {
            LibraryDefaults(o);
            o.Browser.PageRoutes.Add("/orders/{id:int}");
            o.Browser.DiscoverPageRoutes = true;
            o.Browser.PageRouteAssemblies.Add(typeof(Pipeline.BelemetryPageRoutesTests).Assembly);
        });
        var repeated = BelemetryBrowserConfigFactory.Create(settings, includeDiscoveredRoutes: false).PageViews.Routes!.ToArray();
        Assert.AreEqual("/orders/{id:int}", repeated[0]);
        CollectionAssert.IsSubsetOf(new[] { "/route-test/orders/{id:int}", "/route-test/orders" }, repeated);
        var withoutAssemblies = TestHost.CreateSettings(o =>
        {
            LibraryDefaults(o);
            o.Browser.PageRoutes.Add("/orders/{id:int}");
            o.Browser.DiscoverPageRoutes = true;
        });
        CollectionAssert.AreEqual(new[] { "/orders/{id:int}" }, BelemetryBrowserConfigFactory.Create(withoutAssemblies, includeDiscoveredRoutes: false).PageViews.Routes!.ToArray());

        var withoutPageViews = Render(o =>
        {
            LibraryDefaults(o);
            o.Browser.PageRoutes.Add("/orders/{id:int}");
            o.Features &= ~BelemetryFeatures.PageViews;
        });
        Assert.IsFalse(withoutPageViews.GetProperty("pageViews").TryGetProperty("routes", out _), "No page views, no routes in every page.");
    }

    /// <summary>
    /// The config is in every page, and a search engine takes a path it finds there for a link: Googlebot requested and
    /// indexed a site's <c>/status/{Slug}</c> and <c>/settings/{Section?}</c> as they are.
    /// </summary>
    [TestMethod]
    public void PageRoutes_ReachThePage_AsSegments_NotAsPaths()
    {
        var settings = TestHost.CreateSettings(o =>
        {
            LibraryDefaults(o);
            o.Browser.PageRoutes.AddRange(["/", "/orders/{id:int}", "~/settings/{Section?}/"]);
            o.Browser.DiscoverPageRoutes = false;
        });
        var json = BelemetryBrowserConfigFactory.ToJson(BelemetryBrowserConfigFactory.Create(settings));
        using var config = JsonDocument.Parse(json);

        var routes = config.RootElement.GetProperty("pageViews").GetProperty("routes").EnumerateArray().Select(Strings).ToArray();
        Assert.HasCount(3, routes);
        CollectionAssert.AreEqual(Array.Empty<string>(), routes[0]);
        CollectionAssert.AreEqual(new[] { "orders", "{id:int}" }, routes[1]);
        CollectionAssert.AreEqual(new[] { "settings", "{Section?}" }, routes[2]);
        Assert.IsFalse(Regex.IsMatch(json, "\"/[^\"]*\\{"), $"A route reaches the page as a path: {json}");

        var read = JsonSerializer.Deserialize(json, BelemetryJsonContext.Default.BelemetryBrowserConfig)!.PageViews.Routes!;
        CollectionAssert.AreEqual(new[] { "/", "/orders/{id:int}", "/settings/{Section?}" }, read.ToArray(), "The segments read back as the templates.");
    }

    private static string[] Strings(JsonElement element) => element.EnumerateArray().Select(e => e.GetString()!).ToArray();

    private static string[] Routes(JsonElement element) => element.EnumerateArray().Select(route => "/" + string.Join('/', Strings(route))).ToArray();

    private static void AssertKeys(JsonElement element, params string[] expected) =>
        CollectionAssert.AreEquivalent(expected, Keys(element), string.Join(",", Keys(element)));

    [TestMethod]
    public void Defaults_MatchTheContractKeyByKey()
    {
        var config = Render(LibraryDefaults);

        AssertKeys(config, "service", "resource", "sdkVersion", "transport", "exporters", "features", "consent", "pageViews", "interactions",
                   "performance", "dependencies", "errors", "logs", "privacy", "session", "sampling", "batch", "persistence", "maxValueLength", "debug");
        Assert.AreEqual(32768, config.GetProperty("maxValueLength").GetInt32());

        // instanceId is left to the script: every page load is its own instance (null values are omitted).
        var service = config.GetProperty("service");
        AssertKeys(service, "name", "version", "environment");
        Assert.AreEqual("MyApp", service.GetProperty("name").GetString());
        Assert.AreEqual("1.0.0", service.GetProperty("version").GetString());
        Assert.AreEqual("Production", service.GetProperty("environment").GetString());

        Assert.AreEqual(JsonValueKind.Object, config.GetProperty("resource").ValueKind);
        Assert.AreEqual(BelemetrySettings.SdkVersion, config.GetProperty("sdkVersion").GetString());
        Assert.AreEqual("direct", config.GetProperty("transport").GetString());
        Assert.AreEqual(0, config.GetProperty("exporters").GetArrayLength());
        Assert.AreEqual(4095, config.GetProperty("features").GetInt32());
        Assert.IsFalse(config.GetProperty("debug").GetBoolean());

        var consent = config.GetProperty("consent");
        AssertKeys(consent, "default", "persist", "honorGlobalPrivacyControl", "pendingLimit");
        Assert.AreEqual(0, consent.GetProperty("default").GetInt32());
        Assert.IsTrue(consent.GetProperty("persist").GetBoolean());
        Assert.IsTrue(consent.GetProperty("honorGlobalPrivacyControl").GetBoolean());
        Assert.AreEqual(500, consent.GetProperty("pendingLimit").GetInt32());

        var pageViews = config.GetProperty("pageViews");
        AssertKeys(pageViews, "trackHashChanges", "trackVisitTime");
        Assert.IsFalse(pageViews.GetProperty("trackHashChanges").GetBoolean());
        Assert.IsFalse(pageViews.GetProperty("trackVisitTime").GetBoolean());

        var interactions = config.GetProperty("interactions");
        AssertKeys(interactions, "events", "captureText", "maxTextLength", "rageClicks");
        CollectionAssert.AreEqual(new[] { "click" }, Strings(interactions.GetProperty("events")));
        Assert.IsFalse(interactions.GetProperty("captureText").GetBoolean());
        Assert.AreEqual(64, interactions.GetProperty("maxTextLength").GetInt32());
        Assert.IsTrue(interactions.GetProperty("rageClicks").GetBoolean());

        var performance = config.GetProperty("performance");
        AssertKeys(performance, "webVitals", "documentLoad", "resources", "longTasks");
        Assert.IsTrue(performance.GetProperty("webVitals").GetBoolean());
        Assert.IsTrue(performance.GetProperty("documentLoad").GetBoolean());
        Assert.IsFalse(performance.GetProperty("resources").GetBoolean());
        Assert.IsFalse(performance.GetProperty("longTasks").GetBoolean());

        var dependencies = config.GetProperty("dependencies");
        AssertKeys(dependencies, "fetch", "xhr", "propagateTraceContextTo", "ignoreUrls");
        Assert.IsTrue(dependencies.GetProperty("fetch").GetBoolean());
        Assert.IsTrue(dependencies.GetProperty("xhr").GetBoolean());
        CollectionAssert.AreEqual(new[] { "same-origin" }, Strings(dependencies.GetProperty("propagateTraceContextTo")));
        CollectionAssert.AreEqual(new[] { "/_framework/", "/_blazor", "/_content/" }, Strings(dependencies.GetProperty("ignoreUrls")));

        var errors = config.GetProperty("errors");
        AssertKeys(errors, "ignoreMessages", "duplicateWindowMs", "maxPerMinute");
        CollectionAssert.AreEqual(new[] { "ResizeObserver loop", @"^Script error\.?$" }, Strings(errors.GetProperty("ignoreMessages")));
        Assert.IsTrue(Regex.IsMatch("Script error.", Strings(errors.GetProperty("ignoreMessages"))[1]), "The cross-origin error with nothing in it.");
        Assert.IsFalse(Regex.IsMatch("Script error in checkout.js", Strings(errors.GetProperty("ignoreMessages"))[1]));
        Assert.AreEqual(5000, errors.GetProperty("duplicateWindowMs").GetInt32());
        Assert.AreEqual(100, errors.GetProperty("maxPerMinute").GetInt32());

        var logs = config.GetProperty("logs");
        AssertKeys(logs, "captureConsole", "consoleLevels");
        Assert.IsFalse(logs.GetProperty("captureConsole").GetBoolean());
        CollectionAssert.AreEqual(new[] { "error", "warn" }, Strings(logs.GetProperty("consoleLevels")));

        var privacy = config.GetProperty("privacy");
        AssertKeys(privacy, "redactQueryParameters", "stripQueryString", "stripFragment", "scrubPatterns", "collectUserAgent", "blockedAttributes", "redactedAttributes");
        CollectionAssert.AreEqual(
            new[] { "token", "code", "password", "pwd", "secret", "key", "apikey", "api_key", "auth", "authorization", "session", "sid", "sig", "signature",
                    "email", "access_token", "id_token", "refresh_token", "x-amz-signature", "x-amz-credential", "x-amz-security-token", "x-goog-signature",
                    "x-goog-credential" },
            Strings(privacy.GetProperty("redactQueryParameters")));
        CollectionAssert.AreEqual(
            new[] { "password", "passwd", "pwd", "secret", "client_secret", "token", "access_token", "refresh_token", "id_token", "apikey", "api_key", "x-api-key",
                    "authorization", "proxy-authorization", "cookie", "set-cookie" },
            Strings(privacy.GetProperty("redactedAttributes")), "The same defaults as config.ts.");
        Assert.IsFalse(privacy.GetProperty("stripQueryString").GetBoolean());
        Assert.IsTrue(privacy.GetProperty("stripFragment").GetBoolean());
        Assert.IsTrue(privacy.GetProperty("scrubPatterns").GetBoolean());
        Assert.IsTrue(privacy.GetProperty("collectUserAgent").GetBoolean());
        Assert.AreEqual(0, privacy.GetProperty("blockedAttributes").GetArrayLength());

        var session = config.GetProperty("session");
        AssertKeys(session, "inactivityTimeoutMinutes", "maxDurationMinutes");
        Assert.AreEqual(30, session.GetProperty("inactivityTimeoutMinutes").GetDouble());
        Assert.AreEqual(1440, session.GetProperty("maxDurationMinutes").GetDouble());

        var sampling = config.GetProperty("sampling");
        AssertKeys(sampling, "sessionRatio", "recordRatio", "slowSpanMs");
        Assert.AreEqual(1.0, sampling.GetProperty("sessionRatio").GetDouble());
        Assert.AreEqual(1.0, sampling.GetProperty("recordRatio").GetDouble());
        Assert.AreEqual(3000, sampling.GetProperty("slowSpanMs").GetDouble());

        var batch = config.GetProperty("batch");
        AssertKeys(batch, "maxQueueSize", "maxBatchSize", "flushIntervalMs");
        Assert.AreEqual(1024, batch.GetProperty("maxQueueSize").GetInt32());
        Assert.AreEqual(100, batch.GetProperty("maxBatchSize").GetInt32());
        Assert.AreEqual(5000, batch.GetProperty("flushIntervalMs").GetInt32());

        var persistence = config.GetProperty("persistence");
        AssertKeys(persistence, "enabled", "maxBytes", "maxAgeHours", "retryIntervalMs");
        Assert.IsTrue(persistence.GetProperty("enabled").GetBoolean());
        Assert.AreEqual(1048576, persistence.GetProperty("maxBytes").GetInt64());
        Assert.AreEqual(48, persistence.GetProperty("maxAgeHours").GetDouble());
        Assert.AreEqual(60000, persistence.GetProperty("retryIntervalMs").GetInt32());
    }

    [TestMethod]
    public void CustomValues_AreCarriedOver()
    {
        var config = Render(o =>
        {
            LibraryDefaults(o);
            o.ServiceNamespace = "shop";
            o.ResourceAttributes["team"] = "core";
            o.ResourceAttributes["replicas"] = 3;
            o.ResourceAttributes["skipped"] = null;
            o.Features = BelemetryFeatures.Errors | BelemetryFeatures.PageViews;
            o.Consent.Default = BelemetryFeatures.Errors;
            o.Browser.Debug = true;
            o.Browser.FlushInterval = TimeSpan.FromMilliseconds(10);
            o.Browser.SessionInactivityTimeout = TimeSpan.FromMinutes(5);
            o.Browser.SessionSampleRatio = 0.25;
            o.Browser.RecordSampleRatio = 0.1;
            o.Browser.SlowSpanThreshold = TimeSpan.FromMilliseconds(1500);
            o.Browser.CaptureInteractionText = true;
            o.Privacy.StripQueryString = true;
            o.Privacy.BlockedAttributes.Add("tenant.secret");
            o.Persistence.RetryInterval = TimeSpan.FromSeconds(15);
        });

        var service = config.GetProperty("service");
        Assert.AreEqual("shop", service.GetProperty("namespace").GetString());

        var resource = config.GetProperty("resource");
        AssertKeys(resource, "service.namespace", "team", "replicas");
        Assert.AreEqual("core", resource.GetProperty("team").GetString());
        Assert.AreEqual(3, resource.GetProperty("replicas").GetInt64());

        Assert.AreEqual(3, config.GetProperty("features").GetInt32());
        Assert.AreEqual(1, config.GetProperty("consent").GetProperty("default").GetInt32());
        Assert.IsTrue(config.GetProperty("debug").GetBoolean());
        Assert.AreEqual(250, config.GetProperty("batch").GetProperty("flushIntervalMs").GetInt32(), "The browser flush interval has a floor.");
        Assert.AreEqual(5, config.GetProperty("session").GetProperty("inactivityTimeoutMinutes").GetDouble());
        Assert.AreEqual(0.25, config.GetProperty("sampling").GetProperty("sessionRatio").GetDouble());
        Assert.AreEqual(0.1, config.GetProperty("sampling").GetProperty("recordRatio").GetDouble());
        Assert.AreEqual(1500, config.GetProperty("sampling").GetProperty("slowSpanMs").GetDouble());
        Assert.IsTrue(config.GetProperty("interactions").GetProperty("captureText").GetBoolean());
        Assert.IsTrue(config.GetProperty("privacy").GetProperty("stripQueryString").GetBoolean());
        CollectionAssert.AreEqual(new[] { "tenant.secret" }, Strings(config.GetProperty("privacy").GetProperty("blockedAttributes")));
        Assert.AreEqual(15000, config.GetProperty("persistence").GetProperty("retryIntervalMs").GetInt32());
    }

    [TestMethod]
    [DataRow(0, 60000)]
    [DataRow(-5, 60000)]
    [DataRow(0.2, 1000)]
    public void RetryInterval_HasTheSameFallbackAsDotnet_AndAFloor(double seconds, int expected)
    {
        var config = Render(o =>
        {
            LibraryDefaults(o);
            o.Persistence.RetryInterval = TimeSpan.FromSeconds(seconds);
        });

        Assert.AreEqual(expected, config.GetProperty("persistence").GetProperty("retryIntervalMs").GetInt32());
    }

    [TestMethod]
    [DataRow(false, true)]
    [DataRow(true, false)]
    public void Disabled_TurnsEveryFeatureOff(bool enabled, bool browserEnabled)
    {
        var config = Render(o =>
        {
            LibraryDefaults(o);
            o.Enabled = enabled;
            o.Browser.Enabled = browserEnabled;
        });

        Assert.AreEqual(0, config.GetProperty("features").GetInt32());
    }

    [TestMethod]
    public void DirectTransport_ListsTheBrowserExporters()
    {
        var config = Render(o =>
        {
            LibraryDefaults(o);
            o.AddOtlpExporter("http://collector.test:4318", e =>
            {
                e.Protocol = BelemetryOtlpProtocol.HttpJson;
                e.Compression = BelemetryCompression.Gzip;
                e.Headers["x-api-key"] = "k";
                e.TracesEndpoint = new Uri("http://traces.test/custom/traces");
            });
            o.AddOtlpExporter("http://internal:4318", e => e.BrowserEndpoint = new Uri("https://public.test/otlp"));
            o.AddOtlpExporter("http://server-only:4318", e => e.IncludeInBrowser = false);
            o.AddOtlpExporter("http://metrics-only:4318", e => e.Signals = BelemetrySignals.Metrics);
            o.AddAzureMonitorExporter(ConnectionString, a =>
            {
                a.MaskIp = false;
                a.Compression = BelemetryCompression.Gzip;
                a.Signals = BelemetrySignals.Logs | BelemetrySignals.Metrics;
            });
            o.AddAzureMonitorExporter(ConnectionString, a => a.Signals = BelemetrySignals.Metrics);
            o.AddAzureMonitorExporter(ConnectionString, a => a.AccessTokenProvider = _ => ValueTask.FromResult<string?>("token"));
            o.AddConsoleExporter();
        });

        var exporters = config.GetProperty("exporters").EnumerateArray().ToList();
        CollectionAssert.AreEqual(new[] { "otlp", "otlp", "azureMonitor", "console" }, exporters.Select(e => e.GetProperty("type").GetString()).ToArray(),
                                  "Server-only, metrics-only and Entra ID exporters stay on the server.");

        var otlp = exporters[0];
        AssertKeys(otlp, "type", "endpoint", "tracesEndpoint", "protocol", "headers", "compression", "signals");
        Assert.AreEqual(3, otlp.GetProperty("signals").GetInt32(), "Traces and logs; metrics never come from the browser.");
        Assert.AreEqual("http://collector.test:4318/", otlp.GetProperty("endpoint").GetString());
        Assert.AreEqual("http://traces.test/custom/traces", otlp.GetProperty("tracesEndpoint").GetString());
        Assert.AreEqual("http/json", otlp.GetProperty("protocol").GetString());
        Assert.AreEqual("gzip", otlp.GetProperty("compression").GetString());
        Assert.AreEqual("k", otlp.GetProperty("headers").GetProperty("x-api-key").GetString());

        var browserEndpoint = exporters[1];
        AssertKeys(browserEndpoint, "type", "endpoint", "protocol", "compression", "signals");
        Assert.AreEqual("https://public.test/otlp", browserEndpoint.GetProperty("endpoint").GetString());
        Assert.AreEqual("http/protobuf", browserEndpoint.GetProperty("protocol").GetString());
        Assert.AreEqual("none", browserEndpoint.GetProperty("compression").GetString());

        var azure = exporters[2];
        AssertKeys(azure, "type", "connectionString", "maskIp", "compression", "signals");
        Assert.AreEqual(ConnectionString, azure.GetProperty("connectionString").GetString());
        Assert.IsFalse(azure.GetProperty("maskIp").GetBoolean());
        Assert.AreEqual("gzip", azure.GetProperty("compression").GetString());
        Assert.AreEqual(2, azure.GetProperty("signals").GetInt32());

        AssertKeys(exporters[3], "type");
    }

    [TestMethod]
    public void SentryExporters_ReachTheBrowser_WithThePublicDsnOnly()
    {
        var config = Render(o =>
        {
            LibraryDefaults(o);
            o.AddSentryExporter("https://abc123:s3cr3t@o1.ingest.sentry.io/42");
            o.AddSentryExporter("https://def456@o1.ingest.sentry.io/43", s =>
            {
                s.Release = " web@9 ";
                s.MinimumEventLevel = Microsoft.Extensions.Logging.LogLevel.Trace;
                s.MaskIp = false;
                s.Compression = BelemetryCompression.Gzip;
            });
            o.AddSentryExporter("https://ghi789@o1.ingest.sentry.io/44", s => s.IncludeInBrowser = false);
            o.AddSentryExporter("not a dsn");
        }, webHost: true);

        var exporters = config.GetProperty("exporters").EnumerateArray().ToList();
        Assert.HasCount(2, exporters, "One stays on the server, and an invalid DSN has no exporter.");

        var first = exporters[0];
        AssertKeys(first, "type", "compression", "maskIp", "dsn", "minimumSeverity");
        Assert.AreEqual("sentry", first.GetProperty("type").GetString());
        Assert.AreEqual("https://abc123@o1.ingest.sentry.io/42", first.GetProperty("dsn").GetString(), "A legacy secret key never reaches the page.");
        Assert.AreEqual(17, first.GetProperty("minimumSeverity").GetInt32());
        Assert.IsTrue(first.GetProperty("maskIp").GetBoolean());
        Assert.AreEqual("none", first.GetProperty("compression").GetString());
        Assert.DoesNotContain("s3cr3t", config.GetRawText());

        var second = exporters[1];
        Assert.AreEqual("web@9", second.GetProperty("release").GetString());
        Assert.AreEqual(0, second.GetProperty("minimumSeverity").GetInt32(), "Everything: absent would mean the script's default (errors).");
        Assert.IsFalse(second.GetProperty("maskIp").GetBoolean());
        Assert.AreEqual("gzip", second.GetProperty("compression").GetString());

        // A WebAssembly app's .NET pipeline posts through fetch too: the script does not trace its exports.
        var options = new BelemetryOptions();
        TestHost.ApplyTestDefaults(options);
        options.AddSentryExporter("https://abc123@o1.ingest.sentry.io/42");
        var wasm = BelemetryBrowserConfigFactory.Create(new BelemetrySettings(options, new BelemetryHostDetection(false), isBrowser: true));
        CollectionAssert.Contains(wasm.Dependencies.IgnoreUrls, Regex.Escape("https://o1.ingest.sentry.io/api/42/envelope/"));
    }

    [TestMethod]
    public void BoundLists_AreDeduplicated_WhereADuplicateWouldChangeBehavior()
    {
        // A configuration binder appends to a list's defaults: "InteractionEvents": ["click", "submit"] yields click twice.
        var config = Render(o =>
        {
            LibraryDefaults(o);
            o.Browser.InteractionEvents.AddRange(["click", "Submit"]);
            o.Browser.ConsoleLevels.AddRange(["error", "info"]);
        });

        CollectionAssert.AreEqual(new[] { "click", "Submit" }, Strings(config.GetProperty("interactions").GetProperty("events")));
        CollectionAssert.AreEqual(new[] { "error", "warn", "info" }, Strings(config.GetProperty("logs").GetProperty("consoleLevels")));
    }

    [TestMethod]
    public void GrpcExporter_ReachesTheBrowserOnlyThroughAnHttpBrowserEndpoint()
    {
        var config = Render(o =>
        {
            LibraryDefaults(o);
            o.AddOtlpExporter("https://aspire.test:21031", e => e.Protocol = BelemetryOtlpProtocol.Grpc);
            o.AddOtlpExporter("https://aspire.test:21031", e =>
            {
                e.Protocol = BelemetryOtlpProtocol.Grpc;
                e.BrowserEndpoint = new Uri("https://aspire.test:21032");
            });
        });

        var exporters = config.GetProperty("exporters").EnumerateArray().ToList();
        Assert.HasCount(1, exporters, "A page cannot speak gRPC: without a BrowserEndpoint the exporter stays on the server.");

        // In WebAssembly the .NET pipeline cannot speak gRPC either: the exporter becomes OTLP/HTTP to its absolute
        // BrowserEndpoint, and one without is dropped with a warning.
        var options = new BelemetryOptions();
        TestHost.ApplyTestDefaults(options);
        options.AddOtlpExporter("https://aspire.test:21031", e => e.Protocol = BelemetryOtlpProtocol.Grpc);
        options.AddOtlpExporter("https://aspire.test:21031", e =>
        {
            e.Protocol = BelemetryOtlpProtocol.Grpc;
            e.BrowserEndpoint = new Uri("https://aspire.test:21032");
            e.TracesEndpoint = new Uri("https://aspire.test:21031");
        });
        options.AddOtlpExporter("https://aspire.test:21031", e =>
        {
            e.Protocol = BelemetryOtlpProtocol.Grpc;
            e.BrowserEndpoint = new Uri("/otlp", UriKind.Relative);
        });
        var wasm = new BelemetrySettings(options, new BelemetryHostDetection(false), isBrowser: true);

        var kept = wasm.OtlpExporters.Single();
        Assert.AreEqual(BelemetryOtlpProtocol.HttpProtobuf, kept.Protocol);
        Assert.AreEqual(new Uri("https://aspire.test:21032"), kept.Endpoint);
        Assert.IsNull(kept.TracesEndpoint, "A per-signal gRPC address means nothing over HTTP to another host.");
        Assert.HasCount(1, wasm.StartupWarnings);
        StringAssert.Contains(wasm.StartupWarnings[0], "gRPC");
        var wasmConfig = BelemetryBrowserConfigFactory.Create(wasm);
        Assert.AreEqual("https://aspire.test:21032/", wasmConfig.Exporters.Single().Endpoint);
        Assert.AreEqual("http/protobuf", wasmConfig.Exporters.Single().Protocol);
        Assert.AreEqual("https://aspire.test:21032/", exporters[0].GetProperty("endpoint").GetString());
        Assert.AreEqual("http/protobuf", exporters[0].GetProperty("protocol").GetString());

        var ignored = Strings(config.GetProperty("dependencies").GetProperty("ignoreUrls"));
        Assert.IsTrue(ignored.Any(u => u.Contains("TraceService/Export")), "The gRPC method URLs are export traffic too.");
    }

    [TestMethod]
    public void ConsoleExporter_CanStayOnTheServer()
    {
        var config = Render(o =>
        {
            LibraryDefaults(o);
            o.AddConsoleExporter(c => c.IncludeInBrowser = false);
        });

        Assert.AreEqual(0, config.GetProperty("exporters").GetArrayLength());
    }

    [TestMethod]
    [DataRow(BelemetryBrowserTransport.Relay, BelemetryHostKind.Auto)]
    [DataRow(BelemetryBrowserTransport.Auto, BelemetryHostKind.Hybrid)]
    public void RelayTransport_OmitsTheExporters(BelemetryBrowserTransport transport, BelemetryHostKind host)
    {
        var config = Render(o =>
        {
            LibraryDefaults(o);
            o.Host = host;
            o.Browser.Transport = transport;
            o.AddOtlpExporter("http://collector.test:4318");
            o.AddAzureMonitorExporter(ConnectionString);
            o.AddConsoleExporter();
        });

        Assert.AreEqual("relay", config.GetProperty("transport").GetString());
        Assert.AreEqual(0, config.GetProperty("exporters").GetArrayLength());
    }

    [TestMethod]
    [DataRow(BelemetryBrowserTransport.Direct)]
    [DataRow(BelemetryBrowserTransport.Relay)]
    public void ExporterUrls_AreIgnoredByTheFetchInstrumentation(BelemetryBrowserTransport transport)
    {
        var config = Render(o =>
        {
            LibraryDefaults(o);
            o.Browser.Transport = transport;
            o.AddOtlpExporter("http://collector.test:4318", e =>
            {
                e.LogsEndpoint = new Uri("http://logs.test/ingest");
                e.BrowserEndpoint = new Uri("https://public.test/otlp");
            });
            o.AddAzureMonitorExporter(ConnectionString);
            o.AddAzureMonitorExporter("not a connection string");
        });

        var ignore = Strings(config.GetProperty("dependencies").GetProperty("ignoreUrls"));
        var expected = new[]
        {
            "/_framework/", "/_blazor", "/_content/",
            Regex.Escape("http://collector.test:4318/v1/traces"),
            Regex.Escape("http://logs.test/ingest"),
            Regex.Escape("http://collector.test:4318/v1/metrics"),
            Regex.Escape("https://public.test/otlp"),
            Regex.Escape("https://westeurope-5.in.applicationinsights.azure.com/"),
            Regex.Escape("https://westeurope.livediagnostics.monitor.azure.com/"),
        };
        CollectionAssert.AreEqual(expected, ignore, string.Join(" | ", ignore));
        Assert.IsTrue(Regex.IsMatch("http://collector.test:4318/v1/traces", ignore[3]));
    }

    [TestMethod]
    public void Json_IsCamelCase_AndOmitsNulls()
    {
        var settings = TestHost.CreateSettings(LibraryDefaults);
        var json = BelemetryBrowserConfigFactory.ToJson(BelemetryBrowserConfigFactory.Create(settings));

        Assert.DoesNotContain("null", json);
        Assert.IsFalse(Regex.IsMatch(json, "\"[A-Z][A-Za-z]*\":"), json);

        var element = BelemetryBrowserConfigFactory.ToElement(BelemetryBrowserConfigFactory.Create(settings));
        Assert.AreEqual(json, element.GetRawText());
    }

    [TestMethod]
    public void ServerHost_NeverPublishesTheExporterHeaders_OnlyTheBrowserHeaders()
    {
        // A server renders this configuration into every page it serves: its own headers (server configuration, an
        // API key, the Aspire dashboard's key) must not be in it.
        var settings = TestHost.CreateSettings(o =>
        {
            LibraryDefaults(o);
            o.AddOtlpExporter("https://otel.test", e =>
            {
                e.Headers["x-api-key"] = "server-secret";
                e.Headers["x-shared"] = "server";
                e.BrowserHeaders["x-ingest-key"] = "public";
                e.BrowserHeaders["x-shared"] = "browser";
            });
            o.AddOtlpExporter("https://other.test", e => e.Headers["x-api-key"] = "server-secret-2");
        }, webHost: true);

        var json = BelemetryBrowserConfigFactory.ToJson(BelemetryBrowserConfigFactory.Create(settings));
        Assert.DoesNotContain("server-secret", json);

        var exporters = BelemetryBrowserConfigFactory.Create(settings).Exporters;
        CollectionAssert.AreEquivalent(new Dictionary<string, string> { ["x-ingest-key"] = "public", ["x-shared"] = "browser" }, exporters[0].Headers);
        Assert.IsNull(exporters[1].Headers);

        var warning = settings.StartupWarnings.Single();
        StringAssert.Contains(warning, "https://other.test");
        StringAssert.Contains(warning, "BrowserHeaders");
    }

    [TestMethod]
    [DataRow(false, DisplayName = "Hybrid")]
    [DataRow(true, DisplayName = "WebAssembly")]
    public void ClientHosts_SendTheExporterHeaders_WithTheBrowserHeadersOnTop(bool isBrowser)
    {
        // The configuration of a WebAssembly or Hybrid app is on the device already; nothing new is exposed.
        var options = new BelemetryOptions();
        TestHost.ApplyTestDefaults(options);
        options.Browser.Transport = BelemetryBrowserTransport.Direct;
        options.AddOtlpExporter("https://otel.test", e =>
        {
            e.Headers["x-api-key"] = "k";
            e.Headers["x-shared"] = "dotnet";
            e.BrowserHeaders["x-shared"] = "browser";
        });
        var settings = new BelemetrySettings(options, new BelemetryHostDetection(false), isBrowser);

        var headers = BelemetryBrowserConfigFactory.Create(settings).Exporters.Single().Headers;

        CollectionAssert.AreEquivalent(new Dictionary<string, string> { ["x-api-key"] = "k", ["x-shared"] = "browser" }, headers);
        Assert.IsEmpty(settings.StartupWarnings);
    }

    [TestMethod]
    public void ServerHost_PublishesNoExporterEndpointsToIgnore()
    {
        // A server's exporters never go through the page's fetch, and an internal collector's address is nobody's
        // business; the script recognizes the URLs of the exporters it is given on its own.
        var config = Render(o =>
        {
            LibraryDefaults(o);
            o.AddOtlpExporter("http://otel-collector.internal:4318", e => e.IncludeInBrowser = false);
            o.AddOtlpExporter("https://public.test");
            o.AddAzureMonitorExporter(ConnectionString, a => a.IncludeInBrowser = false);
        }, webHost: true);

        Assert.DoesNotContain("otel-collector.internal", config.GetRawText());
        Assert.DoesNotContain("livediagnostics", config.GetRawText());
        CollectionAssert.AreEqual(new[] { "/_framework/", "/_blazor", "/_content/" }, Strings(config.GetProperty("dependencies").GetProperty("ignoreUrls")));
        Assert.AreEqual("https://public.test/", config.GetProperty("exporters")[0].GetProperty("endpoint").GetString());
    }

    [TestMethod]
    public void ServerHost_DoesNotWarn_WhenTheHeadersNeverReachThePage()
    {
        var settings = TestHost.CreateSettings(o =>
        {
            LibraryDefaults(o);
            o.AddOtlpExporter("https://a.test", e => { e.Headers["k"] = "v"; e.IncludeInBrowser = false; });
            o.AddOtlpExporter("http://localhost:4317", e => { e.Headers["k"] = "v"; e.Protocol = BelemetryOtlpProtocol.Grpc; });
            o.AddOtlpExporter("https://c.test", e => { e.Headers["k"] = "v"; e.BrowserHeaders["k"] = "public"; });
            o.AddOtlpExporter("https://metrics.test", e => { e.Headers["k"] = "v"; e.Signals = BelemetrySignals.Metrics; });
        }, webHost: true);

        Assert.IsEmpty(settings.StartupWarnings, string.Join(" | ", settings.StartupWarnings));
        Assert.IsFalse(BelemetryBrowserConfigFactory.Create(settings).Exporters.Any(e => e.Endpoint == "https://metrics.test/"), "A metrics-only exporter is not handed to the page.");

        var relay = TestHost.CreateSettings(o =>
        {
            LibraryDefaults(o);
            o.Browser.Transport = BelemetryBrowserTransport.Relay;
            o.AddOtlpExporter("https://a.test", e => e.Headers["k"] = "v");
        }, webHost: true);
        Assert.IsEmpty(relay.StartupWarnings, "With the Relay transport the page exports nothing itself.");
    }

    [TestMethod]
    public void ServerHost_NeverPublishesTheEndpointsUserInfo_AndWarnsWithoutRepeatingIt()
    {
        // The user info of an endpoint is a credential, as the exporter's Headers are; every visitor could read it.
        var settings = TestHost.CreateSettings(o =>
        {
            LibraryDefaults(o);
            o.AddOtlpExporter("https://user:base-secret@collector.test:4318", e => e.Headers["x-api-key"] = "header-secret");
            o.AddOtlpExporter("https://plain.test", e =>
            {
                e.TracesEndpoint = new Uri("https://u:traces-secret@traces.test/otlp/v1/traces?tenant=a");
                e.LogsEndpoint = new Uri("https://:logs-secret@logs.test/otlp/v1/logs");
                e.MetricsEndpoint = new Uri("https://u:metrics-secret@metrics.test/v1/metrics");
            });
            o.AddOtlpExporter("http://u:grpc-secret@collector.internal:4317", e =>
            {
                e.Protocol = BelemetryOtlpProtocol.Grpc;
                e.BrowserEndpoint = new Uri("https://browser-secret@public.test/otlp");
            });
        }, webHost: true);

        var json = BelemetryBrowserConfigFactory.ToJson(BelemetryBrowserConfigFactory.Create(settings));
        foreach (var secret in new[] { "base-secret", "header-secret", "traces-secret", "logs-secret", "metrics-secret", "grpc-secret", "browser-secret", "@" })
        {
            Assert.DoesNotContain(secret, json);
        }

        var exporters = BelemetryBrowserConfigFactory.Create(settings).Exporters;
        Assert.AreEqual("https://collector.test:4318/", exporters[0].Endpoint);
        Assert.AreEqual("https://plain.test/", exporters[1].Endpoint);
        Assert.AreEqual("https://traces.test/otlp/v1/traces?tenant=a", exporters[1].TracesEndpoint);
        Assert.AreEqual("https://logs.test/otlp/v1/logs", exporters[1].LogsEndpoint);
        Assert.AreEqual("https://public.test/otlp", exporters[2].Endpoint);

        // One for the first exporter's Headers, one per exporter for the user info; none repeats a credential.
        var warnings = settings.StartupWarnings;
        Assert.HasCount(4, warnings, string.Join(" | ", warnings));
        Assert.IsFalse(warnings.Any(w => w.Contains("secret", StringComparison.Ordinal) || w.Contains('@', StringComparison.Ordinal)), string.Join(" | ", warnings));
        var userInfo = warnings.Where(w => w.Contains("user info", StringComparison.Ordinal)).ToArray();
        Assert.HasCount(3, userInfo);
        StringAssert.Contains(userInfo[0], "#0 to https://collector.test:4318/");
        StringAssert.Contains(userInfo[1], "#1 to https://plain.test/");
        StringAssert.Contains(userInfo[2], "#2 to https://public.test/otlp");
        StringAssert.Contains(userInfo[0], "Authorization");
        StringAssert.Contains(warnings.Single(w => w.Contains("has Headers", StringComparison.Ordinal)), "#0 to https://collector.test:4318/");
    }

    [TestMethod]
    public void ServerHost_DoesNotWarn_WhenTheUserInfoNeverReachesThePage()
    {
        var settings = TestHost.CreateSettings(o =>
        {
            LibraryDefaults(o);
            o.AddOtlpExporter("https://u:pw-7f3a@a.test", e => e.IncludeInBrowser = false);
            o.AddOtlpExporter("http://u:pw-7f3a@localhost:4317", e => e.Protocol = BelemetryOtlpProtocol.Grpc);
            o.AddOtlpExporter("https://u:pw-7f3a@metrics.test", e => e.Signals = BelemetrySignals.Metrics);
            o.AddOtlpExporter("https://plain.test", e =>
            {
                // Endpoints the page never uses: metrics, a signal the exporter does not send, and the internal
                // addresses behind a BrowserEndpoint.
                e.MetricsEndpoint = new Uri("https://u:pw-7f3a@metrics.test/v1/metrics");
                e.Signals = BelemetrySignals.Traces | BelemetrySignals.Metrics;
                e.LogsEndpoint = new Uri("https://u:pw-7f3a@logs.test/v1/logs");
            });
            o.AddOtlpExporter("https://u:pw-7f3a@internal.test", e =>
            {
                e.TracesEndpoint = new Uri("https://u:pw-7f3a@internal.test/v1/traces");
                e.BrowserEndpoint = new Uri("/otlp", UriKind.Relative);
            });
        }, webHost: true);

        Assert.IsEmpty(settings.StartupWarnings, string.Join(" | ", settings.StartupWarnings));
        Assert.DoesNotContain("pw-7f3a", BelemetryBrowserConfigFactory.ToJson(BelemetryBrowserConfigFactory.Create(settings)));

        var relay = TestHost.CreateSettings(o =>
        {
            LibraryDefaults(o);
            o.Browser.Transport = BelemetryBrowserTransport.Relay;
            o.AddOtlpExporter("https://u:pw-7f3a@a.test");
        }, webHost: true);
        Assert.IsEmpty(relay.StartupWarnings, "With the Relay transport the page exports nothing itself.");
    }

    [TestMethod]
    [DataRow(false, DisplayName = "Hybrid")]
    [DataRow(true, DisplayName = "WebAssembly")]
    public void ClientHosts_HandTheScriptTheEndpointsWithoutUserInfo(bool isBrowser)
    {
        // The configuration is on the device already, but a page cannot use the user info: fetch refuses a URL with
        // credentials. The .NET side keeps its own endpoints as configured.
        var options = new BelemetryOptions();
        TestHost.ApplyTestDefaults(options);
        options.Browser.Transport = BelemetryBrowserTransport.Direct;
        options.AddOtlpExporter("https://user:pw-7f3a@otel.test", e => e.MetricsEndpoint = new Uri("https://user:pw-7f3a@metrics.test/v1/metrics"));
        var settings = new BelemetrySettings(options, new BelemetryHostDetection(false), isBrowser);

        var config = BelemetryBrowserConfigFactory.Create(settings);

        Assert.AreEqual("https://otel.test/", config.Exporters.Single().Endpoint);
        Assert.DoesNotContain("pw-7f3a", BelemetryBrowserConfigFactory.ToJson(config));
        CollectionAssert.IsSubsetOf(new[] { Regex.Escape("https://otel.test/v1/traces"), Regex.Escape("https://metrics.test/v1/metrics") }, config.Dependencies.IgnoreUrls);
        Assert.AreEqual(new Uri("https://user:pw-7f3a@otel.test"), settings.OtlpExporters.Single().Endpoint);
        Assert.IsEmpty(settings.StartupWarnings);
    }

    [TestMethod]
    public void ServerHost_PublishesTheIgnoredUrlsWithoutUserInfo()
    {
        // An endpoint copied into IgnoreUrls brings its credential along; the patterns are kept otherwise.
        var settings = TestHost.CreateSettings(o =>
        {
            LibraryDefaults(o);
            o.Browser.IgnoreUrls.Add(@"^https://user:pw-7f3a@collector\.test(:\d+)?/");
            o.Browser.IgnoreUrls.Add(@"/api/users/\w+@example\.com");
        }, webHost: true);

        var config = BelemetryBrowserConfigFactory.Create(settings);

        Assert.DoesNotContain("pw-7f3a", BelemetryBrowserConfigFactory.ToJson(config));
        CollectionAssert.IsSubsetOf(new[] { "/_framework/", @"^https://collector\.test(:\d+)?/", @"/api/users/\w+@example\.com" }, config.Dependencies.IgnoreUrls);
        Assert.AreEqual(@"^https://user:pw-7f3a@collector\.test(:\d+)?/", settings.Options.Browser.IgnoreUrls[^2], "The options keep what was configured.");
    }
}
