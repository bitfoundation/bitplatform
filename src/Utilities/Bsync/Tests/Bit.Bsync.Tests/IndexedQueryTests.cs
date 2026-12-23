using Bit.Bsync.Tests.TestSupport;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

/// <summary>ADR-018 through the collection API: index ranges, residual filters, skip, count, and in-memory evaluation.</summary>
[TestClass]
public sealed class IndexedQueryTests
{
    private static readonly BsyncIndex<Note, string> ByTitle = BsyncIndex<Note>.Create("title", n => n.Title);

    private static async Task<(BsyncSession<Note> Session, BsyncLocalSyncCollection<Note> Notes)> CollectionAsync()
    {
        var server = InMemorySyncServerRef.Create(BsyncSystemPhysicalClock.Instance);
        var session = new BsyncSession<Note>(new BsyncSessionOptions<Note>
        {
            Cloner = NoteJson.Clone,
            OpenReplica = (_, _) => Task.FromResult(new BsyncLocalReplica<Note>(new BsyncInMemoryLocalStore<Note>(NoteJson.Clone, [ByTitle]), "n")),
            CreateTransport = _ => new ServerRefTransport(server),
            Interval = TimeSpan.FromMinutes(10),
        });
        var notes = new BsyncLocalSyncCollection<Note>(session, _ => Task.FromResult("alice"));
        for (var i = 0; i < 450; i++)
        {
            await notes.SaveAsync(new Note { Id = $"n{i:D3}", Title = $"t{i % 30:D2}", Body = i % 2 == 0 ? "even" : "odd" });
        }

        await notes.DeleteAsync("n001");
        return (session, notes);
    }

    [TestMethod(DisplayName = "ADR-018: an index range with a residual filter, skip and limit pages through the store; counts match")]
    public async Task RangeFilterSkipCount()
    {
        var (session, notes) = await CollectionAsync();
        await using var _ = session;

        var query = new BsyncQuery<Note> { Index = ByTitle.Between("t05", "t09").Descending(), Where = n => n.Body == "even", Skip = 10, Limit = 20 };
        var page = await notes.QueryAsync(query);
        var expected = Enumerable.Range(0, 450)
            .Where(i => i != 1 && i % 30 is >= 5 and <= 9 && i % 2 == 0)
            .Select(i => (Title: $"t{i % 30:D2}", Id: $"n{i:D3}"))
            .OrderByDescending(e => e.Title, StringComparer.Ordinal).ThenByDescending(e => e.Id, StringComparer.Ordinal)
            .ToList();

        Assert.AreSequenceEqual(expected.Skip(10).Take(20).Select(e => e.Id), page.Select(n => n.Id));
        Assert.AreEqual(expected.Count, await notes.CountAsync(query));
        Assert.AreEqual(449, await notes.CountAsync(new BsyncQuery<Note> { Index = ByTitle.All() })); // one deleted
        Assert.AreEqual(15, await notes.CountAsync(new BsyncQuery<Note> { Index = ByTitle.Equal("t05") }));
        Assert.AreEqual(225, await notes.CountAsync(new BsyncQuery<Note> { Where = n => n.Body == "even" }));
        Assert.AreSequenceEqual(["n447", "n448", "n449"], (await notes.QueryAsync(new BsyncQuery<Note> { Skip = 446, Limit = 10 })).Select(n => n.Id)); // id order, deleted skipped
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => notes.QueryAsync(new BsyncQuery<Note> { Index = ByTitle.All(), Order = (a, b) => 0 }));
    }

    [TestMethod(DisplayName = "ADR-018: in-memory evaluation (server-connected collections) gives the same order, range and skip")]
    public void ApplyMatchesStoreOrder()
    {
        var documents = new[] { "b", "a", "c", "b" }.Select((t, i) => new Note { Id = $"x{i}", Title = t }).Append(new Note { Id = "gone", Title = "b", Deleted = true });
        var query = new BsyncQuery<Note> { Index = ByTitle.From("b").Descending(), Skip = 1, Limit = 2 };

        Assert.AreSequenceEqual(["x3", "x0"], query.Apply(documents).Select(n => n.Id));
    }

    [TestMethod(DisplayName = "I16: a custom order breaks ties by id, so pages neither repeat nor miss a document whatever order the documents come in")]
    public void CustomOrderPagesAreStable()
    {
        var documents = Enumerable.Range(0, 300).Select(i => new Note { Id = $"n{i * 7919 % 300:D3}", Title = "open" }).ToList();
        var paged = new List<string>();
        for (var page = 0; page < 3; page++)
        {
            // Each page reads the documents in another order, as a store may return them after writes.
            var input = page switch { 0 => documents, 1 => documents.AsEnumerable().Reverse().ToList(), _ => [.. documents.OrderBy(d => d.Id.GetHashCode(StringComparison.Ordinal))] };
            var query = new BsyncQuery<Note> { Order = (a, b) => string.CompareOrdinal(a.Title, b.Title), Skip = page * 100, Limit = 100 };
            paged.AddRange(query.Apply(input).Select(n => n.Id));
        }

        Assert.AreSequenceEqual(documents.Select(d => d.Id).Order(StringComparer.Ordinal), paged);
    }

    [TestMethod]
    public async Task QueryMetricsDistinguishMaterializedPagesFromFullSortWithoutContentTags()
    {
        var (session, notes) = await CollectionAsync();
        await using var _ = session;
        var capture = new AsyncLocal<bool>();
        var measurements = new List<(string Name, long Count, string Mode)>();
        using var listener = new System.Diagnostics.Metrics.MeterListener();
        listener.InstrumentPublished = (instrument, owner) =>
        {
            if (instrument.Meter.Name == "Bsync" && instrument.Name.StartsWith("bsync.query.", StringComparison.Ordinal)) owner.EnableMeasurementEvents(instrument);
        };
        listener.SetMeasurementEventCallback<long>((instrument, count, tags, _) =>
        {
            if (!capture.Value) return;
            Assert.AreEqual(1, tags.Length);
            Assert.AreEqual("bsync.query.mode", tags[0].Key);
            measurements.Add((instrument.Name, count, (string)tags[0].Value!));
        });
        listener.Start();
        capture.Value = true;
        await notes.QueryAsync(new() { Index = ByTitle.All(), Limit = 1 });
        await notes.QueryAsync(new() { Order = (a, b) => string.CompareOrdinal(a.Title, b.Title), Limit = 1 });
        capture.Value = false;
        Assert.Contains(("bsync.query.materialized", 200L, "index-page"), measurements);
        Assert.Contains(("bsync.query.materialized", 449L, "full-sort"), measurements);
        Assert.Contains(("bsync.query.returned", 1L, "full-sort"), measurements);
    }
}
