#if IOS || MACCATALYST
using BackgroundTasks;
using Foundation;

namespace Bit.Bsync;

/// <summary>
/// Background sync through <c>BGTaskScheduler</c> processing tasks on iOS and Mac Catalyst (E4). Call
/// <see cref="Register"/> during application launch (not when a page appears) and list <paramref name="identifier"/> in
/// <c>BGTaskSchedulerPermittedIdentifiers</c>. One application-wide task runs <see cref="BsyncBackgroundSyncRuntime.ReconcileAsync"/>
/// for every pending account; an expired or unfinished run is submitted again.
/// </summary>
/// <param name="identifier">The permitted task identifier.</param>
public sealed class BsyncProcessingTaskScheduler(string identifier) : IBsyncBackgroundWorkScheduler
{
    // This recipe does not promise per-account charging constraints within its application-wide job.
    /// <summary>Network constraints and deferral are honored; per-account charging constraints are not.</summary>
    public BsyncBackgroundCapabilities Capabilities { get; } = new(true, true, false);

    /// <summary>Registers the launch handler; returns false when the identifier is not permitted.</summary>
    public bool Register() => BGTaskScheduler.Shared.Register(identifier, null, task => _ = RunAsync(task));

    /// <summary>Submits the application-wide processing task; requests that require charging are unsupported.</summary>
    public Task<BsyncBackgroundWorkOutcome> ScheduleAsync(BsyncBackgroundWorkRequest request, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (request.Constraints.RequiresCharging) return Task.FromResult(BsyncBackgroundWorkOutcome.Unsupported);
        return SubmitAsync();
    }

    private Task<BsyncBackgroundWorkOutcome> SubmitAsync()
    {
        var request = new BGProcessingTaskRequest(identifier)
        {
            RequiresNetworkConnectivity = true,
            RequiresExternalPower = false,
            EarliestBeginDate = NSDate.FromTimeIntervalSinceNow(30),
        };
#if NET11_0_OR_GREATER
        // iOS and Mac Catalyst 27 obsolete the synchronous Submit: the completion handler reports every error condition.
        if (OperatingSystem.IsIOSVersionAtLeast(27) || OperatingSystem.IsMacCatalystVersionAtLeast(27))
        {
            var submitted = new TaskCompletionSource<BsyncBackgroundWorkOutcome>(TaskCreationOptions.RunContinuationsAsynchronously);
            BGTaskScheduler.Shared.Submit(request, error =>
            {
                submitted.TrySetResult(error is null ? BsyncBackgroundWorkOutcome.Scheduled : BsyncBackgroundWorkOutcome.DeferredByHost);
                error?.Dispose();
                request.Dispose();
            });
            return submitted.Task;
        }

#endif
        try
        {
#pragma warning disable CA1422 // Obsolete on iOS/Mac Catalyst 27 and later only, which take the branch above.
            var accepted = BGTaskScheduler.Shared.Submit(request, out var failure);
#pragma warning restore CA1422
            failure?.Dispose();
            return Task.FromResult(accepted ? BsyncBackgroundWorkOutcome.Scheduled : BsyncBackgroundWorkOutcome.DeferredByHost);
        }
        finally
        {
            request.Dispose();
        }
    }

    private async Task RunAsync(BGTask task)
    {
        using var expiration = new CancellationTokenSource();
        task.ExpirationHandler = () =>
        {
            try { expiration.Cancel(); } catch (ObjectDisposedException) { }
        };
        var complete = false;
        try
        {
            if (BsyncBackgroundSyncRuntime.Current is { } runtime)
                complete = await runtime.ReconcileAsync(TimeSpan.FromSeconds(25), expiration.Token).ConfigureAwait(false);
        }
        catch (Exception) { /* Durable requests stay pending; foreground reconciliation is always available. */ }
        finally
        {
            task.ExpirationHandler = null;
            var succeeded = complete && !expiration.IsCancellationRequested;
            task.SetTaskCompleted(succeeded);
            if (!succeeded)
            {
                try { _ = SubmitAsync(); }
                catch (Exception) { /* OS refusal leaves durable work for foreground reconciliation. */ }
            }
        }
    }
}
#endif
