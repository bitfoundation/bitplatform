using System.Collections.Concurrent;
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

    private static BsyncRecordUpdate<Note> Write(string id, string title, long wall = 5) =>
        new(id, _ => new BsyncRecord<Note>(new Note { Id = id, Title = title, UpdatedAt = new BsyncHlcTimestamp(wall, 0, "n") }, null, IsDirty: true) { LocalRevision = 1 });

    // A follower may run it on a replica that has not reloaded the writer's latest write yet (absent here): the writer then
    // refuses the rows and the follower runs it again on fresh state, so each append still lands exactly once.
    private static BsyncRecordUpdate<Note> Append(string id, string suffix) =>
        new(id, record => new BsyncRecord<Note>(
            new Note { Id = id, Title = (record?.Current.Title ?? "") + suffix, UpdatedAt = record?.Current.UpdatedAt ?? new BsyncHlcTimestamp(5, 0, "n") },
            null,
            IsDirty: true) { LocalRevision = (record?.LocalRevision ?? 0) + 1 });

    private static BsyncBlazeDbAccountDatabases Tab(TabEnvironment environment) =>
        new(new ServiceCollection().BuildServiceProvider(), new BsyncBlazeDbOptions
        {
            Backend = BsyncBlazeDbBackend.InMemory,
            MultiTab = true,
            TabEnvironment = environment,
            LockTimeout = TimeSpan.FromSeconds(2),
        });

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
        private readonly ConcurrentBag<BsyncBlazeDbTabHub> _muted = [];

        public int WritesBy(BsyncBlazeDbTabHub hub) => _writes.GetValueOrDefault(hub.Storage);

        public void Mute(BsyncBlazeDbTabHub hub) => _muted.Add(hub);

        public Task<IBlazeDbStorage> CreateWriterStorageAsync(string account, CancellationToken cancellationToken)
        {
            var holder = new object();
            if (!_locks.TryAdd(account, holder))
            {
                throw new BlazeDbDatabaseLockedException("Another tab holds the database.");
            }

            return Task.FromResult<IBlazeDbStorage>(new Storage(this, _storages.GetOrAdd(account, _ => new BlazeDbInMemoryStorage()), () => _locks.TryRemove(KeyValuePair.Create(account, holder)), writable: true));
        }

        public async Task<IBlazeDbStorage?> CreateReadOnlyStorageAsync(string account, CancellationToken cancellationToken) =>
            _storages.TryGetValue(account, out var storage) && (await storage.ListAsync(cancellationToken)).Count > 0
                ? new Storage(this, storage, null, writable: false)
                : null;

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

            public ValueTask WriteAtomicAsync(string name, ReadOnlyMemory<byte> data, CancellationToken cancellationToken = default)
            {
                Count();
                return inner.WriteAtomicAsync(name, data, cancellationToken);
            }

            public ValueTask AppendAsync(string name, ReadOnlyMemory<byte> data, CancellationToken cancellationToken = default)
            {
                Count();
                return inner.AppendAsync(name, data, cancellationToken);
            }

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

                Channel[] others;
                lock (peers)
                {
                    others = [.. peers.Where(peer => peer != this)];
                }

                foreach (var other in others)
                {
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
