using System.Text.Json;
using Bit.Bsync.Tests.TestSupport;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.SqlServer;

/// <summary>Protocol §4 step 2 (I04) on SQL Server: receipts fingerprint the canonical JSON of the document as received.</summary>
[TestClass]
public sealed class SqlServerFingerprintTests
{
    private SqlServerDatabase _database = null!;

    [TestInitialize]
    public async Task InitializeAsync() => _database = await SqlServerDatabase.CreateAsync();

    [TestCleanup]
    public async Task DisposeAsync() => await _database.DisposeAsync();

    private static BsyncPushOperation<Note> Operation(string title = "hello") =>
        new("o1", "n1", null, new Note { Id = "n1", Title = title, UpdatedAt = new BsyncHlcTimestamp(1000, 0, "n") });

    private Task<BsyncSqlServerSyncAuthority<Note>> AuthorityAsync(System.Text.Json.Serialization.Metadata.JsonTypeInfo<Note> documentType) =>
        _database.AuthorityAsync(configure: o => new()
        {
            ConnectionString = o.ConnectionString,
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
        var legacy = OperationFingerprintTests.LegacyFingerprint(Operation(), JsonSerializer.Serialize(Operation().Document, NoteJsonContext.Default.Note));
        await _database.ExecuteAsync($"UPDATE bsync.receipts SET fingerprint = '{legacy}'");
        Assert.AreEqual(1, await _database.ScalarAsync($"SELECT count(*) FROM bsync.receipts WHERE fingerprint = '{legacy}'"));

        var resent = (await authority.PushAsync(BsyncCallContext.Anonymous, new BsyncPushRequest<Note>([Operation()]))).Outcomes.Single();
        var reused = (await authority.PushAsync(BsyncCallContext.Anonymous, new BsyncPushRequest<Note>([Operation("other")]))).Outcomes.Single();

        Assert.AreEqual((BsyncPushOutcomeKind.Accepted, true, first.Version), (resent.Kind, resent.IsDuplicate, resent.Version));
        Assert.AreEqual(BsyncPushErrorCodes.OperationIdReused, reused.ErrorCode);
    }
}
