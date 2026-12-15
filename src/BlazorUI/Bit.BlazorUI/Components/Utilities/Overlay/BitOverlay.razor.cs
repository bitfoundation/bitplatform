namespace Bit.BlazorUI;

/// <summary>
/// The Overlay component is used to provide emphasis on a particular element or parts of it. It signals to
/// the user of a state change within the application and can be used for creating loaders, dialogs and more.
/// </summary>
/// <remarks>
/// The Overlay is the bare layer the dialog surfaces of the library (Modal, Panel, Dialog) draw behind
/// themselves: a single element that covers the screen - or, with <see cref="AbsolutePosition"/>, the
/// container it was declared inside of - catches the clicks meant for what it covers, and shows whatever
/// content it was given. The dialog behaviors that follow from holding the keyboard (a dialog role, focus
/// trapping) belong to those surfaces; what the Overlay itself offers is the layer, its dismissal and the
/// scroll handling - the counted hold it takes on the scroller it was told to hold, and the gestures it
/// hands on to the one it was told to leave scrolling.
/// <br/>
/// A click dismisses the Overlay only where it is the layer that was clicked: the content it hosts is what
/// the user is reaching past the layer for, so neither a click on it nor a press that began on it and
/// ended on the layer takes the Overlay away. Escape is the keyboard's way of doing the same, wherever the
/// focus is (<see cref="NoDismissOnEscape"/>). Every click is reported through <see cref="OnClick"/> all
/// the same, and <see cref="Blocking"/> takes both dismissals away.
/// </remarks>
public partial class BitOverlay : BitComponentBase
{
    private float _offsetTop;
    private bool _internalIsOpen;
    // Which opening or closing is the current one, so that a run still waiting on the browser can tell it
    // has been overtaken by the next. Taking the scroller is asked for over the wire, and an Overlay closed
    // while that call was still out would otherwise report itself opened after it had already reported
    // itself closed.
    private int _lifecycle;
    // Whether the press the click on the way belongs to started on the content rather than on the layer
    // around it. A press that starts inside the content and ends on the layer - the last stretch of a text
    // selection dragged past the edge of a box - reports its click on the Overlay, since that is where the
    // two ends of it meet, and a dismissal on that click is the one dismissal the user never asked for.
    // It stays false while nothing has been pressed at all, so a click raised on its own still dismisses.
    private bool _pressedOnContent;
    // Whether the overflow of a scroller was actually toggled during the open sequence, so the close
    // sequence hands it back if and only if it was taken, regardless of later changes to AutoToggleScroll.
    // The scroller is snapshotted with it, so the close restores the same one even when ScrollerElement or
    // ScrollerSelector changed while the Overlay was open.
    private bool _scrollToggledOnOpen;
    private ElementReference? _scrollerElementOnToggle;
    private string? _scrollerSelectorOnToggle;
    // Whether the gestures that land on the Overlay are being handed to a scroller behind it, and which
    // scroller they were aimed at when the forwarding was registered, so an Overlay pointed somewhere else
    // while it is open takes the forwarding back and makes it again.
    private bool _scrollForwarded;
    private string? _forwardedScrollerSelector;
    private ElementReference? _forwardedScrollerElement;
    // Whether the Escape presses are being watched for, which they are only while the Overlay is open, since
    // the watch is on the window.
    private bool _escapeWatched;
    // The id the Escape handling was set up under: the root is found by it, and it is torn down under the same id
    // even where the Id changed while it was up.
    private string? _escapeId;
    private DotNetObjectReference<BitOverlay>? _dotnetObj;



    [Inject] private IJSRuntime _js { get; set; } = default!;



    // The scroller of the application shell the Overlay was declared inside of, cascaded by BitAppShell
    // under this name. A shell scrolls a region of its own rather than the page, so the body of such an app
    // never scrolls and toggling its overflow takes nothing away: this is the element to toggle instead, for
    // an Overlay that has not been pointed at a scroller of its own. Taken by name rather than off
    // BitAppShell.Container because the shell lives in Bit.BlazorUI.Extras, which this assembly cannot
    // reference.
    [CascadingParameter(Name = "BitAppShell.Container")]
    private ElementReference? AppShellContainer { get; set; }

    /// <summary>
    /// Gets or sets the cascading parameters for the overlay component.
    /// </summary>
    /// <remarks>
    /// This property receives its value from an ancestor component via Blazor's cascading parameter mechanism.
    /// <br />
    /// The intended use is to allow shared configuration or settings to be applied to multiple overlay components through the <see cref="BitParams"/> component.
    /// </remarks>
    [CascadingParameter(Name = BitOverlayParams.ParamName)]
    public BitOverlayParams? CascadingParameters { get; set; }



    /// <summary>
    /// When true, the Overlay will be positioned absolute instead of fixed, so that it covers the element
    /// it was declared inside of rather than the screen.
    /// </summary>
    /// <remarks>
    /// The element it is declared inside of has to establish a containing block of its own
    /// (<c>position: relative</c>) for this to place the Overlay over it rather than over the page.
    /// </remarks>
    [Parameter, ResetClassBuilder, ResetStyleBuilder]
    public bool AbsolutePosition { get; set; }

    /// <summary>
    /// When true, the scroll behavior of the scroller element behind the overlay will be disabled while the
    /// Overlay is open and handed back once it closes.
    /// </summary>
    /// <remarks>
    /// The scroller is named by <see cref="ScrollerElement"/> or <see cref="ScrollerSelector"/>; when
    /// neither is set it is the scroller of the application shell the Overlay is inside of, and the page
    /// (<c>body</c>) when it is inside none. The room the scrollbar took is added back as padding for as
    /// long as the overflow is off, so that taking it away shifts nothing sideways in the frame the Overlay
    /// appears in, and the holds are counted: two Overlays holding the same scroller both hold it, and it
    /// is only handed back once the last of them closes.
    /// <br/>
    /// The offset the scroller was left at is what an <see cref="AbsolutePosition"/> Overlay is pushed down
    /// by, so that it stays where the eye left it rather than jumping to the top of the scroller it is laid
    /// out in.
    /// <br/>
    /// It is read for as long as the Overlay is open rather than at the opening alone, so an Overlay told
    /// to hold its scroller - or pointed at another one - while it is open takes the hold there and then,
    /// and one told to let go hands it back without waiting to be closed.
    /// <br/>
    /// This is the whole of the scroll locking the dialog surfaces of the library do: the hold it takes is
    /// the counted, compensated one a <c>BitModal</c> takes on the page, asked for the other way round -
    /// the Overlay is a layer of the consumer's own, so it holds nothing until it is told to, where a
    /// Modal is a dialog and holds the page unless it is told not to.
    /// </remarks>
    [Parameter] public bool AutoToggleScroll { get; set; }

    /// <summary>
    /// When enabled, prevents the Overlay from being light dismissed by clicking on the layer or by pressing
    /// the Escape key.
    /// </summary>
    /// <remarks>
    /// The click is still reported through <see cref="OnClick"/>, which is what makes that the place to
    /// react to a click the Overlay refuses to be closed by - and the place to close it on terms of the
    /// consumer's own. Only the layer itself dismisses the Overlay either way - a click on the content it
    /// hosts never does - so this is for the Overlay that has to stay up until whatever it is showing has
    /// been dealt with.
    /// </remarks>
    [Parameter] public bool Blocking { get; set; }

    /// <summary>
    /// The content of the Overlay.
    /// </summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>
    /// The initial opening state of the Overlay in the uncontrolled mode, which is when the
    /// <see cref="IsOpen"/> parameter is not set.
    /// </summary>
    [Parameter] public bool? DefaultIsOpen { get; set; }

    /// <summary>
    /// When true, the Overlay and its content will be shown.
    /// </summary>
    /// <remarks>
    /// A closed Overlay is marked <c>inert</c> from the moment it closes, so the page it fades away from takes
    /// the pointer and the keyboard back at once rather than once the fade has played out.
    /// </remarks>
    [Parameter, ResetClassBuilder, TwoWayBound]
    public bool IsOpen { get; set; }

    /// <summary>
    /// Renders the Overlay in full mode that gives it an opaque background using the theme's overlay
    /// background color.
    /// </summary>
    /// <remarks>
    /// The Overlay catches the clicks meant for what it covers either way; this is what makes it dim it as
    /// well, without a stylesheet of the consumer's own. It is transparent otherwise, for the overlays that
    /// are a click catcher rather than a backdrop.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public bool ModeFull { get; set; }

    /// <summary>
    /// Prevents the Overlay from being dismissed by pressing the Escape key, while a click on the layer still
    /// dismisses it.
    /// </summary>
    /// <remarks>
    /// Escape dismisses an open Overlay the way a click on its layer does - the keyboard's equivalent of that
    /// click - wherever the focus is: an Overlay does not take the focus when it opens, so it is most often
    /// still on the control that opened it. A press something else had the better claim to is left alone: an
    /// open dropdown or menu closing its popup, a control that prevented the key's default, a dialog the focus
    /// is inside of, or another Overlay opened over this one. <see cref="Blocking"/> takes this dismissal away
    /// as well.
    /// </remarks>
    [Parameter] public bool NoDismissOnEscape { get; set; }

    /// <summary>
    /// Callback that is called when the overlay is clicked.
    /// </summary>
    /// <remarks>
    /// Invoked for every click on an open Overlay - the ones on its content included, and the ones a
    /// <see cref="Blocking"/> Overlay refuses to be closed by - and invoked before the Overlay closes.
    /// Since a click on the content no longer closes the Overlay by itself, this is also what closes one on
    /// terms of the consumer's own: an <c>OnClick</c> that sets <see cref="IsOpen"/> to false brings back
    /// the dismissal from anywhere the Overlay used to do without being asked.
    /// </remarks>
    [Parameter] public EventCallback<MouseEventArgs> OnClick { get; set; }

    /// <summary>
    /// Callback that is called when the Overlay has closed.
    /// </summary>
    /// <remarks>
    /// Reports the state change rather than the gesture behind it, so it is invoked however the Overlay was
    /// closed: a click on it, the <see cref="IsOpen"/> binding, <see cref="Close"/> and <see cref="Toggle"/>
    /// alike. It is invoked after the scroller the Overlay was holding has been handed back, which is what
    /// makes it the place to do whatever has to happen once the page is the user's again.
    /// </remarks>
    [Parameter] public EventCallback OnClose { get; set; }

    /// <summary>
    /// Callback that is called when the Overlay has opened.
    /// </summary>
    /// <remarks>
    /// Reports the state change rather than the gesture behind it, so it is invoked however the Overlay was
    /// opened - the <see cref="IsOpen"/> binding, <see cref="Open"/>, <see cref="Toggle"/>, and the first
    /// render of one that starts open through <see cref="DefaultIsOpen"/> - and after the scroller it holds
    /// has been taken.
    /// </remarks>
    [Parameter] public EventCallback OnOpen { get; set; }

    /// <summary>
    /// Where the content is placed on the layer.
    /// </summary>
    /// <remarks>
    /// The content stretches over the whole of the layer when this is not set, which is what a surface of the
    /// consumer's own that sizes itself wants; <see cref="BitPosition.Center"/> is the scrim that centers a
    /// loader or a message. The <c>Start</c> / <c>End</c> members are the direction-aware counterparts of the
    /// <c>Left</c> / <c>Right</c> ones.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public BitPosition? Position { get; set; }

    /// <summary>
    /// The element reference of the scroller whose scrolling is taken away while the Overlay is open, for
    /// the layouts whose scroller is not the page and cannot be named by a selector.
    /// </summary>
    /// <remarks>
    /// Takes precedence over <see cref="ScrollerSelector"/> when both are set, and over the scroller a
    /// <c>BitAppShell</c> cascades. Read only by <see cref="AutoToggleScroll"/>, which is what takes the
    /// scrollbar away.
    /// </remarks>
    [Parameter] public ElementReference? ScrollerElement { get; set; }

    /// <summary>
    /// The CSS selector of the scroller element whose scrolling is taken away while the Overlay is open,
    /// for <see cref="AutoToggleScroll"/>.
    /// </summary>
    /// <remarks>
    /// An Overlay inside a <c>BitAppShell</c> holds the shell's scroller without being told to, since the
    /// shell cascades it; the page (<c>body</c>) is what is held when there is no shell and this is not
    /// set, which is the scroller of an ordinary page. Any other layout that scrolls a region of its own
    /// names that region here, since holding a page that never scrolls holds nothing.
    /// <br/>
    /// The scroller named here is also the one an Overlay that is <em>not</em> holding it hands the wheel
    /// and the touch drag it catches to. A fixed layer chains those gestures to the document, which in
    /// such a layout is not the thing that scrolls, so the page would otherwise read as held by an Overlay
    /// that holds nothing.
    /// </remarks>
    [Parameter] public string? ScrollerSelector { get; set; }

    /// <summary>
    /// The layer the Overlay is stacked at, which takes over from the one the whole library shares.
    /// </summary>
    /// <remarks>
    /// It is what an Overlay that has to sit above (or below) another surface of the page needs: a fixed
    /// Overlay sits at the library's shared overlay layer otherwise, and an <see cref="AbsolutePosition"/>
    /// one carries no z-index of its own at all, covering nothing but its own earlier siblings.
    /// </remarks>
    [Parameter, ResetStyleBuilder]
    public int? ZIndex { get; set; }



    /// <summary>
    /// Opens the Overlay, unless it is disabled.
    /// </summary>
    public async Task Open()
    {
        if (Disabled) return;

        if (IsOpen) return;

        if (await AssignIsOpen(true) is false) return;

        StateHasChanged();
    }

    /// <summary>
    /// Closes the Overlay. It closes whether or not the Overlay is enabled, so that an Overlay disabled
    /// while it was open can still be taken off the screen by the code that owns it.
    /// </summary>
    public async Task Close()
    {
        if (IsOpen is false) return;

        if (await AssignIsOpen(false) is false) return;

        StateHasChanged();
    }

    /// <summary>
    /// Opens the Overlay when it is closed, and closes it when it is open.
    /// </summary>
    public Task Toggle() => IsOpen ? Close() : Open();



    protected override string RootElementClass => "bit-ovl";

    protected override void OnInitialized()
    {
        // The uncontrolled starting state, which only applies while the consumer is not driving IsOpen
        // itself. It is read once here rather than every time the parameters are set, so that closing an
        // uncontrolled Overlay is not undone by the next render.
        if (IsOpenHasBeenSet is false && DefaultIsOpen.HasValue)
        {
            IsOpen = DefaultIsOpen.Value;
        }

        base.OnInitialized();
    }

    protected override void RegisterCssStyles() => StyleBuilder.Register(BuildCssStyle);

    private void BuildCssStyle(BitCssParts parts)
    {
        if (ZIndex is not null)
        {
            parts.Add(FormattableString.Invariant($"z-index:{ZIndex}"));
        }

        // Only an absolutely positioned Overlay is laid out inside the scroller AutoToggleScroll takes the
        // overflow off, so only that one is pushed down by the room it gave back. An Overlay anchored to
        // the screen is positioned against the viewport, which never moved.
        if (AbsolutePosition && _offsetTop > 0)
        {
            parts.Add(FormattableString.Invariant($"top:{_offsetTop}px"));
        }
    }

    protected override void RegisterCssClasses() => ClassBuilder.Register(BuildCssClasses);

    private void BuildCssClasses(BitCssParts parts)
    {
        parts.Add(IsOpen, "bit-ovl-opn");
        parts.Add(ModeFull, "bit-ovl-mfl");
        parts.Add(AbsolutePosition, "bit-ovl-abs");
        parts.Add(Position switch
        {
            BitPosition.TopLeft => "bit-ovl-tlf",
            BitPosition.TopCenter => "bit-ovl-tcr",
            BitPosition.TopRight => "bit-ovl-trg",
            BitPosition.TopStart => "bit-ovl-tst",
            BitPosition.TopEnd => "bit-ovl-ten",
            BitPosition.CenterLeft => "bit-ovl-clf",
            BitPosition.Center => "bit-ovl-ctr",
            BitPosition.CenterRight => "bit-ovl-crg",
            BitPosition.CenterStart => "bit-ovl-cst",
            BitPosition.CenterEnd => "bit-ovl-cen",
            BitPosition.BottomLeft => "bit-ovl-blf",
            BitPosition.BottomCenter => "bit-ovl-bcr",
            BitPosition.BottomRight => "bit-ovl-brg",
            BitPosition.BottomStart => "bit-ovl-bst",
            BitPosition.BottomEnd => "bit-ovl-ben",
            _ => string.Empty
        });
    }

    protected override void OnParametersSet()
    {
        CascadingParameters?.UpdateParameters(this);

        base.OnParametersSet();
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);

        if (_internalIsOpen == IsOpen)
        {
            // The scroll handling is settled on every render rather than only on an opening, since it is
            // what the parameters say it is: an Overlay told to hold its scroller, or aimed at another one,
            // while it is open has to have it taken back or made again there and then.
            await SyncScroll();
            await SyncEscape();
            return;
        }

        // The state this pass is settling, held on to rather than read again: the scroller is asked for
        // over the wire, and an Overlay closed while that call was still out would otherwise be reported
        // as opened. The change that overtook this one is a render of its own, which this same method sees
        // through the next time it runs.
        var isOpen = IsOpen;

        _internalIsOpen = isOpen;

        // Each opening and each closing is a run of its own, so that one still waiting on the browser can
        // tell it has been overtaken by the next: the steps below reach the browser several times over, and
        // on a circuit every one of those waits. What the run that overtook this one settles is the state
        // the Overlay is actually in, so this one stands down rather than reporting the state it was
        // settling after the newer one has already reported the state that replaced it.
        var generation = ++_lifecycle;

        bool Overtaken() => _lifecycle != generation;

        // A press whose click never came - one released outside the window - is not carried into the next
        // opening, where it would refuse the first dismissal for no reason the user could see.
        _pressedOnContent = false;

        if (isOpen)
        {
            await StoreFocusOrigin();
        }
        else
        {
            await RestoreFocusOrigin();
        }

        if (Overtaken()) return;

        var offsetBefore = _offsetTop;

        _offsetTop = 0;

        await ToggleScroll(isOpen);

        // The top-offset means nothing to a closed Overlay, whatever the release call reported back.
        if (isOpen is false)
        {
            _offsetTop = 0;
        }

        if (Overtaken()) return;

        await SyncScrollForward();

        if (Overtaken()) return;

        await SyncEscape();

        if (Overtaken()) return;

        // Only re-rendered when the offset the style reads actually changed, and only where the style
        // reads it at all, so an Overlay anchored to the screen renders nothing twice for an offset it
        // would never carry.
        if (AbsolutePosition && _offsetTop != offsetBefore)
        {
            StyleBuilder.Reset();
            StateHasChanged();
        }

        // The state change is reported here rather than from the places that cause it, so that one report
        // covers every way the Overlay is opened and closed - the binding, the methods, a click on the
        // layer - and lands once the scroller has been taken or handed back rather than before.
        if (isOpen)
        {
            await OnOpen.InvokeAsync();
        }
        else
        {
            await OnClose.InvokeAsync();
        }
    }



    // The layer takes the focus a press on it moves off an input (see the markup), and a layer that is
    // then hidden would leave that focus to drop to the body - the top of the page, as far as the next Tab
    // is concerned. So the element the focus was on as the Overlay opened is remembered, and handed the
    // focus back as it closes, for as long as the focus is still the Overlay's to hand back.
    private async Task StoreFocusOrigin()
    {
        if (IsDisposed || IsRendered is false) return;

        try
        {
            await _js.BitUtilsStoreFocus(UniqueId, scopeId: _Id);
        }
        catch (JSDisconnectedException) { } // we can ignore this exception here
    }

    private async Task RestoreFocusOrigin()
    {
        if (IsDisposed) return;

        try
        {
            await _js.BitUtilsRestoreFocus(UniqueId, onlyWhenLost: true, scopeId: _Id);
        }
        catch (JSDisconnectedException) { } // we can ignore this exception here
    }

    // What the overflow toggle acts on, in the order the consumer's intent is expressed: the element it
    // named, then the selector it named, then the scroller of the application shell the Overlay is inside
    // of, and the page when it is inside none.
    // A reference that is not captured yet points at no element - it is what an Overlay opening on its first
    // render is handed, since an @ref is only assigned once that render is done - and the script would take
    // the bare object it arrives as for a selector and fail on it, taking the circuit down. It counts as not
    // named until it is captured, and the render that hands the captured one over moves the hold onto it.
    private ElementReference? ScrollerElementTarget => Captured(ScrollerElement)
                                                       ?? (ScrollerSelector.HasValue() ? null : Captured(AppShellContainer));

    private static ElementReference? Captured(ElementReference? reference) => reference is { Id.Length: > 0 } ? reference : null;

    // The scroll handling the Overlay does itself: the overflow of the scroller is taken away while the
    // Overlay is open and handed back once it closes, and the room that gave back is what an absolutely
    // positioned Overlay is pushed down by.
    private async Task ToggleScroll(bool isOpen)
    {
        if (isOpen)
        {
            // The decision is recorded as it is taken, and the close reads the record rather than
            // AutoToggleScroll, which may have changed since. A disposed Overlay takes no hold at all: it
            // has no close left to hand one back in.
            _scrollToggledOnOpen = AutoToggleScroll && IsDisposed is false;
            if (_scrollToggledOnOpen is false) return;

            // The scroller is snapshotted with it, so the close hands back the same one even if
            // ScrollerElement / ScrollerSelector changed in the meantime.
            _scrollerElementOnToggle = ScrollerElementTarget;
            _scrollerSelectorOnToggle = ScrollerSelector;
        }
        else
        {
            // Only hand the overflow back if it was actually taken away, regardless of the current value.
            if (_scrollToggledOnOpen is false) return;

            _scrollToggledOnOpen = false;
        }

        try
        {
            if (isOpen)
            {
                // The room the scrollbar took is added back as padding while the overflow is off, so that
                // taking it away shifts nothing sideways in the frame the Overlay appears in - the same
                // compensation the scroll lock of the dialog surfaces has always made.
                _offsetTop = _scrollerElementOnToggle.HasValue
                    ? await _js.BitUtilsLockScrollWithOffset(UniqueId, _scrollerElementOnToggle.Value)
                    : await _js.BitUtilsLockScrollWithOffset(UniqueId, _scrollerSelectorOnToggle ?? "body");
            }
            else
            {
                // The hold is registered under the key, against the scroller it was taken on, so releasing
                // the key hands back that scroller whatever the parameters name now.
                await _js.BitUtilsUnlockScroll(UniqueId);
            }
        }
        catch (JSDisconnectedException) { } // we can ignore this exception here
    }

    // Whether the wheel and the touch drag that land on the Overlay are to be handed to the scroller behind
    // it. The layer is fixed to the viewport, so the browser chains those gestures to the document, which
    // in an application shell - or in any layout that scrolls a region of its own - is not the thing that
    // scrolls: the gesture reaches nothing at all, and a page the Overlay was never told to hold reads as
    // held. Only the Overlay holding nothing wants it - one that took the overflow off its scroller means
    // that scroller to stay still, so moving it from here would undo what it did. Only the one anchored to
    // the screen needs it: an absolutely positioned Overlay is laid out inside the scroller already, so the
    // browser chains to it on its own. And only the one aimed at a scroller of its own can use it, since
    // the page is what the browser already chains to.
    private bool ShouldForwardScroll => IsOpen
                                        && IsRendered
                                        && IsDisposed is false
                                        && AutoToggleScroll is false
                                        && AbsolutePosition is false
                                        && (ScrollerElementTarget.HasValue || ScrollerSelector.HasValue());

    // The two ways an Overlay handles the scroll behind it - taking the overflow off its scroller, and
    // handing the gestures it catches on to it - are one job done two ways, and which of them it is doing
    // can change while it is open: AutoToggleScroll turned on or off, or the Overlay pointed at another
    // scroller. Both were settled at the opening alone before, which left such an Overlay holding the
    // scroller it was pointed at when it opened - or, having stood the forwarding down for a hold it never
    // went on to take, doing neither - until it was closed and opened again. The one it is no longer doing
    // lets go first, so that it is never left doing both to the same scroller at once.
    private async Task SyncScroll()
    {
        var offsetBefore = _offsetTop;

        // The hold is registered against the scroller it was taken on rather than against the parameter
        // that named it, so an Overlay pointed somewhere else lets go of the one it holds before it takes
        // the one it is pointed at now.
        if (_scrollToggledOnOpen && (AutoToggleScroll is false ||
                                     _scrollerSelectorOnToggle != ScrollerSelector ||
                                     Nullable.Equals(_scrollerElementOnToggle, ScrollerElementTarget) is false))
        {
            await ToggleScroll(false);

            _offsetTop = 0;
        }

        await SyncScrollForward();

        if (AutoToggleScroll && IsOpen && _scrollToggledOnOpen is false)
        {
            _offsetTop = 0;

            await ToggleScroll(true);
        }

        // Only re-rendered when the offset the style reads actually changed, and only where the style reads
        // it at all - which is also what keeps this from rendering on every render of every Overlay.
        if (AbsolutePosition && _offsetTop != offsetBefore)
        {
            StyleBuilder.Reset();
            StateHasChanged();
        }
    }

    private async Task SyncScrollForward()
    {
        // The forwarding is registered against the scroller it was aimed at when it was made, so an Overlay
        // pointed somewhere else while it is open takes it back and makes it again.
        if (_scrollForwarded && (_forwardedScrollerSelector != ScrollerSelector ||
                                 Nullable.Equals(_forwardedScrollerElement, ScrollerElementTarget) is false))
        {
            await StopForwardScroll();
        }

        if (ShouldForwardScroll)
        {
            await ForwardScroll();
        }
        else
        {
            await StopForwardScroll();
        }
    }

    private async Task ForwardScroll()
    {
        if (_scrollForwarded) return;

        _scrollForwarded = true;
        _forwardedScrollerSelector = ScrollerSelector;
        var element = ScrollerElementTarget;
        _forwardedScrollerElement = element;

        try
        {
            if (element.HasValue)
            {
                await _js.BitUtilsForwardScroll(UniqueId, _Id, element.Value);
            }
            else
            {
                await _js.BitUtilsForwardScroll(UniqueId, _Id, _forwardedScrollerSelector);
            }
        }
        catch (JSDisconnectedException) { } // we can ignore this exception here
    }

    // Takes the forwarding back, and only what was registered, so an Overlay never ends up handing gestures
    // to a scroller it has already let go of.
    private async Task StopForwardScroll()
    {
        if (_scrollForwarded is false) return;

        _scrollForwarded = false;
        _forwardedScrollerSelector = null;
        _forwardedScrollerElement = null;

        try
        {
            await _js.BitUtilsStopForwardScroll(UniqueId);
        }
        catch (JSDisconnectedException) { } // we can ignore this exception here
    }

    // The presses are watched for while the Overlay is open, whether or not it goes on to answer them: the
    // script hands a press made outside of every layer to the topmost one alone, so an Overlay that refuses the
    // key - a blocking loader over a lighter one - still has to be on that stack, or the press would fall through
    // to the Overlay underneath it. Whether it is answered is _OnEscape's to decide.
    private bool ShouldWatchEscape => IsOpen && IsRendered && IsDisposed is false;

    // The presses are watched on the window rather than on the layer (Utils.watchLayerEscape): an Overlay does
    // not take the focus when it opens, so the focus is most often still on the control behind it.
    private async Task SyncEscape()
    {
        if (ShouldWatchEscape == _escapeWatched) return;

        if (_escapeWatched)
        {
            await UnwatchEscape();
            return;
        }

        _escapeWatched = true;
        _dotnetObj ??= DotNetObjectReference.Create(this);

        try
        {
            _escapeId = _Id;
            await _js.BitUtilsWatchLayerEscape(_escapeId, _dotnetObj);
        }
        catch (JSDisconnectedException) { } // we can ignore this exception here
    }

    private async Task UnwatchEscape()
    {
        if (_escapeWatched is false) return;

        _escapeWatched = false;

        try
        {
            await _js.BitUtilsUnwatchLayerEscape(_escapeId ?? _Id);
        }
        catch (JSDisconnectedException) { } // we can ignore this exception here
    }

    /// <summary>
    /// Dismisses the Overlay on an Escape the script found to be its own - called by the script only for the
    /// presses nothing else had the better claim to (see Utils.watchLayerEscape).
    /// </summary>
    [JSInvokable("OnEscape")]
    public async Task _OnEscape()
    {
        // The key is the keyboard's equivalent of a click on the layer, so whatever takes the click's dismissal
        // away (Blocking, being disabled) takes the key's as well.
        if (IsDisposing || IsOpen is false || Disabled || Blocking || NoDismissOnEscape) return;

        if (await AssignIsOpen(false) is false) return;

        StateHasChanged();
    }

    // A press on the layer is the start of a dismissal; a press on the content is not, and the content
    // stops its own press from reaching here, so this only ever runs for the one on the layer.
    private void HandleOnMouseDown()
    {
        _pressedOnContent = false;
    }

    private void HandleOnContentMouseDown()
    {
        _pressedOnContent = true;
    }

    // The click on the content is reported like any other, but it never dismisses: the layer is what the
    // user reaches for to put the Overlay away, and the surface it is showing is the thing they are
    // reaching past it for.
    private async Task HandleOnContentClick(MouseEventArgs e)
    {
        _pressedOnContent = false;

        if (Disabled || IsOpen is false) return;

        await OnClick.InvokeAsync(e);
    }

    private async Task HandleOnClick(MouseEventArgs e)
    {
        var pressedOnContent = _pressedOnContent;
        _pressedOnContent = false;

        if (Disabled || IsOpen is false) return;

        await OnClick.InvokeAsync(e);

        if (Blocking) return;

        // The click of a press that began on the content: the pointer only reached the layer on its way
        // back up, which is the last stretch of a selection dragged past the edge of a box rather than the
        // user asking for the Overlay to go away.
        if (pressedOnContent) return;

        await AssignIsOpen(false);
    }



    protected override async ValueTask DisposeAsync(bool disposing)
    {
        if (IsDisposed || disposing is false) return;

        // An Overlay taken off the page while it was open would otherwise leave the scroller it held
        // without its scrollbar for good, and the listeners it registered on its root element behind on a
        // registry that lives as long as the page does.
        await ToggleScroll(false);

        await StopForwardScroll();

        await UnwatchEscape();

        _dotnetObj?.Dispose();

        try
        {
            await _js.BitUtilsForgetFocus(UniqueId);
        }
        catch (JSDisconnectedException) { } // we can ignore this exception here

        await base.DisposeAsync(disposing);
    }



    // The focus restore, the scroll forwarding and the Escape handling find the root by its id.
    internal override bool _NeedsRootId => true;
}
