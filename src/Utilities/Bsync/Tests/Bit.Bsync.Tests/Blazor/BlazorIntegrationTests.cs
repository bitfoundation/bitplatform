using System.Security.Claims;
using Bit.Bsync.Tests.TestSupport;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.Blazor;

/// <summary>ADR-007: the component-facing collection, the local session loop and the server-connected collection.</summary>
[TestClass]
public sealed class BlazorIntegrationTests
{
    // A wall-clock deadline: counting Task.Delay(10) iterations depends on the OS timer resolution (about 15 ms on
    // Windows) and on machine load, which made the effective budget vary between runs.
    private static async Task WaitUntil(Func<bool> condition, string what)
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        while (watch.Elapsed < TimeSpan.FromSeconds(10))
        {
            if (condition())
            {
                return;
            }

            await Task.Delay(10);
        }

        Assert.Fail($"Timed out after {watch.Elapsed.TotalSeconds:F1} s waiting for: {what}");
    }

    /// <summary>A local-replica session over per-account in-memory stores (they survive session restarts, like device storage).</summary>
    private sealed class LocalHarness
    {
        public LocalHarness(
            Func<string, CancellationToken, Task<IAsyncDisposable?>>? lease = null,
            Func<BsyncSessionOptions<Note>, BsyncSessionOptions<Note>>? configure = null)
        {
            // Clients stamp real time, so the server's skew check must use real time too.
            Server = InMemorySyncServerRef.Create(BsyncSystemPhysicalClock.Instance);
            Session = new BsyncSession<Note>(new BsyncSessionOptions<Note>
            {
                OpenReplica = (account, _) => Task.FromResult(new BsyncLocalReplica<Note>(Stores.GetOrAdd(account, _ => new BsyncInMemoryLocalStore<Note>(NoteJson.Clone)), $"node-{account}")),
                CreateTransport = account => Transports.GetOrAdd(account, _ => new SwitchableTransport(new ServerRefTransport(Server))),
                Cloner = NoteJson.Clone,
                AcquireLease = lease,
                Host = "test",
                Interval = TimeSpan.FromMinutes(10),
                MinBackoff = TimeSpan.FromSeconds(1),
                MaxBackoff = TimeSpan.FromMinutes(1),
                FollowerRefresh = TimeSpan.FromSeconds(2),
                TimeProvider = Time,
            } is var options && configure is not null ? configure(options) : options);
            Collection = new BsyncLocalSyncCollection<Note>(Session, _ => Task.FromResult(Account));
        }

        public FakeTimeProvider Time { get; } = new();

        public InMemorySyncServerRef Server { get; }

        public System.Collections.Concurrent.ConcurrentDictionary<string, BsyncInMemoryLocalStore<Note>> Stores { get; } = new();

        public System.Collections.Concurrent.ConcurrentDictionary<string, SwitchableTransport> Transports { get; } = new();

        public BsyncSession<Note> Session { get; }

        public BsyncLocalSyncCollection<Note> Collection { get; }

        public string Account { get; set; } = "alice";

        public SwitchableTransport Transport => Transports[Account];
    }

    /// <summary>A transport that can fail transiently (optionally with Retry-After) and counts attempts.</summary>
    private sealed class SwitchableTransport(IBsyncTransport<Note> inner) : IBsyncTransport<Note>
    {
        private int _attempts;

        private int _streamOpens;

        public Exception? Failure { get; set; }

        /// <summary>Thrown by the next pull only.</summary>
        public Exception? FailOnce { get; set; }

        public TaskCompletionSource? Gate { get; set; }

        public int Attempts => Volatile.Read(ref _attempts);

        public int StreamOpens => Volatile.Read(ref _streamOpens);

        /// <summary>When set, StreamAsync yields one hint per item written; completing the writer ends the stream.</summary>
        public System.Threading.Channels.Channel<bool>? Hints { get; set; }

        /// <summary>When set, StreamAsync fails immediately (a broken hint connection).</summary>
        public bool HintsFail { get; set; }

        public async Task<BsyncPullResult<Note>> PullAsync(BsyncPullRequest request, CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref _attempts);
            if (Gate is { } gate)
            {
                await gate.Task.WaitAsync(cancellationToken);
            }

            if (Interlocked.Exchange(ref _failOnceUsed, 1) == 0 && FailOnce is { } once)
            {
                throw once;
            }

            return Failure is { } failure ? throw failure : await inner.PullAsync(request, cancellationToken);
        }

        private int _failOnceUsed;

        public void ArmFailOnce(Exception error)
        {
            FailOnce = error;
            Volatile.Write(ref _failOnceUsed, 0);
        }

        public Task<BsyncPushResult<Note>> PushAsync(BsyncPushRequest<Note> request, CancellationToken cancellationToken = default) =>
            Failure is { } failure ? throw failure : inner.PushAsync(request, cancellationToken);

        public async IAsyncEnumerable<BsyncStreamEvent<Note>> StreamAsync(BsyncCheckpoint since, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref _streamOpens);
            if (HintsFail)
            {
                throw new BsyncTransportException(BsyncErrorCodes.Unavailable, "hint connection failed", isTransient: true);
            }

            if (Hints is not { } hints)
            {
                throw new NotSupportedException();
            }

            await foreach (var _ in hints.Reader.ReadAllAsync(cancellationToken))
            {
                yield return BsyncStreamEvent<Note>.Resync();
            }
        }
    }

    private static BsyncTransportException Unreachable(TimeSpan? retryAfter = null) =>
        new(BsyncErrorCodes.Unavailable, "unreachable", isTransient: true, retryAfter);

    [TestMethod(DisplayName = "I16: a local save is confirmed locally, then uploaded by the session loop and reported as synced")]
    public async Task LocalSaveThenBackgroundUpload()
    {
        var harness = new LocalHarness();
        await using var _ = harness.Session;

        var result = await harness.Collection.SaveAsync(new Note { Id = "n1", Title = "hello" });

        Assert.AreEqual(BsyncConfirmation.SavedLocally, result.Confirmation);
        Assert.IsTrue(harness.Collection.Capabilities.DurableOfflineWrites);
        Assert.IsFalse(harness.Collection.Capabilities.WritesConfirmedByServer);
        await WaitUntil(() => harness.Collection.Status is { State: BsyncState.Synced, Pending: 0 }, "synced");
        Assert.AreEqual("hello", harness.Server.Get("n1").Title);
        Assert.IsNotNull(harness.Collection.Status.LastSynced);
    }

    private static LocalHarness WithHints(System.Threading.Channels.Channel<bool>? hints, bool fail = false)
    {
        var harness = new LocalHarness(configure: o => o with { LiveHints = true });
        harness.Transports["alice"] = new SwitchableTransport(new ServerRefTransport(harness.Server)) { Hints = hints, HintsFail = fail };
        return harness;
    }

    [TestMethod(DisplayName = "I13: a server hint makes the session sync at once instead of waiting for the interval")]
    public async Task HintTriggersSync()
    {
        var hints = System.Threading.Channels.Channel.CreateUnbounded<bool>();
        var harness = WithHints(hints);
        await using var _ = harness.Session;
        await harness.Collection.QueryAsync();
        await WaitUntil(() => harness.Collection.Status.State == BsyncState.Synced, "synced");
        await WaitUntil(() => harness.Transport.StreamOpens == 1, "hint stream open");
        var attempts = harness.Transport.Attempts;

        await hints.Writer.WriteAsync(true);

        await WaitUntil(() => harness.Transport.Attempts > attempts, "hinted sync");
        Assert.IsTrue(harness.Collection.Capabilities.LiveUpdates);
    }

    [TestMethod(DisplayName = "I13: when every hint is lost, the interval still reconciles")]
    public async Task LostHintsStillConverge()
    {
        var hints = System.Threading.Channels.Channel.CreateUnbounded<bool>(); // never written: every hint lost
        var harness = WithHints(hints);
        await using var _ = harness.Session;
        await harness.Collection.QueryAsync();
        await WaitUntil(() => harness.Collection.Status.State == BsyncState.Synced, "synced");

        // Another replica writes to the server; no hint arrives.
        var writer = new TestReplica(harness.Server, "writer", physicalClock: BsyncSystemPhysicalClock.Instance);
        await writer.Engine.WriteAsync(new Note { Id = "remote" });
        await writer.Engine.SyncAsync();
        Assert.IsNull(await harness.Collection.GetAsync("remote"));

        harness.Time.Advance(TimeSpan.FromMinutes(10));
        await WaitUntil(() => harness.Collection.GetAsync("remote").Result is not null, "reconciled by interval");
    }

    [TestMethod(DisplayName = "I08 I13: a broken hint connection reconnects with backoff")]
    public async Task HintReconnects()
    {
        var harness = WithHints(null, fail: true);
        await using var _ = harness.Session;
        await harness.Collection.QueryAsync();
        await WaitUntil(() => harness.Transport.StreamOpens == 1, "first attempt");

        harness.Time.Advance(TimeSpan.FromMilliseconds(400)); // below the first backoff
        await Task.Delay(100);
        Assert.AreEqual(1, harness.Transport.StreamOpens);

        harness.Time.Advance(TimeSpan.FromSeconds(1));
        await WaitUntil(() => harness.Transport.StreamOpens == 2, "reconnect");
    }

    [TestMethod(DisplayName = "I15: a paused session does not replicate; resuming syncs at once")]
    public async Task PauseAndResume()
    {
        var harness = new LocalHarness();
        await using var _ = harness.Session;
        await harness.Collection.QueryAsync();
        await WaitUntil(() => harness.Collection.Status.State == BsyncState.Synced, "synced");

        harness.Session.Pause();
        harness.Session.RequestSync();
        await WaitUntil(() => harness.Collection.Status.State == BsyncState.Paused, "paused");
        var attempts = harness.Transport.Attempts;
        await harness.Collection.SaveAsync(new Note { Id = "while-paused" });
        harness.Time.Advance(TimeSpan.FromHours(1));
        await Task.Delay(150);
        Assert.AreEqual(attempts, harness.Transport.Attempts);
        Assert.AreEqual(1, harness.Collection.Status.Pending);

        harness.Session.Resume();
        await WaitUntil(() => harness.Collection.Status is { State: BsyncState.Synced, Pending: 0 }, "resumed and synced");
        Assert.IsNotNull(harness.Server.Server.GetVersion("while-paused"));
    }

    [TestMethod(DisplayName = "T53 I16: unauthorized triggers one credential renewal; a second failure needs the user")]
    public async Task CredentialRenewal()
    {
        var renewals = 0;
        var harness = new LocalHarness(configure: o => o with { RenewCredentials = (_, _) => { renewals++; return Task.FromResult(BsyncCredentialRenewal.Renewed); } });
        await using var _ = harness.Session;
        await harness.Collection.QueryAsync();
        await WaitUntil(() => harness.Collection.Status.State == BsyncState.Synced, "synced");

        harness.Transport.ArmFailOnce(new BsyncTransportException(BsyncErrorCodes.Unauthorized, "expired", isTransient: false));
        harness.Session.RequestSync();
        await WaitUntil(() => renewals == 1 && harness.Collection.Status.State == BsyncState.Synced, "renewed and synced");

        harness.Transport.Failure = new BsyncTransportException(BsyncErrorCodes.Unauthorized, "revoked", isTransient: false);
        harness.Session.RequestSync();
        await WaitUntil(() => harness.Collection.Status.State == BsyncState.AttentionRequired, "attention");
        Assert.AreEqual(2, renewals);
    }

    [TestMethod(DisplayName = "D6 I01 I16: a renewal that cannot reach the identity provider keeps local saves and the queue, and is tried again")]
    public async Task CredentialRenewalOffline()
    {
        var renewals = 0;
        var reachable = false;
        LocalHarness harness = null!;
        harness = new LocalHarness(configure: o => o with
        {
            RenewCredentials = (_, _) =>
            {
                renewals++;
                if (!reachable)
                {
                    return Task.FromResult(BsyncCredentialRenewal.Offline);
                }

                harness.Transport.Failure = null; // the new token is accepted
                return Task.FromResult(BsyncCredentialRenewal.Renewed);
            },
        });
        await using var _ = harness.Session;
        await harness.Collection.QueryAsync();
        await WaitUntil(() => harness.Collection.Status.State == BsyncState.Synced, "synced");

        harness.Transport.Failure = new BsyncTransportException(BsyncErrorCodes.Unauthorized, "expired", isTransient: false);
        var saved = await harness.Collection.SaveAsync(new Note { Id = "while-expired" });
        await WaitUntil(() => renewals == 1 && harness.Collection.Status.State == BsyncState.Offline, "offline, not signed out");
        Assert.AreEqual(BsyncConfirmation.SavedLocally, saved.Confirmation);
        Assert.AreEqual(1, harness.Collection.Status.Pending);

        reachable = true;
        harness.Time.Advance(TimeSpan.FromMinutes(1));
        await WaitUntil(() => harness.Collection.Status is { State: BsyncState.Synced, Pending: 0 }, "renewed after backoff and uploaded");
        Assert.AreEqual(2, renewals);
        Assert.IsNotNull(harness.Server.Server.GetVersion("while-expired"));
    }

    [TestMethod(DisplayName = "D6 I16: when sign-in is required, uploads stop until asked again while local saves keep working")]
    public async Task CredentialRenewalSignInRequired()
    {
        var renewals = 0;
        var harness = new LocalHarness(configure: o => o with { RenewCredentials = (_, _) => { renewals++; return Task.FromResult(BsyncCredentialRenewal.SignInRequired); } });
        await using var _ = harness.Session;
        await harness.Collection.QueryAsync();
        await WaitUntil(() => harness.Collection.Status.State == BsyncState.Synced, "synced");

        harness.Transport.Failure = new BsyncTransportException(BsyncErrorCodes.Unauthorized, "revoked", isTransient: false);
        harness.Session.RequestSync();
        await WaitUntil(() => renewals == 1 && harness.Collection.Status.State == BsyncState.AttentionRequired, "sign-in required");
        var attempts = harness.Transport.Attempts;
        harness.Time.Advance(TimeSpan.FromSeconds(30));
        await Task.Delay(100);

        Assert.AreEqual(attempts, harness.Transport.Attempts); // no periodic upload attempts while the user must act
        Assert.AreEqual(BsyncConfirmation.SavedLocally, (await harness.Collection.SaveAsync(new Note { Id = "kept" })).Confirmation);
        Assert.AreEqual(1, renewals);
    }

    [TestMethod(DisplayName = "D6: concurrent renewals for one account share one call; other accounts renew separately")]
    public async Task RenewalsCoalesce()
    {
        var calls = 0;
        var gate = new TaskCompletionSource();
        var renew = BsyncCredentialRenewals.Coalesce(async (_, _) =>
        {
            Interlocked.Increment(ref calls);
            await gate.Task;
            return BsyncCredentialRenewal.Renewed;
        });

        var first = renew("alice", CancellationToken.None);
        var second = renew("alice", CancellationToken.None);
        var other = renew("bob", CancellationToken.None);
        gate.SetResult();

        Assert.AreSequenceEqual([BsyncCredentialRenewal.Renewed, BsyncCredentialRenewal.Renewed, BsyncCredentialRenewal.Renewed], await Task.WhenAll(first, second, other));
        Assert.AreEqual(2, calls);
        Assert.AreEqual(BsyncCredentialRenewal.Renewed, await renew("alice", CancellationToken.None)); // a later failure renews again
        Assert.AreEqual(3, calls);
    }

    [TestMethod(DisplayName = "C5 I11 I16: a kept conflict never reads as synced, also after a restart of the session")]
    public async Task KeptConflictIsNotSynced()
    {
        var harness = new LocalHarness();
        await harness.Collection.SaveAsync(new Note { Id = "n1", Title = "v1" });
        await WaitUntil(() => harness.Collection.Status is { State: BsyncState.Synced, Pending: 0 }, "synced");
        var other = new TestReplica(harness.Server, "other", physicalClock: BsyncSystemPhysicalClock.Instance);
        await other.Engine.SyncAsync();
        await other.Engine.WriteAsync(new Note { Id = "n1", Title = "theirs" });
        await other.Engine.SyncAsync();

        await harness.Collection.SaveAsync(new Note { Id = "n1", Title = "mine" });
        await WaitUntil(() => harness.Collection.Status is { State: BsyncState.AttentionRequired, Conflicts: 1 }, "conflict reported");
        await harness.Session.DisposeAsync();

        // The app restarts on the same device storage: the conflict is still reported, never "synced".
        var restarted = new LocalHarness();
        restarted.Stores["alice"] = harness.Stores["alice"];
        restarted.Transports["alice"] = new SwitchableTransport(new ServerRefTransport(harness.Server));
        await using var _ = restarted.Session;
        await restarted.Collection.QueryAsync();
        await WaitUntil(() => restarted.Collection.Status is { State: BsyncState.AttentionRequired, Conflicts: 1 }, "conflict reported after restart");
        Assert.AreEqual(1, restarted.Collection.Status.Conflicts);
    }

    [TestMethod(DisplayName = "C5 I16 I19: a parked rejection is still reported on a later run that has no new outcomes")]
    public async Task ParkedRejectionStaysReported()
    {
        var harness = new LocalHarness();
        await using var _ = harness.Session;
        harness.Transports["alice"] = new SwitchableTransport(new BsyncInProcessTransport<Note>(new BsyncInMemorySyncServer<Note>(
            NoteJson.ServerOptions(BsyncSystemPhysicalClock.Instance, validator: (_, op, _) => op.Document.Title == "bad" ? BsyncPushErrorCodes.Forbidden : null))));
        await harness.Collection.SaveAsync(new Note { Id = "n1", Title = "bad" });
        await WaitUntil(() => harness.Collection.Status is { State: BsyncState.AttentionRequired, Rejected: 1 }, "rejected");
        var attempts = harness.Transport.Attempts;

        harness.Session.RequestSync();
        await WaitUntil(() => harness.Transport.Attempts > attempts, "a later run");
        await Task.Delay(100);

        Assert.AreEqual(BsyncState.AttentionRequired, harness.Collection.Status.State);
        Assert.AreEqual(1, harness.Collection.Status.Rejected);
        Assert.AreEqual(BsyncItemState.Rejected, (await harness.Collection.GetItemStatusAsync("n1"))!.State);
    }

    [TestMethod(DisplayName = "C5 I16: issues are listed in pages with a total, with stable error codes")]
    public async Task IssuesArePaged()
    {
        var harness = new LocalHarness();
        await using var _ = harness.Session;
        harness.Transports["alice"] = new SwitchableTransport(new BsyncInProcessTransport<Note>(new BsyncInMemorySyncServer<Note>(
            NoteJson.ServerOptions(BsyncSystemPhysicalClock.Instance, validator: (_, op, _) => op.Document.Title == "bad" ? BsyncPushErrorCodes.Forbidden : null))));
        for (var i = 0; i < 5; i++)
        {
            await harness.Collection.SaveAsync(new Note { Id = $"n{i}", Title = "bad" });
        }

        await WaitUntil(() => harness.Collection.Status.Rejected == 5, "five rejections");
        var first = await harness.Collection.GetIssuesAsync(0, 2);
        var last = await harness.Collection.GetIssuesAsync(4, 2);

        Assert.AreEqual(5, first.Total);
        Assert.AreSequenceEqual(["n0", "n1"], first.Items.Select(i => i.Id));
        AssertEx.All(first.Items, i => Assert.AreEqual((BsyncIssueKind.Rejected, BsyncPushErrorCodes.Forbidden), (i.Kind, i.ErrorCode)));
        Assert.AreSequenceEqual(["n4"], last.Items.Select(i => i.Id));
    }

    [TestMethod(DisplayName = "C5 I16: paging past the conflicts lists every rejected write once")]
    public async Task IssuePagesPastConflicts()
    {
        var harness = new LocalHarness();
        await using var _ = harness.Session;
        var store = harness.Stores.GetOrAdd(harness.Account, _ => new BsyncInMemoryLocalStore<Note>(NoteJson.Clone));
        static Note Doc(string id, string title) => new() { Id = id, Title = title, UpdatedAt = new BsyncHlcTimestamp(1, 0, "n") };
        await store.UpdateAsync([
            .. Enumerable.Range(0, 3).Select(i => new BsyncRecordUpdate<Note>($"c{i}", _ => new BsyncRecord<Note>(Doc($"c{i}", "theirs"), Doc($"c{i}", "theirs"), IsDirty: false)
            {
                BaseVersion = 1,
                LocalRevision = 2,
                Conflict = new BsyncConflict<Note>(Doc($"c{i}", "theirs"), 1, Doc($"c{i}", "mine"), null),
            })),
            .. Enumerable.Range(0, 10).Select(i => new BsyncRecordUpdate<Note>($"r{i}", _ => new BsyncRecord<Note>(Doc($"r{i}", "bad"), null, IsDirty: true)
            {
                LocalRevision = 1,
                Rejection = new BsyncRejection(1, BsyncPushErrorCodes.Forbidden, null),
            })),
        ]);

        var listed = new List<string>();
        for (var offset = 0; offset < 14; offset += 2)
        {
            var page = await harness.Collection.GetIssuesAsync(offset, 2);
            Assert.AreEqual(13, page.Total);
            listed.AddRange(page.Items.Select(i => i.Id));
        }

        Assert.AreSequenceEqual(["c0", "c1", "c2", .. Enumerable.Range(0, 10).Select(i => $"r{i}")], listed);
    }

    [TestMethod(DisplayName = "C3 C5 F14: an idle background cycle notifies no subscriber; staleness follows the last pull")]
    public async Task IdleCyclesAreQuiet()
    {
        var harness = new LocalHarness();
        await using var _ = harness.Session;
        await harness.Collection.SaveAsync(new Note { Id = "n1" });
        await WaitUntil(() => harness.Collection.Status is { State: BsyncState.Synced, Pending: 0 }, "synced");
        var notifications = 0;
        using var subscription = harness.Collection.Subscribe(() => Interlocked.Increment(ref notifications));
        var attempts = harness.Transport.Attempts;
        var pulledAt = harness.Collection.Status.LastPulled;

        // Advance past the interval until the loop has armed its timer and run one idle cycle.
        await WaitUntil(() => { harness.Time.Advance(TimeSpan.FromMinutes(10)); return harness.Transport.Attempts > attempts && harness.Collection.Status.LastPulled > pulledAt; }, "an idle cycle");
        await Task.Delay(100);

        Assert.AreEqual(0, Volatile.Read(ref notifications));
        var pulled = harness.Collection.Status.LastPulled!.Value;
        Assert.AreEqual(TimeSpan.FromMinutes(5), harness.Collection.Status.Staleness(pulled.AddMinutes(5)));
        Assert.IsFalse(harness.Collection.Status.IsStale(TimeSpan.FromMinutes(1), pulled));
        Assert.IsTrue(harness.Collection.Status.IsStale(TimeSpan.FromMinutes(1), pulled.AddMinutes(2)));
    }

    [TestMethod(DisplayName = "I15: a lifecycle attachment lives exactly as long as the replica")]
    public async Task LifecycleAttachment()
    {
        var attached = 0;
        var detached = 0;
        var harness = new LocalHarness(configure: o => o with
        {
            AttachLifecycle = (_, _, _) =>
            {
                attached++;
                return Task.FromResult<IAsyncDisposable?>(new Detach(() => detached++));
            },
        });

        await harness.Collection.QueryAsync();
        harness.Account = "bob";
        await harness.Collection.QueryAsync();
        await harness.Session.DisposeAsync();

        Assert.AreEqual(2, attached);
        Assert.AreEqual(2, detached);
    }

    [TestMethod(DisplayName = "I16: per-item status reports pending, synced and rejected documents")]
    public async Task ItemStatus()
    {
        var harness = new LocalHarness();
        await using var _ = harness.Session;
        harness.Transports["alice"] = new SwitchableTransport(new BsyncInProcessTransport<Note>(new BsyncInMemorySyncServer<Note>(
            NoteJson.ServerOptions(BsyncSystemPhysicalClock.Instance, validator: (_, op, _) => op.Document.Title == "bad" ? BsyncPushErrorCodes.Forbidden : null))));
        harness.Transport.Gate = new TaskCompletionSource();

        await harness.Collection.SaveAsync(new Note { Id = "good" });
        await harness.Collection.SaveAsync(new Note { Id = "bad", Title = "bad" });
        Assert.AreEqual(BsyncItemState.Pending, (await harness.Collection.GetItemStatusAsync("good"))!.State);
        Assert.IsNull(await harness.Collection.GetItemStatusAsync("unknown"));

        harness.Transport.Gate.SetResult();
        await WaitUntil(() => harness.Collection.GetItemStatusAsync("good").Result!.State == BsyncItemState.Synced, "good synced");
        var bad = (await harness.Collection.GetItemStatusAsync("bad"))!;
        Assert.AreEqual(new BsyncItemStatus(BsyncItemState.Rejected, BsyncPushErrorCodes.Forbidden), bad);
    }

    [TestMethod(DisplayName = "I11 I16: a kept conflict is listed, shown as conflicted, and resolved or discarded through the collection")]
    public async Task ConflictsThroughCollection()
    {
        var harness = new LocalHarness();
        await using var _ = harness.Session;
        var other = new TestReplica(harness.Server, "other", physicalClock: BsyncSystemPhysicalClock.Instance);
        await other.Engine.WriteAsync(new Note { Id = "n1", Title = "base" });
        await other.Engine.WriteAsync(new Note { Id = "n2", Title = "base" });
        await other.Engine.SyncAsync();
        await harness.Collection.QueryAsync();
        await WaitUntil(() => harness.Collection.GetAsync("n2").Result is not null, "initial pull");

        harness.Transport.Gate = new TaskCompletionSource();
        await other.Engine.WriteAsync(new Note { Id = "n1", Title = "theirs" });
        await other.Engine.WriteAsync(new Note { Id = "n2", Title = "theirs" });
        await other.Engine.SyncAsync();
        await harness.Collection.SaveAsync(new Note { Id = "n1", Title = "mine" });
        await harness.Collection.SaveAsync(new Note { Id = "n2", Title = "mine" });
        harness.Transport.Gate.SetResult();
        await WaitUntil(() => harness.Collection.GetConflictsAsync().Result.Count == 2, "two kept conflicts");

        var conflict = (await harness.Collection.GetConflictsAsync()).Single(c => c.Id == "n1");
        Assert.AreEqual(("mine", "theirs", "base"), (conflict.Local.Title, conflict.Server.Title, conflict.Base!.Title));
        Assert.AreEqual(BsyncItemState.Conflicted, (await harness.Collection.GetItemStatusAsync("n1"))!.State);
        Assert.AreEqual("theirs", (await harness.Collection.GetAsync("n1"))!.Title);
        // C5: nothing is left to push, but the status asks for attention instead of claiming "synced".
        await WaitUntil(() => harness.Collection.Status is { State: BsyncState.AttentionRequired, Pending: 0, Conflicts: 2 }, "nothing left to push while the decision waits");

        Assert.AreEqual(BsyncConfirmation.SavedLocally, (await harness.Collection.ResolveConflictAsync("n1", new Note { Id = "n1", Title = "merged" })).Confirmation);
        Assert.IsTrue(await harness.Collection.DiscardConflictAsync("n2"));
        await WaitUntil(() => harness.Server.Get("n1").Title == "merged", "resolution uploaded");

        Assert.IsEmpty(await harness.Collection.GetConflictsAsync());
        Assert.AreEqual("theirs", harness.Server.Get("n2").Title);
        Assert.AreEqual(BsyncConfirmation.NotFound, (await harness.Collection.ResolveConflictAsync("n1", new Note { Id = "n1" })).Confirmation);
        Assert.IsFalse(await harness.Collection.DiscardConflictAsync("n2"));
        await WaitUntil(() => harness.Collection.GetItemStatusAsync("n1").Result!.State == BsyncItemState.Synced, "n1 synced");
    }

    [TestMethod(DisplayName = "I16 I19: a rejected document can be retried or reverted through the collection")]
    public async Task RetryAndRevertThroughCollection()
    {
        var harness = new LocalHarness();
        await using var _ = harness.Session;
        var strict = true;
        harness.Transports["alice"] = new SwitchableTransport(new BsyncInProcessTransport<Note>(new BsyncInMemorySyncServer<Note>(
            NoteJson.ServerOptions(BsyncSystemPhysicalClock.Instance, validator: (_, op, _) => strict && op.Document.Title == "bad" ? BsyncPushErrorCodes.Forbidden : null))));
        await harness.Collection.SaveAsync(new Note { Id = "retry", Title = "bad" });
        await harness.Collection.SaveAsync(new Note { Id = "revert", Title = "bad" });
        await WaitUntil(() => harness.Collection.GetItemStatusAsync("revert").Result!.State == BsyncItemState.Rejected, "rejected");
        await WaitUntil(() => harness.Collection.GetItemStatusAsync("retry").Result!.State == BsyncItemState.Rejected, "rejected");

        strict = false;
        Assert.AreEqual(BsyncConfirmation.SavedLocally, (await harness.Collection.RetryAsync("retry")).Confirmation);
        Assert.IsTrue(await harness.Collection.RevertAsync("revert"));
        await WaitUntil(() => harness.Collection.GetItemStatusAsync("retry").Result!.State == BsyncItemState.Synced, "retried and accepted");

        Assert.IsNull(await harness.Collection.GetAsync("revert")); // never confirmed by the server: hidden
        Assert.AreEqual(BsyncConfirmation.NotFound, (await harness.Collection.RetryAsync("retry")).Confirmation);
        Assert.IsFalse(await harness.Collection.RevertAsync("retry"));
        await WaitUntil(() => harness.Collection.Status is { Pending: 0 }, "nothing pending");
    }

    private sealed class CapturingLogger : Microsoft.Extensions.Logging.ILogger
    {
        public System.Collections.Concurrent.ConcurrentQueue<(Microsoft.Extensions.Logging.LogLevel Level, string Message, Exception? Error)> Entries { get; } = new();

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(Microsoft.Extensions.Logging.LogLevel logLevel) => true;

        public void Log<TState>(Microsoft.Extensions.Logging.LogLevel logLevel, Microsoft.Extensions.Logging.EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Entries.Enqueue((logLevel, formatter(state, exception), exception));
    }

    [TestMethod(DisplayName = "I15 I16: an unexpected failure is logged and reported instead of ending the loop; the next request recovers")]
    public async Task UnexpectedFailureIsReportedAndRecovers()
    {
        var logger = new CapturingLogger();
        var harness = new LocalHarness(configure: o => o with { Logger = logger });
        await using var _ = harness.Session;
        await harness.Collection.SaveAsync(new Note { Id = "secret-id", Title = "secret title" });
        await WaitUntil(() => harness.Collection.Status.State == BsyncState.Synced, "synced");

        harness.Transport.Failure = new InvalidOperationException("a bug somewhere");
        await harness.Collection.SaveAsync(new Note { Id = "n2", Title = "queued" });
        await WaitUntil(() => harness.Collection.Status.State == BsyncState.AttentionRequired, "attention");
        Assert.Contains(nameof(InvalidOperationException), harness.Collection.Status.Detail!);

        harness.Transport.Failure = null;
        harness.Session.RequestSync();
        await WaitUntil(() => harness.Collection.Status is { State: BsyncState.Synced, Pending: 0 }, "recovered");

        Assert.Contains(e => e.Level == Microsoft.Extensions.Logging.LogLevel.Error && e.Error is InvalidOperationException, logger.Entries);
        Assert.Contains(e => e.Level == Microsoft.Extensions.Logging.LogLevel.Warning && e.Message.Contains("AttentionRequired", StringComparison.Ordinal), logger.Entries);
        Assert.DoesNotContain(e => e.Message.Contains("secret", StringComparison.Ordinal) || e.Message.Contains("alice", StringComparison.Ordinal), logger.Entries);
    }

    [TestMethod(DisplayName = "The local recipe gives the session the container's logger")]
    public async Task RecipeUsesContainerLogging()
    {
        var provider = new CapturingProvider();
        var services = new ServiceCollection();
        services.AddLogging(logging => logging.AddProvider(provider).SetMinimumLevel(Microsoft.Extensions.Logging.LogLevel.Debug));
        var harness = new LocalHarness();
        services.AddLocalSyncCollection<Note>(_ => new BsyncSessionOptions<Note>
        {
            OpenReplica = (_, _) => Task.FromResult(new BsyncLocalReplica<Note>(new BsyncInMemoryLocalStore<Note>(NoteJson.Clone), "node")),
            CreateTransport = _ => new ServerRefTransport(harness.Server),
            Cloner = NoteJson.Clone,
        });
        await using var container = services.BuildServiceProvider();
        await using var session = container.GetRequiredService<BsyncSession<Note>>();

        await container.GetRequiredService<IBsyncCollection<Note>>().SaveAsync(new Note { Id = "n1" });
        await WaitUntil(() => session.Status.State == BsyncState.Synced, "synced");

        Assert.Contains(e => e.Message.Contains("Synced", StringComparison.Ordinal), provider.Logger.Entries);
        Assert.AreEqual("Bsync.SyncSession", provider.Category);
    }

    private sealed class CapturingProvider : Microsoft.Extensions.Logging.ILoggerProvider
    {
        public CapturingLogger Logger { get; } = new();

        public string? Category { get; private set; }

        public Microsoft.Extensions.Logging.ILogger CreateLogger(string categoryName)
        {
            if (categoryName.StartsWith("Bsync", StringComparison.Ordinal))
            {
                Category = categoryName;
                return Logger;
            }

            return Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance;
        }

        public void Dispose()
        {
        }
    }

    [TestMethod(DisplayName = "I11: a server-connected collection never keeps conflicts")]
    public async Task ServerCollectionHasNoKeptConflicts()
    {
        using var collection = ServerCollection(new BsyncInMemorySyncServer<Note>(NoteJson.ServerOptions()));

        Assert.IsEmpty(await collection.GetConflictsAsync());
        Assert.AreEqual(BsyncConfirmation.NotFound, (await collection.ResolveConflictAsync("n1", new Note { Id = "n1" })).Confirmation);
        Assert.IsFalse(await collection.DiscardConflictAsync("n1"));
        Assert.AreEqual(BsyncConfirmation.NotFound, (await collection.RetryAsync("n1")).Confirmation);
        Assert.IsFalse(await collection.RevertAsync("n1"));
    }

    private sealed class Detach(Action action) : IAsyncDisposable
    {
        public ValueTask DisposeAsync()
        {
            action();
            return ValueTask.CompletedTask;
        }
    }

    [TestMethod(DisplayName = "I16: the pending count reflects a local write immediately, before any sync runs")]
    public async Task PendingUpdatesImmediately()
    {
        var harness = new LocalHarness();
        await using var _ = harness.Session;
        await harness.Collection.QueryAsync();
        await WaitUntil(() => harness.Collection.Status is { State: BsyncState.Synced, Pending: 0 }, "synced");
        harness.Transport.Gate = new TaskCompletionSource(); // hold the next sync

        await harness.Collection.SaveAsync(new Note { Id = "n1" });

        Assert.AreEqual(1, harness.Collection.Status.Pending);
        harness.Transport.Gate.SetResult();
        await WaitUntil(() => harness.Collection.Status is { State: BsyncState.Synced, Pending: 0 }, "uploaded");
    }

    [TestMethod(DisplayName = "T52 I08: transient failures back off exponentially with jitter; a request retries at once")]
    public async Task BackoffAndTrigger()
    {
        var harness = new LocalHarness();
        await using var _ = harness.Session;
        await harness.Collection.QueryAsync();
        await WaitUntil(() => harness.Collection.Status.State == BsyncState.Synced, "first sync");
        harness.Transport.Failure = Unreachable();

        harness.Session.RequestSync();
        await WaitUntil(() => harness.Collection.Status.State == BsyncState.Offline, "offline");
        var attempts = harness.Transport.Attempts;

        harness.Time.Advance(TimeSpan.FromMilliseconds(400)); // below the first backoff (0.5-1 s)
        await Task.Delay(100);
        Assert.AreEqual(attempts, harness.Transport.Attempts);

        harness.Time.Advance(TimeSpan.FromMilliseconds(700));
        await WaitUntil(() => harness.Transport.Attempts == attempts + 1, "second attempt");

        harness.Time.Advance(TimeSpan.FromMilliseconds(900)); // below the second backoff (1-2 s)
        await Task.Delay(100);
        Assert.AreEqual(attempts + 1, harness.Transport.Attempts);

        harness.Session.RequestSync(); // e.g. the browser reported the network is back
        await WaitUntil(() => harness.Transport.Attempts == attempts + 2, "triggered attempt");

        harness.Transport.Failure = null;
        harness.Session.RequestSync();
        await WaitUntil(() => harness.Collection.Status.State == BsyncState.Synced, "recovered");
    }

    [TestMethod(DisplayName = "T53 I08: a server Retry-After is respected even when a sync is requested")]
    public async Task RetryAfterRespected()
    {
        var harness = new LocalHarness();
        await using var _ = harness.Session;
        harness.Transports["alice"] = new SwitchableTransport(new ServerRefTransport(harness.Server)) { Failure = Unreachable(TimeSpan.FromSeconds(60)) };

        await harness.Collection.QueryAsync();
        await WaitUntil(() => harness.Collection.Status.State == BsyncState.Offline, "offline");
        var attempts = harness.Transport.Attempts;

        harness.Session.RequestSync();
        harness.Time.Advance(TimeSpan.FromSeconds(59));
        await Task.Delay(150);
        Assert.AreEqual(attempts, harness.Transport.Attempts);

        harness.Time.Advance(TimeSpan.FromSeconds(2));
        await WaitUntil(() => harness.Transport.Attempts == attempts + 1, "attempt after Retry-After");
    }

    [TestMethod(DisplayName = "I08: once a Retry-After has passed, a requested sync ends the rest of the backoff, however long that is")]
    public async Task RequestAfterRetryAfterEndsTheBackoff()
    {
        var harness = new LocalHarness();
        await using var _ = harness.Session;
        harness.Transports["alice"] = new SwitchableTransport(new ServerRefTransport(harness.Server)) { Failure = Unreachable(TimeSpan.FromSeconds(1)) };
        await harness.Collection.QueryAsync();
        await WaitUntil(() => harness.Collection.Status.State == BsyncState.Offline, "offline");

        // The backoff alone doubles to at least 16 seconds here; every attempt must come within 3.
        for (var failure = 0; failure < 6; failure++)
        {
            var attempts = harness.Transport.Attempts;
            for (var step = 0; step < 15 && harness.Transport.Attempts == attempts; step++)
            {
                harness.Session.RequestSync();
                harness.Time.Advance(TimeSpan.FromMilliseconds(200));
                await Task.Delay(40);
            }

            Assert.AreEqual(attempts + 1, harness.Transport.Attempts);
        }
    }

    [TestMethod(DisplayName = "I08: backoff is capped, jittered and never shorter than Retry-After")]
    public void BackoffBounds()
    {
        var session = new LocalHarness().Session;
        for (var failures = 1; failures < 12; failures++)
        {
            var expected = Math.Min(Math.Pow(2, failures - 1), 60);
            var delay = session.Backoff(failures, null).TotalSeconds;
            Assert.IsInRange(expected / 2, expected, delay);
        }

        Assert.IsTrue(session.Backoff(1, TimeSpan.FromSeconds(30)) >= TimeSpan.FromSeconds(30));
    }

    [TestMethod(DisplayName = "T42: a session without the lease follows: it never replicates and refreshes readers periodically")]
    public async Task FollowerDoesNotReplicate()
    {
        var harness = new LocalHarness(lease: (_, _) => Task.FromResult<IAsyncDisposable?>(null));
        await using var _ = harness.Session;
        var notifications = 0;
        using var subscription = harness.Collection.Subscribe(() => Interlocked.Increment(ref notifications));

        await harness.Collection.SaveAsync(new Note { Id = "n1" });
        await WaitUntil(() => harness.Collection.Status.State == BsyncState.Follower, "follower");
        var before = Volatile.Read(ref notifications);
        // The follower's refresh timer may be scheduled just after this point, so a single advance can come too early;
        // keep advancing the fake clock (real time only bounds the wait) until the periodic refresh is observed.
        await WaitUntil(() =>
        {
            if (Volatile.Read(ref notifications) > before)
            {
                return true;
            }

            harness.Time.Advance(TimeSpan.FromSeconds(2));
            return false;
        }, "follower refresh");

        Assert.AreEqual(0, harness.Transport.Attempts);
        Assert.IsEmpty(harness.Server.Server.Snapshot());
        Assert.AreEqual(1, harness.Collection.Status.Pending);
    }

    [TestMethod(DisplayName = "T39 I07: switching account isolates replicas and abandons the previous account's in-flight sync")]
    public async Task AccountSwitch()
    {
        var harness = new LocalHarness();
        await using var _ = harness.Session;
        await harness.Collection.SaveAsync(new Note { Id = "alice-note" });
        await WaitUntil(() => harness.Collection.Status.State == BsyncState.Synced, "alice synced");

        // Hold alice's next sync in flight, then switch.
        harness.Transport.Gate = new TaskCompletionSource();
        await harness.Collection.SaveAsync(new Note { Id = "alice-pending" });
        await WaitUntil(() => harness.Transport.Attempts >= 2, "alice sync in flight");

        // Bob's data lives in his own server scope (as with BsyncScopedAuthority on a real server).
        harness.Transports["bob"] = new SwitchableTransport(new BsyncInProcessTransport<Note>(
            new BsyncInMemorySyncServer<Note>(NoteJson.ServerOptions(BsyncSystemPhysicalClock.Instance))));
        harness.Account = "bob";

        var bobView = await harness.Collection.QueryAsync();

        Assert.IsEmpty(bobView);
        Assert.AreEqual("bob", harness.Session.Account);
        Assert.IsNull(await harness.Stores["bob"].GetAsync("alice-note"));
        Assert.IsTrue((await harness.Stores["alice"].GetAsync("alice-pending"))!.IsDirty); // kept for alice
        await harness.Collection.SaveAsync(new Note { Id = "bob-note" });
        await WaitUntil(() => harness.Collection.Status.State == BsyncState.Synced, "bob synced");
        Assert.IsNull(await harness.Stores["alice"].GetAsync("bob-note"));
    }

    [TestMethod(DisplayName = "I16 I19: permanent failures and rejections put the session in AttentionRequired")]
    public async Task AttentionRequired()
    {
        var harness = new LocalHarness();
        await using var _ = harness.Session;
        await harness.Collection.QueryAsync();
        await WaitUntil(() => harness.Collection.Status.State == BsyncState.Synced, "synced");

        harness.Transport.Failure = new BsyncTransportException(BsyncErrorCodes.Unauthorized, "sign in", isTransient: false);
        harness.Session.RequestSync();
        await WaitUntil(() => harness.Collection.Status.State == BsyncState.AttentionRequired, "attention");
        Assert.Contains("unauthorized", harness.Collection.Status.Detail!);
    }

    [TestMethod(DisplayName = "I15: stopping the session ends its loop and reports Stopped")]
    public async Task StopEndsLoop()
    {
        var harness = new LocalHarness();
        await harness.Collection.QueryAsync();
        await WaitUntil(() => harness.Collection.Status.State == BsyncState.Synced, "synced");

        await harness.Session.DisposeAsync();
        var attempts = harness.Transport.Attempts;
        harness.Time.Advance(TimeSpan.FromHours(1));
        await Task.Delay(100);

        Assert.AreEqual(BsyncState.Stopped, harness.Collection.Status.State);
        Assert.AreEqual(attempts, harness.Transport.Attempts);
        await Assert.ThrowsExactlyAsync<ObjectDisposedException>(() => harness.Collection.QueryAsync());
    }

    private static BsyncServerSyncCollection<Note> ServerCollection(IBsyncAuthority<Note> authority, string user = "alice", string scope = "default") =>
        new(authority,
            _ => Task.FromResult(new BsyncCallContext(new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, user)], "test")), scope)),
            new BsyncHybridLogicalClock($"server-{user}", new ManualClock(1_000)),
            NoteJson.Clone);

    [TestMethod(DisplayName = "I05 I16 I18: server-connected writes are confirmed by the server and conflict instead of overwriting")]
    public async Task ServerCollectionConflicts()
    {
        var authority = new BsyncInMemorySyncServer<Note>(NoteJson.ServerOptions());
        using var alice = ServerCollection(authority);
        using var bob = ServerCollection(authority, "bob");

        Assert.AreEqual(BsyncConfirmation.AcceptedByServer, (await alice.SaveAsync(new Note { Id = "n1", Title = "v1" })).Confirmation);
        var bobCopy = (await bob.GetAsync("n1"))!;
        var aliceCopy = (await alice.GetAsync("n1"))!;

        bobCopy.Title = "bob";
        Assert.AreEqual(BsyncConfirmation.AcceptedByServer, (await bob.SaveAsync(bobCopy)).Confirmation);
        aliceCopy.Title = "alice";
        var conflict = await alice.SaveAsync(aliceCopy);

        Assert.AreEqual(BsyncConfirmation.Conflict, conflict.Confirmation);
        var reloaded = (await alice.GetAsync("n1"))!;
        Assert.AreEqual("bob", reloaded.Title);
        // The stale instance stays stale after a reload; the edit is applied to the instance read again.
        Assert.AreEqual(BsyncConfirmation.Conflict, (await alice.SaveAsync(aliceCopy)).Confirmation);
        reloaded.Title = "alice after reload";
        Assert.AreEqual(BsyncConfirmation.AcceptedByServer, (await alice.SaveAsync(reloaded)).Confirmation);
        Assert.IsTrue(alice.Capabilities.WritesConfirmedByServer);
        Assert.IsFalse(alice.Capabilities.DurableOfflineWrites);
    }

    [TestMethod(DisplayName = "I19: SaveAllAsync writes a group all-or-nothing on server-connected and local hosts")]
    public async Task SaveAllIsAtomic()
    {
        var authority = new BsyncInMemorySyncServer<Note>(NoteJson.ServerOptions());
        using var alice = ServerCollection(authority);
        using var bob = ServerCollection(authority, "bob");
        AssertEx.All(await alice.SaveAllAsync([new Note { Id = "order", Title = "1" }, new Note { Id = "line", Title = "1" }]), r => Assert.AreEqual(BsyncConfirmation.AcceptedByServer, r.Confirmation));
        var bobsOrder = (await bob.GetAsync("order"))!;
        var bobsLine = (await bob.GetAsync("line"))!;
        var alicesLine = (await alice.GetAsync("line"))!;
        alicesLine.Title = "changed by alice";
        await alice.SaveAsync(alicesLine);

        bobsOrder.Title = "2";
        bobsLine.Title = "stale";
        var results = await bob.SaveAllAsync([bobsOrder, bobsLine]);

        AssertEx.All(results, r => Assert.AreEqual(BsyncConfirmation.Conflict, r.Confirmation));
        Assert.AreEqual("1", (await alice.GetAsync("order"))!.Title); // nothing of the group was written

        var harness = new LocalHarness();
        await using var _ = harness.Session;
        var saved = await harness.Collection.SaveAllAsync([new Note { Id = "a", Title = "1" }, new Note { Id = "b", Title = "2" }]);
        AssertEx.All(saved, r => Assert.AreEqual(BsyncConfirmation.SavedLocally, r.Confirmation));
        await WaitUntil(() => harness.Collection.Status is { State: BsyncState.Synced, Pending: 0 }, "group uploaded");
        Assert.AreSequenceEqual(["a", "b"], harness.Server.Server.Snapshot().Select(n => n.Id).Order());
    }

    [TestMethod(DisplayName = "I05: a server-connected save of a document it never read cannot overwrite it")]
    public async Task ServerCollectionNeverOverwritesUnseen()
    {
        var authority = new BsyncInMemorySyncServer<Note>(NoteJson.ServerOptions());
        using var writer = ServerCollection(authority);
        using var other = ServerCollection(authority, "bob");
        await writer.SaveAsync(new Note { Id = "n1", Title = "original" });

        var blind = await other.SaveAsync(new Note { Id = "n1", Title = "blind overwrite" });

        Assert.AreEqual(BsyncConfirmation.Conflict, blind.Confirmation);
        Assert.AreEqual("original", (await writer.GetAsync("n1"))!.Title);
    }

    [TestMethod(DisplayName = "I05: counting or listing does not move the base of an instance an editor holds")]
    public async Task ServerCollectionReadsDoNotRebaseAnOpenEditor()
    {
        var authority = new BsyncInMemorySyncServer<Note>(NoteJson.ServerOptions());
        using var writer = ServerCollection(authority);
        using var reader = ServerCollection(authority, "bob");
        await writer.SaveAsync(new Note { Id = "d", Title = "v1" });
        var old = (await reader.GetAsync("d"))!;
        await writer.SaveAsync(new Note { Id = "d", Title = "v2" });

        // Counting reads the new version but returns no document: the editor's draft is still based on v1.
        await reader.CountAsync();
        old.Body = "draft based on v1";
        Assert.AreEqual(BsyncConfirmation.Conflict, (await reader.SaveAsync(old)).Confirmation);

        // A list refresh returns the new version as new instances; the editor's instance keeps the version it was read at.
        var editor = (await reader.GetAsync("d"))!;
        await writer.SaveAsync(new Note { Id = "d", Title = "v3" });
        var listed = (await reader.QueryAsync()).Single();
        Assert.AreEqual("v3", listed.Title);
        editor.Body = "draft based on v2";
        Assert.AreEqual(BsyncConfirmation.Conflict, (await reader.SaveAsync(editor)).Confirmation);

        // The listed instance is based on v3 and saves; saving it again is based on what it just wrote.
        listed.Body = "edit of v3";
        Assert.AreEqual(BsyncConfirmation.AcceptedByServer, (await reader.SaveAsync(listed)).Confirmation);
        listed.Body = "second edit";
        Assert.AreEqual(BsyncConfirmation.AcceptedByServer, (await reader.SaveAsync(listed)).Confirmation);
        Assert.AreEqual("second edit", (await writer.GetAsync("d"))!.Body);
    }

    [TestMethod(DisplayName = "I10: server-connected delete, get and not-found")]
    public async Task ServerCollectionDelete()
    {
        using var collection = ServerCollection(new BsyncInMemorySyncServer<Note>(NoteJson.ServerOptions()));
        await collection.SaveAsync(new Note { Id = "n1" });

        Assert.AreEqual(BsyncConfirmation.NotFound, (await collection.DeleteAsync("missing")).Confirmation);
        Assert.AreEqual(BsyncConfirmation.AcceptedByServer, (await collection.DeleteAsync("n1")).Confirmation);
        Assert.IsNull(await collection.GetAsync("n1"));
        Assert.IsEmpty(await collection.QueryAsync());
        Assert.AreEqual(BsyncConfirmation.NotFound, (await collection.DeleteAsync("n1")).Confirmation);
    }

    [TestMethod(DisplayName = "I07: server-connected collections are isolated by scope and respect read authorization")]
    public async Task ServerCollectionScopesAndReadAuthorization()
    {
        var options = NoteJson.ServerOptions();
        var scoped = new BsyncScopedAuthority<Note>(
            _ => new BsyncInMemorySyncServer<Note>(new BsyncInMemorySyncServerOptions<Note>
            {
                Cloner = options.Cloner,
                Fingerprint = options.Fingerprint,
                PhysicalClock = options.PhysicalClock,
                CanRead = (context, note) => note.Body == context.Principal.Identity!.Name || note.Body == "shared",
            }),
            new BsyncAuthorityLimits(100, 100));
        using var alice = ServerCollection(scoped, "alice", "tenant-a");
        using var bob = ServerCollection(scoped, "bob", "tenant-a");
        using var carol = ServerCollection(scoped, "carol", "tenant-b");

        await alice.SaveAsync(new Note { Id = "private", Body = "alice" });
        await alice.SaveAsync(new Note { Id = "team", Body = "shared" });

        Assert.AreSequenceEqual(["private", "team"], (await alice.QueryAsync()).Select(n => n.Id));
        Assert.AreSequenceEqual(["team"], (await bob.QueryAsync()).Select(n => n.Id));
        Assert.IsNull(await bob.GetAsync("private"));
        Assert.IsEmpty(await carol.QueryAsync());
    }

    [TestMethod(DisplayName = "I13 I15: other circuits in the same scope get change hints; unsubscribing and disposal stop them")]
    public async Task ServerCollectionLiveHints()
    {
        var authority = new BsyncInMemorySyncServer<Note>(NoteJson.ServerOptions());
        using var writer = ServerCollection(authority);
        var reader = ServerCollection(authority, "bob");
        using var otherScope = ServerCollection(authority, "carol", "elsewhere");
        await reader.QueryAsync();
        await otherScope.QueryAsync();
        var hints = 0;
        var otherHints = 0;
        var subscription = reader.Subscribe(() => hints++);
        using var otherSubscription = otherScope.Subscribe(() => otherHints++);

        await writer.SaveAsync(new Note { Id = "n1" });
        await WaitUntil(() => Volatile.Read(ref hints) == 1, "a hint"); // coalesced, off the committing thread (P15)
        await Task.Delay(200);
        Assert.AreEqual(1, hints);
        Assert.AreEqual(0, otherHints);
        Assert.IsTrue(reader.Capabilities.LiveUpdates);

        subscription.Dispose();
        await writer.SaveAsync(new Note { Id = "n2" });
        await Task.Delay(200);
        Assert.AreEqual(1, hints);

        reader.Subscribe(() => hints++);
        reader.Dispose();
        await writer.SaveAsync(new Note { Id = "n3" });
        await Task.Delay(200);
        Assert.AreEqual(1, hints);
        Assert.AreEqual(0, reader.SubscriberCount);
    }

    [TestMethod(DisplayName = "I08: a default-ordered query on a local replica reads bounded pages and never the whole collection")]
    public async Task DefaultOrderQueriesArePaged()
    {
        var store = new InterceptingStore<Note>(new BsyncInMemoryLocalStore<Note>(NoteJson.Clone));
        await store.UpdateAsync(Enumerable.Range(0, 1000).Select(i => new BsyncRecordUpdate<Note>($"n{i:D4}", _ => new BsyncRecord<Note>(new Note { Id = $"n{i:D4}", Title = i % 3 == 0 ? "match" : "other", Deleted = i == 3 }, null, false))).ToList());
        await using var session = new BsyncSession<Note>(new BsyncSessionOptions<Note>
        {
            OpenReplica = (_, _) => Task.FromResult(new BsyncLocalReplica<Note>(store, "node")),
            CreateTransport = _ => new ServerRefTransport(InMemorySyncServerRef.Create()),
            Cloner = NoteJson.Clone,
            Interval = TimeSpan.FromHours(1),
        });
        var collection = new BsyncLocalSyncCollection<Note>(session, _ => Task.FromResult("a"));

        var page = await collection.QueryAsync(new BsyncQuery<Note> { Where = n => n.Title == "match", Limit = 5 });
        var ordered = await collection.QueryAsync(new BsyncQuery<Note> { Order = (a, b) => string.CompareOrdinal(b.Id, a.Id), Limit = 2 });

        Assert.AreSequenceEqual(["n0000", "n0006", "n0009", "n0012", "n0015"], page.Select(n => n.Id)); // n0003 is deleted
        Assert.AreSequenceEqual(["n0999", "n0998"], ordered.Select(n => n.Id));
        Assert.AreEqual(1, store.FullQueries); // only the custom order read everything
    }

    [TestMethod(DisplayName = "I08: queries filter, order and bound their results")]
    public async Task QueryShape()
    {
        using var collection = ServerCollection(new BsyncInMemorySyncServer<Note>(NoteJson.ServerOptions()));
        for (var i = 0; i < 20; i++)
        {
            await collection.SaveAsync(new Note { Id = $"n{i:D2}", Title = i % 2 == 0 ? "even" : "odd" });
        }

        var result = await collection.QueryAsync(new BsyncQuery<Note>
        {
            Where = n => n.Title == "even",
            Order = (a, b) => string.CompareOrdinal(b.Id, a.Id),
            Limit = 3,
        });

        Assert.AreSequenceEqual(["n18", "n16", "n14"], result.Select(n => n.Id));
        await Assert.ThrowsExactlyAsync<ArgumentOutOfRangeException>(() => collection.QueryAsync(new BsyncQuery<Note> { Limit = 0 }));
        await Assert.ThrowsExactlyAsync<ArgumentOutOfRangeException>(() => collection.QueryAsync(new BsyncQuery<Note> { Limit = BsyncQuery<Note>.MaxLimit + 1 }));
    }

    [TestMethod(DisplayName = "I07: a local replica cannot be registered in a server container")]
    public void LocalReplicaRefusedOnServer()
    {
        var services = new ServiceCollection();
        services.AddSingleton(typeof(Microsoft.AspNetCore.Hosting.IWebHostEnvironment), _ => null!);

        Assert.ThrowsExactly<InvalidOperationException>(() => services.AddLocalSyncCollection<Note>(_ => null!));
    }

    [TestMethod(DisplayName = "I07 I18: the server recipe is scoped per circuit and uses the authenticated user for scope")]
    public async Task ServerRecipe()
    {
        // The recipe's server clock stamps real time, so the skew check uses real time too.
        var authority = new BsyncScopedAuthority<Note>(_ => new BsyncInMemorySyncServer<Note>(NoteJson.ServerOptions(BsyncSystemPhysicalClock.Instance)), new BsyncAuthorityLimits(100, 100));
        var services = new ServiceCollection();
        services.AddScoped<AuthenticationStateProvider, FixedUser>();
        services.AddServerSyncCollection<Note>(_ => authority, NoteJson.Clone, user => user.FindFirst("tenant")?.Value);
        await using var provider = services.BuildServiceProvider();

        await using var first = provider.CreateAsyncScope();
        await using var second = provider.CreateAsyncScope();
        var a = first.ServiceProvider.GetRequiredService<IBsyncCollection<Note>>();
        var b = second.ServiceProvider.GetRequiredService<IBsyncCollection<Note>>();
        Assert.AreNotSame(a, b);

        await a.SaveAsync(new Note { Id = "n1" });
        Assert.ContainsSingle(await b.QueryAsync()); // same user, same tenant
        Assert.ContainsSingle(await authority.ListAsync(new BsyncCallContext(new ClaimsPrincipal(), "t1"), 10));
        Assert.IsEmpty(await authority.ListAsync(new BsyncCallContext(new ClaimsPrincipal(), "other"), 10));
    }

    [TestMethod(DisplayName = "A1: the server recipe refuses a user who is not signed in unless anonymous users are allowed")]
    public async Task ServerRecipeRefusesAnonymousUsersByDefault()
    {
        var authority = new BsyncScopedAuthority<Note>(_ => new BsyncInMemorySyncServer<Note>(NoteJson.ServerOptions(BsyncSystemPhysicalClock.Instance)), new BsyncAuthorityLimits(100, 100));
        var services = new ServiceCollection(); // no AuthenticationStateProvider: every user is anonymous
        services.AddServerSyncCollection<Note>(_ => authority, NoteJson.Clone, _ => "t1");
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var collection = scope.ServiceProvider.GetRequiredService<IBsyncCollection<Note>>();

        var write = await Assert.ThrowsExactlyAsync<BsyncTransportException>(() => collection.SaveAsync(new Note { Id = "n1" }));
        Assert.AreEqual(BsyncErrorCodes.Unauthorized, write.ErrorCode);
        var read = await Assert.ThrowsExactlyAsync<BsyncTransportException>(() => collection.QueryAsync());
        Assert.AreEqual(BsyncErrorCodes.Unauthorized, read.ErrorCode);
        Assert.IsEmpty(await authority.ListAsync(new BsyncCallContext(new ClaimsPrincipal(), "t1"), 10));
    }

    [TestMethod(DisplayName = "A1: a shared scope for anonymous users is an explicit opt-in, and is logged as a warning once")]
    public async Task ServerRecipeSharedScopeIsExplicitAndWarns()
    {
        var authority = new BsyncScopedAuthority<Note>(_ => new BsyncInMemorySyncServer<Note>(NoteJson.ServerOptions(BsyncSystemPhysicalClock.Instance)), new BsyncAuthorityLimits(100, 100));
        var logger = new CapturingLogger();
        var services = new ServiceCollection();
        services.AddSingleton<ILoggerFactory>(new CapturingLoggerFactory(logger));
        services.AddServerSyncCollection<Note>(_ => authority, NoteJson.Clone, BitBsyncBlazor.SharedScope(), allowAnonymous: true);
        await using var provider = services.BuildServiceProvider();
        await using var first = provider.CreateAsyncScope();
        await using var second = provider.CreateAsyncScope();

        await first.ServiceProvider.GetRequiredService<IBsyncCollection<Note>>().SaveAsync(new Note { Id = "n1" });
        Assert.ContainsSingle(await second.ServiceProvider.GetRequiredService<IBsyncCollection<Note>>().QueryAsync());
        Assert.ContainsSingle(await authority.ListAsync(new BsyncCallContext(new ClaimsPrincipal(), "default"), 10));
        var warning = Assert.ContainsSingle(logger.Entries);
        Assert.AreEqual(LogLevel.Warning, warning.Level);
        Assert.Contains("'default'", warning.Message);
        Assert.ThrowsExactly<ArgumentException>(() => BitBsyncBlazor.SharedScope(""));
    }

    private sealed class CapturingLoggerFactory(CapturingLogger logger) : ILoggerFactory
    {
        public ILogger CreateLogger(string categoryName) => logger;

        public void AddProvider(ILoggerProvider provider) { }

        public void Dispose() { }
    }

    private sealed class FixedUser : AuthenticationStateProvider
    {
        public override Task<AuthenticationState> GetAuthenticationStateAsync() =>
            Task.FromResult(new AuthenticationState(new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, "alice"), new Claim("tenant", "t1")], "test"))));
    }
}
