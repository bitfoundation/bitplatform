using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Bit.Bsync.Tests.TestSupport;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.Http;

/// <summary>
/// Protocol §4.2: a push is parsed for its canonical JSON (operation fingerprints) the way the collection's serializer reads
/// it, so an application that allows deeper documents, comments or trailing commas is not refused, and content the
/// serializer accepts never fails the whole request while it is canonicalized.
/// </summary>
[TestClass]
public sealed class PushJsonOptionsTests
{
    private const string SchemaId = "fixture-v1";

    // An application's serializer: deeper documents than the reader's default of 64, comments and trailing commas.
    private static readonly FixtureJsonContext Context = new(new JsonSerializerOptions
    {
        MaxDepth = 128,
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    });

    private static string Nested(int depth) => new string('[', depth) + new string(']', depth);

    private static string Document(string id, string extra) =>
        $$"""{"id":"{{id}}","updatedAt":"000000000001000:000000:n","deleted":false,"title":"t","amount":0,"tags":[],"extra":{{extra}}}""";

    private static string Push(string operationId, string document) =>
        $$"""{"operations":[{"operationId":"{{operationId}}","documentId":"d1","baseVersion":null,"document":{{document}}}]}""";

    private static BsyncInMemorySyncServer<FixtureDoc> Server(FixtureJsonContext? context = null) => new(new BsyncInMemorySyncServerOptions<FixtureDoc>
    {
        Cloner = BsyncDocumentCloner.Json((context ?? Context).FixtureDoc),
        Fingerprint = BsyncDocumentCloner.JsonFingerprint((context ?? Context).FixtureDoc),
    });

    [TestMethod(DisplayName = "§4.2: an in-process push of a document nested deeper than 64 levels, as the server's serializer allows, is accepted and its resend replays")]
    [DataRow("memory")]
    [DataRow("ef")]
    public async Task InProcessPushOfADeepDocumentIsAccepted(string kind)
    {
        using var file = new EntityFrameworkSqliteFile();
        IBsyncAuthority<FixtureDoc> authority = kind == "memory" ? Server() : await EntityFrameworkAsync(file);
        var document = JsonSerializer.Deserialize(Document("d1", Nested(100)), Context.FixtureDoc)!;
        var operation = new BsyncPushOperation<FixtureDoc>("o1", "d1", null, document);

        var first = (await authority.PushAsync(BsyncCallContext.Anonymous, new BsyncPushRequest<FixtureDoc>([operation]))).Outcomes.Single();
        var resent = (await authority.PushAsync(BsyncCallContext.Anonymous, new BsyncPushRequest<FixtureDoc>([operation]))).Outcomes.Single();

        Assert.AreEqual(BsyncPushOutcomeKind.Accepted, first.Kind, first.ErrorCode);
        Assert.AreEqual((BsyncPushOutcomeKind.Accepted, true, first.Version), (resent.Kind, resent.IsDuplicate, resent.Version));
    }

    [TestMethod(DisplayName = "§4.2: over HTTP a push is read as the collection's serializer reads it: deeper documents, comments and trailing commas are accepted, and a resend replays")]
    [DataRow("deep")]
    [DataRow("comments")]
    public async Task HttpPushIsReadWithTheSerializersOptions(string content)
    {
        var server = Server();
        await using var app = await StartAsync(server);
        using var client = app.GetTestServer().CreateClient();
        var body = content switch
        {
            "deep" => Push("o1", Document("d1", Nested(100))),
            _ => Push("o1", Document("d1", """[1, 2, /* a comment */ 3,]""")).Replace("\"title\":\"t\",", "\"title\":\"t\", // a comment\n", StringComparison.Ordinal),
        };

        var (status, first) = await SendAsync(client, "sync/collections/docs/push", body);
        var (_, resent) = await SendAsync(client, "sync/collections/docs/push", body);

        Assert.AreEqual(HttpStatusCode.OK, status, first);
        Assert.AreEqual("accepted", Outcome(first).GetProperty("kind").GetString());
        Assert.IsTrue(Outcome(resent).GetProperty("duplicate").GetBoolean());
        Assert.AreEqual(1, server.HighestVersion);
    }

    [TestMethod(DisplayName = "§4.2: content kept as raw JSON with a lone surrogate in a member name or string is refused for its operation only, on its own route and in a batch")]
    [DataRow("sync/collections/docs/push", "\"\\ud800x\":1")]
    [DataRow("sync/collections/docs/push", "\"a\":{\"b\\udc00\":2}")]
    [DataRow("sync/collections/docs/push", "\"a\":\"\\ud800\"")]
    [DataRow("group/push", "\"\\ud800x\":1")]
    public async Task LoneSurrogateContentIsRefusedPerOperation(string route, string members)
    {
        // The name is not valid UTF-16 once unescaped: it was canonicalized only by throwing, which failed the whole request,
        // and no reference serializer can write it back, so the operation can never be stored.
        var server = Server();
        await using var app = await StartAsync(server);
        using var client = app.GetTestServer().CreateClient();
        var operations = "{\"operations\":["
            + $$"""{"operationId":"o1","documentId":"good","baseVersion":null,"document":{{Document("good", "1")}}},"""
            + $$"""{"operationId":"o2","documentId":"bad","baseVersion":null,"document":{{Document("bad", "{" + members + "}")}}}"""
            + "]}";
        var batch = route == "group/push";

        var (status, answer) = await SendAsync(client, route, batch ? "{\"collections\":{\"docs\":" + operations + "}}" : operations);
        var (_, again) = await SendAsync(client, route, batch ? "{\"collections\":{\"docs\":" + operations + "}}" : operations);

        JsonElement Outcomes(string body)
        {
            var root = JsonDocument.Parse(body).RootElement;
            return batch ? root.GetProperty("results").GetProperty("docs").GetProperty("result").GetProperty("outcomes") : root.GetProperty("outcomes");
        }

        Assert.AreEqual(HttpStatusCode.OK, status, answer);
        Assert.AreEqual("accepted", Outcomes(answer)[0].GetProperty("kind").GetString(), answer);
        Assert.AreEqual(BsyncPushErrorCodes.Invalid, Outcomes(answer)[1].GetProperty("errorCode").GetString(), answer);
        Assert.IsTrue(Outcomes(again)[0].GetProperty("duplicate").GetBoolean(), again);
        Assert.AreEqual(BsyncPushErrorCodes.Invalid, Outcomes(again)[1].GetProperty("errorCode").GetString(), again);
        Assert.AreEqual(1, server.HighestVersion);
    }

    [TestMethod(DisplayName = "§4.2 C3: a push batch is read as deep as its collections' serializers read, nested in the batch")]
    public async Task PushBatchIsReadWithTheSerializersDepth()
    {
        var server = Server();
        await using var app = await StartAsync(server);
        using var client = app.GetTestServer().CreateClient();

        var (status, answer) = await SendAsync(client, "group/push", "{\"collections\":{\"docs\":" + Push("o1", Document("d1", Nested(100))) + "}}");

        Assert.AreEqual(HttpStatusCode.OK, status, answer);
        using var json = JsonDocument.Parse(answer, new JsonDocumentOptions { MaxDepth = 256 });
        var part = json.RootElement.GetProperty("results").GetProperty("docs");
        Assert.AreEqual(200, part.GetProperty("status").GetInt32(), answer);
        Assert.AreEqual("accepted", part.GetProperty("result").GetProperty("outcomes")[0].GetProperty("kind").GetString());
    }

    [TestMethod(DisplayName = "§4.2: with a serializer without a depth limit the endpoints map, a push nested deeper than the server can write is refused with 400 on its route and in a batch, and one within it is accepted")]
    public async Task UnlimitedDepthSerializerIsReadUpToTheWritableDepth()
    {
        // MaxDepth int.MaxValue: the batch adds two levels, which overflowed at startup; and a push nested 200,000 levels deep
        // was read in full and canonicalized by recursion, which overflowed the stack and ended the process.
        var unlimited = new FixtureJsonContext(new JsonSerializerOptions { MaxDepth = int.MaxValue, PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
        var server = Server(unlimited);
        await using var app = await StartAsync(server, unlimited);
        using var client = app.GetTestServer().CreateClient();
        var deep = Push("o1", Document("d1", Nested(200_000)));

        var (status, answer) = await SendAsync(client, "sync/collections/docs/push", deep);
        var (batchStatus, batchAnswer) = await SendAsync(client, "group/push", "{\"collections\":{\"docs\":" + deep + "}}");
        var (within, withinAnswer) = await SendAsync(client, "sync/collections/docs/push", Push("o2", Document("d1", Nested(900))));

        Assert.AreEqual(HttpStatusCode.BadRequest, status, answer);
        StringAssert.Contains(answer, BsyncErrorCodes.InvalidRequest);
        Assert.AreEqual(HttpStatusCode.BadRequest, batchStatus, batchAnswer);
        StringAssert.Contains(batchAnswer, BsyncErrorCodes.InvalidRequest);
        Assert.AreEqual(HttpStatusCode.OK, within, withinAnswer);
        Assert.AreEqual("accepted", JsonDocument.Parse(withinAnswer, new JsonDocumentOptions { MaxDepth = 1000 }).RootElement.GetProperty("outcomes")[0].GetProperty("kind").GetString());
        Assert.AreEqual(1, server.HighestVersion);
    }

    [TestMethod(DisplayName = "§4.2: the canonical form of a document nested far deeper than a small thread stack could recurse is written in full, members still ordered at every level")]
    public void CanonicalFormOfADeepDocumentNeedsNoStack()
    {
        const int Depth = 50_000;
        var nested = string.Concat(Enumerable.Repeat("{\"b\":1,\"a\":[", Depth)) + string.Concat(Enumerable.Repeat("]}", Depth));
        var json = Encoding.UTF8.GetBytes(nested);
        byte[]? canonical = null;
        Exception? thrown = null;

        // A thread of 256 KB: recursion of 2 frames per level overflowed it after a few thousand levels.
        var thread = new Thread(() =>
        {
            try
            {
                canonical = BsyncCanonicalJson.ToArray(json, new JsonDocumentOptions { MaxDepth = int.MaxValue });
            }
            catch (Exception error)
            {
                thrown = error;
            }
        }, maxStackSize: 256 * 1024);
        thread.Start();
        thread.Join();

        Assert.IsNull(thrown, thrown?.ToString());
        var expected = string.Concat(Enumerable.Repeat("{\"a\":[", Depth)) + string.Concat(Enumerable.Repeat("],\"b\":1}", Depth));
        Assert.AreEqual(expected, Encoding.UTF8.GetString(canonical!));
        Assert.AreEqual(BsyncCanonicalJson.MaxDepth + 2, BsyncCanonicalJson.DocumentOptions(new JsonSerializerOptions { MaxDepth = int.MaxValue }, extraDepth: 2).MaxDepth);
    }

    private static JsonElement Outcome(string answer) => JsonDocument.Parse(answer, new JsonDocumentOptions { MaxDepth = 256 }).RootElement.GetProperty("outcomes")[0];

    private static async Task<(HttpStatusCode Status, string Body)> SendAsync(HttpClient client, string path, string body)
    {
        using var message = new HttpRequestMessage(HttpMethod.Post, path) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        message.Headers.Add("Bsync-Protocol", "1");
        message.Headers.Add("Bsync-Schema", SchemaId);
        using var response = await client.SendAsync(message);
        return (response.StatusCode, await response.Content.ReadAsStringAsync());
    }

    private static async Task<WebApplication> StartAsync(BsyncInMemorySyncServer<FixtureDoc> server, FixtureJsonContext? context = null)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        var app = builder.Build();
        var json = BsyncJsonTypes<FixtureDoc>.From(context ?? Context);
        BsyncEndpointOptions Options() => new()
        {
            SupportedSchemas = new HashSet<string>([SchemaId], StringComparer.Ordinal),
            ResolveScope = BsyncEndpointOptions.SharedScope(),
            AllowAnonymous = true,
        };
        app.MapBitBsyncCollection("docs", server, json, Options());
        app.MapBitBsyncCollections(Options(), group => group.Add("docs", server, json), prefix: "group");
        await app.StartAsync();
        return app;
    }

    private static async Task<IBsyncAuthority<FixtureDoc>> EntityFrameworkAsync(EntityFrameworkSqliteFile file)
    {
        await file.CreateTablesAsync();
        return await BsyncEntityFrameworkSyncAuthority<FixtureDoc, BsyncTablesDb>.CreateAsync(new BsyncEntityFrameworkSyncAuthorityOptions<FixtureDoc, BsyncTablesDb>
        {
            CreateContext = file.Create,
            DocumentType = Context.FixtureDoc,
            PhysicalClock = new ManualClock(1000),
        });
    }
}
