using Android.App;
using Android.Content;
using Android.Runtime;
using AndroidX.Core.App;
using Microsoft.Extensions.DependencyInjection;

namespace Bit.Bsync.Samples.Maui;

[Application]
public sealed class MainApplication(nint handle, JniHandleOwnership ownership) : MauiApplication(handle, ownership)
{
    private const string SyncChannel = "bsync-sync";

    protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp();

    /// <summary>
    /// Runs on every process start, also when WorkManager starts the process only to run BsyncSyncWorker (no activity).
    /// base.OnCreate builds the MAUI app and its services; the background runtime is configured right after, before
    /// WorkManager can deliver work to the worker.
    /// </summary>
    public override void OnCreate()
    {
        base.OnCreate();
        var scheduler = new BsyncWorkManagerScheduler(this);
        // Requests with priority 1 or more run as long-running work in WorkManager's dataSync foreground service.
        BsyncWorkManagerScheduler.ForegroundNotification = CreateSyncNotification;
        IPlatformApplication.Current!.Services.GetRequiredService<NotesBackgroundSync>().Start(scheduler, scheduler.CancelAsync);
    }

    private static Notification CreateSyncNotification(Context context)
    {
        if (OperatingSystem.IsAndroidVersionAtLeast(26)
            && context.GetSystemService(NotificationService) is NotificationManager manager && manager.GetNotificationChannel(SyncChannel) is null)
            manager.CreateNotificationChannel(new NotificationChannel(SyncChannel, "Sync", NotificationImportance.Low));
        return new NotificationCompat.Builder(context, SyncChannel)
            .SetContentTitle("Syncing notes")!
            .SetSmallIcon(Resource.Mipmap.appicon)!
            .SetOngoing(true)!
            .Build()!;
    }
}
