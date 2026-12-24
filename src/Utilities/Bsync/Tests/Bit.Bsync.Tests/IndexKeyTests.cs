using System.Globalization;
using Bit.Bsync.Tests.Sqlite;
using Microsoft.Data.Sqlite;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

/// <summary>ADR-018: index keys are exact and order-preserving for every supported type, and a new encoding rebuilds stored keys.</summary>
[TestClass]
public sealed class IndexKeyTests
{
    public enum Wide : ulong
    {
        Small = 1,
        Middle = long.MaxValue,
        Huge = ulong.MaxValue - 1,
    }

    private static readonly BsyncIndex<BsyncConformanceDocument, decimal> Amount =
        BsyncIndex<BsyncConformanceDocument>.Create("amount", d => decimal.Parse(d.Title, CultureInfo.InvariantCulture));

    private static BsyncRecordUpdate<BsyncConformanceDocument> Put(string id, string title) =>
        new(id, _ => new BsyncRecord<BsyncConformanceDocument>(new BsyncConformanceDocument { Id = id, Title = title }, new BsyncConformanceDocument { Id = id, Title = title }, IsDirty: false) { BaseVersion = 1 });

    private static async Task<string[]> Ids(IBsyncLocalStore<BsyncConformanceDocument> store, BsyncIndexQuery<BsyncConformanceDocument> query) =>
        [.. (await store.QueryIndexAsync(query, null, 100)).Select(d => d.Id)];

    [TestMethod(DisplayName = "ADR-018: decimal keys keep every digit and sort like the values; equal values of another scale are one key")]
    public void DecimalsAreExact()
    {
        Assert.AreNotEqual(BsyncIndexKey.Encode(1234567890123456789.01m), BsyncIndexKey.Encode(1234567890123456789.02m));
        Assert.AreNotEqual(BsyncIndexKey.Encode(0.1000000000000000000000000001m), BsyncIndexKey.Encode(0.1m));
        Assert.AreEqual(BsyncIndexKey.Encode(1m), BsyncIndexKey.Encode(1.000m));
        Assert.AreEqual(BsyncIndexKey.Encode(0m), BsyncIndexKey.Encode(-0.00m));

        decimal[] values =
        [
            decimal.MinValue, -1234567890123456789.02m, -1234567890123456789.01m, -100m, -10m, -9.99m, -1.23m, -1.2m, -1m,
            -0.1000000000000000000000000001m, -0.1m, -0.0000000000000000000000000001m, 0m, 0.0000000000000000000000000001m,
            0.1m, 0.1000000000000000000000000001m, 0.12m, 1m, 1.2m, 1.23m, 9.99m, 10m, 100m, 1234567890123456789.01m,
            1234567890123456789.02m, 7922816251426433759354395033m, decimal.MaxValue,
        ];
        Assert.AreSequenceEqual(values, Enumerable.Reverse(values).OrderBy(v => BsyncIndexKey.Encode(v), StringComparer.Ordinal));
    }

    [TestMethod(DisplayName = "ADR-018: Equal and Between on decimals select exactly, in a store that keeps keys and in memory")]
    public async Task DecimalQueriesAreExact()
    {
        using var database = new SqliteTestDatabase();
        var stored = await database.OpenConformanceAsync([Amount]);
        var memory = new BsyncInMemoryLocalStore<BsyncConformanceDocument>(BsyncDocumentCloner.Json(BsyncConformanceJsonContext.Default.BsyncConformanceDocument));
        foreach (var store in new IBsyncLocalStore<BsyncConformanceDocument>[] { stored, memory })
        {
            await store.UpdateAsync([Put("a", "1234567890123456789.01"), Put("b", "1234567890123456789.02"), Put("c", "1234567890123456789.03"), Put("d", "-0.5")]);

            Assert.AreSequenceEqual(["a"], await Ids(store, Amount.Equal(1234567890123456789.01m)));
            Assert.AreSequenceEqual(["b"], await Ids(store, Amount.Between(1234567890123456789.015m, 1234567890123456789.025m)));
            Assert.AreSequenceEqual(["d", "a", "b", "c"], await Ids(store, Amount.All()));
            Assert.AreEqual(2, await store.CountIndexAsync(Amount.From(1234567890123456789.02m)));
        }
    }

    [TestMethod(DisplayName = "ADR-018: an enum over ulong is keyed like its ulong value, also above long.MaxValue")]
    public void UnsignedEnumsAboveLongMaxValue()
    {
        Assert.AreEqual(BsyncIndexKey.Encode(ulong.MaxValue - 1), BsyncIndexKey.Encode(Wide.Huge));
        Assert.AreEqual(BsyncIndexKey.Encode((Wide?)Wide.Huge), BsyncIndexKey.Encode(Wide.Huge));
        Assert.AreSequenceEqual(
            [Wide.Small, Wide.Middle, Wide.Huge],
            new[] { Wide.Huge, Wide.Small, Wide.Middle }.OrderBy(w => BsyncIndexKey.Encode(w), StringComparer.Ordinal));
        Assert.AreEqual(BsyncIndexKey.Encode(-5), BsyncIndexKey.Encode((DayOfWeek)(-5))); // other enums stay signed
    }

    [TestMethod(DisplayName = "ADR-018: unpaired surrogates are keyed as U+FFFD; pairs are kept")]
    public void UnpairedSurrogatesAreReplaced()
    {
        Assert.AreEqual("sa\uFFFDb", BsyncIndexKey.Encode("a\uD800b"));
        Assert.AreEqual("s\uFFFD\uFFFD", BsyncIndexKey.Encode("\uDE00\uD83D"));
        Assert.AreEqual("sx\uFFFD", BsyncIndexKey.Encode("x\uD83D"));
        Assert.AreEqual("s\uD83D\uDE00", BsyncIndexKey.Encode("\U0001F600"));
        Assert.AreEqual("s\uFFFD", BsyncIndexKey.Encode('\uDC00'));
        Assert.AreEqual("sno surrogates", BsyncIndexKey.Encode("no surrogates"));
    }

    [TestMethod(DisplayName = "ADR-018: the index signature names the key encoding, and stays empty without indexes")]
    public void SignatureNamesTheEncoding()
    {
        Assert.AreEqual("amount@1#2", BsyncLocalStoreIndexing.Signature([Amount]));
        Assert.AreEqual(string.Empty, BsyncLocalStoreIndexing.Signature(Array.Empty<BsyncIndex<BsyncConformanceDocument>>()));
    }

    [TestMethod(DisplayName = "ADR-018: keys stored by the previous encoding (lossy decimals) are rebuilt once when the store opens")]
    public async Task PreviousEncodingIsRebuilt()
    {
        using var database = new SqliteTestDatabase();
        var store = await database.OpenConformanceAsync([Amount]);
        await store.UpdateAsync([Put("a", "1234567890123456789.01"), Put("b", "1234567890123456789.02")]);
        BsyncSqliteStorePool.Release(database.Path);

        // What the previous version left: its signature had no encoding marker, and both values had the key of one double.
        await ExecuteAsync(database.Path, """
            UPDATE bs_meta SET value = 'amount@1' WHERE key = 'indexes';
            UPDATE bs_index SET key = (SELECT key FROM bs_index WHERE id_key = CAST(X'0061' AS BLOB));
            """);

        var reopened = await database.OpenConformanceAsync([Amount]);

        Assert.AreSequenceEqual(["a"], await Ids(reopened, Amount.Equal(1234567890123456789.01m)));
        Assert.AreSequenceEqual(["b"], await Ids(reopened, Amount.Equal(1234567890123456789.02m)));
        Assert.AreEqual("amount@1#2", await ScalarAsync(database.Path, "SELECT value FROM bs_meta WHERE key = 'indexes'"));
    }

    private static async Task ExecuteAsync(string path, string sql)
    {
        await using var connection = new SqliteConnection($"Data Source={path}");
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync();
    }

    private static async Task<string?> ScalarAsync(string path, string sql)
    {
        await using var connection = new SqliteConnection($"Data Source={path}");
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        return (string?)await command.ExecuteScalarAsync();
    }
}
