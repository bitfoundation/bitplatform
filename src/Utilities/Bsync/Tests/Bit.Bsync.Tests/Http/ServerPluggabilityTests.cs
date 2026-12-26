using Bit.Bsync.Tests.TestSupport;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.Http;

/// <summary>
/// D3: every server piece can be replaced or turned off: a collection's authority can be wrapped once for every caller, a
/// collection can keep its feeds in a storage of its own, and the optional routes (hints, batches, stream) can be left out.
/// </summary>
[TestClass]
public sealed class ServerPluggabilityTests
{
    private static async Task<WebApplication> ServerAsync(Action<BsyncServerBuilder> configure, Func<IReadOnlySet<string>, BsyncEndpointOptions>? endpoints = null)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services.AddBitBsyncServerServices(configure);
        var app = builder.Build();
        app.MapBitBsync(endpoints ?? (schemas => new BsyncEndpointOptions { SupportedSchemas = schemas, ResolveScope = _ => "tenant", AllowAnonymous = true }));
        await app.StartAsync();
        return app;
    }

    private static async Task<int> ReplicateAsync(WebApplication server)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddBitBsyncServices(bsync => bsync
            .UseHttp(server.GetTestServer().BaseAddress, _ => server.GetTestServer().CreateClient())
            .UseInMemory()
            .AddCollection<Note>("notes", NoteJsonContext.Default, configure: options => options with { Interval = TimeSpan.FromHours(1) }));
        await using var provider = services.BuildServiceProvider();
        var notes = provider.GetRequiredService<IBsyncCollection<Note>>();
        await notes.SaveAsync(new Note { Id = "n1", Title = "hello" });
        // Waits for the upload itself, not for a status that says nothing is pending.
        var synced = await notes.SyncAsync(BsyncGoal.Complete, TimeSpan.FromSeconds(30));
        Assert.IsTrue(synced.Reached, $"Not synced in time: {synced}");

        return provider.GetRequiredService<BsyncSession<Note>>().Status.Pending;
    }

    [TestMethod(DisplayName = "D3: DecorateAuthority wraps a collection's authority once, for the HTTP endpoints and the container alike")]
    public async Task DecoratedAuthorityServesEveryCaller()
    {
        CountingAuthority? wrapper = null;
        await using var server = await ServerAsync(b => b
            .UseInMemory()
            .AddCollection<Note>("notes", NoteJsonContext.Default, configure: notes => notes with
            {
                DecorateAuthority = (_, inner) => wrapper = new CountingAuthority(inner),
            }));

        var pending = await ReplicateAsync(server);

        Assert.AreEqual(0, pending);
        Assert.IsNotNull(wrapper);
        Assert.IsGreaterThan(0, wrapper.Pushes);
        Assert.IsGreaterThan(0, wrapper.Pulls);
        Assert.AreSame(wrapper, server.Services.GetRequiredService<IBsyncAuthority<Note>>());

        // The wrapper forwards no IBsyncCommitNotifier, so no hint stream is mapped for the collection.
        var hints = await server.GetTestServer().CreateClient().GetAsync("sync/collections/notes/hints");
        Assert.AreEqual(System.Net.HttpStatusCode.NotFound, hints.StatusCode);
    }

    [TestMethod(DisplayName = "D3: a collection keeps its feeds in a storage of its own; without any storage, registration names the collection")]
    public async Task CollectionsChooseTheirStorage()
    {
        var own = new RecordingStorage(new BsyncInMemoryServerStorage());
        var shared = new RecordingStorage(new BsyncInMemoryServerStorage());
        var services = new ServiceCollection();
        services.AddBitBsyncServerServices(b => b
            .UseStorage(shared)
            .AddCollection<Note>("notes", NoteJsonContext.Default, configure: notes => notes with { Storage = own })
            .AddCollection<Note>("archive", NoteJsonContext.Default));
        await using var provider = services.BuildServiceProvider();
        var collections = provider.GetRequiredService<BsyncServerCollections>();

        Assert.IsTrue(collections.TryGet<Note>(provider, "notes", out _, out _));
        Assert.IsTrue(collections.TryGet<Note>(provider, "archive", out _, out _));

        CollectionAssert.AreEqual(new[] { "notes" }, own.Created);
        CollectionAssert.AreEqual(new[] { "archive" }, shared.Created);

        // Only per-collection storages: no builder storage is needed.
        var alone = new ServiceCollection();
        alone.AddBitBsyncServerServices(b => b.AddCollection<Note>("notes", NoteJsonContext.Default, configure: notes => notes with { Storage = new BsyncInMemoryServerStorage() }));
        await using (var provider2 = alone.BuildServiceProvider())
        {
            Assert.IsNotNull(provider2.GetRequiredService<IBsyncAuthority<Note>>());
        }

        var error = Assert.ThrowsExactly<InvalidOperationException>(() => new ServiceCollection().AddBitBsyncServerServices(b => b
            .AddCollection<Note>("notes", NoteJsonContext.Default, configure: notes => notes with { Storage = new BsyncInMemoryServerStorage() })
            .AddCollection<Note>("archive", NoteJsonContext.Default)));
        Assert.Contains("'archive'", error.Message);
    }

    [TestMethod(DisplayName = "D3 protocol §8: routes turned off are not mapped nor advertised, and a client still replicates")]
    public async Task OptionalRoutesCanBeTurnedOff()
    {
        await using var server = await ServerAsync(
            b => b.UseInMemory().AddCollection<Note>("notes", NoteJsonContext.Default),
            schemas => new BsyncEndpointOptions
            {
                SupportedSchemas = schemas,
                ResolveScope = _ => "tenant",
                AllowAnonymous = true,
                Hints = false,
                PullBatches = false,
                PushBatches = false,
                PullStream = false,
            });
        var client = server.GetTestServer().CreateClient();
        client.DefaultRequestHeaders.Add("Bsync-Protocol", "1");
        client.DefaultRequestHeaders.Add("Bsync-Schema", BsyncClientBuilder.DefaultSchemaId("notes"));

        Assert.AreEqual(System.Net.HttpStatusCode.NotFound, (await client.GetAsync("sync/hints")).StatusCode);
        Assert.AreEqual(System.Net.HttpStatusCode.NotFound, (await client.GetAsync("sync/collections/notes/hints")).StatusCode);
        Assert.AreEqual(System.Net.HttpStatusCode.NotFound, (await client.PostAsync("sync/pull", new StringContent("{}"))).StatusCode);
        Assert.AreEqual(System.Net.HttpStatusCode.NotFound, (await client.PostAsync("sync/push", new StringContent("{}"))).StatusCode);
        Assert.AreEqual(System.Net.HttpStatusCode.NotFound, (await client.PostAsync("sync/stream", new StringContent("{}"))).StatusCode);
        var pull = await client.PostAsync("sync/collections/notes/pull", new StringContent("""{"checkpoint":null,"limit":10}""", System.Text.Encoding.UTF8, "application/json"));
        var body = await pull.Content.ReadAsStringAsync();
        Assert.IsTrue(pull.IsSuccessStatusCode, body);
        foreach (var feature in new[] { BsyncFeatures.HintsMultiplex, BsyncFeatures.PullBatch, BsyncFeatures.PushBatch, BsyncFeatures.PullStream })
        {
            Assert.DoesNotContain("\"" + feature + "\"", body);
        }

        Assert.AreEqual(0, await ReplicateAsync(server));
    }

    private sealed class CountingAuthority(IBsyncAuthority<Note> inner) : IBsyncAuthority<Note>
    {
        private int _pulls;
        private int _pushes;

        public int Pulls => _pulls;

        public int Pushes => _pushes;

        public BsyncAuthorityLimits Limits => inner.Limits;

        public Task<BsyncPullResult<Note>> PullAsync(BsyncCallContext context, BsyncPullRequest request, CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref _pulls);
            return inner.PullAsync(context, request, cancellationToken);
        }

        public Task<BsyncPushResult<Note>> PushAsync(BsyncCallContext context, BsyncPushRequest<Note> request, CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref _pushes);
            return inner.PushAsync(context, request, cancellationToken);
        }
    }

    private sealed class RecordingStorage(IBsyncServerStorage inner) : IBsyncServerStorage
    {
        public List<string> Created { get; } = [];

        public Task<IBsyncAuthority<TDocument>> CreateAuthorityAsync<TDocument>(IServiceProvider services, BsyncServerCollection<TDocument> collection, CancellationToken cancellationToken)
            where TDocument : class, IBsyncEntity
        {
            Created.Add(collection.Name);
            return inner.CreateAuthorityAsync(services, collection, cancellationToken);
        }
    }
}
