#if ANDROID
using System.Diagnostics.CodeAnalysis;
using Android.App;
using Android.Content;
using Android.Runtime;
using AndroidX.Work;

namespace Bit.Bsync;

/// <summary>
/// Background sync through Android WorkManager (E4): one unique request per account, with network and charging
/// constraints and exponential backoff. Timing and delivery belong to the OS. Set <see cref="BsyncBackgroundSyncRuntime.Current"/>
/// in <c>Application.OnCreate</c> so <see cref="BsyncSyncWorker"/> finds it after a process restart.
/// <para>
/// Long transfers: with <see cref="ForegroundNotification"/> set, requests with a priority of 1 or more run as long-running
/// work in a <c>dataSync</c> foreground service (a notification is shown) with a budget of
/// <see cref="ForegroundBudget"/> instead of 25 seconds, when Android allows a foreground service to start: on Android 12
/// and later only while the app is visible or has just left the foreground, so a run that starts later (a retry after its
/// backoff, a delayed constraint) runs as ordinary work with the 25-second budget. The app's manifest declares the permissions
/// <c>FOREGROUND_SERVICE</c>, <c>FOREGROUND_SERVICE_DATA_SYNC</c> and <c>POST_NOTIFICATIONS</c>, and the service
/// <c>androidx.work.impl.foreground.SystemForegroundService</c> with <c>android:foregroundServiceType="dataSync"</c>.
/// </para>
/// </summary>
/// <param name="context">An Android context (its application context is used).</param>
public sealed class BsyncWorkManagerScheduler(Context context) : IBsyncBackgroundWorkScheduler
{
    /// <summary>Network, deferral and charging constraints are honored.</summary>
    public BsyncBackgroundCapabilities Capabilities { get; } = new(true, true, true);

    /// <summary>
    /// Builds the notification of foreground (long-running) work; null keeps every request as ordinary deferrable work.
    /// Set it during application bootstrap. The notification needs a channel the app created.
    /// </summary>
    public static Func<Context, Notification>? ForegroundNotification { get; set; }

    /// <summary>The budget of one foreground run. Default 9 minutes (Android stops data-sync services after six hours a day).</summary>
    public static TimeSpan ForegroundBudget { get; set; } = TimeSpan.FromMinutes(9);

    /// <summary>Enqueues the account's unique work (an existing request is kept); acknowledges scheduling, not execution.</summary>

    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(BsyncSyncWorker))]
    public async Task<BsyncBackgroundWorkOutcome> ScheduleAsync(BsyncBackgroundWorkRequest request, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var constraints = new Constraints.Builder()
            .SetRequiredNetworkType((request.Constraints.RequiresNetwork ? NetworkType.Connected : NetworkType.NotRequired)!)
            .SetRequiresCharging(request.Constraints.RequiresCharging).Build();
        var data = new Data.Builder()
            .PutString("account", request.Account.StorageKey)
            .PutBoolean("foreground", request.Priority >= 1 && ForegroundNotification is not null)
            .Build();
        var work = new OneTimeWorkRequest.Builder(typeof(BsyncSyncWorker))
            .SetConstraints(constraints).SetInputData(data)
            .SetBackoffCriteria(BackoffPolicy.Exponential!, 30, Java.Util.Concurrent.TimeUnit.Seconds!).Build();
        // Joining the enqueue operation acknowledges scheduling, never execution. KEEP avoids cancellation storms.
        var operation = WorkManager.GetInstance(context.ApplicationContext!).EnqueueUniqueWork(
            "bsync/" + request.Account.StorageKey, ExistingWorkPolicy.Keep!, work);
        await Task.Run(() => operation.Result!.Get(), CancellationToken.None).ConfigureAwait(false);
        return BsyncBackgroundWorkOutcome.Scheduled;
    }

    /// <summary>Register in the account deletion callback before deleting its catalog, stores and keys.</summary>
    public async Task CancelAsync(BsyncAccountScope account, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var operation = WorkManager.GetInstance(context.ApplicationContext!).CancelUniqueWork("bsync/" + account.StorageKey);
        await Task.Run(() => operation.Result!.Get(), CancellationToken.None).ConfigureAwait(false);
    }
}
#endif
