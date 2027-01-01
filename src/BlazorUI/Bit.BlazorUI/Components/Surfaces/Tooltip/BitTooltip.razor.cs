
namespace Bit.BlazorUI;

/// <summary>
/// Tooltip briefly describes an unlabeled control or adds a bit of information to a labeled one, in a
/// small surface that is shown next to what it belongs to for as long as the pointer or the keyboard
/// stays on it.
/// </summary>
/// <remarks>
/// The tooltip is shown on hover and on focus by default, is dismissed by the Escape key - from the
/// anchor, or from anywhere while the pointer rests on it - and is hoverable, so that the pointer may
/// travel into it: the three things WCAG 1.4.13 asks of content shown on hover or focus. It names or describes its anchor according to its
/// <see cref="Relationship"/>, and a row of them wrapped in a <see cref="BitTooltipGroup"/> shares its
/// delays and shows one tooltip at a time. It is laid out purely in CSS, next to the anchor inside the
/// flow of the page, so it needs no positioning pass and nothing of JavaScript beyond copying the
/// relationship onto the anchor, taking the Escape key and noticing a press outside a tooltip a click
/// opened; a surface that has to escape an overflow, flip to the side with room, or
/// hold interactive content of its own is what BitCallout is for.
/// </remarks>
public partial class BitTooltip : BitComponentBase
{
    // The pending show and hide, so that a trigger arriving while one of them waits out its delay takes
    // over from it instead of both landing. Each waiter keeps its own reference to the source it made,
    // so a waiter that is cancelled never clears the field a newer one has already claimed.
    private CancellationTokenSource? _showDelayTokenSource;
    private CancellationTokenSource? _hideDelayTokenSource;

    // Set the first time the tooltip is shown, which is what a lazily rendered content waits for. It is
    // never unset: a content that has been rendered once stays rendered, so showing the tooltip again is
    // a class change rather than a render of everything in it.
    private bool _contentRendered;

    // The two reasons a tooltip is on the screen, kept apart so that one of them ending does not take the
    // tooltip away while the other still holds it: a pointer leaving an anchor the keyboard is still on
    // would otherwise hide a tooltip that the focus is asking for, and the other way round.
    private bool _isPointerOver;
    private bool _isFocusWithin;

    // Whether the focus inside the anchor arrived there by being pressed on rather than tabbed to. A
    // pointer that presses a control focuses it, and answering that focus would show the tooltip a second
    // time for the same pointer and then keep it on the screen after the pointer has gone; this is what
    // :focus-visible does for CSS, done by hand because the focus events carry no such flag.
    private bool _isFocusFromPointer;

    // Whether the tooltip on the screen is the one the tap that is still under way put there. A touch
    // sends the enter, the down and the up of a single tap one after another, so without this the tap
    // that shows the tooltip would be taken for a click on it as well and undo itself.
    private bool _isShownByTouch;

    // Whether the tooltip on the screen is one a click, a tap or a keyboard press of the anchor opened. Such a
    // tooltip is not held by a pointer or a focus that can end, so what dismisses it is the next thing the
    // user does somewhere else on the page - which the focus leaving the anchor is what both a click
    // outside it and a Tab away from it come down to.
    private bool _isShownByClick;

    // Whether a pointer is pressed somewhere inside the component - on the anchor or on the tooltip itself.
    // The focus a press takes off the anchor is the press and not the user leaving, which is what tells the
    // two apart for a tooltip a click opened: a Tab away dismisses it, a press on its own text does not.
    private bool _isPressWithin;

    // Whether a tap inside the component has ended without the focus having moved since. The browser moves the
    // focus of a tap with the mouse events it sends after the touch ones, so after the up and the leave that end
    // the press above: the focus such a tap takes off the anchor is still the tap, not the user leaving. The next
    // focus change, press or key puts it back, so that a Tab away after a tap that moved no focus is heard.
    private bool _isTapFocusPending;

    // Whether the press under way on the anchor found the tooltip on the screen. The touch timer can take the
    // tooltip away while the finger is still down, and the up of that press must not bring it back.
    private bool _isPressOnShown;

    // The relationship last mirrored onto the anchor, so that the round trip to the DOM is made when what
    // it would write has actually changed rather than once per render.
    private string _syncedAria = string.Empty;

    // The reference the JS side calls back with an Escape it has taken for this tooltip. It is made on the first
    // render, so a tooltip that is only ever prerendered never registers anything.
    private DotNetObjectReference<BitTooltip>? _dotnetObj;

    // The id the JS side registered this tooltip under, which is the one it is disposed by: the Id parameter
    // may change after the first render, while the root element the listeners were set up on stays the same.
    private string? _registeredId;



    private string _tooltipId => $"{_Id}-ttp";

    // The delays the group above fills in for a tooltip that was left without one of its own. A tooltip
    // that names its delay keeps it, even where the value it names is the same as the default.
    private int _ShowDelay => HasNotBeenSet(nameof(ShowDelay)) ? Group?.ShowDelay ?? ShowDelay : ShowDelay;

    private int _HideDelay => HasNotBeenSet(nameof(HideDelay)) ? Group?.HideDelay ?? HideDelay : HideDelay;

    private bool HasContent => Template is not null || Text.HasValue();

    // A tooltip that cannot be shown describes nothing, so nothing is pointed at it either.
    private bool HasAccessibleContent => HasContent && Disabled is false;

    // A tooltip whose shown state is handed to it and never handed back cannot be driven by anything
    // that happens on the page: the page owns it, and the triggers below leave it alone.
    private bool IsControlledExternally => ShownHasBeenSet && ShownChanged.HasDelegate is false;

    // The one attribute the relationship comes down to, which the markup declares on the root element and
    // the anchor inside it is given a copy of. An empty one is a tooltip that declares nothing.
    private string AriaAttribute => HasAccessibleContent
        ? Relationship switch
        {
            BitTooltipRelationship.Description => "aria-describedby",
            BitTooltipRelationship.Label => "aria-labelledby",
            _ => string.Empty
        }
        : string.Empty;



    [Inject] private IJSRuntime _js { get; set; } = default!;



    /// <summary>
    /// The group this tooltip belongs to, which fills in the delays it was left without and keeps it the
    /// only tooltip of the group on the screen.
    /// </summary>
    [CascadingParameter] private BitTooltipGroup? Group { get; set; }

    /// <summary>
    /// Gets or sets the cascading parameters for the tooltip component.
    /// </summary>
    /// <remarks>
    /// The intended use is to allow shared configuration or settings to be applied to multiple tooltip components through the <see cref="BitParams"/> component.
    /// </remarks>
    [CascadingParameter(Name = BitTooltipParams.ParamName)]
    public BitTooltipParams? CascadingParameters { get; set; }



    /// <summary>
    /// Where along <see cref="Placement"/> the tooltip lines up with its anchor (default is centered on it).
    /// </summary>
    /// <remarks>
    /// The axis is the one the side leaves free: a tooltip above or below its anchor is aligned horizontally,
    /// one beside it vertically. An alignment lines the tooltip's own edge up with the same edge of the anchor
    /// and lets it grow away from it - Start puts the edge the tooltip starts at on the edge the anchor starts
    /// at - which is the rule BitCallout and BitDropMenu follow too. Start and End are logical, so an alignment
    /// on the horizontal axis follows the reading direction while one on the vertical axis reads top to bottom
    /// in either. Left and Right are
    /// physical and keep a tooltip above or below its anchor on the same side of the screen in both reading
    /// directions, the way <see cref="Placement"/>'s own physical pair does; Top and Bottom are the vertical axis's
    /// physical pair and line a tooltip beside its anchor up with its top or its bottom, which Start and End do too.
    /// A pair used off its own axis - Left or Right beside the anchor, Top or Bottom above or below it - centers the
    /// tooltip along the axis it has.
    /// </remarks>
    [Parameter]
    public BitPlacement Alignment { get; set; } = BitPlacement.Center;

    /// <summary>
    /// Alias of ChildContent.
    /// </summary>
    [Parameter] public RenderFragment? Anchor { get; set; }

    /// <summary>
    /// The size in pixels of the arrow that points at the anchor, which is the length of the side of the
    /// square it is drawn from. Leaving it unset keeps the size the theme gives it.
    /// </summary>
    [Parameter, ResetStyleBuilder] public int? ArrowSize { get; set; }

    /// <summary>
    /// The content inside of tooltip tag, It can be Any custom tag or a text.
    /// </summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>
    /// Custom CSS classes for different parts of the BitTooltip.
    /// </summary>
    [Parameter, ResetClassBuilder] public BitTooltipClassStyles? Classes { get; set; }

    /// <summary>
    /// The general color of the tooltip, which colors its surface and the arrow along with it.
    /// </summary>
    [Parameter, ResetClassBuilder] public BitColor? Color { get; set; }

    /// <summary>
    /// Default value of the Shown parameter.
    /// </summary>
    [Parameter] public bool? DefaultShown { get; set; }

    /// <summary>
    /// Expands the tooltip's own element to 100% of the available width, so that the anchor inside it
    /// keeps the width it would have had without a tooltip around it.
    /// </summary>
    /// <remarks>
    /// The tooltip wraps its anchor in an element of its own, which is laid out inline and is therefore
    /// only as wide as what it holds. A block-level anchor - a text field, a button meant to fill a
    /// column - would be shrunk to its content by that, and this is what keeps it stretched.
    /// </remarks>
    [Parameter, ResetClassBuilder] public bool FullWidth { get; set; }

    /// <summary>
    /// Hides the arrow of tooltip.
    /// </summary>
    [Parameter] public bool HideArrow { get; set; }

    /// <summary>
    /// Delay (in milliseconds) before hiding the tooltip.
    /// </summary>
    /// <remarks>
    /// It is the grace an <see cref="Interactive"/> tooltip needs while the pointer crosses the gap
    /// between the anchor and the tooltip, and the pause that keeps a tooltip from flickering while the
    /// pointer skims across a row of anchors. Leaving it alone inside a <see cref="BitTooltipGroup"/>
    /// takes the delay the group sets for all of its tooltips.
    /// </remarks>
    [Parameter] public int HideDelay { get; set; } = 0;

    /// <summary>
    /// Hides the tooltip when the anchor is clicked, which is what a tooltip on a control that does
    /// something when pressed - opening a dialog, submitting a form - owes the reader: its own text has
    /// been read by then, and leaving it over whatever the click brought up only gets in the way.
    /// </summary>
    /// <remarks>
    /// It is the plain hide of a tooltip shown by the hover or the focus, and it answers Enter and Space
    /// on the anchor the way it answers the pointer. A tooltip the press is meant to open and close
    /// instead is <see cref="ShowOnClick"/>, which takes the press over when it is on.
    /// </remarks>
    [Parameter] public bool HideOnClick { get; set; }

    /// <summary>
    /// Lets the pointer travel into the tooltip and stay there without it being hidden, which is what
    /// WCAG 1.4.13 asks of content shown on hover, and what a tooltip whose text has to be read across,
    /// magnified or selected needs. It defaults to true.
    /// </summary>
    /// <remarks>
    /// The gap between the anchor and the tooltip is bridged by an invisible margin around the tooltip,
    /// so the pointer never leaves the component on its way over. Turning it off hands the pointer back to
    /// whatever lies under the tooltip - which is then hidden the moment the pointer leaves the anchor - and
    /// is only for a tooltip that covers something the pointer has to reach. A tooltip that holds something
    /// to click or to type in is a callout rather than a tooltip: it has to take the focus, which a tooltip
    /// never does.
    /// </remarks>
    [Parameter, ResetClassBuilder] public bool Interactive { get; set; } = true;

    /// <summary>
    /// Holds the content of the tooltip out of the DOM until the tooltip is first shown, and keeps it
    /// rendered from then on. The element the relationship points at is still on the page from the
    /// start, but it is empty until then, so the accessible name or description the tooltip provides
    /// is only there once the tooltip has been shown for the first time.
    /// </summary>
    [Parameter] public bool LazyRender { get; set; }

    /// <summary>
    /// The maximum width of the tooltip as a CSS value (e.g. "20rem"), beyond which its text wraps onto
    /// another line instead of the tooltip growing wider. Leaving it unset keeps the cap the theme gives
    /// it, and a value of "none" takes the cap off.
    /// </summary>
    [Parameter, ResetStyleBuilder] public string? MaxWidth { get; set; }

    /// <summary>
    /// Removes the fade the tooltip is shown and hidden with, so that it simply appears.
    /// </summary>
    [Parameter, ResetClassBuilder] public bool NoAnimation { get; set; }

    /// <summary>
    /// Keeps the Escape key from dismissing the tooltip.
    /// </summary>
    /// <remarks>
    /// Dismissing content shown on hover or focus without moving either of them is what WCAG 1.4.13 asks
    /// for, so only turn it off for a tooltip that obscures nothing. A shown tooltip takes the Escape that
    /// dismisses it for itself, pressed on its anchor or anywhere while the pointer rests on it, so a
    /// dialog or a callout around it is not closed by the same press; with this on, the key goes on to them.
    /// A key pressed on a component inside the anchor that acts on Escape itself - a text field it clears,
    /// a dropdown whose list it closes - dismisses the tooltip and still reaches that component. A control of
    /// your own that acts on the key says so with <c>data-bit-esc="claim"</c> on the element it listens on,
    /// rendered only while it is going to act on it.
    /// </remarks>
    [Parameter] public bool NoDismissOnEscape { get; set; }

    /// <summary>
    /// Keeps a touch or a pen from showing the tooltip at all, leaving the anchor to answer the tap alone.
    /// </summary>
    /// <remarks>
    /// A touch screen has no pointer that hovers, so a tap both presses the anchor and shows the tooltip
    /// over whatever the press brought up. Turn it off for a tooltip that only repeats what a touch user
    /// can already read; leave it on where the tooltip is the only place the text is.
    /// </remarks>
    [Parameter] public bool NoTouch { get; set; }

    /// <summary>
    /// The distance in pixels between the anchor and the tooltip, which is also the room the arrow is
    /// drawn in. An arrow that reaches further than this is given the room it needs anyway, so this is
    /// the smallest distance rather than the exact one. Leaving it unset keeps the distance the theme
    /// gives it.
    /// </summary>
    [Parameter, ResetStyleBuilder] public int? Offset { get; set; }

    /// <summary>
    /// The callback that is called when the tooltip is hidden.
    /// </summary>
    [Parameter] public EventCallback OnHide { get; set; }

    /// <summary>
    /// The callback that is called when the tooltip is shown.
    /// </summary>
    [Parameter] public EventCallback OnShow { get; set; }

    /// <summary>
    /// The callback that is called when the tooltip is shown or hidden, with the new state.
    /// </summary>
    [Parameter] public EventCallback<bool> OnToggle { get; set; }

    /// <summary>
    /// The side of the anchor the tooltip is placed on (default is above it).
    /// </summary>
    /// <remarks>
    /// Start and End follow the reading direction - Start is the left of the anchor in an LTR tooltip and the
    /// right of it in an RTL one - which is what a tooltip that reads as part of its anchor wants. Left and
    /// Right stay on the same side of the screen in either direction, for a tooltip aimed at the edge of a
    /// fixed layout. Center and the two combined values name no side of the anchor and leave the tooltip above it.
    /// </remarks>
    [Parameter]
    public BitPlacement Placement { get; set; } = BitPlacement.Top;

    /// <summary>
    /// What the tooltip is to the anchor it belongs to: the description of a control that has a name of
    /// its own, the name of one that has none, or nothing at all.
    /// </summary>
    /// <remarks>
    /// It decides which of aria-describedby and aria-labelledby the anchor is given, and is declared for
    /// as long as there is a tooltip to declare it with rather than only while it is on the screen. The
    /// tooltip declares it on the element it wraps the anchor in and copies it onto the first focusable
    /// control inside that element, since a name or a description is computed on the element that has the
    /// focus; an anchor that names one of its own keeps it.
    /// </remarks>
    [Parameter] public BitTooltipRelationship Relationship { get; set; }

    /// <summary>
    /// Delay (in milliseconds) before showing the tooltip.
    /// </summary>
    /// <remarks>
    /// It applies to the pointer only: a tooltip reached with the keyboard or opened by a click is shown
    /// at once, since the user asked for it rather than merely passed over it. Leaving it alone inside a
    /// <see cref="BitTooltipGroup"/> takes the delay the group sets for all of its tooltips, and the
    /// group also drops the delay entirely while another of its tooltips is still fresh in mind.
    /// </remarks>
    [Parameter] public int ShowDelay { get; set; } = 0;

    /// <summary>
    /// The visibility state of the tooltip.
    /// </summary>
    [Parameter, TwoWayBound]
    public bool Shown { get; set; }

    /// <summary>
    /// Turns the anchor into a toggle for the tooltip, which is shown by a press of it and taken away by
    /// the next one.
    /// </summary>
    /// <remarks>
    /// Enter and Space are a press of the anchor as much as the pointer is, so a tooltip only the click
    /// shows can still be opened from the keyboard. What dismisses it, besides a second press, is the
    /// Escape key, a press anywhere outside the component and a Tab away from the anchor; a press on the
    /// tooltip itself - to select its text - leaves it open. It takes the press over from
    /// <see cref="HideOnClick"/>.
    /// </remarks>
    [Parameter] public bool ShowOnClick { get; set; }

    /// <summary>
    /// Determines shows tooltip on focus. It defaults to true, so that a tooltip reached with the
    /// keyboard is shown the way it is to a pointer.
    /// </summary>
    [Parameter] public bool ShowOnFocus { get; set; } = true;

    /// <summary>
    /// Determines shows tooltip on hover.
    /// </summary>
    [Parameter] public bool ShowOnHover { get; set; } = true;

    /// <summary>
    /// The size of the tooltip, which sets the size of its text and the padding around it.
    /// </summary>
    [Parameter, ResetClassBuilder] public BitSize? Size { get; set; }

    /// <summary>
    /// Custom CSS styles for different parts of the BitTooltip.
    /// </summary>
    [Parameter, ResetStyleBuilder] public BitTooltipClassStyles? Styles { get; set; }

    /// <summary>
    /// The content you want inside the tooltip.
    /// </summary>
    [Parameter] public RenderFragment? Template { get; set; }

    /// <summary>
    /// The text of tooltip to show.
    /// </summary>
    [Parameter] public string? Text { get; set; }

    /// <summary>
    /// The time in milliseconds a tooltip shown by a touch stays before it hides itself. A touch leaves
    /// no pointer behind that can leave the anchor again, so without it the tooltip would stay for good.
    /// Zero leaves it shown until something else hides it.
    /// </summary>
    [Parameter] public int TouchHideDelay { get; set; } = 1500;

    /// <summary>
    /// The time in milliseconds a touch has to rest on the anchor before the tooltip is shown, which turns
    /// a tap that only meant to press the anchor into a press that leaves the tooltip out of it. Zero shows
    /// the tooltip on the tap itself.
    /// </summary>
    /// <remarks>
    /// A tap both presses the anchor and asks for the tooltip, so a tooltip shown at once lands over
    /// whatever the press brought up; a delay here is what makes the tooltip a long press of its own.
    /// <see cref="NoTouch"/> is the way to leave the touch to the anchor altogether.
    /// </remarks>
    [Parameter] public int TouchShowDelay { get; set; }

    /// <summary>
    /// The stacking order of the tooltip surface and its arrow. Leaving it unset keeps the one the theme
    /// gives every popup surface in the library.
    /// </summary>
    /// <remarks>
    /// The tooltip is laid out inside the flow of the page rather than at the end of the body, so it is
    /// stacked against whatever the page puts around its anchor. This is the way past a neighbour that
    /// would otherwise be painted over it.
    /// </remarks>
    [Parameter, ResetStyleBuilder] public int? ZIndex { get; set; }



    /// <summary>
    /// The id of the element the text of the tooltip is rendered in, which is what an anchor of your own
    /// points its aria-describedby or aria-labelledby at.
    /// </summary>
    /// <remarks>
    /// The relationship the tooltip declares of its own accord is on the element wrapping the anchor. A
    /// screen reader computes the description of the control that has the focus, so an anchor that is a
    /// plain HTML element of yours is better off carrying the reference itself; give the tooltip an
    /// <see cref="BitComponentBase.Id"/> and this is the id to point at.
    /// </remarks>
    public string TooltipId => _tooltipId;



    /// <summary>
    /// Shows the tooltip programmatically, at once and regardless of the triggers it is configured with,
    /// unless it is disabled.
    /// </summary>
    public async Task Show()
    {
        if (Disabled) return;

        CancelPendingDelays();

        await SetShown(true);
    }

    /// <summary>
    /// Hides the tooltip programmatically, at once and regardless of the delays it is configured with.
    /// </summary>
    public async Task Hide()
    {
        CancelPendingDelays();

        await SetShown(false);
    }

    /// <summary>
    /// Toggles the tooltip to show/hide it.
    /// </summary>
    public Task Toggle() => Shown ? Hide() : Show();



    protected override string RootElementClass => "bit-ttp";

    protected override void RegisterCssClasses() => ClassBuilder.Register(BuildCssClasses);

    private void BuildCssClasses(BitCssParts parts)
    {
        parts.Add(Classes?.Root);

        parts.Add(FullWidth, "bit-ttp-flw");

        parts.Add(Interactive, "bit-ttp-itr");

        parts.Add(NoAnimation, "bit-ttp-nan");

        parts.Add(BitCssClasses.Size(Size, "bit-ttp"));

        parts.Add(BitCssClasses.Color(Color, "bit-ttp"));
    }

    protected override void RegisterCssStyles() => StyleBuilder.Register(BuildCssStyle);

    private void BuildCssStyle(BitCssParts parts)
    {
        parts.Add(Styles?.Root);

        // The three measurements the placement rules read. They are declared on the root element, so a
        // value handed over here beats the default the stylesheet leaves on that same element.
        if (Offset.HasValue)
        {
            parts.Add(FormattableString.Invariant($"--bit-ttp-offset:{Offset.Value}px"));
        }

        if (ArrowSize.HasValue)
        {
            parts.Add($"--bit-ttp-arrow-size:{ArrowSize.Value}px");
        }

        if (MaxWidth.HasValue())
        {
            parts.Add($"--bit-ttp-max-width:{MaxWidth}");
        }

        if (ZIndex.HasValue)
        {
            parts.Add(FormattableString.Invariant($"--bit-ttp-zindex:{ZIndex.Value}"));
        }
    }

    protected override async Task OnInitializedAsync()
    {
        // The cascaded values are applied before anything below reads them: LazyRender decides here whether the
        // content is rendered up front, and it may well be one of them.
        CascadingParameters?.UpdateParameters(this);

        Group?.Register(this);

        if (ShownHasBeenSet is false && DefaultShown.HasValue)
        {
            await AssignShown(DefaultShown.Value);
        }

        _contentRendered = LazyRender is false || Shown;

        await base.OnInitializedAsync();
    }

    protected override async Task OnParametersSetAsync()
    {
        CascadingParameters?.UpdateParameters(this);

        // A tooltip that is turned off while it is shown takes its content off the screen with it,
        // instead of leaving behind a surface that nothing on the page can dismiss any more. The reasons
        // it was on the screen for go with it, so turning it back on does not bring it straight back.
        if (Disabled)
        {
            _isPointerOver = false;
            _isFocusWithin = false;
            _isFocusFromPointer = false;
            _isShownByClick = false;

            if (Shown)
            {
                CancelPendingDelays();

                await SetShown(false);
            }
        }

        if (Shown)
        {
            _contentRendered = true;
        }

        await base.OnParametersSetAsync();
    }



    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);

        if (firstRender && IsDisposed is false)
        {
            _dotnetObj = DotNetObjectReference.Create(this);

            // One call for both halves of the first render - the Escape listeners, and the relationship copied
            // onto the anchor - so a page of tooltips makes one round trip per tooltip rather than two.
            _syncedAria = AriaAttribute;
            _registeredId = _Id;

            try
            {
                await _js.BitUtilsSetupTooltip(_registeredId, _tooltipId, _syncedAria, _dotnetObj);
            }
            catch (JSDisconnectedException) { } // we can ignore this exception here

            return;
        }

        await SyncAnchorAria();
    }

    /// <summary>
    /// The keyboard is moving the focus after a press of the anchor that gave it none: WebKit focuses no button a pointer
    /// presses. The focus that comes next is the keyboard's, not the one that press would have brought.
    /// </summary>
    [JSInvokable("OnPressOver")]
    public void _OnPressOver()
    {
        if (_isFocusWithin) return;

        _isFocusFromPointer = false;
    }

    /// <summary>
    /// The Escape the JS side took for this tooltip: pressed with the keyboard inside it, or anywhere on the page
    /// while the pointer rests on it. The key goes no further than the tooltip, so a dialog around it stays open.
    /// </summary>
    [JSInvokable("OnEscape")]
    public async Task _OnEscape()
    {
        if (IsDisposing) return;

        await DismissByEscape();
    }

    /// <summary>
    /// A press the JS side saw land outside the component while a press of the anchor held the tooltip open.
    /// Safari and every touch browser leave a pressed button unfocused, so the focus leaving it - which is what
    /// dismisses such a tooltip elsewhere - never arrives there, and neither does it for an anchor that is not
    /// focusable at all.
    /// </summary>
    [JSInvokable("OnOutsidePress")]
    public async Task _OnOutsidePress()
    {
        if (IsDisposing) return;
        if (IsControlledExternally) return;
        if (_isShownByClick is false || Shown is false) return;

        _isPointerOver = false;

        await HideAfterDelay(0);
    }

    // The root element carries the relationship the tooltip declares, but the element the reader actually
    // lands on is the control the consumer put inside it, so the relationship is copied onto that one as
    // well - a describedby or a labelledby on a container that is neither focusable nor interactive is one
    // no screen reader ever reads. Only when what it would write has changed: the attribute is written from
    // JavaScript, so a call per render would be a round trip per render for something that changes with the
    // relationship alone.
    private async Task SyncAnchorAria()
    {
        if (IsDisposed) return;

        var attribute = AriaAttribute;

        if (_syncedAria == attribute) return;

        _syncedAria = attribute;

        try
        {
            await _js.BitUtilsSyncAriaDescription(_Id, _tooltipId, attribute);
        }
        catch (JSDisconnectedException) { } // we can ignore this exception here
    }

    private async Task ShowAfterDelay(int delay, bool byTouch = false)
    {
        if (Disabled) return;

        CancelPendingDelays();

        if (delay > 0)
        {
            var tokenSource = _showDelayTokenSource = new CancellationTokenSource();
            var owned = false;

            try
            {
                await Task.Delay(delay, tokenSource.Token);
            }
            catch (OperationCanceledException) { return; }
            finally
            {
                // Only the waiter that still owns the field clears it: a newer show has already put its
                // own source there, and clearing that one would leave it impossible to cancel.
                owned = ReferenceEquals(_showDelayTokenSource, tokenSource);
                if (owned) _showDelayTokenSource = null;
                tokenSource.Dispose();
            }

            // A leave (or a newer show) that came once the delay had already run out - while its continuation was
            // still waiting for the dispatcher - can no longer fault the delay, only take the source out of the
            // field, so a waiter that no longer owns it was called off all the same. The page may also have taken
            // the shown state over meanwhile, and a show it refuses must not be noted below as one a tap made.
            if (owned is false || IsDisposed || Disabled || IsControlledExternally) return;
        }

        // Only the tap that puts the tooltip on the screen is noted, never one that finds it already there: the
        // up of that one is a press like any other. With ShowOnClick the tap is also the press that opened the
        // tooltip, so the next one and a press outside dismiss it. Both are noted ahead of the render, which
        // tells the JS side about the latter.
        if (byTouch && Shown is false)
        {
            _isShownByTouch = true;
            _isShownByClick = ShowOnClick;
        }

        await SetShown(true);
    }

    private async Task HideAfterDelay(int delay)
    {
        CancelPendingDelays();

        if (delay > 0)
        {
            var tokenSource = _hideDelayTokenSource = new CancellationTokenSource();
            var owned = false;

            try
            {
                await Task.Delay(delay, tokenSource.Token);
            }
            catch (OperationCanceledException) { return; }
            finally
            {
                owned = ReferenceEquals(_hideDelayTokenSource, tokenSource);
                if (owned) _hideDelayTokenSource = null;
                tokenSource.Dispose();
            }

            // The same as the show's: an enter that came once the delay had run out still calls the hide off.
            if (owned is false || IsDisposed) return;
        }

        await SetShown(false);
    }

    private void CancelPendingDelays()
    {
        var showTokenSource = _showDelayTokenSource;
        _showDelayTokenSource = null;
        showTokenSource?.Cancel();
        showTokenSource?.Dispose();

        var hideTokenSource = _hideDelayTokenSource;
        _hideDelayTokenSource = null;
        hideTokenSource?.Cancel();
        hideTokenSource?.Dispose();
    }

    private async Task SetShown(bool value)
    {
        if (Shown == value) return;

        if (await AssignShown(value) is false) return;

        if (value)
        {
            _contentRendered = true;
        }
        else
        {
            _isShownByClick = false;
        }

        // The one render of a show or a hide (see RendersAfterEvents), ahead of the callbacks so none of them delays it.
        // The state can be reached from a delay that has outlived the event handler which started it, or from code of the
        // page, hence the dispatcher.
        await InvokeAsync(StateHasChanged);

        if (value)
        {
            // A group holds one tooltip at a time, so the one that has just been shown takes the place of
            // whichever of its siblings was on the screen before it.
            if (Group is not null)
            {
                await Group.NotifyShown(this);
            }

            await OnShow.InvokeAsync();
        }
        else
        {
            Group?.NotifyHidden();

            await OnHide.InvokeAsync();
        }

        await OnToggle.InvokeAsync(value);
    }

    // The pointer and the focus crossing the anchor change nothing on screen until they show or hide the tooltip, which
    // renders itself (see SetShown).
    private protected override bool RendersAfterEvents => false;

    // Whether one of the two reasons a tooltip stays on the screen is still standing. It is what keeps a
    // pointer leaving an anchor from taking away the tooltip the keyboard on it is still asking for.
    private bool IsHeldByHover => ShowOnHover && _isPointerOver;

    private bool IsHeldByFocus => ShowOnFocus && _isFocusWithin && _isFocusFromPointer is false;

    private async Task HandlePointerEnter(PointerEventArgs e)
    {
        if (IsControlledExternally) return;

        if (IsTouch(e) && NoTouch) return;

        _isPointerOver = true;

        if (ShowOnHover is false) return;

        // A touch has no pointer that hovers: the enter and the leave arrive back to back around the
        // tap, so the tooltip is shown for as long as the press lasts - at once, or after the press has
        // lasted long enough to be a request of its own - and then hides itself after a while instead.
        if (IsTouch(e))
        {
            await ShowAfterDelay(TouchShowDelay, byTouch: true);

            // The press ended before the tooltip was due, so the leave that ended it took the waiting show
            // with it: there is nothing on the screen to hide again, and the tap that ended it is a tap
            // like any other - the up it ends with is not the one that has to be kept from undoing a
            // tooltip nothing put on the screen.
            if (Shown is false) return;

            if (TouchHideDelay > 0)
            {
                await HideAfterDelay(TouchHideDelay);
            }

            return;
        }

        // The group hands the tooltip its delay when it has none of its own, and takes the delay away
        // altogether while another tooltip of the group is still fresh in mind.
        await ShowAfterDelay(Group?.ShouldSkipShowDelay(this) is true ? 0 : _ShowDelay);
    }

    private async Task HandlePointerLeave(PointerEventArgs e)
    {
        if (IsControlledExternally) return;

        if (IsTouch(e) && NoTouch) return;

        var wasHeldByHover = IsHeldByHover;

        _isPointerOver = false;
        _isPressWithin = false;
        _isPressOnShown = false;

        // A press that has not been followed by a focus of its own leaves nothing behind once the pointer
        // is gone, so the next keyboard arrival is answered as the keyboard rather than as that press. A tap
        // is the exception: the focus it gives its anchor comes with the mouse events the browser sends after
        // the touch ones, so after this leave, and taken for the keyboard it would hold the tooltip on the
        // screen past TouchHideDelay - and show one a quick tap was meant to leave out of TouchShowDelay.
        if (_isFocusWithin is false && IsTouch(e) is false) _isFocusFromPointer = false;

        // A tap the pointer up of which never arrived - one that was cancelled, or taken by something
        // else on the page - leaves nothing for the next tap to be measured against.
        _isShownByTouch = false;

        if (wasHeldByHover is false) return;

        // The leave that follows a tap would take the tooltip away the instant it was shown; the touch
        // timer the enter above started is what hides that one. A press that ended before the tooltip was
        // due is a tap that only meant to press the anchor, and the show still waiting on it goes with it.
        if (IsTouch(e))
        {
            if (Shown is false) CancelPendingDelays();

            return;
        }

        // The keyboard is still on the anchor, so the tooltip it asked for stays where it is.
        if (IsHeldByFocus) return;

        await HideAfterDelay(_HideDelay);
    }

    private async Task HandleFocusIn()
    {
        if (IsControlledExternally) return;

        _isFocusWithin = true;
        _isTapFocusPending = false;

        if (IsHeldByFocus is false) return;

        // Reaching a control with the keyboard is asking for the tooltip rather than passing over it, so
        // the hover delay - which is there to keep a pointer crossing the page quiet - does not apply.
        await ShowAfterDelay(0);
    }

    private async Task HandleFocusOut()
    {
        if (IsControlledExternally) return;

        var wasHeldByFocus = IsHeldByFocus;
        var wasShownByClick = _isShownByClick && Shown;
        var isPressWithin = _isPressWithin || _isTapFocusPending;

        _isFocusWithin = false;
        _isFocusFromPointer = false;
        _isTapFocusPending = false;

        // A tooltip a press of the anchor opened is held by nothing that can end on its own, so what
        // dismisses it is the next thing the user does elsewhere: a Tab away from the anchor takes the focus
        // off it, and so does a click elsewhere in the browsers that focus what is clicked (the JS side
        // answers the press itself in the ones that do not). A focus lost to a press inside the component is
        // not that: it is a press on the anchor again, or on the text of the tooltip - which is no focusable
        // thing and so takes the focus to the body - and the tooltip stays opened by it. A hover that holds
        // the tooltip keeps it as well, and the pointer leaving is then what dismisses it.
        if (wasShownByClick)
        {
            if (isPressWithin || IsHeldByHover) return;

            await HideAfterDelay(0);

            return;
        }

        if (wasHeldByFocus is false) return;

        // The pointer is still on the anchor, so the tooltip it is hovering stays where it is.
        if (IsHeldByHover) return;

        await HideAfterDelay(_HideDelay);
    }

    private void HandlePointerDown(PointerEventArgs e)
    {
        // Any button moves the focus, so the focus lost to any of them belongs to the press.
        _isPressWithin = true;
        _isTapFocusPending = false;

        // The focus that follows a press is the press, not the keyboard, and the tooltip is already being
        // shown by the pointer that made it. Recording it here is what lets the focus in the moment after
        // be told apart from a tab that reached the same control.
        if (e.Button != 0) return;

        _isFocusFromPointer = true;
        _isPressOnShown = Shown;
    }

    private async Task HandlePointerUp(PointerEventArgs e)
    {
        var wasPressOnShown = _isPressOnShown;

        EndPress(e);

        if (IsControlledExternally) return;

        if (IsTouch(e) && NoTouch) return;

        // Only the primary button acts: the secondary one belongs to the context menu of the page.
        if (e.Button != 0) return;

        // The tap that has just put the tooltip on the screen is not also a click on it, or the same tap
        // would show the tooltip and take it away again in the one gesture.
        if (IsTouch(e) && _isShownByTouch)
        {
            _isShownByTouch = false;

            return;
        }

        if (ShowOnClick)
        {
            if (Shown)
            {
                await HideAfterDelay(0);
            }
            else if (wasPressOnShown is false)
            {
                _isShownByClick = true;

                await ShowAfterDelay(0);
            }

            return;
        }

        if (HideOnClick is false) return;

        // The pointer that pressed the anchor is still on it, so the hover that showed the tooltip is
        // given up along with it: nothing is left to put the tooltip back until the pointer leaves and
        // comes again.
        _isPointerOver = false;

        await HideAfterDelay(0);
    }

    private async Task HandleKeyDown(KeyboardEventArgs e)
    {
        // A focus that moves from here on is the keyboard's, not that of a tap that came before it.
        _isTapFocusPending = false;

        if (IsControlledExternally) return;

        // The JS side takes an Escape that dismisses a shown tooltip before it reaches this handler, so this is
        // only the answer while that side is not set up yet - and a repeat of it, which finds the tooltip
        // already hidden, for a key it let through to a component inside the anchor that answers Escape itself.
        // Only the plain key, as on the JS side: an Escape with a modifier goes on to the surface around the tooltip.
        // A key cancelling an IME composition never gets here (see Utils.stopComposingEscape).
        if (e.Key is "Escape")
        {
            if (e.IsPlainEscape() is false) return;

            await DismissByEscape();

            return;
        }

        // Enter and Space are how a keyboard presses the anchor, so they are answered the way the pointer
        // pressing it is: a click-driven tooltip is toggled, and one that steps aside for a click steps
        // aside for these as well. Without it a tooltip that only the click shows would be one the keyboard
        // could never open. The key is left to travel on to the anchor, which is what is being pressed.
        if (e.Key is not ("Enter" or " ")) return;

        // A key held down is one press, not a stream of them: a click-driven tooltip would otherwise flicker
        // on and off for as long as the key auto-repeats.
        if (e.Repeat) return;

        if (ShowOnClick)
        {
            if (Shown)
            {
                _isShownByClick = false;

                await HideAfterDelay(0);
            }
            else
            {
                _isShownByClick = true;

                await ShowAfterDelay(0);
            }

            return;
        }

        if (HideOnClick is false) return;
        if (Shown is false) return;

        // As with the pointer, what showed the tooltip is given up along with it, so that nothing puts it
        // back until the anchor is left and reached again.
        _isPointerOver = false;
        _isFocusFromPointer = true;

        await HideAfterDelay(0);
    }

    private async Task DismissByEscape()
    {
        if (IsControlledExternally) return;
        if (NoDismissOnEscape) return;
        if (Shown is false) return;

        // The dismissal has to outlive the pointer and the focus that are still on the anchor, or the
        // tooltip would be back the moment anything asked the triggers again.
        _isPointerOver = false;
        _isFocusFromPointer = true;
        _isShownByClick = false;

        await HideAfterDelay(0);
    }

    private static bool IsTouch(PointerEventArgs e) => e.PointerType is "touch" or "pen";

    // Bound so that their propagation can be stopped, which is what keeps a pointer pressed or released inside
    // the tooltip from reaching the handlers on the root. All they note is that a press is under way inside the
    // component, so the focus it takes to the body is not taken for the user leaving.
    private void HandleSurfacePointerDown(PointerEventArgs e)
    {
        _isPressWithin = true;
        _isTapFocusPending = false;
    }

    private void HandleSurfacePointerUp(PointerEventArgs e) => EndPress(e);

    private void EndPress(PointerEventArgs e)
    {
        _isPressWithin = false;
        _isPressOnShown = false;

        // Only a finger's: a mouse and a pen move the focus while they are still down.
        _isTapFocusPending = e.PointerType is "touch";
    }

    // The way the group takes a sibling off the screen. It leaves a tooltip the page itself is driving
    // alone, since a state that was handed over is not the group's to change, and it gives up the reasons
    // the tooltip was shown for so that nothing puts it straight back.
    internal async Task HideFromGroup()
    {
        if (IsControlledExternally) return;
        if (Shown is false) return;

        _isPointerOver = false;
        _isFocusWithin = false;
        _isFocusFromPointer = false;
        _isShownByClick = false;

        await Hide();
    }

    protected override async ValueTask DisposeAsync(bool disposing)
    {
        if (IsDisposed || disposing is false) return;

        Group?.Unregister(this);

        CancelPendingDelays();

        // The JS listeners go first, so that nothing they call back with lands on a component that is already
        // disposed; the callbacks check IsDisposed as well, for a call that was on its way before this one.
        if (_dotnetObj is not null)
        {
            try
            {
                if (_registeredId is not null)
                {
                    await _js.BitUtilsDisposeTooltip(_registeredId);
                }
            }
            catch (JSDisconnectedException) { } // we can ignore this exception here
            finally
            {
                _dotnetObj.Dispose();
            }
        }

        await base.DisposeAsync(disposing);
    }

    // The two parameters are handed to the stylesheet as they are - a class for the side and one for the
    // alignment along the axis that side leaves free - rather than resolved here into a side of the screen.
    // The logical values are drawn with logical properties and a direction sign the stylesheet reads off
    // :dir(rtl), so the browser resolves them once, against the direction the tooltip is actually laid out
    // in: the one it was given, or the page's when it was given none.
    private string GetTooltipClasses()
    {
        var visibility = Shown ? "bit-ttp-vis " : string.Empty;

        // Center and the two combined values name no side of the anchor, so they leave the tooltip where an
        // unset Placement would put it.
        var side = Placement switch
        {
            BitPlacement.Bottom => "bit-ttp-btm",
            BitPlacement.Left => "bit-ttp-lft",
            BitPlacement.Right => "bit-ttp-rgt",
            BitPlacement.Start => "bit-ttp-sta",
            BitPlacement.End => "bit-ttp-end",
            _ => "bit-ttp-top"
        };

        // A tooltip above or below its anchor is aligned horizontally, one beside it vertically. The vertical
        // axis reads top to bottom in either direction, so Start and End are its Top and Bottom. Each axis's
        // physical pair only means anything on its own axis; off it, like every value without an edge, it
        // centers the tooltip.
        var alignment = Placement is BitPlacement.Left or BitPlacement.Right or BitPlacement.Start or BitPlacement.End
            ? Alignment switch
            {
                BitPlacement.Top or BitPlacement.Start => "bit-ttp-atp",
                BitPlacement.Bottom or BitPlacement.End => "bit-ttp-abm",
                _ => "bit-ttp-avc"
            }
            : Alignment switch
            {
                BitPlacement.Start => "bit-ttp-ast",
                BitPlacement.End => "bit-ttp-aen",
                BitPlacement.Left => "bit-ttp-alf",
                BitPlacement.Right => "bit-ttp-arg",
                _ => "bit-ttp-ahc"
            };

        return $"{visibility}{side} {alignment}";
    }



    // The tooltip script finds its anchor, the root, by its id.
    internal override bool _NeedsRootId => true;
}
