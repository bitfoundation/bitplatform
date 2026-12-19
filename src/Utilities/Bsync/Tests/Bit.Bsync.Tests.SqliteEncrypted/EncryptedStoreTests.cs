using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.SqliteEncrypted;

/// <summary>ADR-016: the SQLite store encrypted at rest with SQLCipher.</summary>
[TestClass]
public sealed class EncryptedStoreTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("bsync-encrypted-").FullName;
    private readonly byte[] _key = BsyncSqliteEncryption.NewKey();
    private int _next;

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        Directory.Delete(_directory, recursive: true);
    }

    private static async Task<int> UserVersionAsync(string path, byte[] key)
    {
        await using var connection = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={path};Pooling=False");
        await connection.OpenAsync();
        await using (var keying = connection.CreateCommand())
        {
            keying.CommandText = $"PRAGMA key = \"{BsyncSqliteStorePool.Passphrase(key)}\"";
            await keying.ExecuteNonQueryAsync();
        }

        await using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA user_version";
        return Convert.ToInt32(await command.ExecuteScalarAsync(), System.Globalization.CultureInfo.InvariantCulture);
    }

    private string NewPath() => Path.Combine(_directory, $"replica-{Interlocked.Increment(ref _next)}.db");

    [TestMethod]
    public async Task OrchestrationMetadataRequiresOriginalKeyAndSharesDocumentDatabase()
    {
        var path = NewPath();
        var account = new BsyncAccountScope("app", "test", "alice");
        var documents = await OpenAsync(path, _key);
        await documents.UpdateAsync([Pending("pending", "keep-work")]);
        await using (var metadata = await BsyncSqliteOrchestrationStore.OpenAsync(path, account, _key))
            Assert.IsTrue(await metadata.TryWriteAsync([new("work", null, "private-orchestration-marker")]));
        BsyncSqliteStorePool.Release(path);
        Assert.DoesNotContain("private-orchestration-marker", Encoding.UTF8.GetString(await File.ReadAllBytesAsync(path)), StringComparison.Ordinal);
        await Assert.ThrowsExactlyAsync<Microsoft.Data.Sqlite.SqliteException>(() => BsyncSqliteOrchestrationStore.OpenAsync(path, account, BsyncSqliteEncryption.NewKey()));
        await using var reopened = await BsyncSqliteOrchestrationStore.OpenAsync(path, account, _key);
        Assert.AreEqual("private-orchestration-marker", (await reopened.ReadAsync("work"))!.Payload);
        Assert.AreEqual("keep-work", (await (await OpenAsync(path, _key)).GetAsync("pending"))!.Current.Title);
    }

    private static Task<BsyncSqliteLocalStore<BsyncConformanceDocument>> OpenAsync(string path, byte[]? key, IEnumerable<BsyncIndex<BsyncConformanceDocument>>? indexes = null) =>
        BsyncSqliteLocalStore<BsyncConformanceDocument>.OpenAsync(
            new BsyncSqliteLocalStoreOptions { DataSource = path, Collection = "conformance", EncryptionKey = key },
            BsyncConformanceJsonContext.Default.BsyncConformanceDocument,
            indexes ?? []);

    private static BsyncRecordUpdate<BsyncConformanceDocument> Pending(string id, string title) =>
        new(id, _ => new BsyncRecord<BsyncConformanceDocument>(new BsyncConformanceDocument { Id = id, Title = title, UpdatedAt = new BsyncHlcTimestamp(5, 0, "n") }, null, IsDirty: true) { LocalRevision = 1 });

    public static TestRows<string> Cases()
    {
        var data = new TestRows<string>();
        foreach (var name in BsyncLocalStoreConformance.Cases.Select(c => c.Name).Concat(BsyncLocalStoreIndexConformance.Cases.Select(c => c.Name)))
        {
            data.Add(name);
        }

        return data;
    }

    [TestMethod]
    [DynamicData(nameof(Cases))]
    public Task Conformance(string name)
    {
        var path = NewPath();
        return BsyncLocalStoreConformance.Cases.SingleOrDefault(c => c.Name == name) is { } plain
            ? plain.RunAsync(async () => await OpenAsync(path, _key))
            : BsyncLocalStoreIndexConformance.Cases.Single(c => c.Name == name).RunAsync(async () => await OpenAsync(path, _key, BsyncLocalStoreIndexConformance.Indexes));
    }

    [TestMethod(DisplayName = "ADR-016: the file holds no plain text and cannot be opened without the key or with another one; nothing is replaced")]
    public async Task UnreadableWithoutTheKey()
    {
        var path = NewPath();
        var store = await OpenAsync(path, _key);
        await store.UpdateAsync([Pending("n1", "secret-title-0123456789")]);
        BsyncSqliteStorePool.Release(path);
        var bytes = await File.ReadAllBytesAsync(path);
        var size = bytes.Length;

        Assert.IsFalse(BsyncSqliteEncryption.IsPlain(path));
        Assert.DoesNotContain("secret-title-0123456789", Encoding.UTF8.GetString(bytes), StringComparison.Ordinal);
        await Assert.ThrowsExactlyAsync<BsyncSqliteStoreUnreadableException>(() => OpenAsync(path, null));
        await Assert.ThrowsExactlyAsync<BsyncSqliteStoreUnreadableException>(() => OpenAsync(path, BsyncSqliteEncryption.NewKey()));
        Assert.AreEqual(size, new FileInfo(path).Length);

        var reopened = await OpenAsync(path, _key);
        Assert.AreEqual("secret-title-0123456789", (await reopened.GetAsync("n1"))!.Current.Title);
        Assert.IsEmpty(await BsyncSqliteStoreRecovery.CheckAsync(path, _key));
    }

    [TestMethod(DisplayName = "ADR-016 I01 I17: a plain replica is encrypted in place with its pending work; the key can be changed; wipe removes every file")]
    public async Task EncryptRekeyAndWipe()
    {
        var path = NewPath();
        var plain = await OpenAsync(path, null);
        await plain.UpdateAsync([Pending("draft", "not yet uploaded")]);
        Assert.IsTrue(BsyncSqliteEncryption.IsPlain(path));

        await BsyncSqliteEncryption.EncryptAsync(path, _key);
        var encrypted = await OpenAsync(path, _key);

        Assert.IsFalse(BsyncSqliteEncryption.IsPlain(path));
        Assert.IsTrue((await encrypted.GetAsync("draft"))!.IsDirty);
        // The encrypted copy keeps the schema version, so the store opens it without an upgrade.
        Assert.AreEqual(BsyncSqliteLocalStore<BsyncConformanceDocument>.SchemaVersion, await UserVersionAsync(path, _key));

        var newKey = BsyncSqliteEncryption.NewKey();
        await BsyncSqliteEncryption.RekeyAsync(path, _key, newKey);

        await Assert.ThrowsExactlyAsync<BsyncSqliteStoreUnreadableException>(() => OpenAsync(path, _key));
        Assert.AreEqual(1, await (await OpenAsync(path, newKey)).CountDirtyAsync());
        await Assert.ThrowsExactlyAsync<BsyncSqliteStoreUnreadableException>(() => BsyncSqliteEncryption.RekeyAsync(path, _key, newKey));

        await BsyncSqliteStorePool.DeleteDatabaseAsync(path);
        Assert.IsEmpty(Directory.EnumerateFiles(_directory, Path.GetFileName(path) + "*"));
    }
}
