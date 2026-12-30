namespace Bit.BlazorUI;

/// <summary>
/// The base class of the Bit.BlazorUI.AI components: a <see cref="BitComponentBase"/> that also knows the AI options in
/// force, their string table, and how to re-render at most once per frame interval.
/// </summary>
/// <remarks>
/// The re-render helper is the reason this class exists. Streaming raises change events far faster than a browser can
/// paint, and calling <c>StateHasChanged</c> on each one is the single easiest way to make an AI chat UI feel slow.
/// Derived components call <see cref="RequestRender"/> instead, which collapses any number of requests into one render
/// per <see cref="BitAiUiOptions.RenderInterval"/>.
/// </remarks>
public abstract class BitAiComponentBase : BitComponentBase
{
    // The clock this component last asked for a render on (see BitAiFrameClock): its scope's, for its interval.
    private BitAiFrameClock? _frameClock;
    private BitAiUiOptions? _registeredOptions;
    private BitAiRendererRegistry? _registeredRenderers;
    // What the registration gives this component, by service type: looked up once each, a miss as well as a hit.
    private Dictionary<Type, object?>? _registeredServices;



    /// <summary>
    /// The AI options cascaded by the nearest <see cref="BitAiOptionsProvider"/>, if any.
    /// </summary>
    [CascadingParameter] public BitAiUiOptions? CascadedOptions { get; set; }

    /// <summary>
    /// The renderer registry cascaded to this component (a <c>CascadingValue</c> of a <see cref="BitAiRendererRegistry"/>),
    /// if any.
    /// </summary>
    /// <remarks>
    /// The registered registry is app-wide - one instance for every user of a server-side app - so a page or a test that
    /// wants renderers of its own cascades a registry of its own rather than changing the registered one under every
    /// other view.
    /// </remarks>
    [CascadingParameter] public BitAiRendererRegistry? CascadedRenderers { get; set; }

    /// <summary>
    /// The services cascaded to this component (a <c>CascadingValue</c> of a <see cref="BitAiServices"/>, or the
    /// <see cref="BitAiChat.Services"/> of an enclosing chat), if any - each one set there is used in place of the
    /// registered one.
    /// </summary>
    /// <remarks>
    /// For a page that hands the components what <c>AddBitBlazorUIAIServices</c> would have registered: an app that
    /// lazy-loads the package (<c>BlazorWebAssemblyLazyLoad</c>) registers nothing of it at startup.
    /// </remarks>
    [CascadingParameter] public BitAiServices? CascadedServices { get; set; }

    [Inject] private IServiceProvider _serviceProvider { get; set; } = default!;



    /// <summary>
    /// The options this component uses: the cascaded ones, else the ones registered with
    /// <c>AddBitBlazorUIAIServices</c> (<see cref="BitAiBuilderUiExtensions.ConfigureUi"/>), else <see cref="BitAiUiOptions.Default"/>.
    /// </summary>
    protected BitAiUiOptions Options => CascadedOptions ?? RegisteredOptions;

    /// <summary>
    /// The user-facing text of the options in force.
    /// </summary>
    protected BitAiStrings Strings => Options.Strings;

    // The base address of the document, which a relative image is fetched against - or null where there is none to read:
    // no NavigationManager registered (a component rendered by an HtmlRenderer of the app's own), or one never
    // initialized. Looked up rather than injected for that reason, and only read when a policy needs the host of a
    // relative image (BitAiSafeUrls.Decide), a placeholder names it or a link is drawn (LeadsOutsideTheApp).
    private string? DocumentBaseUri
    {
        get
        {
            try
            {
                return (_serviceProvider.GetService(typeof(NavigationManager)) as NavigationManager)?.BaseUri;
            }
            catch (InvalidOperationException)
            {
                return null;
            }
        }
    }

    /// <summary>
    /// Whether a link already made safe (<see cref="BitAiSafeUrls.Link"/>) leads away from the app, and so opens in a new tab.
    /// </summary>
    private protected bool LeadsOutsideTheApp(string url) =>
        DocumentBaseUri is not { } baseUri || BitAiSafeUrls.Resolve(url, () => baseUri).StartsWith(baseUri, StringComparison.OrdinalIgnoreCase) is false;

    /// <summary>
    /// What the <see cref="BitAiUiOptions.Images"/> policy in force decides about an image source already made safe
    /// (<see cref="BitAiSafeUrls.Image"/>).
    /// </summary>
    private protected BitAiImageDecision DecideImageSource(string source) =>
        BitAiSafeUrls.Decide(Options.Images, source, () => DocumentBaseUri);

    /// <summary>
    /// What the policy decides about an image source already made safe, once the user may have asked for it: an image
    /// the policy asks about first is shown once the user loaded it (<paramref name="loaded"/>), and a view handed
    /// another source asks again.
    /// </summary>
    private protected BitAiImageDecision DecideImage(string source, bool loaded)
    {
        var decision = DecideImageSource(source);

        return decision == BitAiImageDecision.AskFirst && loaded ? BitAiImageDecision.Show : decision;
    }

    /// <summary>
    /// The host an image source would be fetched from, for naming the placeholder of an image the policy holds back.
    /// </summary>
    private protected string ImageHostOf(string source) =>
        BitAiSafeUrls.HostOf(BitAiSafeUrls.Resolve(source, () => DocumentBaseUri));

    /// <summary>
    /// The renderers this component uses: the cascaded registry (<see cref="CascadedRenderers"/>), else the cascaded
    /// services' (<see cref="BitAiServices.Renderers"/>), else the one registered with <c>AddBitBlazorUIAIServices</c>
    /// (<see cref="BitAiBuilderUiExtensions.ConfigureRenderers"/>), else none - the built-in rendering of everything.
    /// </summary>
    /// <remarks>
    /// Nothing of the package has to be registered for a component to render: an app that lazy-loads the assembly
    /// (<c>BlazorWebAssemblyLazyLoad</c>) cannot call <c>AddBitBlazorUIAIServices</c> at startup, and hands the chat what
    /// it would have registered on the page instead (<see cref="BitAiServices"/>).
    /// </remarks>
    private protected BitAiRendererRegistry Renderers => CascadedRenderers ?? CascadedServices?.Renderers ?? RegisteredRenderers;

    /// <summary>
    /// The dir of the text a model or a user wrote: "auto" while the component's own <see cref="BitComponentBase.Dir"/>
    /// leaves the direction open (unset, or <see cref="BitDir.Auto"/>), so each piece reads in the direction of its own
    /// words, which follow the language they were written in rather than the page's; <see langword="null"/> under an
    /// explicit <see cref="BitDir.Ltr"/> or <see cref="BitDir.Rtl"/>, which the text then inherits - a direction the app
    /// names wins over the one the text would take. A direction cascaded to the component is the page's, as a dir
    /// attribute around it is, so it names none for the text.
    /// </summary>
    private protected string? TextDir => OwnDir is BitDir.Ltr or BitDir.Rtl ? null : "auto";

    /// <summary>
    /// A service of the package this component uses: the one the cascaded <see cref="BitAiServices"/> sets, else the
    /// registered one, else <see langword="null"/>. Every AI service a component reads is looked up through this, never
    /// injected: nothing of the package has to be registered for a component to render.
    /// </summary>
    private protected T? GetAiService<T>() where T : class
    {
        if (CascadedServices?.Find(typeof(T)) is T cascaded) return cascaded;

        _registeredServices ??= [];

        if (_registeredServices.TryGetValue(typeof(T), out var registered) is false)
        {
            _registeredServices[typeof(T)] = registered = _serviceProvider?.GetService(typeof(T));
        }

        return registered as T;
    }

    private BitAiUiOptions RegisteredOptions => _registeredOptions ??=
        _serviceProvider?.GetService(typeof(BitAiUiOptions)) as BitAiUiOptions ?? BitAiUiOptions.Default;

    private BitAiRendererRegistry RegisteredRenderers => _registeredRenderers ??=
        _serviceProvider?.GetService(typeof(BitAiRendererRegistry)) as BitAiRendererRegistry ?? BitAiRendererRegistry.None;



    public override Task SetParametersAsync(ParameterView parameters)
    {
        // The cascade is taken here, the rest is handed on to BitComponentBase through ParametersCache - the same
        // hand-over the generated code of every derived component makes.
        var parametersDictionary = TakeParametersDictionary(parameters);

        try
        {
            CascadedOptions = parametersDictionary.Remove(nameof(CascadedOptions), out var cascadedOptions)
                ? (BitAiUiOptions?)cascadedOptions
                : null;

            CascadedRenderers = parametersDictionary.Remove(nameof(CascadedRenderers), out var cascadedRenderers)
                ? (BitAiRendererRegistry?)cascadedRenderers
                : null;

            CascadedServices = parametersDictionary.Remove(nameof(CascadedServices), out var cascadedServices)
                ? (BitAiServices?)cascadedServices
                : null;
        }
        catch
        {
            // A pass that throws before handing the dictionary on gives it back, emptied, rather than keep its values
            // for the rest of the component's life.
            ReleaseParametersDictionary(parametersDictionary);
            throw;
        }

        ParametersCache = parametersDictionary;
        return base.SetParametersAsync(ParameterView.Empty);
    }



    /// <summary>
    /// Asks for a re-render, at most once per <see cref="BitAiUiOptions.RenderInterval"/>.
    /// </summary>
    /// <remarks>
    /// Safe to call from any thread and on every streamed token.
    /// </remarks>
    protected void RequestRender()
    {
        if (IsDisposing) return;

        // One clock for every component of the renderer that asks with the same interval, which draws them all at once
        // (see BitAiFrameClock). The interval is read per request, so options changed after the first one are followed.
        // An interval no timer can wait (a negative one, or one past what a delay takes) falls back to the default
        // rather than failing every render that waits on it.
        var interval = Options.RenderInterval;
        if (interval < TimeSpan.Zero || interval.TotalMilliseconds > int.MaxValue) interval = BitAiRenderScheduler.DefaultInterval;
        var clock = _frameClock is { } current && current.Interval == interval ? current : BitAiFrameClock.For(_serviceProvider, interval);
        _frameClock = clock;
        clock.Request(this);
    }

    /// <summary>
    /// Renders immediately, bypassing the interval. Call this when a stream ends so the final state is not left waiting
    /// on a timer.
    /// </summary>
    /// <returns>A task that completes when the render has been requested.</returns>
    protected Task RenderNowAsync()
    {
        _frameClock?.Remove(this);
        return InvokeAsync(StateHasChanged);
    }

    /// <summary>
    /// Draws, in the render batch under way, the other components the frame clock is drawing now, so the components that
    /// asked for a render in the same interval go out in one batch rather than one each (see BitAiFrameClock). A
    /// component that calls <see cref="RequestRender"/> calls this as its render starts - the first line of its markup.
    /// </summary>
    private protected void JoinFrame() => _frameClock?.JoinBatch();

    // The frame clock's turn of this component: drawn on its own dispatcher - at once when the clock's tick, or the render
    // it joined, runs there, as it does.
    internal void DrawForFrame()
    {
        if (IsDisposing) return;

        _ = InvokeAsync(StateHasChanged);
    }

    internal Task InvokeOnDispatcherAsync(Action action) => InvokeAsync(action);



    // A view that renders only when something it draws from changed (a ShouldRender over its inputs) notes what it drew
    // of this base as each render starts (NoteDrawnBase) and asks whether any of it moved since (DrawnBaseChanged): the
    // root's classes and styles as built - which take in Class, Style, Visibility, Dir, Disabled, ForceAnimation and
    // the view's own root parts -, its id, name and tab index, the direction and that of its text, the disabled state, the
    // options and the renderer registry in force, and the attributes splatted on it. The attributes are copied in to one
    // dictionary on every pass (HtmlAttributes), so they are compared by their entries.
    private DrawnBase _drawnBase;
    private KeyValuePair<string, object>[]? _drawnAttributes;

    private protected void NoteDrawnBase()
    {
        _drawnBase = CurrentBase();
        _drawnAttributes = HtmlAttributes.Count == 0 ? null : [.. HtmlAttributes];
    }

    private protected bool DrawnBaseChanged() => CurrentBase() != _drawnBase || AttributesChanged();

    private DrawnBase CurrentBase() => new(ClassBuilder.Value, StyleBuilder.Value, _RootId, AriaLabel, TabIndex, Dir, TextDir, Disabled, Options, Renderers);

    private bool AttributesChanged()
    {
        var drawn = _drawnAttributes;
        var current = HtmlAttributes;

        if ((drawn?.Length ?? 0) != current.Count) return true;
        if (drawn is null) return false;

        foreach (var (name, value) in drawn)
        {
            if (current.TryGetValue(name, out var now) is false || Equals(now, value) is false) return true;
        }

        return false;
    }

    // The options (a record) compare by value, the registry as a reference.
    private readonly record struct DrawnBase(string? Class, string? Style, string? Id, string? AriaLabel, string? TabIndex, BitDir? Dir,
                                             string? TextDir, bool Disabled, BitAiUiOptions Options, object Renderers);



    protected override async ValueTask DisposeAsync(bool disposing)
    {
        if (IsDisposed || disposing is false) return;

        _frameClock?.Remove(this);
        _frameClock = null;

        await base.DisposeAsync(disposing);
    }
}
