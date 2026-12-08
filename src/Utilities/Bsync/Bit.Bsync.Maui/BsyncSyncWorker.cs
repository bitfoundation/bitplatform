#if ANDROID
using System.Diagnostics.CodeAnalysis;
using Android.App;
using Android.Content;
using Android.Runtime;
using AndroidX.Work;

namespace Bit.Bsync;

/// <summary>
/// The WorkManager worker that runs one account's work (E4). Its Java name is stable across versions because persisted
/// jobs reference it. Anything but completion (a locked key, a missing runtime, an error) asks WorkManager to retry with
/// backoff: locked-device deferral. The worker never throws: WorkManager fails a unique work whose worker throws, and a
/// failed work is never retried.
/// </summary>
[Register("dev.bsync.maui.BsyncSyncWorker")]
public sealed class BsyncSyncWorker : Worker
{
    private const int NotificationId = 0x6273; // "bs"
    private readonly CancellationTokenSource _stopped = new();

    /// <summary>Created by WorkManager.</summary>
    public BsyncSyncWorker(Context context, WorkerParameters parameters) : base(context, parameters) { }

    /// <inheritdoc />
    public override Result DoWork()
    {
        try
        {
            var runtime = BsyncBackgroundSyncRuntime.Current;
            var account = InputData?.GetString("account");
            if (runtime is null || account is null) return Result.InvokeRetry()!;
            var budget = TimeSpan.FromSeconds(25);
            if (InputData!.GetBoolean("foreground", false) && BsyncWorkManagerScheduler.ForegroundNotification is { } notification
                && TryRunInForeground(notification))
                budget = BsyncWorkManagerScheduler.ForegroundBudget;

            var outcome = runtime.RunAsync(account, budget, _stopped.Token).GetAwaiter().GetResult();
            return (outcome == BsyncBackgroundWorkOutcome.Completed ? Result.InvokeSuccess() : Result.InvokeRetry())!;
        }
        catch (Exception)
        {
            // The durable request stays pending; retrying keeps the OS work alive.
            return Result.InvokeRetry()!;
        }
    }

    // Long transfers run in a foreground service so the OS does not stop them after ten minutes of deferrable work. Android
    // 12 and later refuse to start one while the app is in the background (ForegroundServiceStartNotAllowedException, for
    // example on a retry after its backoff): the run then continues as ordinary work with the ordinary budget.
    private bool TryRunInForeground(Func<Context, Notification> notification)
    {
        try
        {
            var shown = notification(ApplicationContext!);
            var info = OperatingSystem.IsAndroidVersionAtLeast(29)
                ? new ForegroundInfo(NotificationId, shown, (int)Android.Content.PM.ForegroundService.TypeDataSync)
                : new ForegroundInfo(NotificationId, shown);
            SetForegroundAsync(info)!.Get();
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }
    /// <inheritdoc />
    public override void OnStopped()
    {
        try { _stopped.Cancel(); } catch (ObjectDisposedException) { }
        base.OnStopped();
    }
    /// <inheritdoc />
    protected override void Dispose(bool disposing) { if (disposing) _stopped.Dispose(); base.Dispose(disposing); }
}
#endif
