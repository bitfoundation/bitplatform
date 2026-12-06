using System.Diagnostics.Metrics;
using Google.Protobuf;
using Microsoft.Extensions.Logging;
using OpenTelemetry.Proto.Collector.Logs.V1;
using OpenTelemetry.Proto.Collector.Trace.V1;

namespace Bit.Belemetry.Tests.Pipeline;

[TestClass]
public class BelemetryPipelineTests
{
    private static BelemetryLogRecord Log(string body, BelemetryFeatures feature) => new() { Body = body, Feature = feature, TimeUnixNano = Records.Start };

    [TestMethod]
    public async Task Undecided_RecordsAreHeld_ThenReleasedOrDroppedOnDecision()
    {
        await using var host = TestHost.Create(consentDefault: BelemetryFeatures.Errors);
        var pipeline = host.Pipeline;

        Assert.IsTrue(pipeline.CanRecord(BelemetryFeatures.Errors));
        Assert.IsFalse(pipeline.CanRecord(BelemetryFeatures.Logs));
        Assert.IsTrue(pipeline.CanRecord(BelemetryFeatures.Logs, allowPending: true));

        pipeline.Enqueue(Log("error", BelemetryFeatures.Errors));
        pipeline.Enqueue(Log("log", BelemetryFeatures.Logs));
        pipeline.Enqueue(Log("event", BelemetryFeatures.Events));
        pipeline.Enqueue(Records.Span());

        await host.FlushAsync();
        Assert.AreEqual("error", host.Memory.Logs.Single().Body, "The default grant is sent right away; the rest is held.");
        Assert.IsEmpty(host.Memory.Spans);

        host.Consent.Decide(BelemetryFeatures.Errors | BelemetryFeatures.Logs | BelemetryFeatures.Traces);

        await host.FlushAsync();
        CollectionAssert.AreEquivalent(new[] { "error", "log" }, host.Memory.Logs.Select(l => l.Body).ToArray());
        Assert.HasCount(1, host.Memory.Spans);

        // After the decision, records of features not granted are not even held.
        pipeline.Enqueue(Log("event2", BelemetryFeatures.Events));
        Assert.IsFalse(pipeline.CanRecord(BelemetryFeatures.Events, allowPending: true));
        await host.FlushAsync();
        Assert.HasCount(2, host.Memory.Logs);
    }

    [TestMethod]
    public async Task DecidingNothing_DropsEverythingHeld()
    {
        await using var host = TestHost.Create(consentDefault: BelemetryFeatures.None);
        host.Pipeline.Enqueue(Log("a", BelemetryFeatures.Logs));
        host.Pipeline.Enqueue(Records.Span());

        host.Consent.Decide(BelemetryFeatures.None);
        host.Consent.Decide(BelemetryFeatures.All);

        await host.FlushAsync();
        Assert.IsEmpty(host.Memory.Logs);
        Assert.IsEmpty(host.Memory.Spans);
    }

    [TestMethod]
    public async Task PendingLimit_KeepsTheNewest()
    {
        await using var host = TestHost.Create(o => o.Consent.PendingLimit = 3, BelemetryFeatures.None);
        for (var i = 0; i < 5; i++) host.Pipeline.Enqueue(Log("m" + i, BelemetryFeatures.Logs));

        host.Consent.Decide(BelemetryFeatures.Logs);

        await host.FlushAsync();
        CollectionAssert.AreEqual(new[] { "m2", "m3", "m4" }, host.Memory.Logs.Select(l => l.Body).ToArray());
    }

    [TestMethod]
    public async Task Revoking_PurgesQueuedRecords()
    {
        await using var host = TestHost.Create(consentDefault: BelemetryFeatures.None);
        host.Consent.Decide(BelemetryFeatures.Logs | BelemetryFeatures.Errors);

        host.Pipeline.Enqueue(Log("log", BelemetryFeatures.Logs));
        host.Pipeline.Enqueue(Log("error", BelemetryFeatures.Errors));

        host.Consent.Decide(BelemetryFeatures.Errors);

        await host.FlushAsync();
        Assert.AreEqual("error", host.Memory.Logs.Single().Body);
    }

    [TestMethod]
    public async Task RelayedRecords_CarryTheConfiguredSessionSampleRatio()
    {
        await using var host = TestHost.Create(o =>
        {
            o.Browser.Transport = BelemetryBrowserTransport.Relay;
            o.Browser.SessionSampleRatio = 0.25;
        });

        host.Pipeline.Relay(new BelemetryRelayBatch
        {
            Logs = [new BelemetryRelayLog { Body = "click", EventName = "browser.user_interaction", Feature = (int)BelemetryFeatures.Interactions }],
            Spans = [new BelemetryRelaySpan { TraceId = Records.TraceId, SpanId = Records.SpanId, Name = "GET", Kind = 3, Feature = (int)BelemetryFeatures.Dependencies }],
        });
        host.Pipeline.Enqueue(Log("log", BelemetryFeatures.Logs));
        await host.FlushAsync();

        Assert.AreEqual(0.25, host.Memory.Logs.Single(l => l.Body == "click").SamplingRatio, "The page kept its session at the configured ratio.");
        Assert.AreEqual(0.25, host.Memory.Spans.Single().SamplingRatio);
        Assert.AreEqual(1, host.Memory.Logs.Single(l => l.Body == "log").SamplingRatio, ".NET logs are not sampled.");
    }

    private static BelemetryRelayBatch RelayBatch(double? sessionRatio, params string?[] sessionIds)
    {
        // As the page sends it (the wire contract): a page view per session id, and a fetch span for the first.
        static string Attributes(string? id) => id is null ? "{}" : $$"""{ "session.id": "{{id}}" }""";
        var logs = string.Join(",", sessionIds.Select((id, i) =>
            $$"""{ "time": 1700000000000, "severityNumber": 9, "body": "view-{{i}}", "eventName": "browser.page_view", "attributes": {{Attributes(id)}}, "scope": "s", "feature": 2 }"""));
        var ratio = sessionRatio is { } r ? $$""", "sessionRatio": {{r.ToString(System.Globalization.CultureInfo.InvariantCulture)}}""" : "";
        var json = $$"""
            { "resource": {}, "logs": [ {{logs}} ],
              "spans": [ { "traceId": "{{Records.TraceId}}", "spanId": "{{Records.SpanId}}", "name": "GET", "kind": 3, "startTime": 1700000000000, "endTime": 1700000000100,
                           "attributes": {{Attributes(sessionIds[0])}}, "status": { "code": 0 }, "events": [], "scope": "s", "feature": 16 } ]{{ratio}} }
            """;
        return JsonSerializer.Deserialize(json, BelemetryJsonContext.Default.BelemetryRelayBatch)!;
    }

    // Sessions isSessionSampled keeps at 0.25 (the first 32 bits below 2^30) and drops.
    private const string KeptSession = "0000000000000000000000000000000a";
    private const string DroppedSession = "f000000000000000000000000000000a";

    [TestMethod]
    public async Task RelayedRecords_CarryTheRatioThePageSampledAt_OutsideAServer()
    {
        // An Auto app: the server started the page with its ratio, and the WebAssembly pipeline it now relays to has its own.
        await using var host = TestHost.Create(o => o.Browser.Transport = BelemetryBrowserTransport.Relay);
        Assert.IsFalse(host.Settings.IsServer);

        host.Pipeline.Relay(RelayBatch(0.25, KeptSession));
        await host.FlushAsync();

        Assert.AreEqual(0.25, host.Memory.Logs.Single().SamplingRatio, "The page's, not the configured 1.");
        Assert.AreEqual(0.25, host.Memory.Spans.Single().SamplingRatio);
    }

    [TestMethod]
    public async Task OnAServer_ARelayedRecord_NeverCountsForMoreThanTheConfiguredRatioAllows()
    {
        await using var host = TestHost.Create(o =>
        {
            o.Host = BelemetryHostKind.Server;
            o.Browser.Transport = BelemetryBrowserTransport.Relay;
            o.Browser.SessionSampleRatio = 0.25;
        });

        host.Pipeline.Relay(RelayBatch(0.0001, KeptSession));
        host.Pipeline.Relay(RelayBatch(0.5, KeptSession));
        host.Pipeline.Relay(RelayBatch(null, KeptSession));
        await host.FlushAsync();

        CollectionAssert.AreEqual(new[] { 0.25, 0.5, 0.25 }, host.Memory.Logs.Select(l => l.SamplingRatio).ToArray(),
                                  "A page is untrusted on a server: a smaller ratio than the configured one is not taken, a larger one is.");
    }

    // As the page sends a record it sampled (the wire contract): a page view and a fetch span with their own ratio.
    private static BelemetryRelayBatch RecordSampledBatch(double sessionRatio, double? viewRatio, double? spanRatio)
    {
        static string Ratio(double? ratio) => ratio is { } r ? $$""", "samplingRatio": {{r.ToString(System.Globalization.CultureInfo.InvariantCulture)}}""" : "";
        var json = $$"""
            { "resource": {},
              "logs": [ { "time": 1700000000000, "severityNumber": 9, "body": "view", "eventName": "browser.page_view", "attributes": { "session.id": "{{KeptSession}}" },
                          "scope": "s", "feature": 2{{Ratio(viewRatio)}} } ],
              "spans": [ { "traceId": "{{Records.TraceId}}", "spanId": "{{Records.SpanId}}", "name": "GET", "kind": 3, "startTime": 1700000000000, "endTime": 1700000000100,
                           "attributes": { "session.id": "{{KeptSession}}" }, "status": { "code": 0 }, "events": [], "scope": "s", "feature": 16{{Ratio(spanRatio)}} } ],
              "sessionRatio": {{sessionRatio.ToString(System.Globalization.CultureInfo.InvariantCulture)}} }
            """;
        return JsonSerializer.Deserialize(json, BelemetryJsonContext.Default.BelemetryRelayBatch)!;
    }

    [TestMethod]
    public async Task RelayedRecords_CarryTheRatioThePageKeptEachAt_OutsideAServer()
    {
        await using var host = TestHost.Create(o => o.Browser.Transport = BelemetryBrowserTransport.Relay);

        // Record sampling: a page view kept at 0.1 of a session kept at 0.5, a call kept by a keep rule (its session's).
        host.Pipeline.Relay(RecordSampledBatch(0.5, viewRatio: 0.05, spanRatio: null));
        // Out of range: the session's.
        host.Pipeline.Relay(RecordSampledBatch(0.5, viewRatio: 0, spanRatio: 1.5));
        await host.FlushAsync();

        CollectionAssert.AreEqual(new[] { 0.05, 0.5 }, host.Memory.Logs.Select(l => l.SamplingRatio).ToArray());
        CollectionAssert.AreEqual(new[] { 0.5, 0.5 }, host.Memory.Spans.Select(s => s.SamplingRatio).ToArray());
    }

    [TestMethod]
    public async Task OnAServer_ARelayedRecord_NeverCountsForMoreThanTheConfiguredSessionAndRecordRatiosAllow()
    {
        await using var host = TestHost.Create(o =>
        {
            o.Host = BelemetryHostKind.Server;
            o.Browser.Transport = BelemetryBrowserTransport.Relay;
            o.Browser.SessionSampleRatio = 0.5;
            o.Browser.RecordSampleRatio = 0.2;
        });

        host.Pipeline.Relay(RecordSampledBatch(0.5, viewRatio: 0.001, spanRatio: 0.2));
        host.Pipeline.Relay(RecordSampledBatch(0.5, viewRatio: null, spanRatio: 1));
        await host.FlushAsync();

        CollectionAssert.AreEqual(new[] { 0.1, 0.5 }, host.Memory.Logs.Select(l => l.SamplingRatio).ToArray(),
                                  "A page is untrusted on a server: never below 0.5 * 0.2; without a ratio of its own, the session's.");
        CollectionAssert.AreEqual(new[] { 0.2, 1.0 }, host.Memory.Spans.Select(s => s.SamplingRatio).ToArray(), "A larger ratio is taken.");
    }

    [TestMethod]
    public async Task OnAServer_WithoutRecordSampling_ARelayedRecordCountsAtMostForItsSession()
    {
        await using var host = TestHost.Create(o =>
        {
            o.Host = BelemetryHostKind.Server;
            o.Browser.Transport = BelemetryBrowserTransport.Relay;
            o.Browser.SessionSampleRatio = 0.25;
        });

        host.Pipeline.Relay(RecordSampledBatch(0.25, viewRatio: 0.01, spanRatio: null));
        await host.FlushAsync();

        Assert.AreEqual(0.25, host.Memory.Logs.Single().SamplingRatio);
        Assert.AreEqual(0.25, host.Memory.Spans.Single().SamplingRatio);
    }

    [TestMethod]
    public async Task RelayedRecords_OfASessionTheRatioDoesNotKeep_AreDropped()
    {
        await using var host = TestHost.Create(o =>
        {
            o.Host = BelemetryHostKind.Server;
            o.Browser.Transport = BelemetryBrowserTransport.Relay;
            o.Browser.SessionSampleRatio = 0.25;
        });

        host.Pipeline.Relay(RelayBatch(null, DroppedSession, KeptSession, null));
        host.Pipeline.Relay(RelayBatch(null, DroppedSession));
        await host.FlushAsync();

        CollectionAssert.AreEqual(new[] { "view-1", "view-2" }, host.Memory.Logs.Select(l => l.Body).ToArray(),
                                  "The page did not sample the first session: its records would count four times. One without a session id is taken.");
        Assert.IsEmpty(host.Memory.Spans, "Both spans are of the session the ratio drops.");
        Assert.IsTrue(host.Memory.Logs.All(l => l.SamplingRatio == 0.25));
    }

    [TestMethod]
    public async Task Revoking_PurgesRelayedRecordsToo_AndTakesTheUserIdsOffWhatIsLeft()
    {
        await using var host = TestHost.Create(o => o.Browser.Transport = BelemetryBrowserTransport.Relay, consentDefault: BelemetryFeatures.None);
        host.Consent.Decide(BelemetryFeatures.All);
        host.Consent.SetContext("s-1", "pseudo-1", "user-1");

        host.Pipeline.Relay(new BelemetryRelayBatch { Logs = [new BelemetryRelayLog { Body = "click", Feature = (int)BelemetryFeatures.Interactions }] });
        host.Pipeline.Enqueue(Log("log", BelemetryFeatures.Logs));

        host.Consent.Decide(BelemetryFeatures.All & ~BelemetryFeatures.Interactions & ~BelemetryFeatures.UserTracking);
        await host.FlushAsync();

        var log = host.Memory.Logs.Single();
        Assert.AreEqual("log", log.Body, "A relayed record of a revoked feature is discarded like any other.");
        Assert.AreEqual("s-1", log.Attributes["session.id"]);
        Assert.IsFalse(log.Attributes.Contains("enduser.pseudo.id"));
        Assert.IsFalse(log.Attributes.Contains("user.id"));
    }

    [TestMethod]
    public async Task BeforeADecision_TheBrowsersNarrowerGrant_IsAdopted()
    {
        await using var host = TestHost.Create(consentDefault: BelemetryFeatures.All);
        var bridge = new BelemetryJsBridge(host.Settings, host.Pipeline, host.Consent, host.Services.GetRequiredService<BelemetryBrowserBridgeRegistry>());

        bridge.Apply(new BelemetryJsContext { Consent = (int)(BelemetryFeatures.All & ~BelemetryFeatures.Analytics), Decided = false });

        Assert.IsFalse(host.Pipeline.CanRecord(BelemetryFeatures.Events), "Global Privacy Control took the analytics features away in the page.");
        Assert.IsTrue(host.Pipeline.CanRecord(BelemetryFeatures.Errors));
        Assert.IsFalse(host.Consent.IsDecided);

        host.Consent.Decide(BelemetryFeatures.Errors);
        bridge.Apply(new BelemetryJsContext { Consent = (int)BelemetryFeatures.None, Decided = false });

        Assert.IsTrue(host.Pipeline.CanRecord(BelemetryFeatures.Errors), "An undecided page does not undo a decision .NET already holds.");
    }

    [TestMethod]
    public async Task Server_CollectsNothingByDefault()
    {
        await using var host = TestHost.Create(o => o.Host = BelemetryHostKind.Server);
        host.StartLogging();

        Assert.IsTrue(host.Settings.IsServer);
        Assert.IsFalse(host.Settings.CollectDotnet);
        Assert.IsFalse(host.Pipeline.IsCollecting);
    }

    [TestMethod]
    public async Task Server_WithCollection_UsesServerFeaturesNotConsent()
    {
        await using var host = TestHost.Create(o =>
        {
            o.Host = BelemetryHostKind.Server;
            o.Server.CollectDotnetTelemetry = true;
            o.Server.Features = BelemetryFeatures.Errors | BelemetryFeatures.Logs;
        }, consentDefault: BelemetryFeatures.None);
        var logger = host.StartLogging().CreateLogger("MyApp");

        Assert.IsTrue(host.Pipeline.IsCollecting);
        Assert.IsTrue(host.Pipeline.CanRecord(BelemetryFeatures.Logs));
        Assert.IsFalse(host.Pipeline.CanRecord(BelemetryFeatures.Traces, allowPending: true));
        Assert.IsFalse(host.Pipeline.CanRecord(BelemetryFeatures.Events, allowPending: true));

        host.Consent.SetContext("session-1", null, null);
        logger.LogInformation("served");
        host.Pipeline.Enqueue(Records.Span());

        await host.FlushAsync();
        var log = host.Memory.Logs.Single();
        Assert.AreEqual("served", log.Body);
        Assert.IsFalse(log.Attributes.Contains("session.id"), "The process-wide server pipeline is not one user's session.");
        Assert.IsEmpty(host.Memory.Spans);

        // A user's consent decision does not purge operator telemetry.
        logger.LogInformation("second");
        host.Consent.Decide(BelemetryFeatures.None);
        await host.FlushAsync();
        Assert.HasCount(2, host.Memory.Logs);
    }

    [TestMethod]
    public async Task Relay_ConvertsValidatesAndMergesTheResource()
    {
        await using var host = TestHost.Create(consentDefault: BelemetryFeatures.None);

        var json = """
        {
          "resource": { "browser.language": "en-US", "telemetry.sdk.language": "webjs", "browser.mobile": false },
          "spans": [
            { "traceId": "0AF7651916CD43DD8448EB211C80319C", "spanId": "B7AD6B7169203331", "parentSpanId": "00f067aa0ba902b7", "name": "GET",
              "kind": 3, "startTime": 1700000000000.5, "endTime": 1700000000250.25,
              "attributes": { "http.request.method": "GET", "http.response.status_code": 200, "ratio": 0.5, "codes": [1, 2], "mixed": [1, 2.5], "flags": [true], "names": ["a", 1] },
              "status": { "code": 2, "message": "failed" },
              "events": [ { "name": "first-byte", "time": 1700000000100, "attributes": { "n": 1 } } ],
              "scope": "bit.belemetry.fetch", "feature": 16 },
            { "traceId": "00000000000000000000000000000000", "spanId": "b7ad6b7169203331", "name": "zero trace id" },
            { "traceId": "0af7651916cd43dd8448eb211c80319c", "spanId": "nothex!!nothex!!", "name": "bad span id" },
            { "traceId": "0af7651916cd43dd8448eb211c80319c", "spanId": "1111111111111111", "parentSpanId": "zz", "name": "", "kind": 9, "feature": 3,
              "startTime": 10, "endTime": 5 }
          ],
          "logs": [
            { "time": 1700000000000, "severityNumber": 9, "severityText": "INFO", "body": null, "eventName": "browser.page_view",
              "attributes": { "url.full": "https://app.test/p?token=abc" }, "traceId": "bad", "spanId": null, "scope": "bit.belemetry.page-views", "feature": 2 },
            { "time": 1, "severityNumber": 99, "feature": 0 }
          ]
        }
        """;
        var batch = JsonSerializer.Deserialize(json, BelemetryJsonContext.Default.BelemetryRelayBatch)!;

        host.Pipeline.Relay(batch);
        await host.FlushAsync();

        Assert.AreEqual("en-US", host.Memory.LastResource!.Attributes["browser.language"]);
        Assert.AreEqual("webjs", host.Memory.LastResource.Attributes["telemetry.sdk.language"], "The browser resource overlays the .NET one.");
        Assert.AreEqual("belemetry-tests", host.Memory.LastResource.ServiceName);

        var spans = host.Memory.Spans.ToList();
        Assert.HasCount(2, spans, "Spans with invalid ids are dropped.");

        var span = spans[0];
        Assert.AreEqual(Records.TraceId, span.TraceId);
        Assert.AreEqual(Records.SpanId, span.SpanId);
        Assert.AreEqual(Records.ParentSpanId, span.ParentSpanId);
        Assert.AreEqual(BelemetrySpanKind.Client, span.Kind);
        Assert.AreEqual(1_700_000_000_000_500_000L, span.StartTimeUnixNano);
        Assert.AreEqual(1_700_000_000_250_250_000L, span.EndTimeUnixNano);
        Assert.AreEqual(BelemetryStatusCode.Error, span.Status);
        Assert.AreEqual("failed", span.StatusMessage);
        Assert.AreEqual("bit.belemetry.fetch", span.Scope.Name);
        Assert.AreEqual(BelemetryFeatures.Dependencies, span.Feature);
        Assert.AreEqual(200L, span.Attributes["http.response.status_code"]);
        Assert.AreEqual(0.5, span.Attributes["ratio"]);
        CollectionAssert.AreEqual(new[] { 1L, 2L }, (long[])span.Attributes["codes"]!);
        CollectionAssert.AreEqual(new[] { 1.0, 2.5 }, (double[])span.Attributes["mixed"]!);
        CollectionAssert.AreEqual(new[] { true }, (bool[])span.Attributes["flags"]!);
        CollectionAssert.AreEqual(new[] { "a", "1" }, (string[])span.Attributes["names"]!);
        Assert.AreEqual("first-byte", span.Events.Single().Name);
        Assert.AreEqual(1_700_000_000_100_000_000L, span.Events[0].TimeUnixNano);
        Assert.AreEqual(1L, span.Events[0].Attributes["n"]);

        var fallback = spans[1];
        Assert.IsNull(fallback.ParentSpanId);
        Assert.AreEqual("span", fallback.Name);
        Assert.AreEqual(BelemetrySpanKind.Internal, fallback.Kind);
        Assert.AreEqual(BelemetryFeatures.Dependencies, fallback.Feature, "A feature that is not exactly one bit falls back.");
        Assert.AreEqual("bit.belemetry.browser", fallback.Scope.Name);
        Assert.AreEqual(fallback.StartTimeUnixNano, fallback.EndTimeUnixNano, "The end never precedes the start.");

        var logs = host.Memory.Logs.ToList();
        Assert.HasCount(2, logs);
        Assert.AreEqual(BelemetryFeatures.PageViews, logs[0].Feature);
        Assert.AreEqual("browser.page_view", logs[0].EventName);
        Assert.AreEqual(BelemetrySeverity.Info, logs[0].Severity);
        Assert.IsNull(logs[0].TraceId);
        Assert.AreEqual("https://app.test/p?token=REDACTED", logs[0].Attributes["url.full"], "Privacy rules apply to relayed records too.");
        Assert.AreEqual(BelemetryFeatures.Logs, logs[1].Feature);
        Assert.AreEqual(24, (int)logs[1].Severity);
    }

    [TestMethod]
    public async Task Relay_IsIgnoredWhenDisabled()
    {
        await using var host = TestHost.Create(o => o.Enabled = false);
        host.Pipeline.Relay(new BelemetryRelayBatch { Logs = [new BelemetryRelayLog { Body = "x", Feature = 128 }] });
        await host.FlushAsync();
        Assert.IsEmpty(host.Memory.Logs);
    }

    [TestMethod]
    public async Task DrainForUnload_SerializesQueuedRecordsForTheHttpExporters()
    {
        await using var host = TestHost.Create(o => o.AddOtlpExporter("http://collector.test:4318", e => e.Headers["x-key"] = "k"));
        host.Pipeline.Enqueue(Records.Span());
        host.Pipeline.Enqueue(Log("bye", BelemetryFeatures.Logs));

        var requests = host.Pipeline.DrainForUnload();

        Assert.HasCount(2, requests);
        var traces = requests.Single(r => r.Url == "http://collector.test:4318/v1/traces");
        var logs = requests.Single(r => r.Url == "http://collector.test:4318/v1/logs");
        Assert.AreEqual("otlp", traces.Exporter);
        Assert.AreEqual("application/x-protobuf", traces.ContentType);
        Assert.AreEqual("k", traces.Headers["x-key"]);
        Assert.AreEqual(Records.SpanId, Convert.ToHexString(ExportTraceServiceRequest.Parser.ParseFrom(traces.Body).ResourceSpans[0].ScopeSpans[0].Spans[0].SpanId.ToByteArray()).ToLowerInvariant());
        Assert.AreEqual("bye", ExportLogsServiceRequest.Parser.ParseFrom(logs.Body).ResourceLogs[0].ScopeLogs[0].LogRecords[0].Body.StringValue);

        // Drained records are gone: nothing is left for the regular exporters.
        await host.FlushAsync();
        Assert.IsEmpty(host.Memory.Logs);
        Assert.IsEmpty(host.Pipeline.DrainForUnload());

        // The request crosses to JS as camelCase JSON with a base64 body.
        var element = JsonSerializer.SerializeToElement(requests, BelemetryJsonContext.Default.ListBelemetryHttpRequest);
        var first = element[0];
        Assert.AreEqual(Convert.ToBase64String(requests[0].Body), first.GetProperty("body").GetString());
        Assert.AreEqual("otlp", first.GetProperty("exporter").GetString());
        Assert.IsTrue(first.TryGetProperty("contentType", out _));
        Assert.IsFalse(first.TryGetProperty("contentEncoding", out _));
    }

    [TestMethod]
    public async Task Processors_CanDropAndMutate()
    {
        var processor = new TestProcessor();
        await using var host = TestHost.Create(o =>
        {
            o.AddProcessor(new ThrowingProcessor());
            o.AddProcessor(processor);
        });

        host.Pipeline.Enqueue(Log("keep", BelemetryFeatures.Logs));
        host.Pipeline.Enqueue(Log("drop", BelemetryFeatures.Logs));
        host.Pipeline.Enqueue(Records.Span(name: "keep"));
        host.Pipeline.Enqueue(Records.Span(name: "drop"));

        await host.FlushAsync();
        var log = host.Memory.Logs.Single();
        Assert.AreEqual("keep", log.Body);
        Assert.AreEqual(true, log.Attributes["processed"]);
        var span = host.Memory.Spans.Single();
        Assert.AreEqual("keep", span.Name);
        Assert.AreEqual(true, span.Attributes["processed"]);
    }

    [TestMethod]
    public async Task AProcessorThatThrows_IsReportedOnce()
    {
        // Silently, a broken enrichment would look like data that is just not there.
        var capture = new CapturingLoggerProvider();
        await using var host = TestHost.Create(o => o.AddProcessor(new ThrowingProcessor()), configureServices: s => s.AddSingleton<ILoggerProvider>(capture));
        host.StartLogging();

        for (var i = 0; i < 5; i++) host.Pipeline.Enqueue(Log("kept", BelemetryFeatures.Logs));
        host.Pipeline.Enqueue(Records.Span());
        await host.FlushAsync();

        Assert.HasCount(5, host.Memory.Logs, "A record is kept when a processor throws on it.");
        var reports = capture.Entries.Where(e => e.Category == BelemetryLogger.DiagnosticsCategory && e.Message.Contains(nameof(ThrowingProcessor), StringComparison.Ordinal)).ToList();
        Assert.HasCount(1, reports);
        Assert.AreEqual(LogLevel.Warning, reports[0].Level);
    }

    [TestMethod]
    public async Task SelfTelemetry_CountsDropsAndExports_OnTheBitBelemetryMeter()
    {
        await using var host = TestHost.Create(o =>
        {
            o.Metrics.Meters.Add(BelemetrySelfTelemetry.MeterName);
            o.Batch.MaxQueueSize = 2;
            o.AddProcessor(new TestProcessor()); // drops "drop"
        });
        host.StartLogging();

        host.Pipeline.Enqueue(Log("drop", BelemetryFeatures.Logs));
        for (var i = 0; i < 3; i++) host.Pipeline.Enqueue(Log("x" + i, BelemetryFeatures.Logs));
        await host.FlushAsync();
        await host.FlushAsync(includeMetrics: true);

        long Value(string name, string key, string value) => host.Memory.Metrics.Last(m => m.Name == name).Points
            .Single(p => p.Attributes.GetString(key) == value).LongValue;
        Assert.AreEqual(1, Value("belemetry.records.dropped", "belemetry.reason", "filtered"));
        Assert.AreEqual(1, Value("belemetry.records.dropped", "belemetry.reason", "queue_full"));
        Assert.AreEqual(2, Value("belemetry.records.exported", "belemetry.outcome", "delivered"), "Counted inside the export, where other measurements are suppressed.");
        Assert.AreEqual("in-memory", host.Memory.Metrics.Last(m => m.Name == "belemetry.records.exported").Points[0].Attributes.GetString("belemetry.exporter"));
    }

    [TestMethod]
    public async Task APendingLimitOfZero_HoldsNothing_AndDoesNotThrow()
    {
        // It used to remove the first element of an empty list on the first undecided record.
        await using var host = TestHost.Create(o => o.Consent.PendingLimit = 0, consentDefault: BelemetryFeatures.None);

        host.Pipeline.Enqueue(Log("undecided", BelemetryFeatures.Logs));
        host.Consent.Decide(BelemetryFeatures.All);
        host.Pipeline.Enqueue(Log("decided", BelemetryFeatures.Logs));
        await host.FlushAsync();

        Assert.AreEqual("decided", host.Memory.Logs.Single().Body);
    }

    [TestMethod]
    public async Task MetricProcessors_CanDrop_AndMetricsNeedConsent()
    {
        using var meter = new Meter("Tests.Pipeline." + Guid.NewGuid().ToString("N"));
        await using var host = TestHost.Create(o =>
        {
            o.Metrics.Meters.Add(meter.Name);
            o.AddProcessor(new TestProcessor());
        }, consentDefault: BelemetryFeatures.None);
        host.StartLogging();

        var kept = meter.CreateCounter<int>("kept");
        kept.Add(1);
        meter.CreateCounter<int>("drop").Add(1);

        await host.Pipeline.FlushAsync(includeMetrics: true, CancellationToken.None);
        Assert.IsEmpty(host.Memory.Metrics, "No Metrics consent yet.");

        host.Consent.Decide(BelemetryFeatures.Metrics);
        kept.Add(1);
        await host.Pipeline.FlushAsync(includeMetrics: true, CancellationToken.None);

        var metric = host.Memory.Metrics.Single();
        Assert.AreEqual("kept", metric.Name);
        Assert.AreEqual(2L, metric.Points[0].LongValue);
        Assert.AreEqual(1L, metric.Points[0].DeltaLongValue, "Collected while not consented, so the deltas stay aligned.");
    }

    [TestMethod]
    public async Task MetricPointAttributes_GoThroughThePrivacyRules()
    {
        using var meter = new Meter("Tests.Pipeline." + Guid.NewGuid().ToString("N"));
        await using var host = TestHost.Create(o =>
        {
            o.Metrics.Meters.Add(meter.Name);
            o.Privacy.BlockedAttributes.Add("tenant.id");
        });
        host.StartLogging();

        meter.CreateCounter<int>("logins").Add(1,
            new KeyValuePair<string, object?>("user.email", "jane@example.com"),
            new KeyValuePair<string, object?>("api_key", "k-123"),
            new KeyValuePair<string, object?>("tenant.id", "t-1"));
        await host.FlushAsync(includeMetrics: true);

        var attributes = host.Memory.Metrics.Single().Points.Single().Attributes;
        Assert.AreEqual("[email]", attributes["user.email"]);
        Assert.AreEqual("REDACTED", attributes["api_key"]);
        Assert.IsFalse(attributes.Contains("tenant.id"));
    }

    [TestMethod]
    public async Task Enrichment_AddsSessionAndUserOnlyWithUserTracking()
    {
        await using var host = TestHost.Create(consentDefault: BelemetryFeatures.None);
        host.Consent.Decide(BelemetryFeatures.Logs);
        host.Consent.SetContext("s-1", "pseudo-1", "user-1");
        host.Pipeline.Enqueue(Log("a", BelemetryFeatures.Logs));

        host.Consent.Decide(BelemetryFeatures.Logs | BelemetryFeatures.UserTracking);
        host.Consent.SetContext(null, "pseudo-1", "user-1");
        host.Pipeline.Enqueue(Log("b", BelemetryFeatures.Logs));

        await host.FlushAsync();
        var logs = host.Memory.Logs.ToList();
        Assert.AreEqual("s-1", logs[0].Attributes["session.id"]);
        Assert.IsFalse(logs[0].Attributes.Contains("enduser.pseudo.id"));
        Assert.IsFalse(logs[0].Attributes.Contains("user.id"));
        Assert.AreEqual("s-1", logs[1].Attributes["session.id"]);
        Assert.AreEqual("pseudo-1", logs[1].Attributes["enduser.pseudo.id"]);
        Assert.AreEqual("user-1", logs[1].Attributes["user.id"]);

        host.Consent.Decide(BelemetryFeatures.Logs);
        Assert.IsNull(host.Consent.PseudoId, "Revoking UserTracking forgets the ids.");
        Assert.IsNull(host.Consent.UserId);
    }

    [TestMethod]
    public async Task Enrichment_DoesNotAddAnIdTheOperatorBlocked()
    {
        await using var host = TestHost.Create(o => o.Privacy.BlockedAttributes.Add("user.id"), consentDefault: BelemetryFeatures.None);
        host.Consent.Decide(BelemetryFeatures.Logs | BelemetryFeatures.UserTracking);
        host.Consent.SetContext("s-1", "pseudo-1", "user-1");
        host.Pipeline.Enqueue(Log("a", BelemetryFeatures.Logs));

        await host.FlushAsync();
        var log = host.Memory.Logs.Single();
        Assert.AreEqual("s-1", log.Attributes["session.id"]);
        Assert.AreEqual("pseudo-1", log.Attributes["enduser.pseudo.id"]);
        Assert.IsFalse(log.Attributes.Contains("user.id"));
    }

    [TestMethod]
    public async Task MaxQueueSize_DropsTheOldestOfTheSameSignal()
    {
        await using var host = TestHost.Create(o => o.Batch.MaxQueueSize = 2);
        for (var i = 0; i < 4; i++) host.Pipeline.Enqueue(Log("m" + i, BelemetryFeatures.Logs));
        host.Pipeline.Enqueue(Records.Span());

        await host.FlushAsync();
        CollectionAssert.AreEqual(new[] { "m2", "m3" }, host.Memory.Logs.Select(l => l.Body).ToArray());
        Assert.HasCount(1, host.Memory.Spans);
    }

    [TestMethod]
    public async Task Flush_SplitsIntoBatchesPerResource()
    {
        var batches = new List<BelemetryBatch>();
        await using var host = TestHost.Create(o => o.Batch.MaxBatchSize = 2);
        host.Memory.Exported += batches.Add;

        var other = new BelemetryResource(new BelemetryAttributes().Set("service.name", "browser"));
        host.Pipeline.Enqueue(Log("a", BelemetryFeatures.Logs));
        host.Pipeline.Enqueue(Log("b", BelemetryFeatures.Logs), other);
        host.Pipeline.Enqueue(Log("c", BelemetryFeatures.Logs));

        await host.FlushAsync();
        Assert.HasCount(3, host.Memory.Logs);
        Assert.IsTrue(batches.All(b => b.Logs.Count <= 2));
        Assert.IsTrue(batches.Any(b => b.Resource == other && b.Logs.Single().Body == "b"));
    }

    [TestMethod]
    public async Task Exports_RunSuppressed()
    {
        var exporter = new SuppressionProbe();
        await using var host = TestHost.Create(o => o.AddExporter(exporter));
        host.Pipeline.Enqueue(Log("a", BelemetryFeatures.Logs));

        await host.FlushAsync();
        Assert.IsTrue(exporter.SawSuppression);
        Assert.IsFalse(BelemetrySuppression.IsActive);
    }

    [TestMethod]
    public async Task Api_TrackCallsGoThroughThePipeline()
    {
        await using var host = TestHost.Create();
        using var scope = host.Services.CreateScope();
        var api = (IBelemetry)ActivatorUtilities.CreateInstance<BelemetryService>(scope.ServiceProvider, new BelemetryJsBridge(
            host.Settings, host.Pipeline, host.Consent, host.Services.GetRequiredService<BelemetryBrowserBridgeRegistry>(), new Bunit.BunitJSInterop().JSRuntime));

        api.TrackEvent("checkout", new Dictionary<string, object?> { ["amount"] = 9.5 });
        api.TrackPageView("Home", "https://app.test/home?x=1");
        api.TrackException(new InvalidOperationException("nope"));

        await host.FlushAsync();
        var logs = host.Memory.Logs.ToList();
        Assert.AreEqual("checkout", logs[0].EventName);
        Assert.AreEqual(BelemetryFeatures.Events, logs[0].Feature);
        Assert.AreEqual(9.5, logs[0].Attributes["amount"]);
        Assert.AreEqual("browser.page_view", logs[1].EventName);
        Assert.AreEqual("/home", logs[1].Attributes["url.path"]);
        Assert.AreEqual("/home", logs[1].Attributes["url.template"]);
        Assert.AreEqual("Home", logs[1].Attributes["page.title"]);
        Assert.AreEqual(BelemetryFeatures.PageViews, logs[1].Feature);
        Assert.AreEqual("exception", logs[2].EventName);
        Assert.AreEqual(BelemetryFeatures.Errors, logs[2].Feature);
        Assert.AreEqual("System.InvalidOperationException", logs[2].Attributes["exception.type"]);
    }

    [TestMethod]
    public async Task Api_PageViews_CarryTheirPathAsATemplate_OrTheCallersTemplate()
    {
        await using var host = TestHost.Create();
        using var scope = host.Services.CreateScope();
        var api = (IBelemetry)ActivatorUtilities.CreateInstance<BelemetryService>(scope.ServiceProvider, new BelemetryJsBridge(
            host.Settings, host.Pipeline, host.Consent, host.Services.GetRequiredService<BelemetryBrowserBridgeRegistry>(), new Bunit.BunitJSInterop().JSRuntime));

        api.TrackPageView("Order", "https://app.test/orders/42/lines/3f2a8c1e-0b6d-4f3a-9c1e-2b6d4f3a9c1e?x=1");
        api.TrackPageView("Step", "/checkout/2#top", new Dictionary<string, object?> { ["url.template"] = "/checkout/{step}" });
        api.TrackPageView("Dialog");

        await host.FlushAsync();
        var logs = host.Memory.Logs.ToList();
        Assert.AreEqual("/orders/{n}/lines/{guid}", logs[0].Attributes["url.template"]);
        Assert.AreEqual("/checkout/2", logs[1].Attributes["url.path"], "A relative URL has a path too.");
        Assert.AreEqual("/checkout/{step}", logs[1].Attributes["url.template"]);
        Assert.IsNull(logs[2].Attributes.GetString("url.template"), "No URL and no current page (no NavigationManager), no template.");
        Assert.AreEqual("Order", logs[0].Body, "A page view is named after the name given, as the script names it.");
        Assert.AreEqual("Dialog", logs[2].Body);
    }

    [TestMethod]
    public async Task Api_PageViews_MatchTheAppsRoutes_BelowTheBasePath_AndDefaultToTheCurrentPage()
    {
        await using var host = TestHost.Create(o => o.Browser.PageRoutes.AddRange(["/orders/{id:int}", "/checkout/{step:int}"]));
        using var scope = host.Services.CreateScope();
        var api = (IBelemetry)ActivatorUtilities.CreateInstance<BelemetryService>(scope.ServiceProvider, new BelemetryJsBridge(
            host.Settings, host.Pipeline, host.Consent, host.Services.GetRequiredService<BelemetryBrowserBridgeRegistry>(), new Bunit.BunitJSInterop().JSRuntime),
            new TestNavigationManager("https://app.test/shop/", "https://app.test/shop/checkout/2?x=1"));

        api.TrackPageView("Order", "https://app.test/shop/orders/42");
        api.TrackPageView(url: "orders/43");
        api.TrackPageView("Wizard step 2");

        await host.FlushAsync();
        var logs = host.Memory.Logs.ToList();
        Assert.AreEqual("/shop/orders/{id:int}", logs[0].Attributes["url.template"], "The app's route, as the script's page views have it.");
        Assert.AreEqual("Order", logs[0].Body);
        Assert.AreEqual("/shop/orders/43", logs[1].Attributes["url.path"], "A relative URL is below the base path.");
        Assert.AreEqual("/shop/orders/{id:int}", logs[1].Attributes["url.template"]);
        Assert.AreEqual("/shop/orders/{id:int}", logs[1].Body, "An unnamed page view is named after its template.");
        Assert.AreEqual("https://app.test/shop/checkout/2?x=1", logs[2].Attributes["url.full"], "No URL: the current page, as the script takes location.href.");
        Assert.AreEqual("/shop/checkout/{step:int}", logs[2].Attributes["url.template"]);
        Assert.AreEqual("Wizard step 2", logs[2].Body);
    }

    private sealed class TestNavigationManager : Microsoft.AspNetCore.Components.NavigationManager
    {
        public TestNavigationManager(string baseUri, string uri) => Initialize(baseUri, uri);
    }

    [TestMethod]
    public async Task WithoutUserTracking_NoRecordCarriesAUserId_WhoeverPassesOne()
    {
        await using var host = TestHost.Create(consentDefault: BelemetryFeatures.All & ~BelemetryFeatures.UserTracking);
        using var scope = host.Services.CreateScope();
        var api = (IBelemetry)ActivatorUtilities.CreateInstance<BelemetryService>(scope.ServiceProvider, new BelemetryJsBridge(
            host.Settings, host.Pipeline, host.Consent, host.Services.GetRequiredService<BelemetryBrowserBridgeRegistry>(), new Bunit.BunitJSInterop().JSRuntime));
        var logger = host.StartLogging().CreateLogger("MyApp.Checkout");

        api.TrackEvent("checkout", new Dictionary<string, object?> { ["user.id"] = "jane@example.com", ["enduser.pseudo.id"] = "p", ["amount"] = 9.5 });
        using (logger.BeginScope(new Dictionary<string, object?> { ["user.id"] = "jane@example.com", ["TenantId"] = "t1" }))
        {
            logger.LogInformation("Paid");
        }

        await host.FlushAsync();
        var logs = host.Memory.Logs.ToList();
        Assert.AreEqual(9.5, logs.Single(l => l.EventName == "checkout").Attributes["amount"]);
        Assert.AreEqual("t1", logs.Single(l => l.Body == "Paid").Attributes["TenantId"]);
        Assert.IsTrue(logs.All(l => l.Attributes.Contains("user.id") is false && l.Attributes.Contains("enduser.pseudo.id") is false), "Consent governs the user ids.");
    }

    [TestMethod]
    public async Task WithoutUserTracking_ALogMessage_DoesNotRenderAUserId()
    {
        await using var host = TestHost.Create(consentDefault: BelemetryFeatures.All & ~BelemetryFeatures.UserTracking);
        var logger = host.StartLogging().CreateLogger("MyApp.Checkout");

        logger.LogInformation("Paid by {user.id}", "u-42");
        host.Consent.Decide(BelemetryFeatures.All);
        logger.LogInformation("Paid by {user.id}", "u-42");
        // The decision wakes the export loop, which may still be sending the first record.
        await host.FlushUntilAsync(() => host.Memory.Logs.Count == 2);

        var hidden = host.Memory.Logs.Single(l => l.Body == "Paid by {user.id}");
        Assert.IsFalse(hidden.Attributes.Contains("user.id"), "The rendered message would carry the id the record may not.");
        Assert.AreEqual("u-42", host.Memory.Logs.Single(l => l.Body == "Paid by u-42").Attributes["user.id"]);
    }

    [TestMethod]
    public async Task WithoutUserTracking_NoSpanEventOrLinkCarriesAUserId()
    {
        await using var host = TestHost.Create(consentDefault: BelemetryFeatures.All);

        static BelemetrySpan SpanWithIds(string name)
        {
            var span = Records.Span(name: name);
            var e = new BelemetrySpanEvent { Name = "checkout" };
            e.Attributes.Set("user.id", "u-42").Set("step", "pay");
            span.Events.Add(e);
            var link = new BelemetrySpanLink { TraceId = Records.LinkTraceId, SpanId = Records.LinkSpanId };
            link.Attributes.Set("enduser.pseudo.id", "p-1");
            span.Links.Add(link);
            return span;
        }

        host.Pipeline.Enqueue(SpanWithIds("queued"));
        host.Consent.Decide(BelemetryFeatures.All & ~BelemetryFeatures.UserTracking);
        host.Pipeline.Enqueue(SpanWithIds("after"));
        await host.FlushAsync();

        var spans = host.Memory.Spans.ToList();
        Assert.HasCount(2, spans);
        foreach (var span in spans)
        {
            Assert.IsFalse(span.Events.Single().Attributes.Contains("user.id"), span.Name);
            Assert.AreEqual("pay", span.Events.Single().Attributes["step"]);
            Assert.IsFalse(span.Links.Single().Attributes.Contains("enduser.pseudo.id"), span.Name);
        }
    }

    [TestMethod]
    public async Task RevokingUserTracking_TakesTheIdOutOfAQueuedLogMessage()
    {
        await using var host = TestHost.Create();
        var logger = host.StartLogging().CreateLogger("MyApp.Checkout");

        logger.LogInformation("Paid by {user.id}", "u-42");
        host.Consent.Decide(BelemetryFeatures.All & ~BelemetryFeatures.UserTracking);
        // The decision wakes the export loop, which may be the one to export it.
        await host.FlushUntilAsync(() => host.Memory.Logs.Count == 1);

        var log = host.Memory.Logs.Single();
        Assert.AreEqual("Paid by {user.id}", log.Body, "Rendered while the id was granted, it falls back to its template as the id leaves.");
        Assert.IsFalse(log.Attributes.Contains("user.id"));
    }

    [TestMethod]
    public async Task WithoutUserTracking_AMetricPointCarriesNoUserId()
    {
        using var meter = new Meter("Tests.Pipeline." + Guid.NewGuid().ToString("N"));
        await using var host = TestHost.Create(o => o.Metrics.Meters.Add(meter.Name), consentDefault: BelemetryFeatures.All & ~BelemetryFeatures.UserTracking);
        host.StartLogging();

        meter.CreateCounter<int>("logins").Add(1,
            new KeyValuePair<string, object?>("user.id", "u-42"),
            new KeyValuePair<string, object?>("enduser.pseudo.id", "p-1"),
            new KeyValuePair<string, object?>("tenant.id", "t-1"));
        await host.FlushAsync(includeMetrics: true);

        var attributes = host.Memory.Metrics.Single().Points.Single().Attributes;
        Assert.IsFalse(attributes.Contains("user.id"));
        Assert.IsFalse(attributes.Contains("enduser.pseudo.id"));
        Assert.AreEqual("t-1", attributes["tenant.id"]);
    }

    [TestMethod]
    public async Task ARevokeDuringAnExport_WithdrawsTheBatchFromEveryExporterStillToGetIt()
    {
        var handler = new FakeHttpMessageHandler();
        await using var host = TestHost.Create(o =>
        {
            o.Metrics.Meters.Add(BelemetrySelfTelemetry.MeterName);
            o.AddOtlpExporter("http://collector.test:4318", e => e.Signals = BelemetrySignals.Logs);
        }, configureServices: s => s.AddSingleton(new BelemetryHttpMessageHandlerProvider(handler)));
        handler.Enqueue(System.Net.HttpStatusCode.ServiceUnavailable, r =>
        {
            r.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.Zero);
            host.Consent.Decide(BelemetryFeatures.All & ~BelemetryFeatures.Logs);
        });
        host.StartLogging();

        host.Pipeline.Enqueue(Log("paid", BelemetryFeatures.Logs));
        await host.FlushAsync();
        await host.FlushAsync(includeMetrics: true);

        Assert.HasCount(1, handler.Requests, "Not retried.");
        Assert.IsEmpty(host.Memory.Logs, "Nor handed to the exporters after it.");
        var exported = host.Memory.Metrics.Last(m => m.Name == "belemetry.records.exported").Points;
        long Withdrawn(string exporter) => exported.Single(p => p.Attributes.GetString("belemetry.exporter") == exporter && p.Attributes.GetString("belemetry.outcome") == "withdrawn").LongValue;
        Assert.AreEqual(1, Withdrawn("otlp"));
        Assert.AreEqual(1, Withdrawn("in-memory"));
        Assert.IsFalse(exported.Any(p => p.Attributes.GetString("belemetry.outcome") == "failed"), "Withdrawn is not a delivery failure.");
    }

    [TestMethod]
    public async Task ExportLoop_RunsOffTheStartersContext()
    {
        // The pipeline starts with the first resolution of the logger factory - on a MAUI/WPF UI thread, or inside a
        // request. The loop must not resume on that thread's SynchronizationContext, nor carry its ambient Activity.
        var probe = new ContextProbe();
        await using var host = TestHost.Create(o =>
        {
            o.AddExporter(probe);
            o.Batch.MaxBatchSize = 1;
        });

        var ui = new RecordingContext();
        var previous = SynchronizationContext.Current;
        var starter = new Activity("starter").Start();
        SynchronizationContext.SetSynchronizationContext(ui);
        try
        {
            host.StartLogging();
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
            starter.Stop();
        }

        host.Pipeline.Enqueue(Log("a", BelemetryFeatures.Logs)); // a full batch wakes the loop
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (probe.Exports == 0 && DateTime.UtcNow < deadline) await Task.Delay(20);

        Assert.AreEqual(1, probe.Exports, "The loop exported the full batch on its own.");
        Assert.IsFalse(probe.SawContext, "The export ran on the starter's SynchronizationContext.");
        Assert.IsNull(probe.Activity, "The export carried the starter's Activity.Current.");
        Assert.AreEqual(0, ui.Posts);
    }

    [TestMethod]
    public async Task Start_WithTheFlowAlreadySuppressed_StillStartsTheLoop()
    {
        // ExecutionContext.SuppressFlow throws when the flow is suppressed already - a library resolving services
        // lazily inside its own suppressed block must not break logging.
        var probe = new ContextProbe();
        await using var host = TestHost.Create(o =>
        {
            o.AddExporter(probe);
            o.Batch.MaxBatchSize = 1;
        });

        using (ExecutionContext.SuppressFlow())
        {
            host.StartLogging();
        }

        host.Pipeline.Enqueue(Log("a", BelemetryFeatures.Logs));
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (probe.Exports == 0 && DateTime.UtcNow < deadline) await Task.Delay(20);
        Assert.AreEqual(1, probe.Exports);
    }

    [TestMethod]
    public void ExporterNames_AreTheContractTheScriptRetriesBy()
    {
        // transport.ts picks Azure Monitor's retry policy for requests .NET hands it by these names
        // (/^azuremonitor\d*$/i); renaming an exporter would silently give its requests the OTLP policy.
        var settings = TestHost.CreateSettings(o =>
        {
            o.AddOtlpExporter("http://a.test:4318");
            o.AddOtlpExporter("http://b.test:4318");
            o.AddAzureMonitorExporter("InstrumentationKey=00000000-0000-0000-0000-000000000001");
            o.AddAzureMonitorExporter("InstrumentationKey=00000000-0000-0000-0000-000000000002");
        });
        var services = new ServiceCollection().AddLogging().BuildServiceProvider();
        var pipeline = new BelemetryPipeline(settings, new BelemetryConsentState(BelemetryFeatures.All, decided: true), services);

        var names = pipeline.Exporters.HttpExporters.Select(e => e.Name).ToArray();

        CollectionAssert.AreEqual(new[] { "otlp", "otlp1", "azuremonitor", "azuremonitor1" }, names);
        Assert.IsTrue(names.Where(n => n.StartsWith("azure", StringComparison.Ordinal)).All(n => System.Text.RegularExpressions.Regex.IsMatch(n, @"^azuremonitor\d*$", System.Text.RegularExpressions.RegexOptions.IgnoreCase)));
        Assert.IsFalse(names.Where(n => n.StartsWith("otlp", StringComparison.Ordinal)).Any(n => System.Text.RegularExpressions.Regex.IsMatch(n, @"^azuremonitor\d*$", System.Text.RegularExpressions.RegexOptions.IgnoreCase)));
    }

    [TestMethod]
    public async Task Dispose_FlushesOnce_AndIsIdempotent()
    {
        await using var host = TestHost.Create();
        host.StartLogging();
        host.Pipeline.Enqueue(Log("a", BelemetryFeatures.Logs));

        await host.Pipeline.DisposeAsync();
        Assert.AreEqual("a", host.Memory.Logs.Single().Body, "Disposing flushes.");

        // Again, and once more when the container disposes it.
        await host.Pipeline.DisposeAsync();
    }

    private sealed class ContextProbe : IBelemetryExporter
    {
        public string Name => "context-probe";

        public int Exports { get; private set; }

        public bool SawContext { get; private set; }

        public Activity? Activity { get; private set; }

        public ValueTask<BelemetryExportResult> ExportAsync(BelemetryBatch batch, CancellationToken cancellationToken)
        {
            SawContext |= SynchronizationContext.Current is RecordingContext;
            Activity ??= Activity.Current;
            Exports++;
            return ValueTask.FromResult(BelemetryExportResult.Success);
        }
    }

    /// <summary>Stands for a UI thread's context: runs posted work on the thread pool, as itself.</summary>
    private sealed class RecordingContext : SynchronizationContext
    {
        private int _posts;

        public int Posts => _posts;

        public override void Post(SendOrPostCallback d, object? state)
        {
            Interlocked.Increment(ref _posts);
            ThreadPool.QueueUserWorkItem(_ =>
            {
                SetSynchronizationContext(this);
                d(state);
            });
        }
    }

    private sealed class TestProcessor : IBelemetryProcessor
    {
        public bool OnLog(BelemetryLogRecord log)
        {
            log.Attributes.Set("processed", true);
            return log.Body != "drop";
        }

        public bool OnSpan(BelemetrySpan span)
        {
            span.Attributes.Set("processed", true);
            return span.Name != "drop";
        }

        public bool OnMetric(BelemetryMetric metric) => metric.Name != "drop";
    }

    [TestMethod]
    public async Task MetricsSwitchedOff_IsWarnedAbout_OnceThePipelineStarts()
    {
        // MetricsSupport=false (the WebAssembly SDK's default) leaves every Meter inert without any other symptom.
        var capture = new CapturingLoggerProvider();
        await using var host = TestHost.Create(o => o.Metrics.Meters.Add("MyApp"), configureServices: s => s.AddSingleton<ILoggerProvider>(capture));
        host.Settings.MetricsSupported = false;

        host.StartLogging();

        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (MetricsWarnings(capture).Length == 0 && DateTime.UtcNow < deadline) await Task.Delay(20);

        var warning = MetricsWarnings(capture).SingleOrDefault();
        Assert.IsNotNull(warning, "No warning was logged for metrics switched off.");
        StringAssert.Contains(warning, "<MetricsSupport>true</MetricsSupport>");
    }

    [TestMethod]
    [DataRow(true, true, DisplayName = "Metrics supported")]
    [DataRow(false, false, DisplayName = "Metrics switched off, and the Metrics feature too")]
    public async Task MetricsSwitch_IsNotWarnedAbout_WhenNothingIsLost(bool supported, bool metricsFeature)
    {
        var capture = new CapturingLoggerProvider();
        await using var host = TestHost.Create(o =>
        {
            o.Metrics.Meters.Add("MyApp");
            if (metricsFeature is false) o.Features &= ~BelemetryFeatures.Metrics;
        }, configureServices: s => s.AddSingleton<ILoggerProvider>(capture));
        host.Settings.MetricsSupported = supported;

        host.StartLogging();

        // The warning is the first thing the export loop does; a flush round trip is well past it.
        await host.FlushAsync(includeMetrics: true);
        await Task.Delay(200);

        Assert.IsEmpty(MetricsWarnings(capture));
    }

    private static string[] MetricsWarnings(CapturingLoggerProvider capture) =>
        [.. capture.Entries.Where(e => e.Category == BelemetryLogger.DiagnosticsCategory && e.Level == LogLevel.Warning && e.Message.Contains("MetricsSupport", StringComparison.Ordinal))
                           .Select(e => e.Message)];

    private sealed class ThrowingProcessor : IBelemetryProcessor
    {
        public bool OnLog(BelemetryLogRecord log) => throw new InvalidOperationException();

        public bool OnSpan(BelemetrySpan span) => throw new InvalidOperationException();
    }

    private sealed class SuppressionProbe : IBelemetryExporter
    {
        public string Name => "probe";

        public bool SawSuppression { get; private set; }

        public ValueTask<BelemetryExportResult> ExportAsync(BelemetryBatch batch, CancellationToken cancellationToken)
        {
            SawSuppression = BelemetrySuppression.IsActive;
            return ValueTask.FromResult(BelemetryExportResult.Success);
        }
    }
}
