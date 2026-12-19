using System.Text.Json;
using Bit.Bsync.Tests.TestSupport;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.Blazor;

/// <summary>
/// E3: the browser's storage estimate and persistence come from Bit.Bsync.Blazor for every replica storage, and only fill
/// what the storage leaves unset.
/// </summary>
[TestClass]
public sealed class BrowserPersistenceFeatureTests
{
    private static readonly BsyncCollection<Note> Notes = new("notes", NoteJsonContext.Default.Note, []);

    [TestMethod(DisplayName = "E3: UseBrowserPersistence asks for persistence on open, keeps asking later and reports the estimate, with any storage")]
    public async Task RequestsOnOpenAndReportsTheEstimate()
    {
        var js = new FakeJs { Persist = true, Estimate = [10, 100] };

        var replica = await OpenAsync(BsyncBrowserPersistenceFeature.Instance, js, new BsyncLocalReplica<Note>(Store(), "node"));

        Assert.IsTrue(replica.PersistentStorage);
        Assert.IsNotNull(replica.RequestPersistence);
        Assert.AreEqual(new BsyncStorageEstimate(10, 100), await replica.EstimateStorage!(CancellationToken.None));
        Assert.IsTrue(await replica.RequestPersistence(CancellationToken.None));
        CollectionAssert.AreEqual(new[] { "requestPersistence", "estimate", "requestPersistence" }, js.Calls);
    }

    [TestMethod(DisplayName = "E3: UseBrowserPersistence(false) never asks: it reports whether storage is persistent and leaves asking to the app")]
    public async Task ReportOnlyNeverAsks()
    {
        var js = new FakeJs { Persisted = false, Estimate = [-1, -1] };

        var replica = await OpenAsync(BsyncBrowserPersistenceFeature.ReportOnly, js, new BsyncLocalReplica<Note>(Store(), "node"));

        Assert.IsFalse(replica.PersistentStorage);
        Assert.IsNull(replica.RequestPersistence);
        Assert.IsNull(await replica.EstimateStorage!(CancellationToken.None));
        CollectionAssert.AreEqual(new[] { "persisted", "estimate" }, js.Calls);
    }

    [TestMethod(DisplayName = "E3: a storage that reports its own estimate and persistence keeps them")]
    public async Task StorageOwnValuesWin()
    {
        var js = new FakeJs();
        var own = new BsyncLocalReplica<Note>(Store(), "node")
        {
            PersistentStorage = false,
            EstimateStorage = _ => Task.FromResult<BsyncStorageEstimate?>(new(1, 2)),
            RequestPersistence = _ => Task.FromResult(false),
        };

        var replica = await OpenAsync(BsyncBrowserPersistenceFeature.Instance, js, own);

        Assert.AreSame(own.EstimateStorage, replica.EstimateStorage);
        Assert.AreSame(own.RequestPersistence, replica.RequestPersistence);
        Assert.IsFalse(replica.PersistentStorage);
        Assert.IsEmpty(js.Calls);
    }

    [TestMethod(DisplayName = "E3: UseBrowserPersistence keeps one of its two forms: the last call wins")]
    public void LastCallWins()
    {
        IReadOnlyList<IBsyncSessionFeature> features = [];
        new ServiceCollection().AddBitBsyncServices(b =>
        {
            b.UseHttp(new Uri("http://localhost/")).UseInMemory().UseBrowserPersistence().UseBrowserPersistence(requestOnOpen: false);
            features = [.. b.SessionFeatures];
        });

        CollectionAssert.AreEqual(new IBsyncSessionFeature[] { BsyncBrowserPersistenceFeature.ReportOnly }, features.ToArray());
    }

    private static BsyncInMemoryLocalStore<Note> Store() => new(BsyncDocumentCloner.Json(NoteJsonContext.Default.Note));

    private static async Task<BsyncLocalReplica<Note>> OpenAsync(IBsyncSessionFeature feature, FakeJs js, BsyncLocalReplica<Note> opened)
    {
        await using var services = new ServiceCollection().AddSingleton<IJSRuntime>(js).BuildServiceProvider();
        var options = feature.Configure(services, Notes, new BsyncSessionOptions<Note>
        {
            Cloner = BsyncDocumentCloner.Json(NoteJsonContext.Default.Note),
            CreateTransport = _ => throw new InvalidOperationException(),
            OpenReplica = (_, _) => Task.FromResult(opened),
        });
        return await options.OpenReplica("account", CancellationToken.None);
    }

    // BL0016 flags the stand-in runtime answering its own calls; there is no browser to fail.
#pragma warning disable BL0016
    private sealed class FakeJs : IJSRuntime, IJSObjectReference
    {
        public List<string> Calls { get; } = [];

        public bool Persist { get; init; }

        public bool Persisted { get; init; }

        public long[] Estimate { get; init; } = [-1, -1];

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => Answer<TValue>(identifier);

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) => Answer<TValue>(identifier);

        public ValueTask DisposeAsync() => default;

        private ValueTask<TValue> Answer<TValue>(string identifier)
        {
            if (identifier != "import")
            {
                Calls.Add(identifier);
            }

            object? answer = identifier switch
            {
                "import" => this,
                "requestPersistence" => Persist,
                "persisted" => Persisted,
                "estimate" => JsonSerializer.SerializeToElement(Estimate),
                _ => throw new InvalidOperationException(identifier),
            };
            return new((TValue)answer!);
        }
    }
#pragma warning restore BL0016
}
