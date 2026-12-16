namespace Bit.BlazorUI;

/// <summary>
/// BitLazy renders its content only once it comes into, or near, the viewport, and keeps it from then on - for heavy
/// content further down a page (a carousel, a chart, a map, a data grid, an embed) that a visitor may never scroll to.
/// </summary>
/// <remarks>
/// <para>
/// Until then the content is not rendered at all: none of its components is initialized, none of its markup is in the
/// page and none of its work is done - which, in a WebAssembly app, is main-thread time the page does not spend as it
/// loads, and for content that moves on its own (a carousel playing by itself) the busy page it does not keep. A
/// <see cref="PlaceholderTemplate"/> is shown in its place, and the room the content will take is best reserved there
/// (<see cref="Styles"/>' <c>Placeholder</c>), so links to a section further down, the scroll position the browser
/// restores and the layout under it do not move when the content arrives.
/// </para>
/// <para>
/// It is rendered as the component comes within <see cref="RootMargin"/> of the viewport, once, and the observer is
/// released right then: scrolled away and back, the content stays, and so does the state of its components.
/// <see cref="OnVisible"/> says when that happened.
/// </para>
/// <para>
/// The content is never left out for good: where there is no IntersectionObserver to wait on (an old browser, a
/// <see cref="RootMargin"/> the browser refuses, a script that could not be loaded) it is rendered right away, and so it
/// is on a page rendered by static SSR, which is never interactive. A prerender leaves it out, unless
/// <see cref="Prerender"/> says otherwise.
/// </para>
/// </remarks>
public partial class BitLazy : BitComponentBase
{
    private bool _isStatic;
    private bool _revealed;
    private bool _observing;
    private bool _registering;
    private bool _registrationStarted;
    private DotNetObjectReference<BitLazy>? _dotnetObj;



    [Inject] private IJSRuntime _js { get; set; } = default!;



    /// <summary>
    /// Gets or sets the cascading parameters for the lazy component.
    /// </summary>
    /// <remarks>
    /// This property receives its value from an ancestor component via Blazor's cascading parameter mechanism.
    /// <br />
    /// The intended use is to allow shared configuration or settings to be applied to multiple lazy components through
    /// the <see cref="BitParams"/> component.
    /// </remarks>
    [CascadingParameter(Name = BitLazyParams.ParamName)]
    public BitLazyParams? CascadingParameters { get; set; }



    /// <summary>
    /// The content that is rendered once the component comes into, or near, the viewport.
    /// </summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>
    /// Custom CSS classes for the different parts of the lazy.
    /// </summary>
    [Parameter, ResetClassBuilder] public BitLazyClassStyles? Classes { get; set; }

    /// <summary>
    /// The callback for when the content is rendered: once, as the component comes within <see cref="RootMargin"/> of
    /// the viewport, or right away where there is no observer to wait on.
    /// </summary>
    [Parameter] public EventCallback OnVisible { get; set; }

    /// <summary>
    /// The content shown in place of the content until it is rendered. Give it, or the placeholder element
    /// (<see cref="Styles"/>' <c>Placeholder</c>), the size the content will have, so nothing under it moves when the
    /// content takes its place.
    /// </summary>
    [Parameter] public RenderFragment? PlaceholderTemplate { get; set; }

    /// <summary>
    /// Renders the content during prerendering too, so it is in the HTML the server sends - what a crawler reads, and
    /// what a visitor sees before the app is interactive. By default a prerender renders the placeholder.
    /// </summary>
    /// <remarks>
    /// The interactive render that follows starts with the placeholder all the same and renders the content as it nears
    /// the viewport, which for content that is in view already is right after the first render. A page rendered by
    /// static SSR, which never becomes interactive, always renders the content.
    /// </remarks>
    [Parameter] public bool Prerender { get; set; }

    /// <summary>
    /// How far outside the viewport the content is rendered, as a CSS margin (e.g. "200px", "50%" or "100px 0px"), so
    /// it is ready before it is reached rather than popping in as it is. Default: <strong>200px</strong>.
    /// </summary>
    /// <remarks>
    /// It is the rootMargin of the IntersectionObserver, read as the observing starts. It grows the viewport only: a
    /// BitLazy inside an element that scrolls its own content is rendered as it comes into view of that element. A
    /// value the browser refuses renders the content right away.
    /// </remarks>
    [Parameter] public string? RootMargin { get; set; }

    /// <summary>
    /// Custom CSS styles for the different parts of the lazy.
    /// </summary>
    [Parameter, ResetStyleBuilder] public BitLazyClassStyles? Styles { get; set; }



    [JSInvokable("OnIntersect")]
    public async Task _OnIntersect()
    {
        if (IsDisposing || IsDisposed || _revealed) return;

        // Released before the content is rendered, so the observer does not take the element up again once this call
        // returns (which is what it does for a list that loads its pages on the same observer).
        await StopObserving();

        if (IsDisposing || IsDisposed) return;

        try
        {
            await InvokeAsync(Reveal);
        }
        catch (Exception ex) when (ex is not ObjectDisposedException)
        {
            // This method is called from JavaScript, where an exception would only be logged to the console: a handler
            // of OnVisible that throws is handed to Blazor's own error handling instead.
            await DispatchExceptionAsync(ex);
        }
    }



    protected override string RootElementClass => "bit-lzy";

    protected override void RegisterCssClasses() => ClassBuilder.Register(BuildCssClasses);

    private void BuildCssClasses(BitCssParts parts)
    {
        parts.Add(Classes?.Root);
    }

    protected override void RegisterCssStyles() => StyleBuilder.Register(BuildCssStyle);

    private void BuildCssStyle(BitCssParts parts)
    {
        parts.Add(Styles?.Root);
    }

    protected override void OnInitialized()
    {
        // The same for the whole life of the component.
        _isStatic = IsStaticRender(_js);

        base.OnInitialized();
    }

    protected override void OnParametersSet()
    {
        CascadingParameters?.UpdateParameters(this);

        base.OnParametersSet();
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);

        if (_revealed || _registrationStarted || _isStatic) return;

        _registrationStarted = true;

        await StartObserving();
    }



    private bool _ShowsContent
    {
        get
        {
            if (_revealed) return true;
            if (_isStatic is false) return false;

            // Of the two renders that are not interactive, a static SSR page has no render mode and is never followed by
            // an interactive render, so it is the content or nothing; a prerender has the mode of the render that follows.
            return AssignedRenderMode is null || Prerender;
        }
    }

    private string _RootMargin => RootMargin.HasValue() ? RootMargin! : "200px";

    private async Task StartObserving()
    {
        _registering = true;
        _dotnetObj ??= DotNetObjectReference.Create(this);

        var observed = false;
        try
        {
            observed = await _js.BitObserversRegisterIntersection(UniqueId, RootElement, _dotnetObj, _RootMargin);
        }
        catch (JSDisconnectedException)
        {
            // The circuit is gone, and there is no one left to show the content to.
            _registering = false;
            return;
        }
        catch (Exception ex) when (ex is JSException or TaskCanceledException or InvalidOperationException)
        {
            // Rendered below rather than left out for good.
        }

        _registering = false;

        if (IsDisposing || IsDisposed)
        {
            // Disposed while the registration was out: DisposeAsync left the teardown to this, since the observer may only
            // have been registered once it had run.
            if (observed)
            {
                await TryUnregister();
            }

            _dotnetObj?.Dispose();
            _dotnetObj = null;

            return;
        }

        if (observed is false)
        {
            await Reveal();

            return;
        }

        // The observer may have reported, and been released, before its registration returned.
        if (_revealed) return;

        _observing = true;
    }

    private async Task StopObserving()
    {
        _observing = false;

        await TryUnregister();
    }

    private async Task TryUnregister()
    {
        try
        {
            await _js.BitObserversUnregisterIntersection(UniqueId);
        }
        catch (JSDisconnectedException) { } // we can ignore this exception here
    }

    private async Task Reveal()
    {
        if (_revealed) return;

        _revealed = true;

        StateHasChanged();

        await OnVisible.InvokeAsync();
    }



    protected override async ValueTask DisposeAsync(bool disposing)
    {
        if (IsDisposed || disposing is false) return;

        // A registration still out tears its observer and reference down itself as it returns (StartObserving): until then
        // the observer may not be registered yet, and the reference is the one it is being handed.
        if (_registering is false)
        {
            if (_observing)
            {
                await StopObserving();
            }

            _dotnetObj?.Dispose();
            _dotnetObj = null;
        }

        await base.DisposeAsync(disposing);
    }
}
