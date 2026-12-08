using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

[TestClass]
public sealed class IntentRequestTests
{
    private static readonly BsyncIntentDefinition<CompleteWork> Complete = new("complete-work", 1, IntentTestJson.Default.CompleteWork);
    private static readonly BsyncIntentDefinition<AcknowledgeRevision> Acknowledge = new("acknowledge-revision", 2, IntentTestJson.Default.AcknowledgeRevision);

    [TestMethod]
    public void MutableInputsAreSnapshotsAndOnlyExplicitPayloadRegistrationsDecode()
    {
        var payload = new CompleteWork { Note = "first" };
        var dependencies = new[] { "attachment/one" };
        var request = Complete.Create("command", "work", "r3", payload, dependencies);
        payload.Note = "mutated"; dependencies[0] = "mutated";
        Assert.AreEqual("first", Complete.ReadPayload(request).Note);
        Assert.AreEqual("attachment/one", Assert.ContainsSingle(request.Prerequisites));
        Assert.ThrowsExactly<NotSupportedException>(() => ((IList<string>)request.Prerequisites)[0] = "changed");
        Assert.ThrowsExactly<InvalidOperationException>(() => Acknowledge.ReadPayload(request));
        var newer = new BsyncIntentRequest("command", Complete.Kind, 2, "work", "r3", request.PayloadJson);
        Assert.IsFalse(Complete.Matches(newer));
        Assert.ThrowsExactly<InvalidOperationException>(() => Complete.ReadPayload(newer));
    }

    [TestMethod]
    public void BoundedRequestsRejectMalformedOrAmbiguousIdentities()
    {
        Assert.ThrowsExactly<ArgumentException>(() => new BsyncIntentRequest("c", "kind", 1, "t", null, "[]"));
        Assert.ThrowsExactly<ArgumentException>(() => new BsyncIntentRequest("c", "kind", 1, "t", null, "{\"value\":\"" + new string('x', 65536) + "\"}"));
        Assert.ThrowsExactly<ArgumentException>(() => new BsyncIntentRequest("c", "kind", 1, "t", null, "{}", ["x", "x"]));
        Assert.ThrowsExactly<ArgumentException>(() => new BsyncIntentRequest("c", "System.Type, Assembly", 1, "t", null, "{}"));
        Assert.ThrowsExactly<System.Text.EncoderFallbackException>(() => new BsyncIntentRequest("\ud800", "kind", 1, "t", null, "{}"));
    }

    [TestMethod]
    public async Task TwoRequestKindsSurviveReplicaRestartAndRetainIndependentExecutionStatus()
    {
        var path = Path.Combine(Path.GetTempPath(), "bsync-intents-" + Guid.NewGuid().ToString("N") + ".db");
        try
        {
            var complete = Complete.Create("complete-1", "work-1", "v3", new() { Note = "done" });
            var acknowledge = Acknowledge.Create("ack-1", "document-1", "edition-5", new("edition-5"));
            await using (var session = new BsyncSession<IntentTestDocument>(new()
            {
                StartReplication = false,
                OpenReplica = async (_, ct) => new(await BsyncSqliteLocalStore<IntentTestDocument>.OpenAsync(new() { DataSource = path, Collection = "intents" }, IntentTestJson.Default.IntentTestDocument, ct), "test"),
                CreateTransport = _ => throw new InvalidOperationException("Offline intent creation must not open a transport."),
                Cloner = BsyncDocumentCloner.Json(IntentTestJson.Default.IntentTestDocument),
            }))
            {
                // Use the existing replica pending operation store, not an intent-specific outbox.
                var engine = await session.GetEngineAsync("account");
                await engine.WriteAsync(new() { Id = complete.CommandId, Request = complete });
                await engine.WriteAsync(new() { Id = acknowledge.CommandId, Request = acknowledge });
            }
            BsyncSqliteStorePool.Release(path);
            var store = await BsyncSqliteLocalStore<IntentTestDocument>.OpenAsync(new() { DataSource = path, Collection = "intents" }, IntentTestJson.Default.IntentTestDocument);
            {
                var pending = await store.GetPendingAsync(10);
                Assert.AreEqual(2, pending.Count);
                var first = await store.GetAsync("complete-1");
                var second = await store.GetAsync("ack-1");
                Assert.AreEqual("done", Complete.ReadPayload(first!.Current.Request!).Note);
                Assert.AreEqual("edition-5", Acknowledge.ReadPayload(second!.Current.Request!).Revision);
                var rejected = new BsyncIntentStatus(true, new(BsyncItemState.Synced), new("complete-1", 1, BsyncIntentExecutionState.Rejected, "permission-revoked"));
                Assert.IsTrue(rejected.LocallyPersisted);
                Assert.AreEqual(BsyncItemState.Synced, rejected.Transport!.State);
                Assert.AreEqual(BsyncIntentExecutionState.Rejected, rejected.Execution!.State);
                Assert.IsNull(new BsyncIntentStatus(true, new(BsyncItemState.Pending), null).Execution);
            }
        }
        finally
        {
            BsyncSqliteStorePool.Release(path);
            foreach (var suffix in new[] { "", "-wal", "-shm" }) File.Delete(path + suffix);
        }
    }
}

public sealed class CompleteWork { public string Note { get; set; } = ""; }
public sealed record AcknowledgeRevision(string Revision);
public sealed class IntentTestDocument : IBsyncEntity
{
    public string Id { get; set; } = "";
    public BsyncHlcTimestamp UpdatedAt { get; set; }
    public bool Deleted { get; set; }
    public BsyncIntentRequest? Request { get; set; }
}
[JsonSerializable(typeof(CompleteWork))]
[JsonSerializable(typeof(AcknowledgeRevision))]
[JsonSerializable(typeof(IntentTestDocument))]
internal partial class IntentTestJson : JsonSerializerContext;
