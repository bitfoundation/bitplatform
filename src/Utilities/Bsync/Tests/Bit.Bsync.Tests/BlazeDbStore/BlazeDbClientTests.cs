using Bit.Bsync.Tests.TestSupport;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.BlazeDbStore;

/// <summary>
/// O19: <c>UseBlazeDb</c> end to end on the file backend (Blazor Hybrid and desktop): replication over HTTP, a database per
/// account, <c>DeleteReplicaAsync</c>, one writer per database, durability across restarts, encryption and the in-memory
/// backend.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class BlazeDbClientTests
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "bsync-blazedb-tests", Guid.NewGuid().ToString("N"));

    [TestCleanup]
    public void DeleteFolder()
    {
        try
        {
            if (Directory.Exists(_folder))
            {
                Directory.Delete(_folder, recursive: true);
            }
        }
        catch (IOException)
        {
        }
    }

    private static async Task<WebApplication> ServerAsync()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services.AddBitBsyncServerServices(bsync => bsync.UseInMemory().AddCollection<Note>("notes", NoteJsonContext.Default));
        var app = builder.Build();
        app.MapBitBsync(_ => "tenant", allowAnonymous: true);
        await app.StartAsync();
        return app;
    }

    private ServiceProvider Client(WebApplication? server, Action<BsyncBlazeDbOptions>? configure = null)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddBitBsyncServices(bsync => bsync
            .UseHttp(server?.GetTestServer().BaseAddress ?? new Uri("http://localhost/"), server is null ? null : _ => server.GetTestServer().CreateClient())
            .UseBlazeDb(options =>
            {
                options.Directory = _folder;
                configure?.Invoke(options);
            })
            .AddCollection<Note>("notes", NoteJsonContext.Default, configure: options => options with { StartReplication = false, Interval = TimeSpan.FromHours(1) }));
        return services.BuildServiceProvider();
    }

    [TestMethod(DisplayName = "O19 D2: UseBlazeDb keeps a replica per account, replicates over HTTP and DeleteReplicaAsync removes only that account's data")]
    public async Task ReplicasPerAccountReplicateAndDelete()
    {
        await using var server = await ServerAsync();
        await using var provider = Client(server);
        var session = provider.GetRequiredService<BsyncSession<Note>>();
        Assert.AreEqual("native", session.Host);

        var alice = await session.GetEngineAsync("alice");
        var written = await alice.WriteAsync(new Note { Id = "a1", Title = "alice's" });
        await session.SetReplicationEnabledAsync(true);
        await session.SyncAsync("alice", BsyncGoal.Complete, TimeSpan.FromSeconds(30));
        await session.SetReplicationEnabledAsync(false);
        Assert.IsFalse((await alice.GetAsync("a1"))!.IsDirty);
        var authority = server.Services.GetRequiredService<IBsyncAuthority<Note>>();
        Assert.AreEqual("alice's", (await ((IBsyncDocumentReader<Note>)authority).GetAsync(new BsyncCallContext(new(), "tenant"), "a1"))!.Document.Title);
        Assert.IsTrue(Directory.Exists(Path.Combine(_folder, BitBsyncStorageBlazeDb.DatabaseName("alice"))));

        var bob = await session.GetEngineAsync("bob");
        Assert.AreEqual(0, (await bob.QueryAsync(includeDeleted: true)).Count);
        var bobs = await bob.WriteAsync(new Note { Id = "b1", Title = "bob's" });
        Assert.AreNotEqual(ReplicaNode(written.UpdatedAt), ReplicaNode(bobs.UpdatedAt)); // each engine instance adds a suffix of its own

        await session.DeleteReplicaAsync("alice");
        Assert.IsFalse(Directory.Exists(Path.Combine(_folder, BitBsyncStorageBlazeDb.DatabaseName("alice"))));
        var aliceAgain = await session.GetEngineAsync("alice");
        Assert.AreEqual(0, (await aliceAgain.QueryAsync(includeDeleted: true)).Count);
        var renewed = await aliceAgain.WriteAsync(new Note { Id = "a2", Title = "again" });
        Assert.AreNotEqual(ReplicaNode(written.UpdatedAt), ReplicaNode(renewed.UpdatedAt));
        var bobAgain = await session.GetEngineAsync("bob");
        Assert.AreEqual("bob's", (await bobAgain.QueryAsync()).Single().Title);
    }

    [TestMethod(DisplayName = "O19 I01: a pending write survives the app closing and is pushed after it starts again")]
    public async Task PendingWritesSurviveRestart()
    {
        await using var server = await ServerAsync();
        await using (var first = Client(server))
        {
            var notes = await first.GetRequiredService<BsyncSession<Note>>().GetEngineAsync("default");
            await notes.WriteAsync(new Note { Id = "n1", Title = "offline" });
        }

        await using var second = Client(server);
        var session = second.GetRequiredService<BsyncSession<Note>>();
        var engine = await session.GetEngineAsync("default");
        Assert.IsTrue((await engine.GetAsync("n1"))!.IsDirty);
        await session.SetReplicationEnabledAsync(true);
        await session.SyncAsync("default", BsyncGoal.Complete, TimeSpan.FromSeconds(30));
        Assert.IsFalse((await engine.GetAsync("n1"))!.IsDirty);
    }

    [TestMethod(DisplayName = "O19: one writer per database: a second instance waits for the lock, is refused as blocked, and opens once the first lets go")]
    public async Task SecondInstanceIsBlockedUntilTheFirstCloses()
    {
        await using var first = Client(null);
        await using var second = Client(null, o => o.LockTimeout = TimeSpan.FromMilliseconds(300));
        var holder = first.GetRequiredService<BsyncSession<Note>>();
        await (await holder.GetEngineAsync("alice")).WriteAsync(new Note { Id = "n1", Title = "first" });

        var contender = second.GetRequiredService<BsyncSession<Note>>();
        var error = await Assert.ThrowsExactlyAsync<BsyncLocalStoreUnavailableException>(() => contender.GetEngineAsync("alice"));
        Assert.AreEqual("blocked", error.Reason);

        await holder.StopAsync();
        var engine = await contender.GetEngineAsync("alice");
        Assert.AreEqual("first", (await engine.GetAsync("n1"))!.Current.Title);
    }

    [TestMethod(DisplayName = "O19: an encrypted replica opens with its key and is refused without it")]
    public async Task EncryptedReplicas()
    {
        var key = Enumerable.Range(0, 32).Select(i => (byte)(i * 7)).ToArray();
        await using (var provider = Client(null, o => o.EncryptionKey = (_, _, _) => Task.FromResult<byte[]?>(key)))
        {
            var engine = await provider.GetRequiredService<BsyncSession<Note>>().GetEngineAsync("alice");
            await engine.WriteAsync(new Note { Id = "n1", Title = "sealed" });
        }

        await using (var provider = Client(null, o => o.EncryptionKey = (_, _, _) => Task.FromResult<byte[]?>(key)))
        {
            var engine = await provider.GetRequiredService<BsyncSession<Note>>().GetEngineAsync("alice");
            Assert.AreEqual("sealed", (await engine.GetAsync("n1"))!.Current.Title);
        }

        await using (var provider = Client(null))
        {
            var error = await Assert.ThrowsExactlyAsync<BsyncLocalStoreUnavailableException>(() => provider.GetRequiredService<BsyncSession<Note>>().GetEngineAsync("alice"));
            Assert.AreEqual("error", error.Reason);
        }
    }

    [TestMethod(DisplayName = "O19: the in-memory backend keeps an account's replica while the app runs, and deletes it")]
    public async Task InMemoryBackend()
    {
        await using var provider = Client(null, o => o.Backend = BsyncBlazeDbBackend.InMemory);
        var session = provider.GetRequiredService<BsyncSession<Note>>();
        await (await session.GetEngineAsync("alice")).WriteAsync(new Note { Id = "n1", Title = "kept" });
        await session.StopAsync();

        Assert.AreEqual("kept", (await (await session.GetEngineAsync("alice")).GetAsync("n1"))!.Current.Title);
        await session.DeleteReplicaAsync("alice");
        Assert.AreEqual(0, (await (await session.GetEngineAsync("alice")).QueryAsync(includeDeleted: true)).Count);
        Assert.IsFalse(Directory.Exists(_folder));
    }

    [TestMethod(DisplayName = "O19: outside the browser UseBlazeDb needs a directory, and names it")]
    public async Task FilesNeedADirectory()
    {
        var services = new ServiceCollection();
        services.AddBitBsyncServices(bsync => bsync.UseHttp(new Uri("http://localhost/")).UseBlazeDb().AddCollection<Note>("notes", NoteJsonContext.Default, configure: o => o with { StartReplication = false }));
        await using var provider = services.BuildServiceProvider();

        var error = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => provider.GetRequiredService<BsyncSession<Note>>().GetEngineAsync("alice"));
        Assert.Contains("Directory", error.Message);
    }

    // The replica part of a timestamp's node (each engine instance stamps with "<replica node>.<suffix>").
    private static string ReplicaNode(BsyncHlcTimestamp stamp) => stamp.Node.LastIndexOf('.') is var dot and >= 0 ? stamp.Node[..dot] : stamp.Node;
}
