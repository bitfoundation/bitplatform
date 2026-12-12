using Microsoft.Extensions.DependencyInjection;

namespace Bit.Bsync.Samples.Maui.WinUI;

/// <summary>
/// Provides application-specific behavior to supplement the default Application class.
/// </summary>
public partial class App : MauiWinUIApplication
{
    /// <summary>
    /// Initializes the singleton application object.  This is the first line of authored code
    /// executed, and as such is the logical equivalent of main() or WinMain().
    /// </summary>
    public App()
    {
        this.InitializeComponent();
    }

    protected override MauiApp CreateMauiApp()
    {
        var app = MauiProgram.CreateMauiApp();
        // No OS scheduler on Windows: background requests stay pending until the next launch or resume reconciles them.
        app.Services.GetRequiredService<NotesBackgroundSync>().Start(scheduler: null);
        return app;
    }
}
