using Bit.Bsync.Samples.Core;
using Microsoft.Extensions.Logging;

namespace Bit.Bsync.Samples.Maui;

public static class MauiProgram
{
    /// <summary>Command line: <c>--server URL --data DIR</c>, and for automated checks <c>--smoke RESULT-FILE --text TEXT</c>.</summary>
    public static (Uri Server, string Data, string? Smoke, string? Text) Settings { get; private set; }

    public static MauiApp CreateMauiApp()
    {
        var args = Environment.GetCommandLineArgs();
        string? Value(string name) => args.SkipWhile(a => a != name).Skip(1).FirstOrDefault();
        // The Android emulator reaches the development machine's localhost at 10.0.2.2.
        var server = Value("--server") ?? (OperatingSystem.IsAndroid() ? "http://10.0.2.2:5000/" : "http://localhost:5000/");
        Settings = (new Uri(server.EndsWith('/') ? server : server + "/"), Value("--data") ?? Path.Combine(FileSystem.AppDataDirectory, "replica"), Value("--smoke"), Value("--text"));
        Directory.CreateDirectory(Settings.Data);

        var builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<App>();
        builder.Services.AddMauiBlazorWebView();

        // Background sync (docs/guide.md, "Background sync in an existing MAUI app"); the platform bootstrap starts it.
        builder.Services.AddSingleton(services => new NotesBackgroundSync(Settings.Data, CreateSessionOptions, services.GetService<ILoggerFactory>()));
#if ANDROID
        builder.Logging.AddProvider(new LogcatLoggerProvider());
#endif

        // The same recipe as the WPF sample: a SQLite replica per account, replicated over HTTP by one session.
        builder.Services.AddLocalSyncCollection<Note>(services =>
        {
            var background = services.GetRequiredService<NotesBackgroundSync>();
            var options = CreateSessionOptions();
            return (options with
            {
                // Opening an account in the foreground registers it for background runs; background runs never do.
                OpenReplica = async (account, cancellationToken) =>
                {
                    await background.RegisterAsync(account, cancellationToken);
                    return await options.OpenReplica(account, cancellationToken);
                },
                LiveHints = true,
                Interval = TimeSpan.FromSeconds(10),
                MaxBackoff = TimeSpan.FromSeconds(10),

                // Native lifecycle (ADR-007, task G1): sync when the network returns; no replication while the app is in the
                // background (background runs take over there); resuming syncs at once.
            }).UseMauiLifecycle();
        });

        return builder.Build();
    }

    /// <summary>The notes session: the UI's session and every background run build their own from these options.</summary>
    private static BsyncSessionOptions<Note> CreateSessionOptions() => new()
    {
        Host = "native",
        Cloner = BsyncDocumentCloner.Json(NotesJson.Default.Note),
        OpenReplica = async (account, cancellationToken) =>
        {
            var store = await BsyncSqliteLocalStore<Note>.OpenAsync(
                new BsyncSqliteLocalStoreOptions { DataSource = ReplicaPath(account), Collection = "notes" },
                NotesJson.Default.Note,
                cancellationToken);
            var identity = await store.GetReplicaIdentityAsync(cancellationToken);
            return new BsyncLocalReplica<Note>(store, identity.Incarnation);
        },
        CreateTransport = _ => new BsyncHttpSyncTransport<Note>(
            new HttpClient { BaseAddress = Settings.Server },
            new BsyncHttpSyncTransportOptions { Collection = "notes", SchemaId = NotesJson.SchemaId },
            BsyncJsonTypes<Note>.From(NotesJson.Default)),
        DeleteReplica = (account, cancellationToken) => BsyncSqliteStorePool.DeleteDatabaseAsync(ReplicaPath(account), cancellationToken),
    };

    private static string ReplicaPath(string account) => Path.Combine(Settings.Data, $"notes-{account}.db");
}
