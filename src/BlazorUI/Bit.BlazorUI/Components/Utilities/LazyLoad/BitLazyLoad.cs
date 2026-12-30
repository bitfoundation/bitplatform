using Microsoft.Extensions.Logging;

namespace Bit.BlazorUI;

/// <summary>
/// BitLazyLoad downloads the assemblies its content needs before it renders it, so a Blazor WebAssembly app fetches a heavy
/// package - Bit.BlazorUI.Extras.Chart, a library of the app's own - only on the pages that show it.
/// </summary>
/// <remarks>
/// <para>
/// The assemblies are the ones the app's project marks with <c>BlazorWebAssemblyLazyLoad</c>. The content is not rendered
/// until they are loaded, and <see cref="LoadingTemplate"/> is shown meanwhile. Where there is nothing to download - an
/// assembly that is not marked or is loaded already, an AOT build that skips the marks, Blazor Server, Blazor Hybrid, a
/// prerender - the content is rendered right away, so one markup serves every way an app is hosted and built.
/// </para>
/// <para>
/// Put the components of a lazy package, and the code using its types, in a component of their own and render that one as
/// the content: a type is loaded with the first code naming it, so a page with a field of a lazy type would need the
/// assembly before this component could fetch it. A type of the app that inherits or implements one of the package's is not
/// public, or is in a lazy library: the router reads every public type of the assemblies with pages as the app starts.
/// </para>
/// <para>
/// It renders no element of its own. To wait for the content to be scrolled to as well, put it in a <see cref="BitLazy"/>.
/// </para>
/// </remarks>
public partial class BitLazyLoad : ComponentBase, IDisposable
{
    private bool _loaded;
    private bool _disposed;
    private string[]? _names;
    private BitLazyLoadError? _error;



    [Inject] private IServiceProvider _services { get; set; } = default!;



    /// <summary>
    /// The names of the assemblies to load before the content is rendered, with or without their extension
    /// (<c>Bit.BlazorUI.Extras.Chart</c> or <c>Bit.BlazorUI.Extras.Chart.wasm</c>). They are downloaded together.
    /// </summary>
    [Parameter] public IEnumerable<string>? Assemblies { get; set; }

    /// <summary>
    /// The name of the one assembly to load before the content is rendered, loaded along with <see cref="Assemblies"/> where
    /// both are set.
    /// </summary>
    [Parameter] public string? Assembly { get; set; }

    /// <summary>
    /// The content that is rendered once the assemblies are loaded.
    /// </summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>
    /// The content shown when an assembly could not be loaded, given what failed and a way to try again. Without it nothing
    /// is shown; either way the failure is logged and <see cref="OnError"/> is raised.
    /// </summary>
    [Parameter] public RenderFragment<BitLazyLoadError>? ErrorTemplate { get; set; }

    /// <summary>
    /// The content shown while the assemblies are downloaded. Give it the size the content will have, so nothing under it
    /// moves when the content takes its place.
    /// </summary>
    [Parameter] public RenderFragment? LoadingTemplate { get; set; }

    /// <summary>
    /// The callback for when an assembly could not be loaded.
    /// </summary>
    [Parameter] public EventCallback<Exception> OnError { get; set; }

    /// <summary>
    /// The callback for when the assemblies are loaded and the content is about to be rendered, raised right away where there
    /// was nothing to download.
    /// </summary>
    [Parameter] public EventCallback OnLoaded { get; set; }



    /// <summary>
    /// Loads assemblies outside of any component, the way this one does: one that is loaded already, or has nothing to be
    /// downloaded from, completes right away.
    /// </summary>
    /// <param name="services">The app's services (<c>host.Services</c> in a WebAssembly app's Program.cs).</param>
    /// <param name="assemblies">The names of the assemblies, with or without their extension.</param>
    /// <remarks>
    /// A WebAssembly app whose pages are prerendered awaits it in Program.cs, before <c>RunAsync</c>, for the page it was
    /// opened at: the app then takes the prerendered page over with its content, rather than showing the
    /// <see cref="LoadingTemplate"/> over it until the download ends.
    /// </remarks>
    public static Task LoadAsync(IServiceProvider services, params string[] assemblies)
    {
        ArgumentNullException.ThrowIfNull(services);

        return BitLazyAssemblies.LoadAsync(services, BitLazyAssemblies.GetNames(null, assemblies));
    }



    public void Dispose()
    {
        _disposed = true;
        GC.SuppressFinalize(this);
    }



    protected override Task OnParametersSetAsync()
    {
        var names = BitLazyAssemblies.GetNames(Assembly, Assemblies);

        // A page rendering again hands the same names over, often in a list it just built.
        if (_names is not null && names.AsSpan().SequenceEqual(_names)) return Task.CompletedTask;

        return LoadAsync(names);
    }

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        // A region each, so the content is not taken for a loading template that changed.
        if (_loaded)
        {
            builder.OpenRegion(0);
            ChildContent?.Invoke(builder);
            builder.CloseRegion();
        }
        else if (_error is not null)
        {
            builder.OpenRegion(1);
            ErrorTemplate?.Invoke(_error)(builder);
            builder.CloseRegion();
        }
        else
        {
            builder.OpenRegion(2);
            LoadingTemplate?.Invoke(builder);
            builder.CloseRegion();
        }
    }



    private async Task LoadAsync(string[] names)
    {
        _names = names;
        _error = null;
        _loaded = false;

        try
        {
            // Completed already where every assembly is there, which renders the content in this very pass.
            await BitLazyAssemblies.LoadAsync(_services, names);
        }
        catch (Exception exception)
        {
            // Other assemblies were asked for meanwhile, or the component is gone: what this load came to says nothing now.
            if (_disposed || ReferenceEquals(_names, names) is false) return;

            _error = new BitLazyLoadError(exception, RetryAsync);

            (_services.GetService(typeof(ILoggerFactory)) as ILoggerFactory)?.CreateLogger<BitLazyLoad>()
                .LogError(exception, "BitLazyLoad could not load {Assemblies}.", string.Join(", ", names));

            await OnError.InvokeAsync(exception);

            return;
        }

        if (_disposed || ReferenceEquals(_names, names) is false) return;

        _loaded = true;

        await OnLoaded.InvokeAsync();
    }

    private Task RetryAsync() => InvokeAsync(async () =>
    {
        // Pressed twice, or once the assemblies changed: a load is under way, or there is nothing left to retry.
        if (_disposed || _error is null || _names is null) return;

        var load = LoadAsync([.. _names]);
        StateHasChanged();

        await load;

        if (_disposed is false) StateHasChanged();
    });
}
