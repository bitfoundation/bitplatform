using System.Text.Json;
using Bit.Bsync.Tests.TestSupport;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

/// <summary>ADR-006, I11: field-level three-way merge semantics and the merging conflict handler.</summary>
[TestClass]
public sealed class ThreeWayMergeTests
{
    private static Card Base() => new()
    {
        Title = "base",
        Tags = ["a", "b"],
        Address = new Address { Street = "1 Main", City = "Oslo" },
        Due = "2026-10-01",
        UpdatedAt = new BsyncHlcTimestamp(1, 0, "b"),
    };

    private static Card Edit(Action<Card> change, long wall)
    {
        var card = Base();
        change(card);
        card.UpdatedAt = new BsyncHlcTimestamp(wall, 0, "e");
        return card;
    }

    private static BsyncThreeWayMergeResult<Card> Merge(Card local, Card server) =>
        BsyncThreeWayMerge.Merge(Base(), local, server, CardJsonContext.Default.Card);

    [TestMethod(DisplayName = "I11: edits to different fields and nested members combine; timestamps never conflict")]
    public void DisjointEditsCombine()
    {
        var result = Merge(
            Edit(c => { c.Title = "local title"; c.Address.Street = "2 Side"; }, 5),
            Edit(c => { c.Tags = ["a", "b", "c"]; c.Address.City = "Bergen"; }, 7));

        Assert.IsTrue(result.IsClean);
        Assert.IsFalse(result.SameAsServer);
        Assert.AreEqual("local title", result.Merged.Title);
        Assert.AreSequenceEqual(["a", "b", "c"], result.Merged.Tags);
        Assert.AreEqual(("2 Side", "Bergen"), (result.Merged.Address.Street, result.Merged.Address.City));
        Assert.AreEqual(new BsyncHlcTimestamp(7, 0, "e"), result.Merged.UpdatedAt);
    }

    [TestMethod(DisplayName = "I11: the same field changed differently is a conflict that keeps the server value")]
    public void SameFieldConflicts()
    {
        var result = Merge(Edit(c => { c.Title = "mine"; c.Address.City = "Oslo 2"; }, 5), Edit(c => { c.Title = "theirs"; c.Address.City = "Oslo 3"; }, 7));

        Assert.AreSequenceEqual(["/Title", "/Address/City"], result.Conflicts);
        Assert.AreEqual(("theirs", "Oslo 3"), (result.Merged.Title, result.Merged.Address.City));
    }

    [TestMethod(DisplayName = "I11: identical changes on both sides agree; changes already on the server add nothing")]
    public void IdenticalChanges()
    {
        var result = Merge(Edit(c => c.Title = "same", 5), Edit(c => { c.Title = "same"; c.Tags = ["z"]; }, 7));

        Assert.IsTrue(result.IsClean);
        Assert.IsTrue(result.SameAsServer);
    }

    [TestMethod(DisplayName = "I11: arrays are atomic: different edits of one array conflict")]
    public void ArraysAreAtomic()
    {
        var result = Merge(Edit(c => c.Tags = ["a", "b", "local"], 5), Edit(c => c.Tags = ["server", "a", "b"], 7));

        Assert.AreSequenceEqual(["/Tags"], result.Conflicts);
        Assert.AreSequenceEqual(["server", "a", "b"], result.Merged.Tags);
    }

    [TestMethod(DisplayName = "I11: removing a member is a change distinct from null; removal against an edit conflicts")]
    public void AbsentIsAChange()
    {
        var removed = Merge(Edit(c => c.Due = null, 5), Edit(c => c.Title = "theirs", 7));
        Assert.IsTrue(removed.IsClean);
        Assert.IsNull(removed.Merged.Due);
        Assert.AreEqual("theirs", removed.Merged.Title);

        var conflicting = Merge(Edit(c => c.Due = null, 5), Edit(c => c.Due = "2026-12-24", 7));
        Assert.AreSequenceEqual(["/Due"], conflicting.Conflicts);
        Assert.AreEqual("2026-12-24", conflicting.Merged.Due);
    }

    [TestMethod(DisplayName = "I11 I17: fields unknown to this version merge like known ones")]
    public void UnknownFieldsMerge()
    {
        static Card WithUnknown(string json) => JsonSerializer.Deserialize("""{"Id":"c1","Title":"base","Address":{},""" + json + "}", CardJsonContext.Default.Card)!;
        var result = BsyncThreeWayMerge.Merge(
            WithUnknown("""  "priority":1,"owner":"ann"  """),
            WithUnknown("""  "priority":2,"owner":"ann"  """),
            WithUnknown("""  "priority":1,"owner":"bob","added":true  """),
            CardJsonContext.Default.Card);

        Assert.IsTrue(result.IsClean);
        var unknown = result.Merged.Unknown!;
        Assert.AreEqual((2, "bob", true), (unknown["priority"].GetInt32(), unknown["owner"].GetString(), unknown["added"].GetBoolean()));
    }

    [TestMethod(DisplayName = "I10 I11: delete versus update conflicts; delete versus nothing, and delete versus delete, are clean")]
    public void Deletes()
    {
        var deleteVersusUpdate = Merge(Edit(c => c.Deleted = true, 5), Edit(c => c.Title = "theirs", 7));
        Assert.AreSequenceEqual([BsyncThreeWayMerge.DeletionConflict], deleteVersusUpdate.Conflicts);
        Assert.IsFalse(deleteVersusUpdate.Merged.Deleted);

        var updateVersusDelete = Merge(Edit(c => c.Title = "mine", 5), Edit(c => c.Deleted = true, 7));
        Assert.AreSequenceEqual([BsyncThreeWayMerge.DeletionConflict], updateVersusDelete.Conflicts);
        Assert.IsTrue(updateVersusDelete.Merged.Deleted);

        var deleteVersusMetadataOnly = Merge(Edit(c => c.Deleted = true, 5), Edit(_ => { }, 7));
        Assert.IsTrue(deleteVersusMetadataOnly.IsClean);
        Assert.IsTrue(deleteVersusMetadataOnly.Merged.Deleted);
        Assert.IsFalse(deleteVersusMetadataOnly.SameAsServer);

        var both = Merge(Edit(c => { c.Deleted = true; c.Title = "x"; }, 5), Edit(c => { c.Deleted = true; c.Title = "y"; }, 7));
        Assert.IsTrue(both.IsClean);
        Assert.IsTrue(both.SameAsServer);
    }

    private static readonly BsyncThreeWayMergeOptions Semantic = new()
    {
        Sets = new HashSet<string>(StringComparer.Ordinal) { "/Tags" },
        Counters = new HashSet<string>(StringComparer.Ordinal) { "/Views" },
    };

    [TestMethod(DisplayName = "I11: a member declared a set combines additions and removals from both sides")]
    public void SetsMerge()
    {
        var result = BsyncThreeWayMerge.Merge(Base(), Edit(c => c.Tags = ["a", "b", "c"], 5), Edit(c => c.Tags = ["b", "d"], 7), CardJsonContext.Default.Card, Semantic);

        Assert.IsTrue(result.IsClean);
        Assert.AreSequenceEqual(["b", "d", "c"], result.Merged.Tags);
        Assert.AreSequenceEqual(["/Tags"], BsyncThreeWayMerge.Merge(Base(), Edit(c => c.Tags = ["a", "b", "c"], 5), Edit(c => c.Tags = ["b", "d"], 7), CardJsonContext.Default.Card).Conflicts);
    }

    [TestMethod(DisplayName = "I11: a member declared a counter adds both sides' increments")]
    public void CountersMerge()
    {
        var result = BsyncThreeWayMerge.Merge(Edit(c => c.Views = 10, 1), Edit(c => c.Views = 12, 5), Edit(c => c.Views = 15, 7), CardJsonContext.Default.Card, Semantic);

        Assert.IsTrue(result.IsClean);
        Assert.AreEqual(17, result.Merged.Views);
        var handler = new BsyncThreeWayMergeConflictHandler<Card>(CardJsonContext.Default.Card, options: Semantic);
        var resolution = handler.Resolve(new BsyncConflictContext<Card>(Edit(c => c.Views = 15, 7), Edit(c => c.Views = 10, 1), Edit(c => c.Views = 12, 5)));
        Assert.AreEqual((BsyncConflictOutcome.UseResolved, 17), (resolution.Outcome, resolution.Resolved!.Views));
    }

    [TestMethod(DisplayName = "I11: equal increments on both sides still add up, also when nothing else differs")]
    public void EqualCounterIncrementsAddUp()
    {
        var result = BsyncThreeWayMerge.Merge(Edit(c => c.Views = 10, 1), Edit(c => c.Views = 11, 5), Edit(c => c.Views = 11, 7), CardJsonContext.Default.Card, Semantic);

        Assert.IsTrue(result.IsClean);
        Assert.AreEqual(12, result.Merged.Views);
        Assert.IsFalse(result.SameAsServer);
        var handler = new BsyncThreeWayMergeConflictHandler<Card>(CardJsonContext.Default.Card, options: Semantic);
        var resolution = handler.Resolve(new BsyncConflictContext<Card>(Edit(c => c.Views = 11, 7), Edit(c => c.Views = 10, 1), Edit(c => c.Views = 11, 5)));
        Assert.AreEqual((BsyncConflictOutcome.UseResolved, 12), (resolution.Outcome, resolution.Resolved!.Views));

        // Equal edits of other members still agree, beside the counter and without one.
        var titled = BsyncThreeWayMerge.Merge(Edit(c => c.Views = 10, 1), Edit(c => { c.Views = 11; c.Title = "same"; }, 5), Edit(c => { c.Views = 11; c.Title = "same"; }, 7), CardJsonContext.Default.Card, Semantic);
        Assert.AreEqual((true, 12, "same"), (titled.IsClean, titled.Merged.Views, titled.Merged.Title));
        Assert.AreEqual(11, BsyncThreeWayMerge.Merge(Edit(c => c.Views = 10, 1), Edit(c => c.Views = 11, 5), Edit(c => c.Views = 11, 7), CardJsonContext.Default.Card).Merged.Views);
    }

    [TestMethod(DisplayName = "I02: merging never modifies its inputs")]
    public void InputsUntouched()
    {
        var local = Edit(c => c.Title = "mine", 5);
        var server = Edit(c => c.Address.City = "Bergen", 7);

        var result = Merge(local, server);

        Assert.AreEqual(("mine", "Oslo", new BsyncHlcTimestamp(5, 0, "e")), (local.Title, local.Address.City, local.UpdatedAt));
        Assert.AreEqual(("base", "Bergen"), (server.Title, server.Address.City));
        Assert.AreNotSame(server.Address, result.Merged.Address);
    }

    [TestMethod(DisplayName = "I11: the merging handler pushes combined edits; a field conflict is kept for the user")]
    public async Task HandlerThroughEngine()
    {
        var server = InMemorySyncServerRef.Create();
        var merge = new BsyncThreeWayMergeConflictHandler<Note>(NoteJsonContext.Default.Note);
        var other = new TestReplica(server, "other");
        var client = new TestReplica(server, "client", merge);
        await other.Engine.WriteAsync(new Note { Id = "n1", Title = "title", Body = "body" });
        await other.Engine.SyncAsync();
        await client.Engine.SyncAsync();

        await other.Engine.WriteAsync(new Note { Id = "n1", Title = "their title", Body = "body" });
        await other.Engine.SyncAsync();
        await client.Engine.WriteAsync(new Note { Id = "n1", Title = "title", Body = "my body" });
        var merged = await client.Engine.SyncAsync();

        Assert.AreEqual(1, merged.Conflicts);
        Assert.IsTrue(merged.IsComplete);
        Assert.AreEqual(("their title", "my body"), (server.Get("n1").Title, server.Get("n1").Body));
        Assert.IsNull((await client.RecordAsync("n1")).Conflict);

        await other.Engine.SyncAsync();
        await other.Engine.WriteAsync(new Note { Id = "n1", Title = "theirs again", Body = "my body" });
        await other.Engine.SyncAsync();
        await client.Engine.WriteAsync(new Note { Id = "n1", Title = "mine", Body = "my body" });
        await client.Engine.SyncAsync();

        Assert.AreEqual("theirs again", server.Get("n1").Title);
        Assert.AreEqual("mine", (await client.RecordAsync("n1")).Conflict!.Local.Title);
    }

    [TestMethod(DisplayName = "I11: without a common ancestor the merging handler defers to its fallback")]
    public void NoAncestorFallsBack()
    {
        var handler = new BsyncThreeWayMergeConflictHandler<Note>(NoteJsonContext.Default.Note, new BsyncServerWinsConflictHandler<Note>());
        var resolution = handler.Resolve(new BsyncConflictContext<Note>(new Note { Id = "n" }, null, new Note { Id = "n", Title = "offline create" }));

        Assert.AreEqual(BsyncConflictOutcome.UseMaster, resolution.Outcome);
        Assert.AreEqual(BsyncConflictOutcome.Defer, new BsyncThreeWayMergeConflictHandler<Note>(NoteJsonContext.Default.Note)
            .Resolve(new BsyncConflictContext<Note>(new Note { Id = "n" }, null, new Note { Id = "n" })).Outcome);
    }
}
