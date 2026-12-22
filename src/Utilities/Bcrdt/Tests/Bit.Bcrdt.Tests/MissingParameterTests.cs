using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.RenderTree;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.JSInterop;

namespace Bit.Bcrdt.Tests;

/// <summary>
/// No parameter of a component is required: a component left without the one it shows renders nothing, and
/// never throws.
/// </summary>
[TestClass]
public class MissingParameterTests
{
    [TestMethod]
    public async Task A_text_area_without_a_text_renders_nothing_and_touches_no_JavaScript()
    {
        await using var host = await Host.CreateAsync();

        int id = await host.RenderAsync<BcrdtTextArea>(new() { [nameof(BcrdtTextArea.Rows)] = 3 });

        Assert.AreEqual(0, host.FrameCount(id));
        Assert.IsEmpty(host.Errors);
        Assert.IsEmpty(host.Browser.Calls);
    }

    [TestMethod]
    public async Task A_text_area_whose_text_is_taken_away_releases_it_and_attaches_afresh_when_given_one_again()
    {
        await using var host = await Host.CreateAsync();
        using var doc = new BcrdtDocument();
        BcrdtText text = doc.GetText("body");

        int id = await host.RenderAsync<BcrdtTextArea>(new() { [nameof(BcrdtTextArea.Text)] = text });
        await WaitUntilAsync(() => host.Browser.Count("attach") == 1);

        await host.RerenderAsync(id, new() { [nameof(BcrdtTextArea.Text)] = null });

        Assert.AreEqual(0, host.FrameCount(id));
        Assert.AreEqual(1, host.Browser.Count("detach"), "the element is let go of before it leaves the page");

        await host.RerenderAsync(id, new() { [nameof(BcrdtTextArea.Text)] = text });
        await WaitUntilAsync(() => host.Browser.Count("attach") == 2);

        Assert.AreEqual(0, host.Browser.Count("reset"), "the new textarea is attached, not reset as if the module knew it");
        Assert.AreNotEqual(0, host.FrameCount(id));
        Assert.IsEmpty(host.Errors);
    }

    [TestMethod]
    public async Task A_text_area_whose_text_is_taken_away_while_it_attaches_releases_the_element_once_attached()
    {
        await using var host = await Host.CreateAsync();
        using var doc = new BcrdtDocument();
        BcrdtText text = doc.GetText("body");
        TaskCompletionSource attached = new(TaskCreationOptions.RunContinuationsAsynchronously);
        host.Browser.HeldAttach = attached.Task;

        int id = await host.RenderAsync<BcrdtTextArea>(new() { [nameof(BcrdtTextArea.Text)] = text });
        await WaitUntilAsync(() => host.Browser.Count("attach") == 1);

        await host.RerenderAsync(id, new() { [nameof(BcrdtTextArea.Text)] = null });
        Assert.AreEqual(0, host.FrameCount(id));

        attached.SetResult();
        await WaitUntilAsync(() => host.Browser.Count("detach") == 1);

        Assert.AreEqual(host.Browser.ElementOf("attach", 0), host.Browser.ElementOf("detach", 0), "the element attached late is the one let go of");
        Assert.IsEmpty(host.Errors);
    }

    [TestMethod]
    public async Task A_text_area_given_another_text_after_one_taken_away_mid_attach_releases_only_the_old_element()
    {
        await using var host = await Host.CreateAsync();
        using var doc = new BcrdtDocument();
        TaskCompletionSource attached = new(TaskCreationOptions.RunContinuationsAsynchronously);
        host.Browser.HeldAttach = attached.Task;

        int id = await host.RenderAsync<BcrdtTextArea>(new() { [nameof(BcrdtTextArea.Text)] = doc.GetText("first") });
        await WaitUntilAsync(() => host.Browser.Count("attach") == 1);

        await host.RerenderAsync(id, new() { [nameof(BcrdtTextArea.Text)] = null });
        await host.RerenderAsync(id, new() { [nameof(BcrdtTextArea.Text)] = doc.GetText("second") });

        attached.SetResult();
        await WaitUntilAsync(() => host.Browser.Count("attach") == 2);

        Assert.AreEqual(1, host.Browser.Count("detach"));
        Assert.AreEqual(host.Browser.ElementOf("attach", 0), host.Browser.ElementOf("detach", 0));
        Assert.AreNotEqual(host.Browser.ElementOf("attach", 0), host.Browser.ElementOf("attach", 1), "the new textarea is attached afresh");
        Assert.IsEmpty(host.Errors);
    }

    [TestMethod]
    public async Task A_presence_view_without_a_presence_renders_nothing()
    {
        await using var host = await Host.CreateAsync();

        int id = await host.RenderAsync<BcrdtPresenceView>(new() { [nameof(BcrdtPresenceView.Class)] = "people" });

        Assert.AreEqual(0, host.FrameCount(id));
        Assert.IsEmpty(host.Errors);
    }

    [TestMethod]
    public async Task A_scope_without_a_document_id_renders_nothing_and_opens_nothing()
    {
        await using var host = await Host.CreateAsync();
        RenderFragment loading = builder => builder.AddContent(0, "Loading");

        int id = await host.RenderAsync<BcrdtCollaborationScope>(new()
        {
            [nameof(BcrdtCollaborationScope.DocumentId)] = "",
            [nameof(BcrdtCollaborationScope.LoadingContent)] = loading,
        });

        Assert.AreEqual(0, host.FrameCount(id));
        Assert.IsEmpty(host.Errors);
        Assert.IsEmpty(host.Collaboration.OpenDocuments);
    }

    [TestMethod]
    public async Task A_scope_whose_document_id_is_taken_away_closes_its_document()
    {
        await using var host = await Host.CreateAsync();
        RenderFragment<BcrdtCollaborativeDocument> content = document => builder => builder.AddContent(0, document.Id);

        int id = await host.RenderAsync<BcrdtCollaborationScope>(new()
        {
            [nameof(BcrdtCollaborationScope.DocumentId)] = "notes",
            [nameof(BcrdtCollaborationScope.ChildContent)] = content,
        });
        Assert.HasCount(1, host.Collaboration.OpenDocuments);

        await host.RerenderAsync(id, new() { [nameof(BcrdtCollaborationScope.DocumentId)] = null });

        Assert.IsEmpty(host.Collaboration.OpenDocuments);
        Assert.AreEqual(0, host.FrameCount(id));
        Assert.IsEmpty(host.Errors);
    }

    [TestMethod]
    public async Task A_scope_without_child_content_still_opens_its_document()
    {
        await using var host = await Host.CreateAsync();

        await host.RenderAsync<BcrdtCollaborationScope>(new() { [nameof(BcrdtCollaborationScope.DocumentId)] = "notes" });

        Assert.HasCount(1, host.Collaboration.OpenDocuments);
        Assert.IsEmpty(host.Errors);
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        var elapsed = System.Diagnostics.Stopwatch.StartNew();
        while (!condition())
        {
            if (elapsed.Elapsed > TimeSpan.FromSeconds(10)) Assert.Fail("Timed out waiting for the control.");
            await Task.Delay(20);
        }
    }

    /// <summary>Records what the components ask of the browser, and answers nothing.</summary>
    private sealed class RecordingBrowser : IJSRuntime, IJSObjectReference
    {
        private readonly List<object?[]?> _arguments = [];

        public List<string> Calls { get; } = [];

        /// <summary>While set, every <c>attach</c> stays in flight until this completes.</summary>
        public Task? HeldAttach { get; set; }

        public int Count(string identifier)
        {
            lock (Calls) return Calls.Count(call => call == identifier);
        }

        /// <summary>The id of the element the <paramref name="index"/>th call to <paramref name="identifier"/> was given.</summary>
        public string? ElementOf(string identifier, int index)
        {
            lock (Calls)
            {
                return Calls.Select((call, i) => (call, i))
                    .Where(entry => entry.call == identifier)
                    .Select(entry => _arguments[entry.i] is [ElementReference element, ..] ? element.Id : null)
                    .ElementAt(index);
            }
        }

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) =>
            InvokeAsync<TValue>(identifier, CancellationToken.None, args);

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
        {
            lock (Calls)
            {
                Calls.Add(identifier);
                _arguments.Add(args);
            }

            if (identifier == "attach" && HeldAttach is { } held) return new(held.ContinueWith(_ => default(TValue)!, TaskScheduler.Default));

            return ValueTask.FromResult(identifier == "import" ? (TValue)(object)this : default!);
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    // Renders components outside Blazor, built from the render tree types on purpose: there is no other way to render a
    // component without a test library.
#pragma warning disable BL0006
    private sealed class Host : Renderer, IAsyncDisposable
    {
        private readonly ServiceProvider _services;
        private readonly AsyncServiceScope _scope;

        private Host(ServiceProvider services, AsyncServiceScope scope) : base(scope.ServiceProvider, NullLoggerFactory.Instance)
        {
            _services = services;
            _scope = scope;
        }

        public static Task<Host> CreateAsync()
        {
            RecordingBrowser browser = new();
            ServiceProvider services = new ServiceCollection().AddSingleton<IJSRuntime>(browser).AddBitBcrdtServices().BuildServiceProvider();
            return Task.FromResult(new Host(services, services.CreateAsyncScope()) { Browser = browser });
        }

        public RecordingBrowser Browser { get; private init; } = default!;

        public IBcrdtCollaborationService Collaboration => _scope.ServiceProvider.GetRequiredService<IBcrdtCollaborationService>();

        public List<Exception> Errors { get; } = [];

        public override Dispatcher Dispatcher { get; } = Dispatcher.CreateDefault();

        protected override RendererInfo RendererInfo { get; } = new("Test", isInteractive: true);

        public Task<int> RenderAsync<TComponent>(Dictionary<string, object?> parameters) where TComponent : IComponent =>
            Dispatcher.InvokeAsync(async () =>
            {
                int id = AssignRootComponentId(InstantiateComponent(typeof(TComponent)));
                await RenderRootComponentAsync(id, ParameterView.FromDictionary(parameters));
                return id;
            });

        public Task RerenderAsync(int id, Dictionary<string, object?> parameters) =>
            Dispatcher.InvokeAsync(() => RenderRootComponentAsync(id, ParameterView.FromDictionary(parameters)));

        public int FrameCount(int id) => Dispatcher.InvokeAsync(() => GetCurrentRenderTreeFrames(id).Count).GetAwaiter().GetResult();

        protected override void HandleException(Exception exception)
        {
            lock (Errors) Errors.Add(exception);
        }

        protected override Task UpdateDisplayAsync(in RenderBatch renderBatch) => Task.CompletedTask;

        public new async ValueTask DisposeAsync()
        {
            await Dispatcher.InvokeAsync(async () => await base.DisposeAsync());
            await _scope.DisposeAsync();
            await _services.DisposeAsync();
        }
    }
#pragma warning restore BL0006
}
