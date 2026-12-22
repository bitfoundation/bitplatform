using Bit.BlazeDb;
using Bit.Bsync.Tests.TestSupport;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.Http;

/// <summary>
/// The extension points of the client builder: a store of one's own through <see cref="BsyncReplicaStorage"/>, which turns an
/// <see cref="IBsyncReplicaStore{TDocument}"/> into a session's replica, and a transport of one's own through
/// <see cref="BsyncClientBuilder.UseTransport"/>.
/// </summary>
[TestClass]
public sealed class ReplicaStorageTests
{
    /// <summary>A storage as an application would write one: BlazeDb databases in memory, one per account.</summary>
    private sealed class MemoryStorage(bool canDelete = true, bool failReplica = false) : BsyncReplicaStorage
    {
        private readonly Dictionary<string, BlazeDbDatabase> _databases = [];

        public List<string> Calls { get; } = [];

        public List<BsyncBlazeDbLocalStore<Note>> Stores { get; } = [];

        protected override string Host => "custom";

        protected override bool CanDeleteReplica => canDelete;

        protected override async Task<IBsyncReplicaStore<TDocument>> OpenStoreAsync<TDocument>(IServiceProvider services, string account, BsyncCollection<TDocument> collection, CancellationToken cancellationToken)
        {
            Calls.Add($"open {account} {collection.Name} {collection.Indexes.Count}");
            if (!_databases.TryGetValue(account, out var database))
            {
                _databases[account] = database = await BlazeDbDatabase.OpenAsync(new BlazeDbDatabaseOptions().AddBsyncReplicaTables(), cancellationToken);
            }

            var store = await BsyncBlazeDbLocalStore<TDocument>.OpenAsync(new BsyncBlazeDbLocalStoreOptions { Database = database, Collection = collection.Name }, collection.DocumentType, collection.Indexes, cancellationToken);
            Stores.Add((BsyncBlazeDbLocalStore<Note>)(object)store);
            return store;
        }

        protected override async Task DeleteReplicaAsync<TDocument>(IServiceProvider services, string account, BsyncCollection<TDocument> collection, CancellationToken cancellationToken)
        {
            Calls.Add($"delete {account} {collection.Name}");
            if (_databases.TryGetValue(account, out var database))
            {
                await BitBsyncStorageBlazeDb.DeleteReplicaAsync(database, collection.Name, cancellationToken);
            }
        }

        protected override Task<BsyncLocalReplica<TDocument>> CreateReplicaAsync<TDocument>(IServiceProvider services, string account, BsyncCollection<TDocument> collection, IBsyncReplicaStore<TDocument> store, BsyncReplicaIdentity identity, CancellationToken cancellationToken)
        {
            Calls.Add($"replica {account} {identity.Incarnation}");
            return failReplica
                ? throw new InvalidOperationException("No replica today.")
                : base.CreateReplicaAsync(services, account, collection, store, identity, cancellationToken);
        }

        protected override BsyncSessionOptions<TDocument> ConfigureSession<TDocument>(IServiceProvider services, BsyncCollection<TDocument> collection, BsyncSessionOptions<TDocument> options) =>
            options with { FollowerRefresh = TimeSpan.FromSeconds(42) };
    }

    /// <summary>A transport of one's own: here an authority in the same process.</summary>
    private sealed class InProcess(IBsyncAuthority<Note> authority) : IBsyncClientTransport
    {
        public List<string> Created { get; } = [];

        public IBsyncTransport<TDocument> Create<TDocument>(IServiceProvider services, BsyncCollection<TDocument> collection, string account, string schemaId)
            where TDocument : class, IBsyncEntity
        {
            Created.Add($"{collection.Name} {account} {schemaId}");
            return (IBsyncTransport<TDocument>)(object)new BsyncInProcessTransport<Note>(authority);
        }
    }

    private static ServiceProvider Client(BsyncReplicaStorage storage, IBsyncClientTransport? transport = null, bool start = false)
    {
        var services = new ServiceCollection();
        services.AddBitBsyncServices(bsync =>
        {
            if (transport is null)
            {
                bsync.UseHttp(new Uri("http://localhost/"));
            }
            else
            {
                bsync.UseTransport(transport);
            }

            bsync.UseStorage(storage).AddCollection<Note>(
                "notes",
                NoteJsonContext.Default,
                indexes: [BsyncIndex<Note>.Create("title", n => n.Title)],
                configure: o => o with { StartReplication = start, Interval = TimeSpan.FromHours(1) });
        });
        return services.BuildServiceProvider();
    }

    [TestMethod(DisplayName = "Extension points: a BsyncReplicaStorage opens the store, derives the node id from its incarnation, reports its host and adds its session options")]
    public async Task ReplicaStorageOpensTheStore()
    {
        var storage = new MemoryStorage();
        await using var provider = Client(storage);
        var session = provider.GetRequiredService<BsyncSession<Note>>();

        var engine = await session.GetEngineAsync("alice");
        var receipt = await engine.WriteAsync(new Note { Id = "n1", Title = "mine" });

        var identity = await storage.Stores.Single().GetReplicaIdentityAsync();
        // The engine instance stamps with the incarnation and a random suffix of its own (two writers never share a stamp).
        StringAssert.StartsWith(receipt.UpdatedAt.Node, identity.Incarnation + ".");
        Assert.AreEqual(identity.Incarnation.Length + 9, receipt.UpdatedAt.Node.Length);
        Assert.AreEqual("custom", session.Host);
        Assert.AreEqual("custom", provider.GetRequiredService<IBsyncCollection<Note>>().Capabilities.Host);
        CollectionAssert.AreEqual(new[] { "open alice notes 1", $"replica alice {identity.Incarnation}" }, storage.Calls);
    }

    [TestMethod(DisplayName = "Extension points: DeleteReplicaAsync reaches the storage only when it can delete, and closes the replica first")]
    public async Task DeletionIsOptional()
    {
        var storage = new MemoryStorage();
        await using (var provider = Client(storage))
        {
            var session = provider.GetRequiredService<BsyncSession<Note>>();
            await (await session.GetEngineAsync("alice")).WriteAsync(new Note { Id = "n1", Title = "mine" });
            await session.DeleteReplicaAsync("alice");
            Assert.AreEqual("delete alice notes", storage.Calls[^1]);
            Assert.AreEqual(0, (await (await session.GetEngineAsync("alice")).QueryAsync(includeDeleted: true)).Count);
        }

        await using (var provider = Client(new MemoryStorage(canDelete: false)))
        {
            var session = provider.GetRequiredService<BsyncSession<Note>>();
            await session.GetEngineAsync("alice");
            await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => session.DeleteReplicaAsync("alice"));
        }
    }

    [TestMethod(DisplayName = "Extension points: a replica that cannot be completed disposes the opened store")]
    public async Task FailedReplicaDisposesTheStore()
    {
        var storage = new MemoryStorage(failReplica: true);
        await using var provider = Client(storage);

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => provider.GetRequiredService<BsyncSession<Note>>().GetEngineAsync("alice"));
        await Assert.ThrowsExactlyAsync<ObjectDisposedException>(() => storage.Stores.Single().GetAsync("n1"));
    }

    [TestMethod(DisplayName = "Extension points: UseTransport replicates through a transport of one's own (an in-process authority) instead of HTTP")]
    public async Task UseTransportReplicatesInProcess()
    {
        var server = InMemorySyncServerRef.Create();
        var transport = new InProcess(server.Server);
        await using var provider = Client(new MemoryStorage(), transport, start: true);
        var session = provider.GetRequiredService<BsyncSession<Note>>();

        await (await session.GetEngineAsync("alice")).WriteAsync(new Note { Id = "n1", Title = "in process" });
        await session.SyncAsync("alice", BsyncGoal.Complete, TimeSpan.FromSeconds(30));

        Assert.AreEqual("in process", server.Get("n1").Title);
        Assert.Contains("notes alice notes-v1", transport.Created);
    }
}
