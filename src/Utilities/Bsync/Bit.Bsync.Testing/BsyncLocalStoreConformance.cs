
namespace Bit.Bsync;

/// <summary>
/// The behaviour every <see cref="IBsyncLocalStore{TDocument}"/> must provide (ADR-004). A provider is not supported
/// until every case passes against it, in every runtime where it is used (for example each browser engine).
/// Durability across process restarts is tested separately per provider.
/// </summary>
public static class BsyncLocalStoreConformance
{
    private static BsyncRecord<BsyncConformanceDocument> Dirty(string id, long wall, string title = "t") =>
        new(new BsyncConformanceDocument { Id = id, Title = title, UpdatedAt = new BsyncHlcTimestamp(wall, 0, "n") }, null, IsDirty: true) { LocalRevision = 1 };

    private static BsyncRecord<BsyncConformanceDocument> Conflicted(string id)
    {
        var server = new BsyncConformanceDocument { Id = id, Title = "theirs", UpdatedAt = new BsyncHlcTimestamp(8, 2, "s") };
        return new BsyncRecord<BsyncConformanceDocument>(server, server, IsDirty: false)
        {
            BaseVersion = 9_007_199_254_740_993,
            LocalRevision = 2,
            Conflict = new BsyncConflict<BsyncConformanceDocument>(
                new BsyncConformanceDocument { Id = id, Title = "theirs", UpdatedAt = new BsyncHlcTimestamp(8, 2, "s") },
                9_007_199_254_740_993,
                new BsyncConformanceDocument { Id = id, Title = "mine", Deleted = true, UpdatedAt = new BsyncHlcTimestamp(7, 0, "c") },
                new BsyncConformanceDocument { Id = id, Title = "base", UpdatedAt = new BsyncHlcTimestamp(1, 0, "b") }),
        };
    }

    private static BsyncRecordUpdate<BsyncConformanceDocument> Put(BsyncRecord<BsyncConformanceDocument> record) => new(record.Current.Id, _ => record);

    private static BsyncReplicaCursor Cursor(string checkpoint, long generation = 0, bool resnapshot = false) =>
        new(new BsyncCheckpoint(checkpoint), generation, resnapshot);

    /// <summary>All cases.</summary>
    public static IReadOnlyList<BsyncConformanceCase> Cases { get; } =
    [
        new("Store: an absent record reads as null and the cursor starts at Start", async create =>
        {
            var store = await create();
            BsyncCheck.Null(await store.GetAsync("missing"));
            BsyncCheck.Equal(BsyncReplicaCursor.Initial, await store.GetCursorAsync());
            BsyncCheck.Equal(BsyncHlcTimestamp.MinValue, await store.GetClockHighWaterAsync());
            BsyncCheck.Equal(0, await store.CountDirtyAsync());
            BsyncCheck.Equal(0, (await store.GetPendingAsync(10)).Count);
        }),

        new("Store I02 I12: every SyncRecord field round-trips, including 64-bit versions", async create =>
        {
            var store = await create();
            var pending = new BsyncPendingOperation<BsyncConformanceDocument>("op-1", 6, 9_007_199_254_740_993, new BsyncConformanceDocument { Id = "n1", Title = "sent", UpdatedAt = new BsyncHlcTimestamp(4, 0, "a") });
            var record = new BsyncRecord<BsyncConformanceDocument>(
                new BsyncConformanceDocument { Id = "n1", Title = "current", UpdatedAt = new BsyncHlcTimestamp(5, 1, "a") },
                new BsyncConformanceDocument { Id = "n1", Title = "base", UpdatedAt = new BsyncHlcTimestamp(3, 0, "b") },
                IsDirty: true)
            {
                BaseVersion = 9_007_199_254_740_993,
                LocalRevision = 7,
                Pending = pending,
                Rejection = new BsyncRejection(7, "forbidden", "no") { Arguments = new Dictionary<string, string> { ["limit"] = "200", ["field"] = "títle" } },
                Observed = new BsyncConformanceDocument { Id = "n1", Title = "observed", UpdatedAt = new BsyncHlcTimestamp(6, 0, "c") },
                ObservedVersion = long.MaxValue,
                Generation = 3,
                MissingAfterReset = false,
            };

            await store.UpdateAsync([Put(record)]);
            var read = (await store.GetAsync("n1"))!;

            BsyncCheck.Equal("current", read.Current.Title);
            BsyncCheck.Equal(new BsyncHlcTimestamp(5, 1, "a"), read.Current.UpdatedAt);
            BsyncCheck.Equal("base", read.Base!.Title);
            BsyncCheck.True(read.IsDirty);
            BsyncCheck.Equal(9_007_199_254_740_993L, read.BaseVersion);
            BsyncCheck.Equal(7L, read.LocalRevision);
            BsyncCheck.Equal(pending with { Payload = read.Pending!.Payload }, read.Pending);
            BsyncCheck.Equal("sent", read.Pending.Payload.Title);
            BsyncCheck.Equal(record.Rejection, read.Rejection);
            BsyncCheck.Equal("observed", read.Observed!.Title);
            BsyncCheck.Equal(long.MaxValue, read.ObservedVersion);
            BsyncCheck.Equal(3L, read.Generation);
        }),

        new("Store I04: the sent generation and the confirmed revision round-trip, change and clear, including 64-bit values", async create =>
        {
            var store = await create();
            await store.UpdateAsync([Put(Dirty("sent", 4) with { SentGeneration = 9_007_199_254_740_993, ConfirmedRevision = 3 }), Put(Dirty("unsent", 1))]);

            var sent = (await store.GetAsync("sent"))!;
            BsyncCheck.Equal(9_007_199_254_740_993L, sent.SentGeneration);
            BsyncCheck.Equal(3L, sent.ConfirmedRevision);
            var unsent = (await store.GetAsync("unsent"))!;
            BsyncCheck.Null(unsent.SentGeneration);
            BsyncCheck.Null(unsent.ConfirmedRevision);

            // A transform that keeps the record otherwise unchanged still stores the new values, and clears them again.
            await store.UpdateAsync([new("sent", r => r! with { SentGeneration = 0, ConfirmedRevision = long.MaxValue }), new("unsent", r => r! with { SentGeneration = 2 })]);
            BsyncCheck.Equal(0L, (await store.GetAsync("sent"))!.SentGeneration);
            BsyncCheck.Equal(long.MaxValue, (await store.GetAsync("sent"))!.ConfirmedRevision);
            BsyncCheck.Equal(2L, (await store.GetAsync("unsent"))!.SentGeneration);
            BsyncCheck.Equal(2L, (await store.GetPendingAsync(10)).Single(r => r.Current.Id == "unsent").SentGeneration);

            await store.UpdateAsync([new("sent", r => r! with { SentGeneration = null, ConfirmedRevision = null, IsDirty = false })]);
            var cleared = (await store.GetAsync("sent"))!;
            BsyncCheck.Null(cleared.SentGeneration);
            BsyncCheck.Null(cleared.ConfirmedRevision);
        }),

        new("Store: a limit of int.MaxValue reads every pending and rejected record (the engine reads all of them on a reset)", async create =>
        {
            var store = await create();
            await store.UpdateAsync([Put(Dirty("p1", 1)), Put(Dirty("p2", 2)), Put(Dirty("r", 3) with { Rejection = new BsyncRejection(1, "forbidden", null) })]);

            BsyncCheck.Equal(2, (await store.GetPendingAsync(int.MaxValue)).Count);
            BsyncCheck.Equal(1, (await store.GetPendingAsync(int.MaxValue, new HashSet<string>(StringComparer.Ordinal) { "p1" })).Count);
            BsyncCheck.Equal(1, (await store.GetRejectedAsync(int.MaxValue)).Count);
        }),

        new("Store I03: a batch and its cursor commit together; a throwing transform commits nothing", async create =>
        {
            var store = await create();
            await store.UpdateAsync([Put(Dirty("a", 1))], Cursor("cp-1"));

            await BsyncCheck.Throws<BsyncConformanceFault>(() => store.UpdateAsync(
                [
                    new("a", r => r! with { IsDirty = false }),
                    Put(Dirty("b", 2)),
                    new("c", _ => throw new BsyncConformanceFault("boom")),
                ],
                Cursor("cp-2")));

            BsyncCheck.True((await store.GetAsync("a"))!.IsDirty);
            BsyncCheck.Null(await store.GetAsync("b"));
            BsyncCheck.Equal(new BsyncCheckpoint("cp-1"), (await store.GetCursorAsync()).Checkpoint);
        }),

        new("Store I03: a null cursor leaves the stored cursor unchanged", async create =>
        {
            var store = await create();
            await store.UpdateAsync([], Cursor("cp-1"));
            await store.UpdateAsync([Put(Dirty("a", 1))]);
            BsyncCheck.Equal(new BsyncCheckpoint("cp-1"), (await store.GetCursorAsync()).Checkpoint);
        }),

        new("Store: a transform returning null reports no change and writes nothing", async create =>
        {
            var store = await create();
            await store.UpdateAsync([Put(Dirty("a", 1, "original"))]);

            var results = await store.UpdateAsync(
            [
                new("a", r =>
                {
                    r!.Current.Title = "mutated inside a no-op transform";
                    return null;
                }),
                new("absent", _ => null),
            ]);

            BsyncCheck.True(!results[0].Changed);
            BsyncCheck.Equal("original", results[0].Record!.Current.Title);
            BsyncCheck.True(!results[1].Changed);
            BsyncCheck.Null(results[1].Record);
            BsyncCheck.Equal("original", (await store.GetAsync("a"))!.Current.Title);
            BsyncCheck.Null(await store.GetAsync("absent"));
        }),

        new("Store: duplicate ids in one batch and mismatched result ids are refused without writing", async create =>
        {
            var store = await create();
            await BsyncCheck.Throws<ArgumentException>(() => store.UpdateAsync([Put(Dirty("a", 1)), Put(Dirty("a", 2))]));
            await BsyncCheck.Throws<InvalidOperationException>(() => store.UpdateAsync([Put(Dirty("b", 1)), new("c", _ => Dirty("other", 1))]));
            BsyncCheck.Null(await store.GetAsync("a"));
            BsyncCheck.Null(await store.GetAsync("b"));
        }),

        new("Store I15: a cancelled update commits nothing", async create =>
        {
            var store = await create();
            using var cts = new CancellationTokenSource();
            await cts.CancelAsync();
            await BsyncCheck.Throws<OperationCanceledException>(() => store.UpdateAsync([Put(Dirty("a", 1))], Cursor("x"), cts.Token));
            BsyncCheck.Null(await store.GetAsync("a"));
            BsyncCheck.True((await store.GetCursorAsync()).Checkpoint.IsStart);
        }),

        new("Store I02: stored state never aliases caller objects", async create =>
        {
            var store = await create();
            var record = Dirty("a", 1, "stored") with
            {
                Pending = new BsyncPendingOperation<BsyncConformanceDocument>("op", 1, null, new BsyncConformanceDocument { Id = "a", Title = "payload" }),
                Observed = new BsyncConformanceDocument { Id = "a", Title = "observed" },
            };
            var results = await store.UpdateAsync([Put(record)]);

            record.Current.Title = "changed input";
            record.Pending!.Payload.Title = "changed input";
            record.Observed!.Title = "changed input";
            results[0].Record!.Current.Title = "changed result";
            (await store.GetAsync("a"))!.Current.Title = "changed read";
            (await store.QueryAsync())[0].Title = "changed query";
            (await store.GetPendingAsync(1))[0].Current.Title = "changed pending";

            var final = (await store.GetAsync("a"))!;
            BsyncCheck.Equal("stored", final.Current.Title);
            BsyncCheck.Equal("payload", final.Pending!.Payload.Title);
            BsyncCheck.Equal("observed", final.Observed!.Title);
        }),

        new("Store I19: pending records are ordered by origin time then id, and honour limit and exclusions", async create =>
        {
            var store = await create();
            await store.UpdateAsync(
            [
                Put(Dirty("b", 2)),
                Put(Dirty("a", 2)),
                Put(Dirty("z", 1)),
                Put(Dirty("clean", 0) with { IsDirty = false }),
                Put(Dirty("rejected", 0) with { Rejection = new BsyncRejection(1, "forbidden", null) }),
                Put(Dirty("é", 2)),
            ]);

            BsyncCheck.Sequence(["z", "a", "b", "é"], (await store.GetPendingAsync(10)).Select(r => r.Current.Id));
            BsyncCheck.Sequence(["z", "a"], (await store.GetPendingAsync(2)).Select(r => r.Current.Id));
            BsyncCheck.Sequence(["b", "é"], (await store.GetPendingAsync(10, new HashSet<string>(StringComparer.Ordinal) { "z", "a" })).Select(r => r.Current.Id));
            BsyncCheck.Equal(5, await store.CountDirtyAsync());
            await BsyncCheck.Throws<ArgumentOutOfRangeException>(() => store.GetPendingAsync(0));
        }),

        new("Store I14: the replica cursor round-trips, including generation and resnapshot mode", async create =>
        {
            var store = await create();
            await store.UpdateAsync([], Cursor("cp", generation: 3, resnapshot: true));
            BsyncCheck.Equal(Cursor("cp", 3, true), await store.GetCursorAsync());

            await store.UpdateAsync([], new BsyncReplicaCursor(BsyncCheckpoint.Start, 4, false));
            BsyncCheck.Equal(new BsyncReplicaCursor(BsyncCheckpoint.Start, 4, false), await store.GetCursorAsync());
        }),

        new("Store I10 I14: stale records are the clean, visible records of older generations; missing ones are hidden", async create =>
        {
            var store = await create();
            await store.UpdateAsync(
            [
                Put(Dirty("b-old", 1) with { IsDirty = false, Generation = 0 }),
                Put(Dirty("a-old", 1) with { IsDirty = false, Generation = 0 }),
                Put(Dirty("current", 1) with { IsDirty = false, Generation = 1 }),
                Put(Dirty("dirty-old", 1) with { Generation = 0 }),
                Put(Dirty("missing-old", 1) with { IsDirty = false, Generation = 0, MissingAfterReset = true }),
            ]);

            BsyncCheck.Sequence(["a-old", "b-old"], (await store.GetStaleAsync(1, 10)).Select(r => r.Current.Id));
            BsyncCheck.Sequence(["a-old"], (await store.GetStaleAsync(1, 1)).Select(r => r.Current.Id));
            BsyncCheck.Equal(0, (await store.GetStaleAsync(0, 10)).Count);
            BsyncCheck.True(!(await store.QueryAsync(includeDeleted: true)).Any(n => n.Id == "missing-old"));
            BsyncCheck.True((await store.GetAsync("missing-old"))!.MissingAfterReset);
            await BsyncCheck.Throws<ArgumentOutOfRangeException>(() => store.GetStaleAsync(1, 0));
        }),

        new("Store P12: a stale page continues after an id, and live documents are counted without reading them", async create =>
        {
            var store = await create();
            await store.UpdateAsync(
            [
                Put(Dirty("a-old", 1) with { IsDirty = false, Generation = 0 }),
                Put(Dirty("b-current", 1) with { IsDirty = false, Generation = 1 }),
                Put(Dirty("c-old", 1) with { IsDirty = false, Generation = 0 }),
                Put(Dirty("d-old", 1) with { IsDirty = false, Generation = 0 }),
                Put(Dirty("e-dirty", 1) with { Generation = 0 }),
                Put(new BsyncRecord<BsyncConformanceDocument>(new BsyncConformanceDocument { Id = "f-deleted", Deleted = true, UpdatedAt = new BsyncHlcTimestamp(1, 0, "n") }, null, IsDirty: false) { Generation = 1 }),
                Put(Dirty("g-missing", 1) with { IsDirty = false, Generation = 0, MissingAfterReset = true }),
            ]);

            BsyncCheck.Sequence(["a-old", "c-old"], (await store.GetStaleAsync(1, 2, null)).Select(r => r.Current.Id));
            BsyncCheck.Sequence(["c-old", "d-old"], (await store.GetStaleAsync(1, 10, "a-old")).Select(r => r.Current.Id));
            BsyncCheck.Sequence(["d-old"], (await store.GetStaleAsync(1, 10, "c-old")).Select(r => r.Current.Id));
            BsyncCheck.Equal(0, (await store.GetStaleAsync(1, 10, "d-old")).Count);
            BsyncCheck.Equal(5, await store.CountLiveAsync()); // a, b, c, d and the dirty e; not the deleted or missing ones
        }),

        new("Store I10 I11 I14: purge removes only clean records of older generations without a kept conflict", async create =>
        {
            var store = await create();
            await store.UpdateAsync(
            [
                Put(Dirty("clean-old", 1) with { IsDirty = false, Generation = 0 }),
                Put(Dirty("dirty-old", 1) with { Generation = 0 }),
                Put(Dirty("clean-current", 1) with { IsDirty = false, Generation = 2 }),
                Put(Conflicted("conflict-old") with { Generation = 0 }),
            ]);

            var removed = await store.PurgeAsync(["clean-old", "dirty-old", "clean-current", "conflict-old", "absent"], 2);

            BsyncCheck.Equal(1, removed);
            BsyncCheck.Null(await store.GetAsync("clean-old"));
            BsyncCheck.True((await store.GetAsync("dirty-old"))!.IsDirty);
            BsyncCheck.Equal(2L, (await store.GetAsync("clean-current"))!.Generation);
            BsyncCheck.Equal("mine", (await store.GetAsync("conflict-old"))!.Conflict!.Local.Title);
        }),

        new("Store D4: tombstone purge removes only clean tombstones of the generation at or below the horizon", async create =>
        {
            var store = await create();
            BsyncRecord<BsyncConformanceDocument> Tombstone(string id, long? version, long generation = 1) =>
                new(new BsyncConformanceDocument { Id = id, Deleted = true, UpdatedAt = new BsyncHlcTimestamp(1, 0, "n") }, null, IsDirty: false) { BaseVersion = version, Generation = generation };

            await store.UpdateAsync(
            [
                Put(Tombstone("below", 5)),
                Put(Tombstone("at", 10)),
                Put(Tombstone("newer", 11)),
                Put(Tombstone("unconfirmed", null)),
                Put(Tombstone("other-generation", 5, generation: 0)),
                Put(Tombstone("dirty", 5) with { IsDirty = true, LocalRevision = 1 }),
                Put(Tombstone("pending", 5) with
                {
                    IsDirty = true,
                    LocalRevision = 1,
                    Pending = new BsyncPendingOperation<BsyncConformanceDocument>("op", 1, 5, new BsyncConformanceDocument { Id = "pending", Deleted = true }),
                }),
                Put(Conflicted("conflict") with { Current = new BsyncConformanceDocument { Id = "conflict", Deleted = true }, BaseVersion = 5, Generation = 1 }),
                Put(Dirty("live", 1) with { IsDirty = false, BaseVersion = 5, Generation = 1 }),
            ]);

            BsyncCheck.Equal(2, await store.PurgeTombstonesAsync(throughVersion: 10, generation: 1));

            BsyncCheck.Null(await store.GetAsync("below"));
            BsyncCheck.Null(await store.GetAsync("at"));
            foreach (var kept in new[] { "newer", "unconfirmed", "other-generation", "dirty", "pending", "conflict", "live" })
            {
                BsyncCheck.True(await store.GetAsync(kept) is not null);
            }

            BsyncCheck.Equal("conflict,dirty,live,newer,other-generation,pending,unconfirmed",
                string.Join(",", (await store.QueryAsync(includeDeleted: true)).Select(d => d.Id).Order(StringComparer.Ordinal)));
            BsyncCheck.Equal(0, await store.PurgeTombstonesAsync(throughVersion: 10, generation: 1));

            // A tombstone re-created since it was listed (by another tab or a pull) is live, and newer: kept.
            await store.UpdateAsync([Put(Dirty("newer", 2) with { IsDirty = false, BaseVersion = 12, Generation = 1 })]);
            BsyncCheck.Equal(0, await store.PurgeTombstonesAsync(throughVersion: 12, generation: 1));
            BsyncCheck.True(await store.GetAsync("newer") is { Current.Deleted: false });
        }),

        new("Store C5: issue counts are the kept conflicts and the dirty rejected records, of them the blocked group members", async create =>
        {
            var store = await create();
            BsyncCheck.Equal(BsyncIssueCounts.None, await store.CountIssuesAsync());

            await store.UpdateAsync(
            [
                Put(Conflicted("conflict")),
                Put(Conflicted("conflict-dirty") with { IsDirty = true }),
                Put(Dirty("rejected", 1) with { Rejection = new BsyncRejection(1, "forbidden", null) }),
                Put(Dirty("blocked-1", 1) with { Rejection = new BsyncRejection(1, BsyncPushErrorCodes.GroupFailed, null) }),
                Put(Dirty("blocked-2", 1) with { Rejection = new BsyncRejection(1, BsyncPushErrorCodes.GroupFailed, null) }),
                Put(Dirty("pending", 1)),
                Put(Dirty("clean", 1) with { IsDirty = false }),
            ]);

            var counts = await store.CountIssuesAsync();
            BsyncCheck.Equal(new BsyncIssueCounts(2, 3, 2), counts);
            BsyncCheck.Equal((await store.GetConflictsAsync(100)).Count, counts.Conflicts);
            BsyncCheck.Equal((await store.GetRejectedAsync(100)).Count, counts.Rejected);

            await store.UpdateAsync(
            [
                new("conflict", r => r! with { Conflict = null }),
                new("blocked-1", r => r! with { Rejection = null, LocalRevision = 2 }),
            ]);
            BsyncCheck.Equal(new BsyncIssueCounts(1, 2, 1), await store.CountIssuesAsync());
        }),

        new("Store I11: a kept conflict round-trips and is listed in id order until cleared", async create =>
        {
            var store = await create();
            await store.UpdateAsync([Put(Conflicted("b")), Put(Conflicted("a")), Put(Dirty("plain", 1) with { IsDirty = false })]);

            var read = (await store.GetAsync("b"))!.Conflict!;
            BsyncCheck.Equal(("theirs", "mine", "base"), (read.Server.Title, read.Local.Title, read.Base!.Title));
            BsyncCheck.Equal(9_007_199_254_740_993L, read.ServerVersion);
            BsyncCheck.Equal(new BsyncHlcTimestamp(8, 2, "s"), read.Server.UpdatedAt);
            BsyncCheck.True(read.Local.Deleted);
            BsyncCheck.Equal("a,b", string.Join(",", (await store.GetConflictsAsync(10)).Select(r => r.Current.Id)));
            BsyncCheck.Equal("a", string.Join(",", (await store.GetConflictsAsync(1)).Select(r => r.Current.Id)));

            await store.UpdateAsync([new("a", r => r! with { Conflict = null })]);
            BsyncCheck.Null((await store.GetAsync("a"))!.Conflict);
            BsyncCheck.Equal("b", string.Join(",", (await store.GetConflictsAsync(10)).Select(r => r.Current.Id)));

            var noBase = (await store.GetAsync("b"))! with { Conflict = read with { Base = null } };
            await store.UpdateAsync([Put(noBase)]);
            BsyncCheck.Null((await store.GetAsync("b"))!.Conflict!.Base);
            BsyncCheck.Equal(0, (await store.GetAsync("b"))!.Conflict!.Earlier.Count);
        }),

        new("Store I11: the undecided local changes of earlier conflicts round-trip in order with the kept conflict", async create =>
        {
            var store = await create();
            var conflicted = Conflicted("c");
            BsyncConformanceDocument Earlier(string title, long wall, bool deleted = false) => new() { Id = "c", Title = title, Deleted = deleted, UpdatedAt = new BsyncHlcTimestamp(wall, 0, "c") };
            await store.UpdateAsync([Put(conflicted with { Conflict = conflicted.Conflict! with { Earlier = [Earlier("first", 3), Earlier("second ✓", 4, deleted: true)] } })]);

            var read = (await store.GetAsync("c"))!.Conflict!;
            BsyncCheck.Equal("first,second ✓", string.Join(",", read.Earlier.Select(d => d.Title)));
            BsyncCheck.Equal(new BsyncHlcTimestamp(3, 0, "c"), read.Earlier[0].UpdatedAt);
            BsyncCheck.True(read.Earlier[1].Deleted);
            BsyncCheck.Equal("mine", read.Local.Title);
            BsyncCheck.Equal("c", string.Join(",", (await store.GetConflictsAsync(10)).Select(r => r.Current.Id)));

            await store.UpdateAsync([new("c", r => r! with { Conflict = r.Conflict! with { Earlier = [] } })]);
            BsyncCheck.Equal(0, (await store.GetAsync("c"))!.Conflict!.Earlier.Count);

            await store.UpdateAsync([new("c", r => r! with { Conflict = null })]);
            BsyncCheck.Null((await store.GetAsync("c"))!.Conflict);
        }),

        new("Store I19: a dependency group and a grouped pending operation round-trip", async create =>
        {
            var store = await create();
            var payload = new BsyncConformanceDocument { Id = "g1", Title = "p", UpdatedAt = new BsyncHlcTimestamp(2, 0, "n") };
            await store.UpdateAsync([Put(Dirty("g1", 2) with
            {
                Group = new BsyncGroup("grp-1", ["g1", "g2", "é"]),
                Pending = new BsyncPendingOperation<BsyncConformanceDocument>("op-g", 1, null, payload) { Group = "grp-1", GroupSize = 3 },
            }), Put(Dirty("plain", 3))]);

            var read = (await store.GetAsync("g1"))!;
            BsyncCheck.Equal("grp-1", read.Group!.Id);
            BsyncCheck.Equal("g1,g2,é", string.Join(",", read.Group.Members));
            BsyncCheck.Equal(("grp-1", 3), (read.Pending!.Group, read.Pending.GroupSize));
            var plain = (await store.GetAsync("plain"))!;
            BsyncCheck.Null(plain.Group);

            await store.UpdateAsync([new("g1", r => r! with { Group = null, Pending = null })]);
            BsyncCheck.Null((await store.GetAsync("g1"))!.Group);
        }),

        new("Store I19: rejected records are listed in id order, bounded, until a new edit clears the rejection", async create =>
        {
            var store = await create();
            await store.UpdateAsync(
            [
                Put(Dirty("b", 1) with { Rejection = new BsyncRejection(1, "forbidden", null) }),
                Put(Dirty("a", 2) with { Rejection = new BsyncRejection(1, "invalid", "bad") }),
                Put(Dirty("pending", 3)),
                Put(Dirty("clean", 4) with { IsDirty = false }),
            ]);

            BsyncCheck.Equal("a,b", string.Join(",", (await store.GetRejectedAsync(10)).Select(r => r.Current.Id)));
            BsyncCheck.Equal("a", string.Join(",", (await store.GetRejectedAsync(1)).Select(r => r.Current.Id)));
            BsyncCheck.Equal("bad", (await store.GetRejectedAsync(1))[0].Rejection!.Message);

            await store.UpdateAsync([new("a", r => r! with { Rejection = null, LocalRevision = 2 })]);
            BsyncCheck.Equal("b", string.Join(",", (await store.GetRejectedAsync(10)).Select(r => r.Current.Id)));
        }),

        new("Store I14: the cursor's purge flag round-trips", async create =>
        {
            var store = await create();
            await store.UpdateAsync([], new BsyncReplicaCursor(BsyncCheckpoint.Start, 2, Resnapshot: true, PurgeMissing: true));
            BsyncCheck.Equal(new BsyncReplicaCursor(BsyncCheckpoint.Start, 2, true, true), await store.GetCursorAsync());
            await store.UpdateAsync([], new BsyncReplicaCursor(new BsyncCheckpoint("cp"), 2, Resnapshot: false, PurgeMissing: false));
            BsyncCheck.Equal(new BsyncReplicaCursor(new BsyncCheckpoint("cp"), 2, false, false), await store.GetCursorAsync());
        }),

        new("Store I08 T59: paged queries walk the visible documents in ordinal id order, bounded and resumable", async create =>
        {
            var store = await create();
            var ids = new[] { "b", "a", "\u00e9", "Z", "\ud83d\ude00", "\uffff", "a0", "tomb", "hidden" };
            await store.UpdateAsync(ids.Select(id => Put(id switch
            {
                "tomb" => Dirty(id, 1) with { Current = new BsyncConformanceDocument { Id = id, Deleted = true, UpdatedAt = new BsyncHlcTimestamp(1, 0, "n") } },
                "hidden" => Dirty(id, 1) with { IsDirty = false, MissingAfterReset = true },
                _ => Dirty(id, 1),
            })).ToList());

            var walked = new List<string>();
            string? after = null;
            while (true)
            {
                var page = await store.QueryPageAsync(after, 2);
                BsyncCheck.True(page.Count <= 2);
                if (page.Count == 0)
                {
                    break;
                }

                walked.AddRange(page.Select(d => d.Id));
                after = page[^1].Id;
            }

            var expected = ids.Where(id => id is not "tomb" and not "hidden").Order(StringComparer.Ordinal).ToList();
            BsyncCheck.Equal(string.Join("|", expected), string.Join("|", walked));
            BsyncCheck.Equal("tomb", string.Join("|", (await store.QueryPageAsync("b", 10, includeDeleted: true)).Select(d => d.Id).Where(id => id == "tomb")));
            BsyncCheck.Equal(0, (await store.QueryPageAsync("\uffff", 10)).Count);

            // The id a caller resumes after may have been purged since, and sort after every id left.
            BsyncCheck.Equal(0, (await store.QueryPageAsync("\uffff\uffff", 10)).Count);
        }),

        new("Store: queries hide tombstones unless asked", async create =>
        {
            var store = await create();
            var tombstone = Dirty("gone", 1);
            tombstone.Current.Deleted = true;
            await store.UpdateAsync([Put(Dirty("live", 1)), Put(tombstone)]);

            BsyncCheck.Sequence(["live"], (await store.QueryAsync()).Select(n => n.Id));
            BsyncCheck.Equal(2, (await store.QueryAsync(includeDeleted: true)).Count);
        }),

        new("Store I12: the clock high-water mark covers committed current and pending timestamps and never decreases", async create =>
        {
            var store = await create();
            await store.UpdateAsync([Put(Dirty("a", 5))]);
            await store.UpdateAsync([Put(Dirty("b", 3) with { Pending = new BsyncPendingOperation<BsyncConformanceDocument>("op", 1, null, new BsyncConformanceDocument { Id = "b", UpdatedAt = new BsyncHlcTimestamp(9, 0, "n") }) })]);
            BsyncCheck.Equal(new BsyncHlcTimestamp(9, 0, "n"), await store.GetClockHighWaterAsync());

            await store.UpdateAsync([Put(Dirty("b", 1))]);
            await BsyncCheck.Throws<BsyncConformanceFault>(() => store.UpdateAsync([Put(Dirty("c", 50)), new("d", _ => throw new BsyncConformanceFault("x"))]));
            BsyncCheck.Equal(new BsyncHlcTimestamp(9, 0, "n"), await store.GetClockHighWaterAsync());
        }),

        new("Store ADR-017 I12: the clock high-water mark can be lowered explicitly and stays lowered across reads (or the store says it cannot)", async create =>
        {
            var store = await create();
            await store.UpdateAsync([Put(Dirty("a", 90_000))]);
            try
            {
                await store.ResetClockHighWaterAsync(new BsyncHlcTimestamp(40, 0, "n"));
            }
            catch (NotSupportedException)
            {
                return;
            }

            BsyncCheck.Equal(new BsyncHlcTimestamp(40, 0, "n"), await store.GetClockHighWaterAsync());
            await store.UpdateAsync([Put(Dirty("b", 50))]);
            BsyncCheck.Equal(new BsyncHlcTimestamp(50, 0, "n"), await store.GetClockHighWaterAsync()); // rises again from the new mark
        }),

        new("Store T59: non-ASCII and maximum-length ids are stored and compared ordinally", async create =>
        {
            var store = await create();

            // U+E000 sorts after the surrogate pair of U+1F600 in UTF-16 but before it in UTF-8.
            var ids = new[] { "ノート", "😀", "", "A", "a", new string('x', BsyncIds.MaxLength) };
            await store.UpdateAsync(ids.Select(id => Put(Dirty(id, 1))).ToList());

            foreach (var id in ids)
            {
                BsyncCheck.Equal(id, (await store.GetAsync(id))!.Current.Id);
            }

            BsyncCheck.Sequence(ids.Order(StringComparer.Ordinal), (await store.GetPendingAsync(10)).Select(r => r.Current.Id));
        }),

        new("Store I02: concurrent transforms on one record are serialized (no lost increments)", async create =>
        {
            var store = await create();
            await store.UpdateAsync([Put(Dirty("counter", 1) with { LocalRevision = 0 })]);

            await Task.WhenAll(Enumerable.Range(0, 30).Select(_ => Task.Run(() =>
                store.UpdateAsync([new("counter", r => r! with { LocalRevision = r.LocalRevision + 1 })]))));

            BsyncCheck.Equal(30L, (await store.GetAsync("counter"))!.LocalRevision);
        }),
    ];
}
