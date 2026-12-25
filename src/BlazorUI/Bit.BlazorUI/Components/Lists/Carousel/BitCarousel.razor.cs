
namespace Bit.BlazorUI;

/// <summary>
/// Carousel (slide-show) let people show their items in separate slides from two or more items.
/// </summary>
/// <remarks>
/// The slides are laid out side by side inside a clipping box and moved with a transform, so a page of
/// <see cref="VisibleItemsCount"/> items slides in while the previous page slides out. The carousel can be
/// driven with its own next/prev buttons, with the dots below it, by dragging it, with the keyboard, with the
/// mouse wheel, from application code through <see cref="GoNext"/>/<see cref="GoPrev"/>/<see cref="GoTo(int)"/>,
/// or on its own with <see cref="AutoPlay"/>.
/// <br />
/// It follows the carousel pattern of the ARIA authoring practices: the root is a labelled region marked as a
/// carousel, every slide is a labelled group, the controls are real buttons, and automatic rotation stops as
/// soon as the pointer or the keyboard focus enters the carousel so it can never move content out from under
/// the person reading it.
/// </remarks>
public partial class BitCarousel : BitComponentBase
{
    private int _pagesCount;
    private int _currentPage;
    private int _appliedSelectedPage;
    private int? _pendingSelectedPage;
    private double _pointerX;
    private double _pointerY;
    private bool _hovered;
    private bool _stopped;
    private bool _focused;
    private bool _hoverOverridden;
    private bool _focusOverridden;
    private bool _isPaused;
    private bool _navigating;
    // Completed once a render has reached the page, for the move that waits for its incoming slides to be placed (see Go).
    private TaskCompletionSource? _placementRendered;
    private bool _pageHidden;
    private bool _needsReset;
    private bool _needsRegister;
    private bool _isPointerDown;
    // The callbacks of the events the carousel listens to only while they can do something (see WheelCallback and the
    // properties after it), each made the first time it is bound.
    private EventCallback<WheelEventArgs> _wheelCallback;
    private EventCallback<PointerEventArgs> _pointerMoveCallback;
    private EventCallback<MouseEventArgs> _mouseEnterCallback;
    private EventCallback<MouseEventArgs> _mouseLeaveCallback;
    private bool _afterFirstRender;
    private bool _layoutPending;
    private bool _defaultPageApplied;
    private bool _prefersReducedMotion;
    private bool _autoPlayApplied;
    private int _laidOutItemsCount = -1;
    private (bool Playing, bool Paused) _playbackState;
    private string _layoutSignature = string.Empty;
    private string _preventSignature = string.Empty;
    private int[] _othersIndices = [];
    private int[] _currentIndices = [];
    private DateTime _lastWheel = DateTime.MinValue;
    private int _internalScrollItemsCount = 1;
    private int _internalVisibleItemsCount = 1;
    private System.Timers.Timer? _autoPlayTimer;
    private bool _resolvedRtl;
    private string _directionStyle = string.Empty;
    private string _nextButtonStyle = string.Empty;
    private string _prevButtonStyle = string.Empty;
    private readonly List<BitCarouselItem> _allItems = [];

    // The navigation state OnNavigationStateChange last reported, which starts out as that of a carousel with no pages.
    private (bool CanGoPrev, bool CanGoNext, int CurrentPage, int PagesCount) _reportedNavigationState;

    // What the items read off Classes and Styles for their own class and style strings, when they last built them.
    // The parameter passes so far: the slides are rendered again with one, not with a render of the component alone.
    private int _parametersVersion;
    private (string?, string?, string?, string?) _lastItemClassStyles;
    private ElementReference _carouselContainer = default!;
    private ElementReference _nextButtonRef = default!;
    private ElementReference _prevButtonRef = default!;

    // A next/prev button hides itself at the end it cannot move any further towards, which would drop
    // the keyboard focus it holds on the body. The control the focus is handed to instead is kept here
    // until the render that hides the button has landed.
    private ElementReference? _pendingFocus;

    private readonly Dictionary<int, ElementReference> _dotRefs = [];

    // The one size the carousel is laid out against: the box the slides live in. Both places it can
    // arrive from (the resize observer and the measurement of ResetDimensionsAsync) look at that same
    // element, so the breakpoints below and the sizes the slides are given cannot disagree with each
    // other depending on which of the two ran last.
    private double _containerWidth;
    private double _containerHeight;

    private DotNetObjectReference<BitCarousel> _dotnetObj = default!;

    // The keys the carousel acts on are also the keys the browser scrolls the page with, so they are
    // swallowed on the way in. They are picked up in the browser (registerNavigationKeys) rather than with
    // Blazor's keydown and preventDefault directives: the directive is static while the carousel only owns
    // these keys while the keyboard is enabled, and only the browser can tell from the target of a key
    // whether it belongs to a control inside a slide, so that one decision both suppresses the default and
    // moves the carousel. Only the keys of the axis the carousel actually scrolls on are taken, so a
    // horizontal carousel does not keep the page from being scrolled with the up/down arrow keys.
    private static readonly string[] _horizontalNavigationKeys = ["ArrowLeft", "ArrowRight", "Home", "End"];
    private static readonly string[] _verticalNavigationKeys = ["ArrowUp", "ArrowDown", "Home", "End"];

    // The markers the controls and the slides carry (data-bit-key-origin), which the browser hands back with
    // a navigation key to say where the focus was when it was pressed. Reading it off the key spares the
    // carousel a focus and a blur event (and a render) per control the focus passes through.
    internal const string KeyOriginDot = "dot";
    internal const string KeyOriginNext = "next";
    internal const string KeyOriginPrev = "prev";
    internal const string KeyOriginSlide = "slide";



    [Inject] private IJSRuntime _js { get; set; } = default!;
    [Inject] private BitPageVisibility _pageVisibility { get; set; } = default!;



    // The element the controls of the carousel act on. Naming it lets every one of them point at it with
    // aria-controls, so the relation between a control and the slides it moves is spelled out.
    internal string _ContainerId => $"{_Id}-cnt";



    /// <summary>
    /// Gets or sets the cascading parameters for the carousel component.
    /// </summary>
    /// <remarks>
    /// This property receives its value from an ancestor component via Blazor's cascading parameter mechanism.
    /// <br />
    /// The intended use is to allow shared configuration or settings to be applied to multiple carousel components through the <see cref="BitParams"/> component.
    /// </remarks>
    [CascadingParameter(Name = BitCarouselParams.ParamName)]
    public BitCarouselParams? CascadingParameters { get; set; }



    /// <summary>
    /// Specifies the accent color kind of the component.
    /// </summary>
    /// <remarks>
    /// It colors the dot of the current page. <see cref="Color"/> takes precedence over it when both are set.
    /// <br />
    /// An explicit value wins over <c>--bit-Carousel-dot-current-color</c> and
    /// <c>--bit-Carousel-dot-current-hover-color</c>; left unset, the current dot is primary unless those variables say
    /// otherwise.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public BitColorKind? Accent { get; set; }

    /// <summary>
    /// Sets the duration of the scrolling animation in seconds (the default value is 0.5).
    /// </summary>
    /// <remarks>
    /// It is the duration of the slide of a page in and out of the view, and of the cross-fade of the
    /// <see cref="Fade"/> effect. A value of 0 moves the slides at once, with no animation at all.
    /// <br />
    /// The animation also collapses to a near-zero duration when the operating system or the browser
    /// reports 'prefers-reduced-motion: reduce', the way the motion tokens of the theme do, so
    /// <see cref="BitComponentBase.ForceAnimation"/>, or an app restoring those tokens, brings it back.
    /// </remarks>
    [Parameter, ResetStyleBuilder]
    public double AnimationDuration { get; set; } = 0.5;

    /// <summary>
    /// Enables/disables the auto scrolling of the slides.
    /// </summary>
    /// <remarks>
    /// The rotation pauses on its own while the pointer is over the carousel (<see cref="PauseOnHover"/>),
    /// while the keyboard focus is inside it (<see cref="PauseOnFocus"/>) and while the page is hidden in a
    /// background tab, and it can be stopped from application code with <see cref="Pause"/> or by the person
    /// reading the page with the button <see cref="ShowPlayPause"/> renders.
    /// <br />
    /// A carousel that reaches its last page rewinds to the first one, unless <see cref="StopOnLastSlide"/>
    /// says to stop there.
    /// <br />
    /// When the system or the browser reports 'prefers-reduced-motion: reduce', the rotation starts paused
    /// (<see cref="IsPaused"/> is true) until it is started with the play/pause button or <see cref="Resume"/>,
    /// unless <see cref="BitComponentBase.ForceAnimation"/> opts the carousel back into motion.
    /// </remarks>
    [Parameter] public bool AutoPlay { get; set; }

    /// <summary>
    /// Sets the interval of the auto scrolling in milliseconds (the default value is 2000).
    /// </summary>
    [Parameter] public double AutoPlayInterval { get; set; } = 2000;

    /// <summary>
    /// Plays the auto scrolling backwards, from the last slide towards the first one.
    /// </summary>
    [Parameter] public bool AutoPlayReverse { get; set; }

    /// <summary>
    /// Moves the next/prev buttons out of the slides to one of their sides: Bottom, Top, Start or End. Left unset, they
    /// sit over the edges of the slides.
    /// </summary>
    /// <remarks>
    /// On the side the dots are on (<see cref="DotsPlacement"/>, Bottom by default) the buttons join the row of the dots
    /// and flank them, the previous button before the dots and the next one after them, and they hold that row on their
    /// own while the dots are hidden (<see cref="HideDots"/>). On any other side they get a row of their own, or a column
    /// at Start and End, which follow the reading direction like the dots do. A row of their own on a side that comes
    /// before the dots (Top, then Start, then End, then Bottom) also takes the play/pause button (<see cref="ShowPlayPause"/>),
    /// so the keyboard reaches the controls in the order they are laid out in, the play/pause button first. Every other
    /// value (Left, Right, Center and the two combined values) keeps them over the edges of the slides.
    /// <br />
    /// Outside the slides, a button at the end it cannot move any further towards keeps its room and only turns
    /// invisible, so the dots beside it do not shift, and both buttons are left out while there is a single page. The
    /// space between the slides and the buttons is the <c>--bit-Carousel-dots-margin</c> CSS variable, and
    /// <c>--bit-Carousel-button-width</c>, the hit area of a button stretched along an edge of the slides, does not apply.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public BitPlacement? ButtonsPlacement { get; set; }

    /// <summary>
    /// Items of the carousel.
    /// </summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>
    /// The custom CSS classes for the different parts of the carousel.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public BitCarouselClassStyles? Classes { get; set; }

    /// <summary>
    /// The general color of the carousel.
    /// </summary>
    /// <remarks>
    /// It colors the dot of the current page, the next/prev and play/pause buttons, and the focus ring.
    /// <br />
    /// When not set, the carousel falls back to <see cref="Accent"/>, and to the primary color of the theme
    /// when that is not set either.
    /// <br />
    /// An explicit value wins over the <c>--bit-Carousel-*</c> focus, button and current-dot color variables; left
    /// unset, the carousel keeps those defaults unless the variables say otherwise.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public BitColor? Color { get; set; }

    /// <summary>
    /// The page (1 based, like <see cref="GoTo(int)"/>) the carousel shows when it first renders.
    /// </summary>
    /// <remarks>
    /// It is only read while the carousel is being laid out for the first time, so changing it afterwards
    /// does not move the carousel. Use <see cref="GoTo(int)"/> for that. Values outside of the range of
    /// the carousel are clamped to its first or last page.
    /// </remarks>
    [Parameter] public int DefaultPage { get; set; } = 1;

    /// <summary>
    /// The accessible label of a dot of the carousel, followed by the number of the page it navigates to.
    /// </summary>
    [Parameter] public string DotAriaLabel { get; set; } = "Slide";

    /// <summary>
    /// The accessible label of the dots container of the carousel.
    /// </summary>
    [Parameter] public string DotsAriaLabel { get; set; } = "Choose slide to display";

    /// <summary>
    /// Where the dots (and the play/pause button) are placed around the slides: Bottom, Top, Start or End. It
    /// defaults to Bottom.
    /// </summary>
    /// <remarks>
    /// Start and End place them in a column beside the slides, at the start and end of the reading direction,
    /// so they follow the direction of the carousel; that suits a <see cref="Vertical"/> carousel. Every other
    /// value (Left, Right, Center and the two combined values) renders the default. The space between the
    /// slides and the dots is the <c>--bit-Carousel-dots-margin</c> CSS variable.
    /// <br />
    /// The next/prev buttons join the dots on their side when <see cref="ButtonsPlacement"/> names the same one, and
    /// take the play/pause button into their own row when they are placed on a side that comes before the dots.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public BitPlacement? DotsPlacement { get; set; }

    /// <summary>
    /// The custom content of a dot of the carousel, receiving the zero based index of the page the dot
    /// navigates to.
    /// </summary>
    /// <remarks>
    /// A dot that holds content is laid out around that content instead of being rendered as the default
    /// circle, so it can carry a page number, a thumbnail, or anything else. Use <see cref="Classes"/> and
    /// <see cref="Styles"/> (their <c>Dots</c> and <c>CurrentDot</c> members) to style it.
    /// </remarks>
    [Parameter] public RenderFragment<int>? DotTemplate { get; set; }

    /// <summary>
    /// The distance (in pixels) the pointer has to travel over the carousel before it moves to another page.
    /// </summary>
    /// <remarks>
    /// A drag that travels further across the other axis than along the one the carousel scrolls is left
    /// alone, so scrolling a page by dragging over a carousel does not flip its slides. The click that ends
    /// a drag longer than this is swallowed, so letting go of a slide over a link or a button inside it
    /// does not also follow it.
    /// </remarks>
    [Parameter] public int DragThreshold { get; set; } = 20;

    /// <summary>
    /// Cross-fades the slides in place instead of sliding them.
    /// </summary>
    /// <remarks>
    /// A fading carousel shows exactly one slide at a time, so <see cref="VisibleItemsCount"/> and
    /// <see cref="ScrollItemsCount"/> are both taken as 1 while it is enabled.
    /// </remarks>
    [Parameter] public bool Fade { get; set; }

    /// <summary>
    /// The space between the slides of the carousel (any CSS length, for example <c>1rem</c>).
    /// </summary>
    /// <remarks>
    /// The gap is taken out of the room each slide already occupies, so adding one never changes how many
    /// slides fit in the carousel.
    /// </remarks>
    [Parameter, ResetStyleBuilder]
    public string? Gap { get; set; }

    /// <summary>
    /// Hides the Dots indicator at the bottom of the BitCarousel.
    /// </summary>
    /// <remarks>
    /// The dots are also left out when everything fits on a single page, since there is nothing to
    /// navigate to then.
    /// </remarks>
    [Parameter] public bool HideDots { get; set; }

    /// <summary>
    /// Hides the Next/Prev buttons of the BitCarousel.
    /// </summary>
    /// <remarks>
    /// Each button also hides itself at the end it cannot move any further towards, unless
    /// <see cref="InfiniteScrolling"/> is enabled. A button that hides itself this way hands its keyboard
    /// focus over to the other one (or to the carousel), so the focus is never dropped on the page.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public bool HideNextPrev { get; set; }

    /// <summary>
    /// If enabled the carousel items will navigate in an infinite loop (first item comes after last item and last item comes before first item).
    /// </summary>
    [Parameter] public bool InfiniteScrolling { get; set; }

    /// <summary>
    /// The accessible label of a slide of the carousel, as a composite format string whose <c>{0}</c> is the
    /// 1 based position of the slide and whose <c>{1}</c> is the number of slides (the default value is
    /// "{0} of {1}").
    /// </summary>
    /// <remarks>
    /// It is only used for the slides that were not given an <see cref="BitComponentBase.AriaLabel"/> of
    /// their own, which is what the carousel pattern of the ARIA authoring practices asks for when a slide
    /// has nothing better to be called.
    /// </remarks>
    [Parameter] public string? ItemAriaLabelFormat { get; set; }

    /// <summary>
    /// The accessible label of the next button of the carousel (the default value is "Next slide").
    /// </summary>
    /// <remarks>
    /// The next button is the one that goes forward: it sits at the right edge of a left-to-right carousel, at
    /// the left edge of a right-to-left one and at the bottom of a vertical one, and the label goes with it.
    /// </remarks>
    [Parameter] public string? NextAriaLabel { get; set; }

    /// <summary>
    /// Gets or sets the icon for the next button using custom CSS classes for external icon libraries.
    /// Takes precedence over <see cref="NextIconName"/> when both are set.
    /// </summary>
    /// <remarks>
    /// Use this property to render icons from external libraries like FontAwesome, Material Icons, or Bootstrap Icons.
    /// For built-in Fluent UI icons, use <see cref="NextIconName"/> instead.
    /// <br />
    /// The icon is given for a left-to-right carousel, where the button sits at the right edge, and is mirrored in a
    /// right-to-left one, where the button sits at the left edge. When none is set, the default chevron points to
    /// the edge the button sits at.
    /// </remarks>
    /// <example>
    /// Bootstrap: NextIcon="BitIconInfo.Bi("chevron-right")"
    /// FontAwesome: NextIcon="BitIconInfo.Fa("solid chevron-right")"
    /// Custom CSS: NextIcon="BitIconInfo.Css("my-icon-class")"
    /// </example>
    [Parameter] public BitIconInfo? NextIcon { get; set; }

    /// <summary>
    /// Gets or sets the name of the icon for the next button from the built-in Fluent UI icons.
    /// </summary>
    /// <remarks>
    /// The icon name should be from the Fluent UI icon set (e.g., <c>BitIconName.ChevronRight</c>).
    /// <br />
    /// For external icon libraries, use <see cref="NextIcon"/> instead.
    /// <br />
    /// Like <see cref="NextIcon"/>, the icon is given for a left-to-right carousel and is mirrored in a right-to-left one.
    /// </remarks>
    [Parameter] public string? NextIconName { get; set; }

    /// <summary>
    /// Disables dragging the carousel with the pointer.
    /// </summary>
    [Parameter] public bool NoDrag { get; set; }

    /// <summary>
    /// Removes the carousel from the tab sequence and turns off its keyboard navigation.
    /// </summary>
    /// <remarks>
    /// A carousel is normally focusable so it can be operated with the arrow keys (and with Home and End),
    /// which is the only way to reach a slide for someone who cannot use a pointer. Only turn this off when
    /// the same navigation is offered somewhere else on the page.
    /// <br />
    /// The keys are left alone while the focus is on a control inside a slide that uses them itself (a text
    /// field, a slider, a list, a radio group, ...), so typing into a slide never moves the carousel.
    /// </remarks>
    [Parameter] public bool NoKeyboard { get; set; }

    /// <summary>
    /// The event that will be called on carousel page navigation.
    /// </summary>
    /// <remarks>
    /// The provided value is the zero based index of the page the carousel moved to.
    /// </remarks>
    [Parameter] public EventCallback<int> OnChange { get; set; }

    /// <summary>
    /// The event that will be called when the navigation state of the carousel changes: <see cref="CanGoNext"/>,
    /// <see cref="CanGoPrev"/>, <see cref="CurrentPage"/> or <see cref="PagesCount"/>.
    /// </summary>
    /// <remarks>
    /// It is what keeps the controls a page draws for the carousel itself (a pair of buttons disabled at the ends, a
    /// pager) in step with it. Unlike <see cref="OnChange"/>, which reports the moves alone, it is also called once the
    /// carousel is first laid out, which is when that state is first known, and when a re-layout changes it without a
    /// move (a resize across a breakpoint, a slide added or removed). It is called after the carousel has rendered the
    /// new state, and a handler of the page, even one that does nothing (<c>StateHasChanged</c>), renders the page again.
    /// </remarks>
    [Parameter] public EventCallback OnNavigationStateChange { get; set; }

    /// <summary>
    /// The accessible label of the play/pause button while the auto scrolling is running.
    /// </summary>
    [Parameter] public string PauseButtonAriaLabel { get; set; } = "Stop automatic slide show";

    /// <summary>
    /// Gets or sets the icon of the play/pause button while the auto scrolling is running, using custom CSS
    /// classes for external icon libraries. Takes precedence over <see cref="PauseIconName"/> when both are set.
    /// </summary>
    [Parameter] public BitIconInfo? PauseIcon { get; set; }

    /// <summary>
    /// Gets or sets the name of the icon of the play/pause button while the auto scrolling is running, from
    /// the built-in Fluent UI icons.
    /// </summary>
    [Parameter] public string? PauseIconName { get; set; }

    /// <summary>
    /// Pauses the auto scrolling while the keyboard focus is inside the carousel (the default value is true).
    /// </summary>
    /// <remarks>
    /// Turning this off makes the carousel move the control that is being operated with the keyboard out of
    /// the view, so leave it on unless the slides hold nothing focusable at all.
    /// </remarks>
    [Parameter] public bool PauseOnFocus { get; set; } = true;

    /// <summary>
    /// Pauses the auto scrolling while the pointer is over the carousel (the default value is true).
    /// </summary>
    [Parameter] public bool PauseOnHover { get; set; } = true;

    /// <summary>
    /// The accessible label of the play/pause button while the auto scrolling is paused.
    /// </summary>
    [Parameter] public string PlayButtonAriaLabel { get; set; } = "Start automatic slide show";

    /// <summary>
    /// Gets or sets the icon of the play/pause button while the auto scrolling is paused, using custom CSS
    /// classes for external icon libraries. Takes precedence over <see cref="PlayIconName"/> when both are set.
    /// </summary>
    [Parameter] public BitIconInfo? PlayIcon { get; set; }

    /// <summary>
    /// Gets or sets the name of the icon of the play/pause button while the auto scrolling is paused, from
    /// the built-in Fluent UI icons.
    /// </summary>
    [Parameter] public string? PlayIconName { get; set; }

    /// <summary>
    /// The accessible label of the previous button of the carousel (the default value is "Previous slide").
    /// </summary>
    /// <remarks>
    /// The previous button is the one that goes back: it sits at the left edge of a left-to-right carousel, at
    /// the right edge of a right-to-left one and at the top of a vertical one, and the label goes with it.
    /// </remarks>
    [Parameter] public string? PrevAriaLabel { get; set; }

    /// <summary>
    /// Gets or sets the icon for the previous button using custom CSS classes for external icon libraries.
    /// Takes precedence over <see cref="PrevIconName"/> when both are set.
    /// </summary>
    /// <remarks>
    /// Use this property to render icons from external libraries like FontAwesome, Material Icons, or Bootstrap Icons.
    /// For built-in Fluent UI icons, use <see cref="PrevIconName"/> instead.
    /// <br />
    /// The icon is given for a left-to-right carousel, where the button sits at the left edge, and is mirrored in a
    /// right-to-left one, where the button sits at the right edge. When none is set, the default chevron points to
    /// the edge the button sits at.
    /// </remarks>
    /// <example>
    /// Bootstrap: PrevIcon="BitIconInfo.Bi("chevron-left")"
    /// FontAwesome: PrevIcon="BitIconInfo.Fa("solid chevron-left")"
    /// Custom CSS: PrevIcon="BitIconInfo.Css("my-icon-class")"
    /// </example>
    [Parameter] public BitIconInfo? PrevIcon { get; set; }

    /// <summary>
    /// Gets or sets the name of the icon for the previous button from the built-in Fluent UI icons.
    /// </summary>
    /// <remarks>
    /// The icon name should be from the Fluent UI icon set (e.g., <c>BitIconName.ChevronLeft</c>).
    /// <br />
    /// For external icon libraries, use <see cref="PrevIcon"/> instead.
    /// <br />
    /// Like <see cref="PrevIcon"/>, the icon is given for a left-to-right carousel and is mirrored in a right-to-left one.
    /// </remarks>
    [Parameter] public string? PrevIconName { get; set; }

    /// <summary>
    /// Adapts <see cref="VisibleItemsCount"/> and <see cref="ScrollItemsCount"/> to the width of the carousel.
    /// </summary>
    /// <remarks>
    /// Each option applies while the carousel is no wider than its <see cref="BitCarouselResponsiveOption.Breakpoint"/>,
    /// and the narrowest matching one wins. A carousel wider than every breakpoint keeps the counts of its own
    /// parameters. The width that is matched against is the width of the carousel itself, not of the window, so
    /// the same carousel adapts to the room it is given inside a sidebar and inside a full width page.
    /// </remarks>
    [Parameter] public IEnumerable<BitCarouselResponsiveOption>? ResponsiveOptions { get; set; }

    /// <summary>
    /// Number of items that is going to be changed on navigation.
    /// </summary>
    /// <remarks>
    /// It is clamped to <see cref="VisibleItemsCount"/>, since a carousel cannot skip over slides that were
    /// never shown. A non-infinite carousel also moves by fewer items near its ends when a full move would
    /// overshoot them, so its first and last pages always stay full.
    /// </remarks>
    [Parameter] public int ScrollItemsCount { get; set; } = 1;

    /// <summary>
    /// The page (1 based, like <see cref="GoTo(int)"/>) the carousel is showing, bindable two ways with
    /// <c>@bind-SelectedPage</c>.
    /// </summary>
    /// <remarks>
    /// Setting it moves the carousel there (animated, the way <see cref="GoTo(int)"/> does), and every move of
    /// the carousel writes the new page back. On the first render it takes the place of <see cref="DefaultPage"/>.
    /// A value outside of the range of the carousel is clamped to its first or last page and written back, and
    /// 0 (the default) leaves the page to <see cref="DefaultPage"/>.
    /// </remarks>
    [Parameter, TwoWayBound]
    public int SelectedPage { get; set; }

    /// <summary>
    /// Renders a play/pause button next to the dots, so the auto scrolling can be stopped and started again.
    /// </summary>
    /// <remarks>
    /// Only rendered while <see cref="AutoPlay"/> is enabled. It moves to the row of the next/prev buttons when
    /// <see cref="ButtonsPlacement"/> puts that row on a side that comes before the dots. Offering this control
    /// is what the "pause, stop, hide" success criterion of WCAG asks of any content that moves on its own for
    /// more than five seconds, so turn it on for a carousel that carries meaningful content.
    /// </remarks>
    [Parameter] public bool ShowPlayPause { get; set; }

    /// <summary>
    /// The size of the dots and of the next/prev buttons of the carousel.
    /// </summary>
    /// <remarks>
    /// An explicit value wins over <c>--bit-Carousel-dot-size</c> and <c>--bit-Carousel-button-size</c>; left unset,
    /// the carousel is medium unless those variables say otherwise.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public BitSize? Size { get; set; }

    /// <summary>
    /// Stops the auto scrolling as soon as the carousel is navigated by hand.
    /// </summary>
    /// <remarks>
    /// Once stopped this way the rotation only comes back through <see cref="Resume"/> or the play/pause
    /// button, which is what someone who took over the carousel expects.
    /// </remarks>
    [Parameter] public bool StopOnInteraction { get; set; }

    /// <summary>
    /// Stops the auto scrolling on the last page instead of rewinding to the first one.
    /// </summary>
    /// <remarks>
    /// It has no effect while <see cref="InfiniteScrolling"/> is enabled, where there is no last page to
    /// stop on.
    /// </remarks>
    [Parameter] public bool StopOnLastSlide { get; set; }

    /// <summary>
    /// The custom CSS styles for the different parts of the carousel.
    /// </summary>
    [Parameter, ResetStyleBuilder]
    public BitCarouselClassStyles? Styles { get; set; }

    /// <summary>
    /// Stacks the slides vertically, so the carousel scrolls up and down instead of left and right.
    /// </summary>
    /// <remarks>
    /// A vertical carousel is laid out over the height of its root element, so give it one (the default is
    /// a fixed height, and any height set through <see cref="BitComponentBase.Style"/> or a class replaces
    /// it). Its direction does not flip in right-to-left, since only the horizontal axis has a direction.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public bool Vertical { get; set; }

    /// <summary>
    /// Number of items that is visible in the carousel.
    /// </summary>
    /// <remarks>
    /// The XS to XXL variants of the parameter override it responsively, based on the width the
    /// carousel itself is laid out at (not the width of the viewport). They apply from their
    /// breakpoint upwards, so a carousel that only sets a couple of them keeps the value of the
    /// largest one below its width, and falls back to this parameter below the smallest one.
    /// The breakpoints are the shared ones of bit BlazorUI: 600, 960, 1280, 1920 and 2560 pixels.
    /// A matching <see cref="ResponsiveOptions"/> entry takes precedence over all of them.
    /// </remarks>
    [Parameter] public int VisibleItemsCount { get; set; } = 1;

    /// <summary>
    /// Number of visible items in the large breakpoint (from 1280px up, see <see cref="VisibleItemsCount"/>).
    /// </summary>
    [Parameter] public int? VisibleItemsCountLg { get; set; }

    /// <summary>
    /// Number of visible items in the medium breakpoint (from 960px up, see <see cref="VisibleItemsCount"/>).
    /// </summary>
    [Parameter] public int? VisibleItemsCountMd { get; set; }

    /// <summary>
    /// Number of visible items in the small breakpoint (from 600px up, see <see cref="VisibleItemsCount"/>).
    /// </summary>
    [Parameter] public int? VisibleItemsCountSm { get; set; }

    /// <summary>
    /// Number of visible items in the extra large breakpoint (from 1920px up, see <see cref="VisibleItemsCount"/>).
    /// </summary>
    [Parameter] public int? VisibleItemsCountXl { get; set; }

    /// <summary>
    /// Number of visible items in the extra small breakpoint (from 0 up, see <see cref="VisibleItemsCount"/>).
    /// </summary>
    [Parameter] public int? VisibleItemsCountXs { get; set; }

    /// <summary>
    /// Number of visible items in the extra extra large breakpoint (from 2560px up, see <see cref="VisibleItemsCount"/>).
    /// </summary>
    [Parameter] public int? VisibleItemsCountXxl { get; set; }

    /// <summary>
    /// Navigates the carousel with the wheel of the mouse (or with a two finger scroll on a trackpad).
    /// </summary>
    /// <remarks>
    /// The carousel keeps the wheel to itself while this is enabled, so the page underneath it does not
    /// scroll while the pointer is over the carousel.
    /// <br />
    /// Rolling the wheel away from the reader (down) moves the carousel forwards, whichever way its
    /// slides are laid out, since a wheel is not a grab of the slides the way a drag is. A horizontal
    /// scroll, on the other hand, is a motion along the slides, so it follows the visual direction of the
    /// carousel (scrolling to the right reveals the slides sitting on the right). A vertical carousel
    /// ignores it, since there the horizontal axis runs across the slides rather than along them.
    /// </remarks>
    [Parameter] public bool Wheel { get; set; }



    /// <summary>
    /// Whether the carousel can move to a page after the one it is showing, which is when its next button is shown.
    /// </summary>
    /// <remarks>
    /// It is always true while <see cref="InfiniteScrolling"/> is enabled and the carousel has more than one page, since
    /// its last page is followed by the first one, and false while it has a single page or none (before it is laid out).
    /// It does not account for <see cref="BitComponentBase.Disabled"/>, under which no move is made at all.
    /// <see cref="OnNavigationStateChange"/> reports every change of it.
    /// </remarks>
    public bool CanGoNext => _pagesCount > 1 && (InfiniteScrolling || (_currentIndices.Length > 0 && _currentIndices[^1] < _allItems.Count - 1));

    /// <summary>
    /// Whether the carousel can move to a page before the one it is showing, which is when its previous button is shown.
    /// </summary>
    /// <remarks>
    /// It is always true while <see cref="InfiniteScrolling"/> is enabled and the carousel has more than one page, since
    /// its first page is preceded by the last one, and false while it has a single page or none (before it is laid out).
    /// It does not account for <see cref="BitComponentBase.Disabled"/>, under which no move is made at all.
    /// <see cref="OnNavigationStateChange"/> reports every change of it.
    /// </remarks>
    public bool CanGoPrev => _pagesCount > 1 && (InfiniteScrolling || (_currentIndices.Length > 0 && _currentIndices[0] > 0));

    /// <summary>
    /// The zero based index of the page the carousel is currently showing.
    /// </summary>
    /// <remarks>
    /// It is <see cref="SelectedPage"/> minus one, read straight off the carousel.
    /// </remarks>
    public int CurrentPage => _currentPage;

    /// <summary>
    /// The number of items (slides) of the carousel.
    /// </summary>
    public int ItemsCount => _allItems.Count;

    /// <summary>
    /// Whether the auto scrolling is currently running.
    /// </summary>
    /// <remarks>
    /// It is false while the rotation is paused for any reason, including the pointer resting over the
    /// carousel and the page sitting in a background tab.
    /// </remarks>
    public bool IsPlaying => _autoPlayTimer?.Enabled ?? false;

    /// <summary>
    /// Whether the auto scrolling has been paused through <see cref="Pause"/> or the play/pause button, or
    /// started paused because reduced motion was requested (see <see cref="AutoPlay"/>).
    /// </summary>
    public bool IsPaused => _isPaused || _stopped;

    /// <summary>
    /// The number of pages of the carousel.
    /// </summary>
    public int PagesCount => _pagesCount;



    /// <summary>
    /// Navigates to the next carousel item.
    /// </summary>
    public async Task GoNext()
    {
        await Next();
    }

    /// <summary>
    /// Navigates to the previous carousel item.
    /// </summary>
    public async Task GoPrev()
    {
        await Prev();
    }

    /// <summary>
    /// Navigates to the given carousel page number (1 based).
    /// </summary>
    /// <param name="number">
    /// The 1 based number of the page to navigate to. Values outside of the range of the carousel are
    /// clamped to its first or last page, or wrapped around while <see cref="InfiniteScrolling"/> is enabled.
    /// </param>
    public async Task GoTo(int number)
    {
        await GotoPage(number - 1);
    }

    /// <summary>
    /// Pauses the AutoPlay if enabled.
    /// </summary>
    public void Pause()
    {
        _isPaused = true;

        UpdateAutoPlayTimer();
    }

    /// <summary>
    /// Resumes the AutoPlay if enabled.
    /// </summary>
    public void Resume()
    {
        _isPaused = false;
        _stopped = false;

        // Asking for the rotation is what the hover and focus pauses wait for, and the play/pause button
        // that asks for it is itself under the pointer and holding the focus, so the pointer and the focus
        // already inside the carousel no longer hold it back. Only leaving the carousel and coming back
        // (or moving the focus on inside it) pauses it again.
        _hoverOverridden = _hovered;
        _focusOverridden = _focused;

        UpdateAutoPlayTimer();
    }

    /// <summary>
    /// Pauses the AutoPlay when it is running, and resumes it when it is paused.
    /// </summary>
    public void TogglePlay()
    {
        if (IsPaused)
        {
            Resume();
        }
        else
        {
            Pause();
        }
    }

    /// <summary>
    /// Measures the carousel again and lays its slides out accordingly.
    /// </summary>
    /// <remarks>
    /// The carousel already does this on its own whenever it is resized and whenever its items change, so
    /// this is only needed after something else moved the ground under it (a container that changed size
    /// without the carousel changing size with it, for example).
    /// </remarks>
    public async Task Refresh()
    {
        await ResetDimensionsAsync();
    }



    [JSInvokable("OnResize")]
    public async Task _OnResize(ContentRect rect)
    {
        if (IsDisposing) return;

        // The size the responsive options are matched against (and the slides are sized from) is the one
        // of the container the observer is registered on, which is exactly what it reports here.
        if (rect is not null && rect.Width > 0)
        {
            var isSizeKept = Math.Abs(rect.Width - _containerWidth) < 0.5 && (Vertical is false || Math.Abs(rect.Height - _containerHeight) < 0.5);

            _containerWidth = rect.Width;
            _containerHeight = rect.Height;

            // The observer reports the size it starts from as well, and a height that only follows the slide shown. The
            // slides are laid out in shares of the container, so neither moves anything: before the first layout it is
            // the one coming that reads the size, and after it a horizontal carousel hangs on its width alone.
            if (_afterFirstRender is false || isSizeKept) return;
        }

        await ResetDimensionsAsync();
    }



    internal void RegisterItem(BitCarouselItem item)
    {
        item.Index = _allItems.Count;

        _allItems.Add(item);

        // A slide that arrives after the first render is only laid out once the measurement lands, so until then it is
        // given the state the current indices give it, rather than the default that would mark it as one more current
        // slide (reachable with the keyboard and read out) beside the ones actually on screen.
        if (_afterFirstRender)
        {
            item.InternalIsCurrent = Array.IndexOf(_currentIndices, item.Index) >= 0;
        }

        _needsReset = true;

        _layoutPending = true;

        StateHasChanged();
    }

    internal void UnregisterItem(BitCarouselItem carouselItem)
    {
        // The items unregister while they are being disposed, which also happens when the carousel goes away with
        // them: re-indexing the ones that are left and laying them out again is work for a carousel that is gone.
        if (IsDisposing) return;

        if (_allItems.Remove(carouselItem) is false) return;

        // The indices of the items are what every calculation of the carousel is written in terms of, so
        // the ones after the removed item are moved up rather than left pointing one slot too far.
        for (int i = 0; i < _allItems.Count; i++)
        {
            _allItems[i].Index = i;
        }

        _needsReset = true;

        _layoutPending = true;

        StateHasChanged();
    }



    protected override string RootElementClass => "bit-csl";

    protected override void RegisterCssClasses() => ClassBuilder.Register(BuildCssClasses);

    private void BuildCssClasses(BitCssParts parts)
    {
        parts.Add(Classes?.Root);

        parts.Add(Vertical, "bit-csl-vrt");

        // The direction the slides are laid out in (see _IsRtl), which the stylesheet places the next/prev buttons by:
        // the class follows the slides rather than the page, so the buttons never sit at the edges they do not go to.
        parts.Add(_IsRtl, "bit-csl-rtl");

        parts.Add(DotsPlacement switch
        {
            BitPlacement.Top => "bit-csl-dtop",
            BitPlacement.Start => "bit-csl-dstr",
            BitPlacement.End => "bit-csl-dend",
            _ => string.Empty
        });

        parts.Add(GetButtonsPlacementClass());

        // Size, Accent and Color publish nothing while they are unset, which is what lets the stylesheet tell a default
        // from a choice: the public --bit-Carousel-* variables restyle the default and never an explicit value.
        parts.Add(BitCssClasses.Size(Size, "bit-csl"));

        parts.Add(Accent switch
        {
            BitColorKind.Primary => "bit-csl-apri",
            BitColorKind.Secondary => "bit-csl-asec",
            BitColorKind.Tertiary => "bit-csl-ater",
            BitColorKind.Transparent => "bit-csl-atra",
            _ => string.Empty
        });

        // The color classes come after the accent ones in the stylesheet, so a carousel that sets both
        // ends up with the color it was given rather than with the accent it fell back to.
        parts.Add(BitCssClasses.Color(Color, "bit-csl"));
    }

    protected override void RegisterCssStyles() => StyleBuilder.Register(BuildCssStyle);

    private void BuildCssStyle(BitCssParts parts)
    {
        parts.Add(Styles?.Root);

        if (Gap.HasValue())
        {
            parts.Add($"--bit-csl-gap:{Gap}");
        }

        // The duration is handed to the stylesheet as the -full token rather than written into the
        // transitions directly, so the stylesheet can still scale it by the shared motion factor and the
        // reduced motion preference collapse it (an inline duration would be out of reach of the tokens).
        parts.Add(FormattableString.Invariant($"--bit-csl-dur-full:{Math.Max(0, AnimationDuration)}s"));
    }

    protected override void OnInitialized()
    {
        // The utility is shared, so another component may already have asked the page; what it knows is taken right
        // away, and whatever it learns later - the answer to the first call, or to one it retried - comes as a change.
        _pageVisibility.OnChange += PageVisibilityChange;
        _pageHidden = _pageVisibility.IsHidden;

        base.OnInitialized();
    }

    protected override void OnParametersSet()
    {
        _parametersVersion++;

        CascadingParameters?.UpdateParameters(this);

        // The items are rendered under a fixed cascade, so a change here does not reach them through it (and an item
        // without a parameter Blazor treats as changed, such as a ChildContent, is not rendered again by a render of
        // the carousel either), and they build their strings out of these: compared by value, so a ClassStyles
        // changed in place counts.
        var itemClassStyles = (Classes?.Item, Classes?.CurrentItem, Styles?.Item, Styles?.CurrentItem);

        if (_lastItemClassStyles != itemClassStyles)
        {
            _lastItemClassStyles = itemClassStyles;

            foreach (var item in _allItems)
            {
                item.RefreshClassStyles();
            }
        }

        _directionStyle = ExplicitRtl is true ? "direction:rtl" : string.Empty;

        // The hover is listened to only where it pauses the rotation (ListensToHover): once it is not, a pointer that was
        // over the carousel cannot be heard leaving it, so it no longer counts as there, and cannot hold the rotation
        // back later. A pointer still over it when AutoPlay comes back on is heard again once it leaves and re-enters.
        if (ListensToHover is false)
        {
            _hovered = false;
            _hoverOverridden = false;
        }

        ClampCounts();

        // A page handed in from outside is only acted on when it differs from the last one the carousel
        // saw (or wrote back itself), so the echo of its own write back through @bind is not a request to
        // move. Before the first layout it is simply where the carousel starts (see ResetDimensionsAsync).
        if (SelectedPageHasBeenSet && SelectedPage > 0 && SelectedPage != _appliedSelectedPage)
        {
            _appliedSelectedPage = SelectedPage;

            if (_defaultPageApplied)
            {
                _pendingSelectedPage = SelectedPage;
            }
        }

        // A reader who asked the system for less motion is not handed a slide show that starts moving on
        // its own, including one whose AutoPlay is only switched on after the first render (the one it is
        // on from the start is paused in OnAfterRenderAsync).
        if (AutoPlay && _autoPlayApplied is false && _afterFirstRender && _prefersReducedMotion)
        {
            _isPaused = true;
        }

        _autoPlayApplied = AutoPlay;

        var signature = ComputeLayoutSignature();

        if (_layoutSignature != signature)
        {
            _layoutSignature = signature;

            _needsReset = _afterFirstRender;
        }

        // What the carousel takes away from the browser is kept apart from where its slides sit, so
        // turning the wheel navigation on or off costs a flag on a listener rather than a round trip
        // to measure the carousel and a re-layout of every one of its slides.
        var preventSignature = FormattableString.Invariant($"{Vertical}|{NoKeyboard}|{NoDrag}|{Wheel}|{Disabled}|{DragThreshold}");

        if (_preventSignature != preventSignature)
        {
            _preventSignature = preventSignature;

            _needsRegister = _afterFirstRender;
        }

        UpdateAutoPlayTimer();

        _layoutPending = true;

        base.OnParametersSet();
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        ReleasePlacement();

        // The navigation state this render put on screen, which is the one OnNavigationStateChange may report below.
        var renderedNavigationState = NavigationState;

        if (firstRender)
        {
            _dotnetObj = DotNetObjectReference.Create(this);

            // The page is asked whether it is hidden alongside the round trips below, since the answer depends on
            // none of them; it is only waited for where the timer could first start.
            var pageVisibilityInit = _pageVisibility.Init();

            // The observer watches the container rather than the root, since that is the box the slides
            // are laid out in: the root also holds the row of dots, which is none of their business.
            var resizeObserver = _js.BitObserversRegisterResize(UniqueId, _carouselContainer, _dotnetObj).AsTask();

            // A reader who asked the system for less motion is not handed a slide show that starts moving on
            // its own: the rotation starts paused, and the play/pause button (or Resume) starts it. A
            // carousel opted back into motion with ForceAnimation (itself or through an ancestor) plays.
            // It is settled before anything below can start the timer, so a carousel that starts paused
            // never renders (or moves) as a playing one first.
            var prefersReducedMotion = _js.BitUtilsPrefersReducedMotion(RootElement).AsTask();

            // None of the calls depends on another, so all are sent before any is waited for.
            await Task.WhenAll(resizeObserver, prefersReducedMotion);

            _prefersReducedMotion = await prefersReducedMotion;

            if (AutoPlay && _prefersReducedMotion)
            {
                _isPaused = true;
            }

            // A tab that is already in the background is known before the layout below starts the timer, so the
            // rotation never starts (or renders as playing) in a page nobody is looking at. A call that failed is
            // retried by the utility itself, whose answer reaches PageVisibilityChange, so nothing waits for it here.
            await pageVisibilityInit;

            _afterFirstRender = true;
            _needsReset = false;
            _needsRegister = false;

            await ResetDimensionsAsync();

            await RegisterPreventDefaultsAsync();

            UpdateAutoPlayTimer();
        }
        else
        {
            if (_needsReset)
            {
                _needsReset = false;

                await ResetDimensionsAsync();
            }

            if (_needsRegister)
            {
                _needsRegister = false;

                await RegisterPreventDefaultsAsync();
            }

            // A page requested through SelectedPage is navigated to once the carousel is laid out and not
            // in the middle of another move; a move that is under way asks for a render when it is over.
            // A carousel with no pages (its items are being reloaded, for one) keeps the request until it
            // has somewhere to go: the re-layout that brings the pages back renders it again. A disabled
            // carousel does not move, so it keeps the request as well until it is enabled again, instead
            // of dropping it and writing its current page back over it.
            if (_pendingSelectedPage is { } page && Disabled is false && _navigating is false && _needsReset is false && _pagesCount > 0)
            {
                _pendingSelectedPage = null;

                await GotoPage(page - 1);

                // A page the carousel was already on (or one clamped onto it) does not move it, so the
                // clamped value is written back here rather than by the move.
                await SyncSelectedPage();
            }
        }

        if (_pendingFocus is { } focusTarget)
        {
            _pendingFocus = null;

            await focusTarget.FocusSafelyAsync();
        }

        await ReportNavigationState(renderedNavigationState);

        await base.OnAfterRenderAsync(firstRender);
    }



    private async Task RegisterPreventDefaultsAsync()
    {
        if (IsDisposing) return;

        var keys = (NoKeyboard || Disabled) ? [] : (Vertical ? _verticalNavigationKeys : _horizontalNavigationKeys);

        var navigationKeys = _js.BitUtilsRegisterNavigationKeys(RootElement, keys, _dotnetObj).AsTask();

        // Dragging a slide must not start the browser's own drag of an image inside it, but it is
        // suppressed in the browser rather than with Blazor's static preventDefault directive, so a
        // pointerdown on the next/prev buttons is left alone and they can still take the focus.
        // The same threshold that turns a drag into a move also tells a drag from a click, so letting go
        // of a slide that was dragged over a link or a button inside it does not also follow it. It is
        // measured along the axis HandlePointerMove measures it along, so a scroll across the carousel that
        // ends on a link is not taken for a drag there either.
        var pointerDown = _js.BitUtilsRegisterPreventPointerDown(_carouselContainer, NoDrag is false && Disabled is false, Math.Max(1, DragThreshold), Vertical ? "y" : "x").AsTask();

        // Keeping the wheel to the carousel is suppressed in the browser as well, since the listener
        // Blazor's preventDefault directive goes through is a passive one before net10.0, which makes
        // preventing the wheel through it a no-op there. Only the axis the carousel navigates on is
        // taken, matching HandleWheel: a vertical carousel leaves a sideways scroll to the page.
        var wheel = _js.BitUtilsRegisterPreventWheel(_carouselContainer, Wheel && Disabled is false, Vertical).AsTask();

        // None of the three waits for another, so they cost one round trip together.
        await Task.WhenAll(navigationKeys, pointerDown, wheel);
    }

    // Everything that changes where the slides sit is folded into one signature, so a single comparison
    // decides whether the carousel has to be measured and laid out again.
    private string ComputeLayoutSignature()
    {
        return FormattableString.Invariant(
            $"{_internalVisibleItemsCount}|{_internalScrollItemsCount}|{Vertical}|{Fade}|{InfiniteScrolling}|{Dir}|{NoKeyboard}|{NoDrag}|{Disabled}");
    }

    // The responsive variants of VisibleItemsCount apply from their breakpoint (of the width of the
    // carousel itself) upwards, like the columns of BitGrid, so the one that wins is the largest
    // breakpoint the carousel has grown past that was actually set. Before the first measurement
    // (and on prerendering, where there is nothing to measure) the base value is used.
    private int ResolveVisibleItemsCount()
    {
        if (_containerWidth <= 0) return VisibleItemsCount;

        int? resolved = VisibleItemsCountXs;

        if (_containerWidth >= BitBreakpoints.Sm) resolved = VisibleItemsCountSm ?? resolved;
        if (_containerWidth >= BitBreakpoints.Md) resolved = VisibleItemsCountMd ?? resolved;
        if (_containerWidth >= BitBreakpoints.Lg) resolved = VisibleItemsCountLg ?? resolved;
        if (_containerWidth >= BitBreakpoints.Xl) resolved = VisibleItemsCountXl ?? resolved;
        if (_containerWidth >= BitBreakpoints.Xxl) resolved = VisibleItemsCountXxl ?? resolved;

        return resolved ?? VisibleItemsCount;
    }

    // The narrowest option the carousel still fits in wins, so the options can be listed in any order. A
    // width of zero means the carousel has not been measured yet, where its own counts are all there is.
    private BitCarouselResponsiveOption? GetResponsiveOption()
    {
        if (ResponsiveOptions is null) return null;
        if (_containerWidth <= 0) return null;

        BitCarouselResponsiveOption? matched = null;

        foreach (var option in ResponsiveOptions)
        {
            if (option is null) continue;
            if (option.Breakpoint < _containerWidth) continue;
            if (matched is null || option.Breakpoint < matched.Breakpoint)
            {
                matched = option;
            }
        }

        return matched;
    }

    // Both counts have to make sense on their own (a carousel showing zero items would divide by zero) and
    // against each other (a carousel cannot scroll past what it shows, or show more slides than it holds).
    private void ClampCounts()
    {
        var itemsCount = _allItems.Count;

        // A matching responsive option is the most specific thing the carousel was told about its width, so
        // it wins over the breakpoint variants of VisibleItemsCount, which in turn win over the base value.
        var option = GetResponsiveOption();

        var visible = Fade ? 1 : Math.Max(1, option?.VisibleItemsCount ?? ResolveVisibleItemsCount());

        if (itemsCount > 0 && visible > itemsCount)
        {
            visible = itemsCount;
        }

        _internalVisibleItemsCount = visible;

        _internalScrollItemsCount = Fade ? 1 : Math.Clamp(option?.ScrollItemsCount ?? ScrollItemsCount, 1, visible);
    }

    // A page is one step of the carousel, which is what the dots stand for and what OnChange reports. The
    // steps are as far apart as the carousel scrolls, so a carousel that shows several slides and moves
    // them one at a time has a step (and a dot) per slide rather than per screenful, and its dots keep up
    // with it. A carousel that moves by everything it shows has the screenful back as its step.
    private int CalculatePagesCount(int itemsCount, int visible, int scroll)
    {
        if (itemsCount < 1 || visible < 1 || scroll < 1) return 0;

        if (InfiniteScrolling) return (int)Math.Ceiling((decimal)itemsCount / scroll);

        if (itemsCount <= visible) return 1;

        return (int)Math.Ceiling((decimal)(itemsCount - visible) / scroll) + 1;
    }

    private string Translate(double percent)
    {
        return Vertical
            ? FormattableString.Invariant($"transform:translateY({percent}%)")
            : FormattableString.Invariant($"transform:translateX({percent}%)");
    }

    // Only the transform is animated, so the move stays on the compositor and the size a slide is given
    // by a re-layout still lands at once. The duration lives in a CSS variable (fed from AnimationDuration
    // in BuildCssStyle), so the stylesheet can scale it by the shared motion factor, which the
    // 'prefers-reduced-motion: reduce' preference collapses.
    private string Transition()
    {
        return "transition:transform var(--bit-csl-dur) var(--bit-csl-ease)";
    }

    // Whether the carousel is laid out right to left: the direction Dir names, or else the one the browser resolved
    // for the container at the last measurement (see ResetDimensionsAsync) - left to right before the first one.
    private bool _IsRtl => ExplicitRtl ?? _resolvedRtl;

    private async Task ResetDimensionsAsync()
    {
        if (IsDisposed) return;

        // A re-layout in the middle of a move would read its half applied state as if it were settled and
        // leave the slides at the wrong offsets, so it waits for the move to be over. The move ends with a
        // render of its own, which is where the deferred re-layout is picked up again.
        if (_navigating)
        {
            _needsReset = true;
            return;
        }

        // The slides are placed with physical transforms, so the layout is only right in the direction the
        // container is actually laid out in. A Dir that names none leaves it to the page or to the content, which
        // only the browser knows, so it is read with every measurement: a page that changes direction is picked
        // up by the next re-layout (a resize, a change of the items or the parameters, Refresh). The two reads do
        // not depend on each other, so both are sent before either is awaited and cost one round trip together.
        var rtl = ExplicitRtl is null ? IsRtlAsync(_js, _carouselContainer).AsTask() : null;

        // The measurement comes first because the width it reports is also what the responsive options (and
        // the breakpoint variants of VisibleItemsCount) are matched against, so the counts below are the ones
        // the carousel actually has room for. It is the same element the resize observer watches, so a
        // layout that follows a resize and one that follows a change of the items measure the same box.
        var rect = await _js.BitUtilsGetBoundingClientRect(_carouselContainer);

        if (rtl is not null)
        {
            var resolvedRtl = await rtl;

            if (_resolvedRtl != resolvedRtl)
            {
                _resolvedRtl = resolvedRtl;

                ClassBuilder.Reset();
            }
        }

        if (IsDisposed) return;

        if (rect is not null && rect.Width > 0)
        {
            _containerWidth = rect.Width;
            _containerHeight = rect.Height;
        }

        LayOutSlides();

        // A re-layout can land the carousel on another page (a breakpoint that changed how many pages there
        // are), which the bound page follows, the same way it follows a move.
        await SyncSelectedPage();

        StateHasChanged();
    }

    // A carousel is only measured once it has rendered in the browser, which a prerendered or a statically
    // rendered one never has, but most of its layout takes no measurement at all: how many pages there are, the
    // dots that stand for them, the page it starts on, which slides are on screen (and which are inert), and
    // where each of them sits, as a share of the container rather than in pixels. So it is laid out as the
    // items arrive and the parameters change, which is what a page shows before it is interactive and all a
    // static page ever shows. The interactive render that replaces a prerendered one is laid out the same way
    // from the same parameters, so the hand-over moves nothing, and the first measurement takes over from there.
    // Only what does hang on the width - the breakpoint variants of VisibleItemsCount and the
    // ResponsiveOptions - waits for it.
    // The slides register one by one as they are first rendered, and each of them changes the count every slide's
    // layout (and accessible name) is written in terms of, so a registration or a parameter change only asks for
    // a layout, and the render it queues lays them all out once (see the top of BitCarousel.razor) - rather than
    // laying every slide out again for each slide that arrives.
    private void LayOutBeforeFirstRender()
    {
        if (_layoutPending is false) return;

        _layoutPending = false;

        if (_afterFirstRender || IsDisposed) return;

        LayOutSlides();
    }

    // Lays the slides out against the last measurement that landed, or against none (see LayOutBeforeFirstRender).
    private void LayOutSlides()
    {
        ClampCounts();

        // The counts the measurement landed on are the ones the next comparison has to be made against,
        // so a breakpoint the carousel just crossed does not read as a parameter change and buy a second
        // measurement and re-layout of everything on the next time its parameters are set.
        _layoutSignature = ComputeLayoutSignature();

        var itemsCount = _allItems.Count;
        var visible = _internalVisibleItemsCount;
        var scroll = _internalScrollItemsCount;

        var itemsCountChanged = _laidOutItemsCount != itemsCount;

        _laidOutItemsCount = itemsCount;

        var hadPages = _pagesCount > 1;

        _pagesCount = CalculatePagesCount(itemsCount, visible, scroll);

        // The root only lays a row of buttons of their own out (GetButtonsPlacementClass) while there is a page to go to.
        if (hadPages != _pagesCount > 1)
        {
            ClassBuilder.Reset();
        }

        // The dots are only rendered while there is more than one page, one per page, so the references
        // of the dots the new count no longer renders are let go of rather than kept pointing at nothing.
        if (_pagesCount <= 1)
        {
            _dotRefs.Clear();
        }
        else
        {
            foreach (var stale in _dotRefs.Keys.Where(k => k >= _pagesCount).ToArray())
            {
                _dotRefs.Remove(stale);
            }
        }

        // The page the carousel is on is kept across a re-layout, so resizing the window (or adding a slide)
        // does not throw the reader back to the first page.
        var first = _currentIndices.Length > 0 ? _currentIndices[0] : 0;

        // The page the carousel starts on is applied to the first layout that has something to lay out, so
        // it is rendered on that page instead of sliding over to it after the fact. A layout before the first
        // render applies it without settling it: the measurement may land on other counts, whose pages the
        // start page is then a page of.
        if (_defaultPageApplied is false && itemsCount > 0)
        {
            _defaultPageApplied = _afterFirstRender;

            var startPage = _appliedSelectedPage > 0 ? _appliedSelectedPage : DefaultPage;

            first = Math.Clamp(startPage - 1, 0, Math.Max(0, _pagesCount - 1)) * scroll;
        }

        if (first < 0 || first >= itemsCount) first = 0;

        if (InfiniteScrolling is false)
        {
            first = Math.Min(first, Math.Max(0, itemsCount - visible));
        }

        // A page of an infinite carousel can borrow slides from the other end (GotoPage wraps the
        // indices that run past the last item around to the first one), so a re-layout wraps them
        // the same way instead of cutting the borrowed slides off.
        _currentIndices = InfiniteScrolling && itemsCount > 0
            ? Enumerable.Range(first, visible).Select(i => i % itemsCount).ToArray()
            : Enumerable.Range(first, visible).Where(i => i < itemsCount).ToArray();
        _othersIndices = [];

        _currentPage = CalculateCurrentPage(_currentIndices, visible);

        SetNavigationButtonsVisibility();
        UpdateItemsCurrentState();

        // The page count above is what the auto play hinges on, so the timer is re-evaluated here:
        // a carousel that only just received enough items to have somewhere to rotate to starts, and
        // one whose items were taken away stops.
        UpdateAutoPlayTimer();

        // The accessible name a slide falls back to counts the slides around it, so all of them are
        // rendered again when the carousel gains or loses one. Nothing else about a slide depends on
        // the others, so an ordinary re-layout (a resize, for one) leaves them alone.
        if (itemsCountChanged)
        {
            foreach (var item in _allItems)
            {
                item.Refresh();
            }
        }

        // The slides are sized from the axis the carousel runs on, out of the last measurement that
        // landed. A carousel that has not been measured yet (or was measured while it was collapsed) gives
        // each slide its share of the container as a percentage instead, which is the same size for as long
        // as the container keeps the one it would be measured at; the transforms below are percentages of
        // the slide itself either way, so the slides sit where a measurement would put them.
        var size = Vertical ? _containerHeight : _containerWidth;
        var sign = (Vertical is false && _IsRtl) ? -1 : 1;

        var itemStyle = size > 0
            ? (Vertical
                ? FormattableString.Invariant($"height:{size / visible}px;width:100%;display:block")
                : FormattableString.Invariant($"width:{size / visible}px;display:block"))
            : (Vertical
                ? FormattableString.Invariant($"height:calc(100% / {visible});width:100%;display:block")
                : FormattableString.Invariant($"width:calc(100% / {visible});display:block"));

        for (int i = 0; i < itemsCount; i++)
        {
            var item = _allItems[i];

            item.InternalStyle = itemStyle;
            item.InternalTransitionStyle = string.Empty;

            if (Fade)
            {
                var isCurrent = Array.IndexOf(_currentIndices, i) >= 0;

                item.InternalTransformStyle = string.Empty;
                item.InternalFadeStyle = isCurrent ? "opacity:1;z-index:1" : "opacity:0;z-index:0";
            }
            else
            {
                // A slide that is on screen sits at its place in the visible run, and everything else
                // is laid out relative to the first visible slide, which is what puts the slides before
                // the current page out to its start rather than piling them up after it.
                var position = Array.IndexOf(_currentIndices, i);

                if (position < 0) position = i - first;

                item.InternalFadeStyle = string.Empty;
                item.InternalTransformStyle = Translate(sign * 100 * position);
            }
        }
    }

    // Writes the page the carousel is on back to SelectedPage. The value is recorded as seen before it is
    // handed out, so the echo that comes back through @bind is not taken as a request to move; a
    // one-way bound page that cannot be written keeps the value it was given instead, so it does not
    // snap the carousel back the next time the parent renders.
    private async Task SyncSelectedPage()
    {
        if (_pagesCount < 1) return;
        if (_pendingSelectedPage.HasValue) return;

        var page = _currentPage + 1;

        if (SelectedPage == page) return;

        var previous = _appliedSelectedPage;

        _appliedSelectedPage = page;

        if (await AssignSelectedPage(page) is false)
        {
            _appliedSelectedPage = previous;
        }
    }

    // Every caller renders the carousel after it (or runs in its render), which is where the slides whose state
    // changed are rendered (RenderItemsCurrentState).
    private void UpdateItemsCurrentState()
    {
        for (int i = 0; i < _allItems.Count; i++)
        {
            _allItems[i].InternalIsCurrent = Array.IndexOf(_currentIndices, i) >= 0;
        }
    }

    // The slides whose current state, layout or accessible name (BitCarouselItem.Refresh) changed are rendered from the
    // carousel's own render, which puts them all in one render batch with it. A slide with a ChildContent is rendered
    // with the carousel anyway (Blazor treats a RenderFragment parameter as always changed), but one without any such
    // parameter is rendered from here alone. Rendered one by one, outside of an event
    // handler (an auto play tick, or the end of an animated move), each slide would be a batch of its own, and on Blazor
    // Server each batch reaches the browser as a message of its own: between two of them a move showed two current
    // slides (the one coming in marked before the one going out was unmarked) or none, inert and hidden from assistive
    // technology alike.
    private void RenderItemsCurrentState()
    {
        foreach (var item in _allItems)
        {
            item.RenderPendingState();
        }
    }

    // The default chevrons point to the edge their button sits at, and the direction the slides are laid out in (see
    // _IsRtl) moves the next button to the left edge of a right-to-left carousel and the previous one to its right edge.
    private string GetDefaultNextIconName()
    {
        if (Vertical) return "ChevronDown";

        return _IsRtl ? "ChevronRight bit-ico-r180" : "ChevronRight";
    }

    private string GetDefaultPrevIconName()
    {
        if (Vertical) return "ChevronUp";

        return _IsRtl ? "ChevronRight" : "ChevronRight bit-ico-r180";
    }

    // A custom icon is given for the edge its button sits at in a left-to-right carousel, and it goes along with the
    // button to the other edge of a right-to-left one, so it is mirrored there to keep pointing outwards (bit-csl-mir).
    // A page cannot do it itself, since a direction Dir does not name is only known once the carousel has measured it.
    private string? GetCustomIconMirrorClass(BitIconInfo? icon, string? iconName)
    {
        if (Vertical || _IsRtl is false) return null;

        return (icon is { IsEmpty: false } || iconName.HasValue()) ? "bit-csl-mir" : null;
    }

    // A button is shown exactly while the carousel can move its way, which is also what CanGoNext and CanGoPrev tell a
    // page: a carousel with a single page has nowhere to go, so neither button is of any use on it.
    private void SetNavigationButtonsVisibility()
    {
        _nextButtonStyle = CanGoNext ? string.Empty : "display:none";
        _prevButtonStyle = CanGoPrev ? string.Empty : "display:none";
    }

    // Over the slides a button at an end it cannot move any further towards is taken out of the layout; in a row of
    // controls (ButtonsPlacement) it keeps its room, so the dots beside it do not shift, and is only made invisible -
    // which takes it out of the tab sequence and the accessibility tree all the same.
    private static string GetButtonStyle(string hideStyle, bool outsideSlides)
    {
        return outsideSlides && hideStyle.HasValue() ? "visibility:hidden" : hideStyle;
    }

    // The side ButtonsPlacement moves the next/prev buttons to, or null for the edges of the slides they sit over.
    private BitPlacement? ButtonsSide => ButtonsPlacement is BitPlacement.Top or BitPlacement.Bottom or BitPlacement.Start or BitPlacement.End
                                         ? ButtonsPlacement
                                         : null;

    // The side the dots (and the play/pause button) are on, Bottom for every value DotsPlacement does not honour.
    private BitPlacement DotsSide => DotsPlacement is BitPlacement.Top or BitPlacement.Start or BitPlacement.End
                                     ? DotsPlacement.Value
                                     : BitPlacement.Bottom;

    // Whether a row on the first side is laid out before one on the second in the reading order of the grid of the root:
    // the Top row, then the Start and End columns beside the slides, then the Bottom row.
    private static bool IsBeforeInReadingOrder(BitPlacement side, BitPlacement other)
    {
        return GetReadingRank(side) < GetReadingRank(other);

        static int GetReadingRank(BitPlacement placement) => placement switch
        {
            BitPlacement.Top => 0,
            BitPlacement.Start => 1,
            BitPlacement.End => 2,
            _ => 3
        };
    }

    // On the side of the dots the buttons join their row, which asks nothing of the root. On another side they get a row
    // of their own (bit-csl-bcn), and the root lays the slides and the two rows out on a grid (bit-csl-bsep), so the two
    // rows can sit on sides of different axes.
    // It follows the condition the markup renders that row on, so a carousel whose buttons are hidden (HideNextPrev) or
    // left out (a single page) keeps the layout of its root.
    private string GetButtonsPlacementClass()
    {
        var side = ButtonsSide;

        if (HideNextPrev || _pagesCount <= 1 || side is null || side == DotsSide) return string.Empty;

        return side switch
        {
            BitPlacement.Top => "bit-csl-bsep bit-csl-btop",
            BitPlacement.Start => "bit-csl-bsep bit-csl-bstr",
            BitPlacement.End => "bit-csl-bsep bit-csl-bend",
            _ => "bit-csl-bsep bit-csl-bbot"
        };
    }

    private (bool CanGoPrev, bool CanGoNext, int CurrentPage, int PagesCount) NavigationState => (CanGoPrev, CanGoNext, _currentPage, _pagesCount);

    // The state is reported once the carousel has rendered it, whatever changed it - a move, the first layout, or a
    // re-layout - and only when it did change, so the render of the page the report causes does not report it again. A
    // state that changed after the render (the first layout, a re-layout or a SelectedPage move done in
    // OnAfterRenderAsync) is not on screen yet, so it is left to the render it asks for, which reports it.
    private async Task ReportNavigationState((bool CanGoPrev, bool CanGoNext, int CurrentPage, int PagesCount) renderedState)
    {
        if (IsDisposing) return;

        var state = NavigationState;

        if (state != renderedState)
        {
            StateHasChanged();
            return;
        }

        if (_reportedNavigationState == state) return;

        _reportedNavigationState = state;

        await OnNavigationStateChange.InvokeAsync();
    }

    // The moves the physical gestures ask for (an arrow key, a drag, a sideways scroll), named after the way the view
    // travels along the slides: to the right (down a vertical carousel) is the next slide of a left-to-right carousel
    // and the previous one of a right-to-left one, whose slides run the other way.
    private async Task GoRightOrDown() => await ((Vertical is false && _IsRtl) ? Prev() : Next());

    private async Task GoLeftOrUp() => await ((Vertical is false && _IsRtl) ? Next() : Prev());

    // Everything the person reading the page does to the carousel by hand goes through here first, so the
    // auto scrolling can step aside for them when it was asked to.
    private void HandleInteraction()
    {
        if (StopOnInteraction is false) return;
        if (AutoPlay is false) return;

        _stopped = true;

        UpdateAutoPlayTimer();
    }

    private async Task HandleGoRightOrDown()
    {
        HandleInteraction();

        await GoRightOrDown();
    }

    private async Task HandleGoLeftOrUp()
    {
        HandleInteraction();

        await GoLeftOrUp();
    }

    // The buttons are handled apart from the keys, the drag and the wheel that also go back and forth,
    // since only a button can hide itself from under the focus it holds. A click that left the focus
    // outside the carousel (a click or a tap in Safari does not focus the button) has no focus to hand
    // over, and pulling it in would scroll the page to the carousel and pause its rotation for nothing.
    private async Task HandleNextButtonClick()
    {
        await HandleNext();

        if (_focused)
        {
            KeepFocusOnControls(_nextButtonStyle, _prevButtonStyle, _prevButtonRef);
        }
    }

    private async Task HandlePrevButtonClick()
    {
        await HandlePrev();

        if (_focused)
        {
            KeepFocusOnControls(_prevButtonStyle, _nextButtonStyle, _nextButtonRef);
        }
    }

    // A button that reached its end is hidden, and a hidden element cannot keep the focus, so it is
    // handed over to the other button (which is the one still going somewhere) or, when that one is
    // gone as well, to the carousel itself, instead of falling back to the start of the page.
    private void KeepFocusOnControls(string clickedStyle, string otherStyle, ElementReference other)
    {
        if (clickedStyle.HasNoValue()) return;

        if (otherStyle.HasNoValue())
        {
            _pendingFocus = other;
        }
        else if (NoKeyboard is false && Disabled is false)
        {
            _pendingFocus = RootElement;
        }
    }

    private async Task HandleGotoPage(int index)
    {
        HandleInteraction();

        await GotoPage(index);
    }

    private async Task HandleNext()
    {
        HandleInteraction();

        await Next();
    }

    private async Task HandlePrev()
    {
        HandleInteraction();

        await Prev();
    }

    private async Task Prev()
    {
        if (Disabled) return;

        var itemsCount = _allItems.Count;

        if (itemsCount == 0 || _currentIndices.Length == 0) return;

        // A move back lands on the page before the current one. That is a plain move of the scroll count
        // almost everywhere, and a shorter one when leaving the last page of a carousel whose items do not
        // divide evenly into pages, since that page was pulled back to keep itself full.
        var count = InfiniteScrolling
            ? _internalScrollItemsCount
            : Math.Clamp(_currentIndices[0] - Math.Max(0, (_currentPage - 1) * _internalScrollItemsCount),
                         0, _internalVisibleItemsCount);

        if (count < 1) return;

        _othersIndices = Enumerable.Range(0, count).Select(i =>
        {
            var idx = _currentIndices[0] - (i + 1);
            if (InfiniteScrolling && idx < 0)
            {
                idx += itemsCount;
            }
            return idx;
        }).Where(i => i >= 0 && i < itemsCount).Reverse().ToArray();

        await Go(false, count);
    }

    private async Task Next()
    {
        if (Disabled) return;

        var itemsCount = _allItems.Count;

        if (itemsCount == 0 || _currentIndices.Length == 0) return;

        // Moving forward by fewer items than asked for keeps the last page full, instead of leaving a
        // blank space after the last item when the items do not divide evenly into pages.
        var count = InfiniteScrolling
            ? _internalScrollItemsCount
            : Math.Min(_internalScrollItemsCount, itemsCount - 1 - _currentIndices[^1]);

        if (count < 1) return;

        _othersIndices = Enumerable.Range(0, count).Select(i =>
        {
            var idx = _currentIndices[^1] + (i + 1);
            if (InfiniteScrolling && idx > itemsCount - 1)
            {
                idx -= itemsCount;
            }
            return idx;
        }).Where(i => i >= 0 && i < itemsCount).ToArray();

        await Go(true, count);
    }

    private async Task Go(bool isNext = false, int scrollCount = 0)
    {
        if (IsDisposed) return;
        if (Disabled) return;
        if (_othersIndices.Length == 0) return;

        // A second move started while the first one is still being handed to the browser would read the
        // half applied state as if it were settled, and leave slides behind at the wrong offsets.
        if (_navigating) return;

        var visible = _internalVisibleItemsCount;

        if (scrollCount < 1)
        {
            scrollCount = _internalScrollItemsCount;
        }

        scrollCount = Math.Clamp(scrollCount, 1, visible);

        var diff = visible - scrollCount;
        var newIndices = (isNext
            ? _currentIndices.Skip(scrollCount).Take(diff).Concat(_othersIndices)
            : _othersIndices.Concat(_currentIndices.Take(diff))).ToArray();

        var currents = _currentIndices.Where(IsValidIndex).Select(i => _allItems[i]).ToArray();
        var others = _othersIndices.Where(IsValidIndex).Select(i => _allItems[i]).ToArray();

        if (others.Length == 0) return;

        if (Fade)
        {
            var transition = "transition:opacity var(--bit-csl-dur) var(--bit-csl-ease)";

            _navigating = true;

            try
            {
                foreach (var c in currents)
                {
                    c.InternalTransitionStyle = transition;
                    c.InternalFadeStyle = "opacity:0;z-index:0";
                }

                foreach (var o in others)
                {
                    o.InternalTransitionStyle = transition;
                    o.InternalFadeStyle = "opacity:1;z-index:1";
                }

                await ApplyNewIndices(newIndices);
            }
            finally
            {
                _navigating = false;

                // A re-layout that arrived in the middle of the move was put off until it was over, and
                // this is where it is over, so it is asked for a render of its own to be picked up in.
                if (_needsReset || _pendingSelectedPage.HasValue) StateHasChanged();
            }

            return;
        }

        var sign = isNext ? 1 : -1;
        var offset = isNext ? visible : scrollCount;

        // The incoming slides are put just outside the view without a transition first, so the move
        // below animates from the edge of the carousel instead of from wherever they happened to sit.
        for (int i = 0; i < others.Length; i++)
        {
            var o = others[i];
            o.InternalTransitionStyle = string.Empty;
            var x = sign * 100 * (offset + (sign * i));
            x = (Vertical is false && _IsRtl) ? -x : x;
            o.InternalTransformStyle = Translate(x);
        }

        _navigating = true;

        // The flag covers the whole move, up to and including the bookkeeping of the new indices.
        try
        {
            // The placement above has to reach the browser as a frame of its own, otherwise it is coalesced
            // with the move below into a single style change and there is nothing left to animate. A
            // carousel that was asked for no animation wants exactly that coalescing, so it skips the
            // frame and the slides land on their new places at once.
            if (AnimationDuration > 0)
            {
                // The render is waited for rather than only asked for: inside an event handler it is queued until the
                // handler first yields, and reading the layout yields nothing on WebAssembly, where it is a synchronous
                // call - the slides would never be rendered where they are placed here.
                var rendered = _placementRendered = new();

                StateHasChanged();

                await rendered.Task;

                if (IsDisposing) return;

                // Read after that render, the layout is worked out with the slides where it placed them, which is
                // where their transition then starts from - rather than waiting for a frame that a timer guesses at.
                try
                {
                    await _js.BitUtilsGetBoundingClientRect(_carouselContainer);
                }
                catch (JSDisconnectedException) { } // the circuit is gone, nobody is left to watch the slides move
                catch (OperationCanceledException) { } // the read was cancelled as the circuit went away, or was not answered in time
                catch (JSException) { } // without the read the slides may only land on their places without moving

                if (IsDisposing) return;
            }

            offset = isNext ? visible - scrollCount : 0;

            var transitionStyle = Transition();

            for (int i = 0; i < currents.Length; i++)
            {
                var c = currents[i];
                c.InternalTransitionStyle = transitionStyle;
                var x = -sign * 100 * (scrollCount + (-sign * i));
                x = (Vertical is false && _IsRtl) ? -x : x;
                c.InternalTransformStyle = Translate(x);
            }

            for (int i = 0; i < others.Length; i++)
            {
                var o = others[i];
                o.InternalTransitionStyle = transitionStyle;
                var x = 100 * (offset + i);
                x = (Vertical is false && _IsRtl) ? -x : x;
                o.InternalTransformStyle = Translate(x);
            }

            await ApplyNewIndices(newIndices);
        }
        finally
        {
            _navigating = false;

            // A re-layout that arrived in the middle of the move was put off until it was over, and this
            // is where it is over, so it is asked for a render of its own to be picked up in.
            if (_needsReset || _pendingSelectedPage.HasValue) StateHasChanged();
        }
    }

    // Lets the move waiting for its placement to be rendered go on, if there is one.
    private void ReleasePlacement()
    {
        var rendered = _placementRendered;
        _placementRendered = null;

        rendered?.TrySetResult();
    }

    private bool IsValidIndex(int index) => index >= 0 && index < _allItems.Count;

    // The page is where the first visible item falls, except at the end of a non-infinite carousel: its
    // last page is aligned to the last item when the items do not divide evenly into pages, so standing
    // on the last item is what standing on the last page means there.
    private int CalculateCurrentPage(int[] indices, int visible)
    {
        if (visible < 1 || indices.Length == 0) return 0;

        if (InfiniteScrolling is false && _pagesCount > 0 && indices[^1] == _allItems.Count - 1)
        {
            return _pagesCount - 1;
        }

        var scroll = Math.Max(1, _internalScrollItemsCount);

        return Math.Clamp((int)Math.Floor((decimal)indices[0] / scroll), 0, Math.Max(0, _pagesCount - 1));
    }

    private async Task ApplyNewIndices(int[] newIndices)
    {
        var visible = _internalVisibleItemsCount;
        var previousPage = _currentPage;

        _currentIndices = newIndices;
        _currentPage = CalculateCurrentPage(newIndices, visible);

        UpdateItemsCurrentState();
        SetNavigationButtonsVisibility();

        // The interval is measured from the end of a move, so a slide that was navigated by hand is not
        // whisked away by the auto scrolling a moment later.
        RestartAutoPlayTimer();

        StateHasChanged();

        if (previousPage != _currentPage)
        {
            await SyncSelectedPage();

            await OnChange.InvokeAsync(_currentPage);
        }
    }

    private async Task GotoPage(int index)
    {
        if (Disabled) return;
        if (_pagesCount < 1) return;
        if (_currentIndices.Length == 0) return;

        if (index < 0)
        {
            index = InfiniteScrolling ? _pagesCount - 1 : 0;
        }
        else if (index >= _pagesCount)
        {
            index = InfiniteScrolling ? 0 : _pagesCount - 1;
        }

        var visible = _internalVisibleItemsCount;
        var scroll = _internalScrollItemsCount;
        var itemsCount = _allItems.Count;

        if (itemsCount == 0) return;

        var first = _currentIndices[0];
        var target = index * scroll;

        if (InfiniteScrolling)
        {
            target %= itemsCount;
        }
        else
        {
            // The last page of a carousel whose items do not divide evenly into pages is aligned to its
            // last item, so navigating to it never leaves a blank space after the item.
            target = Math.Min(target, Math.Max(0, itemsCount - visible));
        }

        if (target == first) return;

        bool isNext;
        int distance;

        if (InfiniteScrolling)
        {
            // Either way around the loop reaches the page, so the carousel takes the shorter one.
            var forward = ((target - first) % itemsCount + itemsCount) % itemsCount;

            isNext = forward <= itemsCount - forward;
            distance = isNext ? forward : itemsCount - forward;
        }
        else
        {
            isNext = target > first;
            distance = Math.Abs(target - first);
        }

        // A page next to the current one shares slides with it, so only the slides that are actually new
        // are brought in and the shared ones stay where they are instead of being thrown out and
        // animated back in. A page further away than the carousel is wide replaces it outright.
        var count = Math.Min(distance, visible);

        // The indices past the end wrap around to the start of an infinite carousel, so a page that is
        // only partially filled by the items borrows the missing slides from the other end instead of
        // being rendered with a blank space.
        _othersIndices = Enumerable.Range(0, count).Select(i =>
        {
            var idx = isNext ? (target + visible - count + i) : (target + i);
            if (InfiniteScrolling) idx = (idx % itemsCount + itemsCount) % itemsCount;
            return idx;
        }).Where(IsValidIndex).ToArray();

        await Go(isNext, count);
    }

    [JSInvokable("OnNavigationKey")]
    public async Task _OnNavigationKey(string key, string? origin, string? originId)
    {
        if (IsDisposing) return;

        try
        {
            await HandleNavigationKey(key, origin, originId);
        }
        catch (JSDisconnectedException) { } // the circuit went away while the slides were being moved
        catch (Exception ex)
        {
            // The key arrives from the browser rather than through an event handler of the renderer, so an
            // exception (an OnChange callback that threw, for example) is handed back to the renderer
            // instead of vanishing into the browser console, where an event handler's would have gone.
            await DispatchExceptionAsync(ex);
        }
    }

    // The browser only hands over a plain (unmodified) key of the axis the carousel navigates on, and only
    // when no control inside a slide consumes it (registerNavigationKeys), so what is left here is the move.
    private async Task HandleNavigationKey(string key, string? origin, string? originId)
    {
        if (NoKeyboard) return;
        if (Disabled) return;

        var isNavigationKey = key is "Home" or "End" || (Vertical ? key is "ArrowUp" or "ArrowDown"
                                                                  : key is "ArrowLeft" or "ArrowRight");

        if (isNavigationKey is false) return;

        switch (key)
        {
            case "ArrowRight" when Vertical is false:
            case "ArrowDown" when Vertical:
                await HandleGoRightOrDown();
                break;

            case "ArrowLeft" when Vertical is false:
            case "ArrowUp" when Vertical:
                await HandleGoLeftOrUp();
                break;

            case "Home":
                await HandleGotoPage(0);
                break;

            case "End":
                await HandleGotoPage(_pagesCount - 1);
                break;
        }

        KeepFocusAfterKeyboardMove(origin, originId);

        // The key did not come through an event handler, so nothing renders after it on its own, and the
        // focus handed over above lands in the render that follows.
        if (_pendingFocus.HasValue) StateHasChanged();
    }

    // The dots are one stop of the tab sequence (only the current one is tabbable), so a key that moves the
    // carousel while a dot is focused takes the focus along to the dot of the new page. A next/prev button
    // that hid itself at an end hands its focus over the same way a click on it does. A control inside a
    // slide that was just moved out of the view turns inert, which drops its focus, so the carousel itself
    // takes it over instead of the focus falling back to the start of the page.
    private void KeepFocusAfterKeyboardMove(string? origin, string? originId)
    {
        switch (origin)
        {
            case KeyOriginSlide:
                var item = originId.HasValue() ? _allItems.Find(i => i._Id == originId) : null;

                if (item is { InternalIsCurrent: false })
                {
                    _pendingFocus = RootElement;
                }
                break;

            // The dots are only rendered while there is more than one page to show (see the markup), so a
            // reference left behind by a dot that has since gone is never handed the focus.
            case KeyOriginDot when HideDots is false && _pagesCount > 1 && _dotRefs.TryGetValue(_currentPage, out var dot):
                _pendingFocus = dot;
                break;

            case KeyOriginNext:
                KeepFocusOnControls(_nextButtonStyle, _prevButtonStyle, _prevButtonRef);
                break;

            case KeyOriginPrev:
                KeepFocusOnControls(_prevButtonStyle, _nextButtonStyle, _nextButtonRef);
                break;
        }
    }

    // A dot is only taken out of the tab sequence when the arrow keys can reach it, so a carousel without
    // keyboard navigation keeps every one of its dots tabbable.
    private string? GetDotTabIndex(int index)
    {
        if (NoKeyboard) return null;

        return _currentPage == index ? "0" : "-1";
    }

    // The events below are listened to only while their handler can do something, so a pointer or a wheel passing over
    // a carousel sends nothing to .NET for it: the wheel only with Wheel on, a move only while the slides are pressed
    // (HandlePointerDown and EndDrag render, which binds and unbinds it), and the hover only where it pauses the
    // rotation. Unbound, an attribute is left out altogether (a default EventCallback), where a null handler would
    // still be dispatched. The release, the leave and the cancel of the pointer stay bound: a drag must always end.
    private EventCallback<WheelEventArgs> WheelCallback
        => Wheel && Disabled is false
            ? (_wheelCallback.HasDelegate ? _wheelCallback : _wheelCallback = EventCallback.Factory.Create<WheelEventArgs>(this, HandleWheel))
            : default;

    private EventCallback<PointerEventArgs> PointerMoveCallback
        => _isPointerDown
            ? (_pointerMoveCallback.HasDelegate ? _pointerMoveCallback : _pointerMoveCallback = EventCallback.Factory.Create<PointerEventArgs>(this, HandlePointerMove))
            : default;

    private bool ListensToHover => AutoPlay && PauseOnHover;

    private EventCallback<MouseEventArgs> MouseEnterCallback
        => ListensToHover
            ? (_mouseEnterCallback.HasDelegate ? _mouseEnterCallback : _mouseEnterCallback = EventCallback.Factory.Create<MouseEventArgs>(this, HandleMouseEnter))
            : default;

    private EventCallback<MouseEventArgs> MouseLeaveCallback
        => ListensToHover
            ? (_mouseLeaveCallback.HasDelegate ? _mouseLeaveCallback : _mouseLeaveCallback = EventCallback.Factory.Create<MouseEventArgs>(this, HandleMouseLeave))
            : default;

    private async Task HandleWheel(WheelEventArgs e)
    {
        // A wheel that moves nothing changes nothing the carousel renders.
        if (Wheel is false || Disabled)
        {
            SkipEventRender();
            return;
        }

        var mainAxis = Math.Abs(e.DeltaY) >= Math.Abs(e.DeltaX);

        // A horizontal scroll over a vertical carousel is a motion across it, not along it, so it is
        // left alone the same way a drag across the carousel is.
        if (mainAxis is false && Vertical)
        {
            SkipEventRender();
            return;
        }

        var delta = mainAxis ? e.DeltaY : e.DeltaX;

        if (delta == 0)
        {
            SkipEventRender();
            return;
        }

        // A single flick of a trackpad fires a long tail of events, which would run through the whole
        // carousel at once without a quiet period between the moves.
        var now = DateTime.UtcNow;

        if ((now - _lastWheel).TotalMilliseconds < Math.Max(200, AnimationDuration * 1000))
        {
            SkipEventRender();
            return;
        }

        _lastWheel = now;

        if (mainAxis)
        {
            // A wheel is not a grab of the slides, so its main axis is read the way a wheel always is:
            // rolling it forward (away from the reader) moves the carousel forwards through the content,
            // whichever way its slides are laid out.
            await (delta > 0 ? HandleNext() : HandlePrev());
        }
        else
        {
            // A horizontal scroll is a physical motion along the slides, so it maps to the visual
            // direction of the carousel (which is what flips it for right-to-left).
            await (delta > 0 ? HandleGoRightOrDown() : HandleGoLeftOrUp());
        }
    }

    private async Task HandlePointerMove(PointerEventArgs e)
    {
        if (_isPointerDown is false)
        {
            SkipEventRender();
            return;
        }

        // A move with no button held is a pointer whose release the carousel never heard (it was let go outside the
        // window, say), so the drag it started is over.
        if (e.Buttons == 0)
        {
            EndDrag();
            return;
        }

        // A move short of the threshold changes nothing the carousel renders.
        if (await DragToAsync(e.ClientX, e.ClientY) is false)
        {
            SkipEventRender();
        }
    }

    // Decides a press of the slides from where the pointer is now: past the threshold along the carousel it flips a slide,
    // further across it than along it it is a scroll of the page; either way the drag is over (true). Short of the
    // threshold nothing is decided yet (false), and nothing is awaited.
    private async Task<bool> DragToAsync(double clientX, double clientY)
    {
        var deltaX = clientX - _pointerX;
        var deltaY = clientY - _pointerY;

        var along = Vertical ? deltaY : deltaX;
        var across = Vertical ? deltaX : deltaY;

        if (Math.Abs(along) <= Math.Max(1, DragThreshold)) return false;

        // A drag that travels further across the carousel than along it is a scroll of the page that
        // happens to pass over the carousel, and flipping a slide under it would be a surprise.
        if (Math.Abs(across) > Math.Abs(along))
        {
            EndDrag();
            return true;
        }

        EndDrag();

        // The slides are grabbed, so pulling them to the left (or up) brings in the ones to their right (or below).
        if (along < 0)
        {
            await HandleGoRightOrDown();
        }
        else
        {
            await HandleGoLeftOrUp();
        }

        return true;
    }

    private void HandlePointerDown(PointerEventArgs e)
    {
        if (NoDrag) return;
        if (Disabled) return;

        _isPointerDown = true;
        _pointerX = e.ClientX;
        _pointerY = e.ClientY;
    }

    // The release, or the pointer leaving the slides, ends a press. Its moves are listened to only once the render of the
    // press has reached the browser (PointerMoveCallback), which on the server is a round trip later, so a flick quicker
    // than that brings no move at all: the release decides it then, from where it happened, as a move there would have.
    private async Task HandlePointerUp(PointerEventArgs e)
    {
        // A release or a leave of a pointer that pressed nothing here (any pointer leaving the slides) changes nothing.
        if (_isPointerDown is false)
        {
            SkipEventRender();
            return;
        }

        if (await DragToAsync(e.ClientX, e.ClientY) is false)
        {
            EndDrag();
        }
    }

    // A pointer that is cancelled (the browser took the gesture over, or a native drag started) never
    // reports its release, so the drag is ended here as well instead of being left armed for the next
    // move of a pointer that is no longer pressed. Where it was cancelled says nothing about a drag.
    private async Task HandlePointerCancel()
    {
        if (_isPointerDown is false)
        {
            SkipEventRender();
            return;
        }

        EndDrag();
    }

    private void EndDrag()
    {
        _isPointerDown = false;
    }

    // The hover and the focus change no markup themselves: what they can change on screen is the playback state, which
    // UpdateAutoPlayTimer renders when it moves. So their handlers skip the render that would follow them.
    private void HandleMouseEnter()
    {
        SkipEventRender();

        if (PauseOnHover is false) return;

        _hovered = true;

        UpdateAutoPlayTimer();
    }

    private void HandleMouseLeave()
    {
        SkipEventRender();

        if (_hovered is false) return;

        _hovered = false;
        _hoverOverridden = false;

        UpdateAutoPlayTimer();
    }

    // Whether the focus is inside the carousel is tracked whatever PauseOnFocus says (ShouldAutoPlay is the
    // one to ask it), since a click on a next/prev button also needs to know whether it brought the focus in.
    private void HandleFocusIn()
    {
        SkipEventRender();

        _focused = true;

        UpdateAutoPlayTimer();
    }

    private void HandleFocusOut()
    {
        SkipEventRender();

        _focused = false;
        _focusOverridden = false;

        UpdateAutoPlayTimer();
    }

    private bool ShouldAutoPlay()
    {
        if (AutoPlay is false) return false;
        if (Disabled) return false;
        if (_isPaused || _stopped) return false;
        if (_pageHidden) return false;
        if (PauseOnHover && _hovered && _hoverOverridden is false) return false;
        if (PauseOnFocus && _focused && _focusOverridden is false) return false;

        // A carousel with a single page has nowhere to rotate to. The timer is re-evaluated from
        // ResetDimensionsAsync whenever the items (and with them the page count) change.
        return _pagesCount > 1;
    }

    private void UpdateAutoPlayTimer()
    {
        // The page visibility event can still reach a carousel that was disposed while the event was
        // being raised (the handlers are snapshotted before they are awaited), and re-creating the
        // timer here at that point would leak it, ticking, for the rest of the process.
        if (IsDisposing) return;

        // Before the first render there is nothing to rotate yet, and a timer started during
        // prerendering would tick on the server against a carousel that is not on screen.
        if (_afterFirstRender is false) return;

        if (ShouldAutoPlay() is false)
        {
            _autoPlayTimer?.Stop();
        }
        else
        {
            // The timer itself rejects an interval beyond int.MaxValue (and one that is not positive),
            // so anything unusable falls back to the default instead of throwing in the middle of a render.
            var interval = AutoPlayInterval > 0 ? Math.Min(AutoPlayInterval, int.MaxValue) : 2000;

            if (_autoPlayTimer is null)
            {
                _autoPlayTimer = new System.Timers.Timer(interval);
                _autoPlayTimer.Elapsed += AutoPlayTimerElapsed;
            }
            else if (_autoPlayTimer.Interval != interval)
            {
                _autoPlayTimer.Interval = interval;
            }

            _autoPlayTimer.Start();
        }

        // The playback state feeds the play/pause button and the aria-live attribute, so it is rendered
        // right away even when the change came from code (Pause/Resume) rather than from an event the
        // renderer already follows up on. Nothing else here shows, so a state that did not move (this
        // runs on every parameter set) is not worth a render.
        var state = (IsPlaying, IsPaused);

        if (_playbackState == state) return;

        _playbackState = state;

        StateHasChanged();
    }

    private void RestartAutoPlayTimer()
    {
        if (_autoPlayTimer is null || _autoPlayTimer.Enabled is false) return;

        _autoPlayTimer.Stop();
        _autoPlayTimer.Start();
    }

    private async void AutoPlayTimerElapsed(object? sender, System.Timers.ElapsedEventArgs e)
    {
        if (IsDisposed) return;

        try
        {
            await InvokeAsync(async () =>
            {
                if (IsDisposed || _navigating) return;
                if (ShouldAutoPlay() is false) return;

                var forward = AutoPlayReverse is false;

                if (forward ? CanGoNext : CanGoPrev)
                {
                    await (forward ? Next() : Prev());
                }
                else if (StopOnLastSlide)
                {
                    _stopped = true;

                    UpdateAutoPlayTimer();

                    StateHasChanged();
                }
                else
                {
                    // Rewinding keeps a carousel that was told to play going, instead of leaving it
                    // stalled on its last page for good.
                    await GotoPage(forward ? 0 : _pagesCount - 1);
                }
            });
        }
        catch (ObjectDisposedException) { } // the renderer went away between the tick and the dispatch
        catch (JSDisconnectedException) { } // the circuit went away while the slides were being moved
        catch (Exception ex)
        {
            // An exception that escapes an async void handler takes the whole process down, so anything
            // else (an OnChange callback that threw, for example) is handed back to the renderer, where
            // it is treated like an exception of any ordinary event handler.
            try
            {
                await DispatchExceptionAsync(ex);
            }
            catch { } // the renderer itself went away; there is nothing left to report the exception to
        }
    }

    // The answer to an init the utility retried on its own comes from a timer rather than from the browser, so the
    // change is brought onto the renderer's dispatcher before it touches the timer or asks for a render.
    private Task PageVisibilityChange(bool hidden)
    {
        return InvokeAsync(() =>
        {
            _pageHidden = hidden;

            UpdateAutoPlayTimer();
        });
    }



    protected override async ValueTask DisposeAsync(bool disposing)
    {
        if (IsDisposed || disposing is false) return;

        _pageVisibility.OnChange -= PageVisibilityChange;

        // No render comes any more to end the wait of a move.
        ReleasePlacement();

        if (_autoPlayTimer is not null)
        {
            _autoPlayTimer.Elapsed -= AutoPlayTimerElapsed;
            _autoPlayTimer.Dispose();
            _autoPlayTimer = null;
        }

        if (_dotnetObj is not null)
        {
            try
            {
                // The script releases the reference along with the observer.
                await _js.BitObserversUnregisterResize(UniqueId, _carouselContainer, _dotnetObj);
            }
            catch (JSDisconnectedException) { } // we can ignore this exception here
            catch (OperationCanceledException) { } // the call was cancelled as the circuit went away, or was not answered in time
            catch (JSException) { } // the call never reached the script, which is what the release below is for

            // Released here too, for an unregistering that never reached the script; releasing it twice is harmless.
            _dotnetObj.Dispose();
        }

        await base.DisposeAsync(disposing);
    }
}
