using System.Text.Json;
using Bit.Bsync.Tests.TestSupport;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Npgsql;

namespace Bit.Bsync.Tests.PostgreSql;

/// <summary>Protocol §4 step 2 (I04) on PostgreSQL: receipts fingerprint the canonical JSON of the document as received.</summary>
[TestClass]
public sealed class PostgreSqlFingerprintTests
{
    private PostgresDatabase _database = null!;

    [TestInitialize]
    public async Task InitializeAsync() => _database = await PostgresDatabase.CreateAsync();

    [TestCleanup]
    public async Task DisposeAsync() => await _database.DisposeAsync();

    private static BsyncPushOperation<Note> Operation(string title = "hello") =>
        new("o1", "n1", null, new Note { Id = "n1", Title = title, UpdatedAt = new BsyncHlcTimestamp(1000, 0, "n") });

    private Task<BsyncPostgreSqlSyncAuthority<Note>> AuthorityAsync(System.Text.Json.Serialization.Metadata.JsonTypeInfo<Note> documentType) =>
        _database.AuthorityAsync(configure: o => new()
        {
            DataSource = o.DataSource,
            DocumentType = documentType,
            Collection = o.Collection,
            PhysicalClock = o.PhysicalClock,
        });

    [TestMethod(DisplayName = "I04: a resend matches its receipt after the server's serializer output changed")]
    public async Task ResendMatchesAfterTheSerializerChanged()
    {
        await using var before = await AuthorityAsync(NoteJsonContext.Default.Note);
        await using var after = await AuthorityAsync(IndentedNoteJsonContext.Default.Note);

        var first = (await before.PushAsync(BsyncCallContext.Anonymous, new BsyncPushRequest<Note>([Operation()]))).Outcomes.Single();
        var resent = (await after.PushAsync(BsyncCallContext.Anonymous, new BsyncPushRequest<Note>([Operation()]))).Outcomes.Single();

        Assert.AreEqual(BsyncPushOutcomeKind.Accepted, first.Kind);
        Assert.AreEqual((BsyncPushOutcomeKind.Accepted, true, first.Version), (resent.Kind, resent.IsDuplicate, resent.Version), resent.ErrorCode);
    }

    [TestMethod(DisplayName = "I04: a receipt stored with the earlier fingerprint format still replays, and another request under its id is refused")]
    public async Task ReceiptWithTheEarlierFormatStillReplays()
    {
        await using var authority = await AuthorityAsync(NoteJsonContext.Default.Note);
        var first = (await authority.PushAsync(BsyncCallContext.Anonymous, new BsyncPushRequest<Note>([Operation()]))).Outcomes.Single();
        await using (var connection = await _database.DataSource.OpenConnectionAsync())
        await using (var update = new NpgsqlCommand("UPDATE bs_receipts SET fingerprint = $1", connection))
        {
            update.Parameters.Add(new() { Value = OperationFingerprintTests.LegacyFingerprint(Operation(), JsonSerializer.Serialize(Operation().Document, NoteJsonContext.Default.Note)) });
            Assert.AreEqual(1, await update.ExecuteNonQueryAsync());
        }

        var resent = (await authority.PushAsync(BsyncCallContext.Anonymous, new BsyncPushRequest<Note>([Operation()]))).Outcomes.Single();
        var reused = (await authority.PushAsync(BsyncCallContext.Anonymous, new BsyncPushRequest<Note>([Operation("other")]))).Outcomes.Single();

        Assert.AreEqual((BsyncPushOutcomeKind.Accepted, true, first.Version), (resent.Kind, resent.IsDuplicate, resent.Version));
        Assert.AreEqual(BsyncPushErrorCodes.OperationIdReused, reused.ErrorCode);
    }
}
