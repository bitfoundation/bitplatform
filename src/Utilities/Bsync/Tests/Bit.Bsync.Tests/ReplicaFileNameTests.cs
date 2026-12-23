using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

/// <summary>D2 O19: the file and database names of the SQLite and BlazeDb replicas stay distinct on every file system.</summary>
[TestClass]
public sealed class ReplicaFileNameTests
{
    private static readonly string[] Accounts =
    [
        "alice", "Alice", "ALICE", "bob.", "bob", "a-b", "a_b", "x", "h0123456789abcdef0123456789abcdef", "H0123456789ABCDEF0123456789ABCDEF",
        "tenant/user", "ünï", "..", "-", "_",
    ];

    // What a case-insensitive file system (Windows, macOS) that drops trailing dots (Windows) sees as one name.
    private static string AsWindowsSeesIt(string name) => name.TrimEnd('.').ToUpperInvariant();

    [TestMethod(DisplayName = "D2: two accounts or collections never share a SQLite file, even where the file system ignores case")]
    public void SqliteFilesAreDistinct()
    {
        var names = Accounts.SelectMany(account => Accounts.Select(collection => BitBsyncStorageSqlite.FileName(account, collection))).ToArray();

        Assert.HasCount(Accounts.Length * Accounts.Length, names.Select(AsWindowsSeesIt).Distinct(StringComparer.Ordinal));
        Assert.AreEqual("bsync-alice-notes.db", BitBsyncStorageSqlite.FileName("alice", "notes")); // plain names are kept
    }

    [TestMethod(DisplayName = "O19: two accounts never share a BlazeDb database, even in a folder where the file system ignores case")]
    public void BlazeDbDatabasesAreDistinct()
    {
        var names = Accounts.Select(BitBsyncStorageBlazeDb.DatabaseName).ToArray();

        Assert.HasCount(Accounts.Length, names.Select(AsWindowsSeesIt).Distinct(StringComparer.Ordinal));
        Assert.AreEqual("bsync-blazedb-alice", BitBsyncStorageBlazeDb.DatabaseName("alice")); // plain names are kept
    }
}
