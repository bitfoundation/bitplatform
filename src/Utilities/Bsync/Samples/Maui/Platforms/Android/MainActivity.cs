using Android;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Bit.Bsync.Samples.Core;
using Microsoft.Extensions.DependencyInjection;

namespace Bit.Bsync.Samples.Maui;

[Activity(Name = "com.bsync.samples.notes.MainActivity", Theme = "@style/Maui.SplashTheme", MainLauncher = true, LaunchMode = LaunchMode.SingleTop,
    ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
public sealed class MainActivity : MauiAppCompatActivity
{
    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        // The foreground-service notification of long-running sync needs this permission on Android 13 and later.
        if (OperatingSystem.IsAndroidVersionAtLeast(33) && CheckSelfPermission(Manifest.Permission.PostNotifications) != Permission.Granted)
            RequestPermissions([Manifest.Permission.PostNotifications], 0);
        _ = AutomateAsync(Intent);
    }

    protected override void OnNewIntent(Intent? intent)
    {
        base.OnNewIntent(intent);
        _ = AutomateAsync(intent);
    }

    /// <summary>
    /// Automation hooks for the emulator qualification (docs/guide.md, "Background sync in an existing MAUI app"), the
    /// Android counterpart of the Windows --smoke mode: <c>adb shell am start -n com.bsync.samples.notes/com.bsync.samples.notes.MainActivity</c>
    /// with <c>--es bsync.note TEXT</c> (save a note through the UI's collection), <c>--ei bsync.priority N</c> (the
    /// priority of later background requests) or <c>--ez bsync.delete true</c> (delete this device's data of the account).
    /// </summary>
    private static async Task AutomateAsync(Intent? intent)
    {
        if (intent?.Extras is null) return;
        try
        {
            var services = IPlatformApplication.Current!.Services;
            if (intent.HasExtra("bsync.priority"))
            {
                NotesBackgroundSync.Priority = intent.GetIntExtra("bsync.priority", 0);
                NotesBackgroundSync.Log($"automation: priority {NotesBackgroundSync.Priority}");
            }

            if (intent.GetStringExtra("bsync.note") is { Length: > 0 } text)
            {
                var result = await services.GetRequiredService<IBsyncCollection<Note>>().SaveAsync(new Note { Text = text });
                NotesBackgroundSync.Log($"automation: saved note '{text}' ({result.Confirmation})");
            }

            if (intent.GetBooleanExtra("bsync.delete", false))
            {
                var session = services.GetRequiredService<BsyncSession<Note>>();
                await services.GetRequiredService<NotesBackgroundSync>().DeleteAccountAsync(session, session.Account ?? "default");
            }
        }
        catch (Exception error)
        {
            NotesBackgroundSync.Log($"automation failed: {error.GetType().Name}: {error.Message}");
        }
        finally
        {
            intent.ReplaceExtras((Bundle?)null);
        }
    }
}
