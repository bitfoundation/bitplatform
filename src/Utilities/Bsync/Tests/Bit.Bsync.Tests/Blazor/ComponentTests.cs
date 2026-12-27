using System.Text.Json;
using System.Text.Json.Serialization;
using Bit.Bsync.Tests.TestSupport;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Infrastructure;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.Blazor;

[JsonSerializable(typeof(List<Note>))]
internal sealed partial class NoteListJson : JsonSerializerContext;

/// <summary>D6: the Blazor building blocks render through the injected collection in any render mode.</summary>
[TestClass]
public sealed class ComponentTests
{
    private readonly InMemorySyncServerRef _server = new(new BsyncInMemorySyncServer<Note>(NoteJson.ServerOptions(
        BsyncSystemPhysicalClock.Instance,
        validator: (_, operation, _) => operation.Document.Title == "bad" ? "refused" : null)));
    private BsyncSession<Note> _session = null!;
    private BsyncLocalSyncCollection<Note> _notes = null!;

    [TestInitialize]

    public Task InitializeAsync()
    {
        _session = new BsyncSession<Note>(new BsyncSessionOptions<Note>
        {
            OpenReplica = (_, _) => Task.FromResult(new BsyncLocalReplica<Note>(new BsyncInMemoryLocalStore<Note>(NoteJson.Clone), "node")),
            CreateTransport = _ => new BsyncInProcessTransport<Note>(_server.Server),
            Cloner = NoteJson.Clone,
            Interval = TimeSpan.FromHours(1),
        });
        _notes = new BsyncLocalSyncCollection<Note>(_session, _ => Task.FromResult("account"));
        return Task.CompletedTask;
    }

    [TestCleanup]

    public async Task DisposeAsync() => await _session.DisposeAsync();

    private async Task<string> RenderAsync(RenderFragment fragment, Dictionary<string, byte[]>? persisted = null)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IBsyncCollection<Note>>(_notes);
        services.AddSingleton<ComponentStatePersistenceManager>();
        services.AddSingleton(sp => sp.GetRequiredService<ComponentStatePersistenceManager>().State);
        await using var provider = services.BuildServiceProvider();
        if (persisted is not null)
        {
            await provider.GetRequiredService<ComponentStatePersistenceManager>().RestoreStateAsync(new Store(persisted));
        }

        await using var renderer = new HtmlRenderer(provider, provider.GetRequiredService<ILoggerFactory>());
        return await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var output = await renderer.RenderComponentAsync<Host>(ParameterView.FromDictionary(new Dictionary<string, object?> { [nameof(Host.Content)] = fragment }));
            await output.QuiescenceTask;
            return output.ToHtmlString();
        });
    }

    [TestMethod(DisplayName = "D6: BsyncLiveQueryView renders the query's results through its template")]
    public async Task LiveQueryViewRendersResults()
    {
        await _notes.SaveAsync(new Note { Id = "a1", Title = "apple" });
        await _notes.SaveAsync(new Note { Id = "b1", Title = "banana" });

        var html = await RenderAsync(builder =>
        {
            builder.OpenComponent<BsyncLiveQueryView<Note>>(0);
            builder.AddComponentParameter(1, nameof(BsyncLiveQueryView<Note>.Query), new BsyncQuery<Note> { Where = n => n.Title.StartsWith('a') });
            builder.AddComponentParameter(2, nameof(BsyncLiveQueryView<Note>.ChildContent), (RenderFragment<IReadOnlyList<Note>>)(notes => list => list.AddContent(0, string.Join(",", notes.Select(n => n.Title)))));
            builder.CloseComponent();
        });

        Assert.AreEqual("apple", html);
    }

    [TestMethod(DisplayName = "D6: results handed over from prerendering show at once while the local replica is still empty")]
    public async Task PrerenderedResultsAreHandedOver()
    {
        var prerendered = JsonSerializer.Serialize(new List<Note> { new() { Id = "s1", Title = "from the server" } }, NoteListJson.Default.ListNote);

        var html = await RenderAsync(
            builder =>
            {
                builder.OpenComponent<BsyncLiveQueryView<Note>>(0);
                builder.AddComponentParameter(1, nameof(BsyncLiveQueryView<Note>.PersistKey), "notes");
                builder.AddComponentParameter(2, nameof(BsyncLiveQueryView<Note>.PersistAs), NoteListJson.Default.ListNote);
                builder.AddComponentParameter(3, nameof(BsyncLiveQueryView<Note>.ChildContent), (RenderFragment<IReadOnlyList<Note>>)(notes => list => list.AddContent(0, string.Join(",", notes.Select(n => n.Title)))));
                builder.CloseComponent();
            },
            new Dictionary<string, byte[]> { ["notes"] = JsonSerializer.SerializeToUtf8Bytes(prerendered) });

        Assert.AreEqual("from the server", html); // not an empty flash
    }

    [TestMethod(DisplayName = "D6: BsyncStatusProvider cascades the collection's status")]
    public async Task StatusIsCascaded()
    {
        var html = await RenderAsync(builder =>
        {
            builder.OpenComponent<BsyncStatusProvider<Note>>(0);
            builder.AddComponentParameter(1, nameof(BsyncStatusProvider<Note>.ChildContent), (RenderFragment)(inner =>
            {
                inner.OpenComponent<StatusProbe>(0);
                inner.CloseComponent();
            }));
            builder.CloseComponent();
        });

        Assert.AreEqual(_notes.Status.State.ToString(), html);
    }

    [TestMethod(DisplayName = "#16054: BsyncIssueList and BsyncDiagnosticsPanel render while the replica is locked")]
    public async Task ComponentsRenderWhileLocked()
    {
        await _session.DisposeAsync();
        _session = new BsyncSession<Note>(new BsyncSessionOptions<Note>
        {
            OpenReplica = (_, _) => throw new BsyncReplicaKeyUnavailableException(locked: true),
            CreateTransport = _ => new BsyncInProcessTransport<Note>(_server.Server),
            Cloner = NoteJson.Clone,
        });
        _notes = new BsyncLocalSyncCollection<Note>(_session, _ => Task.FromResult("account"));

        Assert.Contains("nothing to settle", await RenderAsync(builder =>
        {
            builder.OpenComponent<BsyncIssueList<Note>>(0);
            builder.AddComponentParameter(1, nameof(BsyncIssueList<Note>.Empty), (RenderFragment)(b => b.AddContent(0, "nothing to settle")));
            builder.CloseComponent();
        }));
        Assert.Contains("Locked", await RenderAsync(builder =>
        {
            builder.OpenComponent<BsyncDiagnosticsPanel<Note>>(0);
            builder.CloseComponent();
        }));
    }

    [TestMethod(DisplayName = "D6: BsyncIssueList shows Empty without issues and one item per rejected change")]
    public async Task IssuesAreListed()
    {
        RenderFragment list = builder =>
        {
            builder.OpenComponent<BsyncIssueList<Note>>(0);
            builder.AddComponentParameter(1, nameof(BsyncIssueList<Note>.ItemTemplate), (RenderFragment<BsyncIssueItem<Note>>)(item => b => b.AddContent(0, $"[{item.Issue.Id}:{item.Issue.Kind}]")));
            builder.AddComponentParameter(2, nameof(BsyncIssueList<Note>.Empty), (RenderFragment)(b => b.AddContent(0, "nothing to settle")));
            builder.CloseComponent();
        };

        Assert.AreEqual("nothing to settle", await RenderAsync(list));

        await _notes.SaveAsync(new Note { Id = "r1", Title = "bad" });
        var engine = await _session.GetEngineAsync("account");
        await engine.SyncAsync();

        Assert.AreEqual("[r1:Rejected]", await RenderAsync(list));
    }

    [TestMethod(DisplayName = "O3: the diagnostics panel shows the status and the issues with their actions")]
    public async Task DiagnosticsPanelRenders()
    {
        await _notes.SaveAsync(new Note { Id = "r1", Title = "bad" });
        await (await _session.GetEngineAsync("account")).SyncAsync();

        var html = await RenderAsync(builder =>
        {
            builder.OpenComponent<BsyncDiagnosticsPanel<Note>>(0);
            builder.CloseComponent();
        });

        Assert.Contains("<dt>Rejected</dt><dd>", html);
        Assert.Contains("Rejected: r1 (refused)", html);
        Assert.Contains(">Retry</button>", html);
        Assert.Contains(">Revert</button>", html);
    }

    [TestMethod(DisplayName = "O3: the report view reads an exported offline diagnostic report, and refuses other text")]
    public async Task DiagnosticReportViewRenders()
    {
        var json = await BsyncOfflineDiagnosticExport.ExportJsonAsync(new BsyncInMemoryOrchestrationStore());

        var report = await RenderAsync(builder =>
        {
            builder.OpenComponent<BsyncOfflineDiagnosticReportView>(0);
            builder.AddComponentParameter(1, nameof(BsyncOfflineDiagnosticReportView.Json), json);
            builder.CloseComponent();
        });
        var garbage = await RenderAsync(builder =>
        {
            builder.OpenComponent<BsyncOfflineDiagnosticReportView>(0);
            builder.AddComponentParameter(1, nameof(BsyncOfflineDiagnosticReportView.Json), "{not a report");
            builder.CloseComponent();
        });

        Assert.Contains("records scanned", report);
        Assert.Contains("Not a diagnostic report.", garbage);
    }

    private sealed class Host : ComponentBase
    {
        [Parameter]
        public RenderFragment? Content { get; set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder) => builder.AddContent(0, Content);
    }

    private sealed class StatusProbe : ComponentBase
    {
        [CascadingParameter]
        public BsyncStatus? Status { get; set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder) => builder.AddContent(0, Status?.State.ToString());
    }

    private sealed class Store(Dictionary<string, byte[]> state) : IPersistentComponentStateStore
    {
        public Task<IDictionary<string, byte[]>> GetPersistedStateAsync() => Task.FromResult<IDictionary<string, byte[]>>(state);

        public Task PersistStateAsync(IReadOnlyDictionary<string, byte[]> state) => Task.CompletedTask;
    }
}
