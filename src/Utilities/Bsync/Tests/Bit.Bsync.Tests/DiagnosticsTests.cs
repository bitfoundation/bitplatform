using System.Collections.Concurrent;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using Bit.Bsync.Tests.TestSupport;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

/// <summary>Phase 10: traces and metrics (docs/guide.md#observability). Each test filters by a unique engine name.</summary>
[TestClass]
public sealed class DiagnosticsTests
{
    private sealed class Recorder : IDisposable
    {
        private readonly MeterListener _meters = new();
        private readonly ActivityListener _activities;
        private readonly string _name;

        public Recorder(string name)
        {
            _name = name;
            _meters.InstrumentPublished = (instrument, listener) =>
            {
                if (instrument.Meter.Name == BsyncDiagnostics.SourceName)
                {
                    listener.EnableMeasurementEvents(instrument);
                }
            };
            _meters.SetMeasurementEventCallback<long>((instrument, value, tags, _) => Record(instrument, value, tags));
            _meters.SetMeasurementEventCallback<double>((instrument, value, tags, _) => Record(instrument, value, tags));
            _meters.Start();
            _activities = new ActivityListener
            {
                ShouldListenTo = source => source.Name == BsyncDiagnostics.SourceName,
                Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
                ActivityStopped = activity =>
                {
                    if (Equals(activity.GetTagItem(BsyncDiagnostics.NameTag), _name))
                    {
                        Activities.Add(activity);
                    }
                },
            };
            ActivitySource.AddActivityListener(_activities);
        }

        public ConcurrentQueue<(string Instrument, double Value, Dictionary<string, object?> Tags)> Measurements { get; } = new();

        public ConcurrentBag<Activity> Activities { get; } = [];

        public void Collect() => _meters.RecordObservableInstruments();

        public double Sum(string instrument, string? tag = null, object? value = null) =>
            Measurements.Where(m => m.Instrument == instrument && (tag is null || Equals(m.Tags.GetValueOrDefault(tag), value))).Sum(m => m.Value);

        public double Last(string instrument) => Measurements.Last(m => m.Instrument == instrument).Value;

        private void Record(Instrument instrument, double value, ReadOnlySpan<KeyValuePair<string, object?>> tags)
        {
            var copy = new Dictionary<string, object?>(StringComparer.Ordinal);
            foreach (var tag in tags)
            {
                copy[tag.Key] = tag.Value;
            }

            if (Equals(copy.GetValueOrDefault(BsyncDiagnostics.NameTag), _name))
            {
                Measurements.Enqueue((instrument.Name, value, copy));
            }
        }

        public void Dispose()
        {
            _meters.Dispose();
            _activities.Dispose();
        }
    }

    private static TestReplica Replica(InMemorySyncServerRef server, string node, string name, IBsyncConflictHandler<Note>? handler = null) =>
        new(server, node, handler, new BsyncOptions<Note> { DiagnosticsName = name });

    [TestMethod(DisplayName = "Operations, pulls, conflicts, run durations and spans are recorded with outcome tags and no document data")]
    public async Task RunsAreRecorded()
    {
        var name = $"diag-{Guid.NewGuid():N}";
        using var recorder = new Recorder(name);
        var server = new InMemorySyncServerRef(new BsyncInMemorySyncServer<Note>(NoteJson.ServerOptions(validator: (_, op, _) => op.Document.Title == "bad" ? BsyncPushErrorCodes.Forbidden : null)));
        var other = new TestReplica(server, "other");
        var client = Replica(server, "client", name);
        await other.Engine.WriteAsync(new Note { Id = "shared", Title = "base" });
        await other.Engine.SyncAsync();
        await client.Engine.SyncAsync();
        await other.Engine.WriteAsync(new Note { Id = "shared", Title = "theirs" });
        await other.Engine.SyncAsync();

        await client.Engine.WriteAsync(new Note { Id = "shared", Title = "mine" });
        await client.Engine.WriteAsync(new Note { Id = "ok", Title = "fine" });
        await client.Engine.WriteAsync(new Note { Id = "no", Title = "bad" });
        await client.Engine.PushAsync();

        Assert.AreEqual(1, recorder.Sum("bsync.push.operations", "bsync.outcome", "accepted"));
        Assert.AreEqual(1, recorder.Sum("bsync.push.operations", "bsync.outcome", "conflict"));
        Assert.AreEqual(1, recorder.Sum("bsync.push.operations", "error.type", BsyncPushErrorCodes.Forbidden));
        Assert.AreEqual(1, recorder.Sum("bsync.conflicts", "bsync.decision", "defer"));
        Assert.AreEqual(1, recorder.Sum("bsync.pull.changes"));
        Assert.AreEqual(2, recorder.Measurements.Count(m => m.Instrument == "bsync.run.duration"));

        var push = Assert.ContainsSingle(a => a.OperationName == "bsync.push", recorder.Activities);
        Assert.AreEqual((1, 1, 1), ((int)push.GetTagItem("bsync.pushed")!, (int)push.GetTagItem("bsync.conflicts")!, (int)push.GetTagItem("bsync.rejected")!));
        Assert.ContainsSingle(a => a.OperationName == "bsync.sync", recorder.Activities);

        // Tags never carry document ids, titles or bodies.
        var values = recorder.Measurements.SelectMany(m => m.Tags.Values).Concat(recorder.Activities.SelectMany(a => a.TagObjects.Select(t => t.Value))).Select(v => v?.ToString()).ToList();
        Assert.DoesNotContain(v => v is "shared" or "ok" or "no" or "mine" or "fine" or "bad" or "theirs", values);
    }

    [TestMethod(DisplayName = "H C5: documents waiting for a decision are observable by kind (conflict, rejected, blocked)")]
    public async Task IssueGauges()
    {
        var name = $"diag-{Guid.NewGuid():N}";
        using var recorder = new Recorder(name);
        var server = new InMemorySyncServerRef(new BsyncInMemorySyncServer<Note>(NoteJson.ServerOptions(validator: (_, op, _) => op.Document.Title == "bad" ? BsyncPushErrorCodes.Forbidden : null)));
        var other = new TestReplica(server, "other");
        var client = Replica(server, "client", name);
        await other.Engine.WriteAsync(new Note { Id = "shared", Title = "base" });
        await other.Engine.SyncAsync();
        await client.Engine.SyncAsync();
        await other.Engine.WriteAsync(new Note { Id = "shared", Title = "theirs" });
        await other.Engine.SyncAsync();
        await client.Engine.WriteAsync(new Note { Id = "shared", Title = "mine" });
        await client.Engine.WriteAsync(new Note { Id = "no", Title = "bad" });
        await client.Engine.SyncAsync();

        recorder.Collect();
        double Last(string kind) => recorder.Measurements.Last(m => m.Instrument == "bsync.issues" && Equals(m.Tags["bsync.issue"], kind)).Value;
        Assert.AreEqual((1, 1, 0), (Last("conflict"), Last("rejected"), Last("blocked")));

        await client.Engine.RevertAsync("no");
        await client.Engine.SyncAsync();
        recorder.Collect();
        Assert.AreEqual((1, 0), (Last("conflict"), Last("rejected")));
    }

    [TestMethod(DisplayName = "Queue depth and oldest pending age are observable; a failed run is tagged with its error code")]
    public async Task QueueGaugesAndErrors()
    {
        var name = $"diag-{Guid.NewGuid():N}";
        using var recorder = new Recorder(name);
        var clock = new ManualClock(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - 60_000);
        var client = new TestReplica(InMemorySyncServerRef.Create(clock), "client", options: new BsyncOptions<Note> { DiagnosticsName = name }, physicalClock: clock);
        await client.Engine.WriteAsync(new Note { Id = "a" });
        await client.Engine.WriteAsync(new Note { Id = "b" });
        client.Transport.FailBeforeSend = true;
        await Assert.ThrowsExactlyAsync<InjectedFaultException>(() => client.Engine.PushAsync());

        recorder.Collect();
        Assert.AreEqual(2, recorder.Last("bsync.queue.depth"));
        Assert.IsInRange(55, 600, recorder.Last("bsync.queue.oldest_age"));
        var failed = Assert.ContainsSingle(recorder.Activities);
        Assert.AreEqual((ActivityStatusCode.Error, nameof(InjectedFaultException)), (failed.Status, failed.GetTagItem("error.type")));
        Assert.AreEqual(1, recorder.Measurements.Count(m => m.Instrument == "bsync.run.duration" && Equals(m.Tags["bsync.result"], "error")));

        await client.Engine.SyncAsync();
        recorder.Collect();
        Assert.AreEqual((0, 0), (recorder.Last("bsync.queue.depth"), recorder.Last("bsync.queue.oldest_age")));
    }

    [TestMethod(DisplayName = "Resets are counted by reason")]
    public async Task ResetsAreCounted()
    {
        var name = $"diag-{Guid.NewGuid():N}";
        using var recorder = new Recorder(name);
        var server = InMemorySyncServerRef.Create();
        var client = Replica(server, "client", name);
        await client.Engine.WriteAsync(new Note { Id = "n1" });
        await client.Engine.SyncAsync();
        server.Restore(server.Server.CreateBackup());

        await client.Engine.SyncAsync();

        Assert.AreEqual(1, recorder.Sum("bsync.resets", "bsync.reason", BsyncResetReasons.Epoch));
        Assert.Contains(e => e.Name == "bsync.reset", recorder.Activities.Single(a => a.OperationName == "bsync.sync" && a.Events.Any()).Events);
    }

    [TestMethod(DisplayName = "An empty diagnostics name is refused")]
    public void NameValidated() =>
        Assert.Throws<ArgumentException>(() => new BsyncOptions<Note> { DiagnosticsName = " " }.Validate());
}
