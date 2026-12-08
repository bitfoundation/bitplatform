using Bit.Bsync.Samples.Tasks.Server;
using Microsoft.Data.SqlClient;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.SqlServer;

[TestClass]
public sealed class ExternalEffectOutboxTests
{
    private SqlServerDatabase _database = null!;
    private BsyncExternalEffectOutbox _outbox = null!;
    [TestInitialize]
    public async Task InitializeAsync()
    {
        _database = await SqlServerDatabase.CreateAsync();
        _outbox = new(_database.ConnectionString);
        await _outbox.InitializeAsync();
        await _database.ExecuteAsync("CREATE TABLE dbo.EffectResults(Id nvarchar(256) NOT NULL, State int NOT NULL)");
    }
    [TestCleanup]
    public async Task DisposeAsync() => await _database.DisposeAsync();
    private async Task Enqueue(string id = "command", string payload = "{}", bool commit = true)
    {
        await using var connection = await _database.OpenAsync();
        await using var transaction = connection.BeginTransaction();
        await BsyncExternalEffectOutbox.EnqueueAsync(connection, transaction, "scope", id, payload);
        if (commit) await transaction.CommitAsync();
    }
    private static async Task Publish(SqlConnection connection, SqlTransaction transaction, BsyncExternalEffect effect, BsyncExternalEffectOutcome outcome, CancellationToken ct)
    {
        await using var command = new SqlCommand("INSERT dbo.EffectResults VALUES(@id,@state)", connection, transaction);
        command.Parameters.AddWithValue("@id", effect.CommandId); command.Parameters.AddWithValue("@state", (int)outcome);
        await command.ExecuteNonQueryAsync(ct);
    }

    [TestMethod]
    public async Task EnqueueRollsBackAndIdentityRemainsImmutableAfterCompletion()
    {
        await Enqueue(commit: false);
        Assert.AreEqual(0, await _database.ScalarAsync("SELECT COUNT(*) FROM dbo.ExternalEffectOutbox"));
        await Enqueue(); await Enqueue();
        Assert.AreEqual(1, await _outbox.DrainAsync((_, _) => Task.FromResult(BsyncExternalEffectOutcome.Succeeded), Publish));
        await Enqueue();
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => Enqueue(payload: "changed"));
        var resent = 0;
        Assert.AreEqual(0, await _outbox.DrainAsync((_, _) => { resent++; return Task.FromResult(BsyncExternalEffectOutcome.Succeeded); }, Publish));
        Assert.AreEqual(0, resent);
        Assert.AreEqual(1, await _database.ScalarAsync("SELECT COUNT(*) FROM dbo.EffectResults"));
    }

    [TestMethod]
    public async Task LostReceiverReplyRepeatsStableKeyAndResultFailureRollsBackAcknowledgement()
    {
        await Enqueue();
        var effects = new HashSet<string>();
        var sends = 0;
        Task<BsyncExternalEffectOutcome> Send(BsyncExternalEffect effect, CancellationToken _)
        {
            effects.Add(effect.IdempotencyKey); sends++;
            if (sends == 1) throw new IOException("Receiver committed but reply was lost.");
            return Task.FromResult(BsyncExternalEffectOutcome.Succeeded);
        }
        Assert.AreEqual(0, await _outbox.DrainAsync(Send, Publish));
        await _database.ExecuteAsync("UPDATE dbo.ExternalEffectOutbox SET RetryAt=NULL");
        Assert.AreEqual(0, await _outbox.DrainAsync(Send, async (c, t, e, o, ct) => { await Publish(c, t, e, o, ct); throw new IOException("Before result commit."); }));
        Assert.AreEqual(0, await _database.ScalarAsync("SELECT COUNT(*) FROM dbo.EffectResults"));
        await _database.ExecuteAsync("UPDATE dbo.ExternalEffectOutbox SET RetryAt=NULL");
        Assert.AreEqual(1, await _outbox.DrainAsync(Send, Publish));
        Assert.AreEqual(3, sends); Assert.ContainsSingle(effects);
        Assert.AreEqual(1, await _database.ScalarAsync("SELECT COUNT(*) FROM dbo.EffectResults"));
    }

    [TestMethod]
    public async Task ExpiredDispatcherCannotPublishOrAcknowledgeSuccessorResult()
    {
        await Enqueue();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        string? firstKey = null;
        var first = _outbox.DrainAsync(async (effect, _) =>
        {
            firstKey = effect.IdempotencyKey; entered.SetResult(); await release.Task;
            return BsyncExternalEffectOutcome.Succeeded;
        }, Publish);
        await entered.Task;
        try
        {
            var stolen = 0;
            Assert.AreEqual(0, await new BsyncExternalEffectOutbox(_database.ConnectionString).DrainAsync((_, _) => { stolen++; return Task.FromResult(BsyncExternalEffectOutcome.Succeeded); }, Publish));
            Assert.AreEqual(0, stolen);
            await _database.ExecuteAsync("UPDATE dbo.ExternalEffectOutbox SET LeaseUntil='2000-01-01'");
            Assert.AreEqual(1, await new BsyncExternalEffectOutbox(_database.ConnectionString).DrainAsync((effect, _) =>
            {
                Assert.AreEqual(firstKey, effect.IdempotencyKey);
                return Task.FromResult(BsyncExternalEffectOutcome.Rejected);
            }, Publish));
        }
        finally { release.SetResult(); }
        Assert.AreEqual(0, await first);
        Assert.AreEqual(1, await _database.ScalarAsync("SELECT COUNT(*) FROM dbo.EffectResults"));
        Assert.AreEqual((int)BsyncExternalEffectOutcome.Rejected, await _database.ScalarAsync("SELECT State FROM dbo.EffectResults"));
    }

    [TestMethod]
    public async Task PoisonRequestsDoNotBlockOtherWorkAndCaseDistinctIdsHaveDifferentKeys()
    {
        await Enqueue("a"); await Enqueue("A");
        var keys = new HashSet<string>();
        for (var attempt = 0; attempt < 5; attempt++)
        {
            await _outbox.DrainAsync((effect, _) =>
            {
                keys.Add(effect.IdempotencyKey);
                return Task.FromResult(effect.CommandId == "a" ? BsyncExternalEffectOutcome.RetryLater : BsyncExternalEffectOutcome.Succeeded);
            }, Publish);
            await _database.ExecuteAsync("UPDATE dbo.ExternalEffectOutbox SET RetryAt=NULL");
        }
        Assert.AreEqual(2, keys.Count);
        Assert.AreEqual(1, await _database.ScalarAsync("SELECT COUNT(*) FROM dbo.ExternalEffectOutbox WHERE State='quarantined'"));
        Assert.AreEqual(1, await _database.ScalarAsync("SELECT COUNT(*) FROM dbo.EffectResults"));
        var resent = 0;
        Assert.AreEqual(0, await _outbox.DrainAsync((_, _) => { resent++; return Task.FromResult(BsyncExternalEffectOutcome.Succeeded); }, Publish));
        Assert.AreEqual(0, resent);
    }
}
