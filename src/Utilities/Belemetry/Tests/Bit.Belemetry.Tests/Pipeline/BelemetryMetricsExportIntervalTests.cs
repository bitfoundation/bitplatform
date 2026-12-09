using System.Diagnostics.Metrics;

namespace Bit.Belemetry.Tests.Pipeline;

/// <summary>
/// An exporter's own <c>MetricsExportInterval</c>, longer than the collection's: the collections in between are merged
/// into one point per series. The collections are driven by hand at times an hour apart (the tests' collection
/// interval), so the loop, which waits for that hour, never collects on its own.
/// </summary>
[TestClass]
public class BelemetryMetricsExportIntervalTests
{
    private static readonly long Hour = BelemetryTime.ToNanoseconds(TimeSpan.FromHours(1));

    private static Meter NewMeter() => new("Tests.Interval." + Guid.NewGuid().ToString("N"));

    private static KeyValuePair<string, object?> Tag(string key, object? value) => new(key, value);

    /// <summary>OTLP/JSON to every.test at the collection's interval, and to slow.test every 3 hours.</summary>
    private static TestHost Create(FakeHttpMessageHandler handler, Meter meter, BelemetryMetricTemporality temporality = BelemetryMetricTemporality.Delta,
                                   BelemetryFeatures consent = BelemetryFeatures.All, Action<BelemetryOptions>? configure = null) =>
        TestHost.Create(o =>
        {
            o.Metrics.Meters.Add(meter.Name);
            o.Metrics.Temporality = temporality;
            o.AddOtlpExporter("http://every.test", e => e.Protocol = BelemetryOtlpProtocol.HttpJson);
            o.AddOtlpExporter("http://slow.test", e =>
            {
                e.Protocol = BelemetryOtlpProtocol.HttpJson;
                e.MetricsExportInterval = TimeSpan.FromHours(3);
            });
            configure?.Invoke(o);
        }, consent, s => s.AddSingleton(new BelemetryHttpMessageHandlerProvider(handler)));

    private static Task Collect(TestHost host, long nowUnixNano) => host.Pipeline.ExportMetricsAsync(nowUnixNano, flush: false, CancellationToken.None);

    private static List<FakeHttpMessageHandler.CapturedRequest> To(FakeHttpMessageHandler handler, string host) =>
        handler.Requests.Where(r => r.Message.RequestUri!.Host == host).ToList();

    private static JsonElement? Metric(FakeHttpMessageHandler.CapturedRequest request, string name) => Metric(request.Body, name);

    private static JsonElement? Metric(byte[] body, string name)
    {
        using var document = JsonDocument.Parse(body);
        foreach (var resource in document.RootElement.GetProperty("resourceMetrics").EnumerateArray())
        {
            foreach (var scope in resource.GetProperty("scopeMetrics").EnumerateArray())
            {
                foreach (var metric in scope.GetProperty("metrics").EnumerateArray())
                {
                    if (metric.GetProperty("name").GetString() == name) return metric.Clone();
                }
            }
        }
        return null;
    }

    private static JsonElement[] Points(JsonElement metric, string type) => metric.GetProperty(type).GetProperty("dataPoints").EnumerateArray().ToArray();

    private static JsonElement Point(JsonElement metric, string type, string key, string value) => Points(metric, type).Single(p => Has(p, key, value));

    private static bool Has(JsonElement point, string key, string value) =>
        point.GetProperty("attributes").EnumerateArray().Any(a => a.GetProperty("key").GetString() == key && a.GetProperty("value").GetProperty("stringValue").GetString() == value);

    [TestMethod]
    public async Task ALongerInterval_SendsOnce_WithTheCollectionsMerged()
    {
        using var meter = NewMeter();
        var handler = new FakeHttpMessageHandler();
        await using var host = Create(handler, meter, configure: o => o.AddOtlpExporter("http://short.test", e =>
        {
            e.Protocol = BelemetryOtlpProtocol.HttpJson;
            e.MetricsExportInterval = TimeSpan.FromMinutes(30);
        }));
        host.StartLogging();
        var start = BelemetryTime.NowUnixNano();

        var orders = meter.CreateCounter<long>("orders");
        var latency = meter.CreateHistogram<double>("latency");

        orders.Add(2, Tag("route", "/a")); // this series is measured in the first collection only
        orders.Add(1, Tag("route", "/b"));
        latency.Record(30);
        latency.Record(7);
        await Collect(host, start + Hour);
        Assert.HasCount(1, To(handler, "every.test"));
        Assert.IsEmpty(To(handler, "slow.test"));

        orders.Add(3, Tag("route", "/b"));
        latency.Record(4);
        await Collect(host, start + 2 * Hour);
        Assert.HasCount(2, To(handler, "every.test"));
        Assert.IsEmpty(To(handler, "slow.test"));

        orders.Add(5, Tag("route", "/b"));
        latency.Record(12);
        await Collect(host, start + 3 * Hour);

        var every = To(handler, "every.test");
        Assert.HasCount(3, every, "Every collection at the collection's interval.");
        Assert.HasCount(3, To(handler, "short.test"), "An interval shorter than the collection's is the collection's.");
        var slow = To(handler, "slow.test").Single();

        var sent = Metric(slow, "orders")!.Value;
        Assert.AreEqual(1, sent.GetProperty("sum").GetProperty("aggregationTemporality").GetInt32());
        Assert.AreEqual("9", Point(sent, "sum", "route", "/b").GetProperty("asInt").GetString(), "The deltas add up.");
        Assert.AreEqual("2", Point(sent, "sum", "route", "/a").GetProperty("asInt").GetString(), "A series measured early in the interval only is still sent.");
        Assert.IsFalse(Points(Metric(every[2], "orders")!.Value, "sum").Any(p => Has(p, "route", "/a")), "At the collection's interval a delta export leaves it out once nothing is new.");

        var first = Point(Metric(every[0], "orders")!.Value, "sum", "route", "/b");
        var newest = Point(Metric(every[2], "orders")!.Value, "sum", "route", "/b");
        var merged = Point(sent, "sum", "route", "/b");
        Assert.AreEqual(first.GetProperty("startTimeUnixNano").GetString(), merged.GetProperty("startTimeUnixNano").GetString(), "The deltas start with the oldest collection.");
        Assert.AreEqual(newest.GetProperty("timeUnixNano").GetString(), merged.GetProperty("timeUnixNano").GetString());

        var histogram = Points(Metric(slow, "latency")!.Value, "histogram").Single();
        Assert.AreEqual("4", histogram.GetProperty("count").GetString());
        Assert.AreEqual(53, histogram.GetProperty("sum").GetDouble());
        Assert.AreEqual(4, histogram.GetProperty("min").GetDouble(), "The smallest measurement of the whole interval.");
        Assert.AreEqual(30, histogram.GetProperty("max").GetDouble());
        // Default bounds 0, 5, 10, 25, 50, ...: 4 in (0,5], 7 in (5,10], 12 in (10,25], 30 in (25,50].
        CollectionAssert.AreEqual(new[] { "0", "1", "1", "1", "1" }, histogram.GetProperty("bucketCounts").EnumerateArray().Take(5).Select(c => c.GetString()).ToArray());

        var kept = host.Memory.Metrics.First(m => m.Name == "orders").Points.Single(p => "/b".Equals(p.Attributes["route"]));
        Assert.AreEqual(1L, kept.DeltaLongValue, "The collections the other exporters had are left as they were.");
    }

    [TestMethod]
    public async Task ALongerInterval_SendsTheNewestCumulativeValues_AndEverySeriesSeen()
    {
        using var meter = NewMeter();
        var handler = new FakeHttpMessageHandler();
        await using var host = Create(handler, meter, BelemetryMetricTemporality.Cumulative);
        host.StartLogging();
        var start = BelemetryTime.NowUnixNano();

        var orders = meter.CreateCounter<long>("orders");
        var queue = meter.CreateGauge<int>("queue.length");
        var disks = new Dictionary<string, long> { ["c"] = 10, ["d"] = 20 };
        meter.CreateObservableGauge("disk.free", () => disks.Select(d => new Measurement<long>(d.Value, Tag("disk", d.Key))).ToArray());

        orders.Add(2);
        queue.Record(5);
        await Collect(host, start + Hour);

        orders.Add(3);
        queue.Record(9);
        disks.Remove("d"); // its drive is gone: the collections from here on lack it
        disks["c"] = 11;
        await Collect(host, start + 2 * Hour);

        queue.Record(4);
        disks["c"] = 12;
        await Collect(host, start + 3 * Hour);

        var slow = To(handler, "slow.test").Single();
        Assert.AreEqual("5", Points(Metric(slow, "orders")!.Value, "sum").Single().GetProperty("asInt").GetString(), "The newest total.");
        Assert.AreEqual("4", Points(Metric(slow, "queue.length")!.Value, "gauge").Single().GetProperty("asInt").GetString(), "A gauge's newest value.");

        var disk = Metric(slow, "disk.free")!.Value;
        Assert.AreEqual("12", Point(disk, "gauge", "disk", "c").GetProperty("asInt").GetString());
        Assert.AreEqual("20", Point(disk, "gauge", "disk", "d").GetProperty("asInt").GetString(), "A series the newer collections lack is still sent.");
        Assert.HasCount(1, Points(Metric(To(handler, "every.test")[2], "disk.free")!.Value, "gauge"), "The newest collection alone has only one.");
    }

    [TestMethod]
    public async Task AFlush_SendsWhatIsPending_BeforeTheInterval()
    {
        using var meter = NewMeter();
        var handler = new FakeHttpMessageHandler();
        var host = Create(handler, meter);
        try
        {
            host.StartLogging();
            var start = BelemetryTime.NowUnixNano();
            var orders = meter.CreateCounter<long>("orders");

            orders.Add(2);
            await Collect(host, start + Hour);
            orders.Add(3);
            await Collect(host, start + 2 * Hour);
            Assert.IsEmpty(To(handler, "slow.test"));

            await host.FlushAsync(includeMetrics: true);
            Assert.AreEqual("5", Points(Metric(To(handler, "slow.test").Single(), "orders")!.Value, "sum").Single().GetProperty("asInt").GetString());

            // The next interval starts at the flush, which happened now - not two hours ago.
            orders.Add(7);
            await Collect(host, start + 3 * Hour);
            Assert.HasCount(1, To(handler, "slow.test"));

            orders.Add(1);
        }
        finally
        {
            // Disposal flushes too, as the end of a process does.
            await host.DisposeAsync();
        }

        var slow = To(handler, "slow.test");
        Assert.HasCount(2, slow);
        Assert.AreEqual("8", Points(Metric(slow[1], "orders")!.Value, "sum").Single().GetProperty("asInt").GetString());
    }

    [TestMethod]
    public async Task TheUnloadDrain_TakesWhatIsPending()
    {
        using var meter = NewMeter();
        var handler = new FakeHttpMessageHandler();
        await using var host = Create(handler, meter);
        host.StartLogging();
        var start = BelemetryTime.NowUnixNano();
        var orders = meter.CreateCounter<long>("orders");

        orders.Add(2);
        await Collect(host, start + Hour);
        orders.Add(3);

        // The page may not come back: what the slow exporter has pending goes with the rest.
        var requests = host.Pipeline.DrainForUnload();
        var slow = requests.Single(r => r.Url.StartsWith("http://slow.test/", StringComparison.Ordinal));
        Assert.AreEqual("5", Points(Metric(slow.Body, "orders")!.Value, "sum").Single().GetProperty("asInt").GetString());
        var every = requests.Single(r => r.Url.StartsWith("http://every.test/", StringComparison.Ordinal));
        Assert.AreEqual("3", Points(Metric(every.Body, "orders")!.Value, "sum").Single().GetProperty("asInt").GetString());
    }

    [TestMethod]
    public async Task WithoutConsent_NothingIsPending_NorSent()
    {
        using var meter = NewMeter();
        var handler = new FakeHttpMessageHandler();
        await using var host = Create(handler, meter, consent: BelemetryFeatures.None);
        host.StartLogging();
        var start = BelemetryTime.NowUnixNano();
        var orders = meter.CreateCounter<long>("orders");

        orders.Add(2);
        await Collect(host, start + Hour);
        orders.Add(3);
        await Collect(host, start + 2 * Hour);
        await Collect(host, start + 3 * Hour);
        Assert.IsEmpty(handler.Requests);

        host.Consent.Decide(BelemetryFeatures.Metrics);
        orders.Add(4);
        await host.FlushAsync(includeMetrics: true);

        Assert.AreEqual("4", Points(Metric(To(handler, "slow.test").Single(), "orders")!.Value, "sum").Single().GetProperty("asInt").GetString(),
                        "Only what was collected under consent.");
    }

    [TestMethod]
    public async Task ARevoke_DropsWhatIsPending()
    {
        using var meter = NewMeter();
        var handler = new FakeHttpMessageHandler();
        await using var host = Create(handler, meter, configure: o => o.Metrics.Meters.Add(BelemetrySelfTelemetry.MeterName));
        host.StartLogging();
        var start = BelemetryTime.NowUnixNano();
        var orders = meter.CreateCounter<long>("orders");

        orders.Add(2);
        await Collect(host, start + Hour);
        host.Consent.Decide(BelemetryFeatures.All & ~BelemetryFeatures.Metrics);
        host.Consent.Decide(BelemetryFeatures.All);

        orders.Add(3);
        await host.FlushAsync(includeMetrics: true);

        var slow = Metric(To(handler, "slow.test").Single(), "orders")!.Value;
        Assert.AreEqual("3", Points(slow, "sum").Single().GetProperty("asInt").GetString(), "The collection pending as the user revoked Metrics went with it.");

        var withdrawn = host.Memory.Metrics.Last(m => m.Name == "belemetry.records.exported").Points
            .Single(p => p.Attributes.GetString("belemetry.exporter") == "otlp1" && p.Attributes.GetString("belemetry.outcome") == "withdrawn");
        Assert.AreEqual(1L, withdrawn.LongValue);
    }

    [TestMethod]
    public async Task AzureMonitor_GetsAMergedHistogram_AsOneMetricItem()
    {
        using var meter = NewMeter();
        var handler = new FakeHttpMessageHandler();
        await using var host = TestHost.Create(o =>
        {
            o.Metrics.Meters.Add(meter.Name);
            o.AddAzureMonitorExporter("InstrumentationKey=11111111-2222-3333-4444-555555555555;IngestionEndpoint=https://azure.test/",
                                      e => e.MetricsExportInterval = TimeSpan.FromHours(3));
        }, configureServices: s => s.AddSingleton(new BelemetryHttpMessageHandlerProvider(handler)));
        host.StartLogging();
        var start = BelemetryTime.NowUnixNano();
        var latency = meter.CreateHistogram<double>("latency", "ms");

        latency.Record(30);
        latency.Record(7);
        await Collect(host, start + Hour);
        latency.Record(4);
        await Collect(host, start + 2 * Hour);
        Assert.IsEmpty(handler.Requests);
        latency.Record(12);
        await Collect(host, start + 3 * Hour);

        var request = handler.Requests.Single();
        Assert.AreEqual("https://azure.test/v2.1/track", request.Message.RequestUri!.ToString());
        using var envelopes = JsonDocument.Parse(request.Body);
        var item = envelopes.RootElement.EnumerateArray().Single();
        Assert.AreEqual("Microsoft.ApplicationInsights.Metric", item.GetProperty("name").GetString());
        var metric = item.GetProperty("data").GetProperty("baseData").GetProperty("metrics").EnumerateArray().Single();
        Assert.AreEqual("latency", metric.GetProperty("name").GetString());
        Assert.AreEqual(53, metric.GetProperty("value").GetDouble());
        Assert.AreEqual(4, metric.GetProperty("count").GetInt64());
        Assert.AreEqual(4, metric.GetProperty("min").GetDouble());
        Assert.AreEqual(30, metric.GetProperty("max").GetDouble());
    }

    [TestMethod]
    public async Task OtherBounds_KeepTheOlderMeasurements_InTheNewBuckets()
    {
        using var meter = NewMeter();
        var handler = new FakeHttpMessageHandler();
        var rebound = new Rebound();
        await using var host = Create(handler, meter, configure: o => o.Processors.Add(rebound));
        host.StartLogging();
        var start = BelemetryTime.NowUnixNano();
        var latency = meter.CreateHistogram<double>("latency");

        latency.Record(30);
        latency.Record(7);
        await Collect(host, start + Hour);

        // From here on a processor lays the histogram out in (-inf, 10], (10, 100], (100, +inf).
        rebound.Enabled = true;
        latency.Record(4);
        await Collect(host, start + 2 * Hour);
        latency.Record(12);
        await Collect(host, start + 3 * Hour);

        var histogram = Points(Metric(To(handler, "slow.test").Single(), "latency")!.Value, "histogram").Single();
        Assert.AreEqual("4", histogram.GetProperty("count").GetString(), "Every measurement is still counted.");
        Assert.AreEqual(53, histogram.GetProperty("sum").GetDouble());
        Assert.AreEqual(4, histogram.GetProperty("min").GetDouble());
        Assert.AreEqual(30, histogram.GetProperty("max").GetDouble());
        CollectionAssert.AreEqual(new[] { 10d, 100d }, histogram.GetProperty("explicitBounds").EnumerateArray().Select(b => b.GetDouble()).ToArray());
        // 7 (in (5, 10], middle 8.5 within 7..30) to (-inf, 10] and 30 (in (25, 50], middle 27.5 within 7..30) to
        // (10, 100], with 4 and 12.
        CollectionAssert.AreEqual(new[] { "2", "2", "0" }, histogram.GetProperty("bucketCounts").EnumerateArray().Select(c => c.GetString()).ToArray());
    }

    [TestMethod]
    public void TwoMetersOfOneName_StayApart_InAnyOrder()
    {
        var accumulator = new BelemetryMetricAccumulator(TimeSpan.FromHours(3));
        var mark = new BelemetryRevocations().Mark(BelemetryFeatures.Metrics);

        static BelemetryMetric Gauge(long instrumentId, long value) => new()
        {
            Name = "queue.length",
            Type = BelemetryMetricType.Gauge,
            Scope = new BelemetryScope("Tests.Shared"),
            InstrumentId = instrumentId,
            Points = [new BelemetryMetricPoint { IsInteger = true, LongValue = value, HasDeltaUpdate = true }],
        };

        accumulator.Add([Gauge(1, 1), Gauge(2, 2)], mark);
        accumulator.Add([Gauge(2, 20), Gauge(1, 10)], mark); // the collector lists its instruments in no set order

        var sent = accumulator.Take(0)!.Value.Metrics;
        Assert.HasCount(2, sent);
        Assert.AreEqual(10L, sent[0].Points.Single().LongValue, "The first meter's newest value.");
        Assert.AreEqual(20L, sent[1].Points.Single().LongValue, "The second meter's newest value.");
    }

    [TestMethod]
    public async Task TheUnloadDrain_CountsAWithdrawnCollection()
    {
        using var meter = NewMeter();
        var handler = new FakeHttpMessageHandler();
        var revoke = new RevokeOnCollection();
        await using var host = Create(handler, meter, configure: o =>
        {
            o.Metrics.Meters.Add(BelemetrySelfTelemetry.MeterName);
            o.Processors.Add(revoke);
        });
        revoke.Consent = host.Consent;
        host.StartLogging();
        var start = BelemetryTime.NowUnixNano();
        var orders = meter.CreateCounter<long>("orders");

        orders.Add(2);
        await Collect(host, start + Hour);
        orders.Add(3);

        // The user revokes Metrics as the drain collects: after its mark, so nothing of it goes, and it is counted.
        revoke.Armed = true;
        var requests = host.Pipeline.DrainForUnload();
        Assert.IsFalse(requests.Any(r => r.Url.EndsWith("/v1/metrics", StringComparison.Ordinal)), "Nothing collected under the revoked consent is sent.");

        host.Consent.Decide(BelemetryFeatures.All);
        await host.FlushAsync(includeMetrics: true);

        long Withdrawn(string exporter) => host.Memory.Metrics.Last(m => m.Name == "belemetry.records.exported").Points
            .Single(p => p.Attributes.GetString("belemetry.exporter") == exporter && p.Attributes.GetString("belemetry.outcome") == "withdrawn").LongValue;
        // The drain's collection holds the self-telemetry's points too: counted alike for both exporters.
        var collected = Withdrawn("otlp");
        Assert.IsGreaterThan(0L, collected, "The drain's collection, for the exporter at the collection's interval.");
        Assert.AreEqual(collected + 1, Withdrawn("otlp1"), "The pending set the revoke dropped (orders), and the drain's collection.");
    }

    [TestMethod]
    public void FinerBounds_MoveTheOlderMeasurements_ByTheMiddleOfTheirRange()
    {
        var accumulator = new BelemetryMetricAccumulator(TimeSpan.FromHours(3));
        var mark = new BelemetryRevocations().Mark(BelemetryFeatures.Metrics);

        static BelemetryMetric Histogram(double[] bounds, long[] counts, double min, double max) => new()
        {
            Name = "latency",
            Type = BelemetryMetricType.Histogram,
            InstrumentId = 1,
            Points = [new BelemetryMetricPoint { ExplicitBounds = bounds, DeltaBucketCounts = counts, BucketCounts = counts, DeltaCount = counts.Sum(), DeltaMin = min, DeltaMax = max, HasDeltaUpdate = true }],
        };

        // 100 measurements in (0, 1000] from 10 to 20, then a layout ten times finer.
        accumulator.Add([Histogram([0, 1000], [0, 100, 0], 10, 20)], mark);
        accumulator.Add([Histogram([0, 10, 100, 1000], [0, 0, 0, 0, 0], 0, 0)], mark);

        var point = accumulator.Take(0)!.Value.Metrics.Single().Points.Single();
        // The middle of 10..20, 15, is in (10, 100]: not (100, 1000], where the old upper bound would put them all.
        CollectionAssert.AreEqual(new long[] { 0, 0, 100, 0, 0 }, point.DeltaBucketCounts);
    }

    [TestMethod]
    public async Task BoundsEditedInPlace_ChangeNeitherTheInstrument_NorThePendingPoints()
    {
        using var meter = NewMeter();
        var handler = new FakeHttpMessageHandler();
        var scale = new ScaleBoundsInPlace();
        await using var host = Create(handler, meter, configure: o => o.Processors.Add(scale));
        host.StartLogging();
        var start = BelemetryTime.NowUnixNano();
        var latency = meter.CreateHistogram<double>("latency");

        latency.Record(7);
        await Collect(host, start + Hour);

        // From here on a processor multiplies the bounds by 10 in the array it is given: 4 stays in (0, 50].
        scale.Enabled = true;
        latency.Record(4);
        await Collect(host, start + 2 * Hour);
        await host.FlushAsync(includeMetrics: true);

        Assert.AreEqual(5, BelemetryMetricsOptions.DefaultHistogramBoundaries[1], "The instrument's bounds, the defaults, are left as they were.");
        var histogram = Points(Metric(To(handler, "slow.test").Single(), "latency")!.Value, "histogram").Single();
        Assert.AreEqual(50, histogram.GetProperty("explicitBounds")[1].GetDouble());
        // 7, in (5, 10] when it was collected, is moved into the new layout as 4 is laid out in it: (0, 50].
        var counts = histogram.GetProperty("bucketCounts").EnumerateArray().Select(c => c.GetString()).ToArray();
        Assert.AreEqual("2", counts[1]);
        Assert.AreEqual(2, counts.Sum(c => long.Parse(c!, System.Globalization.CultureInfo.InvariantCulture)));
    }

    [TestMethod]
    public async Task ADisposedMeter_SendsItsLastDeltas_ThenNothing()
    {
        var name = "Tests.Interval." + Guid.NewGuid().ToString("N");
        var handler = new FakeHttpMessageHandler();
        using var first = new Meter(name);
        await using var host = Create(handler, first);
        host.StartLogging();
        var start = BelemetryTime.NowUnixNano();

        var orders = first.CreateCounter<long>("orders");
        orders.Add(2);
        await Collect(host, start + Hour);
        orders.Add(3);
        first.Dispose();
        await Collect(host, start + 2 * Hour);

        // The meter is created again under its name, as an app that rebuilds it on a reconfiguration does.
        using var second = new Meter(name);
        second.CreateCounter<long>("orders").Add(5);
        await Collect(host, start + 3 * Hour);

        var every = To(handler, "every.test");
        Assert.AreEqual("3", Points(Metric(every[1], "orders")!.Value, "sum").Single().GetProperty("asInt").GetString(), "The disposed meter's last deltas.");
        Assert.AreEqual(1, Count(every[2].Body, "orders"), "The disposed meter's instrument is not collected any more.");
        Assert.AreEqual("5", Points(Metric(every[2], "orders")!.Value, "sum").Single().GetProperty("asInt").GetString());

        static int Count(byte[] body, string metricName)
        {
            using var document = JsonDocument.Parse(body);
            return document.RootElement.GetProperty("resourceMetrics").EnumerateArray()
                .SelectMany(r => r.GetProperty("scopeMetrics").EnumerateArray())
                .SelectMany(s => s.GetProperty("metrics").EnumerateArray())
                .Count(m => m.GetProperty("name").GetString() == metricName);
        }
    }

    [TestMethod]
    public async Task TheUnloadDrain_GivesItsCollection_ToTheOtherExporters()
    {
        using var meter = NewMeter();
        var handler = new FakeHttpMessageHandler();
        await using var host = Create(handler, meter);
        host.StartLogging();

        meter.CreateCounter<long>("orders").Add(3);
        host.Pipeline.DrainForUnload();

        // Started by the synchronous drain; the in-memory exporter completes at once, but give it a moment anyway.
        for (var i = 0; i < 100 && host.Memory.Metrics.Any(m => m.Name == "orders") is false; i++) await Task.Delay(50);
        var point = host.Memory.Metrics.Single(m => m.Name == "orders").Points.Single();
        Assert.AreEqual(3L, point.DeltaLongValue, "The drain's collection reset the deltas: the other exporters get it too.");
    }

    /// <summary>Multiplies a <c>latency</c> histogram's bounds by 10 in the array it is given, once enabled.</summary>
    private sealed class ScaleBoundsInPlace : IBelemetryProcessor
    {
        public bool Enabled { get; set; }

        public bool OnMetric(BelemetryMetric metric)
        {
            if (Enabled is false || metric.Name != "latency") return true;

            foreach (var point in metric.Points)
            {
                for (var i = 0; i < point.ExplicitBounds.Length; i++) point.ExplicitBounds[i] *= 10;
            }
            return true;
        }
    }

    /// <summary>Lays a <c>latency</c> histogram of one measurement per collection out in other bounds, once enabled.</summary>
    private sealed class Rebound : IBelemetryProcessor
    {
        public bool Enabled { get; set; }

        public bool OnMetric(BelemetryMetric metric)
        {
            if (Enabled is false || metric.Name != "latency") return true;

            foreach (var point in metric.Points)
            {
                var counts = new long[3];
                if (point.DeltaCount > 0) counts[point.DeltaMin <= 10 ? 0 : point.DeltaMin <= 100 ? 1 : 2] = point.DeltaCount;
                point.ExplicitBounds = [10, 100];
                point.DeltaBucketCounts = counts;
                point.BucketCounts = (long[])counts.Clone();
            }
            return true;
        }
    }

    /// <summary>Revokes Metrics once, while a collection runs through the processors, once armed.</summary>
    private sealed class RevokeOnCollection : IBelemetryProcessor
    {
        public bool Armed { get; set; }

        public BelemetryConsentState? Consent { get; set; }

        public bool OnMetric(BelemetryMetric metric)
        {
            if (Armed is false) return true;

            Armed = false;
            Consent!.Decide(BelemetryFeatures.All & ~BelemetryFeatures.Metrics);
            return true;
        }
    }
}
