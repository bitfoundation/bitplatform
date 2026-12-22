using Microsoft.AspNetCore.Components.Routing;

namespace Bit.BlazorUI;

/// <summary>
/// BitErrorBoundary catches the exceptions thrown by the components it wraps and renders an error UI
/// in their place instead of letting the exception tear down the whole app.
/// </summary>
/// <remarks>
/// It builds on Blazor's own <see cref="ErrorBoundaryBase"/>, so everything that applies to the
/// framework's <c>ErrorBoundary</c> applies here: it catches what is thrown while the components inside
/// it render, run their lifecycle methods, or handle an event, and it does NOT catch what never reaches
/// the renderer - a fire-and-forget task, a timer, a JS callback. <see cref="Capture(Exception)"/> is
/// the way in for those.
/// <br />
/// On top of that it renders a complete, themed error UI (icon, title, message, optional exception
/// details and a Refresh / Home / Recover footer), logs through the same
/// <see cref="IErrorBoundaryLogger"/> the framework's boundary logs through, can clear itself when the
/// reader navigates (<see cref="RecoverOnNavigation"/>) or when the state behind the error changes
/// (<see cref="RecoverKeys"/>), and cascades itself to its content so that any descendant can hand it
/// an exception.
/// </remarks>
public partial class BitErrorBoundary : ErrorBoundaryBase, IBitCascadeTarget, IBitParamsHostReader, IDisposable
{
    private BitDir? _dir;
    private bool _copied;
    private bool _isDisposed;
    private int _copyToken;
    private bool _autoFocusPending;
    private bool _announcedByFocus;
    private bool _recoverKeysSeen;
    private object?[]? _recoverKeys;
    private ElementReference _rootRef;
    private Exception? _capturedException;
    private BitErrorBoundaryContext? _context;
    // Made the first time it is read: only the error UI, with a title or a message, renders the ids built from it.
    private string _UniqueId => field ??= BitShortId.NewId();

    // The parameters the markup set on the latest render, which a params object must never write over, and what the
    // boundary remembers of that object - the same engine every BitComponentBase puts back a dropped default with.
    private readonly HashSet<string> _setByMarkup = new(StringComparer.OrdinalIgnoreCase);
    private BitCascadeTracker? _cascadeTracker;
    private BitParamsHostReader? _paramsHostReader;

    [Inject] private IJSRuntime _js { get; set; } = default!;

    [Inject] private NavigationManager _navigationManager { get; set; } = default!;

    [Inject] private IServiceProvider _serviceProvider { get; set; } = default!;



    /// <summary>
    /// Gets or sets the component direction to be cascaded from an ancestor component.
    /// </summary>
    [CascadingParameter] protected BitDir? CascadingDir { get; set; }

    /// <summary>
    /// Gets or sets the cascading parameters for the error boundary.
    /// </summary>
    /// <remarks>
    /// The intended use is to allow shared configuration or settings to be applied to multiple error boundaries
    /// through the <see cref="BitParams"/> component. A parameter the boundary's own markup sets always wins.
    /// </remarks>
    [CascadingParameter(Name = BitErrorBoundaryParams.ParamName)]
    public BitErrorBoundaryParams? CascadingParameters { get; set; }

    // Whatever is cascaded under the name the params object is read by: the scope of the nearest BitParams listing it,
    // or a params object of the app's own - whichever of the two is nearer, as for a BitComponentBase.
    [CascadingParameter(Name = BitErrorBoundaryParams.ParamName)]
    private object? CascadingParametersCascade { get; set; }

    // The host of the nearest BitParams, which the boundary takes its params object from when that BitParams cascades no
    // scope under the name, as a BitComponentBase does.
    [CascadingParameter] private BitParamsHost? CascadingParamsHost { get; set; }



    /// <summary>
    /// The extra content of the footer of the boundary's default error UI, rendered after the
    /// Refresh, Home and Recover buttons.
    /// </summary>
    /// <remarks>
    /// This is what adds a button to the default footer; <see cref="Footer"/> is what replaces the
    /// footer altogether, and a boundary that sets it never renders these.
    /// </remarks>
    [Parameter] public RenderFragment? AdditionalButtons { get; set; }

    /// <summary>
    /// Moves the browser focus to the error UI as it appears.
    /// <br />
    /// The default value is <strong>false</strong>.
    /// </summary>
    /// <remarks>
    /// The error UI already announces itself to a screen reader as an assertive live region, so this is
    /// for the case where the reader should also be carried to it - a boundary around a whole page,
    /// where whatever had the focus is gone. The focus is asked for once per error rather than left to
    /// the <c>autofocus</c> attribute, which browsers honor only for elements that were in the document
    /// as it loaded; an error UI drawn by <see cref="ErrorTemplate"/> or <c>ErrorContent</c> has no
    /// element of the boundary's to move it to, so where the focus lands there is the template's own.
    /// </remarks>
    [Parameter] public bool AutoFocus { get; set; }

    /// <summary>
    /// Alias of the ChildContent: the content the boundary renders and watches over while it has caught
    /// nothing. Takes precedence over ChildContent where both are set.
    /// </summary>
    [Parameter] public RenderFragment? Body { get; set; }

    /// <summary>
    /// The CSS class of the root element of the boundary's error UI.
    /// </summary>
    /// <remarks>
    /// A boundary that has caught nothing renders its content and no element of its own, so this - like
    /// <see cref="Style"/>, <see cref="Id"/> and the splatted HTML attributes - lands on the error UI only.
    /// </remarks>
    [Parameter] public string? Class { get; set; }

    /// <summary>
    /// Custom CSS classes for different parts of the boundary's default error UI.
    /// </summary>
    [Parameter] public BitErrorBoundaryClassStyles? Classes { get; set; }

    /// <summary>
    /// The text the Copy button carries while what it copied is still on the clipboard.
    /// <br />
    /// The default value is <strong>"Copied"</strong>.
    /// </summary>
    /// <remarks>
    /// A copy leaves nothing on the screen to show for itself, so the button says so for a moment - the
    /// alternative is a reader who cannot tell whether the click did anything and copies again.
    /// </remarks>
    [Parameter] public string? CopiedText { get; set; }

    /// <summary>
    /// The text of the Copy button.
    /// <br />
    /// The default value is <strong>"Copy details"</strong>.
    /// </summary>
    [Parameter] public string? CopyText { get; set; }

    /// <summary>
    /// Gets or sets the text directionality of the boundary's error UI.
    /// </summary>
    [Parameter]
    public BitDir? Dir
    {
        get => _dir ?? CascadingDir;
        set => _dir = value;
    }

    /// <summary>
    /// The template of the error UI, receiving the caught exception along with the boundary's own
    /// Recover, Refresh and GoHome actions.
    /// </summary>
    /// <remarks>
    /// This is the inherited <c>ErrorContent</c> template with a way out of the error handed to it, and
    /// it takes precedence over <c>ErrorContent</c> where both are set.
    /// </remarks>
    [Parameter] public RenderFragment<BitErrorBoundaryContext>? ErrorTemplate { get; set; }

    /// <summary>
    /// The accessible name of the exception details block rendered by <see cref="ShowException"/>.
    /// <br />
    /// The default value is <strong>"Exception details"</strong>.
    /// </summary>
    /// <remarks>
    /// The block scrolls and holds nothing that can take the focus, so it takes the focus itself to stay
    /// reachable with a keyboard - and a focusable region with no name is a stop a screen reader has
    /// nothing to announce for. An empty value drops the name and the region role with it.
    /// </remarks>
    [Parameter] public string? ExceptionLabel { get; set; }

    /// <summary>
    /// The footer content of the boundary, replacing the default Refresh, Home and Recover buttons.
    /// </summary>
    /// <remarks>
    /// It is rendered in the same footer element the default buttons are laid out in, so it keeps their
    /// row layout and is reached by <c>Classes.Footer</c> and <c>Styles.Footer</c> exactly as they are.
    /// </remarks>
    [Parameter] public RenderFragment? Footer { get; set; }

    /// <summary>
    /// The heading level (1 to 6) of the title of the default error UI.
    /// <br />
    /// The default value is <strong>3</strong>.
    /// </summary>
    /// <remarks>
    /// A screen reader lists the page by its headings, so the title takes the level that fits the outline it lands
    /// in - 1 for a boundary standing in for a whole page, deeper for one around a widget - while its look stays
    /// the same. A value out of the range is clamped into it.
    /// </remarks>
    [Parameter] public int? HeadingLevel { get; set; }

    /// <summary>
    /// Prevents rendering the Home button of the default error UI.
    /// </summary>
    [Parameter] public bool HideHomeButton { get; set; }

    /// <summary>
    /// Prevents rendering the icon of the default error UI.
    /// </summary>
    [Parameter] public bool HideIcon { get; set; }

    /// <summary>
    /// Prevents rendering the Recover button of the default error UI.
    /// </summary>
    [Parameter] public bool HideRecoverButton { get; set; }

    /// <summary>
    /// Prevents rendering the Refresh button of the default error UI.
    /// </summary>
    [Parameter] public bool HideRefreshButton { get; set; }

    /// <summary>
    /// The text of the Home button.
    /// <br />
    /// The default value is <strong>"Home"</strong>.
    /// </summary>
    [Parameter] public string? HomeText { get; set; }

    /// <summary>
    /// The url of the home page for the Home button.
    /// <br />
    /// The default value is <strong>"/"</strong>.
    /// </summary>
    [Parameter] public string? HomeUrl { get; set; }

    /// <summary>
    /// Captures the HTML attributes to be applied to the root element of the boundary's error UI.
    /// </summary>
    [Parameter(CaptureUnmatchedValues = true)] public Dictionary<string, object>? HtmlAttributes { get; set; }

    /// <summary>
    /// The icon to display using custom CSS classes for external icon libraries.
    /// Takes precedence over <see cref="IconName"/> when both are set.
    /// </summary>
    [Parameter] public BitIconInfo? Icon { get; set; }

    /// <summary>
    /// The name of the icon to render in place of the built-in illustration.
    /// </summary>
    /// <remarks>
    /// The icon name should be from the Fluent UI icon set (e.g., <c>BitIconName.ErrorBadge</c>) of the
    /// <c>Bit.BlazorUI.Icons</c> nuget package. For external icon libraries, use <see cref="Icon"/> instead.
    /// </remarks>
    [Parameter] public string? IconName { get; set; }

    /// <summary>
    /// The template of the icon, replacing both the built-in illustration and <see cref="IconName"/>.
    /// </summary>
    [Parameter] public RenderFragment? IconTemplate { get; set; }

    /// <summary>
    /// The id of the root element of the boundary's error UI.
    /// </summary>
    [Parameter] public string? Id { get; set; }

    /// <summary>
    /// The message rendered under the title of the default error UI.
    /// </summary>
    /// <remarks>
    /// The title says that something broke; this is where the reader is told what it means for them and
    /// what to do about it. Nothing is rendered while it has no value.
    /// </remarks>
    [Parameter] public string? Message { get; set; }

    /// <summary>
    /// Prevents the boundary from logging the caught exception through the app's
    /// <see cref="IErrorBoundaryLogger"/>.
    /// </summary>
    /// <remarks>
    /// The boundary logs like the framework's own <c>ErrorBoundary</c> does, which is what puts the
    /// exception in front of a developer at all - and, in a Blazor Server app in development, in the
    /// browser console. Turn it off only where <see cref="OnError"/> already reports the exception
    /// somewhere else.
    /// </remarks>
    [Parameter] public bool NoLogging { get; set; }

    /// <summary>
    /// The callback for when an error gets caught by the boundary.
    /// </summary>
    /// <remarks>
    /// Called before the error UI is rendered, so this is where the exception is reported to whatever
    /// collects them. An exception thrown out of this callback is fatal to the boundary, exactly as one
    /// thrown out of the error UI is.
    /// </remarks>
    [Parameter] public EventCallback<Exception> OnError { get; set; }

    /// <summary>
    /// The callback for when the boundary leaves its errored state.
    /// </summary>
    /// <remarks>
    /// Called by every route back: the Recover button, <see cref="Recover"/>,
    /// <see cref="RecoverOnNavigation"/> and <see cref="RecoverKeys"/>. It is where the state that made
    /// the content throw is put right, so that recovering does not simply throw again. Which of the
    /// routes it was arrives as a <see cref="BitErrorBoundaryRecoverReason"/>, since a reader who asked
    /// to try again is waiting for something to happen while a boundary that cleared itself is not.
    /// <br />
    /// Nothing awaits it on the <see cref="RecoverKeys"/> and <see cref="RecoverOnNavigation"/> routes,
    /// so what it throws is <see cref="Capture(Exception)"/>d rather than lost: a recovery that could not
    /// put the state right leaves the boundary showing why.
    /// </remarks>
    [Parameter] public EventCallback<BitErrorBoundaryRecoverReason> OnRecover { get; set; }

    /// <summary>
    /// The values that recover the boundary as they change.
    /// </summary>
    /// <remarks>
    /// An errored boundary keeps showing its error UI until something clears it, and the thing that
    /// makes the content worth rendering again is usually a change somewhere else - a different record
    /// selected, a filter reset, a retry counter bumped. List those values here and the boundary
    /// recovers itself the moment any of them differs from what it last saw.
    /// </remarks>
    [Parameter] public IEnumerable<object?>? RecoverKeys { get; set; }

    /// <summary>
    /// Recovers the boundary when the reader navigates to another location.
    /// <br />
    /// The default value is <strong>false</strong>.
    /// </summary>
    /// <remarks>
    /// A boundary wrapping the body of a layout outlives the page that threw, so without this the error
    /// UI stays on screen no matter where the reader goes next. A narrowly scoped boundary has no use
    /// for it: it is torn down with the page it belongs to.
    /// </remarks>
    [Parameter] public bool RecoverOnNavigation { get; set; }

    /// <summary>
    /// The text of the Recover button.
    /// <br />
    /// The default value is <strong>"Recover"</strong>.
    /// </summary>
    [Parameter] public string? RecoverText { get; set; }

    /// <summary>
    /// The text of the Refresh button.
    /// <br />
    /// The default value is <strong>"Refresh"</strong>.
    /// </summary>
    [Parameter] public string? RefreshText { get; set; }

    /// <summary>
    /// Renders a Copy button in the footer of the default error UI, putting the exception's full text on
    /// the clipboard.
    /// <br />
    /// The default value is <strong>false</strong>.
    /// </summary>
    /// <remarks>
    /// What a reader can copy is what they can paste into a support ticket or a bug report, which is the
    /// difference between a screenshot of an error and something searchable. It copies the same text
    /// <see cref="ShowException"/> renders, so like it, it is internal detail in front of whoever is
    /// looking at the screen and belongs behind the same environment check in a deployed app - unless
    /// the app is the one asking for the report.
    /// </remarks>
    [Parameter] public bool ShowCopyButton { get; set; }

    /// <summary>
    /// Renders the full text of the caught exception in the default error UI.
    /// <br />
    /// The default value is <strong>false</strong>.
    /// </summary>
    /// <remarks>
    /// This renders the exception's full text, stack trace and all. It is what a developer needs to see
    /// while building; it is also internal detail in front of whoever is looking at the screen, so it is
    /// off by default and belongs behind an environment check in a deployed app.
    /// </remarks>
    [Parameter] public bool ShowException { get; set; }

    /// <summary>
    /// The CSS style of the root element of the boundary's error UI.
    /// </summary>
    [Parameter] public string? Style { get; set; }

    /// <summary>
    /// Custom CSS styles for different parts of the boundary's default error UI.
    /// </summary>
    [Parameter] public BitErrorBoundaryClassStyles? Styles { get; set; }

    /// <summary>
    /// The title of the default error UI, which also names it for assistive technologies.
    /// <br />
    /// The default value is <strong>"Oops, Something went wrong..."</strong>.
    /// </summary>
    /// <remarks>
    /// An empty value drops the heading altogether, and the error UI's name with it.
    /// </remarks>
    [Parameter] public string? Title { get; set; }



    /// <summary>
    /// The exception the boundary is currently showing, or null while it has caught nothing.
    /// </summary>
    /// <remarks>
    /// The public reading of the inherited <c>CurrentException</c>, so that a page holding a reference to
    /// the boundary can tell whether it is errored without having to derive from it.
    /// </remarks>
    public Exception? CaughtException => CurrentException;

    /// <summary>
    /// Hands the boundary an exception that never passed through the renderer, putting it into exactly
    /// the state a caught one would.
    /// </summary>
    /// <remarks>
    /// A boundary only ever sees what the renderer routes to it, which leaves out everything thrown
    /// where nothing is awaiting it: a fire-and-forget task, a timer callback, a JS interop callback, an
    /// exception a page swallowed in a try/catch and wants shown. Pass any of those here and the
    /// boundary handles it as its own - logging it, raising <see cref="OnError"/>, counting it against
    /// <see cref="ErrorBoundaryBase.MaximumErrorCount"/> and rendering the error UI.
    /// <br />
    /// This has to be called on the renderer's synchronization context, which is where a component's own
    /// code already runs. Call <see cref="CaptureAsync(Exception)"/> from anywhere else.
    /// </remarks>
    /// <param name="exception">The exception the boundary should show. A null one does nothing.</param>
    public void Capture(Exception exception)
    {
        if (exception is null)
        {
            BitDiagnostics.ReportMisuse(_serviceProvider, typeof(BitErrorBoundary), $"{nameof(Capture)} was given no exception; there is nothing to show.");
            return;
        }

        if (_isDisposed) return;

        // An errored boundary handed another exception keeps the one the reader is looking at: the base
        // class treats a second error as fatal, and swapping it in would lose the first. The same goes
        // for one that is already holding a capture it has not thrown yet.
        if (CurrentException is not null || _capturedException is not null) return;

        _capturedException = exception;

        StateHasChanged();
    }

    /// <summary>
    /// <see cref="Capture(Exception)"/> from a thread that is not the renderer's.
    /// </summary>
    /// <param name="exception">The exception the boundary should show. A null one does nothing.</param>
    public Task CaptureAsync(Exception exception)
    {
        if (exception is null)
        {
            BitDiagnostics.ReportMisuse(_serviceProvider, typeof(BitErrorBoundary), $"{nameof(CaptureAsync)} was given no exception; there is nothing to show.");
            return Task.CompletedTask;
        }

        return _isDisposed ? Task.CompletedTask : InvokeAsync(() => Capture(exception));
    }

    /// <summary>
    /// Navigates to <see cref="HomeUrl"/>, which is what the default UI's Home button does.
    /// </summary>
    public void GoHome()
    {
        _navigationManager.NavigateTo(HomeUrl ?? "/", forceLoad: true);
    }

    /// <summary>
    /// Clears the error and renders the boundary's content again, raising <see cref="OnRecover"/>.
    /// </summary>
    /// <remarks>
    /// This hides <see cref="ErrorBoundaryBase.Recover"/> so that everything the boundary added on top of
    /// it - a pending <see cref="Capture(Exception)"/>, the <see cref="OnRecover"/> callback - is cleared
    /// with it. Never call it from rendering logic: the content is rendered again from scratch, so a
    /// recovery that does not first put right whatever threw simply throws again.
    /// </remarks>
    public new void Recover()
    {
        _ = HandleRecover(BitErrorBoundaryRecoverReason.Manual);
    }

    /// <summary>
    /// Reloads the current page in the browser, which is what the default UI's Refresh button does.
    /// </summary>
    public void Refresh()
    {
        _navigationManager.Refresh(forceReload: true);
    }



    public override Task SetParametersAsync(ParameterView parameters)
    {
        // Whatever the markup passes arrives on every render of the parent, so what is in this view is exactly what
        // the markup sets - which is what a params object must never write over.
        _setByMarkup.Clear();

        foreach (var parameter in parameters)
        {
            _setByMarkup.Add(parameter.Name);
        }

        // A cascade that no longer reaches the boundary is absent from the ParameterView rather than passed as null.
        CascadingParameters = null;
        CascadingParametersCascade = null;
        CascadingParamsHost = null;

        return base.SetParametersAsync(parameters);
    }

    void IBitParamsHostReader.RefreshParamsFromHost()
    {
        if (_isDisposed) return;

        TakeCascadedParams();

        StateHasChanged();
    }

    protected override void OnInitialized()
    {
        _navigationManager.LocationChanged += HandleLocationChanged;

        base.OnInitialized();
    }

    protected override void OnParametersSet()
    {
        TakeCascadedParams();

        var keys = RecoverKeys?.ToArray();

        // The first pass has nothing to compare against: a boundary has caught nothing yet when its
        // parameters are first set, so taking the initial keys for a change would recover nothing anyway.
        // What is compared afterwards is the sequence and not the array, so that a boundary whose keys
        // appear or disappear altogether - null one render and a list the next - sees that as the change
        // it is rather than as nothing at all.
        if (_recoverKeysSeen && KeysChanged(_recoverKeys, keys))
        {
            RecoverOnKeysChanged();
        }

        _recoverKeys = keys;
        _recoverKeysSeen = true;

        base.OnParametersSet();
    }

    protected override async Task OnErrorAsync(Exception exception)
    {
        // Latched here rather than read off AutoFocus at render time, so that the focus is moved once as
        // the error UI appears and never again on the renders that follow it - a reader who tabbed away
        // from the error is not dragged back to it by an unrelated re-render.
        _autoFocusPending = AutoFocus;

        // Whether the focus, rather than an alert, is what announces this error: only a titled error UI has a name
        // for the focus to read out. It holds for the error it was latched for, so that an AutoFocus changed while
        // the error UI is up never takes the alert away from an error the focus was never moved to.
        _announcedByFocus = AutoFocus && _Title.HasValue();

        if (NoLogging is false)
        {
            // Registered by every Blazor host, and by nothing at all in a bare test renderer, so it is
            // resolved rather than injected: a boundary that cannot log is still a boundary.
            var logger = (IErrorBoundaryLogger?)_serviceProvider.GetService(typeof(IErrorBoundaryLogger));

            if (logger is not null)
            {
                try
                {
                    await logger.LogErrorAsync(exception);
                }
                catch (Exception)
                {
                    // A logger that throws is not a reason to lose the error UI, which is the one thing
                    // standing between the reader and a torn-down app.
                }
            }
        }

        await OnError.InvokeAsync(exception);
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);

        // The autofocus attribute is only honored for elements that are in the initial document, and an
        // error UI never is: it is rendered into a page that is already up. So the boundary asks for the
        // focus itself, on the first render of each error - the attribute stays on the element for the
        // one case that is not this one, an error UI that is already there when the document loads.
        if (_autoFocusPending is false) return;

        _autoFocusPending = false;

        // Nothing of the boundary's is on the page while a template is drawing the error UI, so there is
        // no element of its own for it to move the focus to - that is the template's own to make.
        if (CurrentException is null || ErrorTemplate is not null || ErrorContent is not null) return;

        try
        {
            await _rootRef.FocusAsync();
        }
        catch (Exception)
        {
            // A boundary that cannot move the focus - a torn-down circuit, a root in a hidden container - is
            // still a boundary, and losing the error UI over it would be the one failure worth avoiding here.
            // What it must not lose either is the announcement the focus was standing in for, so the header
            // takes its alert back.
            if (_isDisposed || _announcedByFocus is false) return;

            _announcedByFocus = false;

            StateHasChanged();
        }
    }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (_isDisposed || disposing is false) return;

        _navigationManager.LocationChanged -= HandleLocationChanged;

        _paramsHostReader?.Leave();

        _isDisposed = true;
    }



    /// <summary>
    /// Whether the markup left the named parameter unset on the latest render, which is where a params object may
    /// supply it.
    /// </summary>
    internal bool HasNotBeenSet(string name) => _setByMarkup.Contains(name) is false;

    /// <summary>
    /// Whether the params object may write the named parameter on this render: the markup has set neither it nor any
    /// parameter it is one setting with - an IconName beside a cascaded Icon. A value the params object wrote on an
    /// earlier render, before the boundary made its own choice of that setting, is put back here, the same way
    /// BitComponentBase.MayTakeFromCascade puts it back for every other component.
    /// </summary>
    internal bool MayTakeFromCascade(string name)
    {
        if (_setByMarkup.Contains(name)) return false;

        var parameter = BitCascadeMap.For(GetType())?.Parameters.GetValueOrDefault(name);

        if (parameter is null || parameter.IsOutrankedOn(this) is false) return true;

        // The boundary's parameters have no setup hooks: the render this OnParametersSet leads to is all a value put
        // back needs.
        _cascadeTracker?.Release(this, parameter);

        return false;
    }

    /// <summary>
    /// What the boundary holds for a class-style parameter (Classes, Styles) the params object supplies: the params
    /// object's where the markup left it unset, and otherwise the two merged part by part, the params' class or style
    /// first and the boundary's own after - the merge BitComponentBase.MergeWithCascade makes for every other component.
    /// </summary>
    internal T? TakeClassStylesFromCascade<T>(string name, IBitComponentParams parameters, T cascaded, T? current) where T : class
    {
        if (HasNotBeenSet(name)) return cascaded;

        return (_cascadeTracker ??= new()).MergeWithOwn(name, parameters, cascaded, current) as T ?? current;
    }

    bool IBitCascadeTarget.IsSetByMarkup(string name) => _setByMarkup.Contains(name);

    BitDir? IBitCascadeTarget.OwnDir
    {
        get => _dir;
        set => _dir = value;
    }



    /// <summary>The class list of the error UI's root element.</summary>
    /// <remarks>
    /// A class the page put in the HtmlAttributes dictionary is merged in rather than left to the splat,
    /// which the class attribute the element writes itself would otherwise overwrite altogether.
    /// </remarks>
    private string _RootClass => string.Join(' ', new[]
    {
        "bit-erb",
        _IsFocusAnchor ? "bit-erb-anc" : null,
        Dir == BitDir.Rtl ? "bit-rtl" : null,
        Classes?.Root,
        Class,
        _Splat("class")
    }.Where(c => c.HasValue()));

    /// <summary>The style declarations of the error UI's root element.</summary>
    /// <remarks>
    /// Merges a splatted style for the same reason <see cref="_RootClass"/> merges a splatted class.
    /// </remarks>
    private string? _RootStyle => JoinStyles(JoinStyles(Styles?.Root, Style), _Splat("style"));

    /// <summary>
    /// The value of an attribute the page wrote as a plain HTML attribute rather than as a parameter.
    /// </summary>
    /// <remarks>
    /// HTML attribute names are case insensitive, and so is the deduplication the render tree does
    /// between a splatted attribute and one the component writes itself, so a differently cased spelling
    /// has to be found here too. This is what lets the error UI resolve its own value against the
    /// splatted one instead of writing a null over it - a null written over a splatted attribute does not
    /// leave that attribute alone, it removes it.
    /// </remarks>
    private string? _Splat(string name)
    {
        if (HtmlAttributes is null || HtmlAttributes.Count == 0) return null;

        if (HtmlAttributes.TryGetValue(name, out var value)) return Stringify(value);

        foreach (var attribute in HtmlAttributes)
        {
            if (string.Equals(attribute.Key, name, StringComparison.OrdinalIgnoreCase)) return Stringify(attribute.Value);
        }

        return null;

        // A boolean is the one attribute value the renderer does not write as its text: an attribute is
        // written with no value at all while it is true and left out altogether while it is false.
        static string? Stringify(object? value) => value is bool boolean ? (boolean ? string.Empty : null) : value?.ToString();
    }

    /// <summary>The heading the error UI carries, which an explicitly empty Title drops.</summary>
    private string? _Title => Title ?? "Oops, Something went wrong...";

    /// <summary>The level of the title's heading element, clamped into the range HTML has headings for.</summary>
    private int _HeadingLevel => Math.Clamp(HeadingLevel ?? 3, 1, 6);

    /// <summary>The id of the title, which names the error UI.</summary>
    private string _TitleId => $"{_UniqueId}-title";

    /// <summary>The id of the message, which describes the error UI.</summary>
    private string _MessageId => $"{_UniqueId}-message";

    /// <summary>Whether the icon, the title and the message leave anything for the header to hold.</summary>
    private bool _HasHeader => HideIcon is false || _HasHeaderText;

    /// <summary>
    /// Whether the header holds anything a screen reader can read out - the icon is decoration, hidden from it.
    /// </summary>
    private bool _HasHeaderText => _Title.HasValue() || Message.HasValue();

    /// <summary>
    /// Whether the page made the root a live region of its own through HtmlAttributes, which is then what announces
    /// the error, in the way the page asked for - a polite one included.
    /// </summary>
    private bool _AnnouncedByPage => _Splat("aria-live") is not null
                                  || _Splat("role")?.Trim().ToLowerInvariant() is "alert" or "status" or "log" or "marquee" or "timer";

    /// <summary>
    /// The role of the header, which is what announces the error. Only the header is announced rather than the
    /// whole error UI: a live region is read out in full, and a stack trace and a row of button names are noise
    /// after the one sentence that matters. It is dropped where there is nothing in it to read out, where the page
    /// made the root a live region of its own - an alert nested in it would announce the error a second time, and
    /// assertively where the page asked for a polite announcement - and where the focus moved to a titled error UI
    /// announces its name and message already, so that an alert on top does not read them twice.
    /// </summary>
    private string? _HeaderRole => _HasHeaderText && _AnnouncedByPage is false && _announcedByFocus is false ? "alert" : null;

    /// <summary>
    /// The role of the root: a group named by the title, and otherwise - with no text in the header to hold the
    /// alert - the alert itself, so that the error UI never appears without a word. What it reads out then is the
    /// rest of the error UI, its buttons included, which is still better than nothing at all.
    /// </summary>
    private string? _RootRole => _Splat("role") ?? (_Title.HasValue() ? "group" : (_HasHeaderText ? null : "alert"));

    /// <summary>
    /// Whether the root takes the focus only because AutoFocus parks it there: a tabindex the page wrote itself is a
    /// stop it asked for, and keeps the browser's outline.
    /// </summary>
    private bool _IsFocusAnchor => AutoFocus && _Splat("tabindex") is null;

    /// <summary>The accessible name of the exception details block, which an explicitly empty one drops.</summary>
    private string? _ExceptionLabel => ExceptionLabel is null ? "Exception details" : (ExceptionLabel.HasValue() ? ExceptionLabel : null);

    /// <summary>The glyph the error UI draws in place of its own illustration, or null where it draws it.</summary>
    private BitIconInfo? _Icon => BitIconInfo.From(Icon, IconName);

    /// <summary>Whether anything is left for the default footer to hold.</summary>
    private bool _HasFooter => AdditionalButtons is not null
                            || ShowCopyButton
                            || HideRefreshButton is false
                            || HideHomeButton is false
                            || HideRecoverButton is false;

    /// <summary>The text the Copy button carries, which is what it says it did while it has just done it.</summary>
    private string _CopyButtonText => _copied ? (CopiedText ?? "Copied") : (CopyText ?? "Copy details");

    /// <summary>
    /// The context an <see cref="ErrorTemplate"/> is handed, rebuilt only as the exception it carries
    /// changes so that a template bound to it is not handed a new object on every render.
    /// </summary>
    private BitErrorBoundaryContext _Context
    {
        get
        {
            if (_context is null || ReferenceEquals(_context.Exception, CurrentException) is false)
            {
                _context = new BitErrorBoundaryContext(CurrentException!, Recover, Refresh, GoHome);
            }

            return _context;
        }
    }

    /// <summary>
    /// The exception <see cref="Capture(Exception)"/> left behind, taken rather than read: the render it
    /// is returned to is the one that hands it to the thrower, and leaving it in place would throw it
    /// again on the first render after a recovery.
    /// </summary>
    private Exception? TakeCapturedException()
    {
        var exception = _capturedException;

        _capturedException = null;

        return exception;
    }

    /// <summary>
    /// The thrower, built by hand rather than written as a tag: the Razor compiler only matches a tag
    /// against the component types an assembly makes public, and this one is nobody's business but the
    /// boundary's.
    /// </summary>
    private static RenderFragment RenderThrower(Exception exception) => builder =>
    {
        builder.OpenComponent<_BitErrorBoundaryThrower>(0);
        builder.AddComponentParameter(1, nameof(_BitErrorBoundaryThrower.Exception), exception);
        builder.CloseComponent();
    };

    /// <summary>
    /// Takes the params object of the boundary - of what is cascaded under its name, the nearer of a
    /// <see cref="BitParams"/> and a CascadingValue of the app's own, as a <see cref="BitComponentBase"/> takes it - puts
    /// back what one before it supplied and it no longer does, and applies what it supplies.
    /// </summary>
    private void TakeCascadedParams()
    {
        if (CascadingParametersCascade is not null || CascadingParamsHost is not null || _paramsHostReader is not null)
        {
            CascadingParameters = (BitErrorBoundaryParams?)BitParamsHostReader.Take(ref _paramsHostReader,
                                                                                     this,
                                                                                     CascadingParamsHost,
                                                                                     CascadingParametersCascade,
                                                                                     CascadingParameters,
                                                                                     BitErrorBoundaryParams.ParamName,
                                                                                     static p => p is BitErrorBoundaryParams);
        }

        RestoreDroppedCascadeParameters();

        CascadingParameters?.UpdateParameters(this);
    }

    /// <summary>
    /// Puts back every parameter the params object a <see cref="BitParams"/> cascades supplied before and no longer
    /// does, before what it supplies now is applied.
    /// </summary>
    private void RestoreDroppedCascadeParameters()
    {
        var current = CascadingParameters;

        // Nothing supplied now and nothing before, which is where every boundary outside a BitParams stays.
        if (current is null && _cascadeTracker is null) return;

        var map = BitCascadeMap.For(GetType());

        if (map is null) return;

        // What the engine hands back is for running the setup hooks of the parameters it put back, and the
        // boundary's parameters have none: the render this OnParametersSet leads to is all a restored value needs.
        (_cascadeTracker ??= new()).RestoreDropped(this, map, current, out _);
    }

    /// <summary>
    /// Whether two readings of <see cref="RecoverKeys"/> differ, counting the list appearing or
    /// disappearing altogether as a difference and two empty readings as none.
    /// </summary>
    private static bool KeysChanged(object?[]? oldKeys, object?[]? newKeys)
    {
        if (oldKeys is null || newKeys is null) return (oldKeys?.Length ?? 0) != (newKeys?.Length ?? 0);

        return oldKeys.SequenceEqual(newKeys) is false;
    }

    private static string? JoinStyles(string? style, string? extraStyle)
    {
        if (style.HasNoValue()) return extraStyle;

        if (extraStyle.HasNoValue()) return style;

        return style!.TrimEnd().EndsWith(';') ? $"{style} {extraStyle}" : $"{style};{extraStyle}";
    }

    /// <summary>
    /// Clears the errored state, reporting whether there was one to clear.
    /// </summary>
    private bool RecoverCore()
    {
        if (_isDisposed) return false;

        var wasErrored = CurrentException is not null;
        var wasCaptured = _capturedException is not null;

        _capturedException = null;

        // The error UI it was to be moved to is on its way out, so a focus that has not happened yet is
        // one that must not happen at all - it would land on an element that is no longer there. The
        // copy message goes with it: it belongs to the error that is being cleared, and the token moves
        // on so that a copy still in flight cannot put the message back up over whatever comes next.
        _copied = false;
        _copyToken++;
        _autoFocusPending = false;
        _announcedByFocus = false;

        // Renders on its own only when it had an exception to clear, which is why the captured-but-not-
        // yet-thrown case has to ask for the render itself.
        base.Recover();

        if (wasErrored is false && wasCaptured)
        {
            StateHasChanged();
        }

        return wasErrored || wasCaptured;
    }

    /// <summary>
    /// Puts the exception's full text on the clipboard, saying so on the button for a moment afterwards.
    /// </summary>
    private async Task HandleCopy()
    {
        var exception = CurrentException;

        if (exception is null) return;

        // Each copy owns the message it puts up, so that the one before it timing out does not take down
        // the one that has only just gone up. Taken before the clipboard is written to, so that a copy
        // the boundary recovered out from under says nothing about the error the reader is now looking at.
        var token = ++_copyToken;

        try
        {
            await _js.BitExtrasCopyToClipboard(exception.ToString());
        }
        catch (Exception)
        {
            // A clipboard that is not there to be written to - a browser that denies it, a circuit that
            // is already going - leaves the button saying what it still offers to do, which is the truth.
            return;
        }

        if (_isDisposed || _copyToken != token) return;

        _copied = true;

        StateHasChanged();

        await Task.Delay(2000);

        // The boundary may have recovered or been torn down while the message was up, and a copy that is
        // two seconds stale is not worth a render of its own.
        if (_isDisposed || _copied is false || _copyToken != token) return;

        _copied = false;

        StateHasChanged();
    }

    private async Task HandleRecover(BitErrorBoundaryRecoverReason reason)
    {
        if (RecoverCore() is false) return;

        try
        {
            await OnRecover.InvokeAsync(reason);
        }
        catch (Exception ex)
        {
            // Nothing is awaiting this on the recover-key and navigation routes, and the handler is the
            // one place that was to put right whatever threw, so an exception out of it is exactly the
            // kind the boundary exists to show rather than the kind it can afford to drop.
            Capture(ex);
        }
    }

    private void RecoverOnKeysChanged()
    {
        if (CurrentException is null && _capturedException is null) return;

        _ = HandleRecover(BitErrorBoundaryRecoverReason.Keys);
    }

    private void HandleLocationChanged(object? sender, LocationChangedEventArgs args)
    {
        if (RecoverOnNavigation is false) return;

        if (CurrentException is null && _capturedException is null) return;

        // LocationChanged is raised off the renderer's synchronization context in a Blazor Server app.
        _ = InvokeAsync(() => HandleRecover(BitErrorBoundaryRecoverReason.Navigation));
    }
}
