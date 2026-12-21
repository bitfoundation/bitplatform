using System.Text.Json.Nodes;
using Bit.BlazeDb;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.BlazeDbStore;

/// <summary>
/// O19 E1: the writer tab applies a follower's change set by comparing rows by what it reads from them, so tabs running
/// two versions of the app (a row type with one field more or less) still share the database, and a field the writer
/// cannot keep is refused as incompatible instead of being dropped.
/// </summary>
[TestClass]
public sealed class BlazeDbChangeSetTests
{
    private const string Key = "notes\u001fn1";

    private static async Task<(BlazeDbDatabase Database, BsyncBlazeDbTables Tables)> OpenAsync(string? conflictEarlier = null)
    {
        var database = await BlazeDbDatabase.OpenAsync(new BlazeDbDatabaseOptions { Storage = new BlazeDbInMemoryStorage(), FlushInterval = TimeSpan.FromHours(1) }.AddBsyncReplicaTables());
        var tables = BsyncBlazeDbTables.Of(database);
        database.RunInTransaction(() => tables.Records.Upsert(Row("before", conflictEarlier)));
        return (database, tables);
    }

    private static BsyncBlazeDbRecordRow Row(string current, string? conflictEarlier = null) => new()
    {
        Key = Key,
        Collection = "notes",
        Id = "n1",
        Current = current,
        UpdatedAt = "0001",
        IsDirty = true,
        LocalRevision = 1,
        ConflictEarlier = conflictEarlier,
    };

    // The row as another version of the app writes it: without a field, or with one more.
    private static string Other(BsyncBlazeDbRecordRow row, Action<JsonObject> change)
    {
        var json = JsonNode.Parse(BsyncBlazeDbChangeSet.Json(row)!)!.AsObject();
        change(json);
        return json.ToJsonString();
    }

    private static bool Apply(BlazeDbDatabase database, BsyncBlazeDbTables tables, string? before, string? after)
    {
        var applied = false;
        database.RunInTransaction(() => applied = new BsyncBlazeDbChangeSet([new(BsyncBlazeDbChangeSet.Records, Key, before, after)]).TryApply(tables, new BsyncBlazeDbUndo()));
        return applied;
    }

    [TestMethod(DisplayName = "O19 E1: a follower of an older version (a nullable field missing from its rows) writes through a newer writer")]
    public async Task OlderFollowerMissingNullableField()
    {
        var (database, tables) = await OpenAsync();
        await using var _ = database;

        var applied = Apply(database, tables,
            Other(Row("before"), json => json.Remove(nameof(BsyncBlazeDbRecordRow.ConflictEarlier))),
            Other(Row("after"), json => json.Remove(nameof(BsyncBlazeDbRecordRow.ConflictEarlier))));

        Assert.IsTrue(applied);
        Assert.AreEqual("after", tables.Records.Get(Key)!.Current);
    }

    [TestMethod(DisplayName = "O19 E1: a follower of a newer version (a nullable field more, null) writes through an older writer")]
    public async Task NewerFollowerExtraNullField()
    {
        var (database, tables) = await OpenAsync();
        await using var _ = database;

        var applied = Apply(database, tables,
            Other(Row("before"), json => json["FutureField"] = null),
            Other(Row("after"), json => json["FutureField"] = null));

        Assert.IsTrue(applied);
        Assert.AreEqual("after", tables.Records.Get(Key)!.Current);
    }

    [TestMethod(DisplayName = "O19 E1: a field the writer cannot keep, or one the follower cannot read, is refused as incompatible and changes nothing")]
    public async Task IncompatibleFieldsAreRefused()
    {
        var (database, tables) = await OpenAsync();
        await using (database)
        {
            Assert.ThrowsExactly<InvalidDataException>(() => Apply(database, tables,
                Other(Row("before"), json => json["FutureField"] = null),
                Other(Row("after"), json => json["FutureField"] = "value")));
            Assert.AreEqual("before", tables.Records.Get(Key)!.Current);
        }

        // The writer's row holds a value in a field the follower's version does not have: the follower can never read it.
        var (held, heldTables) = await OpenAsync(conflictEarlier: "[]");
        await using (held)
        {
            Assert.ThrowsExactly<InvalidDataException>(() => Apply(held, heldTables,
                Other(Row("before"), json => json.Remove(nameof(BsyncBlazeDbRecordRow.ConflictEarlier))),
                Other(Row("after"), json => json.Remove(nameof(BsyncBlazeDbRecordRow.ConflictEarlier)))));
            Assert.AreEqual("before", heldTables.Records.Get(Key)!.Current);
        }
    }

    [TestMethod(DisplayName = "O19 E1 I03: a row another write changed is still refused across versions; the follower runs again")]
    public async Task ChangedRowIsRefused()
    {
        var (database, tables) = await OpenAsync();
        await using var _ = database;

        var applied = Apply(database, tables,
            Other(Row("stale"), json => json.Remove(nameof(BsyncBlazeDbRecordRow.ConflictEarlier))),
            Other(Row("after"), json => json.Remove(nameof(BsyncBlazeDbRecordRow.ConflictEarlier))));

        Assert.IsFalse(applied);
        Assert.AreEqual("before", tables.Records.Get(Key)!.Current);
    }
}
