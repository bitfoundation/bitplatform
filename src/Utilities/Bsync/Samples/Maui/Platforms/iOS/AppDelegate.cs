using Foundation;
using Microsoft.Extensions.DependencyInjection;
using UIKit;

namespace Bit.Bsync.Samples.Maui;

// Mirrored in Platforms/MacCatalyst/AppDelegate.cs.
[Register("AppDelegate")]
public sealed class AppDelegate : MauiUIApplicationDelegate
{
    /// <summary>Listed in Info.plist's BGTaskSchedulerPermittedIdentifiers.</summary>
    public const string SyncTaskIdentifier = "com.bsync.samples.notes.sync";

    protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp();

    /// <summary>
    /// The app's services exist once WillFinishLaunching has run. The background runtime is configured and the processing
    /// task registered before launch completes, on every launch, including one the system makes only to run the task.
    /// </summary>
    public override bool FinishedLaunching(UIApplication application, NSDictionary? launchOptions)
    {
        var scheduler = new BsyncProcessingTaskScheduler(SyncTaskIdentifier);
        IPlatformApplication.Current!.Services.GetRequiredService<NotesBackgroundSync>().Start(scheduler);
        if (!scheduler.Register()) NotesBackgroundSync.Log("the processing task identifier is not permitted (Info.plist)");
        return base.FinishedLaunching(application, launchOptions);
    }
}
