using System.Globalization;
using System.Runtime.CompilerServices;
using Bit.BlazeDb;

namespace Bit.Bsync;

/// <summary>
/// Bsync's three tables in one BlazeDb database, and the turn Bsync's operations take on it: BlazeDb's reads take no lock
/// and must not overlap a write on another thread, so every store on a database goes through one gate.
/// </summary>
internal sealed class BsyncBlazeDbTables
{
    /// <summary>The layout this implementation writes and understands, kept as <c>schema</c> in the empty collection.</summary>
    public const int SchemaVersion = 1;

    private const char Separator = '\u001f';

    private static readonly ConditionalWeakTable<BlazeDbDatabase, BsyncBlazeDbTables> Opened = [];

    private BsyncBlazeDbTables(BlazeDbDatabase database)
    {
        Database = database;
        Records = database.GetTable(BsyncBlazeDbRecordRow.Table);
        Index = database.GetTable(BsyncBlazeDbIndexRow.Table);
        Meta = database.GetTable(BsyncBlazeDbMetaRow.Table);
        Gate = BsyncBlazeDbGate.Of(database);
    }

    public BlazeDbDatabase Database { get; }

    public BlazeDbTable<string, BsyncBlazeDbRecordRow> Records { get; }

    public BlazeDbTable<string, BsyncBlazeDbIndexRow> Index { get; }

    public BlazeDbTable<string, BsyncBlazeDbMetaRow> Meta { get; }

    /// <summary>Serializes Bsync's operations on the database (reads included), with its orchestration store's.</summary>
    public SemaphoreSlim Gate { get; }

    /// <summary>The tables of <paramref name="database"/>, which must have been opened with them.</summary>
    public static BsyncBlazeDbTables Of(BlazeDbDatabase database)
    {
        ArgumentNullException.ThrowIfNull(database);
        try
        {
            return Opened.GetValue(database, static db => new BsyncBlazeDbTables(db));
        }
        catch (BlazeDbException error)
        {
            throw new InvalidOperationException(
                "The BlazeDb database has no Bsync tables. Register them where the database is opened: " +
                "new BlazeDbDatabaseOptions { ... }.AddBsyncReplicaTables().", error);
        }
    }

    public static string RecordKey(string collection, string id) => collection + Separator + id;

    public static string IndexKey(string collection, string index, string id) => collection + Separator + index + Separator + id;

    public static string MetaKey(string collection, string name) => collection + Separator + name;

    /// <summary>The first (collection, id) after every id of <paramref name="collection"/>: no collection name holds U+0000.</summary>
    public static (string, string) AfterCollection(string collection) => (collection + '\0', "");

    public string? GetMeta(string collection, string name) => Meta.Get(MetaKey(collection, name))?.Value;

    public long GetMetaInt64(string collection, string name) =>
        GetMeta(collection, name) is { } value ? long.Parse(value, CultureInfo.InvariantCulture) : 0;

    /// <summary>Throws when a newer Bsync wrote the database; records the layout in a database that has none yet.</summary>
    public void EnsureSchema(BsyncBlazeDbUndo undo)
    {
        if (GetMeta("", "schema") is { } stored)
        {
            if (!int.TryParse(stored, NumberStyles.None, CultureInfo.InvariantCulture, out var version) || version > SchemaVersion)
            {
                throw new BsyncLocalStoreUnavailableException(
                    "outdated",
                    $"The BlazeDb replica was written by a newer Bsync (layout '{stored}'; this version reads {SchemaVersion}). Update the app; the database was not changed.");
            }

            return;
        }

        undo.SetMeta(this, "", "schema", SchemaVersion.ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>Removes every row of <paramref name="collection"/>: records, index entries, cursor and identity.</summary>
    public void DeleteCollection(string collection)
    {
        var records = Records.Range(BsyncBlazeDbRecordRow.Indexes.ById, BlazeDbBound<(string, string)>.At((collection, "")), BlazeDbBound<(string, string)>.Exclusive(AfterCollection(collection)))
            .Select(r => r.Key)
            .ToList();
        Records.DeleteMany(records);
        Index.DeleteMany(Index.Lookup(BsyncBlazeDbIndexRow.Indexes.Collection, collection).Select(r => r.Key).ToList());
        Meta.DeleteMany(Meta.Lookup(BsyncBlazeDbMetaRow.Indexes.Collection, collection).Select(r => r.Key).ToList());
    }

    /// <summary>The collections with a replica here: each has its identity among the meta rows from its first opening on.</summary>
    public IEnumerable<string> Collections() =>
        Meta.Scan().Select(r => r.Collection).Where(collection => collection.Length > 0).Distinct(StringComparer.Ordinal);

    /// <summary>Whether any collection still has rows (the empty collection's schema row does not count).</summary>
    public bool HoldsReplicas() =>
        Records.Count > 0 || Index.Count > 0 || Meta.Scan().Any(r => r.Collection.Length > 0);
}
