using Bit.Bsync.Tests.TestSupport;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.Http;

/// <summary>
/// D2, D3: one builder per side. A server registers storage and collections with <c>AddBitBsyncServerServices</c> and maps them
/// with <c>MapBitBsync</c> (fail-closed); a client registers server, storage and collections with <c>AddBitBsyncServices</c>.
/// </summary>
[TestClass]
public sealed class BuilderTests
{
    private static async Task<WebApplication> ServerAsync(bool allowAnonymous)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services.AddBitBsyncServerServices(bsync => bsync
            .UseInMemory()
            .AddCollection<Note>("notes", NoteJsonContext.Default, configure: notes => notes with
            {
                Validator = (_, operation, _) => operation.Document.Title == "bad" ? "title-refused" : null,
            }));
        var app = builder.Build();
        app.MapBitBsync(_ => "tenant", allowAnonymous);
        await app.StartAsync();
        return app;
    }

    [TestMethod(DisplayName = "D2 D3: a client built with AddBitBsyncServices replicates with a server built with AddBitBsyncServerServices and MapBitBsync")]
    public async Task BuildersReplicate()
    {
        await using var server = await ServerAsync(allowAnonymous: true);
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddBitBsyncServices(bsync => bsync
            .UseHttp(server.GetTestServer().BaseAddress, _ => server.GetTestServer().CreateClient())
            .UseInMemory()
            .AddCollection<Note>("notes", NoteJsonContext.Default, configure: options => options with { Interval = TimeSpan.FromHours(1) }));
        await using var provider = services.BuildServiceProvider();
        var notes = provider.GetRequiredService<IBsyncCollection<Note>>();

        var saved = await notes.SaveAsync(new Note { Id = "n1", Title = "hello" });
        var refused = await notes.SaveAsync(new Note { Id = "n2", Title = "bad" });
        var session = provider.GetRequiredService<BsyncSession<Note>>();
        for (var attempt = 0; attempt < 250 && (session.Status.Pending > 0 || session.Status.Rejected == 0); attempt++)
        {
            await Task.Delay(20);
        }

        var authority = server.Services.GetRequiredService<IBsyncAuthority<Note>>();
        var stored = await ((IBsyncDocumentReader<Note>)authority).GetAsync(new BsyncCallContext(new(), "tenant"), "n1");
        Assert.AreEqual("hello", stored!.Document.Title);
        Assert.AreEqual(1, session.Status.Rejected); // the server's validator, configured through the builder
        Assert.AreEqual(BsyncConfirmation.SavedLocally, saved.Confirmation);
        Assert.AreEqual(BsyncConfirmation.SavedLocally, refused.Confirmation);
    }

    [TestMethod(DisplayName = "D3 A1: MapBitBsync fails closed: anonymous callers get 401 unless allowed")]
    public async Task MapBsyncFailsClosed()
    {
        await using var server = await ServerAsync(allowAnonymous: false);
        var client = server.GetTestServer().CreateClient();
        client.DefaultRequestHeaders.Add("Bsync-Protocol", "1");
        client.DefaultRequestHeaders.Add("Bsync-Schema", BsyncClientBuilder.DefaultSchemaId("notes"));

        var response = await client.PostAsync("sync/collections/notes/pull", new StringContent("""{"checkpoint":null,"limit":10}""", System.Text.Encoding.UTF8, "application/json"));

        Assert.AreEqual(System.Net.HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [TestMethod(DisplayName = "D2: the in-memory replica opens for any account text, such as a standard account storage key")]
    [DataRow("storage-key")]
    [DataRow("alice@example.com")]
    public async Task InMemoryReplicaAcceptsAnyAccountText(string kind)
    {
        // A storage key is 64 hex characters, and an e-mail address has characters an HLC node id does not allow.
        var account = kind == "storage-key" ? new BsyncAccountScope("app", "prod", "alice").StorageKey : kind;
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddBitBsyncServices(client => client
            .UseHttp(new Uri("https://example.invalid/"))
            .UseAccount((_, _) => Task.FromResult(account))
            .UseInMemory()
            .AddCollection<Note>("notes", NoteJsonContext.Default, configure: o => o with { StartReplication = false }));
        await using var provider = services.BuildServiceProvider();
        var notes = provider.GetRequiredService<IBsyncCollection<Note>>();

        Assert.IsEmpty(await notes.QueryAsync());
        Assert.AreEqual(BsyncConfirmation.SavedLocally, (await notes.SaveAsync(new Note { Id = "n1" })).Confirmation);
    }

    [TestMethod(DisplayName = "D6 D2: registering a local replica in an ASP.NET Core server project fails at registration")]
    public void LocalReplicaRefusedOnServer()
    {
        var services = WebApplication.CreateSlimBuilder().Services;

        var error = Assert.ThrowsExactly<InvalidOperationException>(() => services.AddBitBsyncServices(b => b
            .UseHttp(new Uri("http://localhost/"))
            .UseInMemory()
            .AddCollection<Note>("notes", NoteJsonContext.Default)));

        Assert.Contains("AddServerSyncCollection", error.Message);
    }

    [TestMethod(DisplayName = "D2: AllowInWebHost opts a single-user app that hosts its UI on a local web server out of that refusal")]
    public async Task LocalReplicaAllowedInWebHostOnRequest()
    {
        var services = WebApplication.CreateSlimBuilder().Services;

        services.AddBitBsyncServices(b => b
            .UseHttp(new Uri("http://localhost/"))
            .UseInMemory()
            .AllowInWebHost()
            .AddCollection<Note>("notes", NoteJsonContext.Default, configure: options => options with { StartReplication = false }));
        await using var provider = services.BuildServiceProvider();

        Assert.IsNotNull(provider.GetRequiredService<IBsyncCollection<Note>>());
    }

    [TestMethod(DisplayName = "D2: session features compose with any storage: after it, in order, once each, before the collection's configure, and removable")]
    public async Task SessionFeaturesComposeWithAnyStorage()
    {
        var calls = new List<string>();
        var first = new RecordingFeature("first", calls);
        var second = new RecordingFeature("second", calls);
        var removed = new RecordingFeature("removed", calls);
        var services = new ServiceCollection();
        services.AddBitBsyncServices(b =>
        {
            b.UseHttp(new Uri("http://localhost/"))
                .UseStorage(new RecordingStorage(calls))
                .AddSessionFeature(first)
                .AddSessionFeature(second)
                .AddSessionFeature(first)
                .AddSessionFeature(removed)
                .RemoveSessionFeature(removed)
                .AddCollection<Note>("notes", NoteJsonContext.Default, configure: options =>
                {
                    calls.Add("configure");
                    return options with { StartReplication = false };
                });
            CollectionAssert.AreEqual(new IBsyncSessionFeature[] { first, second }, b.SessionFeatures.ToArray());
        });
        await using var provider = services.BuildServiceProvider();

        var session = provider.GetRequiredService<BsyncSession<Note>>();

        Assert.IsNotNull(session);
        CollectionAssert.AreEqual(new[] { "storage", "first", "second", "configure" }, calls);
    }

    [TestMethod(DisplayName = "C4: an uncoordinated collection's own wait accepts a revision naming the collection's registered name")]
    public async Task OwnWaitAcceptsTheRegisteredName()
    {
        var services = new ServiceCollection();
        services.AddBitBsyncServices(b => b
            .UseHttp(new Uri("http://localhost/"))
            .UseStorage(new RecordingStorage([]))
            .AddCollection<Note>("notes", NoteJsonContext.Default, configure: options => options with { StartReplication = false }));
        await using var provider = services.BuildServiceProvider();
        var session = provider.GetRequiredService<BsyncSession<Note>>();

        var own = await session.SyncAsync("alice", BsyncGoal.Accepted("notes", "doc", 1), TimeSpan.Zero);

        Assert.IsFalse(own.Reached);
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => session.SyncAsync("alice", BsyncGoal.Accepted("orders", "doc", 1), TimeSpan.Zero));
    }

    [TestMethod(DisplayName = "The in-memory storage reports its limits without creating a phantom scope in its feed states")]
    public async Task InMemoryLimitsCreateNoScope()
    {
        var services = new ServiceCollection();
        services.AddBitBsyncServerServices(b => b.UseInMemory().AddCollection<Note>("notes", NoteJsonContext.Default));
        await using var provider = services.BuildServiceProvider();
        var authority = provider.GetRequiredService<IBsyncAuthority<Note>>();

        Assert.IsGreaterThan(0, authority.Limits.MaxOperationsPerPush);

        Assert.IsEmpty(await ((IBsyncAdministration)authority).GetFeedStatesAsync());
    }

    private sealed class RecordingStorage(List<string> calls) : IBsyncClientStorage
    {
        public BsyncSessionOptions<TDocument> Configure<TDocument>(IServiceProvider services, BsyncCollection<TDocument> collection, BsyncSessionOptions<TDocument> options)
            where TDocument : class, IBsyncEntity
        {
            calls.Add("storage");
            var clone = BsyncDocumentCloner.Json(collection.DocumentType);
            return options with { OpenReplica = (account, _) => Task.FromResult(new BsyncLocalReplica<TDocument>(new BsyncInMemoryLocalStore<TDocument>(clone), account)) };
        }
    }

    private sealed class RecordingFeature(string name, List<string> calls) : IBsyncSessionFeature
    {
        public BsyncSessionOptions<TDocument> Configure<TDocument>(IServiceProvider services, BsyncCollection<TDocument> collection, BsyncSessionOptions<TDocument> options)
            where TDocument : class, IBsyncEntity
        {
            calls.Add(name);
            return options;
        }
    }

    [TestMethod(DisplayName = "D2: AddBitBsyncServices without a server or a storage fails at registration, naming what is missing")]
    public void MissingPiecesFailEarly()
    {
        var noServer = Assert.ThrowsExactly<InvalidOperationException>(() => new ServiceCollection().AddBitBsyncServices(b => b.UseInMemory().AddCollection<Note>("notes", NoteJsonContext.Default)));
        var noStorage = Assert.ThrowsExactly<InvalidOperationException>(() => new ServiceCollection().AddBitBsyncServices(b => b.UseHttp(new Uri("http://localhost/")).AddCollection<Note>("notes", NoteJsonContext.Default)));

        Assert.Contains("UseHttp", noServer.Message);
        Assert.Contains("UseIndexedDb", noStorage.Message);
    }
}
