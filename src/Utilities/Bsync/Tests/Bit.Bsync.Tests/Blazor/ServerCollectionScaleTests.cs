using System.Security.Claims;
using Bit.Bsync.Tests.TestSupport;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.Blazor;

/// <summary>
/// Plan item P15: a server-connected collection reads only the pages a default-order query needs, counts without keeping
/// the scope (so beyond the scan limit), and coalesces a burst of commits into one change notification.
/// </summary>
[TestClass]
public sealed class ServerCollectionScaleTests
{
    /// <summary>A read-only authority over <paramref name="count"/> synthetic documents, counting list calls.</summary>
    private sealed class Synthetic(int count) : IBsyncAuthority<Note>, IBsyncDocumentReader<Note>
    {
        public int Lists;

        public BsyncAuthorityLimits Limits { get; } = new(100, 1000);

        private static string Id(int i) => $"n{i:D6}";

        public Task<BsyncStoredDocument<Note>?> GetAsync(BsyncCallContext context, string id, CancellationToken cancellationToken = default) =>
            Task.FromResult<BsyncStoredDocument<Note>?>(null);

        public Task<IReadOnlyList<BsyncStoredDocument<Note>>> ListAsync(BsyncCallContext context, int limit, string? afterId = null, CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref Lists);
            var start = afterId is null ? 0 : int.Parse(afterId[1..], System.Globalization.CultureInfo.InvariantCulture) + 1;
            IReadOnlyList<BsyncStoredDocument<Note>> page = [.. Enumerable.Range(start, Math.Max(0, Math.Min(limit, count - start)))
                .Select(i => new BsyncStoredDocument<Note>(new Note { Id = Id(i), Title = i % 2 == 0 ? "even" : "odd" }, i + 1))];
            return Task.FromResult(page);
        }

        public Task<BsyncPullResult<Note>> PullAsync(BsyncCallContext context, BsyncPullRequest request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<BsyncPushResult<Note>> PushAsync(BsyncCallContext context, BsyncPushRequest<Note> request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private static BsyncServerSyncCollection<Note> Collection(IBsyncAuthority<Note> authority, TimeSpan? delay = null) =>
        new(authority,
            _ => Task.FromResult(new BsyncCallContext(new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, "alice")], "test")), "default")),
            new BsyncHybridLogicalClock("server", new ManualClock(1_000)),
            NoteJson.Clone)
        {
            ChangeNotificationDelay = delay ?? TimeSpan.FromMilliseconds(50),
        };

    [TestMethod(DisplayName = "P15: a default-order query reads only the pages it needs")]
    public async Task DefaultOrderQueryStopsEarly()
    {
        var authority = new Synthetic(5000);
        using var collection = Collection(authority);

        var first = await collection.QueryAsync(new BsyncQuery<Note> { Where = n => n.Title == "odd", Skip = 2, Limit = 10 });

        Assert.AreSequenceEqual(["n000005", "n000007", "n000009"], first.Take(3).Select(n => n.Id));
        Assert.AreEqual(10, first.Count);
        Assert.AreEqual(1, authority.Lists);
    }

    [TestMethod(DisplayName = "P15: counting and ordered queries stream through a scope of any size; an ordered query keeps only its page")]
    public async Task CountsHaveNoScanLimit()
    {
        var authority = new Synthetic(10_050);
        using var collection = Collection(authority);

        Assert.AreEqual(10_050, await collection.CountAsync());
        Assert.AreEqual(10_050 / 2, await collection.CountAsync(new BsyncQuery<Note> { Where = n => n.Title == "even" }));
        var descending = await collection.QueryAsync(new BsyncQuery<Note> { Order = (a, b) => string.CompareOrdinal(b.Id, a.Id), Skip = 1, Limit = 3 });
        Assert.AreSequenceEqual(["n010048", "n010047", "n010046"], descending.Select(n => n.Id));
        var tied = await collection.QueryAsync(new BsyncQuery<Note> { Order = (a, b) => string.CompareOrdinal(a.Title, b.Title), Limit = 2 });
        Assert.AreSequenceEqual(["n000000", "n000002"], tied.Select(n => n.Id)); // "even" first; ties by id
    }

    [TestMethod(DisplayName = "P15: a burst of commits raises one change notification, off the committing thread")]
    public async Task BurstsAreCoalesced()
    {
        var authority = new BsyncInMemorySyncServer<Note>(NoteJson.ServerOptions());
        using var writer = Collection(authority);
        // A window wide enough for the 20 saves even when the machine is busy with parallel tests.
        using var reader = Collection(authority, TimeSpan.FromSeconds(1));
        await reader.QueryAsync();
        var notifications = 0;
        using var subscription = reader.Subscribe(() => Interlocked.Increment(ref notifications));

        for (var i = 0; i < 20; i++)
        {
            await writer.SaveAsync(new Note { Id = $"n{i}" });
        }

        var during = Volatile.Read(ref notifications);
        await Task.Delay(2000);

        Assert.AreEqual(0, during);
        Assert.IsInRange(1, 2, Volatile.Read(ref notifications));
    }
}
