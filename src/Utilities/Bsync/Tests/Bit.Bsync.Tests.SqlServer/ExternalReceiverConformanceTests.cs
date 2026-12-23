using Bit.Bsync.Samples.Tasks.Server;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.SqlServer;

[TestClass]
public sealed class ExternalReceiverConformanceTests
{
    [TestMethod]
    public async Task ChangingReceiverAfterAnAttemptRequiresReconciliationWithoutSending()
    {
        await using var database = await SqlServerDatabase.CreateAsync();
        var outbox = new BsyncExternalEffectOutbox(database.ConnectionString); await outbox.InitializeAsync();
        await using (var connection = await database.OpenAsync())
        await using (var transaction = connection.BeginTransaction())
        {
            await BsyncExternalEffectOutbox.EnqueueAsync(connection, transaction, "scope", "command", "payload");
            await transaction.CommitAsync();
        }
        var first = new Receiver(true, false);
        await outbox.DrainAsync(first, (_, _, _, _, _) => Task.CompletedTask);
        await database.ExecuteAsync("UPDATE dbo.ExternalEffectOutbox SET RetryAt=NULL");
        var replacement = new Receiver(true, false) { Identity = "different-receiver" };
        BsyncExternalEffectOutcome? observed = null;
        await outbox.DrainAsync(replacement, (_, _, _, outcome, _) => { observed = outcome; return Task.CompletedTask; });
        Assert.AreEqual(BsyncExternalEffectOutcome.ReconciliationRequired, observed);
        Assert.AreEqual(0, replacement.Sends);
    }
    [TestMethod]
    [DataRow(true, false)]
    [DataRow(false, true)]
    [DataRow(false, false)]
    public async Task LostAcknowledgementRequiresDeduplicationLookupOrExplicitReconciliation(bool deduplicates, bool lookup)
    {
        await using var database = await SqlServerDatabase.CreateAsync();
        var outbox = new BsyncExternalEffectOutbox(database.ConnectionString); await outbox.InitializeAsync();
        await using (var connection = await database.OpenAsync())
        await using (var transaction = connection.BeginTransaction())
        {
            await BsyncExternalEffectOutbox.EnqueueAsync(connection, transaction, "authorized-scope", "command", "immutable payload");
            await transaction.CommitAsync();
        }
        var receiver = new Receiver(deduplicates, lookup);
        var outcomes = new List<BsyncExternalEffectOutcome>();
        await outbox.DrainAsync(receiver, (_, _, _, outcome, _) => { outcomes.Add(outcome); return Task.CompletedTask; });
        await database.ExecuteAsync("UPDATE dbo.ExternalEffectOutbox SET RetryAt=NULL");
        await outbox.DrainAsync(receiver, (_, _, _, outcome, _) => { outcomes.Add(outcome); return Task.CompletedTask; });
        Assert.AreEqual(1, receiver.Effects);
        Assert.AreEqual(deduplicates ? 2 : 1, receiver.Sends);
        Assert.AreEqual(deduplicates || lookup ? BsyncExternalEffectOutcome.Succeeded : BsyncExternalEffectOutcome.ReconciliationRequired, Assert.ContainsSingle(outcomes));
    }

    private sealed class Receiver(bool deduplicates, bool lookup) : IBsyncExternalEffectReceiver
    {
        public string Identity { get; init; } = "test-receiver-v1";
        public BsyncExternalReceiverCapabilities Capabilities { get; } = new(deduplicates, lookup);
        public int Sends { get; private set; }
        public int Effects { get; private set; }
        public Task<bool> AuthorizeAsync(BsyncExternalEffect effect, CancellationToken cancellationToken) => Task.FromResult(true);
        public Task<BsyncExternalEffectStatus> LookupAsync(BsyncExternalEffect effect, CancellationToken cancellationToken) => Task.FromResult(Effects > 0 ? BsyncExternalEffectStatus.Succeeded : BsyncExternalEffectStatus.NotExecuted);
        public Task<BsyncExternalEffectOutcome> SendAsync(BsyncExternalEffect effect, CancellationToken cancellationToken)
        {
            Sends++;
            if (!deduplicates || Effects == 0) Effects++;
            if (Sends == 1) throw new IOException("Receiver committed; acknowledgement lost.");
            return Task.FromResult(BsyncExternalEffectOutcome.Succeeded);
        }
    }
}
