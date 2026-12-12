using System.Collections;
using System.Reflection;
using Microsoft.Data.Sqlite;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.SqliteEncrypted;

/// <summary>
/// Plan item A10: once a replica is released or deleted (for example at sign-out), no process-wide structure of Bsync or
/// of Microsoft.Data.Sqlite still holds its SQLCipher key.
/// </summary>
[TestClass]
public sealed class KeyRetentionTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("bsync-keys-").FullName;

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(_directory, recursive: true);
    }

    /// <summary>Every string reachable (a few levels deep) from the static fields of <paramref name="types"/>.</summary>
    internal static readonly List<string> Roots = [];

    private static List<string> ReachableStrings(IEnumerable<Type> types)
    {
        Roots.Clear();
        var found = new List<string>();
        var seen = new HashSet<object>(ReferenceEqualityComparer.Instance);
        void Walk(object? value, int depth)
        {
            if (value is null || depth > 6 || value is Type || value is Delegate || value is Assembly)
            {
                return;
            }

            if (value is string text)
            {
                found.Add(text);
                return;
            }

            var type = value.GetType();
            if (type.IsPrimitive || type.IsEnum || !seen.Add(value))
            {
                return;
            }

            if (value is IEnumerable sequence)
            {
                foreach (var item in sequence)
                {
                    Walk(item, depth + 1);
                }
            }

            for (var current = type; current is not null && current != typeof(object); current = current.BaseType)
            {
                foreach (var field in current.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    if (!field.FieldType.IsPointer)
                    {
                        Walk(field.GetValue(value), depth + 1);
                    }
                }
            }
        }

        foreach (var type in types)
        {
            foreach (var field in type.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
            {
                if (!type.ContainsGenericParameters && !field.FieldType.IsPointer)
                {
                    var before = found.Count;
                    Walk(field.GetValue(null), 0);
                    for (var i = before; i < found.Count; i++)
                    {
                        Roots.Add($"{type.FullName}.{field.Name}");
                    }
                }
            }
        }

        return found;
    }

    private static List<string> ProcessWideStrings() =>
        ReachableStrings(typeof(BsyncSqliteStorePool).Assembly.GetTypes().Concat(typeof(SqliteConnection).Assembly.GetTypes()));

    [TestMethod(DisplayName = "A10: deleting an encrypted replica leaves its key in no process-wide pool or cache")]
    public async Task DeleteForgetsKey()
    {
        var key = BsyncSqliteEncryption.NewKey();
        var hex = Convert.ToHexString(key);
        var path = Path.Combine(_directory, "replica.db");
        var store = await BsyncSqliteLocalStore<BsyncConformanceDocument>.OpenAsync(
            new BsyncSqliteLocalStoreOptions { DataSource = path, Collection = "conformance", EncryptionKey = key },
            BsyncConformanceJsonContext.Default.BsyncConformanceDocument, []);
        await store.UpdateAsync([new("d", _ => new BsyncRecord<BsyncConformanceDocument>(new BsyncConformanceDocument { Id = "d", UpdatedAt = new BsyncHlcTimestamp(5, 0, "n") }, null, IsDirty: true) { LocalRevision = 1 })]);
        Assert.Contains(s => s.Contains(path, StringComparison.OrdinalIgnoreCase), ProcessWideStrings()); // the probe reaches the pool registry
        Assert.DoesNotContain(s => s.Contains(hex, StringComparison.OrdinalIgnoreCase), ProcessWideStrings()); // not even while open

        await BsyncSqliteStorePool.DeleteDatabaseAsync(path);

        var strings = ProcessWideStrings();
        var holders = strings.Select((s, i) => (s, i)).Where(x => x.s.Contains(hex, StringComparison.OrdinalIgnoreCase)).Select(x => Roots[x.i]).Distinct();
        Assert.IsTrue(!holders.Any(), string.Join(", ", holders));
    }

    [TestMethod(DisplayName = "A10: releasing an encrypted replica's pool leaves its key in no process-wide pool or cache")]
    public async Task ReleaseForgetsKey()
    {
        var key = BsyncSqliteEncryption.NewKey();
        var hex = Convert.ToHexString(key);
        var path = Path.Combine(_directory, "released.db");
        var store = await BsyncSqliteLocalStore<BsyncConformanceDocument>.OpenAsync(
            new BsyncSqliteLocalStoreOptions { DataSource = path, Collection = "conformance", EncryptionKey = key },
            BsyncConformanceJsonContext.Default.BsyncConformanceDocument, []);
        Assert.AreEqual(0, await store.CountDirtyAsync());

        BsyncSqliteStorePool.Release(path);

        var strings = ProcessWideStrings();
        Assert.DoesNotContain(s => s.Contains(hex, StringComparison.OrdinalIgnoreCase), strings);
    }

    [TestMethod(DisplayName = "A10: a pooled connection keyed for one key is never reused for another key or for a plain open")]
    public async Task PooledConnectionsAreNotSharedAcrossKeys()
    {
        var key = BsyncSqliteEncryption.NewKey();
        var path = Path.Combine(_directory, "shared.db");
        var right = await BsyncSqliteLocalStore<BsyncConformanceDocument>.OpenAsync(
            new BsyncSqliteLocalStoreOptions { DataSource = path, Collection = "conformance", EncryptionKey = key },
            BsyncConformanceJsonContext.Default.BsyncConformanceDocument, []);
        Assert.AreEqual(0, await right.CountDirtyAsync()); // leaves a keyed connection in the pool

        await Assert.ThrowsExactlyAsync<BsyncSqliteStoreUnreadableException>(() => BsyncSqliteLocalStore<BsyncConformanceDocument>.OpenAsync(
            new BsyncSqliteLocalStoreOptions { DataSource = path, Collection = "conformance", EncryptionKey = BsyncSqliteEncryption.NewKey() },
            BsyncConformanceJsonContext.Default.BsyncConformanceDocument, []));
        await Assert.ThrowsExactlyAsync<BsyncSqliteStoreUnreadableException>(() => BsyncSqliteLocalStore<BsyncConformanceDocument>.OpenAsync(
            new BsyncSqliteLocalStoreOptions { DataSource = path, Collection = "conformance" },
            BsyncConformanceJsonContext.Default.BsyncConformanceDocument, []));
        Assert.AreEqual(0, await right.CountDirtyAsync()); // and the right key still works afterwards
    }
}
