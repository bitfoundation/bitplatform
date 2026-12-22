using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Bit.Bsync.Tests.Http;
using Bit.Bsync.Tests.TestSupport;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

/// <summary>
/// Protocol §4 step 2 (I04): a receipt's request fingerprint covers the canonical JSON of the document as the authority received
/// it, so a resend still matches its receipt after the server's document type, serializer or fingerprint function changed.
/// </summary>
[TestClass]
public sealed class OperationFingerprintTests
{
    [TestMethod(DisplayName = "I04 T11: a lost counter acknowledgement followed by another write is not counted twice when the server's fingerprint function changed before the resend")]
    [DataRow(true)]
    [DataRow(false)]
    public async Task ChangedServerFingerprintDoesNotCountALostIncrementTwice(bool changeFingerprint)
    {
        var clone = BsyncDocumentCloner.Json(CardJsonContext.Default.Card);
        var format = "v1";
        var fingerprint = BsyncDocumentCloner.JsonFingerprint(CardJsonContext.Default.Card);
        var server = new BsyncInMemorySyncServer<Card>(new BsyncInMemorySyncServerOptions<Card>
        {
            Cloner = clone,
            Fingerprint = doc => format + fingerprint(doc),
            PhysicalClock = new ManualClock(1000),
        });
        var wire = new FaultyTransport<Card>(new BsyncInProcessTransport<Card>(server));
        var merge = new BsyncThreeWayMergeConflictHandler<Card>(CardJsonContext.Default.Card, options: new BsyncThreeWayMergeOptions { Counters = new HashSet<string> { "/Views" } });
        BsyncEngine<Card> Device(string name) => new(new BsyncInMemoryLocalStore<Card>(clone), wire, new BsyncHybridLogicalClock(name, new ManualClock(1000)), clone, merge);
        var a = Device("a");
        var b = Device("b");
        await b.WriteAsync(new Card { Views = 0 });
        await b.SyncAsync();
        await a.SyncAsync();
        await a.WriteAsync(new Card { Views = 1 });
        wire.LoseResponses = 1;
        await Assert.ThrowsExactlyAsync<InjectedFaultException>(() => a.SyncAsync());
        await b.SyncAsync();
        Assert.AreEqual(1, (await b.GetAsync("c1"))!.Current.Views);
        await b.WriteAsync(new Card { Views = 2 });
        await b.SyncAsync();
        Assert.AreEqual(2, server.Snapshot().Single().Views);
        if (changeFingerprint)
        {
            format = "v2"; // the server's fingerprint text changes while every receipt is retained
        }

        await a.SyncAsync();

        Assert.AreEqual(2, server.Snapshot().Single().Views);
        Assert.AreEqual(2, (await a.GetAsync("c1"))!.Current.Views);
    }

    [TestMethod(DisplayName = "I04: the canonical JSON of a document ignores member order, whitespace and escaping, and keeps numbers as written")]
    public void CanonicalJsonIgnoresSerialization()
    {
        static string Canonical(string json) => Encoding.UTF8.GetString(BsyncCanonicalJson.ToArray(Encoding.UTF8.GetBytes(json)));

        var expected = "{\"a\":\"A/x<\u00e9\\u001f\\n\",\"b\":[1.0,true,null,{\"c\":2,\"d\":1}],\"dup\":1,\"dup\":2}";
        Assert.AreEqual(expected, Canonical("{\"b\":[1.0,true,null,{\"d\":1,\"c\":2}],\"dup\":1,\"a\":\"\\u0041\\/x<\\u00e9\\u001F\\n\",\"dup\":2}"));
        Assert.AreEqual(expected, Canonical("{ \"dup\" : 1 ,\n \"a\" : \"A/x\\u003c\u00e9\\u001f\\n\" ,\"b\" : [ 1.0 , true , null , { \"c\" : 2 , \"d\" : 1 } ], \"dup\":2 }"));
        Assert.AreNotEqual(Canonical("{\"n\":1}"), Canonical("{\"n\":1.0}"));
    }

    [TestMethod(DisplayName = "I04 §4.2: a member name or string that is not valid UTF-16 once unescaped keeps its text as written, is ordered by it, and never fails canonicalization")]
    public void CanonicalJsonKeepsLoneSurrogatesAsWritten()
    {
        static string Canonical(string json) => Encoding.UTF8.GetString(BsyncCanonicalJson.ToArray(Encoding.UTF8.GetBytes(json)));

        Assert.AreEqual("""{"\ud800x":"\udc00","a":{"\uDC00":1,"b":2}}""", Canonical("""{ "a" : { "b" : 2, "\uDC00" : 1 }, "\ud800x" : "\udc00" }"""));
        Assert.AreNotEqual(Canonical("""{"\ud800":1}"""), Canonical("""{"\ud801":1}"""));
    }

    [TestMethod(DisplayName = "I04 §4.2: canonicalization reads as deep as the serializer's options allow, with their comments and trailing commas")]
    public void CanonicalJsonUsesTheSerializersReaderOptions()
    {
        var json = Encoding.UTF8.GetBytes("[" + new string('[', 99) + new string(']', 99) + ", /* c */ 1,]");
        var options = new JsonSerializerOptions { MaxDepth = 128, AllowTrailingCommas = true, ReadCommentHandling = JsonCommentHandling.Skip };

        Assert.AreEqual("[" + new string('[', 99) + new string(']', 99) + ",1]", Encoding.UTF8.GetString(BsyncCanonicalJson.ToArray(json, BsyncCanonicalJson.DocumentOptions(options))));
        Assert.Throws<JsonException>(() => BsyncCanonicalJson.ToArray(json, BsyncCanonicalJson.DocumentOptions(new JsonSerializerOptions())));
    }

    [TestMethod(DisplayName = "I04: a fingerprint carries its format version and fits the 64-character receipt columns; it differs from the earlier upper-case format")]
    public void FingerprintIsVersioned()
    {
        var operation = new BsyncPushOperation<Note>("o1", "n1", 3, new Note { Id = "n1", Title = "x" });

        var fingerprint = BsyncOperationFingerprint.Compute(operation, NoteJsonContext.Default.Note);

        Assert.IsTrue(BsyncOperationFingerprint.IsCurrent(fingerprint));
        Assert.AreEqual(64, fingerprint.Length);
        Assert.AreEqual(fingerprint, BsyncOperationFingerprint.Compute(operation, IndentedNoteJsonContext.Default.Note));
        Assert.AreNotEqual(fingerprint, BsyncOperationFingerprint.Compute(operation with { BaseVersion = 4 }, NoteJsonContext.Default.Note));
        Assert.AreNotEqual(fingerprint, BsyncOperationFingerprint.Compute(operation with { Group = "g", GroupSize = 1 }, NoteJsonContext.Default.Note));
        Assert.IsFalse(BsyncOperationFingerprint.IsCurrent(LegacyFingerprint(operation, JsonSerializer.Serialize(operation.Document, NoteJsonContext.Default.Note))));
    }

    [TestMethod(DisplayName = "I04 §8: over HTTP the fingerprint covers the JSON the replica sent, so a resend matches its receipt after the server's fingerprint function changed")]
    public async Task ResendOverHttpMatchesItsReceiptAfterTheServerChanged()
    {
        var format = "v1";
        var server = new BsyncInMemorySyncServer<Note>(new BsyncInMemorySyncServerOptions<Note>
        {
            // No JSON metadata: an in-process receipt would hash the fingerprint text, which changes below.
            Cloner = static n => new Note { Id = n.Id, UpdatedAt = n.UpdatedAt, Deleted = n.Deleted, Title = n.Title, Body = n.Body },
            Fingerprint = n => format + JsonSerializer.Serialize(n, NoteJsonContext.Default.Note),
        });
        await using var host = await SyncTestHost.StartAsync(server);
        using var client = host.Client();

        var first = await PushRawAsync(client, """{"operations":[{"operationId":"o1","documentId":"n1","baseVersion":null,"document":{"Id":"n1","UpdatedAt":"000000000001000:000000:n","Deleted":false,"Title":"hello","Body":""}}]}""");
        format = "v2";
        var resent = await PushRawAsync(client, """{"operations":[{"operationId":"o1","documentId":"n1","baseVersion":null,"document":{"Title":"hello","Body":"","Deleted":false,"UpdatedAt":"000000000001000:000000:n","Id":"n1"}}]}""");
        var reused = await PushRawAsync(client, """{"operations":[{"operationId":"o1","documentId":"n1","baseVersion":null,"document":{"Id":"n1","UpdatedAt":"000000000001000:000000:n","Deleted":false,"Title":"other","Body":""}}]}""");

        Assert.AreEqual(("accepted", false), first);
        Assert.AreEqual(("accepted", true), resent);
        Assert.AreEqual(("rejected", false), reused);
        Assert.AreEqual(1, server.HighestVersion);
    }

    [TestMethod(DisplayName = "I04: on the EF Core authority a resend matches its receipt after the server's serializer output changed")]
    public async Task EntityFrameworkResendMatchesAfterTheSerializerChanged()
    {
        using var file = new EntityFrameworkSqliteFile();
        await file.CreateTablesAsync();
        var operation = new BsyncPushOperation<Note>("o1", "n1", null, new Note { Id = "n1", Title = "hello", UpdatedAt = new BsyncHlcTimestamp(1000, 0, "n") });
        var before = await EntityFrameworkAuthorityAsync(file, NoteJsonContext.Default.Note);
        var after = await EntityFrameworkAuthorityAsync(file, IndentedNoteJsonContext.Default.Note);

        var first = (await before.PushAsync(BsyncCallContext.Anonymous, new BsyncPushRequest<Note>([operation]))).Outcomes.Single();
        var resent = (await after.PushAsync(BsyncCallContext.Anonymous, new BsyncPushRequest<Note>([operation]))).Outcomes.Single();

        Assert.AreEqual(BsyncPushOutcomeKind.Accepted, first.Kind);
        Assert.AreEqual(BsyncPushOutcomeKind.Accepted, resent.Kind, resent.ErrorCode);
        Assert.IsTrue(resent.IsDuplicate);
        Assert.AreEqual(first.Version, resent.Version);
    }

    [TestMethod(DisplayName = "I04: on the EF Core authority a receipt stored with the earlier fingerprint format still replays, and another request under its id is refused")]
    public async Task EntityFrameworkReceiptWithTheEarlierFormatStillReplays()
    {
        using var file = new EntityFrameworkSqliteFile();
        await file.CreateTablesAsync();
        var operation = new BsyncPushOperation<Note>("o1", "n1", null, new Note { Id = "n1", Title = "hello", UpdatedAt = new BsyncHlcTimestamp(1000, 0, "n") });
        var authority = await EntityFrameworkAuthorityAsync(file, NoteJsonContext.Default.Note);
        var first = (await authority.PushAsync(BsyncCallContext.Anonymous, new BsyncPushRequest<Note>([operation]))).Outcomes.Single();
        await using (var db = file.Create())
        {
            var receipt = await db.Set<BsyncReceiptRow>().SingleAsync();
            Assert.IsTrue(BsyncOperationFingerprint.IsCurrent(receipt.Fingerprint));
            receipt.Fingerprint = LegacyFingerprint(operation, JsonSerializer.Serialize(operation.Document, NoteJsonContext.Default.Note));
            await db.SaveChangesAsync();
        }

        var resent = (await authority.PushAsync(BsyncCallContext.Anonymous, new BsyncPushRequest<Note>([operation]))).Outcomes.Single();
        var reused = (await authority.PushAsync(BsyncCallContext.Anonymous, new BsyncPushRequest<Note>([operation with { Document = new Note { Id = "n1", Title = "other", UpdatedAt = new BsyncHlcTimestamp(1000, 0, "n") } }]))).Outcomes.Single();

        Assert.AreEqual((BsyncPushOutcomeKind.Accepted, true, first.Version), (resent.Kind, resent.IsDuplicate, resent.Version));
        Assert.AreEqual(BsyncPushErrorCodes.OperationIdReused, reused.ErrorCode);
    }

    /// <summary>The fingerprint receipts held before protocol §4 hashed canonical JSON: upper-case hex over the server's own serialization.</summary>
    public static string LegacyFingerprint(BsyncPushOperation<Note> operation, string json) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{operation.DocumentId.Length}:{operation.DocumentId}|{operation.BaseVersion}|{operation.Group}|{operation.GroupSize}|{json}")));

    private static async Task<BsyncEntityFrameworkSyncAuthority<Note, BsyncTablesDb>> EntityFrameworkAuthorityAsync(EntityFrameworkSqliteFile file, System.Text.Json.Serialization.Metadata.JsonTypeInfo<Note> documentType) =>
        await BsyncEntityFrameworkSyncAuthority<Note, BsyncTablesDb>.CreateAsync(new BsyncEntityFrameworkSyncAuthorityOptions<Note, BsyncTablesDb>
        {
            CreateContext = file.Create,
            DocumentType = documentType,
            PhysicalClock = new ManualClock(1000),
        });

    private static async Task<(string Kind, bool Duplicate)> PushRawAsync(HttpClient client, string body)
    {
        using var message = new HttpRequestMessage(HttpMethod.Post, "sync/collections/notes/push") { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        message.Headers.Add("Bsync-Protocol", "1");
        message.Headers.Add("Bsync-Schema", SyncTestHost.SchemaId);
        using var response = await client.SendAsync(message);
        response.EnsureSuccessStatusCode();
        using var result = await response.Content.ReadFromJsonAsync<JsonDocument>();
        var outcome = result!.RootElement.GetProperty("outcomes")[0];
        return (outcome.GetProperty("kind").GetString()!, outcome.TryGetProperty("duplicate", out var duplicate) && duplicate.GetBoolean());
    }
}
