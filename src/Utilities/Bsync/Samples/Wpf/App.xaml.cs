using System.IO;
using System.Net.Http;
using System.Windows;
using Bit.Bsync.Samples.Core;
using Microsoft.Extensions.DependencyInjection;

namespace Bit.Bsync.Samples.Wpf;

/// <summary>
/// A native host: the replica is a SQLite file under the user's local app data (or <c>--data</c>), replicated over HTTP
/// to the notes server (<c>--server</c>, default http://localhost:5000). Sync pauses while the window is minimized.
/// </summary>
public partial class App : Application
{
    public static IServiceProvider Services { get; private set; } = null!;

    public static Options Settings { get; private set; } = new(new Uri("http://localhost:5000/"), DefaultDataDirectory(), null, "online", null);

    protected override void OnStartup(StartupEventArgs e)
    {
        Settings = Options.Parse(e.Args);
        Directory.CreateDirectory(Settings.DataDirectory);

        var services = new ServiceCollection();
        services.AddWpfBlazorWebView();
        services.AddSingleton<IContentLibraryFactory>(new NativeContentLibraryFactory(Settings.DataDirectory));
        services.AddLocalSyncCollection<Note>(_ => new BsyncSessionOptions<Note>
        {
            Host = "native",
            Cloner = BsyncDocumentCloner.Json(NotesJson.Default.Note),
            OpenReplica = async (account, cancellationToken) =>
            {
                var store = await BsyncSqliteLocalStore<Note>.OpenAsync(
                    new BsyncSqliteLocalStoreOptions { DataSource = Path.Combine(Settings.DataDirectory, $"notes-{account}.db"), Collection = "notes" },
                    NotesJson.Default.Note,
                    cancellationToken);
                var identity = await store.GetReplicaIdentityAsync(cancellationToken);
                return new BsyncLocalReplica<Note>(store, identity.Incarnation);
            },
            CreateTransport = _ => new BsyncHttpSyncTransport<Note>(
                new HttpClient { BaseAddress = Settings.Server },
                new BsyncHttpSyncTransportOptions { Collection = "notes", SchemaId = NotesJson.SchemaId },
                BsyncJsonTypes<Note>.From(NotesJson.Default)),
            LiveHints = true,
            Interval = TimeSpan.FromSeconds(10),
            MaxBackoff = TimeSpan.FromSeconds(10),
        });
        Services = services.BuildServiceProvider();

        base.OnStartup(e);
        new MainWindow().Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        // The session is IAsyncDisposable only; the window already stopped it, so this completes at once.
        (Services as IAsyncDisposable)?.DisposeAsync().AsTask().GetAwaiter().GetResult();
        base.OnExit(e);
    }

    // The folder keeps the sample's former project name, so replicas written before the rename stay where they were.
    private static string DefaultDataDirectory() =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Bit.Bsync.Samples.Hybrid.Wpf");

    /// <summary>
    /// Command line: <c>--server URL --data DIR</c>, and for automated checks <c>--smoke RESULT-FILE --step online|offline|resume --text TEXT</c>.
    /// </summary>
    public sealed record Options(Uri Server, string DataDirectory, string? SmokeResult, string SmokeStep, string? SmokeText)
    {
        public static Options Parse(string[] args)
        {
            string? Value(string name) => args.SkipWhile(a => a != name).Skip(1).FirstOrDefault();
            var server = Value("--server") is { } url ? new Uri(url.EndsWith('/') ? url : url + "/") : new Uri("http://localhost:5000/");
            return new Options(server, Value("--data") ?? DefaultDataDirectory(), Value("--smoke"), Value("--step") ?? "online", Value("--text"));
        }
    }
}
