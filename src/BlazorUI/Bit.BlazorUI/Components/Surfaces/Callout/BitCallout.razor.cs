
namespace Bit.BlazorUI;

/// <summary>
/// A callout is an anchored tip that can be used to teach people or guide them through the app without
/// blocking them. It hosts any content next to an anchor of its own, next to an element elsewhere on the
/// page, or at a point a right-click happened; flips to the side with the most room, takes a side and an
/// alignment of its own where they fit, can be sized in every direction, points at its anchor with an
/// optional arrow, nests inside another callout, and closes on an outside click or the Escape key.
/// </summary>
public partial class BitCallout : BitComponentBase
{
    private string _AnchorId => field ??= $"BitCallout-{UniqueId}-anchor";
    private string _ArrowId => field ??= $"BitCallout-{UniqueId}-arrow";
    private string _BodyId => field ??= $"BitCallout-{UniqueId}-body";
    private string _PointId => field ??= $"BitCallout-{UniqueId}-point";
    private string _ContentId => field ??= $"BitCallout-{UniqueId}-content";
    private string _FooterId => field ??= $"BitCallout-{UniqueId}-footer";
    private string _HeaderId => field ??= $"BitCallout-{UniqueId}-header";
    private string _OverlayId => field ??= $"BitCallout-{UniqueId}-overlay";
    private double? _pointX;
    private double? _pointY;
    private bool _openAfterRender;
    private bool _placeAfterRender;
    // The inline styles the last render gave the callout and its arrow (see OnAfterRenderAsync).
    private string? _renderedStyles;
    // The parameters the last render asked the callout to be placed with (see OnAfterRenderAsync).
    private (BitDropDirection?, bool?, int?, int, BitPlacement?, BitPlacement?, bool, int, int, int?) _renderedPlacement;
    private bool _contentRendered;
    private bool _selfDrivenIsOpen;
    private bool _focusTrapped;
    private bool _focusOriginStored;
    private bool _escapeRegistered;
    // Whether the page's listener is known to be there (see SetupKeyboard): until it is, the callout's own handler answers.
    private bool _escapeListening;
    // What the JS side answered for the Escape Blazor is about to hand a key handler (see _OnEscapeVerdict).
    private readonly BitEscapeVerdict _escapeVerdict = new();
    private bool _tabOutRegistered;
    private bool _scrollLocked;
    private bool _hoverInside;
    private bool _openedByHover;
    private bool? _isHoverDevice;
    private (bool IsOpen, string? HasPopup)? _syncedAria;
    private bool _ariaOnTrigger;
    private string? _swipesKey;
    private CancellationTokenSource? _hoverCts;
    private DotNetObjectReference<BitCallout>? _dotnetObj;
    private DotNetObjectReference<BitCallout>? _swipesDotnetObj;



    [Inject] private IJSRuntime _js { get; set; } = default!;



    /// <summary>
    /// Gets or sets the cascading parameters for the callout component.
    /// </summary>
    /// <remarks>
    /// This property receives its value from an ancestor component via Blazor's cascading parameter mechanism.
    /// <br />
    /// The intended use is to allow shared configuration or settings to be applied to multiple callout components through the <see cref="BitParams"/> component.
    /// </remarks>
    [CascadingParameter(Name = BitCalloutParams.ParamName)]
    public BitCalloutParams? CascadingParameters { get; set; }



    /// <summary>
    /// How the callout is lined up with its anchor along the axis it is not placed on: a callout above or
    /// below the anchor is aligned horizontally, and one beside the anchor is aligned vertically. It
    /// defaults to Start, which lines the callout up with the edge the anchor starts at.
    /// </summary>
    /// <remarks>
    /// The alignment is applied before the callout is kept within the screen, so a callout that would hang
    /// off an edge is still slid back onto it, and the arrow keeps pointing at the anchor either way.
    /// <br />
    /// Start and End are logical on the horizontal axis, so they follow the reading direction there, while the
    /// vertical axis reads top to bottom in both. Each axis's physical pair - Left and Right above or below the
    /// anchor, Top and Bottom beside it - names a side of the screen and only means anything on its own axis:
    /// which side a callout is placed on is settled by the room it finds, so a physical alignment used off its
    /// axis falls back to Start, exactly as leaving this unset does. The two combined values fall back the same
    /// way. This is the rule BitTooltip's Alignment follows, each falling back to its own default.
    /// </remarks>
    [Parameter] public BitPlacement? Alignment { get; set; }

    /// <summary>
    /// The distance in pixels the callout is slid along the axis it is aligned on, off the edge of the
    /// anchor it was lined up with. It runs inwards from whichever edge <see cref="Alignment"/> picked,
    /// so the same value moves a Start-aligned callout and an End-aligned one towards each other, and it
    /// has no edge to slide a centered callout away from. It defaults to zero.
    /// </summary>
    /// <remarks>
    /// It is applied before the callout is kept within the screen, so a callout slid off an edge is still
    /// brought back onto it, and the arrow keeps pointing at the anchor either way.
    /// </remarks>
    [Parameter] public int AlignmentOffset { get; set; }

    /// <summary>
    /// The content of the anchor element of the callout.
    /// </summary>
    /// <remarks>
    /// The anchor is rendered as a plain container around the content given here, so that content should
    /// hold the focusable element the user activates - a button, most of the time. The container carries
    /// the aria-haspopup, aria-controls and aria-expanded relationship of the callout, and a click
    /// anywhere in it toggles the callout.
    /// </remarks>
    [Parameter] public RenderFragment? Anchor { get; set; }

    /// <summary>
    /// The setter function for element reference to the external anchor element.
    /// </summary>
    [Parameter] public Func<ElementReference>? AnchorEl { get; set; }

    /// <summary>
    /// The id of the external anchor element.
    /// </summary>
    [Parameter] public string? AnchorId { get; set; }

    /// <summary>
    /// The id of an element that describes the callout, which the screen readers read after its name - the text
    /// of a callout that teaches something, or the question a confirmation asks.
    /// </summary>
    [Parameter] public string? AriaDescribedBy { get; set; }

    /// <summary>
    /// The id of an element that names the callout, such as a heading inside its content. It takes the place of
    /// the <see cref="Header"/>, which otherwise names the callout, and of the AriaLabel.
    /// </summary>
    /// <remarks>
    /// A callout that reports itself as a dialog - one that traps the focus or is modal - needs a name, and a
    /// heading already on the screen is a better one than a label only the screen readers hear.
    /// </remarks>
    [Parameter] public string? AriaLabelledBy { get; set; }

    /// <summary>
    /// The distance in pixels the arrow drawn by <see cref="ShowArrow"/> is kept away from the corners of
    /// the callout, so that it never lands on a rounded corner, where the radius would cut half of it away.
    /// It defaults to 16, and never drops below the size of the arrow itself.
    /// </summary>
    /// <remarks>
    /// It is what a callout aligned with an edge of a wide anchor needs: the arrow is centered on the
    /// anchor, so a wider padding pulls it back towards the middle of the callout, and a narrower one lets
    /// it sit closer to the corner and stay nearer to what it points at.
    /// </remarks>
    [Parameter] public int? ArrowPadding { get; set; }

    /// <summary>
    /// The size in pixels of the arrow drawn by <see cref="ShowArrow"/>, which is the length of the side of
    /// the square the beak is cut out of. It defaults to 12.
    /// </summary>
    [Parameter] public int? ArrowSize { get; set; }

    /// <summary>
    /// Closes the callout as soon as a click lands anywhere inside it, which is what an action list is
    /// expected to do: picking an item completes the interaction. It is off by default, since a callout
    /// hosting a form or a filter panel is meant to stay open while it is being used.
    /// </summary>
    [Parameter] public bool AutoClose { get; set; }

    /// <summary>
    /// Moves the focus into the callout as soon as it opens, to its first focusable element,
    /// or to the callout itself when it holds none.
    /// </summary>
    /// <remarks>
    /// An element in the content marked with a <c>data-autofocus</c> attribute takes the focus instead,
    /// for the callouts whose first focusable element is not the one worth starting at.
    /// </remarks>
    [Parameter] public bool AutoFocus { get; set; }

    /// <summary>
    /// The color kind of the background of the callout.
    /// </summary>
    [Parameter] public BitColorKind? Background { get; set; }

    /// <summary>
    /// The color kind of the border of the callout.
    /// </summary>
    [Parameter] public BitColorKind? Border { get; set; }

    /// <summary>
    /// The content of the callout.
    /// </summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>
    /// Custom CSS classes for different parts of the callout.
    /// </summary>
    [Parameter, ResetClassBuilder] public BitCalloutClassStyles? Classes { get; set; }

    /// <summary>
    /// The distance in pixels the callout keeps from the edges of the screen when it is placed and when it
    /// is slid back onto it, so that a callout at the edge of the page is not pressed flat against it, and
    /// one under a fixed header or over a fixed toolbar can be kept clear of it. It defaults to 8, and zero
    /// lets the callout go right up to the edges.
    /// </summary>
    /// <remarks>
    /// The padding is taken off the room every side is measured against, so it also decides which side has
    /// enough room for the callout, not only where the callout comes to rest. A callout that fits on the
    /// screen, or between its anchor and the edge, but not along with the padding gives up as much of it as
    /// it takes to stay whole and clear of its anchor.
    /// </remarks>
    [Parameter] public int CollisionPadding { get; set; } = CalloutsJsRuntimeExtensions.DefaultCollisionPadding;

    /// <summary>
    /// Alias for ChildContent.
    /// </summary>
    [Parameter] public RenderFragment? Content { get; set; }

    /// <summary>
    /// The initial opening state of the callout in the uncontrolled mode, which is when the IsOpen
    /// parameter is not set.
    /// </summary>
    [Parameter] public bool? DefaultIsOpen { get; set; }

    /// <summary>
    /// Determines the allowed directions in which the callout should decide to be opened.
    /// </summary>
    [Parameter] public BitDropDirection? Direction { get; set; }

    /// <summary>
    /// Holds the callout to the width of its anchor, so that a content wider than the anchor wraps inside
    /// it instead of stretching it. A callout whose content is narrower stays as narrow as it is.
    /// </summary>
    [Parameter] public bool FixedCalloutWidth { get; set; }

    /// <summary>
    /// The content of a footer that stays at the bottom of the callout while the rest of it scrolls.
    /// </summary>
    /// <remarks>
    /// Setting a header or a footer lays the callout out as a column of header, scrolling body and footer,
    /// and wires the three of them up on its own, which is the id-free version of pointing
    /// <see cref="HeaderId"/>, <see cref="ScrollContainerId"/> and <see cref="FooterId"/> at elements of the
    /// consumer's own. Those parameters still win where they are set.
    /// </remarks>
    [Parameter] public RenderFragment? Footer { get; set; }

    /// <summary>
    /// The id of the footer element that renders at the end of the scrolling container of the callout content.
    /// </summary>
    /// <remarks>
    /// It is the manual version of the <see cref="Footer"/> parameter, for a footer the consumer renders in
    /// the content itself, and it wins over the footer the callout renders when both are given.
    /// </remarks>
    [Parameter] public string? FooterId { get; set; }

    /// <summary>
    /// The distance in pixels between the anchor and the callout. It defaults to zero, which tucks the
    /// callout against its anchor, and applies to whichever side the callout ends up being placed on.
    /// </summary>
    [Parameter] public int Gap { get; set; }

    /// <summary>
    /// The content of a header that stays at the top of the callout while the rest of it scrolls.
    /// </summary>
    /// <remarks>
    /// Setting a header or a footer lays the callout out as a column of header, scrolling body and footer,
    /// and wires the three of them up on its own, which is the id-free version of pointing
    /// <see cref="HeaderId"/>, <see cref="ScrollContainerId"/> and <see cref="FooterId"/> at elements of the
    /// consumer's own. Those parameters still win where they are set.
    /// </remarks>
    [Parameter] public RenderFragment? Header { get; set; }

    /// <summary>
    /// The id of the header element that renders at the top of the scrolling container of the callout content.
    /// </summary>
    /// <remarks>
    /// It is the manual version of the <see cref="Header"/> parameter, for a header the consumer renders in
    /// the content itself, and it wins over the header the callout renders when both are given.
    /// </remarks>
    [Parameter] public string? HeaderId { get; set; }

    /// <summary>
    /// The delay in milliseconds before the callout closes once the pointer leaves the callout and its
    /// anchor in the <see cref="OpenOnHover"/> mode. It bridges the gap between the two, so moving the
    /// pointer from one to the other does not close what the pointer is on its way to. Defaults to 150.
    /// </summary>
    [Parameter] public int HoverCloseDelay { get; set; } = 150;

    /// <summary>
    /// The delay in milliseconds before the callout opens once the pointer enters the anchor in the
    /// <see cref="OpenOnHover"/> mode, so that passing over it on the way somewhere else does not open
    /// the callout. Defaults to 0, which opens it as soon as the pointer arrives.
    /// </summary>
    [Parameter] public int HoverOpenDelay { get; set; }

    /// <summary>
    /// Determines the opening state of the callout.
    /// </summary>
    [Parameter]
    [CallOnSet(nameof(OnSetIsOpen))]
    [ResetClassBuilder, ResetStyleBuilder, TwoWayBound]
    public bool IsOpen { get; set; }

    /// <summary>
    /// Keeps the content of the callout out of the page until the callout is opened for the first time, for
    /// the callouts whose content is expensive enough that rendering it behind a closed callout is a cost of
    /// its own. Once rendered it stays, so whatever state the content holds survives the callout closing.
    /// </summary>
    /// <remarks>
    /// The placement of the callout is measured against its content, so the first opening of a lazy callout
    /// waits for the render that puts the content in it before the callout is placed and shown.
    /// </remarks>
    [Parameter] public bool LazyRender { get; set; }

    /// <summary>
    /// The maximum height of the callout as a CSS value (e.g. "20rem"), beyond which its content scrolls.
    /// It takes over from the automatic cap that otherwise keeps the callout within the room the viewport
    /// leaves, so it should stay within what the shortest screen the callout is used on can show.
    /// </summary>
    [Parameter] public string? MaxHeight { get; set; }

    /// <summary>
    /// The maximum width of the callout as a CSS value (e.g. "20rem"), beyond which its content wraps.
    /// </summary>
    [Parameter] public string? MaxWidth { get; set; }

    /// <summary>
    /// The window width in pixels below which the callout is allowed to hang off the end of the screen
    /// rather than being slid back onto it, for the layouts that scroll sideways on the narrow screens and
    /// would otherwise have the callout pulled away from the anchor it belongs to. Leaving it unset keeps
    /// the callout within the screen at every width.
    /// </summary>
    [Parameter] public int? MaxWindowWidth { get; set; }

    /// <summary>
    /// The minimum width of the callout as a CSS value (e.g. "20rem"), so that a narrow content does not
    /// end up in a cramped callout.
    /// </summary>
    [Parameter] public string? MinWidth { get; set; }

    /// <summary>
    /// Dims the page behind the callout and holds it still while the callout is open, so that the callout
    /// reads as the only thing in play. The overlay still dismisses the callout on a click unless
    /// <see cref="NoDismissOnOutsideClick"/> says otherwise. It implies <see cref="TrapFocus"/>, so the callout
    /// is modal to the keyboard and to the screen readers as well as to the eye.
    /// </summary>
    /// <remarks>
    /// The page is what would otherwise take the wheel and the touch away from the callout, and scrolling
    /// it is also what dismisses a callout, so a modal one keeps the page from scrolling underneath it.
    /// </remarks>
    [Parameter] public bool Modal { get; set; }

    /// <summary>
    /// Keeps the Escape key from dismissing the callout, for the callouts that are only meant to be closed
    /// through their own content.
    /// </summary>
    [Parameter] public bool NoDismissOnEscape { get; set; }

    /// <summary>
    /// Keeps the callout open when a click lands outside of it, and when the page is scrolled or resized
    /// under it - the callout is re-anchored to its anchor instead of being dismissed. Such a callout is
    /// closed programmatically, by its own content, or by another callout opening.
    /// </summary>
    [Parameter] public bool NoDismissOnOutsideClick { get; set; }

    /// <summary>
    /// Keeps the callout open when the page is scrolled or resized under it: the callout follows its anchor
    /// instead of being dismissed, while a click outside of it still closes it.
    /// </summary>
    /// <remarks>
    /// <see cref="NoDismissOnOutsideClick"/> already implies it.
    /// </remarks>
    [Parameter] public bool NoDismissOnScroll { get; set; }

    /// <summary>
    /// Keeps the callout on the <see cref="Placement"/> it was asked for even when there is not enough room for
    /// it there, instead of flipping it to the opposite side. It has nothing to hold in place for a callout
    /// that was not given a side, whose placement is the automatic one to begin with.
    /// </summary>
    /// <remarks>
    /// The callout is still kept within the screen, so one that is forced onto a side without the room for
    /// it ends up overlapping its anchor rather than running off the edge of the page.
    /// </remarks>
    [Parameter] public bool NoFlip { get; set; }

    /// <summary>
    /// Leaves the page its own clicks while the callout is open, by not rendering the overlay that
    /// otherwise covers it. Whatever is underneath the callout can be interacted with, and an interaction
    /// outside of the callout dismisses it unless <see cref="NoDismissOnOutsideClick"/> says otherwise.
    /// </summary>
    /// <remarks>
    /// This is what a context menu needs: the overlay would take the right-click that is meant to move the
    /// menu to a new point, leaving the browser to show its own menu on top of it instead. A
    /// <see cref="Modal"/> callout keeps its overlay, since dimming the page and holding it still is the
    /// whole of what it is for.
    /// </remarks>
    [Parameter] public bool NoOverlay { get; set; }

    /// <summary>
    /// Removes the box-shadow from the callout.
    /// </summary>
    [Parameter] public bool NoShadow { get; set; }

    /// <summary>
    /// The callback that is called when the callout is dismissed.
    /// </summary>
    [Parameter] public EventCallback OnDismiss { get; set; }

    /// <summary>
    /// The callback that is called when the callout is opened.
    /// </summary>
    [Parameter] public EventCallback OnOpen { get; set; }

    /// <summary>
    /// The callback that is called when the callout opens or closes.
    /// </summary>
    [Parameter] public EventCallback<bool> OnToggle { get; set; }

    /// <summary>
    /// Opens the callout when the pointer enters the anchor and closes it when the pointer leaves both the
    /// anchor and the callout, which is what a hover card is expected to do. The anchor keeps toggling the
    /// callout on a click, so the keyboard and the touch screens - where hovering does not exist and this
    /// mode turns itself off - are left with a way to reach it.
    /// </summary>
    [Parameter] public bool OpenOnHover { get; set; }

    /// <summary>
    /// The edge of the screen the responsive panel slides in from, for a <see cref="ResponsiveMode"/> of
    /// Panel. It defaults to End.
    /// </summary>
    /// <remarks>
    /// Left and Right are the physical edges, so they stay where they are named in both directions, whether the
    /// direction is set on the component or inherited from the page; Center and the two combined values name no
    /// edge and fall back to the default.
    /// </remarks>
    [Parameter] public BitPlacement? PanelPlacement { get; set; }

    /// <summary>
    /// The side of the anchor the callout is placed on when there is room for it there. It is a preference
    /// rather than a demand: a callout that does not fit on the side asked for is placed on the opposite
    /// one, and when neither has room the placement falls back to <see cref="Direction"/>, which weighs
    /// every side it allows. Leaving it unset leaves the choice to Direction alone, and
    /// <see cref="NoFlip"/> turns the preference into a demand.
    /// </summary>
    /// <remarks>
    /// Start and End follow the reading direction, while Left and Right stay on the side of the screen they
    /// name in both directions. Center and the two combined values name no side of the anchor and leave the
    /// choice to Direction, exactly as leaving this unset does.
    /// </remarks>
    [Parameter] public BitPlacement? Placement { get; set; }

    /// <summary>
    /// Configures the responsive mode of the callout for the small screens.
    /// </summary>
    [Parameter] public BitResponsiveMode? ResponsiveMode { get; set; }

    /// <summary>
    /// The ARIA role of the callout. It defaults to dialog for a callout that traps the focus, and to
    /// nothing for the others, which leaves the callout as the plain group of content it is.
    /// </summary>
    [Parameter] public string? Role { get; set; }

    /// <summary>
    /// The id of the element which needs to be scrollable in the content of the callout.
    /// </summary>
    [Parameter] public string? ScrollContainerId { get; set; }

    /// <summary>
    /// The vertical offset of the scroll container to consider in the positioning and height calculation of the callout.
    /// A negative value has the callout measure that offset itself, as the height of everything it renders around the scroll container.
    /// </summary>
    [Parameter] public int? ScrollOffset { get; set; }

    /// <summary>
    /// Widens the callout to at least the width of its anchor, so that a callout with little in it still
    /// reads as belonging to what it was opened from. A wider content keeps its own width.
    /// </summary>
    [Parameter] public bool SetCalloutWidth { get; set; }

    /// <summary>
    /// Draws an arrow on the edge of the callout that faces the anchor, pointing at it. The arrow follows
    /// the callout wherever it is placed and is left out on the screens where a responsive callout becomes
    /// a panel, which is sized against the screen rather than placed against the anchor.
    /// </summary>
    [Parameter] public bool ShowArrow { get; set; }

    /// <summary>
    /// Custom CSS styles for different parts of the callout.
    /// </summary>
    [Parameter, ResetStyleBuilder] public BitCalloutClassStyles? Styles { get; set; }

    /// <summary>
    /// Keeps the keyboard inside the callout while it is open: the focus moves into it as it opens, Tab and
    /// Shift+Tab cycle within it instead of running on into the page behind it, and the callout reports
    /// itself as a modal dialog to the screen readers. It is what the callouts that host a form or a filter
    /// panel need, and it implies <see cref="AutoFocus"/>.
    /// </summary>
    [Parameter] public bool TrapFocus { get; set; }

    /// <summary>
    /// The width of the callout as a CSS value (e.g. "20rem"), which a content wider than it wraps inside
    /// rather than stretching. By default the callout is only as wide as its content needs.
    /// <see cref="SetCalloutWidth"/> and <see cref="FixedCalloutWidth"/> are applied after the callout is
    /// measured, so they take precedence over it.
    /// </summary>
    [Parameter] public string? Width { get; set; }



    /// <summary>
    /// Opens the callout programmatically, unless it is disabled.
    /// </summary>
    public async Task Open()
    {
        await OpenCallout();

        await InvokeAsync(StateHasChanged);
    }

    /// <summary>
    /// Opens the callout at a point on the screen rather than against an anchor, which is what a context
    /// menu needs: the callout is placed against the point the way it would be against an anchor, so it
    /// still flips to the side with the most room and is still kept within the screen.
    /// </summary>
    /// <param name="x">The horizontal distance in pixels from the left edge of the visible page.</param>
    /// <param name="y">The vertical distance in pixels from the top edge of the visible page.</param>
    /// <remarks>
    /// Calling it again while the callout is open moves it to the new point instead of reopening it, so a
    /// second right-click somewhere else brings the menu along without it closing and opening again. The
    /// anchor takes over again the next time the callout is opened by anything else.
    /// </remarks>
    public async Task OpenAt(double x, double y)
    {
        if (Disabled) return;

        _pointX = x;
        _pointY = y;

        // The element the callout is placed against is rendered from these coordinates, so both the
        // opening and a move to a new point wait for the render that puts it there.
        if (IsOpen)
        {
            _placeAfterRender = true;
        }
        else
        {
            _selfDrivenIsOpen = true;
            try
            {
                if (await AssignIsOpen(true) is false) return;
            }
            finally
            {
                _selfDrivenIsOpen = false;
            }

            _contentRendered = true;
            _openAfterRender = true;
        }

        // A point is picked, not hovered onto, whatever opened the callout before it was moved there.
        _openedByHover = false;

        await InvokeAsync(StateHasChanged);
    }

    /// <summary>
    /// Opens the callout at the point a mouse event happened, which is what a context menu needs. It is the
    /// <see cref="OpenAt(double, double)"/> above, handed the coordinates of the event.
    /// </summary>
    public Task OpenAt(MouseEventArgs e) => OpenAt(e.ClientX, e.ClientY);

    /// <summary>
    /// Closes the callout programmatically.
    /// </summary>
    public async Task Close()
    {
        // A callout that is already closed has nothing to close, and going through with it would reach
        // the JS side to reposition a callout that is not shown.
        if (IsOpen)
        {
            await CloseCallout();
        }

        await InvokeAsync(StateHasChanged);
    }

    /// <summary>
    /// Lays the open callout out again against what it is placed on, without reopening it: the side, the
    /// alignment and the room the content is given are all decided anew, and the entry animation is not
    /// replayed. It does nothing to a callout that is closed.
    /// </summary>
    /// <remarks>
    /// The callout already follows an anchor that changes size or is moved by the layout of the page while it is
    /// open, and the page scrolling and resizing under it where <see cref="NoDismissOnScroll"/> keeps it open through
    /// that, so this is for what it does not follow: a content of its own that has grown or shrunk.
    /// </remarks>
    public Task Reposition() => IsOpen ? RepositionCallout() : Task.CompletedTask;

    /// <summary>
    /// Toggles the callout to open/close it.
    /// </summary>
    public async Task Toggle()
    {
        if (IsOpen)
        {
            await CloseCallout();
        }
        else
        {
            await OpenCallout();
        }

        await InvokeAsync(StateHasChanged);
    }



    [JSInvokable("CloseCallout")]
    public async Task CloseCalloutBeforeAnotherCalloutIsOpened()
    {
        // The callout has already been hidden by the JS side, which is why nothing is toggled here: the
        // state is all that is left to correct, and going back through the positioning code would only
        // hide a callout that is already hidden - and restore one that is already back where it came
        // from. Assigning the state is what would otherwise take that path, so it is suppressed for it.
        // The focus is deliberately left where it is: whatever took over from this callout is about to
        // take it. What the open set up is taken back in one round trip, the toggle left out (see Callouts.close).
        await ReleaseKeyboardAndScroll();

        _selfDrivenIsOpen = true;
        try
        {
            await DismissCallout();
        }
        finally
        {
            _selfDrivenIsOpen = false;
        }

        StateHasChanged();
    }

    [JSInvokable("OnStart")]
    public Task _OnStart(decimal startX, decimal startY) => Task.CompletedTask;

    [JSInvokable("OnMove")]
    public Task _OnMove(decimal diffX, decimal diffY) => Task.CompletedTask;

    [JSInvokable("OnEnd")]
    public Task _OnEnd(decimal diffX, decimal diffY) => Task.CompletedTask;

    [JSInvokable("OnEscape")]
    public async Task _OnEscape()
    {
        // Escape pressed anywhere in the page while this is the innermost open callout (see Utils.setupEscape),
        // which is how a callout with an external anchor or opened at a point is dismissed from the keyboard:
        // the focus is usually on the trigger that opened it, outside of anything the component renders.
        if (Disabled || IsOpen is false || NoDismissOnEscape) return;

        await CloseCallout();

        await InvokeAsync(StateHasChanged);
    }

    // Sent by the JS side as an Escape goes down inside the root or the callout while it is open, ahead of the keydown
    // Blazor then dispatches, saying whether the press is another's - a surface nested there that has spoken for it
    // first (another callout's anchor, a dialog, a modal, a panel), a part inside them that claimed it (see
    // Utils.claimEscape), a popup opened from inside them that closes on it - rather than the callout's (see
    // Utils.watchNestedEscape, which Callouts.toggle sets up with the open). Only those presses are answered, and the
    // one after them, so one that never reaches a handler is overwritten before the next one is read (BitEscapeVerdict).
    [JSInvokable("OnEscapeVerdict")]
    public void _OnEscapeVerdict(bool foreign)
    {
        _escapeVerdict.Set(foreign);
    }

    [JSInvokable("OnTabOut")]
    public async Task _OnTabOut()
    {
        // The callout may have been closed by something else - the parent, a scroll - while this call was on its
        // way, and closing it again would reach the JS side to reposition a callout that is not shown.
        if (IsOpen is false) return;

        // The JS side has already moved the focus on to the page past the trigger, so closing the callout finds no
        // focus of its own to hand back and leaves it where the Tab key took it.
        await CloseCallout();

        await InvokeAsync(StateHasChanged);
    }

    [JSInvokable("OnClose")]
    public async Task _OnClose()
    {
        // The same race as the one above, between the page-level dismissal and anything else closing the callout.
        if (IsOpen is false) return;

        await CloseCallout();

        await InvokeAsync(StateHasChanged);
    }



    protected override string RootElementClass => "bit-clo";

    protected override void RegisterCssClasses() => ClassBuilder.Register(BuildCssClasses);

    private void BuildCssClasses(BitCssParts parts)
    {
        parts.Add(Classes?.Root);

        parts.Add(IsOpen, "bit-clo-opn");

        if (IsOpen)
        {
            parts.Add(Classes?.Opened);
        }
    }

    protected override void RegisterCssStyles() => StyleBuilder.Register(BuildCssStyle);

    private void BuildCssStyle(BitCssParts parts)
    {
        parts.Add(Styles?.Root);

        if (IsOpen)
        {
            parts.Add(Styles?.Opened);
        }
    }

    protected override void OnInitialized()
    {
        // The uncontrolled starting state. The callout itself can only be shown once the DOM exists,
        // so the actual opening is deferred to the first render like an initially set IsOpen is.
        if (IsOpenHasBeenSet is false && DefaultIsOpen.HasValue)
        {
            IsOpen = DefaultIsOpen.Value;
        }

        _openAfterRender = IsOpen;
        _contentRendered = IsOpen;

        base.OnInitialized();
    }

    protected override void OnParametersSet()
    {
        CascadingParameters?.UpdateParameters(this);

        base.OnParametersSet();
    }

    protected override async Task OnParametersSetAsync()
    {
        await base.OnParametersSetAsync();

        await CloseWhenUnavailable();

        // The swipe gestures are registered against the callout with the geometry they were set up with,
        // and all of the inputs of that geometry are parameters that can change at runtime (the responsive
        // mode itself can be bound to a media query), so re-register whenever any of them does.
        if (IsRendered && GetSwipesKey() != _swipesKey)
        {
            await DisposeSwipes();
            await SetupSwipes();
        }

        // The focus trap and the scroll lock are registered against the open callout, so turning either of
        // them on or off while the callout is open has to reach the already registered one rather than
        // wait for the next time it opens.
        if (IsRendered && IsOpen)
        {
            if (KeepsFocus)
            {
                await DisposeTabOut();
                await SetupFocusTrap();
            }
            else
            {
                await DisposeFocusTrap();
                await SetupTabOut();
            }

            if (Modal)
            {
                await SetupScrollLock();
            }
            else
            {
                await DisposeScrollLock();
            }
        }
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);

        // Whether the pointer of the device can hover at all decides both whether the hover mode applies
        // and whether the overlay may stop taking the clicks, so it is resolved before the callout is
        // interacted with rather than on the first hover, and only for the callouts that ask for it.
        if (OpenOnHover && _isHoverDevice is null)
        {
            _isHoverDevice = await GetIsHoverDevice();

            StateHasChanged();
        }

        if (firstRender)
        {
            _dotnetObj = DotNetObjectReference.Create(this);

            await SetupSwipes();
        }

        // An opening that waited for this render says it is open in its own call (see ShowCallout).
        if ((_openAfterRender && IsOpen && Anchor is not null) is false)
        {
            await SyncAnchorAria();
        }

        // The inline style of the callout and of its arrow carries what the parameters ask for (MaxHeight, Width,
        // MinWidth, MaxWidth, ArrowSize, Styles), and the positioning code writes its own into the same attribute:
        // a render that changes the first takes the second away with it, which would leave an open callout hidden
        // and unplaced. So an open callout whose parameters changed what it renders inline is laid out again, which
        // is also what a callout that has just changed size needs.
        var renderedStyles = $"{GetCalloutStyles()}|{GetArrowStyles()}";
        var stylesChanged = firstRender is false && renderedStyles != _renderedStyles;
        _renderedStyles = renderedStyles;

        // The script places the callout with what it was opened with, so an open callout whose placement parameters
        // changed hands it the new ones, which lays it out again as well.
        var renderedPlacement = (Direction, ExplicitRtl, MaxWindowWidth, Gap, Placement, Alignment, NoFlip, CollisionPadding, AlignmentOffset, ArrowPadding);
        var placementChanged = firstRender is false && renderedPlacement != _renderedPlacement;
        _renderedPlacement = renderedPlacement;

        // The opening that had to wait for a render: an IsOpen (or DefaultIsOpen) that starts out true
        // reaches OnSetIsOpen before the first render, when neither the callout element nor the .NET object
        // reference the JS side needs exist yet, and a lazily rendered content is only put in the callout
        // by the render the opening itself asks for, which the placement then has to be measured against.
        if (_openAfterRender)
        {
            _openAfterRender = false;

            // The callout may have been closed again between the opening being deferred and the render it
            // was waiting for, in which case there is nothing left to open.
            if (IsOpen is false) return;

            await ShowCallout();
        }
        else if (_placeAfterRender)
        {
            _placeAfterRender = false;

            // The callout is already open and was only moved to a new point, so it is laid out again
            // rather than opened again: nothing about its state changed for the consumer to hear about,
            // and going back through the toggle would replay the entry animation of a callout that never
            // went anywhere - a second right-click somewhere else would flash the menu it only moved.
            if (IsOpen)
            {
                await (placementChanged ? UpdatePlacement() : RepositionCallout());

                await MoveKeyboardToPoint();
            }
        }
        else if (placementChanged && IsOpen)
        {
            await UpdatePlacement();
        }
        else if (stylesChanged && IsOpen)
        {
            await RepositionCallout();
        }
    }



    private async Task HandleOnAnchorClick()
    {
        if (Disabled) return;

        // A click on the anchor while the callout is open usually lands on the overlay above it, but it
        // still arrives here when an ancestor stacking context lifts the anchor over the overlay, and it
        // always does in the hover mode, where the overlay takes no pointer events. Toggling is what an
        // anchor is expected to do - except for the pointer that opened the callout by hovering and is
        // still on the anchor: closing there would take away what the user has only just been shown, and
        // moving the pointer off closes it anyway.
        if (IsOpen is false)
        {
            // Not every engine focuses a button it has just dispatched a click for - WebKit leaves the focus
            // where it was - and a callout whose trigger never took the focus is a callout without its Escape
            // key, since the key is answered on the root around the anchor. Doing it is what the engines that
            // focus it have already done, so nothing moves for them. It is left alone where the callout is the
            // one taking the focus, which AutoFocus and the modes that keep the focus ask for. The open does it
            // in its own call; an open that waits for a render does it here, at once.
            var shown = await OpenCallout(focusTrigger: true);

            if (shown is false && IsOpen && (AutoFocus || KeepsFocus) is false)
            {
                await FocusClickedTrigger();
            }
        }
        else if (HoverDriven is false || _hoverInside is false)
        {
            await CloseCallout();
        }
    }

    private async Task FocusClickedTrigger()
    {
        if (IsDisposed || Anchor is null || _dotnetObj is null) return;

        try
        {
            await _js.BitUtilsFocusClickedTrigger(_AnchorId);
        }
        catch (JSDisconnectedException) { } // we can ignore this exception here
    }

    private async Task HandleOnOverlayClick()
    {
        if (Disabled || IsOpen is false) return;

        if (NoDismissOnOutsideClick) return;

        await CloseCallout();
    }

    private async Task HandleOnCalloutClick()
    {
        if (AutoClose is false || Disabled || IsOpen is false) return;

        await CloseCallout();
    }

    // When HandleOnRootKeyDown closes the callout on Escape, written onto the root for Utils.claimEscape: read off the
    // same state it decides on, so the key is claimed exactly when the press closes the callout.
    private string? EscapeClaim => IsOpen && Disabled is false && NoDismissOnEscape is false ? "claim" : null;

    // The key pressed on the anchor, where the focus usually still is while the callout is open. The page-level
    // listener leaves the anchor out, so this is the one place the key is answered for it.
    private async Task HandleOnRootKeyDown(KeyboardEventArgs e)
    {
        if (IsOwnEscape(e) is false)
        {
            // Every other key pressed in the anchor gets here while the callout is open, and none of them changes it.
            SkipEventRender();
            return;
        }

        // The focus is on the anchor already, which is where closing leaves it.
        await CloseCallout();
    }

    // Whether the key is an Escape that closes the callout. The verdict is taken by every Escape, whatever becomes of it.
    private bool IsOwnEscape(KeyboardEventArgs e)
    {
        if (e.Key is not "Escape" || _escapeVerdict.Take()) return false;

        return Disabled is false && IsOpen && NoDismissOnEscape is false;
    }

    private async Task HandleOnCalloutKeyDown(KeyboardEventArgs e)
    {
        // A callout that listens on the page hears the keys pressed inside it from the JS side as well, which only
        // reports them while it is the innermost open one; answering them here too would close it twice.
        if (IsOwnEscape(e) is false || _escapeListening)
        {
            SkipEventRender();
            return;
        }

        await CloseCallout();
    }

    // The two hover handlers change what is on screen only by opening or closing the callout, so the renders around the
    // wait for the delay are skipped, and an open or a close costs the one that follows it.
    private async Task HandleOnMouseEnter()
    {
        if (HoverDriven is false)
        {
            SkipEventRender();
            return;
        }

        _hoverInside = true;

        // Whichever of the two is pending: entering the callout cancels the close the pointer leaving the
        // anchor scheduled, and coming back to the anchor cancels the close leaving the callout scheduled.
        CancelHover();

        if (Disabled || IsOpen)
        {
            SkipEventRender();
            return;
        }

        if (HoverOpenDelay > 0) SkipEventRender();

        if (await DelayHover(HoverOpenDelay) is false)
        {
            SkipEventRender();
            return;
        }

        await OpenCallout(byHover: true);
    }

    private async Task HandleOnMouseLeave()
    {
        if (HoverDriven is false)
        {
            SkipEventRender();
            return;
        }

        _hoverInside = false;

        CancelHover();

        if (Disabled || IsOpen is false)
        {
            SkipEventRender();
            return;
        }

        if (HoverCloseDelay > 0) SkipEventRender();

        // The pointer came back before the delay was up, onto the anchor or into the callout - or the
        // callout was closed by something else while the delay ran out.
        if (await DelayHover(HoverCloseDelay) is false || _hoverInside || IsOpen is false)
        {
            SkipEventRender();
            return;
        }

        await CloseCallout();
    }

    // Reports whether the callout was shown, which it is not when the opening was refused or has to wait for a render.
    private async Task<bool> OpenCallout(bool byHover = false, bool focusTrigger = false)
    {
        // A callout the user cannot reach must not be opened by the Open and Toggle methods either, since
        // it would then hang over the page with a disabled anchor under it. An IsOpen the parent sets
        // itself is left alone: the state is the parent's to own there.
        if (IsOpen || Disabled) return false;

        // Assigning IsOpen runs OnSetIsOpen, which is the entry point for the open state changing from the
        // outside and toggles the callout on its own. Here the toggling is done below instead, once the
        // assignment is known to have gone through, so it is suppressed for the assignment itself.
        _selfDrivenIsOpen = true;
        try
        {
            if (await AssignIsOpen(true) is false) return false;
        }
        finally
        {
            _selfDrivenIsOpen = false;
        }

        // Opened by something other than OpenAt, so the anchor takes the placement back from the point the
        // callout was last opened at.
        ForgetPoint();

        _openedByHover = byHover;

        // Before the first render there is no callout element to show, and a lazy content is not in the
        // callout the placement is measured against yet, so the opening waits for the render either way.
        if (IsRendered is false || NeedsContentRender)
        {
            _contentRendered = true;
            _openAfterRender = true;
            return false;
        }

        await ShowCallout(focusTrigger);

        return true;
    }

    // Every way of opening the callout ends here, once the render it may have waited for is in: the keyboard is handed
    // over to it where it was asked to be, the callout is shown and placed, the page is held under a modal one, the focus
    // is moved, the trigger says it is expanded, and the consumer is told. All of it in one round trip (see
    // Callouts.open), each step decided here as it was when each was a call of its own (see SetupKeyboard,
    // SetupScrollLock, SyncAnchorAria), and recorded as taken before the call, so a close overtaking it takes back exactly
    // what it took. The focus origin is remembered first, before anything moves the focus, so that a callout without an
    // anchor of its own - an external one, or a point - can still hand the keyboard back to whatever opened it once it
    // closes. focusTrigger is a click on the anchor's, whose trigger takes the focus an engine did not give it (see
    // HandleOnAnchorClick).
    private async Task ShowCallout(bool focusTrigger = false)
    {
        if (IsDisposed is false && _dotnetObj is not null)
        {
            var storeFocusOrigin = HasOwnAnchor is false && _focusOriginStored is false;
            var escape = ListensForEscapeOnPage && _escapeRegistered is false;
            var focusTrap = KeepsFocus && _focusTrapped is false;
            var tabOutTriggerId = _tabOutRegistered ? null : GetTabOutTriggerId();

            _escapeRegistered |= escape;
            _escapeListening |= escape;
            _focusTrapped |= focusTrap;
            _tabOutRegistered |= tabOutTriggerId is not null;

            // A modal callout holds the page still underneath it (see SetupScrollLock).
            var lockScroll = Modal && _scrollLocked is false;
            _scrollLocked |= lockScroll;

            // A trapped callout has to hold the focus to trap it: leaving it on the anchor would let the very first
            // Tab out of the callout, since the trap only ever sees the keys pressed inside of it.
            var focusContent = AutoFocus || KeepsFocus;
            var focusTriggerId = focusTrigger && focusContent is false && Anchor is not null ? _AnchorId : null;

            var aria = TakeAriaToSync();

            try
            {
                var shown = await _js.BitCalloutOpen(_ContentId, _dotnetObj, storeFocusOrigin, escape, _Id, focusTrap, tabOutTriggerId,
                                                     lockScroll ? UniqueId : null, focusContent, focusTriggerId,
                                                     aria.AnchorId, aria.HasPopup, ToggleArgs());

                // A focus that was on the body leaves nothing to hand back to, which the close has to know to fall back to
                // the anchor instead.
                if (storeFocusOrigin)
                {
                    _focusOriginStored = (shown & 1) != 0;
                }

                if (aria.AnchorId is not null)
                {
                    NoteAriaOnTrigger((shown & 2) != 0);
                }
            }
            catch (JSDisconnectedException) { } // we can ignore this exception here
        }

        await OnToggle.InvokeAsync(true);

        await OnOpen.InvokeAsync();
    }

    private async Task CloseCallout()
    {
        var wasOpen = IsOpen;

        _selfDrivenIsOpen = true;
        try
        {
            await DismissCallout();
        }
        finally
        {
            _selfDrivenIsOpen = false;
        }

        // An IsOpen the parent holds at true without a change callback stays open: toggling the callout
        // here would only replay the entry animation of a callout that is not going anywhere.
        if (wasOpen && IsOpen) return;

        await HideCallout(returnFocus: wasOpen);
    }

    // Every way of closing the callout but the script's own ends here, in one round trip (see Callouts.close): whether the
    // focus is the callout's to hand back is read before it is hidden, since hiding the element the focus sits in is what
    // drops the focus to the body; everything the open set up is taken back, the callout is hidden, the focus goes back to
    // where it came from, and the trigger says it is collapsed. The focus goes back to whatever held it when the callout
    // opened - the external anchor that toggled it, or the element a context menu was opened over, even when the callout
    // has an anchor of its own - or, when nothing was remembered or what was has left the page since, to the anchor the
    // callout renders. A focus that was not in the callout is left alone, and the remembered origin is forgotten with the
    // rest of the keyboard handling, so a later opening stores anew. What the open recorded as taken is recorded as taken
    // back before the call, as the open recorded it.
    private async Task HideCallout(bool returnFocus)
    {
        if (IsDisposed || _dotnetObj is null) return;

        var unlockScroll = _scrollLocked;

        _escapeRegistered = false;
        _escapeListening = false;
        _focusTrapped = false;
        _tabOutRegistered = false;
        _scrollLocked = false;
        // Forgotten, or handed back to: either way it is gone after the close.
        _focusOriginStored = false;

        var aria = TakeAriaToSync();

        try
        {
            var hidden = await _js.BitCalloutClose(_ContentId, returnFocus, unlockScroll ? UniqueId : null,
                                                   Anchor is not null ? _AnchorId : null, aria.AnchorId, aria.HasPopup, ToggleArgs());

            if (aria.AnchorId is not null)
            {
                NoteAriaOnTrigger((hidden & 2) != 0);
            }
        }
        catch (JSDisconnectedException) { } // we can ignore this exception here
    }

    // A callout that is turned off while it is open would leave it hanging over the page with a disabled
    // anchor under it, and in the hover mode it would be stuck there: a disabled root takes no pointer
    // events, so the pointer leaving it never closes it again.
    private async Task CloseWhenUnavailable()
    {
        if (IsOpen is false || Disabled is false) return;

        if (IsRendered)
        {
            await CloseCallout();
            return;
        }

        // Before the first render there is no callout to hide, only the state to correct.
        _openAfterRender = false;
        _placeAfterRender = false;

        _selfDrivenIsOpen = true;
        try
        {
            await AssignIsOpen(false);
        }
        finally
        {
            _selfDrivenIsOpen = false;
        }
    }

    private async Task DismissCallout()
    {
        // AssignIsOpen reports success for a value it did not have to change, so the already-closed case
        // is filtered out here to keep the callbacks from firing for a dismissal that never happened.
        if (IsOpen is false) return;

        // An opening, or a move to a new point, that was waiting for a render is called off: the callout is
        // closed before the render it was deferred to ever arrives.
        _openAfterRender = false;
        _placeAfterRender = false;

        if (await AssignIsOpen(false) is false) return;

        await OnToggle.InvokeAsync(false);

        await OnDismiss.InvokeAsync();
    }

    // The arguments the callout is toggled with, to its current IsOpen, as a step of the open and the close (see ShowCallout,
    // HideCallout). The reference they carry is created on the first render, before which neither is ever called.
    private object?[] ToggleArgs()
    {
        // A callout opened at a point is placed against the zero-sized element rendered there, so the
        // placement code needs to know nothing about points: it measures an element as it always does.
        var id = HasPoint ? _PointId : Anchor is not null ? _AnchorId : AnchorId ?? _Id;

        return CalloutsJsRuntimeExtensions.BitCalloutToggleArgs(
            dotnetObj: _dotnetObj!,
            componentId: id,
            component: (HasPoint || AnchorEl is null) ? null : AnchorEl(),
            calloutId: _ContentId,
            callout: null,
            // No overlay to hide (and, on the JS side, no overlay to take the outside clicks for the
            // callout) when the page was left its own clicks.
            overlayId: HasOverlay ? _OverlayId : "",
            isCalloutOpen: IsOpen,
            responsiveMode: ResponsiveMode ?? BitResponsiveMode.None,
            dropDirection: Direction ?? BitDropDirection.TopAndBottom,
            isRtl: ExplicitRtl,
            // Whatever is named as the scrollable part of the content is what the positioning code caps
            // to the room the viewport leaves. With nothing named, the callout itself takes that role,
            // so that content taller than the screen scrolls inside the callout instead of running off
            // the bottom of it, where a fixed-positioned element is out of reach of the page's own
            // scrolling.
            scrollContainerId: ScrollContainerId.HasValue()
                                ? ScrollContainerId!
                                : HasSections ? _BodyId : (FitsToViewport ? _ContentId : ""),
            scrollOffset: ScrollOffset ?? 0,
            headerId: HeaderId.HasValue() ? HeaderId! : (Header is not null ? _HeaderId : ""),
            footerId: FooterId.HasValue() ? FooterId! : (Footer is not null ? _FooterId : ""),
            setCalloutWidth: SetCalloutWidth,
            fixedCalloutWidth: FixedCalloutWidth,
            maxWindowWidth: MaxWindowWidth ?? 0,
            maxHeight: 0,
            arrowId: ShowArrow ? _ArrowId : "",
            gap: Gap,
            noDismiss: NoDismissOnOutsideClick,
            preferredSide: Placement.ToEdgeName(fallback: ""),
            alignment: Alignment.ToAlignmentName(),
            noFlip: NoFlip,
            collisionPadding: CollisionPadding,
            alignmentOffset: AlignmentOffset,
            arrowPadding: ArrowPadding ?? 0,
            noScrollDismiss: NoDismissOnScroll,
            rootId: _Id,
            // The keys of the root and the callout are not stopped from bubbling - the page's own handlers
            // around the anchor hear every key - so an Escape pressed in a surface nested in either of them,
            // the anchor of a callout nested in this one's content among them, reaches this one's handlers too.
            nestedEscape: true);
    }

    private async Task RepositionCallout()
    {
        if (IsDisposed || _dotnetObj is null) return;

        try
        {
            await _js.BitCalloutReposition();
        }
        catch (JSDisconnectedException) { } // we can ignore this exception here
    }

    private async Task UpdatePlacement()
    {
        if (IsDisposed || _dotnetObj is null) return;

        try
        {
            await _js.BitCalloutUpdatePlacement(
                calloutId: _ContentId,
                dropDirection: Direction ?? BitDropDirection.TopAndBottom,
                isRtl: ExplicitRtl,
                maxWindowWidth: MaxWindowWidth ?? 0,
                gap: Gap,
                preferredSide: Placement.ToEdgeName(fallback: ""),
                alignment: Alignment.ToAlignmentName(),
                noFlip: NoFlip,
                collisionPadding: CollisionPadding,
                alignmentOffset: AlignmentOffset,
                arrowPadding: ArrowPadding ?? 0);
        }
        catch (JSDisconnectedException) { } // we can ignore this exception here
    }

    private void OnSetIsOpen()
    {
        // The open/close path of the component toggles the callout itself, right after the assignment.
        if (_selfDrivenIsOpen) return;

        // Opened by the parent rather than by OpenAt, so the anchor takes the placement back from the point
        // the callout was last opened at.
        if (IsOpen)
        {
            ForgetPoint();

            _openedByHover = false;
        }

        // Before the first render the callout element does not exist yet, and a lazy content is not in the
        // callout the placement is measured against; OnAfterRenderAsync opens it once the render is in.
        if (IsRendered is false || (IsOpen && NeedsContentRender))
        {
            _contentRendered = _contentRendered || IsOpen;
            _openAfterRender = IsOpen;
            return;
        }

        _ = ToggleCalloutFromOutside();
    }

    // The open state changing from the outside goes through the same steps the component's own open and
    // close path does, so that a callout driven by its IsOpen parameter alone still hands the keyboard
    // over to its content and still keeps it there.
    private async Task ToggleCalloutFromOutside()
    {
        try
        {
            await ToggleCalloutFromOutsideCore();
        }
        catch (JSDisconnectedException) { } // we can ignore this exception here
        catch (ObjectDisposedException) { } // we can ignore this exception here
        catch (Exception ex)
        {
            // The setter that starts this does not await it, so an exception thrown by one of the consumer
            // callbacks it invokes - OnToggle, OnOpen, OnDismiss - has no caller to surface on and would be
            // left unobserved. It is handed to the component's error boundary instead, the way an exception
            // out of a click handler is - unless the component is already gone, where there is no longer a
            // boundary to hand it to.
            if (IsDisposed is false) await DispatchExceptionAsync(ex);
        }
    }

    private async Task ToggleCalloutFromOutsideCore()
    {
        if (IsOpen)
        {
            await ShowCallout();
        }
        else
        {
            // A parent closing the callout from inside it - a Done button setting IsOpen to false - would otherwise
            // leave the focus on an element that is no longer shown.
            await HideCallout(returnFocus: true);

            await OnToggle.InvokeAsync(false);

            await OnDismiss.InvokeAsync();
        }
    }

    // The anchor container carries the popup relationship until the page is interactive, but the element the
    // user actually lands on is the trigger the consumer put inside it, so the relationship is moved onto that
    // one. Only when what it would report has actually changed: the attributes are written from JS, so a call
    // per render would be a round trip per render for something that only changes when the callout is toggled
    // or the kind of popup it holds is. The trigger itself changing - the consumer swapping one button for
    // another, or for no button at all - is followed on the JS side, which watches the container for it.
    private async Task SyncAnchorAria()
    {
        if (IsDisposed || _dotnetObj is null) return;

        if (Anchor is null)
        {
            // The container is gone with the anchor, and so is what the JS side was watching; an anchor given
            // back renders a new container, which is synced from scratch.
            if (_syncedAria is null) return;

            _syncedAria = null;
            _ariaOnTrigger = false;

            try
            {
                await _js.BitUtilsDisposeAriaPopup(_AnchorId);
            }
            catch (JSDisconnectedException) { } // we can ignore this exception here

            return;
        }

        var aria = TakeAriaToSync();

        if (aria.AnchorId is null) return;

        bool onTrigger;
        try
        {
            onTrigger = await _js.BitUtilsSyncAriaPopup(aria.AnchorId, _ContentId, IsOpen, aria.HasPopup);
        }
        catch (JSDisconnectedException) { return; } // we can ignore this exception here

        NoteAriaOnTrigger(onTrigger);
    }

    // The anchor whose trigger is to say what the open state and the kind of popup are now, when the last it said was
    // something else (null otherwise, and with no anchor rendered), recorded as said - so the render after an open or a
    // close, which says it in its own call, does not say it again. With the kind of popup, which goes with it.
    private (string? AnchorId, string? HasPopup) TakeAriaToSync()
    {
        if (Anchor is null) return (null, null);

        var aria = (IsOpen, GetAriaHasPopup());

        if (_syncedAria == aria) return (null, aria.Item2);

        _syncedAria = aria;

        return (_AnchorId, aria.Item2);
    }

    // Once the trigger carries the relationship the container stops declaring it: aria-expanded and aria-haspopup are not
    // allowed on an element without a role, so the copy there would be invalid as well as redundant. A container that
    // holds nothing focusable keeps it, as the only place it can go.
    private void NoteAriaOnTrigger(bool onTrigger)
    {
        if (onTrigger == _ariaOnTrigger) return;

        _ariaOnTrigger = onTrigger;

        StateHasChanged();
    }

    // Everything the open callout does with the keyboard beyond what its own markup answers, handed over in one
    // round trip (see Callouts.setupKeyboard), each piece only where it applies and only once:
    // - The element the focus is on is remembered, by a callout without an anchor of its own - an external one,
    //   or a point: the one it renders is otherwise where the focus goes back to.
    // - Escape is listened for on the page (see ListensForEscapeOnPage).
    // - Tab and Shift+Tab are kept inside a callout that keeps the focus, or the content of one that does not is
    //   put into the tab order right after its trigger (see GetTabOutTriggerId).
    private async Task SetupKeyboard()
    {
        if (IsDisposed || _dotnetObj is null) return;

        var storeFocusOrigin = HasOwnAnchor is false && _focusOriginStored is false;
        var escape = ListensForEscapeOnPage && _escapeRegistered is false;
        var focusTrap = KeepsFocus && _focusTrapped is false;
        var tabOutTriggerId = _tabOutRegistered ? null : GetTabOutTriggerId();

        if ((storeFocusOrigin || escape || focusTrap || tabOutTriggerId is not null) is false) return;

        _escapeRegistered |= escape;
        _focusTrapped |= focusTrap;
        _tabOutRegistered |= tabOutTriggerId is not null;

        try
        {
            var stored = await _js.BitCalloutSetupKeyboard(_ContentId, _dotnetObj, storeFocusOrigin, escape, _Id, focusTrap, tabOutTriggerId);

            // A focus that was on the body leaves nothing to hand back to, which the close has to know to fall
            // back to the anchor instead.
            if (storeFocusOrigin)
            {
                _focusOriginStored = stored;
            }

            // Only now: the callout is open already, and an Escape pressed inside it before the listener was there is one
            // the page never reports. One that both of them hear closes it once, since the second finds it closed.
            _escapeListening = _escapeRegistered;
        }
        catch (JSDisconnectedException) { } // we can ignore this exception here
    }

    // Takes back everything the open set up with the keyboard and the page for a callout the script has hidden already, in
    // one round trip (see Callouts.close, here without the toggle and with the focus left where it is), and nothing where
    // nothing was set up. The remembered focus origin is forgotten with it.
    private async Task ReleaseKeyboardAndScroll()
    {
        var unlockScroll = _scrollLocked;

        if ((_escapeRegistered || _focusTrapped || _tabOutRegistered || _focusOriginStored || unlockScroll) is false) return;

        _escapeRegistered = false;
        _escapeListening = false;
        _focusTrapped = false;
        _tabOutRegistered = false;
        _focusOriginStored = false;
        _scrollLocked = false;

        try
        {
            await _js.BitCalloutClose(_ContentId, returnFocus: false, unlockScroll ? UniqueId : null, focusAnchorId: null,
                                      ariaAnchorId: null, ariaHasPopup: null, toggleArgs: []);
        }
        catch (JSDisconnectedException) { } // we can ignore this exception here
    }

    // An open callout moved from its anchor to a point: the keyboard handling its opening chose for the anchor is
    // chosen again for the point. The trigger the content sat after in the tab order no longer applies, Escape is
    // now the page's to hear - the focus is on whatever the point was picked over - and that element is what the
    // focus goes back to.
    private async Task MoveKeyboardToPoint()
    {
        await DisposeTabOut();

        await SetupKeyboard();
    }

    private async Task<bool> GetIsHoverDevice()
    {
        try
        {
            return await _js.BitUtilsIsHoverDevice();
        }
        catch (JSDisconnectedException) { return false; } // we can ignore this exception here
    }

    // The hover mode only applies to the devices that have a pointer to hover with: a tap on a touch
    // screen reports a mouseover of its own, which would fight the click that is meant to toggle it.
    private bool HoverDriven => OpenOnHover && _isHoverDevice is true;

    // Whether the callout was opened at a point on the screen rather than against an anchor.
    private bool HasPoint => _pointX.HasValue && _pointY.HasValue;

    // Whether the anchor the callout renders is what it is attached to. One opened at a point is not, even
    // with an anchor rendered: the focus and the keyboard are on whatever the point was picked over.
    private bool HasOwnAnchor => Anchor is not null && HasPoint is false;

    // A callout with an anchor of its own hears Escape through the root around that anchor and through the
    // callout itself. One without - or one opened at a point, where the focus is on whatever the point was
    // picked over - has no element of its own where the focus usually is, so the key is listened
    // for on the whole page while it is open, and so is it for a callout opened by hovering, which is shown
    // while the focus is wherever the user left it: content that appears on hover has to be dismissible without
    // moving the pointer or the focus (WCAG 1.4.13). The root is named as the trigger to leave the anchor to its
    // own handler; for an external anchor it holds nothing, so every Escape outside the callout is reported.
    private bool ListensForEscapeOnPage => HasOwnAnchor is false || HoverDriven;

    private void ForgetPoint()
    {
        _pointX = null;
        _pointY = null;
    }

    // Whether the content of the callout is in the page. A lazy callout leaves it out until it is opened
    // for the first time, and keeps it from then on, so the state the content holds survives a close.
    private bool ContentRendered => LazyRender is false || _contentRendered;

    // Whether an opening has to wait for a render to put the content in the callout first, since the
    // placement of the callout is measured against what is in it.
    private bool NeedsContentRender => LazyRender && _contentRendered is false;

    // Whether the callout lays itself out as a header, a scrolling body and a footer rather than as one
    // block of content. A footer alone is enough: what makes the layout is the body taking the scrolling.
    private bool HasSections => Header is not null || Footer is not null;

    // Whether the callout is the one that has to be kept within the viewport. A named scroll container is
    // the consumer taking that over, a header or a footer hands it to the body between them, and a max height
    // is the consumer capping it by hand. A responsive callout is no exception: it is an ordinary one on the
    // wider screens, and the panel it is on the small ones is as tall as the screen at most, whatever the
    // height of its content.
    private bool FitsToViewport => HasSections is false
                                && MaxHeight.HasValue() is false
                                && ScrollContainerId.HasValue() is false;

    // Whether the overlay that covers the page while the callout is open is rendered at all. Without it
    // the page keeps its own clicks - which is the point of NoOverlay - and the dismissal that the overlay
    // would have taken care of falls to the page-level handler on the JS side. A modal callout keeps its
    // overlay whatever else was asked for: the overlay is what dims the page and holds it still, so a
    // modal callout without one would be modal in name only.
    private bool HasOverlay => NoOverlay is false || Modal;

    // Whether the keyboard is kept inside the open callout. A modal callout keeps it as well: the page behind it
    // is dimmed and held still, and a Tab that could still wander off into it would be moving the focus onto
    // what the callout has just told every other user is out of play (WAI-ARIA APG, modal dialog).
    private bool KeepsFocus => TrapFocus || Modal;

    private bool IsResponsive => ResponsiveMode is not null && ResponsiveMode != BitResponsiveMode.None;

    private void CancelHover()
    {
        var cts = _hoverCts;
        if (cts is null) return;

        _hoverCts = null;
        cts.Cancel();
        cts.Dispose();
    }

    // Waits out the hover delay and reports whether the wait is still the one that matters: the pointer
    // moving again cancels it, and the callout may be gone by the time it is over.
    private async Task<bool> DelayHover(int delay)
    {
        if (delay <= 0) return IsDisposed is false;

        var cts = new CancellationTokenSource();
        _hoverCts = cts;

        try
        {
            await Task.Delay(delay, cts.Token);
        }
        catch (OperationCanceledException)
        {
            return false;
        }

        if (ReferenceEquals(_hoverCts, cts) is false) return false;

        _hoverCts = null;
        cts.Dispose();

        return IsDisposed is false;
    }

    private async Task SetupFocusTrap()
    {
        if (KeepsFocus is false || _focusTrapped || IsDisposed || _dotnetObj is null) return;

        _focusTrapped = true;

        try
        {
            await _js.BitUtilsSetupFocusTrap(_ContentId);
        }
        catch (JSDisconnectedException) { } // we can ignore this exception here
    }

    private async Task DisposeFocusTrap()
    {
        if (_focusTrapped is false) return;

        _focusTrapped = false;

        try
        {
            await _js.BitUtilsDisposeFocusTrap(_ContentId);
        }
        catch (JSDisconnectedException) { } // we can ignore this exception here
    }

    // A callout that does not keep the keyboard in itself is relocated to the end of the body while it is open, so
    // the browser's own tab order would run from the trigger straight past it and from its last element off the
    // end of the page, leaving it open behind the keyboard. The content is made to read as if it sat right after
    // the trigger instead (see Utils.setupTabOut). It needs a trigger to sit after: the anchor it renders, or the
    // external one it was given by id; a callout opened at a point has none.
    private async Task SetupTabOut()
    {
        if (_tabOutRegistered || IsDisposed || _dotnetObj is null) return;

        var triggerId = GetTabOutTriggerId();

        if (triggerId is null) return;

        _tabOutRegistered = true;

        try
        {
            await _js.BitUtilsSetupTabOut(_ContentId, triggerId, _dotnetObj);
        }
        catch (JSDisconnectedException) { } // we can ignore this exception here
    }

    // The element the content of the callout is put into the tab order after, or null for a callout that takes
    // no part in it: one that keeps the focus, one opened at a point, which has no trigger to sit after, and one
    // opened by hovering. That one was shown without being asked for from the keyboard, so a Tab on the trigger it
    // was hovered open from is left to move on through the page rather than divert into a tip the keyboard user
    // never opened; the click on the anchor still opens it for them.
    private string? GetTabOutTriggerId()
    {
        if (KeepsFocus || HasPoint || _openedByHover) return null;

        return Anchor is not null ? _AnchorId : AnchorId.HasValue() ? AnchorId : null;
    }

    private async Task DisposeTabOut()
    {
        if (_tabOutRegistered is false) return;

        _tabOutRegistered = false;

        try
        {
            await _js.BitUtilsDisposeTabOut(_ContentId);
        }
        catch (JSDisconnectedException) { } // we can ignore this exception here
    }

    // A modal callout holds the page still underneath it: the wheel and the touch are the callout's while
    // it is open, and scrolling the page is also what dismisses a callout, so a modal one would otherwise
    // be scrolled away by the very gesture it is meant to be the only thing in play for.
    private async Task SetupScrollLock()
    {
        if (Modal is false || _scrollLocked || IsDisposed || _dotnetObj is null) return;

        _scrollLocked = true;

        try
        {
            // The callout has always let the page shift by the width of the scrollbar it takes away, so the
            // room is not given back as padding.
            await _js.BitUtilsLockScroll(UniqueId, "body", compensate: false);
        }
        catch (JSDisconnectedException) { } // we can ignore this exception here
    }

    private async Task DisposeScrollLock()
    {
        if (_scrollLocked is false) return;

        _scrollLocked = false;

        try
        {
            await _js.BitUtilsUnlockScroll(UniqueId);
        }
        catch (JSDisconnectedException) { } // we can ignore this exception here
    }

    // The edge a responsive callout slides in from, which is the panel placement for the Panel mode (see
    // ToPanelSide) and the mode itself for the two that name an edge of their own.
    private BitPlacement ResponsivePosition => ResponsiveMode switch
    {
        BitResponsiveMode.Top => BitPlacement.Top,
        BitResponsiveMode.Bottom => BitPlacement.Bottom,
        _ => PanelPlacement.ToPanelSide()
    };

    // The geometry the swipe gestures were registered with, or null when there are none to register.
    private string? GetSwipesKey()
    {
        return IsResponsive is false ? null : $"{ResponsivePosition}|{Dir}|{ScrollContainerId}";
    }

    private async Task SetupSwipes()
    {
        if (IsResponsive is false || IsDisposed) return;

        _swipesKey = GetSwipesKey();

        // Swipes.dispose releases the .NET reference it was handed, so the gestures get one of their own
        // instead of the one the callout positioning keeps using for the life of the component.
        _swipesDotnetObj = DotNetObjectReference.Create(this);

        try
        {
            await _js.BitSwipesSetup(
                id: _ContentId,
                trigger: 0.25m,
                position: ResponsivePosition,
                isRtl: ExplicitRtl,
                orientationLock: ResponsivePosition.ToSwipeOrientation(),
                dotnetObj: _swipesDotnetObj,
                isResponsive: true,
                scrollContainerId: ScrollContainerId ?? "");
        }
        catch (JSDisconnectedException) { } // we can ignore this exception here
    }

    private async Task DisposeSwipes()
    {
        if (_swipesKey is null) return;

        _swipesKey = null;

        try
        {
            await _js.BitSwipesDispose(_ContentId);
        }
        catch (JSDisconnectedException) { } // we can ignore this exception here

        // Swipes.setup bails out on the screens the responsive mode does not apply to, leaving nothing for
        // Swipes.dispose to release, so the reference is also released here (disposing is idempotent).
        _swipesDotnetObj?.Dispose();
        _swipesDotnetObj = null;
    }

    private string? GetRole()
    {
        if (Role.HasValue()) return Role;

        if (KeepsFocus) return "dialog";

        // A name on a generic container is a name no screen reader announces, so a callout that was given
        // one - a label, or an element to take it from - is reported as the group of content it is, which is
        // the role that carries a name without claiming anything more about what the callout holds.
        return (AriaLabel.HasValue() || GetAriaLabelledBy() is not null) ? "group" : null;
    }

    // What the anchor tells the screen readers is behind it. The token has to name what the popup actually
    // is - the role of the element that holds it has to match it - and the `true` this used to carry is
    // read as `menu` by every screen reader, which is a promise a callout of plain content does not keep.
    // So a callout that is a dialog says dialog, one given a popup role of its own is named by it, and the
    // rest carry nothing at all rather than announce a menu that is not there; aria-expanded is what tells
    // the user there is something to open either way.
    private string? GetAriaHasPopup()
    {
        var role = GetRole();

        return role is "dialog" or "menu" or "listbox" or "tree" or "grid" ? role : null;
    }

    // A callout that reports itself as a dialog needs an accessible name (WAI-ARIA APG), and one that
    // renders a header of its own is already showing the name it should be given. AriaLabelledBy and
    // AriaLabel win where they are set, so naming the callout by hand still takes precedence over the header
    // it happens to have.
    private string? GetAriaLabelledBy()
    {
        if (AriaLabelledBy.HasValue()) return AriaLabelledBy;

        return (AriaLabel.HasValue() is false && Header is not null) ? _HeaderId : null;
    }

    private string GetOverlayCssClasses()
    {
        List<string> classes = ["bit-clo-ovl"];

        // A callout that opens on hover is closed by the pointer leaving it, and the overlay would be the
        // one element the pointer could never leave it for: it covers the whole page while the callout is
        // open, so it would swallow the very mouseover events the mode is driven by.
        if (HoverDriven)
        {
            classes.Add("bit-clo-ovh");
        }

        if (Modal)
        {
            classes.Add("bit-clo-ovm");
        }

        if (Classes?.Overlay is not null)
        {
            classes.Add(Classes.Overlay);
        }

        return string.Join(' ', classes).Trim();
    }

    // The coordinates are written with the invariant culture, since a comma decimal separator would leave
    // the browser with a length it cannot read.
    private string GetPointStyles()
    {
        var x = _pointX!.Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var y = _pointY!.Value.ToString(System.Globalization.CultureInfo.InvariantCulture);

        return $"left:{x}px;top:{y}px";
    }

    private string? GetArrowStyles()
    {
        // The size travels as a custom property the stylesheet reads, so that the arrow keeps whatever the
        // theme sizes it to when nothing is asked for, and the consumer's own styles still win over both.
        var size = ArrowSize > 0 ? $"--bit-clo-arw-siz:{ArrowSize.Value}px;" : null;

        var result = $"{size}{Styles?.Arrow}";

        return result.HasValue() ? result : null;
    }

    // The display is written here rather than in the stylesheet because it is what the component toggles the
    // overlay with; Styles.Overlay is appended last, so a value written for the overlay still wins.
    private string GetOverlayStyles()
    {
        return $"display:{(IsOpen ? "block" : "none")};{Styles?.Overlay}";
    }

    private string GetArrowCssClasses()
    {
        List<string> classes = ["bit-clo-arw"];

        classes.AddRange(GetSurfaceCssClasses());

        if (Classes?.Arrow is not null)
        {
            classes.Add(Classes.Arrow);
        }

        return string.Join(' ', classes).Trim();
    }

    private string? GetCalloutStyles()
    {
        // The callout, its arrow and its overlay are rendered outside the root and relocated to the body while
        // the callout is open, but the public --bit-Callout-* variables need nothing here: whether they are set
        // on an ancestor or through its class, in Style, Styles.Root or Styles.Opened, Callouts.ts carries what the
        // root and its ancestors declare into the relocated parts, so they reach all three like any inherited
        // value and one Style on the component restyles the callout it opens.
        //
        // The positioning code clears the callout's inline sizing on every layout pass, so the caps travel
        // as custom properties the stylesheet reads instead of as declarations of their own.
        var maxHeight = MaxHeight.HasValue() ? $"--bit-clo-mxh:{MaxHeight};" : null;
        var width = Width.HasValue() ? $"--bit-clo-wid:{Width};" : null;
        var minWidth = MinWidth.HasValue() ? $"--bit-clo-mnw:{MinWidth};" : null;
        var maxWidth = MaxWidth.HasValue() ? $"--bit-clo-mxw:{MaxWidth};" : null;

        var result = $"{maxHeight}{width}{minWidth}{maxWidth}{Styles?.Content}";

        return result.HasValue() ? result : null;
    }

    private string GetCalloutCssClasses()
    {
        List<string> classes = ["bit-clo-cal"];

        if (IsOpen)
        {
            classes.Add("bit-clo-ocl");
        }

        // The callout is a sibling of the root, so the root's bit-fam class never reaches it where it is
        // rendered - only while it is relocated, through the copy of the root Callouts.ts moves it into. So
        // ForceAnimation is rendered on the callout itself, for its motion to opt out of reduced motion
        // whether or not it is relocated.
        if (ForceAnimation)
        {
            classes.Add("bit-fam");
        }

        if (IsResponsive)
        {
            classes.Add("bit-clo-res");

            classes.Add(ResponsivePosition switch
            {
                BitPlacement.Start => "bit-clo-sta",
                BitPlacement.Left => "bit-clo-lft",
                BitPlacement.Right => "bit-clo-rgt",
                BitPlacement.Top => "bit-clo-top",
                BitPlacement.Bottom => "bit-clo-btm",
                _ => "bit-clo-end"
            });
        }

        if (NoShadow)
        {
            classes.Add("bit-clo-nsh");
        }

        if (MaxHeight.HasValue())
        {
            classes.Add("bit-clo-mxh");
        }

        if (MaxWidth.HasValue())
        {
            classes.Add("bit-clo-mxw");
        }

        if (Width.HasValue())
        {
            classes.Add("bit-clo-wid");
        }

        if (FixedCalloutWidth)
        {
            classes.Add("bit-clo-fxw");
        }

        if (FitsToViewport)
        {
            classes.Add("bit-clo-fit");
        }

        if (HasSections)
        {
            classes.Add("bit-clo-sec");
        }

        classes.AddRange(GetSurfaceCssClasses());

        // The callout is relocated to the body while it is open, so the direction of the page is what it
        // would otherwise be laid out in; the class is what carries the component's own over to it.
        if (Dir is BitDir.Rtl)
        {
            classes.Add("bit-rtl");
        }

        if (Classes?.Content is not null)
        {
            classes.Add(Classes.Content);
        }

        return string.Join(' ', classes).Trim();
    }

    // The background and border of the surface, shared by the callout and by the arrow that points out of
    // it, so that the beak is always painted in the same color as the callout it belongs to.
    private IEnumerable<string> GetSurfaceCssClasses()
    {
        var backgroundClass = Background switch
        {
            BitColorKind.Primary => "bit-clo-bpg",
            BitColorKind.Secondary => "bit-clo-bsg",
            BitColorKind.Tertiary => "bit-clo-btg",
            BitColorKind.Transparent => "bit-clo-brg",
            _ => string.Empty
        };

        if (backgroundClass.HasValue())
        {
            yield return backgroundClass;
        }

        var borderClass = Border switch
        {
            BitColorKind.Primary => "bit-clo-brd bit-clo-bpr",
            BitColorKind.Secondary => "bit-clo-brd bit-clo-bsr",
            BitColorKind.Tertiary => "bit-clo-brd bit-clo-btr",
            BitColorKind.Transparent => "bit-clo-brd bit-clo-brr",
            _ => string.Empty
        };

        if (borderClass.HasValue())
        {
            yield return borderClass;
        }
    }



    protected override async ValueTask DisposeAsync(bool disposing)
    {
        if (IsDisposed || disposing is false) return;

        await base.DisposeAsync(disposing);

        CancelHover();

        // Nothing was registered with the JS side before the first render, and reaching for it from there
        // is what a component disposed during prerendering would be doing.
        if (_dotnetObj is not null)
        {
            try
            {
                await _js.BitCalloutClearCallout(_ContentId);

                // The focus trap goes unconditionally, and the remembered origin with it, which would otherwise
                // keep its element alive for as long as the page lives.
                await _js.BitCalloutDisposeKeyboard(_ContentId, true);

                // The anchor the JS side watches to keep the popup relationship on the trigger inside it.
                if (_syncedAria is not null)
                {
                    await _js.BitUtilsDisposeAriaPopup(_AnchorId);
                }

                // A modal callout disposed while it is open would otherwise leave the page it was holding
                // still unable to scroll again, with nothing left on the page to release it.
                if (_scrollLocked)
                {
                    await _js.BitUtilsUnlockScroll(UniqueId);
                }
            }
            catch (JSDisconnectedException) { } // we can ignore this exception here
        }

        await DisposeSwipes();

        _dotnetObj?.Dispose();
    }



    // The callout is positioned against the root and traps the focus around it, both found by its id.
    internal override bool _NeedsRootId => true;
}
