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
    private bool _revealedOnStart;
    private bool _parametersSetOnce;
    private string? _registeredRootMargin;
    private DotNetObjectReference<BitLazy>? _dotnetObj;



    [Inject] private IJSRuntime _js { get; set; } = default!;

    [Inject] private IServiceProvider _services { get; set; } = default!;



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
    /// The interactive render that replaces such a prerender keeps the content, rather than swapping it for the
    /// placeholder and back, and raises <see cref="OnVisible"/> after its first render. An interactive render that
    /// replaces no prerender waits for the viewport as usual - a page the app navigates to after a prerendered one
    /// included. A page rendered by static SSR, which never becomes interactive, always renders the content.
    /// </remarks>
    [Parameter] public bool Prerender { get; set; }

    /// <summary>
    /// How far outside the viewport the content is rendered, as a CSS margin (e.g. "200px", "50%" or "100px 0px"), so
    /// it is ready before it is reached rather than popping in as it is. Default: <strong>200px</strong>.
    /// </summary>
    /// <remarks>
    /// It is the rootMargin of the IntersectionObserver; a change while the content is still waiting registers the
    /// observer again with the new margin, and one after the content is rendered changes nothing. It grows the viewport only: a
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
        if (IsDisposing || IsDisposed) return;

        if (_revealed)
        {
            // An observer still reporting once the content is rendered is one whose release was lost (it timed out, or
            // reached the browser ahead of a registration): the script would take the element up again after this call
            // and report on every frame it stays in view, so it is released again.
            await TryUnregister();

            return;
        }

        _observing = false;

        try
        {
            // Rendered first, without waiting for the observer to be released: that is one more round trip, which on a
            // server circuit would hold the content back by its latency.
            await InvokeAsync(Reveal);
        }
        catch (Exception ex) when (ex is not ObjectDisposedException)
        {
            // This method is called from JavaScript, where an exception would only be logged to the console: a handler
            // of OnVisible that throws is handed to Blazor's own error handling instead.
            await DispatchExceptionAsync(ex);
        }
        finally
        {
            // Released before this call returns all the same, so the observer does not take the element up again once
            // it does (which is what it does for a list that loads its pages on the same observer).
            await TryUnregister();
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

        if (_parametersSetOnce) return;

        _parametersSetOnce = true;

        // The interactive render that replaces a prerender which rendered the content keeps it, rather than tearing it
        // down for the placeholder and building it again once the observer reports. Read once Prerender is known, from
        // a BitParams ancestor too; the prerender itself is what has the page carry the hand-over (BitPrerender).
        if (Prerender is false) return;

        if (_isStatic)
        {
            // A static SSR page (no render mode) is followed by no interactive render to hand anything over to.
            if (AssignedRenderMode is not null)
            {
                BitPrerender.CarryOver(_services, BitPrerenderedPart.Content);
            }

            return;
        }

        // Only a content that prerender rendered: one that appears later on the page (once its data loads), or on a page
        // the app navigates to afterwards (a globally interactive app renders it in the browser), was not prerendered, so
        // it waits for the viewport like any other.
        if (BitPrerender.IsHandOver(_services, BitPrerenderedPart.Content))
        {
            _revealed = true;
            _revealedOnStart = true;
        }
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);

        if (firstRender && _revealedOnStart)
        {
            await OnVisible.InvokeAsync();

            return;
        }

        if (_revealed || _isStatic) return;

        if (_registrationStarted is false)
        {
            _registrationStarted = true;

            await StartObserving();

            return;
        }

        // A RootMargin changed while the observer waits is observed with from then on: the registration replaces the
        // observer of the same id.
        if (_observing && _registering is false && _registeredRootMargin != _RootMargin)
        {
            _observing = false;

            await StartObserving();
        }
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

    // The app's own aria-busy when it sets one (the attribute written after the splat would override it), else busy
    // while the placeholder is shown.
    private object? _AriaBusy => HtmlAttributes.TryGetValue("aria-busy", out var own) ? own : (_ShowsContent ? null : "true");

    private string _RootMargin =>RootMargin.HasValue() ? RootMargin! : "200px";

    private async Task StartObserving()
    {
        _registering = true;
        _registeredRootMargin = _RootMargin;
        _dotnetObj ??= DotNetObjectReference.Create(this);

        var observed = false;
        var uncertain = false;
        var disconnected = false;
        try
        {
            try
            {
                observed = await _js.BitObserversRegisterIntersection(UniqueId, RootElement, _dotnetObj, _registeredRootMargin);
            }
            catch (JSDisconnectedException)
            {
                // The circuit is gone, and there is no one left to show the content to.
                disconnected = true;
            }
            catch (TaskCanceledException)
            {
                // Timed out or canceled: the browser may have registered the observer all the same. The content is
                // rendered below, and the observer is released in case it is there.
                uncertain = true;
            }
            catch (Exception ex) when (ex is JSException or InvalidOperationException)
            {
                // Rendered below rather than left out for good.
            }
        }
        finally
        {
            // Whatever the registration ended with, an exception of any other kind included, the teardown DisposeAsync
            // leaves to it while it is out is done here.
            _registering = false;

            if (disconnected || IsDisposing || IsDisposed)
            {
                // Disposed while the registration was out: DisposeAsync left the teardown to this, since the observer
                // may only have been registered once it had run. A circuit that is gone has no observer left to release.
                try
                {
                    if ((observed || uncertain) && disconnected is false)
                    {
                        await TryUnregister();
                    }
                }
                finally
                {
                    _dotnetObj?.Dispose();
                    _dotnetObj = null;
                }
            }
        }

        if (disconnected || IsDisposing || IsDisposed) return;

        if (observed is false)
        {
            if (uncertain)
            {
                await TryUnregister();
            }

            await Reveal();

            return;
        }

        // The observer may have reported before its registration returned. Its release may also have reached the
        // browser ahead of this registration (an earlier observer reporting while a changed RootMargin registers a
        // new one), so it is released again: a release of an id with no observer does nothing.
        if (_revealed)
        {
            await TryUnregister();

            return;
        }

        _observing = true;

        // A RootMargin changed while the registration was out found no observer to register again (OnAfterRenderAsync
        // leaves a registration that is out alone), so it is registered with now rather than at some later render.
        if (_registeredRootMargin != _RootMargin)
        {
            _observing = false;

            await StartObserving();
        }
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
        catch (Exception ex) when (ex is JSDisconnectedException or JSException or TaskCanceledException or InvalidOperationException)
        {
            // A release that failed costs at most an observer of an element that is rendered already: never the content.
        }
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
        try
        {
            if (_registering is false)
            {
                try
                {
                    if (_observing)
                    {
                        await StopObserving();
                    }
                }
                finally
                {
                    _dotnetObj?.Dispose();
                    _dotnetObj = null;
                }
            }
        }
        finally
        {
            await base.DisposeAsync(disposing);
        }
    }
}
