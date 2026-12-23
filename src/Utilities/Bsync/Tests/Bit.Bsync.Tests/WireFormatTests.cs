using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;
using Bit.Bsync.Tests.TestSupport;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

/// <summary>Round-trips the normative wire fixtures and rejects the invalid ones (Phase 2, ADR-011).</summary>
[TestClass]
public sealed class WireFormatTests
{
    private static readonly string FixtureRoot = Path.Combine(AppContext.BaseDirectory, "fixtures");

    public static TestRows<string> Valid() => Files("valid");

    public static TestRows<string> Invalid() => Files("invalid");

    [TestMethod(DisplayName = "I17 I12: valid fixtures round-trip byte-for-byte in meaning")]
    [DynamicData(nameof(Valid))]
    public void ValidFixturesRoundTrip(string name)
    {
        var original = File.ReadAllText(Path.Combine(FixtureRoot, "valid", name));
        var typeInfo = TypeInfoFor(name);

        var value = JsonSerializer.Deserialize(original, typeInfo);
        var written = JsonSerializer.Serialize(value, typeInfo);

        Assert.IsTrue(
            JsonNode.DeepEquals(JsonNode.Parse(original), JsonNode.Parse(written)),
            $"Round trip changed {name}:\n{written}");
    }

    [TestMethod(DisplayName = "I09: invalid fixtures are refused")]
    [DynamicData(nameof(Invalid))]
    public void InvalidFixturesAreRefused(string name)
    {
        var json = File.ReadAllText(Path.Combine(FixtureRoot, "invalid", name));
        Assert.ThrowsExactly<JsonException>(() => JsonSerializer.Deserialize(json, TypeInfoFor(name)));
    }

    [TestMethod(DisplayName = "I12: 64-bit versions, non-ASCII ids, unknown fields and every outcome kind decode exactly")]
    public void DecodedValues()
    {
        var page = Read<BsyncPullResult<FixtureDoc>>("pull-response.page.json");
        Assert.AreEqual(9_007_199_254_740_993L, page.Changes[0].Version);
        Assert.AreEqual("ノート-😀", page.Changes[0].Document.Id);
        Assert.AreEqual(12345678901234567.89m, page.Changes[0].Document.Amount);
        Assert.AreEqual(new BsyncHlcTimestamp(1_790_000_000_000, 0, "device-a"), page.Changes[0].Document.UpdatedAt);
        Assert.IsTrue(page.Changes[0].Document.Unknown!.ContainsKey("colour"));
        Assert.IsTrue(page.Changes[1].Document.Deleted);
        Assert.IsTrue(page.HasMore);

        var start = Read<BsyncPullRequest>("pull-request.start.json");
        Assert.IsTrue(start.Since.IsStart);

        var push = Read<BsyncPushRequest<FixtureDoc>>("push-request.json");
        Assert.IsNull(push.Operations[0].BaseVersion);
        Assert.AreEqual(9_007_199_254_740_993L, push.Operations[1].BaseVersion);

        var result = Read<BsyncPushResult<FixtureDoc>>("push-response.json");
        Assert.AreSequenceEqual(
            [BsyncPushOutcomeKind.Accepted, BsyncPushOutcomeKind.Conflict, BsyncPushOutcomeKind.Rejected, BsyncPushOutcomeKind.RetryLater, BsyncPushOutcomeKind.Accepted],
            result.Outcomes.Select(o => o.Kind));
        Assert.IsTrue(result.Outcomes[4].IsDuplicate);
        Assert.IsFalse(result.Outcomes[0].IsDuplicate);
        Assert.IsNull(result.Outcomes[2].Document);
    }

    [TestMethod(DisplayName = "I17: unknown envelope members are ignored (forward compatibility)")]
    public void UnknownEnvelopeMembersIgnored()
    {
        const string json = """{ "outcomes": [ { "operationId": "o", "kind": "retry-later", "errorCode": "unavailable", "retryAfterMs": 500 } ], "serverTime": "x" }""";
        var result = JsonSerializer.Deserialize(json, FixtureJsonContext.Default.BsyncPushResultFixtureDoc)!;
        Assert.AreEqual(BsyncPushOutcomeKind.RetryLater, result.Outcomes.Single().Kind);
    }

    [TestMethod(DisplayName = "I17: unknown document fields survive a local edit and push")]
    public void UnknownFieldsSurviveEdit()
    {
        var page = Read<BsyncPullResult<FixtureDoc>>("pull-response.page.json");
        var doc = page.Changes[0].Document;
        doc.Title = "edited";

        var op = new BsyncPushOperation<FixtureDoc>("op", doc.Id, page.Changes[0].Version, doc);
        var json = JsonSerializer.Serialize(new BsyncPushRequest<FixtureDoc>([op]), FixtureJsonContext.Default.BsyncPushRequestFixtureDoc);

        Assert.Contains("\"colour\"", json);
        Assert.Contains("\"baseVersion\":\"9007199254740993\"", json);
    }

    [TestMethod(DisplayName = "T11 I04 I20: engines converge when every message crosses the JSON wire encoding")]
    public async Task EngineTrafficRoundTripsThroughJson()
    {
        var server = InMemorySyncServerRef.Create();
        var a = new TestReplica(server, "a", transport: t => new JsonWireTransport<Note>(t, NoteJsonContext.Default));
        var b = new TestReplica(server, "b", transport: t => new JsonWireTransport<Note>(t, NoteJsonContext.Default));

        await a.Engine.WriteAsync(new Note { Id = "ノート-😀", Title = "hello" });
        a.Transport.LoseResponses = 1;
        await Assert.ThrowsExactlyAsync<InjectedFaultException>(() => a.Engine.SyncAsync());
        Assert.IsTrue((await a.Engine.SyncAsync()).IsComplete);
        await b.Engine.SyncAsync();
        await b.Engine.DeleteAsync("ノート-😀");
        await b.Engine.SyncAsync();
        await a.Engine.SyncAsync();

        Assert.IsTrue((await a.RecordAsync("ノート-😀")).Current.Deleted);
        Assert.AreEqual(2, server.Server.ReceiptCount);
    }

    private static T Read<T>(string name) =>
        (T)JsonSerializer.Deserialize(File.ReadAllText(Path.Combine(FixtureRoot, "valid", name)), TypeInfoFor(name))!;

    private static JsonTypeInfo TypeInfoFor(string name) => name.Split('.')[0] switch
    {
        "pull-request" => FixtureJsonContext.Default.BsyncPullRequest,
        "pull-response" => FixtureJsonContext.Default.BsyncPullResultFixtureDoc,
        "push-request" => FixtureJsonContext.Default.BsyncPushRequestFixtureDoc,
        "push-response" => FixtureJsonContext.Default.BsyncPushResultFixtureDoc,
        var other => throw new InvalidOperationException($"Unknown fixture type '{other}'."),
    };

    private static TestRows<string> Files(string folder)
    {
        var data = new TestRows<string>();
        foreach (var file in Directory.GetFiles(Path.Combine(FixtureRoot, folder), "*.json").Order(StringComparer.Ordinal))
        {
            data.Add(Path.GetFileName(file));
        }

        return data;
    }
}
