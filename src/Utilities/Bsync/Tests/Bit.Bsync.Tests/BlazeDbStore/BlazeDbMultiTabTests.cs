using System.Collections.Concurrent;
using System.Diagnostics.Metrics;
using Bit.BlazeDb;
using Bit.Bsync.Tests.TestSupport;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.BlazeDbStore;

/// <summary>
/// O19 E1: BlazeDb's multi-tab mode, with "tabs" as service providers in one process sharing an in-memory database, a
/// writer lock and a channel (as OPFS, a Web Lock and a BroadcastChannel do in the browser): one tab writes, the others
/// read a replica and send their writes to it, and another takes over when the writer closes.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class BlazeDbMultiTabTests
{
    private static readonly BsyncCollection<Note> Notes = new("notes", NoteJsonContext.Default.Note, []);

    // Set around the operations a test measures, so BlazeDb measurements of tests running in parallel are not counted.
    private static readonly AsyncLocal<bool> Measuring = new();

    private static BsyncRecordUpdate<Note> Write(string id, string title, long wall = 5) =>
        new(id, _ => new BsyncRecord<Note>(new Note { Id = id, Title = title, UpdatedAt = new BsyncHlcTimestamp(wall, 0, "n") }, null, IsDirty: true) { LocalRevision = 1 });

    // A follower may run it on a replica that has not reloaded the writer's latest write yet (absent here): the writer then
    // refuses the rows and the follower runs it again on fresh state, so each append still lands exactly once.
    private static BsyncRecordUpdate<Note> Append(string id, string suffix) =>
        new(id, record => new BsyncRecord<Note>(
            new Note { Id = id, Title = (record?.Current.Title ?? "") + suffix, UpdatedAt = record?.Current.UpdatedAt ?? new BsyncHlcTimestamp(5, 0, "n") },
            null,
            IsDirty: true) { LocalRevision = (record?.LocalRevision ?? 0) + 1 });

    [TestMethod(DisplayName = "#16054: a tab gets the key from a tab that has the account open; without the option each tab asks the application")]
    public async Task TabsShareTheKey()
    {
        var environment = new TabEnvironment();
        var asked = 0;
        var key = Enumerable.Range(0, 32).Select(i => (byte)i).ToArray();
        await using var first = Tab(environment, () => { asked++; return key; }, share: true);
        await using var second = Tab(environment, () => { asked++; return key; }, share: true);
        await using var writer = await OpenAsync(first);
        await writer.UpdateAsync([Write("n1", "sealed")]);
        Assert.AreEqual(1, asked);

        var follower = await OpenAsync(second);
        Assert.AreEqual(1, asked, "The second tab asked the first.");
        await Eventually(async () => (await follower.GetAsync("n1"))?.Current.Title == "sealed", "The key opened the replica.");
        await follower.DisposeAsync();

        await using var alone = Tab(environment, () => { asked++; return key; }, share: false);
        await using var opened = await OpenAsync(alone);
        Assert.AreEqual(2, asked);

        // A tab with the key from before a change must not lock the others out: the application is asked then.
        await writer.DisposeAsync();
        await opened.DisposeAsync();
        await using var stale = await BsyncBlazeDbTabHub.OpenAsync(environment, "bob", TimeSpan.FromSeconds(2), (storage, _, _) => Task.FromResult(storage),
            async (storage, readOnly, ct) => await BlazeDbDatabase.OpenAsync(new BlazeDbDatabaseOptions { Storage = storage, ReadOnly = readOnly }.AddBsyncReplicaTables(), ct),
            CancellationToken.None, sharesKey: true, new byte[32]);
        await Assert.ThrowsExactlyAsync<BsyncLocalStoreUnavailableException>(() => second.OpenStoreAsync("bob", Notes, CancellationToken.None));
        Assert.AreEqual(3, asked, "Only the application's own key may encrypt a plain replica.");
    }

    [TestMethod(DisplayName = "#16054: a tab too busy to answer at once still shares its key; without any other tab the application is asked soon")]
    public async Task BusyTabStillSharesTheKey()
    {
        var environment = new TabEnvironment();
        var key = Enumerable.Repeat((byte)7, 32).ToArray();
        await using var first = Tab(environment, () => key);
        await using var writer = await OpenAsync(first);
        await writer.UpdateAsync([Write("n1", "sealed")]);
        await using var channel = await environment.OpenChannelAsync("alice", CancellationToken.None);
        channel.Received += message =>
        {
            if (message.Kind == BsyncBlazeDbTabMessage.KeyRequest)
            {
                _ = Task.Delay(BsyncBlazeDbTabHub.KeyTimeout + TimeSpan.FromMilliseconds(300)).ContinueWith(
                    _ => channel.Post(new BsyncBlazeDbTabMessage(BsyncBlazeDbTabMessage.KeyAnswer, "busy-tab") { To = message.From, Key = key }), TaskScheduler.Default);
            }
        };
        var asked = 0;
        await using var second = Tab(environment, () => { asked++; return key; }, share: true);
        await using (var opened = await OpenAsync(second))
        {
            Assert.AreEqual("sealed", (await opened.GetAsync("n1"))!.Current.Title);
        }

        Assert.AreEqual(0, asked, "The answer came late, but the other tab holds the replica, so it was waited for.");

        await using var alone = (BsyncBlazeDbTabStore<Note>)await second.OpenStoreAsync("carol", Notes, CancellationToken.None);
        Assert.AreEqual(1, asked, "No tab holds that account's replica.");
    }

    [TestMethod(DisplayName = "#16054: after the key changed, a tab that is still told the old one asks the application")]
    public async Task OldSharedKeyFallsBackToTheApplication()
    {
        var environment = new TabEnvironment();
        var (oldKey, newKey) = (new byte[32], Enumerable.Repeat((byte)9, 32).ToArray());
        await using var first = Tab(environment, () => oldKey, share: true);
        await using (var writer = await OpenAsync(first))
        {
            await writer.UpdateAsync([Write("n1", "sealed")]);
        }

        await first.RotateKeyAsync("alice", oldKey, newKey, CancellationToken.None);
        await using var open = await environment.TryHoldAsync("alice", exclusive: false, default);
        await using var channel = await environment.OpenChannelAsync("alice", CancellationToken.None);
        channel.Received += message =>
        {
            if (message.Kind == BsyncBlazeDbTabMessage.KeyRequest)
            {
                channel.Post(new BsyncBlazeDbTabMessage(BsyncBlazeDbTabMessage.KeyAnswer, "old-tab") { To = message.From, Key = oldKey });
            }
        };
        var asked = 0;
        await using var second = Tab(environment, () => { asked++; return newKey; }, share: true);
        await using var opened = await OpenAsync(second);
        Assert.AreEqual(1, asked);
        Assert.AreEqual("sealed", (await opened.GetAsync("n1"))!.Current.Title);
    }

    [TestMethod(DisplayName = "#16054: a replica deleted while another tab still has it open starts again with the application's new key, not the other tab's")]
    public async Task NewReplicaGetsTheApplicationsKey()
    {
        var environment = new TabEnvironment();
        var (oldKey, newKey) = (new byte[32], Enumerable.Repeat((byte)9, 32).ToArray());
        var current = oldKey;
        await using (var first = Tab(environment, () => current, share: true))
        {
            await using var second = Tab(environment, () => oldKey, share: true);
            var writer = await OpenAsync(first);
            await writer.UpdateAsync([Write("n1", "old")]);
            await using var follower = await OpenAsync(second);
            await writer.DisposeAsync();
            await first.DeleteReplicaAsync("alice", "notes", CancellationToken.None);

            // The other tab may take over as the writer now, but must not create the replica again under its key.
            Assert.AreEqual("key", (await Assert.ThrowsExactlyAsync<BsyncLocalStoreUnavailableException>(async () => await (await second.HubAsync("alice", default))!.TryBecomeWriterAsync(default))).Reason);
            current = newKey;
            await using var fresh = await OpenAsync(first);
            await fresh.UpdateAsync([Write("n2", "new")]);
        }

        await using var later = Tab(environment, () => newKey);
        await using var opened = await OpenAsync(later);
        Assert.AreEqual("new", (await opened.GetAsync("n2"))!.Current.Title);
    }

    [TestMethod(DisplayName = "#16054: a key change is refused while another tab has the replica open, also when that tab is not its writer")]
    public async Task KeyChangeWaitsForEveryTab()
    {
        var environment = new TabEnvironment();
        var (key, otherKey) = (new byte[32], Enumerable.Repeat((byte)9, 32).ToArray());
        await using var first = Tab(environment, () => key);
        await using var second = Tab(environment, () => key);
        var writer = await OpenAsync(first);
        await writer.UpdateAsync([Write("n1", "sealed")]);
        var follower = await OpenAsync(second);
        await writer.DisposeAsync();
        Assert.AreEqual("blocked", (await Assert.ThrowsExactlyAsync<BsyncLocalStoreUnavailableException>(() => first.RotateKeyAsync("alice", key, otherKey, CancellationToken.None))).Reason);
        await follower.UpdateAsync([Write("n2", "still works")]);
        await follower.DisposeAsync();
        await first.RotateKeyAsync("alice", key, otherKey, CancellationToken.None);
    }

    [TestMethod(DisplayName = "#16054: on a full device an encrypted replica without a check still opens, and one that must be encrypted first says why it does not")]
    public async Task FullDeviceStillReads()
    {
        var environment = new TabEnvironment();
        var key = new byte[32];
        await using var encrypted = Tab(environment, () => key);
        await using (var store = await OpenAsync(encrypted))
        {
            await store.UpdateAsync([Write("n1", "sealed")]);
        }

        await environment.DeleteFileAsync("alice", BsyncBlazeDbEncryption.CheckFile);
        environment.Full = true;
        await using (var store = await OpenAsync(encrypted))
        {
            Assert.AreEqual("sealed", (await store.GetAsync("n1"))!.Current.Title);
        }

        environment = new TabEnvironment();
        await using (var plain = Tab(environment))
        {
            await using var store = await OpenAsync(plain);
            await store.UpdateAsync([Write("n1", "plain")]);
        }

        environment.Full = true;
        await using var sealing = Tab(environment, () => key);
        Assert.AreEqual("quota", (await Assert.ThrowsExactlyAsync<BsyncLocalStoreUnavailableException>(() => OpenAsync(sealing))).Reason);
        environment.Full = false;
        await using var opened = await OpenAsync(sealing);
        Assert.AreEqual("plain", (await opened.GetAsync("n1"))!.Current.Title);
    }

    [TestMethod(DisplayName = "#16054: a tab waits for no key when the account has none, and gets one from a tab that is still opening; the application is handed it")]
    public async Task KeyRequestsAreAnsweredSoon()
    {
        var environment = new TabEnvironment();
        await using var plain = Tab(environment, () => null, share: true);
        await using var alsoPlain = Tab(environment, () => null, share: true);
        await using (await OpenAsync(plain))
        {
            var elapsed = System.Diagnostics.Stopwatch.StartNew();
            await using var second = await OpenAsync(alsoPlain);
            Assert.IsLessThan(TimeSpan.FromSeconds(1), elapsed.Elapsed);
        }

        environment = new TabEnvironment();
        var key = Enumerable.Repeat((byte)7, 32).ToArray();
        await using var opening = Tab(environment, () => key, share: true);
        byte[]? received = null;
        await using var locked = Tab(environment, () => throw new BsyncReplicaKeyUnavailableException(locked: true), share: true, (_, account, shared) => received = account == "alice" ? shared : null);
        var slow = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        environment.Opening = slow.Task;
        var first = OpenAsync(opening);
        var waiting = OpenAsync(locked);
        await Task.Delay(BsyncBlazeDbTabHub.KeyTimeout + TimeSpan.FromMilliseconds(200));
        Assert.IsFalse(waiting.IsCompleted, "The other tab is opening the replica: it answers once it has.");
        slow.SetResult();
        await using var writer = await first;
        await using var follower = await waiting;
        Assert.AreSequenceEqual(key, received!);
    }

    private static BsyncBlazeDbAccountDatabases Tab(TabEnvironment environment, Func<byte[]?>? key = null, bool share = false, Action<IServiceProvider, string, byte[]>? received = null, string registered = "notes") =>
        new(new ServiceCollection().BuildServiceProvider(), new BsyncBlazeDbOptions
        {
            Backend = BsyncBlazeDbBackend.InMemory,
            MultiTab = true,
            TabEnvironment = environment,
            LockTimeout = TimeSpan.FromSeconds(2),
            EncryptionKey = key is null ? null : (_, _, _) => Task.FromResult(key()),
            ShareEncryptionKey = share,
            EncryptionKeyReceived = received,
        }, () => [registered]);

    [TestMethod(DisplayName = "#16054: a collection only another tab's version registers keeps an unreadable database, too")]
    public async Task CollectionOfAnotherTabKeepsALockedDatabase()
    {
        var environment = new TabEnvironment();
        var key = Enumerable.Repeat((byte)7, 32).ToArray();
        await using (var older = Tab(environment, () => key, registered: "tasks"))
        await using (var newer = Tab(environment, () => key))
        {
            await using var writer = await older.OpenStoreAsync("alice", new BsyncCollection<Note>("tasks", NoteJsonContext.Default.Note, []), CancellationToken.None) as IAsyncDisposable;
            await using var follower = await OpenAsync(newer);
            await follower.UpdateAsync([Write("n1", "unsynced")]);
        }

        await using var locked = Tab(environment, () => throw new BsyncReplicaKeyUnavailableException(locked: true), registered: "tasks");
        Assert.IsEmpty(await locked.DeleteReplicasAsync("alice", ["tasks"], CancellationToken.None));
        await Assert.ThrowsExactlyAsync<BsyncReplicaKeyUnavailableException>(() => locked.DeleteReplicaAsync("alice", "tasks", CancellationToken.None));
        Assert.AreSequenceEqual(["tasks"], await locked.DeleteReplicasAsync("alice", ["tasks", "notes"], CancellationToken.None));
    }

    private static async Task<BsyncBlazeDbTabStore<Note>> OpenAsync(BsyncBlazeDbAccountDatabases tab) =>
        (BsyncBlazeDbTabStore<Note>)await tab.OpenStoreAsync("alice", Notes, CancellationToken.None);

    private static async Task Eventually(Func<Task<bool>> condition, string because)
    {
        for (var attempt = 0; attempt < 200; attempt++)
        {
            if (await condition())
            {
                return;
            }

            await Task.Delay(25);
        }

        Assert.Fail(because);
    }

    [TestMethod(DisplayName = "O19 E1: a speculative write whose rollback fails leaves the replica stale, so the next read reloads it instead of seeing phantom rows")]
    public async Task FailedSpeculativeRollbackReloadsTheReplica()
    {
        var environment = new TabEnvironment();
        var comparer = new SwitchableComparer();
        var probes = ProbeTable(comparer);
        Task<BsyncBlazeDbTabHub> Open() => BsyncBlazeDbTabHub.OpenAsync(environment, "alice", TimeSpan.FromSeconds(2), (storage, _, _) => Task.FromResult(storage),
            async (storage, readOnly, ct) => await BlazeDbDatabase.OpenAsync(new BlazeDbDatabaseOptions { Storage = storage, ReadOnly = readOnly }.AddTable(probes), ct),
            CancellationToken.None);
        await using var writer = await Open();
        writer.Database.GetTable(probes).Insert(new Probe(1, 10));
        await writer.Database.FlushAsync();
        await using var follower = await Open();
        Assert.IsFalse(follower.IsWriter);

        // Undoing the speculative insert fails (an index comparer throws), so the row stays in the replica's memory.
        var error = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => follower.SpeculateAsync((database, _) =>
        {
            database.GetTable(probes).Insert(new Probe(2, 20));
            comparer.Refuse = true;
            return Task.FromResult(0);
        }, CancellationToken.None));
        Assert.AreEqual("comparer refuses", error.Message);
        comparer.Refuse = false;

        await follower.EnsureFreshAsync(CancellationToken.None);
        Assert.IsFalse(follower.Database.GetTable(probes).Contains(2), "The phantom row is gone after the reload.");
        Assert.IsEmpty(follower.Database.VerifyIntegrity());
        Assert.AreEqual(1, follower.Database.GetTable(probes).Count);
    }

    private sealed record Probe(int Id, int Age);

    private sealed class SwitchableComparer : IComparer<int>
    {
        public bool Refuse { get; set; }

        public int Compare(int x, int y) => Refuse ? throw new InvalidOperationException("comparer refuses") : x.CompareTo(y);
    }

    private static BlazeDbTableDescriptor<int, Probe> ProbeTable(SwitchableComparer comparer) => new(
        "probes",
        static p => p.Id,
        static (writer, row) =>
        {
            writer.WriteTag(1, BlazeDbWireType.VarInt);
            writer.WriteVarInt(row.Id);
            writer.WriteTag(2, BlazeDbWireType.VarInt);
            writer.WriteVarInt(row.Age);
        },
        static (ref BlazeDbBufferReader reader) =>
        {
            var (id, age) = (0, 0);
            while (reader.Remaining > 0)
            {
                var (field, wireType) = reader.ReadTag();
                switch (field)
                {
                    case 1: id = (int)reader.ReadVarInt(); break;
                    case 2: age = (int)reader.ReadVarInt(); break;
                    default: reader.SkipField(wireType); break;
                }
            }

            return new Probe(id, age);
        },
        static (writer, key) => writer.WriteVarInt(key),
        static (ref BlazeDbBufferReader reader) => (int)reader.ReadVarInt(),
        [new BlazeDbOrderedIndexDefinition<Probe, int>("Age", static p => p.Age, comparer)]);

    [TestMethod(DisplayName = "O19 E1: the first tab writes; another tab reads a replica, and its writes go through the writer and back")]
    public async Task FollowerWritesThroughTheWriter()
    {
        var environment = new TabEnvironment();
        await using var first = Tab(environment);
        await using var second = Tab(environment);
        await using var writer = await OpenAsync(first);
        await using var follower = await OpenAsync(second);
        var firstHub = (await first.HubAsync("alice", CancellationToken.None))!;
        var secondHub = (await second.HubAsync("alice", CancellationToken.None))!;

        await follower.UpdateAsync([Write("from-follower", "hello")]);
        await writer.UpdateAsync([Write("from-writer", "world")]);

        Assert.IsTrue(firstHub.IsWriter);
        Assert.IsFalse(secondHub.IsWriter);
        Assert.AreEqual("hello", (await writer.GetAsync("from-follower"))!.Current.Title);
        Assert.AreEqual("hello", (await follower.GetAsync("from-follower"))!.Current.Title, "A follower reads its own write.");
        await Eventually(async () => (await follower.GetAsync("from-writer"))?.Current.Title == "world", "The follower reloads after the writer's write.");
        Assert.AreEqual(2, await follower.CountDirtyAsync());
        Assert.AreEqual(await writer.GetReplicaIdentityAsync(), await follower.GetReplicaIdentityAsync(), "One replica, one identity.");
        Assert.AreEqual(0, environment.WritesBy(secondHub), "A follower never writes the database's storage.");
    }

    [TestMethod(DisplayName = "O19 E1: a follower's write copies no database, and the follower catches up by replaying only the writer's new log records")]
    public async Task FollowerWritesWithoutCopyingTheReplica()
    {
        var environment = new TabEnvironment();
        await using var first = Tab(environment);
        await using var second = Tab(environment);
        await using var writer = await OpenAsync(first);
        await using var follower = await OpenAsync(second);
        await writer.UpdateAsync([Write("untouched", "kept"), Write("edited", "before")]);
        await Eventually(async () => (await follower.GetAsync("edited"))?.Current.Title == "before", "The follower reloads after the writer's write.");
        var replica = follower.Database;
        var rows = BsyncBlazeDbTables.Of(replica).Records;
        var untouched = rows.Get(BsyncBlazeDbTables.RecordKey("notes", "untouched"))!;

        // Every database BlazeDb opens - the private copy a follower's write used to run on - recovers it from storage.
        var recoveries = 0;
        using var listener = new MeterListener
        {
            InstrumentPublished = (instrument, listener) =>
            {
                if (instrument.Meter.Name == BlazeDbDiagnostics.MeterName && instrument.Name == "blazedb.recovery.duration")
                {
                    listener.EnableMeasurementEvents(instrument);
                }
            },
        };
        listener.SetMeasurementEventCallback<double>((_, _, _, _) =>
        {
            if (Measuring.Value)
            {
                Interlocked.Increment(ref recoveries);
            }
        });
        listener.Start();
        Measuring.Value = true;
        try
        {
            await follower.UpdateAsync([Write("edited", "after"), Write("added", "new")]);
        }
        finally
        {
            Measuring.Value = false;
        }

        Assert.AreEqual(0, recoveries, "The follower's write ran on its replica, not on a copy opened for it.");
        Assert.AreEqual("after", (await follower.GetAsync("edited"))!.Current.Title, "A follower reads its own write.");
        Assert.AreEqual("new", (await follower.GetAsync("added"))!.Current.Title);
        Assert.AreSame(replica, follower.Database);
        Assert.AreSame(untouched, rows.Get(BsyncBlazeDbTables.RecordKey("notes", "untouched")), "The reload replayed the writer's new records; it did not rebuild the replica.");
        Assert.AreEqual("after", (await writer.GetAsync("edited"))!.Current.Title);
        Assert.AreEqual("new", (await writer.GetAsync("added"))!.Current.Title);
        Assert.AreEqual(3, await follower.CountDirtyAsync());
        Assert.IsEmpty(replica.VerifyIntegrity());
    }

    [TestMethod(DisplayName = "O19 E1: a follower's write that fails changes nothing in any tab; a collection only the follower opened is prepared through the writer")]
    public async Task FollowerWriteThatFailsLeavesNoTrace()
    {
        var environment = new TabEnvironment();
        await using var first = Tab(environment);
        await using var second = Tab(environment);
        await using var writer = await OpenAsync(first);
        await using var follower = await OpenAsync(second);
        await follower.UpdateAsync([Write("n", "kept")]);

        await Assert.ThrowsAsync<InvalidOperationException>(() => follower.UpdateAsync(
        [
            Write("other", "never"),
            new BsyncRecordUpdate<Note>("n", _ => throw new InvalidOperationException("the transform fails")),
        ]));

        Assert.IsNull(await follower.GetAsync("other"));
        Assert.IsNull(await writer.GetAsync("other"));
        Assert.AreEqual("kept", (await follower.GetAsync("n"))!.Current.Title);
        Assert.AreEqual(1, await follower.CountDirtyAsync());
        Assert.IsEmpty(follower.Database.VerifyIntegrity());

        // A collection the writer tab never opened: the follower prepares its identity speculatively and the writer applies it.
        var drafts = new BsyncCollection<Note>("drafts", NoteJsonContext.Default.Note, []);
        var followerDrafts = (BsyncBlazeDbTabStore<Note>)await second.OpenStoreAsync("alice", drafts, CancellationToken.None);
        await using (followerDrafts)
        {
            await followerDrafts.UpdateAsync([Write("d", "draft")]);
            var writerDrafts = (BsyncBlazeDbTabStore<Note>)await first.OpenStoreAsync("alice", drafts, CancellationToken.None);
            await using (writerDrafts)
            {
                Assert.AreEqual("draft", (await writerDrafts.GetAsync("d"))!.Current.Title);
                Assert.AreEqual(await writerDrafts.GetReplicaIdentityAsync(), await followerDrafts.GetReplicaIdentityAsync());
            }
        }

        Assert.AreEqual(0, environment.WritesBy((await second.HubAsync("alice", CancellationToken.None))!), "A follower never writes the database's storage.");
    }

    [TestMethod(DisplayName = "O19 E1 I03: concurrent writes of the writer and a follower to one record all apply, each exactly once")]
    public async Task ConcurrentWritesStayIsolated()
    {
        var environment = new TabEnvironment();
        await using var first = Tab(environment);
        await using var second = Tab(environment);
        await using var writer = await OpenAsync(first);
        await using var follower = await OpenAsync(second);
        await writer.UpdateAsync([Write("n", "")]);

        await Task.WhenAll(
            Task.WhenAll(Enumerable.Range(0, 4).Select(i => writer.UpdateAsync([Append("n", "w")]))),
            Task.WhenAll(Enumerable.Range(0, 4).Select(i => follower.UpdateAsync([Append("n", "f")]))));

        var title = (await writer.GetAsync("n"))!.Current.Title;
        Assert.AreEqual(4, title.Count(c => c == 'w'), title);
        Assert.AreEqual(4, title.Count(c => c == 'f'), title);
    }

    [TestMethod(DisplayName = "O19 E1: when the writer tab closes, a follower takes the writer lock over and keeps every acknowledged write")]
    public async Task FollowerTakesOverWhenTheWriterCloses()
    {
        var environment = new TabEnvironment();
        var first = Tab(environment);
        await using var second = Tab(environment);
        var writer = await OpenAsync(first);
        await using var follower = await OpenAsync(second);
        var hub = (await second.HubAsync("alice", CancellationToken.None))!;
        await follower.UpdateAsync([Write("kept", "before")]);

        // The writer tab closes: its database is flushed and the lock released.
        await writer.DisposeAsync();
        await first.DisposeAsync();
        var previous = BsyncBlazeDbTabHub.RequestTimeout;
        BsyncBlazeDbTabHub.RequestTimeout = TimeSpan.FromMilliseconds(300);
        try
        {
            // The next write finds no writer, takes the lock over and runs again as the writer.
            await follower.UpdateAsync([Write("after", "takeover")]);
        }
        finally
        {
            BsyncBlazeDbTabHub.RequestTimeout = previous;
        }

        Assert.IsTrue(hub.IsWriter);
        Assert.AreEqual("before", (await follower.GetAsync("kept"))!.Current.Title);
        Assert.AreEqual("takeover", (await follower.GetAsync("after"))!.Current.Title);

        // A third tab now follows the new writer.
        await using var third = Tab(environment);
        await using var late = await OpenAsync(third);
        Assert.IsFalse((await third.HubAsync("alice", CancellationToken.None))!.IsWriter);
        Assert.AreEqual("takeover", (await late.GetAsync("after"))!.Current.Title);
    }

    [TestMethod(DisplayName = "O19 E1: a follower's write that cannot reach any writer fails as blocked and changes nothing")]
    public async Task WriteWithoutAWriterFails()
    {
        var environment = new TabEnvironment();
        await using var first = Tab(environment);
        await using var second = Tab(environment);
        await using var writer = await OpenAsync(first);
        await using var follower = await OpenAsync(second);

        // The writer still holds the lock but hears nothing (a frozen tab).
        environment.Mute((await first.HubAsync("alice", CancellationToken.None))!);
        var previous = BsyncBlazeDbTabHub.RequestTimeout;
        BsyncBlazeDbTabHub.RequestTimeout = TimeSpan.FromMilliseconds(50);
        try
        {
            var error = await Assert.ThrowsExactlyAsync<BsyncLocalStoreUnavailableException>(() => follower.UpdateAsync([Write("lost", "never")]));
            Assert.AreEqual("blocked", error.Reason);
        }
        finally
        {
            BsyncBlazeDbTabHub.RequestTimeout = previous;
        }

        Assert.IsNull(await writer.GetAsync("lost"));
    }

    [TestMethod(DisplayName = "O19 E1 I03: a request the writer takes up only after the follower stopped waiting is refused unapplied, so the write the follower runs again lands exactly once")]
    public async Task LateRequestIsRefusedNotApplied()
    {
        var environment = new TabEnvironment();
        await using var first = Tab(environment);
        await using var second = Tab(environment);
        await using var writer = await OpenAsync(first);
        await using var follower = await OpenAsync(second);
        await writer.UpdateAsync([Write("n", "")]);
        await Eventually(async () => (await follower.GetAsync("n")) is not null, "The follower reloads after the writer's write.");

        // The writer takes the first request up only once the follower gave up on it and sent the write again.
        environment.HoldNextRequest();
        using (ShortRequests(TimeSpan.FromMilliseconds(100)))
        {
            await follower.UpdateAsync([Append("n", "f")]);
        }

        var record = (await writer.GetAsync("n"))!;
        Assert.AreEqual(("f", 2L), (record.Current.Title, record.LocalRevision), "The late request did not land next to the write run again.");
        Assert.AreEqual("f", (await follower.GetAsync("n"))!.Current.Title);
    }

    [TestMethod(DisplayName = "O19 E1 I03: a request the writer took up is awaited however slowly it applies it, and never run again meanwhile")]
    public async Task AcceptedRequestIsAwaited()
    {
        var environment = new TabEnvironment();
        await using var first = Tab(environment);
        await using var second = Tab(environment);
        await using var writer = await OpenAsync(first);
        await using var follower = await OpenAsync(second);
        await writer.UpdateAsync([Write("n", "")]);
        await Eventually(async () => (await follower.GetAsync("n")) is not null, "The follower reloads after the writer's write.");

        // The writer's flush takes several times the request timeout.
        environment.WriteDelay = TimeSpan.FromMilliseconds(500);
        using (ShortRequests(TimeSpan.FromMilliseconds(100)))
        {
            await follower.UpdateAsync([Append("n", "f")]);
        }

        environment.WriteDelay = TimeSpan.Zero;
        var record = (await writer.GetAsync("n"))!;
        Assert.AreEqual(("f", 2L), (record.Current.Title, record.LocalRevision));
        Assert.IsFalse((await second.HubAsync("alice", CancellationToken.None))!.IsWriter);
    }

    [TestMethod(DisplayName = "O19 E1 I03: a follower that takes the lock over from a writer that applied its request but never answered reads from the database that the write landed")]
    public async Task TakeoverReadsWhetherTheRequestLanded()
    {
        var environment = new TabEnvironment();
        var first = Tab(environment);
        await using var second = Tab(environment);
        var writer = await OpenAsync(first);
        await using var follower = await OpenAsync(second);
        var hub = (await second.HubAsync("alice", CancellationToken.None))!;
        await writer.UpdateAsync([Write("n", "")]);
        await Eventually(async () => (await follower.GetAsync("n")) is not null, "The follower reloads after the writer's write.");

        // The writer applies the request, then freezes before its answer goes out, and later closes.
        environment.DropResponses = true;
        using (ShortRequests(TimeSpan.FromMilliseconds(100)))
        {
            var write = follower.UpdateAsync([Append("n", "f")]);
            await Eventually(async () => (await writer.GetAsync("n"))!.Current.Title == "f", "The writer applies the request.");
            await Task.Delay(300);
            Assert.IsFalse(write.IsCompleted, "The follower waits for the writer that took its request up.");
            await writer.DisposeAsync();
            await first.DisposeAsync();
            await write;
        }

        Assert.IsTrue(hub.IsWriter);
        var record = (await follower.GetAsync("n"))!;
        Assert.AreEqual(("f", 2L), (record.Current.Title, record.LocalRevision), "The write landed once; it was not run again after the takeover.");
    }

    [TestMethod(DisplayName = "O19 E1: a speculative write whose own nested rollback failed leaves the replica stale, so the next speculative write reloads it instead of being refused")]
    public async Task FailedNestedRollbackReloadsTheReplica()
    {
        var environment = new TabEnvironment();
        var comparer = new SwitchableComparer();
        var probes = ProbeTable(comparer);
        Task<BsyncBlazeDbTabHub> Open() => BsyncBlazeDbTabHub.OpenAsync(environment, "alice", TimeSpan.FromSeconds(2), (storage, _, _) => Task.FromResult(storage),
            async (storage, readOnly, ct) => await BlazeDbDatabase.OpenAsync(new BlazeDbDatabaseOptions { Storage = storage, ReadOnly = readOnly }.AddTable(probes), ct),
            CancellationToken.None);
        await using var writer = await Open();
        writer.Database.GetTable(probes).Insert(new Probe(1, 10));
        await writer.Database.FlushAsync();
        await using var follower = await Open();
        Assert.IsFalse(follower.IsWriter);

        // A unit inside the write fails and undoing its insert fails too (BlazeDb records the undo failure); the
        // transaction's own rollback then succeeds.
        void FailingUnit(BlazeDbDatabase database)
        {
            database.RunInTransaction(() =>
            {
                database.GetTable(probes).Insert(new Probe(2, 20));
                comparer.Refuse = true;
                throw new InvalidOperationException("the unit fails");
            });
        }

        var error = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => follower.SpeculateAsync((database, _) =>
        {
            try
            {
                FailingUnit(database);
            }
            finally
            {
                comparer.Refuse = false;
            }

            return Task.FromResult(0);
        }, CancellationToken.None));
        Assert.AreEqual("the unit fails", error.Message);
        var (count, _) = await follower.SpeculateAsync((database, _) => Task.FromResult(database.GetTable(probes).Count), CancellationToken.None);
        Assert.AreEqual(1, count, "The write that failed reloaded the replica; the next one runs.");

        // The same, with a write that handles the unit's failure itself and returns normally.
        await follower.SpeculateAsync((database, _) =>
        {
            try
            {
                FailingUnit(database);
            }
            catch (InvalidOperationException)
            {
            }
            finally
            {
                comparer.Refuse = false;
            }

            return Task.FromResult(0);
        }, CancellationToken.None);
        (count, _) = await follower.SpeculateAsync((database, _) => Task.FromResult(database.GetTable(probes).Count), CancellationToken.None);
        Assert.AreEqual(1, count, "A speculative transaction refused for the undo failure reloads the replica and runs.");
        Assert.IsEmpty(follower.Database.VerifyIntegrity());
    }

    private static Restore ShortRequests(TimeSpan timeout)
    {
        var previous = BsyncBlazeDbTabHub.RequestTimeout;
        BsyncBlazeDbTabHub.RequestTimeout = timeout;
        return new Restore(() => BsyncBlazeDbTabHub.RequestTimeout = previous);
    }

    private sealed class Restore(Action restore) : IDisposable
    {
        public void Dispose() => restore();
    }

    [TestMethod(DisplayName = "O19 E1: a change set the writer can never apply (another version of the app) fails at once as blocked, with the reason")]
    public async Task IncompatibleChangeSetFailsAtOnce()
    {
        var environment = new TabEnvironment();
        await using var first = Tab(environment);
        await using var second = Tab(environment);
        await using var writer = await OpenAsync(first);
        await using var follower = await OpenAsync(second);
        var secondHub = (await second.HubAsync("alice", CancellationToken.None))!;
        var key = BsyncBlazeDbTables.RecordKey("notes", "future");
        var row = System.Text.Json.Nodes.JsonNode.Parse(BsyncBlazeDbChangeSet.Json(new BsyncBlazeDbRecordRow { Key = key, Collection = "notes", Id = "future", Current = "{}", UpdatedAt = "0001" })!)!.AsObject();
        row["FutureField"] = "kept by a newer version";

        var error = await Assert.ThrowsExactlyAsync<BsyncLocalStoreUnavailableException>(() =>
            secondHub.ForwardAsync(new BsyncBlazeDbChangeSet([new(BsyncBlazeDbChangeSet.Records, key, null, row.ToJsonString())]), CancellationToken.None));

        Assert.AreEqual("blocked", error.Reason);
        StringAssert.Contains(error.Message, "incompatible versions");
        Assert.IsNull(await writer.GetAsync("future"));
    }

    [TestMethod(DisplayName = "O19 E1: sessions in two tabs: the writer's session holds the lease and pushes the follower's save; both read both")]
    public async Task SessionsShareTheReplica()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services.AddBitBsyncServerServices(bsync => bsync.UseInMemory().AddCollection<Note>("notes", NoteJsonContext.Default));
        await using var server = builder.Build();
        server.MapBitBsync(_ => "tenant", allowAnonymous: true);
        await server.StartAsync();
        var environment = new TabEnvironment();
        ServiceProvider Client() =>
            new ServiceCollection()
                .AddLogging()
                .AddBitBsyncServices(bsync => bsync
                    .UseHttp(server.GetTestServer().BaseAddress, _ => server.GetTestServer().CreateClient())
                    .UseBlazeDb(options =>
                    {
                        options.Backend = BsyncBlazeDbBackend.InMemory;
                        options.MultiTab = true;
                        options.TabEnvironment = environment;
                    })
                    .AddCollection<Note>("notes", NoteJsonContext.Default, configure: options => options with { Interval = TimeSpan.FromHours(1), FollowerRefresh = TimeSpan.FromMilliseconds(50) }))
                .BuildServiceProvider();

        await using var first = Client();
        await using var second = Client();
        var writerNotes = first.GetRequiredService<IBsyncCollection<Note>>();
        var followerNotes = second.GetRequiredService<IBsyncCollection<Note>>();
        await writerNotes.SaveAsync(new Note { Id = "w", Title = "from the writer" });
        await followerNotes.SaveAsync(new Note { Id = "f", Title = "from the follower" });

        await Eventually(async () => (await writerNotes.GetAsync("f"))?.Title == "from the follower", "The writer's session reads the follower's save.");
        await Eventually(async () => (await followerNotes.GetAsync("w"))?.Title == "from the writer", "The follower's session reads the writer's save.");
        await Eventually(() => Task.FromResult(first.GetRequiredService<BsyncSession<Note>>().Status.State != BsyncState.Follower), "The writer's session holds the lease.");
        var authority = (IBsyncDocumentReader<Note>)server.Services.GetRequiredService<IBsyncAuthority<Note>>();
        await Eventually(async () => (await authority.GetAsync(new BsyncCallContext(new(), "tenant"), "f"))?.Document.Title == "from the follower", "The writer pushes the follower's save.");
        await Eventually(() => Task.FromResult(second.GetRequiredService<BsyncSession<Note>>().Status.State == BsyncState.Follower), "The other session follows.");
    }

    /// <summary>
    /// Shared in-memory storage per account, a writer lock and an in-process broadcast channel, as the browser offers with
    /// OPFS, a Web Lock and a BroadcastChannel.
    /// </summary>
    private sealed class TabEnvironment : IBsyncBlazeDbTabEnvironment
    {
        private readonly ConcurrentDictionary<string, BlazeDbInMemoryStorage> _storages = new(StringComparer.Ordinal);
        private readonly ConcurrentDictionary<string, object> _locks = new(StringComparer.Ordinal);
        private readonly ConcurrentDictionary<string, List<Channel>> _channels = new(StringComparer.Ordinal);
        private readonly ConcurrentDictionary<object, int> _writes = new();
        private readonly Dictionary<string, int> _holds = new(StringComparer.Ordinal);
        private readonly ConcurrentBag<BsyncBlazeDbTabHub> _muted = [];
        private readonly Lock _holding = new();
        private bool _holdNext;
        private BsyncBlazeDbTabMessage? _held;

        public int WritesBy(BsyncBlazeDbTabHub hub) => _writes.GetValueOrDefault(hub.Storage);

        public void Mute(BsyncBlazeDbTabHub hub) => _muted.Add(hub);

        /// <summary>
        /// Holds the next request back until the request after it is posted, and delivers it just before that one: the
        /// writer tab takes it up late, as a frozen or busy tab does.
        /// </summary>
        public void HoldNextRequest()
        {
            lock (_holding)
            {
                _holdNext = true;
            }
        }

        /// <summary>The writer's answers are lost (a tab frozen right after it applied a request).</summary>
        public bool DropResponses { get; set; }

        /// <summary>How long each write to a writer's storage takes (a slow flush).</summary>
        public TimeSpan WriteDelay { get; set; }

        /// <summary>No write fits (the quota is used up).</summary>
        public bool Full { get; set; }

        public ValueTask DeleteFileAsync(string account, string name) => _storages[account].DeleteAsync(name);

        /// <summary>Completes when the storage a tab opens is there (a slow disk).</summary>
        public Task Opening { get; set; } = Task.CompletedTask;

        public async Task<IBlazeDbStorage> CreateWriterStorageAsync(string account, CancellationToken cancellationToken)
        {
            await Opening;
            var holder = new object();
            if (!_locks.TryAdd(account, holder))
            {
                throw new BlazeDbDatabaseLockedException("Another tab holds the database.");
            }

            return new Storage(this, _storages.GetOrAdd(account, _ => new BlazeDbInMemoryStorage()), () => _locks.TryRemove(KeyValuePair.Create(account, holder)), writable: true);
        }

        public async Task<IBlazeDbStorage?> CreateReadOnlyStorageAsync(string account, CancellationToken cancellationToken) =>
            _storages.TryGetValue(account, out var storage) && (await storage.ListAsync(cancellationToken)).Count > 0
                ? new Storage(this, storage, null, writable: false)
                : null;

        // How many tabs have the account's database open, or -1 while one holds it alone.
        public Task<IAsyncDisposable?> TryHoldAsync(string account, bool exclusive, CancellationToken cancellationToken)
        {
            lock (_holds)
            {
                var holders = _holds.GetValueOrDefault(account);
                if (holders < 0 || (exclusive && holders > 0))
                {
                    return Task.FromResult<IAsyncDisposable?>(null);
                }

                _holds[account] = exclusive ? -1 : holders + 1;
            }

            return Task.FromResult<IAsyncDisposable?>(new Hold(() =>
            {
                lock (_holds)
                {
                    _holds[account] = exclusive ? 0 : _holds[account] - 1;
                }
            }));
        }

        private sealed class Hold(Action release) : IAsyncDisposable
        {
            private Action? _release = release;

            public ValueTask DisposeAsync()
            {
                Interlocked.Exchange(ref _release, null)?.Invoke();
                return ValueTask.CompletedTask;
            }
        }

        public Task<IBsyncBlazeDbTabChannel> OpenChannelAsync(string account, CancellationToken cancellationToken)
        {
            var peers = _channels.GetOrAdd(account, _ => []);
            var channel = new Channel(this, peers);
            lock (peers)
            {
                peers.Add(channel);
            }

            return Task.FromResult<IBsyncBlazeDbTabChannel>(channel);
        }

        private sealed class Storage(TabEnvironment environment, BlazeDbInMemoryStorage inner, Action? release, bool writable) : IBlazeDbEnumerableStorage, IDisposable
        {
            public ValueTask<byte[]?> ReadAsync(string name, CancellationToken cancellationToken = default) => inner.ReadAsync(name, cancellationToken);

            public async ValueTask WriteAtomicAsync(string name, ReadOnlyMemory<byte> data, CancellationToken cancellationToken = default)
            {
                Count();
                Need(data.Length);
                await DelayAsync(cancellationToken);
                await inner.WriteAtomicAsync(name, data, cancellationToken);
            }

            public async ValueTask AppendAsync(string name, ReadOnlyMemory<byte> data, CancellationToken cancellationToken = default)
            {
                Count();
                Need(data.Length);
                await DelayAsync(cancellationToken);
                await inner.AppendAsync(name, data, cancellationToken);
            }

            private Task DelayAsync(CancellationToken cancellationToken) =>
                environment.WriteDelay > TimeSpan.Zero ? Task.Delay(environment.WriteDelay, cancellationToken) : Task.CompletedTask;

            public ValueTask DeleteAsync(string name, CancellationToken cancellationToken = default)
            {
                Count();
                return inner.DeleteAsync(name, cancellationToken);
            }

            public ValueTask<IReadOnlyCollection<string>> ListAsync(CancellationToken cancellationToken = default) => inner.ListAsync(cancellationToken);

            public void Dispose() => release?.Invoke();

            private void Count()
            {
                environment._writes.AddOrUpdate(this, 1, (_, count) => count + 1);
                if (!writable)
                {
                    throw new InvalidOperationException("A read-only storage was written.");
                }
            }

            private void Need(long bytes)
            {
                if (environment.Full)
                {
                    throw new BlazeDbStorageQuotaExceededException(new BlazeDbStorageQuota(0, 0), bytes);
                }
            }
        }

        /// <summary>Delivers each message to every other channel of the account, in order, asynchronously as a BroadcastChannel does.</summary>
        private sealed class Channel(TabEnvironment environment, List<Channel> peers) : IBsyncBlazeDbTabChannel
        {
            private readonly Lock _order = new();
            private Task _tail = Task.CompletedTask;
            private bool _closed;

            public event Action<BsyncBlazeDbTabMessage>? Received;

            public void Post(BsyncBlazeDbTabMessage message)
            {
                // A frozen writer tab hears no request (an answer it never sends could still follow a write it applied).
                if (!environment._muted.IsEmpty && message.Kind == BsyncBlazeDbTabMessage.Request)
                {
                    return;
                }

                if (environment.DropResponses && message.Kind == BsyncBlazeDbTabMessage.Response)
                {
                    return;
                }

                BsyncBlazeDbTabMessage? late = null;
                if (message.Kind == BsyncBlazeDbTabMessage.Request)
                {
                    lock (environment._holding)
                    {
                        if (environment._holdNext)
                        {
                            (environment._holdNext, environment._held) = (false, message);
                            return;
                        }

                        (late, environment._held) = (environment._held, null);
                    }
                }

                Channel[] others;
                lock (peers)
                {
                    others = [.. peers.Where(peer => peer != this)];
                }

                foreach (var other in others)
                {
                    if (late is not null)
                    {
                        other.Deliver(late);
                    }

                    other.Deliver(message);
                }
            }

            private void Deliver(BsyncBlazeDbTabMessage message)
            {
                lock (_order)
                {
                    _tail = _tail.ContinueWith(_ =>
                    {
                        if (!_closed)
                        {
                            Received?.Invoke(message);
                        }
                    }, TaskScheduler.Default);
                }
            }

            public ValueTask DisposeAsync()
            {
                _closed = true;
                lock (peers)
                {
                    peers.Remove(this);
                }

                return ValueTask.CompletedTask;
            }
        }
    }
}
