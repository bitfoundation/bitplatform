using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

/// <summary>
/// Plan item B11: a coalesced renewal runs under its own cancellation, so one caller giving up neither cancels the
/// renewal the others wait for nor makes them fail; it is cancelled only when every caller gave up.
/// </summary>
[TestClass]
public sealed class CredentialRenewalCoalescingTests
{
    [TestMethod(DisplayName = "B11: the first caller cancelling does not cancel the renewal another caller waits for")]
    public async Task FirstCallerCancellingDoesNotCancelOthers()
    {
        var gate = new TaskCompletionSource();
        var observed = CancellationToken.None;
        var renew = BsyncCredentialRenewals.Coalesce(async (_, token) =>
        {
            observed = token;
            await gate.Task.WaitAsync(token);
            return BsyncCredentialRenewal.Renewed;
        });
        using var first = new CancellationTokenSource();

        var firstCall = renew("alice", first.Token);
        var secondCall = renew("alice", CancellationToken.None);
        first.Cancel();
        gate.SetResult();

        await Assert.ThrowsAsync<OperationCanceledException>(() => firstCall);
        Assert.AreEqual(BsyncCredentialRenewal.Renewed, await secondCall);
        Assert.IsFalse(observed.IsCancellationRequested);
    }

    [TestMethod(DisplayName = "B11: the shared renewal is cancelled once every caller gave up")]
    public async Task RenewalStopsWhenEveryCallerGaveUp()
    {
        var cancelled = new TaskCompletionSource();
        var renew = BsyncCredentialRenewals.Coalesce(async (_, token) =>
        {
            // Observe the cancellation where the renewal itself sees it, not with a disposable token registration:
            // CancelAsync runs the token's callbacks on the thread pool, so the cancelled delay can resume this method
            // and dispose such a registration before its callback ran, and the cancellation would never be observed.
            try
            {
                await Task.Delay(Timeout.Infinite, token);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                cancelled.TrySetResult();
                throw;
            }

            return BsyncCredentialRenewal.Renewed;
        });
        using var a = new CancellationTokenSource();
        using var b = new CancellationTokenSource();

        var first = renew("alice", a.Token);
        var second = renew("alice", b.Token);
        a.Cancel();
        await Task.Delay(50);
        Assert.IsFalse(cancelled.Task.IsCompleted);
        b.Cancel();

        await cancelled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await Assert.ThrowsAsync<OperationCanceledException>(() => first);
        await Assert.ThrowsAsync<OperationCanceledException>(() => second);
    }

    [TestMethod(DisplayName = "B11: a caller arriving after the others gave up starts a new renewal")]
    public async Task LateCallerStartsAgain()
    {
        var calls = 0;
        var renew = BsyncCredentialRenewals.Coalesce(async (_, token) =>
        {
            if (Interlocked.Increment(ref calls) == 1)
            {
                await Task.Delay(Timeout.Infinite, token);
            }

            return BsyncCredentialRenewal.Renewed;
        });
        using var early = new CancellationTokenSource();
        var abandoned = renew("alice", early.Token);
        early.Cancel();
        await Assert.ThrowsAsync<OperationCanceledException>(() => abandoned);

        Assert.AreEqual(BsyncCredentialRenewal.Renewed, await renew("alice", CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.AreEqual(2, calls);
    }
}
