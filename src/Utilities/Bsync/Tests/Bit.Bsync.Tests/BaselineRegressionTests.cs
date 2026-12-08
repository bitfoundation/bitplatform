using Bit.Bsync.Tests.TestSupport;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

/// <summary>
/// Desired-behaviour regressions for the ten scenarios reproduced against commit 0083a02
/// (archived record `docs/review/baseline.md` at source commit `7a49daf`). Each test names the scenario (S), catalogue test (T) and invariant (I).
/// </summary>
[TestClass]
public sealed class BaselineRegressionTests
{
    [TestMethod(DisplayName = "S01 T03 I08: push drains every batch when nothing conflicts")]
    public async Task S01_PushDrainsAllBatches()
    {
        var server = InMemorySyncServerRef.Create();
        var client = new TestReplica(server, "a", options: new BsyncOptions<Note> { PushBatchSize = 2 });
        for (var i = 0; i < 5; i++)
        {
            await client.Engine.WriteAsync(new Note { Id = $"n{i}" });
        }

        var result = await client.Engine.PushAsync();

        Assert.AreEqual(5, result.Pushed);
        Assert.IsTrue(result.IsComplete);
        Assert.AreEqual(5, server.Server.Snapshot().Count);
        Assert.AreEqual(3, client.Transport.PushLog.Count);
    }

    [TestMethod(DisplayName = "S02 T07 I02: an edit committed while an acknowledgement is applied survives")]
    public async Task S02_EditDuringAcknowledgementSurvives()
    {
        var server = InMemorySyncServerRef.Create();
        var client = new TestReplica(server, "a");
        await client.Engine.WriteAsync(new Note { Id = "n1", Title = "v1" });

        // Interleave a local edit immediately before the acknowledgement commits (call 2 is the
        // operation-preparation commit, call 3 the acknowledgement).
        client.Store.BeforeUpdate = async (call, _, _) =>
        {
            if (call == 3)
            {
                client.Store.BeforeUpdate = null;
                await client.Engine.WriteAsync(new Note { Id = "n1", Title = "v2" });
            }
        };
        await client.Engine.PushAsync();

        var record = await client.RecordAsync("n1");
        Assert.AreEqual("v2", record.Current.Title);
        Assert.AreEqual("v2", server.Get("n1").Title); // the later edit was pushed in the same run
        Assert.IsFalse(record.IsDirty);
    }

    [TestMethod(DisplayName = "S02b T06 I02: an acknowledgement for revision N leaves revision N+1 dirty")]
    public async Task S02b_AcknowledgementDoesNotCleanLaterRevision()
    {
        var server = InMemorySyncServerRef.Create();
        var client = new TestReplica(server, "a", options: new BsyncOptions<Note> { MaxPushBatches = 1 });
        await client.Engine.WriteAsync(new Note { Id = "n1", Title = "v1" });

        client.Transport.AfterPush = async result =>
        {
            client.Transport.AfterPush = null;
            await client.Engine.WriteAsync(new Note { Id = "n1", Title = "v2" });
            return result;
        };
        var push = await client.Engine.PushAsync();

        var record = await client.RecordAsync("n1");
        Assert.AreEqual("v2", record.Current.Title);
        Assert.IsTrue(record.IsDirty);
        Assert.AreEqual("v1", record.Base!.Title);
        Assert.AreEqual(server.Server.GetVersion("n1"), record.BaseVersion);
        Assert.IsTrue(push.HasRemainingWork);
    }

    [TestMethod(DisplayName = "S03 T08 I03: an edit committed while a pull page is applied survives")]
    public async Task S03_EditDuringPullSurvives()
    {
        var server = InMemorySyncServerRef.Create();
        var other = new TestReplica(server, "b");
        await other.Engine.WriteAsync(new Note { Id = "n1", Title = "base" });
        await other.Engine.SyncAsync();

        var client = new TestReplica(server, "a");
        await client.Engine.PullAsync();

        await other.Engine.WriteAsync(new Note { Id = "n1", Title = "remote" });
        await other.Engine.SyncAsync();

        client.Transport.AfterPull = async page =>
        {
            client.Transport.AfterPull = null;
            await client.Engine.WriteAsync(new Note { Id = "n1", Title = "local" });
            return page;
        };
        await client.Engine.PullAsync();

        var record = await client.RecordAsync("n1");
        Assert.AreEqual("local", record.Current.Title);
        Assert.IsTrue(record.IsDirty);
        Assert.AreEqual("base", record.Base!.Title); // base still names what the edit was made against
    }

    [TestMethod(DisplayName = "S04 T11 I04: retrying after a lost response does not repeat the logical write")]
    public async Task S04_LostResponseRetryDoesNotRepeatMerge()
    {
        var server = InMemorySyncServerRef.Create();
        var merges = 0;
        var merger = new BsyncDelegateConflictHandler<Note>(c =>
        {
            merges++;
            c.Fork.Body = $"{c.RealMaster.Body}|{c.Fork.Body}";
            return BsyncConflictResolution<Note>.Resolve(c.Fork);
        });
        var client = new TestReplica(server, "a", merger);
        await client.Engine.WriteAsync(new Note { Id = "n1", Body = "one" });

        client.Transport.LoseResponses = 1;
        await Assert.ThrowsExactlyAsync<InjectedFaultException>(() => client.Engine.PushAsync());
        var retry = await client.Engine.PushAsync();

        Assert.AreEqual(0, merges);
        Assert.AreEqual(1, retry.Pushed);
        Assert.AreEqual("one", server.Get("n1").Body);
        Assert.AreEqual("one", (await client.RecordAsync("n1")).Current.Body);
        Assert.AreEqual(client.Transport.PushLog[0].Operations[0].OperationId, client.Transport.PushLog[1].Operations[0].OperationId);
    }

    [TestMethod(DisplayName = "S05 T21 I12: a far-future client timestamp is rejected and does not affect other writes")]
    public async Task S05_FarFutureTimestampIsRejected()
    {
        var world = new ManualClock(1_000_000);
        var server = InMemorySyncServerRef.Create(world);
        var future = new ManualClock(world.NowMilliseconds() + TimeSpan.FromDays(365).Ticks / TimeSpan.TicksPerMillisecond);

        // The server refuses the timestamp (shown with re-stamping off, so the rejection stays on the record).
        var evil = new TestReplica(server, "evil", physicalClock: future, options: new BsyncOptions<Note> { RestampSkewedWrites = false });
        var good = new TestReplica(server, "good", physicalClock: world);

        await evil.Engine.WriteAsync(new Note { Id = "evil" });
        var evilResult = await evil.Engine.SyncAsync();
        await good.Engine.WriteAsync(new Note { Id = "good" });
        await good.Engine.SyncAsync();

        Assert.AreEqual(1, evilResult.Rejected);
        Assert.AreEqual("clock-skew", (await evil.RecordAsync("evil")).Rejection!.ErrorCode);
        Assert.DoesNotContain(n => n.Id == "evil", server.Server.Snapshot());
        Assert.IsTrue(server.Get("good").UpdatedAt.WallTime <= world.NowMilliseconds());

        // By default (ADR-017 part 2) the replica re-stamps the write from the server's time and uploads it: the far-future
        // timestamp still never reaches the server or any other replica.
        var fixedUp = new TestReplica(server, "fixed", physicalClock: future);
        await fixedUp.Engine.WriteAsync(new Note { Id = "restamped" });
        var fixedResult = await fixedUp.Engine.SyncAsync();

        Assert.AreEqual((1, 0), (fixedResult.Pushed, fixedResult.Rejected));
        Assert.IsTrue(server.Get("restamped").UpdatedAt.WallTime <= world.NowMilliseconds() + 5_000);
        AssertEx.All(server.Server.Snapshot(), n => Assert.IsTrue(n.UpdatedAt.WallTime <= world.NowMilliseconds() + 5_000));
    }

    [TestMethod(DisplayName = "S06 T22 I12: counter overflow is rejected or carried into wall time")]
    public void S06_CounterOverflow()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new BsyncHlcTimestamp(1_000, int.MaxValue, "b"));

        var clock = new BsyncHybridLogicalClock("a", new ManualClock(1_000));
        var remote = new BsyncHlcTimestamp(1_000, BsyncHlcTimestamp.MaxCounter, "b");
        var next = clock.Update(remote);

        Assert.IsTrue(next > remote);
        Assert.AreEqual(1_001, next.WallTime);
        Assert.AreEqual(0, next.Counter);
        Assert.IsTrue(clock.Now() > next);
    }

    [TestMethod(DisplayName = "S07 T24 I12: encoded ordering matches numeric ordering at the counter boundary")]
    public void S07_EncodedOrderingAtBoundary()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new BsyncHlcTimestamp(1_000, 1_000_000, "n"));

        var a = new BsyncHlcTimestamp(1_000, BsyncHlcTimestamp.MaxCounter, "n");
        var b = new BsyncHlcTimestamp(1_001, 0, "n");
        Assert.IsTrue(a < b);
        Assert.IsTrue(string.CompareOrdinal(a.Encode(), b.Encode()) < 0);
    }

    [TestMethod(DisplayName = "S08 T23 I12: a restarted replica does not reuse a timestamp")]
    public async Task S08_RestartDoesNotReuseTimestamp()
    {
        var frozen = new ManualClock(1_000);
        var server = InMemorySyncServerRef.Create();
        var durable = new BsyncInMemoryLocalStore<Note>(NoteJson.Clone);

        var first = new TestReplica(server, "a", physicalClock: frozen, store: durable);
        var t1 = (await first.Engine.WriteAsync(new Note { Id = "n1" })).UpdatedAt;

        var restarted = new TestReplica(server, "a", physicalClock: frozen, store: durable);
        var t2 = (await restarted.Engine.WriteAsync(new Note { Id = "n2" })).UpdatedAt;

        Assert.IsTrue(t2 > t1);
    }

    [TestMethod(DisplayName = "S09 T01 I08: out-of-range options are rejected")]
    [DataRow(0, 1, 1, 1, 1)]
    [DataRow(1, 0, 1, 1, 1)]
    [DataRow(1, 1, 0, 1, 1)]
    [DataRow(1, 1, 1, 0, 1)]
    [DataRow(1, 1, 1, 1, 0)]
    public void S09_InvalidOptionsAreRejected(int pushBatch, int pullBatch, int pushBatches, int pullPages, int conflictRetries)
    {
        var options = new BsyncOptions<Note>
        {
            PushBatchSize = pushBatch,
            PullBatchSize = pullBatch,
            MaxPushBatches = pushBatches,
            MaxPullPages = pullPages,
            MaxConflictRetries = conflictRetries,
        };

        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new TestReplica(InMemorySyncServerRef.Create(), "a", options: options));
    }

    [TestMethod(DisplayName = "S10 T25 I11: last-write-wins does not depend on upload order")]
    [DataRow(true)]
    [DataRow(false)]
    public async Task S10_LastWriteWinsIsUploadOrderIndependent(bool aUploadsFirst)
    {
        var world = new ManualClock(100_000);
        var server = InMemorySyncServerRef.Create(world);
        var clockA = new ManualClock(10_000);
        var clockB = new ManualClock(10_000);
        var lww = new BsyncLastWriteWinsConflictHandler<Note>();
        var a = new TestReplica(server, "a", lww, physicalClock: clockA);
        var b = new TestReplica(server, "b", lww, physicalClock: clockB);

        await a.Engine.WriteAsync(new Note { Id = "n1", Title = "base" });
        await a.Engine.SyncAsync();
        await b.Engine.SyncAsync();

        clockA.Set(20_000);
        clockB.Set(30_000);
        await a.Engine.WriteAsync(new Note { Id = "n1", Title = "A" });
        await b.Engine.WriteAsync(new Note { Id = "n1", Title = "B" });

        var (first, second) = aUploadsFirst ? (a, b) : (b, a);
        await first.Engine.SyncAsync();
        await second.Engine.SyncAsync();
        await first.Engine.SyncAsync();

        Assert.AreEqual("B", server.Get("n1").Title);
        Assert.AreEqual(30_000, server.Get("n1").UpdatedAt.WallTime); // origin timestamp preserved
        Assert.AreEqual("B", (await a.RecordAsync("n1")).Current.Title);
        Assert.AreEqual("B", (await b.RecordAsync("n1")).Current.Title);
    }
}
