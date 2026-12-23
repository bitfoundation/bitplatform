using System.Text.Json;
using Bit.Bsync.Tests.TestSupport;
using Microsoft.Data.Sqlite;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.Sqlite;

/// <summary>
/// Replicas written by published 0.1.0 and 0.2.0 packages open with the current store and preserve durable work.
/// </summary>
[TestClass]
public sealed class PublishedSchemaMigrationTests : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"bsync-v010-{Guid.NewGuid():N}.db");

    public void Dispose()
    {
        BsyncSqliteStorePool.Release(_path);
        File.Delete(_path);
    }

    private Task<BsyncSqliteLocalStore<FixtureDoc>> OpenAsync() =>
        BsyncSqliteLocalStore<FixtureDoc>.OpenAsync(new BsyncSqliteLocalStoreOptions { DataSource = _path, Collection = "fixtures" }, FixtureJsonContext.Default.FixtureDoc);

    private async Task<Dictionary<string, string?>> OperationIdsAsync()
    {
        await using var connection = new SqliteConnection($"Data Source={_path};Pooling=False");
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT id, pending_id FROM bs_records";
        var ids = new Dictionary<string, string?>(StringComparer.Ordinal);
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            ids[reader.GetString(0)] = reader.IsDBNull(1) ? null : reader.GetString(1);
        }

        return ids;
    }

    [TestMethod(DisplayName = "Published replicas preserve pending work, conflicts, rejections, groups and unknown members")]
    [DataRow("0.1.0")]
    [DataRow("0.2.0")]
    [DataRow("0.4.0")]
    public async Task UpgradesAndKeepsEverything(string version)
    {
        File.Copy(Path.Combine(AppContext.BaseDirectory, "Fixtures", $"replica-{version}.db"), _path);
        var before = await OperationIdsAsync();
        var store = await OpenAsync();
        var cursor = await store.GetCursorAsync();

        var pending = (await store.GetAsync("pending"))!;
        var kept = (await store.GetAsync("kept"))!;
        var rejected = (await store.GetAsync("rejected"))!;
        var g1 = (await store.GetAsync("g1"))!;
        var colour = (await store.GetAsync("colour"))!;

        Assert.AreEqual(BsyncSqliteLocalStore<FixtureDoc>.SchemaVersion, await UserVersionAsync());
        Assert.IsNotNull(cursor.Checkpoint.Value);
        Assert.AreEqual((true, before["pending"]), (pending.IsDirty, pending.Pending!.OperationId));
        Assert.AreSequenceEqual(["a", "b"], pending.Current.Tags);
        Assert.AreEqual(("theirs", "mine"), (kept.Conflict!.Server.Title, kept.Conflict.Local.Title));
        Assert.AreEqual("title-forbidden", rejected.Rejection!.ErrorCode);
        Assert.AreEqual(2, g1.Group!.Members.Count);
        Assert.AreEqual("teal", colour.Current.Unknown!["colour"].GetString()); // a member this application does not know
        Assert.AreEqual(12.5m, colour.Current.Amount);
        Assert.AreEqual(4, await store.CountDirtyAsync());
        Assert.AreEqual(new BsyncIssueCounts(1, 1, 0), await store.CountIssuesAsync());

        // The prepared operations go out unchanged: same ids, the group together, the unknown member kept.
        var transport = new Recording(cursor.Checkpoint);
        var engine = new BsyncEngine<FixtureDoc>(store, new JsonWireTransport<FixtureDoc>(transport, FixtureJsonContext.Default), new BsyncHybridLogicalClock("device-010"), BsyncDocumentCloner.Json(FixtureJsonContext.Default.FixtureDoc));
        var result = await engine.SyncAsync();

        var sent = transport.Pushes.SelectMany(p => p.Operations).ToDictionary(o => o.DocumentId);
        Assert.IsFalse(result.ResetPerformed);
        Assert.AreSequenceEqual(["g1", "g2", "pending"], sent.Keys.Order());
        Assert.AreEqual(before["pending"], sent["pending"].OperationId);
        Assert.AreEqual((before["g1"], before["g2"]), (sent["g1"].OperationId, sent["g2"].OperationId));
        Assert.ContainsSingle(p => p.Operations.Any(o => o.DocumentId == "g1") && p.Operations.Any(o => o.DocumentId == "g2"), transport.Pushes);
        Assert.AreEqual("amber", sent["pending"].Document.Unknown!["colour"].GetString());
        Assert.AreEqual("title-forbidden", (await store.GetAsync("rejected"))!.Rejection!.ErrorCode); // still parked
        Assert.IsNotNull((await store.GetAsync("kept"))!.Conflict); // still kept for the user
    }

    private async Task<long> UserVersionAsync()
    {
        await using var connection = new SqliteConnection($"Data Source={_path};Pooling=False");
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA user_version";
        return (long)(await command.ExecuteScalarAsync())!;
    }

    /// <summary>A server stand-in: answers pulls at the replica's checkpoint (nothing new) and accepts every push.</summary>
    private sealed class Recording(BsyncCheckpoint checkpoint) : IBsyncTransport<FixtureDoc>
    {
        private long _version = 100;

        public List<BsyncPushRequest<FixtureDoc>> Pushes { get; } = [];

        public Task<BsyncPullResult<FixtureDoc>> PullAsync(BsyncPullRequest request, CancellationToken cancellationToken = default) =>
            Task.FromResult(new BsyncPullResult<FixtureDoc>([], request.Since.Value is null ? checkpoint : request.Since, false) { Features = [BsyncFeatures.Groups] });

        public Task<BsyncPushResult<FixtureDoc>> PushAsync(BsyncPushRequest<FixtureDoc> request, CancellationToken cancellationToken = default)
        {
            Pushes.Add(request);
            return Task.FromResult(new BsyncPushResult<FixtureDoc>([.. request.Operations.Select(o => BsyncPushOutcome<FixtureDoc>.Accepted(o.OperationId, ++_version, o.Document))]));
        }

        public IAsyncEnumerable<BsyncStreamEvent<FixtureDoc>> StreamAsync(BsyncCheckpoint since, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
