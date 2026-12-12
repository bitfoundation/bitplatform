using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.JSInterop;

namespace Bit.Bsync.Tests.BrowserHost;

public static partial class Harness
{
    [JSInvokable(nameof(PublishedMigration))]
    public static async Task<string> PublishedMigration(string databaseName, string originalRecords)
    {
        using var original = JsonDocument.Parse(originalRecords);
        var ids = original.RootElement.EnumerateArray().ToDictionary(row => row.GetProperty("id").GetString()!,
            row => row.TryGetProperty("pendingId", out var id) ? id.GetString() : null);
        await using var store = await BsyncIndexedDbLocalStore<MigrationDocument>.OpenAsync(_js,
            new() { DatabaseName = databaseName, Collection = "fixtures" }, MigrationJson.Default.MigrationDocument);
        var pending = (await store.GetAsync("pending"))!;
        var kept = (await store.GetAsync("kept"))!;
        var rejected = (await store.GetAsync("rejected"))!;
        var group = (await store.GetAsync("g1"))!;
        var colour = (await store.GetAsync("colour"))!;
        var cursor = await store.GetCursorAsync();
        if (cursor.Checkpoint.Value is null || !pending.IsDirty || pending.Pending?.OperationId != ids["pending"]
            || kept.Conflict?.Server.Title != "theirs" || kept.Conflict.Local.Title != "mine"
            || rejected.Rejection?.ErrorCode != "title-forbidden" || group.Group?.Members.Count != 2
            || colour.Current.Unknown?["colour"].GetString() != "teal" || colour.Current.Amount != 12.5m
            || await store.CountDirtyAsync() != 4 || await ((IBsyncLocalStore<MigrationDocument>)store).CountIssuesAsync() != new BsyncIssueCounts(1, 1, 0))
            throw new InvalidDataException("Published store state was not preserved.");
        var transport = new MigrationTransport(cursor.Checkpoint);
        var engine = new BsyncEngine<MigrationDocument>(store, transport, new BsyncHybridLogicalClock("migration-current"),
            BsyncDocumentCloner.Json(MigrationJson.Default.MigrationDocument));
        await engine.SyncAsync();
        var sent = transport.Pushes.SelectMany(request => request.Operations).ToDictionary(operation => operation.DocumentId);
        if (!sent.Keys.Order().SequenceEqual(new[] { "g1", "g2", "pending" })
            || sent.Any(pair => pair.Value.OperationId != ids[pair.Key])
            || !transport.Pushes.Any(request => request.Operations.Count(operation => operation.DocumentId is "g1" or "g2") == 2)
            || sent["pending"].Document.Unknown?["colour"].GetString() != "amber"
            || (await store.GetAsync("rejected"))!.Rejection?.ErrorCode != "title-forbidden"
            || (await store.GetAsync("kept"))!.Conflict is null)
            throw new InvalidDataException("Published pending operations changed during transmission.");
        return "ok";
    }

    private sealed class MigrationTransport(BsyncCheckpoint checkpoint) : IBsyncTransport<MigrationDocument>
    {
        private long _version = 100;
        public List<BsyncPushRequest<MigrationDocument>> Pushes { get; } = [];
        public Task<BsyncPullResult<MigrationDocument>> PullAsync(BsyncPullRequest request, CancellationToken cancellationToken = default) =>
            Task.FromResult(new BsyncPullResult<MigrationDocument>([], request.Since.Value is null ? checkpoint : request.Since, false) { Features = [BsyncFeatures.Groups] });
        public Task<BsyncPushResult<MigrationDocument>> PushAsync(BsyncPushRequest<MigrationDocument> request, CancellationToken cancellationToken = default)
        {
            Pushes.Add(request);
            return Task.FromResult(new BsyncPushResult<MigrationDocument>([.. request.Operations.Select(operation =>
                BsyncPushOutcome<MigrationDocument>.Accepted(operation.OperationId, ++_version, operation.Document))]));
        }
        public IAsyncEnumerable<BsyncStreamEvent<MigrationDocument>> StreamAsync(BsyncCheckpoint since, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}

public sealed class MigrationDocument : IBsyncEntity
{
    public string Id { get; set; } = "";
    public BsyncHlcTimestamp UpdatedAt { get; set; }
    public bool Deleted { get; set; }
    public string? Title { get; set; }
    public decimal Amount { get; set; }
    [JsonExtensionData] public Dictionary<string, JsonElement>? Unknown { get; set; }
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(MigrationDocument))]
internal sealed partial class MigrationJson : JsonSerializerContext;
