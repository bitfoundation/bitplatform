
namespace Bit.Bsync;

/// <summary>
/// The index behaviour every <see cref="IBsyncLocalStore{TDocument}"/> must provide (ADR-018). Each case's factory must open
/// an empty store declaring <see cref="Indexes"/>. Stores that do not maintain indexes pass through the default
/// (in-memory) implementation; stores that do must give the same results.
/// </summary>
public static class BsyncLocalStoreIndexConformance
{
    /// <summary>An index on the title (strings, ordinal order).</summary>
    public static BsyncIndex<BsyncConformanceDocument, string> Title { get; } = BsyncIndex<BsyncConformanceDocument>.Create("title", d => d.Title);

    /// <summary>An index on the title's length (numbers, numeric order).</summary>
    public static BsyncIndex<BsyncConformanceDocument, int> Length { get; } = BsyncIndex<BsyncConformanceDocument>.Create("length", d => d.Title.Length);

    /// <summary>An index on the part of the title after ':', or <see langword="null"/> without one.</summary>
    public static BsyncIndex<BsyncConformanceDocument, string?> Tag { get; } = BsyncIndex<BsyncConformanceDocument>.Create("tag", d => d.Title.IndexOf(':') is var i and >= 0 ? d.Title[(i + 1)..] : null);

    /// <summary>The indexes a store under test must be opened with.</summary>
    public static IReadOnlyList<BsyncIndex<BsyncConformanceDocument>> Indexes { get; } = [Title, Length, Tag];

    private static BsyncConformanceDocument Document(string id, string title, bool deleted = false) =>
        new() { Id = id, Title = title, Deleted = deleted, UpdatedAt = new BsyncHlcTimestamp(10, 0, "n") };

    private static BsyncRecordUpdate<BsyncConformanceDocument> Clean(string id, string title, long generation = 0) =>
        new(id, _ => new BsyncRecord<BsyncConformanceDocument>(Document(id, title), Document(id, title), IsDirty: false) { BaseVersion = 1, Generation = generation });

    private static BsyncRecordUpdate<BsyncConformanceDocument> Edited(string id, string title) =>
        new(id, _ => new BsyncRecord<BsyncConformanceDocument>(Document(id, title), null, IsDirty: true) { LocalRevision = 1 });

    private static async Task<string[]> Ids(IBsyncLocalStore<BsyncConformanceDocument> store, BsyncIndexQuery<BsyncConformanceDocument> query, int limit = 100, BsyncIndexCursor? after = null) =>
        [.. (await store.QueryIndexAsync(query, after, limit)).Select(d => d.Id)];

    /// <summary>All cases.</summary>
    public static IReadOnlyList<BsyncConformanceCase> Cases { get; } =
    [
        new("Index ADR-018: ranges in both directions; equal keys by id; null first; numbers in numeric order", async create =>
        {
            var store = await create();
            await store.UpdateAsync([Clean("a", "b"), Clean("b", "a"), Edited("c", "c:x"), Clean("d", "b"), Clean("e", "bbbbbbbbbb"), Clean("f", "b:a")]);

            BsyncCheck.Sequence(["b", "a", "d", "f", "e", "c"], await Ids(store, Title.All())); // ":" (3A) sorts before "b" (62)
            BsyncCheck.Sequence(["c", "e", "f", "d", "a", "b"], await Ids(store, Title.All().Descending()));
            BsyncCheck.Sequence(["a", "d"], await Ids(store, Title.Equal("b")));
            BsyncCheck.Sequence(["a", "d", "f", "e", "c"], await Ids(store, Title.Between("b", "c:x")));
            BsyncCheck.Sequence(["f", "e", "c"], await Ids(store, Title.From("b", exclusive: true)));
            BsyncCheck.Sequence(["b", "a", "d"], await Ids(store, Title.Before("b", inclusive: true)));
            BsyncCheck.Sequence(["b"], await Ids(store, Title.Before("b")));
            BsyncCheck.Sequence(["d", "a"], await Ids(store, Title.Equal("b").Descending()));
            BsyncCheck.Sequence(["a", "b", "d", "c", "f", "e"], await Ids(store, Length.All())); // 1, 1, 1, 3, 3, 10: not "10" < "3"
            BsyncCheck.Sequence(["e"], await Ids(store, Length.From(4)));
            BsyncCheck.Sequence(["a", "b", "d", "e", "f", "c"], await Ids(store, Tag.All())); // four nulls first, then "a", "x"
            BsyncCheck.Sequence(["f", "c"], await Ids(store, Tag.From("")));
            BsyncCheck.Equal(2, await store.CountIndexAsync(Title.Equal("b")));
            BsyncCheck.Equal(6, await store.CountIndexAsync(Length.All()));
            BsyncCheck.Equal(0, await store.CountIndexAsync(Title.Between("x", "a")));
        }),

        new("Index ADR-018 I08: pages resume after the cursor across equal keys, in both directions, without gaps or repeats", async create =>
        {
            var store = await create();
            await store.UpdateAsync([.. Enumerable.Range(0, 11).Select(i => Clean($"s{i:D2}", "same")), Clean("first", "a"), Clean("last", "z")]);

            foreach (var query in new[] { Title.All(), Title.All().Descending(), Title.Equal("same") })
            {
                var all = await Ids(store, query);
                var paged = new List<string>();
                BsyncIndexCursor? after = null;
                while (true)
                {
                    var page = await store.QueryIndexAsync(query, after, 3);
                    paged.AddRange(page.Select(d => d.Id));
                    if (page.Count < 3)
                    {
                        break;
                    }

                    after = BsyncLocalStoreIndexing.CursorOf(query, page[^1]);
                }

                BsyncCheck.Sequence(all, paged);
            }

            BsyncCheck.Equal(13, (await Ids(store, Title.All())).Length);
        }),

        new("Index ADR-018: a limit of int.MaxValue (read everything) returns every entry without reserving room for the limit", async create =>
        {
            var store = await create();
            await store.UpdateAsync([Clean("a", "b"), Clean("b", "a"), Edited("c", "c")]);

            BsyncCheck.Sequence(["b", "a", "c"], await Ids(store, Title.All(), int.MaxValue));
            BsyncCheck.Sequence(["c", "a", "b"], await Ids(store, Title.All().Descending(), int.MaxValue));
            BsyncCheck.Sequence(["a", "c"], await Ids(store, Title.All(), int.MaxValue, BsyncLocalStoreIndexing.CursorOf(Title.All(), Document("b", "a"))));
        }),

        new("Index ADR-018 I10: a changed document moves; deleted, hidden and purged documents leave the index", async create =>
        {
            var store = await create();
            await store.UpdateAsync([Clean("a", "a"), Clean("b", "b"), Clean("c", "c"), Clean("old", "d", generation: 0), Clean("gone", "e")]);

            await store.UpdateAsync([
                new("a", r => r! with { Current = Document("a", "zz"), IsDirty = true, LocalRevision = 2 }),
                new("b", r => r! with { Current = Document("b", "b", deleted: true), IsDirty = true, LocalRevision = 2 }),
                new("c", r => r! with { MissingAfterReset = true }),
            ]);
            await store.PurgeAsync(["old"], generation: 1);

            BsyncCheck.Sequence(["gone", "a"], await Ids(store, Title.All()));
            BsyncCheck.Equal(2, await store.CountIndexAsync(Title.All()));
            BsyncCheck.Sequence(["a"], await Ids(store, Length.From(2)));

            await store.UpdateAsync([new("c", r => r! with { MissingAfterReset = false })]);
            BsyncCheck.Sequence(["c", "gone", "a"], await Ids(store, Title.All()));
        }),

        new("Index ADR-018 I03: a failed update leaves the index unchanged", async create =>
        {
            var store = await create();
            await store.UpdateAsync([Clean("a", "a")]);

            await BsyncCheck.Throws<BsyncConformanceFault>(() => store.UpdateAsync([
                new("a", r => r! with { Current = Document("a", "moved") }),
                new("b", _ => throw new BsyncConformanceFault("boom")),
            ]));

            BsyncCheck.Sequence(["a"], await Ids(store, Title.Equal("a")));
            BsyncCheck.Equal(0, await store.CountIndexAsync(Title.Equal("moved")));
        }),

        new("Index ADR-018 T59: string keys compare by UTF-16 code units (ordinal), also beyond the BMP", async create =>
        {
            var store = await create();
            await store.UpdateAsync([Clean("1", "�"), Clean("2", "z"), Clean("3", "\U0001F600"), Clean("4", "é"), Clean("5", "Z")]);

            // Ordinal: 'Z' (5A) < 'z' (7A) < 'é' (E9) < U+1F600 (D83D DE00) < U+FFFD. UTF-8 byte order would put U+FFFD first.
            BsyncCheck.Sequence(["5", "2", "4", "3", "1"], await Ids(store, Title.All()));
        }),

        new("Index ADR-018 T59: an unpaired surrogate is keyed as U+FFFD, so every store stores it and finds it the same way", async create =>
        {
            var store = await create();
            await store.UpdateAsync([Clean("1", "a\uD800"), Clean("2", "a\uFFFD"), Clean("3", "a\uDC00b"), Clean("4", "\U0001F600"), Clean("5", "b"), Clean("6", "\uDE00\uD83D")]);

            BsyncCheck.Sequence(["1", "2"], await Ids(store, Title.Equal("a\uDFFF")));
            BsyncCheck.Sequence(["1", "2"], await Ids(store, Title.Equal("a\uFFFD")));
            BsyncCheck.Equal(2, await store.CountIndexAsync(Title.Equal("a\uD800")));
            BsyncCheck.Sequence(["4"], await Ids(store, Title.Equal("\U0001F600"))); // a pair is kept
            BsyncCheck.Sequence(["6"], await Ids(store, Title.Equal("\uFFFD\uFFFD"))); // a reversed pair is two unpaired halves
            BsyncCheck.Sequence(["1", "2", "3", "5", "4", "6"], await Ids(store, Title.All()));
        }),

        new("Index ADR-018: an index the store was not opened with is evaluated in memory, with the same results", async create =>
        {
            var store = await create();
            var reversed = BsyncIndex<BsyncConformanceDocument>.Create("reversed", d => new string([.. d.Title.Reverse()]));
            await store.UpdateAsync([Clean("a", "ab"), Clean("b", "ba"), Clean("c", "ca")]);

            BsyncCheck.Sequence(["b", "c", "a"], await Ids(store, reversed.All()));
            BsyncCheck.Equal(2, await store.CountIndexAsync(reversed.Between("a", "az")));
        }),
    ];
}
