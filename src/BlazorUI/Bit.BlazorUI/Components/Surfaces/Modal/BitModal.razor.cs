
namespace Bit.BlazorUI;

/// <summary>
/// Modals are temporary pop-ups that take focus from the page or app and require people to interact with them.
/// </summary>
/// <remarks>
/// The dialog behaviors every modal owes its user are handled here: the focus moves into the Modal when it opens,
/// Tab keeps cycling inside it while it is open, Escape dismisses it, and the focus goes back to whatever opened it
/// once it closes. Each of those can be turned off on its own.
/// <br/>
/// The Modal is a surface first: what goes in it is the content of the consumer. It also offers a header / body /
/// footer chrome of its own - a title, a close button, a footer for the actions - which is rendered only for the
/// Modals that ask for it, so a Modal given nothing but its content still renders nothing but that content.
/// </remarks>
public partial class BitModal : BitComponentBase
{
    private BitBackButtonWatch? _backButtonWatch;
    private bool _internalIsOpen;
    // How many times the Modal has been rendered open after being closed, and the one of them that was handled. On a
    // circuit a Modal closed and opened again within one round trip is open at both of the renders that are reported, and
    // comparing IsOpen alone would miss that it was closed in between.
    private int _openings;
    private int _handledOpening;
    private bool _renderedOpen;
    private bool _focusTrapped;
    private bool _focusStored;
    // Which opening or closing is the current one, so that a run still waiting on the browser can tell it
    // has been overtaken by the next.
    private int _lifecycle;
    private bool _scrollLocked;
    // The selector the current hold was taken with, so that a selector changed while the Modal is open is
    // noticed: the hold is registered against the element the selector resolved to, not against the selector.
    private string? _lockedScrollerSelector;
    // The element the current hold was taken on, for the same reason and for the holds taken on an element
    // rather than on a selector - the scroller of an application shell, first of all.
    private ElementReference? _lockedScrollerElement;
    // Whether the gestures that land on the Modal are being handed to the scroller behind it, and what they
    // are being handed to - recorded for the same reason the hold above records what it took: a Modal aimed
    // somewhere else while it is open has to take the registration back and make it again.
    private bool _scrollForwarded;
    private string? _forwardedScrollerSelector;
    private ElementReference? _forwardedScrollerElement;
    private bool _hasBeenOpened;
    private bool _contentFocused;
    private string _ContainerId => field ??= $"BitModal-{UniqueId}-container";
    private string _TitleId => field ??= $"BitModal-{UniqueId}-title";

    // The room the scroller gave back when its overflow was toggled off, which an absolutely positioned Modal
    // is pushed down by so that it stays where the eye left it rather than jumping to the top of the scroller.
    private float _offsetTop;
    // Whether the overflow of a scroller was actually toggled during the open sequence, so the close sequence
    // toggles it back if and only if it was toggled, regardless of later changes to AutoToggleScroll.
    private bool _scrollToggledOnOpen;
    // Snapshots the drag element selector the drag handlers were registered with, so teardown unregisters the
    // exact same selector even if DragElementSelector changed since the Modal was opened.
    private string? _dragElementSelectorOnSetup;
    private bool _dragSetup;
    private bool _escapeWatched;
    // The id the Escape handling was set up under: the root is found by it, and it is torn down under the same id
    // even where the Id changed while it was up.
    private string? _escapeId;
    // What the script answered for the Escape Blazor is about to hand the key handler (see _OnEscapeVerdict).
    private readonly BitEscapeVerdict _escapeVerdict = new();
    private DotNetObjectReference<BitModal>? _dotnetObj;

    // Which of the two interchangeable "refused" animations the content is carrying, 0 for none. Two
    // classes carrying the same movement under different names are alternated rather than one being added
    // and taken away again: an animation only restarts when the animation-name it resolves to changes, and
    // taking the class off would resolve back to the entry animation and replay that instead.
    private int _bounce;

    // Whether the close sequence found the Modal on the screen and is waiting for its exit animation to play
    // before taking it out of the page (see IsLeaving for the render that comes before the close sequence).
    private bool _leaving;
    // Whether the container of a Modal shown through the service has been told the Modal is out of the way,
    // which is what the container waits for to take it out of the page.
    private bool _leftReported;
    // Whether the closing under way is the user dismissing the Modal, as opposed to the application closing it.
    private bool _dismissing;
    // Whether the close guard (CanClose) has been asked and has not answered yet.
    private bool _guardPending;

    // Stable EventCallback wrappers created once (in OnInitialized) instead of on every
    // BuildParameters call. These are only invoked internally (not passed to a child), so
    // re-creating them per render did not defeat change detection, but it did allocate two
    // closures each OnParametersSet. Their bodies read the current property / cascaded
    // parameter values at invoke time, so they remain correct while avoiding the allocations.
    private EventCallback<MouseEventArgs> _onDismiss;
    private EventCallback<MouseEventArgs> _onOverlayClick;
    private EventCallback<KeyboardEventArgs> _onEscapeKeyDown;
    private EventCallback _onOpen;

    // Memoizes the merged HtmlAttributes dictionary so BuildParameters doesn't re-run the
    // Concat/GroupBy/ToDictionary allocation on every OnParametersSet when neither the own nor the
    // cascaded HtmlAttributes content changed. The last-seen sources are stored as content snapshots
    // (copies) rather than references so that in-place mutations of the live dictionaries are detected.
    private Dictionary<string, object>? _mergedHtmlAttributes;
    private Dictionary<string, object>? _lastOwnHtmlAttributes;
    private Dictionary<string, object>? _lastCascadedHtmlAttributes;

    // Snapshots of the scalar values the class/style builders consume. The Classes/Styles inputs are
    // mutable: their members can change without the instance reference changing (e.g. via
    // BitModalService.Refresh), so we compare against these value snapshots rather than references.
    private string? _lastClassesRoot;
    private string? _lastParamsClassesRoot;
    private string? _lastStylesRoot;
    private string? _lastParamsStylesRoot;



    [Inject] private IJSRuntime _js { get; set; } = default!;

    [Inject] private IServiceProvider _services { get; set; } = default!;



    /// <summary>
    /// Gets or sets the cascading parameters for the Modal component.
    /// </summary>
    /// <remarks>
    /// This property receives its value from an ancestor component via Blazor's cascading parameter mechanism.
    /// <br />
    /// The intended use is to allow shared configuration or settings to be applied to multiple Modal components through
    /// the <see cref="BitParams"/> component. The values are defaults: a parameter the Modal is given itself wins, and
    /// so does one the <see cref="BitModalService"/> gives a Modal it shows.
    /// </remarks>
    [CascadingParameter(Name = BitModalParams.ParamName)]
    public BitModalParams? CascadingParameters { get; set; }



    /// <summary>
    /// When true, the Modal is positioned absolute instead of fixed, so that it covers the element it was
    /// declared inside of rather than the screen.
    /// </summary>
    /// <remarks>
    /// The element it is declared inside of has to establish a containing block of its own
    /// (<c>position: relative</c>) for this to place the Modal over it rather than over the page.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public bool AbsolutePosition { get; set; }

    /// <summary>
    /// Determines the ARIA role of the Modal (alertdialog/dialog).
    /// </summary>
    /// <remarks>
    /// A <see cref="Blocking"/> Modal that is not <see cref="Modeless"/> announces itself as an
    /// <c>alertdialog</c> when this is not set, since a surface that refuses to be dismissed by a click
    /// outside of it is one that is waiting to be answered.
    /// </remarks>
    [Parameter] public bool? Alert { get; set; }

    /// <summary>
    /// Whether the Modal should be announced as modal to assistive technologies.
    /// </summary>
    /// <remarks>
    /// This is also what decides whether the Modal behaves as a modal dialog: a Modal announced as one keeps
    /// the keyboard inside itself while it is open, and one that is not (a modeless Modal) leaves the page
    /// behind it reachable with the keyboard the way it is reachable with the pointer.
    /// </remarks>
    [Parameter] public bool AriaModal { get; set; } = true;

    /// <summary>
    /// Enables the auto scrollbar toggle behavior of the Modal, which takes the overflow off the scroller
    /// while the Modal is open and hands it back once it closes.
    /// </summary>
    /// <remarks>
    /// This is the Modal holding the scroller itself, so the hold it would otherwise take on the page through
    /// <see cref="NoScrollLock"/> is stood down for it - the two would else both be holding the same page.
    /// The scroller is named by <see cref="ScrollerElement"/> or <see cref="ScrollerSelector"/>; when neither
    /// is set it is the scroller of the application shell the Modal is inside of, and the page when it is
    /// inside none.
    /// </remarks>
    [Parameter] public bool AutoToggleScroll { get; set; }

    /// <summary>
    /// When enabled, prevents the Modal from being light dismissed by clicking outside the Modal (on the overlay).
    /// </summary>
    /// <remarks>
    /// Only the overlay click is blocked. Escape still dismisses the Modal unless <see cref="NoDismissOnEscape"/>
    /// is also set, so that a Modal which blocks the pointer can still choose whether it blocks the keyboard.
    /// </remarks>
    [Parameter] public bool Blocking { get; set; }

    /// <summary>
    /// The content of the body section of the Modal, the alias of <see cref="ChildContent"/>.
    /// </summary>
    /// <remarks>
    /// Takes precedence over <see cref="ChildContent"/>, which is what a Modal that also declares a
    /// <see cref="Header"/> or a <see cref="Footer"/> uses to keep the three of them side by side.
    /// </remarks>
    [Parameter] public RenderFragment? Body { get; set; }

    /// <summary>
    /// Asked whether the Modal may close whenever the user dismisses it - by the close button, a click on the
    /// overlay or the Escape key. Answering <c>false</c> keeps the Modal open.
    /// </summary>
    /// <remarks>
    /// This is the guard for the Modals that have something to lose by closing - a half-filled form, an upload still
    /// running. It is put to the dismissal before the Modal is taken off the screen, so a refusal keeps the content
    /// exactly as it was, and it is answered with the same short pulse a <see cref="Blocking"/> Modal answers a
    /// click on its overlay with. <see cref="Close"/> and a change of <see cref="IsOpen"/> made by the consumer are
    /// the application closing the Modal on its own terms, and are not asked.
    /// </remarks>
    [Parameter] public Func<Task<bool>>? CanClose { get; set; }

    /// <summary>
    /// The content of the Modal, it can be any custom tag or text.
    /// </summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>
    /// Custom CSS classes for different parts of the BitModal component.
    /// </summary>
    [Parameter] public BitModalClassStyles? Classes { get; set; }

    /// <summary>
    /// The title (and aria-label) of the close button for accessibility and localization.
    /// Defaults to "Close" when not set.
    /// </summary>
    [Parameter] public string? CloseButtonTitle { get; set; }

    /// <summary>
    /// Gets or sets the icon to display in the close button using custom CSS classes for external icon libraries.
    /// Takes precedence over <see cref="CloseIconName"/> when both are set.
    /// </summary>
    /// <remarks>
    /// Use this property to render icons from external libraries like FontAwesome, Material Icons, or Bootstrap Icons.
    /// For built-in Fluent UI icons, use <see cref="CloseIconName"/> instead.
    /// </remarks>
    [Parameter] public BitIconInfo? CloseIcon { get; set; }

    /// <summary>
    /// Gets or sets the name of the icon to display in the close button from the built-in Fluent UI icons.
    /// </summary>
    /// <remarks>
    /// The icon name should be from the Fluent UI icon set (e.g., <c>BitIconName.Cancel</c>).
    /// <br />
    /// For external icon libraries, use <see cref="CloseIcon"/> instead.
    /// </remarks>
    [Parameter] public string? CloseIconName { get; set; }

    /// <summary>
    /// Closes the Modal instead of leaving the page when the user goes back - with the Back button of the browser, or the
    /// back button or gesture of a phone.
    /// </summary>
    /// <remarks>
    /// While it is open the Modal has an entry of its own in the browser's history, at the same url, which is what going
    /// back takes; closed any other way, it takes the entry out again. Where several are open, going back closes the
    /// last one opened. A surface opened over the Modal that holds the page without closing on Back itself (a message box,
    /// a Dialog without its CloseOnBack) keeps the press from closing the Modal under it: going back does nothing until it is
    /// closed, so set CloseOnBack on that one too. A menu, a dropdown or another popup opened from inside the Modal closes
    /// first, and the Modal with the next press.
    /// <br />
    /// Going back is a dismissal by the user like the Escape key: <see cref="CanClose"/> is asked first, and while it
    /// answers false the Modal and the page both stay. <see cref="Blocking"/> and <see cref="NoDismissOnEscape"/> are
    /// about the overlay and the key, and do not turn it off.
    /// <br />
    /// A browser may skip an entry added before the user has touched the page, so a Modal opened as the page loads
    /// can still be left together with it.
    /// <br />
    /// In an app without an interactive Router (interactivity per page or component), bit.blazorui.js has to be loaded before
    /// Blazor's own script: Blazor's enhanced navigation otherwise fetches the page again each time the
    /// Modal closes. Lazily loaded scripts always come after it.
    /// </remarks>
    [Parameter] public bool CloseOnBack { get; set; }

    /// <summary>
    /// The initial opening state of the Modal in the uncontrolled mode, which is when the
    /// <see cref="IsOpen"/> parameter is not set.
    /// </summary>
    [Parameter] public bool? DefaultIsOpen { get; set; }

    private BitModalParameters _modalParameters = new();
    [CascadingParameter]
    private BitModalParameters? ModalParameters
    {
        // Tolerate a null cascading value (e.g. ModalParameters="null"): fall back to a fresh
        // instance so downstream consumers never NRE.
        get => _modalParameters;
        set => _modalParameters = value ?? new();
    }

    // The scroller of the application shell the Modal was declared inside of, cascaded by BitAppShell under
    // this well-known name. A shell scrolls a region of its own rather than the page, so the body of such an
    // app never scrolls and a hold taken on it would hold nothing: this is the element to hold instead, for a
    // Modal that has not been pointed at a scroller of its own. The name is written out rather than taken
    // from BitAppShell.Container because the shell lives in Bit.BlazorUI.Extras, which this assembly cannot
    // reference - the string is the contract between the two.
    [CascadingParameter(Name = "BitAppShell.Container")]
    private ElementReference? AppShellContainer { get; set; }

    // Handed over by the container of a Modal shown through the service, which keeps the Modal in the page after
    // the service closed it until it reports the exit animation played. Null for a Modal declared in markup.
    [CascadingParameter(Name = BitModalExit.CascadingName)]
    private BitModalExit? Exit { get; set; }

    // The effective parameters: this component's own parameters merged with the cascaded
    // BitModalParameters (the latter supplied by the BitModalService). The component's own
    // parameters take precedence. Rebuilt in OnParametersSet whenever either source changes.
    private BitModalParameters _params = new();


    /// <summary>
    /// The CSS selector of the drag element, which is the content of the Modal by default.
    /// </summary>
    /// <remarks>
    /// Ignored by a Modal that is not <see cref="Draggable"/>. Naming a part of the content - a header bar -
    /// is what keeps the rest of the Modal usable while it is draggable: a drag started anywhere on the
    /// content is a drag the selection and the scrolling inside it never get.
    /// </remarks>
    [Parameter] public string? DragElementSelector { get; set; }

    /// <summary>
    /// Whether the Modal can be dragged around.
    /// </summary>
    [Parameter] public bool Draggable { get; set; }

    /// <summary>
    /// The template used to render the footer section of the Modal.
    /// </summary>
    [Parameter] public RenderFragment? Footer { get; set; }

    /// <summary>
    /// The text of the footer section of the Modal.
    /// </summary>
    [Parameter] public string? FooterText { get; set; }

    /// <summary>
    /// Makes the Modal height 100% of its parent container.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool FullHeight { get; set; }

    /// <summary>
    /// Makes the Modal width and height 100% of its parent container.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool FullSize { get; set; }

    /// <summary>
    /// Makes the Modal width 100% of its parent container.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool FullWidth { get; set; }

    /// <summary>
    /// The template used to render the header section of the Modal.
    /// </summary>
    /// <remarks>
    /// Takes precedence over <see cref="HeaderText"/> when both are set. Point <see cref="TitleAriaId"/> at
    /// the title inside it so that the Modal is announced by the name it shows.
    /// </remarks>
    [Parameter] public RenderFragment? Header { get; set; }

    /// <summary>
    /// The text of the header section of the Modal.
    /// </summary>
    [Parameter] public string? HeaderText { get; set; }

    /// <summary>
    /// The CSS height of the Modal, for the Modals whose height is not the one their content happens to have.
    /// </summary>
    /// <remarks>
    /// Any CSS length (<c>24rem</c>, <c>60vh</c>, <c>480px</c>). A Modal is as tall as what is inside it when
    /// this is not set, capped to the room the screen has - which is what a dialog usually wants. Set it where
    /// the height has to stand still whatever is inside it: a step of a flow whose panes are of different
    /// lengths, a surface with a scrolling list in it.
    /// <br/>
    /// It is written as an inline style on the content box, so it takes precedence over
    /// <see cref="FullHeight"/> and over the height a stylesheet gives the Modal, and it is capped by
    /// <see cref="MaxHeight"/> - or, when that is not set either, by the height of the screen.
    /// </remarks>
    [Parameter] public string? Height { get; set; }

    /// <summary>
    /// Whether the Modal is displayed.
    /// </summary>
    [Parameter, TwoWayBound]
    [CallOnSet(nameof(OnSetIsOpen))]
    public bool IsOpen { get; set; }

    /// <summary>
    /// Keeps the Modal in the page while it is closed instead of taking it out and building it again the
    /// next time it opens.
    /// </summary>
    /// <remarks>
    /// A Modal is built when it opens and taken away when it closes, which is what keeps a page that declares
    /// many of them cheap - and what makes each of them start over: a half-filled form inside one is gone by
    /// the time it is opened again. Keeping it mounted hides it instead, so its content, and whatever state
    /// that content holds, is still there the next time it opens. A kept Modal is <c>inert</c> and hidden
    /// from assistive technologies while it is closed, and nothing of it is rendered until the first time it
    /// opens, so a Modal that is never opened still costs nothing.
    /// </remarks>
    [Parameter] public bool KeepMounted { get; set; }

    /// <summary>
    /// The CSS height the Modal is not to grow past, however long its content is.
    /// </summary>
    /// <remarks>
    /// Any CSS length (<c>32rem</c>, <c>80vh</c>, <c>640px</c>). The height of the screen is the cap when this
    /// is not set, which is what keeps a Modal longer than the screen reachable: it scrolls inside itself
    /// rather than running off both ends of a page whose own scrolling never brings it back. A smaller cap
    /// leaves the Modal short of the screen edge and starts its scrolling sooner.
    /// </remarks>
    [Parameter] public string? MaxHeight { get; set; }

    /// <summary>
    /// The CSS width the Modal is not to grow past, however wide its content is.
    /// </summary>
    /// <remarks>
    /// Any CSS length (<c>40rem</c>, <c>90vw</c>, <c>600px</c>). The width of the screen is the cap when this
    /// is not set, which leaves a Modal as wide as its content - and on a wide screen that can be a line of
    /// text too long to read comfortably. This is the parameter that gives a Modal the measure a dialog wants,
    /// and the one the <c>small</c> / <c>large</c> sizes of other dialog components amount to.
    /// </remarks>
    [Parameter] public string? MaxWidth { get; set; }

    /// <summary>
    /// Renders the overlay in full mode that gives it an opaque background.
    /// </summary>
    /// <remarks>
    /// The overlay catches the clicks meant for the page behind it either way; this is what makes it dim that
    /// page as well, for the Modals that are to be the only thing being read.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public bool ModeFull { get; set; }

    /// <summary>
    /// Whether the Modal should be modeless (e.g. not dismiss when focusing/clicking outside of the Modal).
    /// If true: <see cref="Blocking"/> is ignored, and there will be no overlay.
    /// </summary>
    /// <remarks>
    /// A modeless Modal leaves the page behind it usable, so it neither reports itself modal (see
    /// <see cref="AriaModal"/>), nor holds the keyboard, nor holds the page still.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public bool Modeless { get; set; }

    /// <summary>
    /// Prevents the Modal from moving the focus into itself when it opens, for the cases where the focus is
    /// placed by the consumer instead.
    /// </summary>
    /// <remarks>
    /// By default the focus moves to the first focusable element of the content, or to the content itself
    /// when it holds none, so the keyboard is where the Modal is. An element inside the content marked with
    /// the <c>data-autofocus</c> attribute (or the standard <c>autofocus</c> one) takes the focus instead of the
    /// first one, which is how a Modal whose first focusable element is not the one worth starting at (a close
    /// button ahead of the field the Modal was opened to fill in) names the one that is.
    /// <br/>
    /// Setting this leaves the focus wherever it was, which is only worth doing when the consumer places it
    /// itself: the focus trap and the Escape dismissal both work off the keys pressed inside the Modal, so
    /// neither of them applies for as long as the focus stays outside of it.
    /// </remarks>
    [Parameter] public bool NoAutoFocus { get; set; }

    /// <summary>
    /// Removes the default top border of the Modal.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool NoBorder { get; set; }

    /// <summary>
    /// Prevents the Modal from being dismissed by pressing the Escape key.
    /// </summary>
    [Parameter] public bool NoDismissOnEscape { get; set; }

    /// <summary>
    /// Prevents the Modal from keeping the keyboard focus inside itself while it is open.
    /// </summary>
    /// <remarks>
    /// A modal dialog holds the tab sequence: without the trap, Tab walks out of the Modal and into the page
    /// behind it, where the overlay swallows every click that could bring the focus back. The trap is only
    /// set up for a Modal that reports itself modal (see <see cref="AriaModal"/>) in the first place.
    /// </remarks>
    [Parameter] public bool NoFocusTrap { get; set; }

    /// <summary>
    /// Prevents the Modal from handing the focus back to the element that had it before the Modal opened.
    /// </summary>
    /// <remarks>
    /// The focus is only handed back when nothing else has taken it in the meantime, so a close handler that
    /// deliberately moves the focus somewhere keeps it there whether or not this is set.
    /// </remarks>
    [Parameter] public bool NoRestoreFocus { get; set; }

    /// <summary>
    /// Prevents the Modal from holding the page still while it is open.
    /// </summary>
    /// <remarks>
    /// A modal surface takes the page over, and a page that carries on scrolling behind it moves what the
    /// user is coming back to out from under them, so the page is held for as long as the Modal is open. The
    /// room the scrollbar took is added back as padding while it is held, so that taking the scrollbar away
    /// shifts nothing sideways, and the locks are counted: two Modals open at once both hold the page and it
    /// is only handed back once the last of them closes.
    /// <br/>
    /// A Modal that reports itself modeless (see <see cref="Modeless"/>) never holds the page in the first
    /// place, since it is meant to leave what is behind it usable, and a Modal that does its own scroll
    /// handling through <see cref="AutoToggleScroll"/> holds its scroller itself, so this hold is stood down
    /// for it whether or not this is set.
    /// <br/>
    /// The layer the Modal is drawn in is fixed to the viewport, so the wheel and the touch drag that
    /// land on it are chained to the document rather than to whatever region the app scrolls: they are
    /// handed to that region - the one <see cref="ScrollerElement"/> or <see cref="ScrollerSelector"/>
    /// names, or the scroller of the application shell the Modal is inside of - for as long as a Modal
    /// that leaves the page scrolling is open, so that the page moves under the gesture the way it would
    /// with no Modal over it. Anything inside the Modal that scrolls itself takes its own gestures first.
    /// </remarks>
    [Parameter] public bool NoScrollLock { get; set; }

    /// <summary>
    /// A callback function for when the Modal is dismissed.
    /// </summary>
    /// <remarks>
    /// Invoked whenever a Modal that was on the page closes - dismissed by the user or closed by the application
    /// (<see cref="Close"/>, <see cref="IsOpen"/>) - so it is the one place to react to a Modal going away. A dismissal
    /// that <see cref="CanClose"/> turns down is not a close, and does not invoke it.
    /// </remarks>
    [Parameter] public EventCallback<MouseEventArgs> OnDismiss { get; set; }

    /// <summary>
    /// A callback function for when the Escape key is pressed inside the Modal.
    /// </summary>
    /// <remarks>
    /// Invoked for every Escape, including the ones a Modal with <see cref="NoDismissOnEscape"/> refuses to
    /// be dismissed by, which makes it the counterpart of <see cref="OnOverlayClick"/> for the keyboard: the
    /// place to react to a dismissal that was turned down, or to close a Modal on terms of its own.
    /// <br/>
    /// That includes the Escapes a layer inside the Modal answered first - a dropdown opened from inside it closing
    /// its list, an input method cancelling what it was composing - which do not dismiss the Modal. It leaves out the
    /// ones pressed inside a surface nested in the Modal (another Modal, a dialog, a panel, an open callout's anchor),
    /// which are that surface's to report.
    /// </remarks>
    [Parameter] public EventCallback<KeyboardEventArgs> OnEscapeKeyDown { get; set; }

    /// <summary>
    /// A callback function for when the Modal is opened.
    /// </summary>
    /// <remarks>
    /// Invoked after the Modal has rendered and its focus handling has run, so the content is in the page
    /// and can be measured or scripted from here.
    /// </remarks>
    [Parameter] public EventCallback OnOpen { get; set; }

    /// <summary>
    /// A callback function for when somewhere on the overlay element of the Modal is clicked.
    /// </summary>
    /// <remarks>
    /// Invoked for every overlay click, including the ones a <see cref="Blocking"/> Modal refuses to be
    /// dismissed by, which is what makes it the place to react to a click that was turned down.
    /// </remarks>
    [Parameter] public EventCallback<MouseEventArgs> OnOverlayClick { get; set; }

    /// <summary>
    /// Position of the Modal on the screen.
    /// </summary>
    /// <remarks>
    /// The Modal sits in the middle of the screen when this is not set. The <c>Start</c> / <c>End</c> members
    /// are the direction-aware counterparts of the <c>Left</c> / <c>Right</c> ones.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public BitPosition? Position { get; set; }

    /// <summary>
    /// The element reference of the scroller the Modal toggles the overflow of while it is open.
    /// </summary>
    /// <remarks>
    /// Takes precedence over <see cref="ScrollerSelector"/> when both are set, and over the scroller a
    /// <c>BitAppShell</c> cascades. Read by both scroll holds: the one the Modal takes on the page by
    /// default and the overflow toggle of <see cref="AutoToggleScroll"/>.
    /// </remarks>
    [Parameter] public ElementReference? ScrollerElement { get; set; }

    /// <summary>
    /// The CSS selector of the element whose scrolling the Modal holds while it is open, for the layouts
    /// whose scroller is not the page itself.
    /// </summary>
    /// <remarks>
    /// A Modal inside a <c>BitAppShell</c> holds the shell's scroller without being told to, since the shell
    /// cascades it; the page (<c>body</c>) is what is held when there is no shell and this is not set, which
    /// is the scroller of an ordinary page. Any other layout that scrolls a region of its own - a fixed
    /// header over a scrolling main area - names that region here, since holding a page that never scrolls
    /// holds nothing. Ignored by a Modal that holds nothing in the first place (see <see cref="NoScrollLock"/>).
    /// </remarks>
    [Parameter] public string? ScrollerSelector { get; set; }

    /// <summary>
    /// Shows the close button of the Modal.
    /// </summary>
    [Parameter] public bool ShowCloseButton { get; set; }

    /// <summary>
    /// Custom CSS styles for different parts of the BitModal component.
    /// </summary>
    [Parameter] public BitModalClassStyles? Styles { get; set; }

    /// <summary>
    /// ARIA id for the subtitle of the Modal, if any.
    /// </summary>
    [Parameter] public string? SubtitleAriaId { get; set; }

    /// <summary>
    /// ARIA id for the title of the Modal, if any.
    /// </summary>
    [Parameter] public string? TitleAriaId { get; set; }

    /// <summary>
    /// The CSS width of the Modal, for the Modals whose width is not the one their content happens to have.
    /// </summary>
    /// <remarks>
    /// Any CSS length (<c>32rem</c>, <c>50vw</c>, <c>560px</c>). A Modal is as wide as what is inside it when
    /// this is not set, capped to the width of the screen. Set it where the width has to stand still whatever
    /// is inside it - the panes of a wizard, a dialog whose content is loaded after it opens - so that the
    /// Modal does not resize under the user as its content arrives.
    /// <br/>
    /// It is written as an inline style on the content box, so it takes precedence over <see cref="FullWidth"/>
    /// and over the width a stylesheet gives the Modal, and it is capped by <see cref="MaxWidth"/> - or, when
    /// that is not set either, by the width of the screen.
    /// </remarks>
    [Parameter] public string? Width { get; set; }



    /// <summary>
    /// Opens the Modal.
    /// </summary>
    public async Task Open()
    {
        if (await AssignIsOpen(true) is false) return;

        StateHasChanged();
    }

    /// <summary>
    /// Closes the Modal.
    /// </summary>
    public async Task Close()
    {
        if (await AssignIsOpen(false) is false) return;

        StateHasChanged();
    }

    /// <summary>
    /// Toggles the Modal between its open and closed states.
    /// </summary>
    public async Task Toggle()
    {
        if (await AssignIsOpen(IsOpen is false) is false) return;

        StateHasChanged();
    }



    protected override string RootElementClass => "bit-mdl";

    protected override void RegisterCssClasses() => ClassBuilder.Register(BuildCssClasses);

    private void BuildCssClasses(BitCssParts parts)
    {
        parts.Add(Classes?.Root);
        parts.Add(_params.Class);
        parts.Add(_params.Classes?.Root);

        parts.Add(IsFullHeight, "bit-mdl-fhe");
        parts.Add(IsFullWidth, "bit-mdl-fwi");
        parts.Add(_params.ModeFull ?? false, "bit-mdl-mfl");
        parts.Add((_params.NoBorder ?? false) is false, "bit-mdl-bdr");
        parts.Add(_params.AbsolutePosition ?? false, "bit-mdl-abs");
        parts.Add(_params.Position switch
        {
            BitPosition.TopLeft => "bit-mdl-tlf",
            BitPosition.TopCenter => "bit-mdl-tcr",
            BitPosition.TopRight => "bit-mdl-trg",
            BitPosition.TopStart => "bit-mdl-tst",
            BitPosition.TopEnd => "bit-mdl-ten",
            BitPosition.CenterLeft => "bit-mdl-clf",
            BitPosition.Center => "bit-mdl-ctr",
            BitPosition.CenterRight => "bit-mdl-crg",
            BitPosition.CenterStart => "bit-mdl-cst",
            BitPosition.CenterEnd => "bit-mdl-cen",
            BitPosition.BottomLeft => "bit-mdl-blf",
            BitPosition.BottomCenter => "bit-mdl-bcr",
            BitPosition.BottomRight => "bit-mdl-brg",
            BitPosition.BottomStart => "bit-mdl-bst",
            BitPosition.BottomEnd => "bit-mdl-ben",
            _ => string.Empty
        });
    }

    protected override void RegisterCssStyles() => StyleBuilder.Register(BuildCssStyle);

    private void BuildCssStyle(BitCssParts parts)
    {
        parts.Add(Styles?.Root);
        parts.Add(_params.Style);
        parts.Add(_params.Styles?.Root);

        if (_offsetTop > 0)
        {
            parts.Add(FormattableString.Invariant($"top:{_offsetTop}px"));
        }
    }

    protected override void OnInitialized()
    {
        // The uncontrolled starting state, which only applies while the consumer is not driving IsOpen
        // itself. It is read once here rather than every time the parameters are set, so that closing an
        // uncontrolled Modal is not undone by the next render.
        if (IsOpenHasBeenSet is false && DefaultIsOpen.HasValue)
        {
            IsOpen = DefaultIsOpen.Value;
        }

        // Create the event callbacks once. They read the current OnXxx properties and the
        // cascaded ModalParameters at invoke time, so they stay correct without being rebuilt
        // every render.
        _onDismiss = EventCallback.Factory.Create<MouseEventArgs>(this, async (MouseEventArgs e) =>
        {
            await OnDismiss.InvokeAsync(e);
            await ModalParameters!.OnDismiss.InvokeAsync(e);
        });
        _onOverlayClick = EventCallback.Factory.Create<MouseEventArgs>(this, async (MouseEventArgs e) =>
        {
            await OnOverlayClick.InvokeAsync(e);
            await ModalParameters!.OnOverlayClick.InvokeAsync(e);
        });
        _onEscapeKeyDown = EventCallback.Factory.Create<KeyboardEventArgs>(this, async (KeyboardEventArgs e) =>
        {
            // An event of the Modal's own, which being told about the key gives nothing to render (see HandleOnKeyDown).
            SkipEventRender();
            await OnEscapeKeyDown.InvokeAsync(e);
            await ModalParameters!.OnEscapeKeyDown.InvokeAsync(e);
            SkipEventRender();
        });
        _onOpen = EventCallback.Factory.Create(this, async () =>
        {
            await OnOpen.InvokeAsync();
            await ModalParameters!.OnOpen.InvokeAsync();
        });

        base.OnInitialized();
    }

    protected override void OnParametersSet()
    {
        ResetUnsetBaseParameters();

        CascadingParameters?.UpdateParameters(this);

        var previous = _params;

        _params = BuildParameters();

        ApplyEffectiveBaseParameters();

        // The [ResetClassBuilder] attribute only resets ClassBuilder when this component's own
        // parameters change. However, the registered class/style lambdas also read the (own and
        // cascaded) Classes/Styles values. Those are mutable inputs: mutating their members in place
        // (e.g. via BitModalService.Refresh) doesn't change the instance reference, so a reference
        // comparison can miss the change and leave the builders with stale cached values. Compare the
        // actual scalar values the builders consume against the previous snapshot so that any change
        // is detected, regardless of whether the instance reference changed.
        var classesRoot = Classes?.Root;
        var paramsClassesRoot = _params.Classes?.Root;
        if (previous.Disabled != _params.Disabled ||
            previous.Dir != _params.Dir ||
            previous.FullHeight != _params.FullHeight ||
            previous.FullWidth != _params.FullWidth ||
            previous.FullSize != _params.FullSize ||
            previous.ModeFull != _params.ModeFull ||
            previous.NoBorder != _params.NoBorder ||
            previous.AbsolutePosition != _params.AbsolutePosition ||
            previous.Position != _params.Position ||
            previous.Class != _params.Class ||
            _lastClassesRoot != classesRoot ||
            _lastParamsClassesRoot != paramsClassesRoot)
        {
            ClassBuilder.Reset();
        }
        _lastClassesRoot = classesRoot;
        _lastParamsClassesRoot = paramsClassesRoot;

        var stylesRoot = Styles?.Root;
        var paramsStylesRoot = _params.Styles?.Root;
        if (previous.Visibility != _params.Visibility ||
            previous.Style != _params.Style ||
            _lastStylesRoot != stylesRoot ||
            _lastParamsStylesRoot != paramsStylesRoot)
        {
            StyleBuilder.Reset();
        }
        _lastStylesRoot = stylesRoot;
        _lastParamsStylesRoot = paramsStylesRoot;

        base.OnParametersSet();
    }

    protected override async Task OnParametersSetAsync()
    {
        await base.OnParametersSetAsync();

        // The focus trap and the scroll lock are both registered against the open Modal, so turning either
        // of them on or off while the Modal is open has to reach the already registered one rather than wait
        // for the next time it opens.
        if (IsRendered is false || IsOpen is false || _internalIsOpen is false) return;

        if (ShouldTrapFocus)
        {
            await SetupFocusTrap();
        }
        else
        {
            await DisposeFocusTrap();
        }

        // Holding the page and taking the overflow off a scroller of its own are two ways of doing the one
        // job, and which of them a Modal is doing can change while it is open. Both are counted against the
        // same Modal, so the one it is no longer doing has to let go here, before the one it is doing now
        // is taken below - a hold asked for while the Modal already has one is no hold at all.
        if ((_params.AutoToggleScroll ?? false) is false)
        {
            await ToggleScroll(false);
        }

        // The hold is taken on the element the selector named at the time it was taken, so a selector that
        // changes while the Modal is open has to be let go of and taken again - the Modal would otherwise be
        // holding the element it was pointed at before while the page it is pointed at now carries on scrolling.
        if (_scrollLocked && (_lockedScrollerSelector != _params.ScrollerSelector ||
                              Nullable.Equals(_lockedScrollerElement, ScrollerElementTarget) is false))
        {
            await UnlockScroll();
        }

        if (ShouldLockScroll)
        {
            await LockScroll();
        }
        else
        {
            await UnlockScroll();
        }

        // As with the hold, the forwarding is registered against the scroller it was aimed at when it was
        // made, so a Modal aimed somewhere else while it is open takes it back and makes it again.
        if (_scrollForwarded && (_forwardedScrollerSelector != _params.ScrollerSelector ||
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

        // The drag handlers are registered against the element the selector named when they were made, so a
        // Modal made draggable - or pointed at another handle - while it is open has to have them taken back
        // and made again, exactly as the hold and the forwarding above do. Left out of here, Draggable and
        // DragElementSelector said nothing at all until the Modal was closed and opened again.
        if (_dragSetup && ((_params.Draggable ?? false) is false ||
                           _dragElementSelectorOnSetup != _dragElementSelector))
        {
            await RemoveDrag();
        }

        await SetupDrag();

        // The other half of the hand-over begun above: the way the Modal holds its scroller now is taken up
        // once the way it held it before has let go, so that a Modal switching between the two is never left
        // holding neither.
        if ((_params.AutoToggleScroll ?? false) && _scrollToggledOnOpen is false)
        {
            await ToggleScroll(true);

            if (_params.AbsolutePosition ?? false)
            {
                StyleBuilder.Reset();
                StateHasChanged();
            }
        }

        await FocusContent();
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);

        // Opened, but not in the page yet: the render that puts it there is still to come.
        if (IsOpen && _renderedOpen is false) return;

        WatchBackButton();

        var reopened = IsOpen && _internalIsOpen && _handledOpening != _openings;

        if (_internalIsOpen == IsOpen && reopened is false)
        {
            ReportLeft();
            return;
        }

        // Only a Modal that was on the screen has anything to animate away; the close sequence below takes it
        // out of the page once the animation has played.
        _leaving = IsOpen is false && IsShown && IsDisposed is false;

        _internalIsOpen = IsOpen;
        _handledOpening = _openings;

        // Each open and each close is a run of its own. Opening reaches the browser several times over, and
        // on a circuit every one of those waits: a close that lands while an open is still waiting would
        // otherwise tear down what the open has done so far and then let the open carry on and put all of it
        // back - the focus trap, the hold on the page, the drag handlers - on a Modal that is no longer on
        // the screen, where nothing takes them away again until it is opened and closed a second time.
        var generation = ++_lifecycle;

        if (reopened)
        {
            await HandleOnClosed();
            if (_lifecycle != generation) return;
        }

        if (IsOpen)
        {
            await HandleOnOpened(generation);
        }
        else
        {
            // The container of a Modal shown through the service hears the Modal out from here on: the round trips
            // of the close sequence come before the animation even starts, and a deadline of the container's own
            // would cut the animation short on a slow circuit.
            Exit?.Closing();

            await HandleOnClosed();

            await FinishLeaving(generation);
        }
    }



    // Called by the markup, so that what is counted is what was put in the page.
    private void RecordOpening()
    {
        if (_renderedOpen == IsOpen) return;

        _renderedOpen = IsOpen;

        if (IsOpen) _openings++;
    }

    // The opening the Modal is at, the one still to be rendered included. What was allowed for one opening closes no other.
    private int CurrentOpening => _renderedOpen ? _openings : _openings + 1;

    private async Task HandleOnOpened(int generation)
    {
        // Remembered from the first opening on, so that a kept-mounted Modal stays in the page from then on
        // while one that has never been opened is never rendered at all.
        _hasBeenOpened = true;

        // Whether a close has started since this opening did, in which case this one is over: the close has
        // already stood down everything the steps below would otherwise go on to register.
        bool Overtaken() => _lifecycle != generation;

        if (IsDisposed) return;

        // The steps are taken in one call (Utils.openSurface), where each was a round trip of its own: on a circuit the
        // Modal opened after five of them. Each is decided here as its helper decides it (WatchEscape, StoreFocus,
        // SetupFocusTrap, LockScroll, ForwardScroll, ToggleScroll, FocusContent) and recorded as taken before the call,
        // so a close that comes while it is on its way takes back exactly what it does. In the script they run in the
        // order they always did: the Escapes watched first - nothing stops a key at the Modal, so until the script
        // tells its handler which presses a surface nested in it answered (see _OnEscapeVerdict), the handler would
        // report theirs too - then the focus recorded while it is still on whatever opened the Modal, which it goes
        // back to once the Modal closes.
        var watchEscape = _escapeWatched is false;
        if (watchEscape)
        {
            _escapeWatched = true;
            _dotnetObj ??= DotNetObjectReference.Create(this);
            _escapeId = _Id;
        }

        var storeFocus = (_params.NoRestoreFocus ?? false) is false && _focusStored is false;
        if (storeFocus) _focusStored = true;

        var trapFocus = ShouldTrapFocus && _focusTrapped is false;
        if (trapFocus) _focusTrapped = true;

        var element = ScrollerElementTarget;
        object? scroller = element.HasValue ? element.Value : _params.ScrollerSelector;

        var lockScroll = ShouldLockScroll && _scrollLocked is false;
        if (lockScroll)
        {
            _scrollLocked = true;
            _lockedScrollerSelector = _params.ScrollerSelector;
            _lockedScrollerElement = element;
        }

        var forwardScroll = ShouldForwardScroll && _scrollForwarded is false;
        if (forwardScroll)
        {
            _scrollForwarded = true;
            _forwardedScrollerSelector = _params.ScrollerSelector;
            _forwardedScrollerElement = element;
        }

        // Reset before the scroll is toggled: a Modal that no longer toggles it would else be left with a stale
        // top-offset from a previous opening. The decision is snapshot at open time; the close reuses it instead of
        // re-reading AutoToggleScroll, which may have changed since. The Modal has always let the scroller shift by the
        // width of the scrollbar it takes away, so the room is not given back as padding.
        _offsetTop = 0;
        _scrollToggledOnOpen = _params.AutoToggleScroll ?? false;
        object? overflowScroller = element.HasValue ? element.Value : (_params.ScrollerSelector ?? "body");

        // An absolutely positioned Modal renders again for the top-offset before its content takes the focus, so its
        // focus is a call of its own after that render, as it was; any other takes it in the same call.
        var absolute = _params.AbsolutePosition ?? false;
        var focusContent = absolute is false && CanFocusContent();
        if (focusContent) _contentFocused = true;

        try
        {
            _offsetTop = await _js.BitUtilsOpenSurface(_ContainerId, watchEscape ? _escapeId : null, watchEscape ? _dotnetObj : null, false, storeFocus, null,
                                                       trapFocus ? _Id : null, lockScroll, scroller, forwardScroll ? _Id : null, scroller,
                                                       _scrollToggledOnOpen, overflowScroller, focusContent);
        }
        catch (JSDisconnectedException) { } // we can ignore this exception here
        if (Overtaken()) return;

        await SetupDrag();
        if (Overtaken()) return;

        // The top-offset only means anything to an absolutely positioned Modal, so only that one is asked to
        // render again for the style the toggled scroll may just have changed.
        if (absolute)
        {
            StyleBuilder.Reset();
            StateHasChanged();

            await FocusContent();
            if (Overtaken()) return;
        }

        await _params.OnOpen.InvokeAsync();
    }

    private async Task HandleOnClosed()
    {
        _contentFocused = false;

        // What the opening took is taken back in one call (Utils.closeSurface), each step decided as its helper decides
        // it (UnwatchEscape, DisposeFocusTrap, UnlockScroll, StopForwardScroll, ToggleScroll, RestoreFocus) and given up
        // whether or not the call goes through, so a Modal can never end up holding what it has already let go of.
        string? escapeId = null;
        if (_escapeWatched)
        {
            _escapeWatched = false;
            _escapeVerdict.Reset();
            escapeId = _escapeId ?? _Id;
        }

        var disposeTrap = _focusTrapped;
        _focusTrapped = false;

        var unlockScroll = _scrollLocked;
        _scrollLocked = false;
        _lockedScrollerSelector = null;
        _lockedScrollerElement = null;

        var stopForward = _scrollForwarded;
        _scrollForwarded = false;
        _forwardedScrollerSelector = null;
        _forwardedScrollerElement = null;

        // The hold the toggled scroll took is registered under the key, against the scroller it was taken on, so
        // releasing the key hands back that scroller even if ScrollerElement / ScrollerSelector changed since.
        var giveOverflowBack = _scrollToggledOnOpen;
        _scrollToggledOnOpen = false;

        // Only what was recorded is handed back, so a Modal that never took the focus over never places it either. The
        // Modal is closed by now, which drops the focus it was holding on the body: that is the state the restore is
        // for. A focus that has since moved somewhere else - a close handler that placed it deliberately - belongs to
        // whoever moved it, so it is left alone. A Modal playing its exit animation is still in the page, inert, and the
        // browser only moves the focus out of it at its next focus fixup, so a focus still inside it is lost as well.
        var restoreFocus = _focusStored && IsDisposed is false;
        _focusStored = false;

        if (escapeId is not null || disposeTrap || unlockScroll || stopForward || giveOverflowBack || restoreFocus)
        {
            try
            {
                await _js.BitUtilsCloseSurface(_ContainerId, escapeId, false, disposeTrap, unlockScroll, stopForward, giveOverflowBack, restoreFocus, _Id);
            }
            catch (JSDisconnectedException) { } // we can ignore this exception here
        }

        // The drag handlers put a dragged Modal back where it was laid out as they go, so a Modal still playing
        // its way out keeps them until it has (FinishLeaving) rather than jumping back to the middle mid-fade.
        if (_leaving is false)
        {
            await RemoveDrag();
        }
    }

    // Takes the Modal out of the page once its exit animation has played. Everything else a close does has
    // been done by now - the focus handed back, the page let go of - so the only thing waited for here is the
    // movement, and a Modal opened again in the meantime (a later run) is left alone.
    private async Task FinishLeaving(int generation)
    {
        if (_leaving && IsDisposed is false)
        {
            try
            {
                await _js.BitUtilsWaitForAnimations(_Id);
            }
            catch (JSDisconnectedException) { } // we can ignore this exception here

            if (_lifecycle != generation || IsOpen || IsDisposed) return;

            await RemoveDrag();

            if (_lifecycle != generation || IsOpen || IsDisposed) return;

            _leaving = false;

            StateHasChanged();

            return;
        }

        ReportLeft();
    }

    // Tells the container of a Modal shown through the service that the Modal is out of the way, which is what it
    // waits for before it takes the Modal out of the page: the service closed it already, and the container only
    // kept it for the exit animation to play. Told once per closing, and never while that animation is playing.
    private void ReportLeft()
    {
        if (IsOpen || IsLeaving || _leftReported) return;

        if (Exit is null) return;

        _leftReported = true;

        Exit.Left();
    }

    private async Task HandleOnOverlayClick(MouseEventArgs e)
    {
        if (_params.Disabled is true) return;

        await _params.OnOverlayClick.InvokeAsync(e);

        if (_params.Blocking ?? false)
        {
            Bounce();
            return;
        }

        await TryDismiss();
    }

    // Every Escape pressed inside the Modal is reported here, including the ones a layer inside it answered first.
    // The key is only seen while the focus is inside the Modal, which is where it is put when the Modal opens.
    // No key is stopped from bubbling on to the page's handlers around the Modal, so the Escape of a surface nested
    // inside it - a Modal opened from inside this one, a dialog, a panel, an open callout's anchor - reaches this
    // handler too; that one is the nested surface's to report, never this Modal's (see _OnEscapeVerdict).
    // Reporting is all it does - the script dismisses the Modal itself (see _OnEscape) - so the keys are only listened to
    // while somebody is told about them, and what is told changes nothing the Modal renders: every key typed in a form
    // of the content would otherwise re-render the Modal around it.
    private async Task HandleOnKeyDown(KeyboardEventArgs e)
    {
        SkipEventRender();

        if (e.Key is not "Escape") return;

        // Taken before anything is decided, and whether or not the Modal goes on to report it, so the answer that
        // was sent for this key is the one read and is gone before the next one's comes in.
        var nested = _escapeVerdict.Take();

        if (nested || _params.Disabled is true) return;

        await _params.OnEscapeKeyDown.InvokeAsync(e);

        SkipEventRender();
    }

    // Read off the two callbacks themselves: the one of _params is composed of both, so it always has a delegate.
    private bool ReportsEscape => OnEscapeKeyDown.HasDelegate || ModalParameters?.OnEscapeKeyDown.HasDelegate is true;

    // Sent by the script as an Escape goes down inside the Modal, ahead of the keydown Blazor then dispatches,
    // saying whether it was pressed inside a surface nested in it that has spoken for it first (see
    // Utils.watchEscape). Only those presses are answered, and the one after them, so one that never reaches the
    // handler is overwritten before the next one is read (BitEscapeVerdict).
    [JSInvokable("OnEscapeVerdict")]
    public void _OnEscapeVerdict(bool nested)
    {
        _escapeVerdict.Set(nested);
    }

    /// <summary>
    /// Escape dismisses the Modal from anywhere inside it, as the dialog pattern requires - called by the script
    /// only for the presses nothing inside the Modal had the better claim to (see Utils.watchEscape). One press
    /// closes one layer: an Escape a dropdown or a menu opened from inside the Modal closed its popup with, that an
    /// input method used to cancel what it was composing, or that a control answered by preventing its default, is
    /// not also a dismissal of the Modal the user is still working in.
    /// </summary>
    [JSInvokable("OnEscape")]
    public async Task _OnEscape()
    {
        if (IsDisposing || IsOpen is false || _params.Disabled is true) return;

        if (_params.NoDismissOnEscape ?? false)
        {
            Bounce();
        }
        else
        {
            await TryDismiss();
        }

        if (IsDisposing) return;

        await InvokeAsync(StateHasChanged);
    }

    // Never waited for: the steps of opening are the ones the user is looking at.
    private void WatchBackButton()
    {
        var wanted = IsOpen && IsShown && (_params.CloseOnBack ?? false) && IsDisposed is false;

        if (_backButtonWatch is null)
        {
            if (wanted is false) return;

            _backButtonWatch = new(_js, _services, _ContainerId, HandleOnBack, DispatchExceptionAsync);
        }

        _ = _backButtonWatch.SetAsync(wanted);
    }

    // Answers whether the Modal closed, null when it was already: while it has not, the page is not left either.
    private async Task<bool?> HandleOnBack()
    {
        if (IsDisposing || IsOpen is false) return null;

        if (_params.Disabled is true) return false;

        await TryDismiss();

        if (IsDisposing) return true;

        await InvokeAsync(StateHasChanged);

        return IsOpen is false;
    }

    private async Task HandleOnCloseClick(MouseEventArgs e)
    {
        if (_params.Disabled is true) return;

        await TryDismiss();
    }

    // A dismissal is put to the close guard before it is acted on rather than after it already has been.
    // Taking the Modal off the screen and putting it back once the guard turns it down builds the content
    // again from scratch - the half-filled form the guard is there to protect comes back empty - and reports
    // a dismissal to the consumer that never actually happened. The service is only ever told about a
    // dismissal that went through, and knows not to put the same guard to the user a second time.
    private async Task<bool> TryDismiss()
    {
        // A guard still making up its mind - the confirmation it put up is waiting on the user - is the answer
        // every dismissal made in the meantime is waiting on too: a second Escape or a click on the overlay would
        // otherwise put the same question to the user a second time, on top of the first.
        if (_guardPending) return false;

        var canClose = _params.CanClose;

        if (canClose is not null)
        {
            bool allowed;
            var opening = CurrentOpening;

            _guardPending = true;

            try
            {
                allowed = await canClose();
            }
            finally
            {
                _guardPending = false;
            }

            // Closed by the application and opened again while the guard was being asked: the answer was about the
            // opening that is over, and this one has a guard of its own to ask.
            if (IsOpen && CurrentOpening != opening) return false;

            if (allowed is false)
            {
                Bounce();
                return false;
            }

            // The Modal may have been closed by the application while the guard was being asked, in which case
            // there is nothing left to dismiss - and nothing to report as a dismissal.
            if (IsOpen is false) return false;
        }

        var wasOpen = IsOpen;
        bool assigned;

        _dismissing = true;

        try
        {
            assigned = await AssignIsOpen(false);
        }
        finally
        {
            _dismissing = false;
        }

        // Reported here rather than from OnSetIsOpen, which one closing can reach more than once (see there).
        if (assigned && wasOpen && IsOpen is false)
        {
            ReportDismiss();
        }

        return true;
    }

    // Answers a dismissal the Modal turns down with a movement rather than with nothing at all: a click on
    // the overlay of a blocking Modal, or an Escape it does not leave on, otherwise reads as a page that has
    // stopped responding rather than as a surface waiting to be answered. The movement collapses to nothing
    // under reduced motion, which the motion tokens take care of.
    private void Bounce()
    {
        _bounce = _bounce == 1 ? 2 : 1;
    }

    // A blocking Modal that is not modeless is a surface waiting to be answered rather than one that can be
    // walked away from, which is what the alertdialog role says - so that is what it reports when nothing
    // else was asked for.
    private string GetRole()
    {
        return (_params.Alert ?? ((_params.Blocking ?? false) && IsModeless is false)) ? "alertdialog" : "dialog";
    }

    // A dialog needs a name (WCAG 4.1.2), and a Modal whose chrome shows a text title already has one on the screen:
    // that title names it unless the consumer pointed TitleAriaId somewhere else or gave it an AriaLabel of its own,
    // which aria-labelledby would otherwise take precedence over. A Header template is never pointed at as a whole:
    // the name would then be everything the template holds - the search box beside the title, the text of its
    // buttons - rather than the title, so it names the Modal only through the TitleAriaId it points at its title.
    private string? GetAriaLabelledBy()
    {
        if (_params.TitleAriaId is not null) return _params.TitleAriaId;

        if (_params.AriaLabel.HasValue()) return null;

        return HasChrome && _params.Header is null && _params.HeaderText.HasValue() ? _TitleId : null;
    }

    // Null rather than an empty string when there is nothing to render, so a Modal that was given no
    // styles carries no style attribute at all instead of an empty one.
    private string? GetOverlayStyles()
    {
        return JoinStyles(Styles?.Overlay, _params.Styles?.Overlay);
    }

    private string GetOverlayClasses()
    {
        return JoinClasses("bit-mdl-ovl", Classes?.Overlay, _params.Classes?.Overlay);
    }

    // The four size parameters are written ahead of the styles the consumer gave the content, so that a
    // declaration in Styles.Content still has the last word over the parameter that named the same property:
    // within one style attribute the later declaration is the one that stands.
    private string? GetContentStyles()
    {
        return JoinStyles(GetSizeStyles(), JoinStyles(Styles?.Content, _params.Styles?.Content));
    }

    // Nothing at all for the Modal that was given no size, which is the common case: the content box then
    // carries only what the stylesheet gives it, and is as big as what is inside it.
    private string? GetSizeStyles()
    {
        var width = _params.Width;
        var height = _params.Height;
        var maxWidth = _params.MaxWidth;
        var maxHeight = _params.MaxHeight;

        if (width.HasNoValue() && height.HasNoValue() && maxWidth.HasNoValue() && maxHeight.HasNoValue()) return null;

        return string.Concat(
            width.HasValue() ? $"width:{width};" : string.Empty,
            height.HasValue() ? $"height:{height};" : string.Empty,
            maxWidth.HasValue() ? $"max-width:{maxWidth};" : string.Empty,
            maxHeight.HasValue() ? $"max-height:{maxHeight};" : string.Empty);
    }

    private string GetContentClasses()
    {
        var baseClasses = _bounce switch
        {
            1 => "bit-mdl-ctn bit-mdl-bna",
            2 => "bit-mdl-ctn bit-mdl-bnb",
            _ => "bit-mdl-ctn"
        };

        // The chrome lays the content out as a column of header, body and footer, which is only what a Modal
        // that renders any of them wants: one given nothing but its content keeps that content as it is.
        return JoinClasses(HasChrome ? $"{baseClasses} bit-mdl-chr" : baseClasses, Classes?.Content, _params.Classes?.Content);
    }

    // A kept-mounted Modal that is closed is still in the page, so it is taken out of the way of it rather
    // than left lying over it - once the exit animation of a Modal on its way out has played. The builder
    // answers null for a Modal that carries no classes at all, which this never is - the root class is one of
    // them - but a null is still not something to splice a class list onto.
    private string? GetRootClasses()
    {
        if (IsOpen) return ClassBuilder.Value;

        var classes = ClassBuilder.Value;
        var state = IsLeaving ? "bit-mdl-lvg" : "bit-mdl-hid";

        return classes.HasNoValue() ? state : $"{classes} {state}";
    }

    // Whether a closed Modal is still to be rendered. Only one that has been open at least once is kept: a
    // Modal that has never opened has no state worth keeping, and rendering it up front would put the cost
    // of every Modal on the page onto that page's first render.
    private bool _keptMounted => (_params.KeepMounted ?? false) && _hasBeenOpened;

    // Whether the Modal is closed but still in the page for its exit animation. A Modal closed since the last
    // render is leaving from that render on, before the close sequence has run: the parent of a bound Modal renders
    // it closed as soon as it hears of the change, and dropping the markup there to build it again a moment later
    // would lose everything the page did to it - where it was dragged to, first of all.
    private bool IsLeaving => _leaving || (IsOpen is false && _internalIsOpen && IsShown);

    // Two class lists are one attribute value while a single space stands between them, and an empty part
    // in the middle would otherwise leave a double space (or a trailing one) in the rendered attribute.
    // Written out rather than joined off a collection: this runs per part per render, and the case that
    // matters - a Modal that was given no classes of its own - then costs no allocation at all.
    private static string JoinClasses(string baseClass, string? ownClass, string? paramsClass)
    {
        if (ownClass.HasNoValue()) return paramsClass.HasNoValue() ? baseClass : $"{baseClass} {paramsClass}";

        if (paramsClass.HasNoValue()) return $"{baseClass} {ownClass}";

        return $"{baseClass} {ownClass} {paramsClass}";
    }

    private void OnSetIsOpen()
    {
        // A refusal leaves the content marked with the movement that answered it. Opening the Modal again
        // starts from the entry animation instead, and closing it plays the exit one.
        _bounce = 0;

        if (IsOpen)
        {
            // Opened again while it was still on its way out: the same markup simply stays.
            _leaving = false;
            _leftReported = false;
            return;
        }

        if (IsRendered is false) return;

        // The user dismissing the Modal is reported by TryDismiss, once. This hook can be reached more than once
        // for one closing: the parent a dismissal re-renders (the container of a Modal shown through the service)
        // hands the Modal a cascading value first, and Blazor re-supplies the Modal's previous parameters along
        // with it - open, then closed again a moment later.
        if (_dismissing) return;

        // A Modal shown through the service is closed by its service as well, which is the application closing
        // it rather than the user dismissing it, and is not reported as a dismissal.
        if (Exit is not null) return;

        ReportDismiss();
    }

    // Fire-and-forget the dismiss callback, then re-render. Wrapped in a local async method
    // (instead of ContinueWith) so a throwing OnDismiss surfaces through Blazor's normal async
    // error handling via the renderer dispatcher rather than being swallowed on an unobserved task.
    private void ReportDismiss()
    {
        _ = InvokeAsync(async () =>
        {
            await _params.OnDismiss.InvokeAsync(new MouseEventArgs());
            StateHasChanged();
        });
    }

    // Whether the Modal renders a chrome of its own around the content. Everything the chrome is made of is
    // opt-in, so a Modal given nothing but its content renders nothing but that content - which is what
    // keeps the surface usable for the markup that brings its own header and footer.
    private bool HasChrome => HasHeader || HasFooter || (_params.Body is not null);

    private bool HasHeader => _params.Header is not null || _params.HeaderText.HasValue() || (_params.ShowCloseButton ?? false);

    private bool HasFooter => _params.Footer is not null || _params.FooterText.HasValue();

    // A modeless Modal is one that leaves the page behind it usable, so it neither reports itself modal nor
    // renders an overlay over what it is meant to leave reachable.
    private bool IsModeless => _params.Modeless ?? false;

    private bool IsAriaModal => (_params.AriaModal ?? true) && IsModeless is false;

    // The overlay is the only thing in the layer that catches a pointer - the root is pointer-events:none -
    // so whether it is rendered is the same question as whether the Modal is modal at all. A Modal that is
    // to leave the page behind it usable says so with Modeless, which stands the overlay down along with the
    // focus trap, the scroll lock and the modality it reports: dropping the overlay on its own would leave
    // the pointer free of a surface still holding the keyboard and still announcing itself modal.
    private bool ShowsOverlay => IsModeless is false;

    private bool IsFullHeight => (_params.FullHeight ?? false) || (_params.FullSize ?? false);

    private bool IsFullWidth => (_params.FullWidth ?? false) || (_params.FullSize ?? false);

    // Whether the keyboard is the Modal's to hold. Only a Modal that reports itself modal takes the tab
    // sequence over: a modeless one is meant to leave the page behind it usable, and a trap would take the
    // keyboard half of that away while leaving the pointer half in place.
    private bool ShouldTrapFocus => (_params.NoFocusTrap ?? false) is false && IsAriaModal && IsShown;

    // Whether the page behind the Modal is the Modal's to hold. As with the focus trap, only a Modal that
    // reports itself modal takes it: a modeless one is meant to leave the page usable, and a page held still
    // behind a surface the pointer is free to leave reads as a page that broke rather than one that is
    // covered. A Modal that toggles the scroll itself already holds its scroller, so it does not take a
    // second hold on the same page here.
    // What the two scroll holds act on, in the order the consumer's intent is expressed: the element it
    // named, then the selector it named, then the scroller of the application shell the Modal is inside of,
    // and the page when it is inside none. The shell is the reason a default of "the page" is not enough on
    // its own: an app whose shell scrolls a region of its own has a body that never scrolls, so holding it
    // takes nothing away and the page carries on moving behind the Modal.
    private ElementReference? ScrollerElementTarget => _params.ScrollerElement
                                                      ?? (_params.ScrollerSelector.HasValue() ? null : AppShellContainer);

    private bool ShouldLockScroll => (_params.NoScrollLock ?? false) is false
                                     && (_params.AutoToggleScroll ?? false) is false
                                     && IsAriaModal
                                     && IsShown;

    // Whether the gestures that land on the Modal are the page's rather than nobody's. A Modal that leaves
    // the page scrolling still covers it with an overlay, and the layer that overlay sits in is fixed to the
    // viewport: the wheel and the touch drag that land on it are chained to the document, which in an
    // application shell - or in any layout that scrolls a region of its own - is not the thing that scrolls,
    // so the gesture reaches nothing at all and the page reads as held by a Modal that holds nothing. It is
    // handed to that region by hand instead, for as long as such a Modal is open.
    // Only the Modal showing the overlay needs it: a modeless one lets the pointer through to the page,
    // which takes its own gestures. Only the Modal holding nothing wants it: one holding the page has
    // nothing to forward, and one that took the overflow off its scroller (AutoToggleScroll) means that
    // scroller to stay still, so moving it from here would undo what it did. And only the Modal aimed at a
    // scroller of its own can use it: the page is what the browser already chains to.
    private bool ShouldForwardScroll => ShowsOverlay
                                        && IsShown
                                        && ShouldLockScroll is false
                                        && (_params.AutoToggleScroll ?? false) is false
                                        && (ScrollerElementTarget.HasValue || _params.ScrollerSelector.HasValue());

    // A Modal that was taken out of view carries none of the behaviors that only make sense for one the user
    // can see: it neither holds the keyboard nor the page behind it.
    private bool IsShown => EffectiveVisibility == BitVisibility.Visible;

    // The visibility the Modal is actually rendered at. The base component reads its own Visibility
    // parameter, which a Modal shown through the service never has: that one is given its visibility on the
    // parameters instead, and reading only the own value left the parameter doing nothing at all - the Modal
    // rendered in full, took the focus and held the page while it was asked to be out of sight.
    private BitVisibility EffectiveVisibility => _params.Visibility ?? BitVisibility.Visible;

    private string _dragElementSelector => _params.DragElementSelector ?? $"#{_ContainerId}";

    // Moved once per opening: the call is made again whenever the Modal becomes something the user can see
    // while it is already open, so that a Modal opened out of view still starts with the keyboard in it once
    // it appears - and a Modal that already placed the focus is not made to place it a second time by an
    // unrelated parameter change.
    // Whether the content takes the focus now: not told not to, not focused yet in this opening, on the screen.
    private bool CanFocusContent() => (_params.NoAutoFocus ?? false) is false && _contentFocused is false && IsShown && IsDisposed is false;

    private async Task FocusContent()
    {
        if (CanFocusContent() is false) return;

        _contentFocused = true;

        try
        {
            await _js.BitUtilsFocusFirstElement(_ContainerId);
        }
        catch (JSDisconnectedException) { } // we can ignore this exception here
    }

    private async Task StoreFocus()
    {
        // Nothing is handed back to a Modal that was told not to hand anything back, so nothing is recorded
        // for it either - the map would otherwise keep the element alive until the Modal closes.
        if ((_params.NoRestoreFocus ?? false) || _focusStored || IsDisposed) return;

        _focusStored = true;

        try
        {
            await _js.BitUtilsStoreFocus(_ContainerId);
        }
        catch (JSDisconnectedException) { } // we can ignore this exception here
    }

    private async Task RestoreFocus()
    {
        // Only what was recorded is handed back, so a Modal that never took the focus over never places it
        // either - and the recording is taken back whether or not the hand-back went through.
        if (_focusStored is false) return;

        _focusStored = false;

        if (IsDisposed) return;

        try
        {
            // The Modal is closed by now, which drops the focus it was holding on the body: that is the state
            // the restore is for. A focus that has since moved somewhere else - a close handler that placed it
            // deliberately - belongs to whoever moved it, so it is left alone. A Modal playing its exit
            // animation is still in the page, inert, and the browser only moves the focus out of it at its next
            // focus fixup, so a focus still inside it is lost as well.
            await _js.BitUtilsRestoreFocus(_ContainerId, scopeId: _Id);
        }
        catch (JSDisconnectedException) { } // we can ignore this exception here
    }

    // The Escape presses are watched from the root, so that the ones a layer inside the Modal answered first can be
    // told apart from the ones meant for the Modal - which only the script can, at the time of the event - and only
    // those reach OnEscape (Utils.watchEscape). Watched while the Modal is open, since part of the watch is on the
    // window rather than on the element.
    private async Task WatchEscape()
    {
        if (_escapeWatched || IsDisposed) return;

        _escapeWatched = true;
        _dotnetObj ??= DotNetObjectReference.Create(this);

        try
        {
            _escapeId = _Id;
            await _js.BitUtilsWatchEscape(_escapeId, _dotnetObj);
        }
        catch (JSDisconnectedException) { } // we can ignore this exception here
    }

    private async Task UnwatchEscape()
    {
        if (_escapeWatched is false) return;

        _escapeWatched = false;
        _escapeVerdict.Reset();

        try
        {
            await _js.BitUtilsUnwatchEscape(_escapeId ?? _Id);
        }
        catch (JSDisconnectedException) { } // we can ignore this exception here
    }

    private async Task SetupFocusTrap()
    {
        if (ShouldTrapFocus is false || _focusTrapped || IsDisposed) return;

        _focusTrapped = true;

        try
        {
            await _js.BitUtilsSetupFocusTrap(_ContainerId, _Id);
        }
        catch (JSDisconnectedException) { } // we can ignore this exception here
    }

    private async Task DisposeFocusTrap()
    {
        if (_focusTrapped is false) return;

        _focusTrapped = false;

        try
        {
            await _js.BitUtilsDisposeFocusTrap(_ContainerId);
        }
        catch (JSDisconnectedException) { } // we can ignore this exception here
    }

    private async Task LockScroll()
    {
        if (ShouldLockScroll is false || _scrollLocked || IsDisposed) return;

        _scrollLocked = true;
        _lockedScrollerSelector = _params.ScrollerSelector;
        var element = ScrollerElementTarget;
        _lockedScrollerElement = element;

        try
        {
            if (element.HasValue)
            {
                await _js.BitUtilsLockScroll(_ContainerId, element.Value);
            }
            else
            {
                await _js.BitUtilsLockScroll(_ContainerId, _lockedScrollerSelector);
            }
        }
        catch (JSDisconnectedException) { } // we can ignore this exception here
    }

    private async Task UnlockScroll()
    {
        // Only what was taken is handed back, and the hold is given up whether or not the call goes through,
        // so a Modal can never end up holding a page it has already let go of.
        if (_scrollLocked is false) return;

        _scrollLocked = false;
        _lockedScrollerSelector = null;
        _lockedScrollerElement = null;

        try
        {
            await _js.BitUtilsUnlockScroll(_ContainerId);
        }
        catch (JSDisconnectedException) { } // we can ignore this exception here
    }

    // Hands the gestures that land on the Modal to the scroller behind it, for the Modal that covers a page
    // it was told not to hold: what the layer catches would else be chained to a document that does not
    // scroll. Only the gestures nothing inside the Modal took first are forwarded, which the script decides.
    private async Task ForwardScroll()
    {
        if (ShouldForwardScroll is false || _scrollForwarded || IsDisposed) return;

        _scrollForwarded = true;
        _forwardedScrollerSelector = _params.ScrollerSelector;
        var element = ScrollerElementTarget;
        _forwardedScrollerElement = element;

        try
        {
            if (element.HasValue)
            {
                await _js.BitUtilsForwardScroll(_ContainerId, _Id, element.Value);
            }
            else
            {
                await _js.BitUtilsForwardScroll(_ContainerId, _Id, _forwardedScrollerSelector);
            }
        }
        catch (JSDisconnectedException) { } // we can ignore this exception here
    }

    // Takes the forwarding back, and only what was registered, so a Modal never ends up handing gestures to
    // a scroller it has already let go of.
    private async Task StopForwardScroll()
    {
        if (_scrollForwarded is false) return;

        _scrollForwarded = false;
        _forwardedScrollerSelector = null;
        _forwardedScrollerElement = null;

        try
        {
            await _js.BitUtilsStopForwardScroll(_ContainerId);
        }
        catch (JSDisconnectedException) { } // we can ignore this exception here
    }

    private async Task SetupDrag()
    {
        if ((_params.Draggable ?? false) is false || _dragSetup || IsDisposed) return;

        _dragSetup = true;
        // The selector is recorded as the handlers are registered against it, so that teardown reaches the
        // same element even if the parameter has changed in the meantime.
        _dragElementSelectorOnSetup = _dragElementSelector;

        try
        {
            await _js.BitDragDropSetup(_ContainerId, $"#{_ContainerId}", _dragElementSelectorOnSetup);
        }
        catch (JSDisconnectedException) { } // we can ignore this exception here
    }

    private async Task RemoveDrag()
    {
        if (_dragSetup is false) return;

        _dragSetup = false;

        var selector = _dragElementSelectorOnSetup ?? _dragElementSelector;
        _dragElementSelectorOnSetup = null;

        try
        {
            await _js.BitDragDropRemove(_ContainerId, selector);
        }
        catch (JSDisconnectedException) { } // we can ignore this exception here
    }

    // The scroll handling a Modal does itself, as opposed to the hold it takes on the page through
    // LockScroll: the overflow of the scroller is taken away while the Modal is open and handed back once it
    // closes, and the room that gave back is what an absolutely positioned Modal is pushed down by.
    private async Task ToggleScroll(bool isOpen)
    {
        try
        {
            if (isOpen)
            {
                // Snapshot the decision at open time; the close reuses it instead of re-reading
                // AutoToggleScroll, which may have changed since the Modal was opened.
                _scrollToggledOnOpen = (_params.AutoToggleScroll ?? false) && IsDisposed is false;
                if (_scrollToggledOnOpen is false) return;

                // The Modal has always let the scroller shift by the width of the scrollbar it takes away,
                // so the room is not given back as padding.
                var element = ScrollerElementTarget;
                _offsetTop = element.HasValue
                    ? await _js.BitUtilsLockScrollWithOffset(_ContainerId, element.Value, compensate: false)
                    : await _js.BitUtilsLockScrollWithOffset(_ContainerId, _params.ScrollerSelector ?? "body", compensate: false);
            }
            else
            {
                // Only hand the overflow back if it was actually taken away, regardless of the current value.
                if (_scrollToggledOnOpen is false) return;

                _scrollToggledOnOpen = false;

                // The hold is registered under the key, against the scroller it was taken on, so releasing the
                // key hands back that scroller even if ScrollerElement / ScrollerSelector changed since the
                // Modal was opened.
                await _js.BitUtilsUnlockScroll(_ContainerId);
            }
        }
        catch (JSDisconnectedException) { } // we can ignore this exception here
    }

    /// <summary>
    /// Builds the effective parameters by merging this component's own parameters with the cascaded
    /// <see cref="BitModalParameters"/> of the <see cref="BitModalService"/> and the defaults of a
    /// <see cref="BitModalParams"/> cascaded by a <see cref="BitParams"/> ancestor.
    /// </summary>
    /// <remarks>
    /// The precedence is: a parameter the Modal was given explicitly, then the one the service handed it for this
    /// showing, then the <see cref="BitModalParams"/> default. The last of them is already on the property by the time
    /// this runs (<see cref="BitModalParams.UpdateParameters"/> only ever fills a parameter that was not given), so an
    /// own value that was not given explicitly is the cascaded default - or the built-in one - and yields to the service.
    /// <br/>
    /// Nullable values use a simple "own value, else cascaded" precedence (<c>Own ?? p.Own</c>).
    /// Non-nullable bools cannot distinguish "not set" from "explicitly false", so they merge
    /// asymmetrically and the component param only expresses the "stronger" intent for that flag:
    /// <list type="bullet">
    /// <item><see cref="AbsolutePosition"/>, <see cref="AutoToggleScroll"/>, <see cref="Blocking"/>, <see cref="CloseOnBack"/>, <see cref="BitComponentBase.Disabled"/>,
    /// <see cref="Draggable"/>, <see cref="FullHeight"/>, <see cref="FullSize"/>, <see cref="FullWidth"/>,
    /// <see cref="KeepMounted"/>, <see cref="ModeFull"/>, <see cref="Modeless"/>, <see cref="NoAutoFocus"/>,
    /// <see cref="NoBorder"/>, <see cref="NoDismissOnEscape"/>, <see cref="NoFocusTrap"/>,
    /// <see cref="NoRestoreFocus"/>, <see cref="NoScrollLock"/>, <see cref="ShowCloseButton"/>:
    /// the component param can only force the behavior <b>on</b>
    /// (<c>X ? true : p.X</c>); it can never force it off.</item>
    /// <item><see cref="AriaModal"/>:
    /// the component param can only force the behavior <b>off</b> (<c>X is false ? false : p.X</c>); it
    /// can never force it on. It defaults to <c>true</c>, so opting out is the meaningful override.</item>
    /// </list>
    /// To express the opposite (non-overridable) intent, set the value through the cascaded
    /// <see cref="BitModalParameters"/> (e.g. via the <see cref="BitModalService"/>) rather than the component parameter.
    /// </remarks>
    private BitModalParameters BuildParameters()
    {
        var p = ModalParameters!;

        return new BitModalParameters
        {
            // Can only force on (default is not disabled): see remarks on asymmetric merge.
            Disabled = Merge(nameof(Disabled), On(Disabled), p.Disabled),
            // HtmlAttributes on both sources are externally settable (non-nullable) properties, so a
            // caller can still assign null. Coalesce to empty dictionaries so the Concat in
            // MergeHtmlAttributes (and the snapshot copies) never NRE, mirroring BitModalParameters.Merge.
            HtmlAttributes = MergeHtmlAttributes(p.HtmlAttributes ?? [], HtmlAttributes ?? []),
            AbsolutePosition = Merge(nameof(AbsolutePosition), On(AbsolutePosition), p.AbsolutePosition),
            Dir = Merge(nameof(Dir), Dir, p.Dir),
            AriaLabel = Merge(nameof(AriaLabel), AriaLabel, p.AriaLabel),
            AriaModal = Merge(nameof(AriaModal), Off(AriaModal), p.AriaModal),
            AutoToggleScroll = Merge(nameof(AutoToggleScroll), On(AutoToggleScroll), p.AutoToggleScroll),
            Blocking = Merge(nameof(Blocking), On(Blocking), p.Blocking),
            Body = Body ?? p.Body,
            // A guard of the Modal's own is asked instead of the one the service was given, the same way a Modal
            // shown through the service is asked its own guard instead of the container-level one.
            CanClose = CanClose ?? p.CanClose,
            // Added to the Modal's own Class and Style rather than merged with them, the way the Root of Classes
            // and Styles is: the root carries both.
            Class = p.Class,
            // Service-level knobs the Modal itself has no say in: carried through the merge so that the
            // effective parameters stay a faithful picture of what the Modal was shown with.
            Classes = p.Classes,
            CloseButtonTitle = Merge(nameof(CloseButtonTitle), CloseButtonTitle, p.CloseButtonTitle),
            CloseIcon = Merge(nameof(CloseIcon), CloseIcon, p.CloseIcon),
            CloseIconName = Merge(nameof(CloseIconName), CloseIconName, p.CloseIconName),
            CloseOnBack = Merge(nameof(CloseOnBack), On(CloseOnBack), p.CloseOnBack),
            CloseOnNavigation = p.CloseOnNavigation,
            DragElementSelector = Merge(nameof(DragElementSelector), DragElementSelector, p.DragElementSelector),
            Draggable = Merge(nameof(Draggable), On(Draggable), p.Draggable),
            Footer = Footer ?? p.Footer,
            FooterText = FooterText ?? p.FooterText,
            FullHeight = Merge(nameof(FullHeight), On(FullHeight), p.FullHeight),
            FullSize = Merge(nameof(FullSize), On(FullSize), p.FullSize),
            FullWidth = Merge(nameof(FullWidth), On(FullWidth), p.FullWidth),
            Header = Header ?? p.Header,
            HeaderText = HeaderText ?? p.HeaderText,
            Height = Merge(nameof(Height), Height, p.Height),
            Alert = Merge(nameof(Alert), Alert, p.Alert),
            KeepMounted = Merge(nameof(KeepMounted), On(KeepMounted), p.KeepMounted),
            MaxHeight = Merge(nameof(MaxHeight), MaxHeight, p.MaxHeight),
            MaxWidth = Merge(nameof(MaxWidth), MaxWidth, p.MaxWidth),
            ModeFull = Merge(nameof(ModeFull), On(ModeFull), p.ModeFull),
            Modeless = Merge(nameof(Modeless), On(Modeless), p.Modeless),
            NoAutoFocus = Merge(nameof(NoAutoFocus), On(NoAutoFocus), p.NoAutoFocus),
            NoBorder = Merge(nameof(NoBorder), On(NoBorder), p.NoBorder),
            NoDismissOnEscape = Merge(nameof(NoDismissOnEscape), On(NoDismissOnEscape), p.NoDismissOnEscape),
            NoFocusTrap = Merge(nameof(NoFocusTrap), On(NoFocusTrap), p.NoFocusTrap),
            NoRestoreFocus = Merge(nameof(NoRestoreFocus), On(NoRestoreFocus), p.NoRestoreFocus),
            NoScrollLock = Merge(nameof(NoScrollLock), On(NoScrollLock), p.NoScrollLock),
            OnDismiss = _onDismiss,
            OnEscapeKeyDown = _onEscapeKeyDown,
            OnOpen = _onOpen,
            OnOverlayClick = _onOverlayClick,
            Position = Merge(nameof(Position), Position, p.Position),
            ScrollerElement = ScrollerElement ?? p.ScrollerElement,
            ScrollerSelector = Merge(nameof(ScrollerSelector), ScrollerSelector, p.ScrollerSelector),
            ShowCloseButton = Merge(nameof(ShowCloseButton), On(ShowCloseButton), p.ShowCloseButton),
            Style = p.Style,
            Styles = p.Styles,
            SubtitleAriaId = SubtitleAriaId ?? p.SubtitleAriaId,
            TitleAriaId = TitleAriaId ?? p.TitleAriaId,
            // Can only force off (default is Visible): own value wins only when it is a meaningful
            // (non-default) override, otherwise the cascaded value is used.
            Visibility = Merge(nameof(Visibility), Visibility != BitVisibility.Visible ? Visibility : (BitVisibility?)null, p.Visibility),
            Width = Merge(nameof(Width), Width, p.Width),
        };
    }

    // The merges below all put a value the Modal was given explicitly ahead of the service's, and the service's
    // ahead of a value that is on the property only because a BitParams ancestor put it there (or because it is
    // the built-in default) - which is what keeps an app-wide default from overriding what one showing of a
    // service Modal asked for. Without a BitParams ancestor the result is the plain "own, else cascaded" merge.
    // HasNotBeenSet is the record of "given explicitly", for the Modal's own parameters and the base ones alike.

    private T Merge<T>(string name, T own, T cascaded) => Pick(HasNotBeenSet(name), own, cascaded);

    // A null says nothing on either side, so it never masks the other one's value.
    private static T Pick<T>(bool ownNotGiven, T own, T cascaded)
    {
        return ownNotGiven ? (cascaded is null ? own : cascaded) : (own is null ? cascaded : own);
    }

    // What a non-nullable flag has to say to the merge. One the own parameter can only force on says nothing when
    // it is false, so it never masks the cascaded value; one it can only force off (its default is true) says
    // nothing when it is true.
    private static bool? On(bool own) => own ? true : null;

    private static bool? Off(bool own) => own ? null : false;

    // The base component marks the root disabled, right-to-left and hidden off its own Disabled, Dir and
    // Visibility, which never see what the service asks for - and a BitParams default written on them would leave
    // its mark on a Modal whose showing asked for the opposite. So those three are made to hold the merged values
    // (ApplyEffectiveBaseParameters), and the ones the Modal was not given are first put back to what they hold
    // when not given, for the merge to read what the Modal was given rather than what it was rendered with last:
    // the ones it was given, its parent has just set again.
    private void ResetUnsetBaseParameters()
    {
        if (HasNotBeenSet(nameof(Disabled))) Disabled = false;

        // Null leaves the direction to the one cascaded from an ancestor.
        if (HasNotBeenSet(nameof(Dir))) Dir = null;

        if (HasNotBeenSet(nameof(Visibility))) Visibility = BitVisibility.Visible;
    }

    private void ApplyEffectiveBaseParameters()
    {
        Disabled = _params.Disabled ?? false;
        Dir = _params.Dir;
        Visibility = EffectiveVisibility;
    }

    /// <summary>
    /// Merges the cascaded and own HtmlAttributes (own values win), reusing the previous result when
    /// neither source dictionary changed by content to avoid a per-render allocation. Content (rather
    /// than reference) comparison is used so in-place mutations of these mutable inputs are detected.
    /// </summary>
    private Dictionary<string, object> MergeHtmlAttributes(Dictionary<string, object> cascaded, Dictionary<string, object> own)
    {
        if (_mergedHtmlAttributes is not null &&
            DictionaryContentEqual(_lastCascadedHtmlAttributes, cascaded) &&
            DictionaryContentEqual(_lastOwnHtmlAttributes, own))
        {
            return _mergedHtmlAttributes;
        }

        // Store independent content snapshots (copies) so a later in-place mutation of the live source
        // dictionaries differs from what was captured here and forces a rebuild.
        _lastCascadedHtmlAttributes = new Dictionary<string, object>(cascaded);
        _lastOwnHtmlAttributes = new Dictionary<string, object>(own);
        _mergedHtmlAttributes = BitModalParameters.MergeHtmlAttributes(cascaded, own);

        return _mergedHtmlAttributes;
    }

    private static bool DictionaryContentEqual(Dictionary<string, object>? a, Dictionary<string, object>? b)
    {
        if (ReferenceEquals(a, b)) return true;
        if (a is null || b is null) return false;
        if (a.Count != b.Count) return false;

        foreach (var kv in a)
        {
            if (b.TryGetValue(kv.Key, out var value) is false) return false;
            if (Equals(kv.Value, value) is false) return false;
        }

        return true;
    }



    protected override async ValueTask DisposeAsync(bool disposing)
    {
        if (IsDisposed || disposing is false) return;

        if (_backButtonWatch is not null)
        {
            await _backButtonWatch.DisposeAsync();
        }

        // A Modal disposed while it is still open never reaches its close, so the registrations it made on
        // the JS side - the focus trap, the hold on the page behind it, the gestures it was handing to the
        // page, the drag handlers, the overflow it took off its scroller - are taken back here instead, and
        // the focus is handed back here too. That is the case of a Modal whose container goes away with it
        // still open, of one inside a page the app navigated away from, and of one shown through the service
        // by a container that does not hand it a BitModalExit (one that cascades by hand rather than through
        // RenderModals), which takes it out of the page instead of rendering it closed - dropping the stored
        // focus here would leave every keyboard user who closed one standing on the body instead of back on
        // whatever opened it. A container rendering through RenderModals renders a closed service Modal closed
        // and waits for it to report its exit (BitModalExit), so that one gets the close sequence every other
        // Modal gets and arrives here with nothing left to take back.
        if (_escapeWatched || _focusTrapped || _focusStored || _scrollLocked || _scrollForwarded || _dragSetup || _scrollToggledOnOpen)
        {
            var watched = _escapeWatched;
            var trapped = _focusTrapped;
            var stored = _focusStored;
            var locked = _scrollLocked;
            var forwarded = _scrollForwarded;
            var dragged = _dragSetup;
            var toggled = _scrollToggledOnOpen;
            var dragSelector = _dragElementSelectorOnSetup ?? _dragElementSelector;
            _escapeWatched = false;
            _focusTrapped = false;
            _focusStored = false;
            _scrollLocked = false;
            _scrollForwarded = false;
            _dragSetup = false;
            _scrollToggledOnOpen = false;

            try
            {
                if (watched)
                {
                    await _js.BitUtilsUnwatchEscape(_escapeId ?? _Id);
                }

                if (trapped)
                {
                    await _js.BitUtilsDisposeFocusTrap(_ContainerId);
                }

                if (locked)
                {
                    await _js.BitUtilsUnlockScroll(_ContainerId);
                }

                if (forwarded)
                {
                    await _js.BitUtilsStopForwardScroll(_ContainerId);
                }

                if (dragged)
                {
                    await _js.BitDragDropRemove(_ContainerId, dragSelector);
                }

                if (toggled)
                {
                    await _js.BitUtilsUnlockScroll(_ContainerId);
                }

                if (stored)
                {
                    // Only a focus that was actually lost is taken back, so a close handler that put the
                    // focus somewhere deliberately keeps it. The recording is dropped either way, which is
                    // what stops the map holding on to the element.
                    await _js.BitUtilsRestoreFocus(_ContainerId);
                }
            }
            catch (JSDisconnectedException) { } // we can ignore this exception here
        }

        _dotnetObj?.Dispose();

        await base.DisposeAsync(disposing);
    }



    // The focus trap, the Escape handling, the scroll forwarding and the animations find the root by its id.
    internal override bool _NeedsRootId => true;
}
