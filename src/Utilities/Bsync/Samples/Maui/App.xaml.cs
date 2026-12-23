using Bit.Bsync.Samples.Core;

namespace Bit.Bsync.Samples.Maui;

public partial class App : Application
{
    private readonly BsyncSession<Note> _notes;
    private readonly NotesBackgroundSync _background;

    public App(BsyncSession<Note> notes, NotesBackgroundSync background)
    {
        _notes = notes;
        _background = background;
        InitializeComponent();
    }

    // The session pauses and resumes with this window through MauiSync (MauiProgram: UseMauiLifecycle).
    protected override Window CreateWindow(IActivationState? activationState)
    {
        var window = new Window(new MainPage()) { Title = "Bsync notes (MAUI)" };
        // Leaving the foreground with unsynced writes requests a background run; launch and resume reconcile durable
        // requests in the foreground, since OS delivery is never guaranteed.
        window.Stopped += (_, _) => _ = _background.RequestPendingAsync(_notes);
        window.Created += (_, _) => _ = _background.ReconcileAsync();
        window.Resumed += (_, _) => _ = _background.ReconcileAsync();
        return window;
    }
}
