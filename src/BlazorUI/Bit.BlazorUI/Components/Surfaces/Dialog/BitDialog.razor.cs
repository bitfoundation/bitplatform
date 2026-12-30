
namespace Bit.BlazorUI;

/// <summary>
/// Dialogs are temporary pop-ups that take focus from the page or app and require people to interact with them.
/// </summary>
/// <remarks>
/// The Dialog is the confirmation-shaped member of the overlay family: a title, a message and a pair of
/// actions, with an Ok/Cancel result a caller can await. Reach for BitModal where the overlay holds a form
/// or a long document rather than a decision.
/// </remarks>
public partial class BitDialog : BitComponentBase
{
    /// <summary>
    /// How long the container carries the class that plays back a refused dismissal, in milliseconds.
    /// It outlasts the animation itself, whose duration comes from the motion tokens and collapses to
    /// nothing under prefers-reduced-motion.
    /// </summary>
    private const int DismissPreventedDuration = 300;

    private bool _isLoading;
    private float _offsetTop;
    private BitBackButtonWatch? _backButtonWatch;
    private bool _internalIsOpen;
    // How many times the Dialog has been rendered open after being closed, and the one of them that was handled. On a
    // circuit a Dialog closed and opened again within one round trip is open at both of the renders that are reported, and
    // comparing IsOpen alone would miss that it was closed in between.
    private int _openings;
    private int _handledOpening;
    private bool _renderedOpen;
    private bool _isDismissing;
    private bool _hasBeenOpened;
    private string _ContainerId => field ??= $"BitDialog-{UniqueId}-container";
    private string _TitleId => field ??= $"BitDialog-{UniqueId}-title";
    private string _SubtitleId => field ??= $"BitDialog-{UniqueId}-subtitle";
    private string _MessageId => field ??= $"BitDialog-{UniqueId}-message";

    // Which opening or closing is the current one, so that a run still waiting on the browser can tell it
    // has been overtaken by the next.
    private int _lifecycle;

    // Which of the two interchangeable "refused" movements the surface is carrying: 0 for a Dialog that has
    // not refused anything since it opened, 1 and 2 for the movement itself, and 3 for a refusal that has been
    // played back. Two classes playing the same movement under different names are alternated rather than one
    // being taken off and put back on: an animation only restarts when the animation-name it resolves to
    // changes, so a second refusal arriving while the first one is still running would otherwise be answered
    // with nothing at all - and for the same reason the played-back state is a class of its own rather than
    // the absence of all three, which would resolve the name back to the entrance animation and replay it.
    private int _dismissPrevented;
    // Which refusal the pending clearing belongs to, so the delay left over from an earlier one does not take
    // the movement off the refusal that has since replaced it.
    private int _dismissPreventedGeneration;

    // The Dialog's own buttons, so AutoFocusButton can put the focus on one of them by hand.
    private ElementReference _okButtonRef;
    private ElementReference _cancelButtonRef;
    private ElementReference _closeButtonRef;

    // Whether the focus trap is currently registered on the JS side, so it is torn down exactly once
    // and only when it was actually set up.
    private bool _focusTrapped;
    // The same for the Escape key, which the JS side answers through OnEscape (see SetupEscape).
    private bool _escapeRegistered;
    // The id the Escape handling was set up under: the root is found by it, and it is torn down under the same id
    // even where the Id changed while it was up.
    private string? _escapeId;
    private DotNetObjectReference<BitDialog> _dotnetObj = default!;
    // Whether an element was remembered on the JS side when this Dialog opened, so the close sequence
    // only tries to hand the focus back when there is something to hand it back to.
    private bool _focusSaved;
    // Whether scroll was actually locked during the open sequence, so the close sequence unlocks if and
    // only if it locked, regardless of later changes to AutoToggleScroll.
    private bool _scrollLocked;
    // Snapshot of the drag element selector used to register the drag handlers, so teardown unregisters
    // the exact same selector even if DragElementSelector changed since the Dialog was opened.
    private string? _dragElementSelectorOnSetup;

    // The scroller of the application shell the Dialog was declared inside of, cascaded by BitAppShell under
    // this well-known name. A shell scrolls a region of its own rather than the page, so the body of such an
    // app never scrolls and a hold taken on it would hold nothing: this is the element to hold instead, for a
    // Dialog that has not been pointed at a scroller of its own. The name is written out rather than taken
    // from BitAppShell.Container because the shell lives in Bit.BlazorUI.Extras, which this assembly cannot
    // reference - the string is the contract between the two.
    [CascadingParameter(Name = "BitAppShell.Container")]
    private ElementReference? AppShellContainer { get; set; }

    // The awaiter handed out by Show. It is completed exactly once, by whatever ends the showing - a
    // button, a dismissal, or the parent closing the Dialog itself - and nulled at the same time so a
    // second completion is a no-op rather than an exception.
    private TaskCompletionSource<BitDialogResult?>? _tcs;



    [Inject] private IJSRuntime _js { get; set; } = default!;

    [Inject] private IServiceProvider _services { get; set; } = default!;



    /// <summary>
    /// Gets or sets the cascading parameters for the dialog component.
    /// </summary>
    /// <remarks>
    /// This property receives its value from an ancestor component via Blazor's cascading parameter mechanism.
    /// <br />
    /// The intended use is to allow shared configuration or settings to be applied to multiple dialog components through the <see cref="BitParams"/> component.
    /// </remarks>
    [CascadingParameter(Name = BitDialogParams.ParamName)]
    public BitDialogParams? CascadingParameters { get; set; }



    /// <summary>
    /// When true, the Dialog will be positioned absolute instead of fixed.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool AbsolutePosition { get; set; }

    /// <summary>
    /// Determines the ARIA role of the Dialog (alertdialog/dialog). If this is set, it will override the ARIA role determined by Blocking and Modeless.
    /// </summary>
    [Parameter] public bool? Alert { get; set; }

    /// <summary>
    /// Moves the focus into the Dialog when it opens, onto the first focusable element it holds,
    /// falling back to the Dialog itself when it holds none.
    /// <br />
    /// The default value is <strong>true</strong>.
    /// </summary>
    /// <remarks>
    /// A modal dialog that leaves the focus behind it is a dialog a keyboard cannot reach: the tab order
    /// still runs through the page underneath, which the overlay has made unclickable. Turn this off only
    /// where the focus is being placed by hand from <see cref="OnOpen"/>.
    /// </remarks>
    [Parameter] public bool AutoFocus { get; set; } = true;

    /// <summary>
    /// Which of the Dialog's own buttons <see cref="AutoFocus"/> lands on, instead of the first focusable
    /// element the Dialog holds.
    /// </summary>
    /// <remarks>
    /// A Dialog that confirms something irreversible should open with the focus on the answer that does the
    /// least damage, so a stray Enter or Space cannot carry the destructive one out.
    /// <br />
    /// The focus lands on the first of these that can take it: the button set here on the Dialog itself, the
    /// element <see cref="AutoFocusSelector"/> names, an element the content marks with <c>data-autofocus</c>
    /// or <c>autofocus</c>, the button a <see cref="BitParams"/> ancestor sets here for every Dialog under it,
    /// the first focusable element, and the Dialog itself. A button cannot take it while it is not being
    /// shown or while it is disabled - by <see cref="BitComponentBase.Disabled"/>, by
    /// <see cref="OkButtonDisabled"/> or <see cref="CancelButtonDisabled"/>, and for the Cancel and close
    /// buttons while an <see cref="OnOk"/> callback is being awaited - and is passed over for the next one.
    /// <br />
    /// One a <see cref="BitParams"/> ancestor sets is only a default for every Dialog under it, so it comes
    /// after what a Dialog asks for itself; it still comes before the first focusable element, so a Dialog
    /// whose own choice cannot be honored opens on the safe answer the app picked rather than on whichever
    /// button happens to come first.
    /// </remarks>
    [Parameter] public BitDialogButton? AutoFocusButton { get; set; }

    /// <summary>
    /// The CSS selector of the element inside the Dialog that <see cref="AutoFocus"/> lands on, instead of
    /// the first focusable element it holds.
    /// </summary>
    /// <remarks>
    /// The first focusable element is rarely the wrong place to start, but it is when the Dialog opens with
    /// a link or a segmented control above the field the user came to fill in. The selector is matched
    /// inside the Dialog only, and a selector that matches nothing visible is passed over for the rest of the
    /// order <see cref="AutoFocusButton"/> lays out - so a Dialog whose content varies never opens with the
    /// focus nowhere.
    /// <br />
    /// An <see cref="AutoFocusButton"/> set on the Dialog that can take the focus takes precedence over this,
    /// while one a <see cref="BitParams"/> ancestor sets does not: a Dialog that names the field to start on
    /// keeps it when an app makes the Cancel button every Dialog's default, and still opens on that Cancel
    /// button rather than on the first focusable element when the field it names is not there.
    /// <br />
    /// An element inside the Dialog carrying a <c>data-autofocus</c> attribute is picked up without a
    /// selector at all, which is the one to reach for when what should be focused is decided by the content
    /// rather than by the Dialog around it. It comes after this selector and after an
    /// <see cref="AutoFocusButton"/> set on the Dialog that can take the focus, and before one a
    /// <see cref="BitParams"/> ancestor sets.
    /// </remarks>
    [Parameter] public string? AutoFocusSelector { get; set; }

    /// <summary>
    /// Enables the auto scrollbar toggle behavior of the Dialog.
    /// </summary>
    /// <remarks>
    /// When enabled, the element named by <see cref="ScrollerElement"/> or <see cref="ScrollerSelector"/>
    /// stops scrolling for as long as the Dialog is open, so the page behind the overlay cannot be scrolled
    /// out from under it. The scroller that was locked is remembered, so the Dialog always unlocks the very
    /// element it locked - and it unlocks it when the Dialog is disposed while still open.
    /// </remarks>
    [Parameter] public bool AutoToggleScroll { get; set; }

    /// <summary>
    /// Whether the Dialog can be light dismissed by clicking outside the Dialog (on the overlay).
    /// </summary>
    /// <remarks>
    /// A blocking Dialog also ignores the Escape key, so the only ways out of it are its own buttons and
    /// the parent closing it.
    /// </remarks>
    [Parameter] public bool Blocking { get; set; }

    /// <summary>
    /// Alias for child content.
    /// </summary>
    [Parameter] public RenderFragment? Body { get; set; }

    /// <summary>
    /// Disables the Cancel button of the Dialog.
    /// </summary>
    /// <remarks>
    /// This is the Cancel button on its own, unlike <see cref="BitComponentBase.Disabled"/>, which turns
    /// the whole Dialog off. Disabling it leaves every other way out of the Dialog open, so a Dialog whose
    /// Cancel is disabled is still not a Dialog that cannot be left.
    /// </remarks>
    [Parameter] public bool CancelButtonDisabled { get; set; }

    /// <summary>
    /// The text of the cancel button.
    /// </summary>
    [Parameter] public string? CancelText { get; set; } = "Cancel";

    /// <summary>
    /// The content of the Dialog, it can be any custom tag or text.
    /// </summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>
    /// Custom CSS classes for different parts of the BitDialog component.
    /// </summary>
    [Parameter, ResetClassBuilder] public BitDialogClassStyles? Classes { get; set; }

    /// <summary>
    /// The title (and aria-label) of the close button, for accessibility and localization.
    /// Defaults to "Close" when not set.
    /// </summary>
    [Parameter] public string? CloseButtonTitle { get; set; }

    /// <summary>
    /// Gets or sets the icon to display for the close button using custom CSS classes for external icon libraries.
    /// Takes precedence over <see cref="CloseIconName"/> when both are set.
    /// </summary>
    [Parameter] public BitIconInfo? CloseIcon { get; set; }

    /// <summary>
    /// Gets or sets the name of the icon to display for the close button from the built-in Fluent UI icons.
    /// </summary>
    [Parameter] public string? CloseIconName { get; set; }

    /// <summary>
    /// Closes the Dialog instead of leaving the page when the user goes back - with the Back button of the browser, or the
    /// back button or gesture of a phone.
    /// </summary>
    /// <remarks>
    /// While it is open the Dialog has an entry of its own in the browser's history, at the same url, which is what going
    /// back takes; closed any other way, it takes the entry out again. Where several are open, going back closes the
    /// last one opened. A surface opened over the Dialog that holds the page without closing on Back itself (a message box,
    /// a Modal without its CloseOnBack) keeps the press from closing the Dialog under it: going back does nothing until it is
    /// closed, so set CloseOnBack on that one too. A menu, a dropdown or another popup opened from inside the Dialog closes
    /// first, and the Dialog with the next press.
    /// <br />
    /// Going back is a dismissal like the Escape key: <see cref="OnDismissing"/> can refuse it, and a blocking Dialog
    /// (<see cref="Blocking"/>) always does, since it can only be answered with one of its buttons. A Dialog that refuses
    /// it stays open on the page it is on, and says so as it does for any other gesture
    /// (<see cref="OnDismissPrevented"/>). <see cref="CloseOnEscape"/> is about the key, and does not turn it off.
    /// <br />
    /// A browser may skip an entry added before the user has touched the page, so a Dialog opened as the page loads
    /// can still be left together with it.
    /// <br />
    /// In an app without an interactive Router (interactivity per page or component), bit.blazorui.js has to be loaded before
    /// Blazor's own script: Blazor's enhanced navigation otherwise fetches the page again each time the
    /// Dialog closes. Lazily loaded scripts always come after it.
    /// </remarks>
    [Parameter] public bool CloseOnBack { get; set; }

    /// <summary>
    /// Dismisses the Dialog when the Escape key is pressed while the focus is inside it.
    /// <br />
    /// The default value is <strong>true</strong>.
    /// </summary>
    /// <remarks>
    /// A blocking Dialog (<see cref="Blocking"/>) ignores the Escape key whatever this is set to, since
    /// the point of a blocking Dialog is that it can only be answered with one of its buttons.
    /// <br />
    /// The key is listened for on the Dialog itself rather than on the document, which is what keeps a
    /// Dialog opened from inside another one from closing both of them at once - so it is heard while the
    /// focus is inside the Dialog, which it is by default and stays for as long as
    /// <see cref="TrapFocus"/> holds it there. A Dialog that has turned <see cref="AutoFocus"/> off and
    /// placed the focus somewhere else on the page is a Dialog the key no longer reaches.
    /// <br />
    /// An Escape that something inside the Dialog answers first is left to it: a combo box, a search box or a
    /// date picker closing the list it has open, a field clearing itself (a search box, a number field with its
    /// clear button, a text field with ClearOnEscape, a tags input, a dropdown with ClearOnEscape) or a message
    /// dismissing itself, and an IME composition being cancelled, close that and nothing else - neither
    /// dismissing the Dialog nor counting as a refused dismissal. So does a control that prevents the default of
    /// the key, natively or with <c>@onkeydown:preventDefault</c>, which is how content of your own claims the
    /// Escape it acts on, and how the components of the library claim theirs.
    /// </remarks>
    [Parameter] public bool CloseOnEscape { get; set; } = true;

    /// <summary>
    /// Dismisses the Dialog when its overlay is clicked.
    /// <br />
    /// The default value is <strong>true</strong>.
    /// </summary>
    /// <remarks>
    /// The counterpart of <see cref="CloseOnEscape"/>: turn it off for a Dialog holding work a stray click
    /// outside would throw away, while the Escape key - a deliberate gesture - still closes it. A click it
    /// refuses is answered the way every refused dismissal is (a shake and <see cref="OnDismissPrevented"/>).
    /// <see cref="Blocking"/> refuses the click whatever this is set to, and a modeless Dialog has no
    /// overlay to click.
    /// </remarks>
    [Parameter] public bool CloseOnOverlayClick { get; set; } = true;

    /// <summary>
    /// The general color of the Dialog, which its Ok button is painted in.
    /// <br />
    /// The default value is <strong>Primary</strong>.
    /// </summary>
    /// <remarks>
    /// A Dialog that confirms something destructive is expected to say so in its colors as much as in its
    /// words, which is what <see cref="BitColor.Error"/> is for here - alongside
    /// <see cref="AutoFocusButton"/> pointed at the safe answer. The color reaches the Ok button, its
    /// spinner and its focus ring, and leaves the rest of the Dialog - the Cancel button, the surface, the
    /// title, the message - alone.
    /// <br />
    /// An explicit color wins over the <c>--bit-Dialog-ok-button-*</c> CSS variables wherever it paints; left
    /// unset, the Ok button follows those variables and then the primary role. The Cancel button follows the
    /// <c>--bit-Dialog-cancel-button-*</c> variables and then the primary role whatever the color is. The
    /// variables are how an app restyles the actions of every Dialog at once.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public BitColor? Color { get; set; }

    /// <summary>
    /// The initial opening state of the Dialog in the uncontrolled mode, which is when the
    /// <see cref="IsOpen"/> parameter is not set.
    /// </summary>
    /// <remarks>
    /// Read once, when the Dialog is initialized, so that a Dialog opened this way and then closed by one of
    /// its own gestures stays closed rather than being reopened by the next render of the page around it.
    /// </remarks>
    [Parameter] public bool? DefaultIsOpen { get; set; }

    /// <summary>
    /// The CSS selector of the element the Dialog is dragged by. By default it is the header when the
    /// Dialog has one, and the whole container when it has none.
    /// </summary>
    /// <remarks>
    /// A title bar is what a window is dragged by everywhere else, and for good reason: a surface that is
    /// draggable all over turns selecting a word, reaching for a field or flicking through a scrolling body
    /// on a touch screen into a move. Point this at a header of your own when the Dialog is built from
    /// custom content, or at the container to make the whole surface the handle.
    /// </remarks>
    [Parameter] public string? DragElementSelector { get; set; }

    /// <summary>
    /// Whether the Dialog can be dragged around.
    /// </summary>
    /// <remarks>
    /// This and <see cref="DragElementSelector"/> are both read again on every render, so a Dialog that is
    /// handed a different answer while it is standing picks it up there and then. A Dialog dragged out of
    /// place comes back where it was laid out the next time it is shown, kept mounted or not.
    /// </remarks>
    [Parameter] public bool Draggable { get; set; }

    /// <summary>
    /// Used to customize how the footer inside the Dialog is rendered.
    /// </summary>
    [Parameter] public RenderFragment? FooterTemplate { get; set; }

    /// <summary>
    /// Makes the Dialog height 100% of the area it is positioned in.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool FullHeight { get; set; }

    /// <summary>
    /// Makes the Dialog width and height 100% of the area it is positioned in.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool FullSize { get; set; }

    /// <summary>
    /// Makes the Dialog width 100% of the area it is positioned in.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool FullWidth { get; set; }

    /// <summary>
    /// Used to customize the header of the Dialog, replacing the Title and Subtitle while keeping the
    /// close button beside it.
    /// </summary>
    [Parameter] public RenderFragment? HeaderTemplate { get; set; }

    /// <summary>
    /// The CSS height of the Dialog surface. A Dialog is as tall as its content by default.
    /// </summary>
    /// <remarks>
    /// <see cref="FullHeight"/> and <see cref="FullSize"/> take precedence over this, and the surface never
    /// grows past <see cref="MaxHeight"/> - which is the height of the area the Dialog is positioned in
    /// unless it is set to something else.
    /// </remarks>
    [Parameter] public string? Height { get; set; }

    /// <summary>
    /// Whether the Dialog is displayed.
    /// </summary>
    [Parameter, TwoWayBound, ResetClassBuilder]
    [CallOnSet(nameof(OnSetIsOpen))]
    public bool IsOpen { get; set; }

    /// <summary>
    /// Keeps the Dialog in the DOM while it is closed, hidden, instead of removing it.
    /// </summary>
    /// <remarks>
    /// A Dialog is unmounted when it closes, which is what a Dialog should do: nothing is rendered, nothing
    /// is measured, and the next showing starts clean. Turn this on for the Dialog whose content is
    /// expensive to build or has state worth keeping - a part-filled form the user is meant to come back
    /// to - at the cost of that content living, and rendering, for as long as the page does.
    /// </remarks>
    [Parameter] public bool KeepMounted { get; set; }

    /// <summary>
    /// The CSS maximum height of the Dialog surface.
    /// <br />
    /// The default value is <strong>100%</strong> of the area the Dialog is positioned in.
    /// </summary>
    /// <remarks>
    /// Setting this replaces that default rather than adding to it, so a value in absolute units can be
    /// taller than the screen on a small one - reach for <c>min()</c> where the cap has to stay inside it.
    /// </remarks>
    [Parameter] public string? MaxHeight { get; set; }

    /// <summary>
    /// The CSS maximum width of the Dialog surface.
    /// <br />
    /// The default value is <strong>100%</strong> of the area the Dialog is positioned in.
    /// </summary>
    /// <remarks>
    /// This is the one to reach for where a Dialog should stop growing with its content but still shrink
    /// with a narrow screen: <c>min(100%, 32rem)</c> is the whole of a responsive Dialog. Setting it
    /// replaces the 100% default rather than adding to it.
    /// </remarks>
    [Parameter] public string? MaxWidth { get; set; }

    /// <summary>
    /// The message to display in the dialog.
    /// </summary>
    /// <remarks>
    /// The message is what describes the Dialog to a screen reader (<c>aria-describedby</c>) unless a
    /// <see cref="Subtitle"/> or a <see cref="SubtitleAriaId"/> takes that job instead.
    /// </remarks>
    [Parameter] public string? Message { get; set; }

    /// <summary>
    /// The CSS minimum height of the Dialog surface.
    /// </summary>
    [Parameter] public string? MinHeight { get; set; }

    /// <summary>
    /// The CSS minimum width of the Dialog surface.
    /// </summary>
    /// <remarks>
    /// A confirmation whose message is a handful of words comes out as narrow as those words, which reads as
    /// a Dialog that failed to load rather than one that had little to say. This is the floor under that.
    /// </remarks>
    [Parameter] public string? MinWidth { get; set; }

    /// <summary>
    /// Whether the Dialog should be modeless (e.g. not dismiss when focusing/clicking outside of the Dialog). if true: Blocking is ignored, there will be no overlay.
    /// </summary>
    /// <remarks>
    /// A modeless Dialog leaves the page behind it clickable and does not trap the focus, so it is
    /// announced with <c>aria-modal="false"</c>.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public bool Modeless { get; set; }

    /// <summary>
    /// Turns off the shake the Dialog plays when a dismissal is refused.
    /// </summary>
    /// <remarks>
    /// The shake is what keeps a refused Escape or a refused click on the overlay from reading as a page
    /// that has stopped responding, so it is worth replacing with something rather than simply removing -
    /// a hint under the buttons raised from <see cref="OnDismissPrevented"/>, as a rule. The callback is
    /// raised either way.
    /// <br />
    /// This turns off the ring the surface is given in place of the shake under
    /// <c>prefers-reduced-motion</c> along with it, since the two are the same answer told two ways.
    /// </remarks>
    [Parameter] public bool NoDismissPreventedAnimation { get; set; }

    /// <summary>
    /// Disables the Ok button of the Dialog.
    /// </summary>
    /// <remarks>
    /// The answer a Dialog is asking for is not always available the moment it opens: a consent that has to
    /// be ticked, a name that has to be typed, a code that has to be six digits long. Set this while it is
    /// not, and the Ok button is held shut until it is, without turning the rest of the Dialog off the way
    /// <see cref="BitComponentBase.Disabled"/> would - the Cancel and close buttons, the Escape key and a
    /// click on the overlay all keep working, so the Dialog can still be walked away from.
    /// </remarks>
    [Parameter] public bool OkButtonDisabled { get; set; }

    /// <summary>
    /// The text of the ok button.
    /// </summary>
    [Parameter] public string? OkText { get; set; } = "Ok";

    /// <summary>
    /// A callback function for when the Cancel button is clicked.
    /// </summary>
    [Parameter] public EventCallback<MouseEventArgs> OnCancel { get; set; }

    /// <summary>
    /// A callback function for when the Close button is clicked.
    /// </summary>
    [Parameter] public EventCallback<MouseEventArgs> OnClose { get; set; }

    /// <summary>
    /// A callback function for when the the dialog is dismissed (closed).
    /// </summary>
    /// <remarks>
    /// It is invoked for every closing the Dialog carries out itself - one of its three buttons, a click on
    /// the overlay, the Escape key, or a call to <see cref="Close"/> or <see cref="Toggle"/> - and not for
    /// the parent simply setting <see cref="IsOpen"/> to false behind its back, which is a closing the
    /// parent already knows about. <see cref="DismissReason"/> reports which of them ended the showing by
    /// the time this runs, and <see cref="OnDismissing"/> is the place to refuse one.
    /// </remarks>
    [Parameter] public EventCallback<MouseEventArgs> OnDismiss { get; set; }

    /// <summary>
    /// A callback function invoked before the Dialog closes, letting the closing be refused.
    /// </summary>
    /// <remarks>
    /// Set <c>Cancel</c> on the provided <see cref="BitDialogDismissArgs"/> to leave the Dialog where it
    /// is, and read its <c>Reason</c> to tell the gestures apart - holding on to a part-filled form when the
    /// Escape key is pressed is not the same as refusing the Cancel button the user has just pressed on
    /// purpose. Since the callback is awaited, it can run asynchronous work of its own, a confirmation of
    /// its own among it.
    /// <br />
    /// A refused closing is played back exactly like a refused dismissal - the surface shakes once and
    /// <see cref="OnDismissPrevented"/> is raised with the same reason - and leaves the showing unanswered,
    /// so <see cref="Result"/> is put back to what it was before the button was pressed.
    /// </remarks>
    [Parameter] public EventCallback<BitDialogDismissArgs> OnDismissing { get; set; }

    /// <summary>
    /// A callback function for when a dismissal was refused: the Escape key on a Dialog that does not take
    /// it, a click on the overlay of one that does not take that (<see cref="CloseOnOverlayClick"/>,
    /// <see cref="Blocking"/>), or a closing <see cref="OnDismissing"/> turned down.
    /// </summary>
    /// <remarks>
    /// The Dialog answers a refused dismissal on its own by shaking, so the gesture is not simply swallowed.
    /// This is for saying why - a hint under the buttons, or a message pointing at what is still unanswered.
    /// </remarks>
    [Parameter] public EventCallback<BitDialogDismissReason> OnDismissPrevented { get; set; }

    /// <summary>
    /// A callback function for when the Ok button is clicked.
    /// </summary>
    /// <remarks>
    /// The Dialog waits for this callback before it closes, and shows a spinner in place of the Ok text
    /// while it waits, so an Ok that saves something can hold the Dialog open until the save is done. The
    /// showing has already been answered by then, so every other way out - the Cancel and close buttons, the
    /// Escape key, a click on the overlay - is held shut for as long as the callback runs. A callback that
    /// throws leaves the Dialog open and unanswered, ready for another try.
    /// </remarks>
    [Parameter] public EventCallback<MouseEventArgs> OnOk { get; set; }

    /// <summary>
    /// A callback function for when the Dialog is opened.
    /// </summary>
    [Parameter] public EventCallback OnOpen { get; set; }

    /// <summary>
    /// A callback function for when the overlay of the Dialog is clicked, whether or not the click goes on
    /// to dismiss the Dialog.
    /// </summary>
    [Parameter] public EventCallback<MouseEventArgs> OnOverlayClick { get; set; }

    /// <summary>
    /// Position of the Dialog on the screen. Centered both ways by default.
    /// </summary>
    [Parameter] public BitPosition Position { get; set; } = BitPosition.Center;

    /// <summary>
    /// Hands the focus back to whatever held it when the Dialog opened, once the Dialog closes.
    /// <br />
    /// The default value is <strong>true</strong>.
    /// </summary>
    [Parameter] public bool RestoreFocus { get; set; } = true;

    /// <summary>
    /// Renders the Ok and Cancel buttons in the reverse order, Cancel first and Ok last, which also reverses the
    /// order the keyboard reaches them in.
    /// </summary>
    [Parameter] public bool Reversed { get; set; }

    /// <summary>
    /// Set the element reference for which the Dialog disables its scroll if applicable.
    /// Takes precedence over <see cref="ScrollerSelector"/> when both are set, and over the scroller a
    /// <c>BitAppShell</c> cascades.
    /// </summary>
    [Parameter] public ElementReference? ScrollerElement { get; set; }

    /// <summary>
    /// The CSS selector of the element whose scrolling the Dialog holds while it is open, for the layouts
    /// whose scroller is not the page itself.
    /// </summary>
    /// <remarks>
    /// A Dialog inside a <c>BitAppShell</c> holds the shell's scroller without being told to, since the shell
    /// cascades it; the page (<c>body</c>) is what is held when there is no shell and this is not set, which
    /// is the scroller of an ordinary page. Any other layout that scrolls a region of its own - a fixed
    /// header over a scrolling main area - names that region here, since holding a page that never scrolls
    /// holds nothing. Ignored by a Dialog that holds nothing in the first place (see
    /// <see cref="AutoToggleScroll"/>).
    /// </remarks>
    [Parameter] public string? ScrollerSelector { get; set; }

    /// <summary>
    /// Shows or hides the cancel button of the Dialog.
    /// </summary>
    [Parameter] public bool ShowCancelButton { get; set; } = true;

    /// <summary>
    /// Shows or hides the close button of the Dialog.
    /// </summary>
    [Parameter] public bool ShowCloseButton { get; set; } = true;

    /// <summary>
    /// Shows or hides the ok button of the Dialog.
    /// </summary>
    [Parameter] public bool ShowOkButton { get; set; } = true;

    /// <summary>
    /// Custom CSS styles for different parts of the BitDialog component.
    /// </summary>
    [Parameter, ResetStyleBuilder] public BitDialogClassStyles? Styles { get; set; }

    /// <summary>
    /// The secondary line of the header, under the title.
    /// </summary>
    [Parameter] public string? Subtitle { get; set; }

    /// <summary>
    /// ARIA id for the subtitle of the Dialog, if any.
    /// </summary>
    /// <remarks>
    /// Set this to point <c>aria-describedby</c> at an element of your own. When it is not set the Dialog
    /// describes itself with its own <see cref="Subtitle"/>, or with its <see cref="Message"/> when there
    /// is no subtitle.
    /// </remarks>
    [Parameter] public string? SubtitleAriaId { get; set; }

    /// <summary>
    /// The title text to display at the top of the dialog.
    /// </summary>
    [Parameter] public string? Title { get; set; }

    /// <summary>
    /// ARIA id for the title of the Dialog, if any.
    /// </summary>
    /// <remarks>
    /// Set this to point <c>aria-labelledby</c> at an element of your own - the heading inside a
    /// <see cref="HeaderTemplate"/>, for instance. When it is not set the Dialog names itself with its own
    /// <see cref="Title"/>, and falls back to <see cref="BitComponentBase.AriaLabel"/> when there is none.
    /// </remarks>
    [Parameter] public string? TitleAriaId { get; set; }

    /// <summary>
    /// Keeps Tab and Shift+Tab cycling inside the Dialog while it is open.
    /// <br />
    /// The default is <strong>true</strong> for a normal Dialog and <strong>false</strong> for a modeless one.
    /// </summary>
    /// <remarks>
    /// Trapping the focus is what makes a modal dialog modal for the keyboard: without it the tab order
    /// runs on into the page behind the overlay, which is a page every click is being swallowed on.
    /// A modeless Dialog leaves the page usable on purpose, so it does not trap by default.
    /// <br />
    /// This is read again on every render, so a Dialog told to let the keyboard go while it is standing
    /// lets it go there and then rather than at the end of the showing.
    /// </remarks>
    [Parameter] public bool? TrapFocus { get; set; }

    /// <summary>
    /// The CSS width of the Dialog surface. A Dialog is as wide as its content by default.
    /// </summary>
    /// <remarks>
    /// <see cref="FullWidth"/> and <see cref="FullSize"/> take precedence over this, and the surface never
    /// grows past <see cref="MaxWidth"/> - which is the width of the area the Dialog is positioned in
    /// unless it is set to something else.
    /// </remarks>
    [Parameter] public string? Width { get; set; }



    /// <summary>
    /// The result of the last showing of the Dialog: Ok or Cancel when one of those buttons ended it,
    /// and null when it was dismissed without an answer or has not been shown yet.
    /// </summary>
    public BitDialogResult? Result { get; private set; }

    /// <summary>
    /// What ended the last showing of the Dialog: the gesture that closed it, and null while it is open or
    /// before it has been shown at all.
    /// </summary>
    /// <remarks>
    /// This is set before <see cref="OnDismiss"/> and <see cref="BitDialog.IsOpenChanged"/> run, so a handler
    /// can tell an Escape from a click on the overlay - a distinction <see cref="Result"/> cannot make, since
    /// neither of them leaves an answer.
    /// </remarks>
    public BitDialogDismissReason? DismissReason { get; private set; }

    /// <summary>
    /// Opens the Dialog and waits for it to close, reporting how it closed: Ok or Cancel when one of
    /// those buttons ended it, and null when it was dismissed without an answer.
    /// </summary>
    /// <remarks>
    /// Whatever ends the showing completes the task - a button, a dismissal, or the page closing the Dialog
    /// itself - so it never hangs, and <see cref="DismissReason"/> tells the three answerless endings apart.
    /// </remarks>
    public async Task<BitDialogResult?> Show()
    {
        var tcs = new TaskCompletionSource<BitDialogResult?>(TaskCreationOptions.RunContinuationsAsynchronously);

        await InvokeAsync(async () =>
        {
            // A Show while a previous one is still pending replaces it, so the previous awaiter is
            // released with the null of a showing that was cut short rather than left hanging forever.
            CompletePending(null);

            _tcs = tcs;
            Result = null;
            DismissReason = null;

            if (await AssignIsOpen(true) is false)
            {
                // The parent owns IsOpen and offered no way to change it, so nothing was shown and there
                // is nothing to wait for.
                CompletePending(null);
                return;
            }

            StateHasChanged();
        });

        return await tcs.Task;
    }

    /// <summary>
    /// Opens the Dialog.
    /// </summary>
    public async Task Open()
    {
        if (await AssignIsOpen(true) is false) return;

        StateHasChanged();
    }

    /// <summary>
    /// Closes the Dialog.
    /// </summary>
    /// <remarks>
    /// This is the Dialog closing itself, so it goes the same way its own gestures do: <see cref="OnDismissing"/>
    /// gets its say and can refuse it, <see cref="DismissReason"/> is named
    /// <see cref="BitDialogDismissReason.Programmatic"/>, and <see cref="OnDismiss"/> is invoked once it is done.
    /// The showing is left unanswered, so <see cref="Result"/> stays null and <see cref="Show"/> completes with it.
    /// </remarks>
    public async Task Close()
    {
        if (await DismissDialog(new MouseEventArgs(), BitDialogDismissReason.Programmatic) is false) return;

        StateHasChanged();
    }

    /// <summary>
    /// Opens the Dialog when it is closed and closes it when it is open.
    /// </summary>
    public Task Toggle() => IsOpen ? Close() : Open();



    protected override string RootElementClass => "bit-dlg";

    protected override void RegisterCssClasses() => ClassBuilder.Register(BuildCssClasses);

    private void BuildCssClasses(BitCssParts parts)
    {
        parts.Add(Classes?.Root);

        // Only a kept-mounted Dialog is ever rendered while it is closed, and it is hidden rather than
        // shown empty: display:none takes it out of the layout, out of the tab order and out of the
        // accessibility tree, and lets the entrance animation play again on the next showing.
        parts.Add(IsOpen is false, "bit-dlg-hdn");

        // The color of the Dialog is carried on the root so the tokens it sets reach the buttons at the
        // bottom of the surface, wherever a template has put them.
        parts.Add(BitCssClasses.Color(Color, "bit-dlg"));

        parts.Add(AbsolutePosition, "bit-dlg-abs");
        parts.Add(Modeless, "bit-dlg-mls");
        parts.Add(FullWidth || FullSize, "bit-dlg-fwi");
        parts.Add(FullHeight || FullSize, "bit-dlg-fhe");
    }

    protected override void RegisterCssStyles() => StyleBuilder.Register(BuildCssStyle);

    private void BuildCssStyle(BitCssParts parts)
    {
        parts.Add(Styles?.Root);

        // The offset only makes sense for an absolutely positioned Dialog, where it re-aligns the Dialog
        // with the visible part of a scroller that was locked mid-scroll. A fixed Dialog is inset to the
        // whole screen already, so the very same declaration would simply push it off the bottom of it.
        if (AbsolutePosition && _offsetTop > 0)
        {
            parts.Add(FormattableString.Invariant($"top:{_offsetTop}px"));
        }
    }

    protected override Task OnInitializedAsync()
    {
        _dotnetObj = DotNetObjectReference.Create(this);

        // The uncontrolled starting state, which only applies while the consumer is not driving IsOpen
        // itself. It is read once here rather than every time the parameters are set, so that closing an
        // uncontrolled Dialog is not undone by the next render.
        if (IsOpenHasBeenSet is false && DefaultIsOpen.HasValue)
        {
            IsOpen = DefaultIsOpen.Value;
        }

        return base.OnInitializedAsync();
    }

    protected override void OnParametersSet()
    {
        // The cascade fills in what the dialog left unset before anything reads it: the classes, the size and
        // the behavior of the showing are all taken off the values it hands over.
        CascadingParameters?.UpdateParameters(this);

        base.OnParametersSet();
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);

        // Opened, but not in the page yet: the render that puts it there is still to come.
        if (IsOpen && _renderedOpen is false) return;

        WatchBackButton();

        var reopened = IsOpen && _internalIsOpen && _handledOpening != _openings;

        if (_internalIsOpen != IsOpen || reopened)
        {
            _internalIsOpen = IsOpen;
            _handledOpening = _openings;

            // Each opening and each closing is a run of its own. An opening reaches the browser several
            // times over, and on a circuit every one of those waits: a closing that lands while an opening
            // is still waiting would otherwise tear down what the opening has done so far and then let the
            // opening carry on and put all of it back - the focus trap, the drag handlers, the hold on the
            // scroller - on a Dialog that is no longer on the screen, where nothing takes them away again
            // until it has been opened and closed a second time.
            var generation = ++_lifecycle;

            if (reopened)
            {
                await HandleClosed(generation);
                if (_lifecycle != generation) return;
            }

            if (IsOpen)
            {
                await HandleOpened(generation);
            }
            else
            {
                await HandleClosed(generation);
            }

            return;
        }

        // The two things the Dialog registers on the JS side are set up when it opens, which would leave a
        // Dialog that is handed a different answer while it is standing - a drag turned on, a handle moved,
        // a header that has only now been given a title - carrying the answer it was opened with until it
        // is closed and opened again. They are re-read on every render instead, and each of them is a
        // comparison against what is actually registered, so a render that changed neither costs nothing.
        if (IsOpen)
        {
            await SyncDragHandlers();

            await SyncFocusTrap();
        }
    }



    // Called by the markup, so that what is counted is what was put in the page.
    private void RecordOpening()
    {
        if (_renderedOpen == IsOpen) return;

        _renderedOpen = IsOpen;

        if (IsOpen) _openings++;
    }

    // The opening the Dialog is at, the one still to be rendered included. What was allowed for one opening closes no other.
    private int CurrentOpening => _renderedOpen ? _openings : _openings + 1;

    private async Task HandleOpened(int generation)
    {
        // Remembered from the first opening on, so that a kept-mounted Dialog stays in the page from then
        // on while one that has never been opened is never rendered at all.
        _hasBeenOpened = true;

        // Whether a closing has started since this opening did, in which case this one is over: the closing
        // has already stood down everything the steps below would otherwise go on to register.
        bool Overtaken() => _lifecycle != generation;

        // The steps are taken in one call (Utils.openSurface), where each was a round trip of its own. Each is decided
        // as its helper decides it (SaveFocus, SetupEscape, ToggleScroll, SetupFocusTrap, FocusAutoTarget) and recorded
        // as taken before the call, so a closing that comes while it is on its way takes back exactly what it does. The
        // focus is remembered before anything moves it, so the element the Dialog hands it back to is the one that was
        // carrying it when the Dialog appeared - the button that opened it, as a rule.
        var storeFocus = RestoreFocus;
        if (storeFocus) _focusSaved = true;

        var setupEscape = _escapeRegistered is false;
        if (setupEscape)
        {
            _escapeRegistered = true;
            _escapeId = _Id;
        }

        // The lock decision is snapshot at open time; close reuses it instead of re-reading AutoToggleScroll, which may
        // have changed while the Dialog was up. The Dialog has always let the scroller shift by the width of the scrollbar
        // it takes away, so the room is not given back as padding. Reset first: a Dialog that no longer toggles the
        // scroll would otherwise keep a stale top-offset from a previous open.
        _offsetTop = 0;
        _scrollLocked = AutoToggleScroll;
        var element = ScrollerElementTarget;
        object? overflowScroller = element.HasValue ? element.Value : (ScrollerSelector ?? "body");

        // Only the absolutely positioned Dialog reads the top-offset the toggled scroll may have just measured, so it is
        // re-rendered for the style to land before the focus is trapped and placed: those are calls of their own after
        // that render, as they were. Any other Dialog takes them in the same call - the focus there only where the JS
        // side decides it (FocusAutoTarget): a button of the Dialog's own is focused from .NET, after the call.
        var absolute = AbsolutePosition;
        var trapFocus = absolute is false && ShouldTrapFocus && _focusTrapped is false;
        if (trapFocus) _focusTrapped = true;

        BitDialogButton? cascaded = null;
        ElementReference? ownTarget = null;
        if (AutoFocus && absolute is false)
        {
            cascaded = CascadingParameters?.AutoFocusButton;
            ownTarget = GetFocusableButton(OwnAutoFocusButton(cascaded));
        }
        var focusFirst = AutoFocus && absolute is false && ownTarget.HasValue is false;

        await SyncDragHandlers();
        if (Overtaken()) return;

        try
        {
            _offsetTop = await _js.BitUtilsOpenSurface(_ContainerId, setupEscape ? _escapeId : null, setupEscape ? _dotnetObj : null, true, storeFocus,
                                                       null, trapFocus ? _Id : null, false, null, null, null, _scrollLocked, overflowScroller,
                                                       focusFirst, focusFirst ? AutoFocusSelector : null,
                                                       focusFirst ? GetFocusableButton(cascaded) : null);
        }
        catch (JSDisconnectedException) { } // we can ignore this exception here
        if (Overtaken()) return;

        if (absolute)
        {
            StyleBuilder.Reset();
            StateHasChanged();

            await SetupFocusTrap();
            if (Overtaken()) return;

            if (AutoFocus)
            {
                await FocusAutoTarget();
                if (Overtaken()) return;
            }
        }
        else if (ownTarget.HasValue)
        {
            try
            {
                await ownTarget.Value.FocusAsync();
            }
            catch (JSDisconnectedException) { } // we can ignore this exception here
            catch (JSException) { } // the element is no longer in the document, failing to focus it is not fatal
            if (Overtaken()) return;
        }

        await OnOpen.InvokeAsync();
    }

    private async Task HandleClosed(int generation)
    {
        // Whether an opening has started since this closing did, in which case this one is over: standing the
        // rest of it down would take the focus trap, the hold on the scroller and the focus itself away from
        // a Dialog that is on the screen again - and nothing puts them back until it has been closed and
        // opened a second time. What has already been stood down above the guard the opening has already set
        // up again, and what has not been reached is still held by the key the opening is holding it under.
        bool Overtaken() => _lifecycle != generation;

        // A refused dismissal that was still being played back has nothing left to refuse.
        _dismissPrevented = 0;
        _dismissPreventedGeneration++;

        // What the opening took is taken back in one call (Utils.closeSurface), each step decided as its helper decides
        // it (DisposeFocusTrap, DisposeEscape, ToggleScroll, RestoreSavedFocus) and given up before the call goes out. An
        // opening that starts while it is on its way sends its own call after this one, so the script stands down
        // everything first and the opening then sets it all up again, rather than the two interleaving. The hold the
        // toggled scroll took is registered under the key, against the scroller it was taken on, so releasing the key
        // hands back that scroller even if ScrollerElement/ScrollerSelector changed since the Dialog was opened.
        var disposeTrap = _focusTrapped;
        _focusTrapped = false;

        string? escapeId = null;
        if (_escapeRegistered)
        {
            _escapeRegistered = false;
            escapeId = _escapeId ?? _Id;
        }

        var giveOverflowBack = _scrollLocked;
        _scrollLocked = false;

        var restoreFocus = _focusSaved;
        _focusSaved = false;

        if (disposeTrap || escapeId is not null || giveOverflowBack || restoreFocus)
        {
            try
            {
                await _js.BitUtilsCloseSurface(_ContainerId, escapeId, true, disposeTrap, false, false, giveOverflowBack, restoreFocus, null);
            }
            catch (JSDisconnectedException) { } // we can ignore this exception here
            if (Overtaken()) return;
        }

        await RemoveDragHandlers();
    }

    // Brings what is registered on the JS side into line with what the Dialog is currently asking for. The
    // selector that was actually registered is what the comparison is made against, so the handlers are torn
    // down from the element they were put on rather than from whatever the selector names now.
    private async Task SyncDragHandlers()
    {
        var wanted = Draggable ? GetDragElementSelector() : null;

        if (wanted == _dragElementSelectorOnSetup) return;

        await RemoveDragHandlers();

        if (wanted is null) return;

        _dragElementSelectorOnSetup = wanted;

        await InvokeJs(_js.BitDragDropSetup(_ContainerId, ContainerSelector, wanted));
    }

    // The drag handlers are torn down only where they were actually registered, so a Dialog that was never
    // draggable does not pay a round trip to the JS side every time it closes.
    private async Task RemoveDragHandlers()
    {
        if (_dragElementSelectorOnSetup is null) return;

        var selector = _dragElementSelectorOnSetup;
        _dragElementSelectorOnSetup = null;

        await InvokeJs(_js.BitDragDropRemove(_ContainerId, selector));
    }

    private async Task ToggleScroll(bool isOpen)
    {
        try
        {
            if (isOpen)
            {
                // The lock decision is snapshot at open time; close reuses it instead of re-reading
                // AutoToggleScroll, which may have changed while the Dialog was up.
                _scrollLocked = AutoToggleScroll;
                if (_scrollLocked is false) return;

                // The Dialog has always let the scroller shift by the width of the scrollbar it takes away,
                // so the room is not given back as padding.
                var element = ScrollerElementTarget;
                _offsetTop = element.HasValue
                    ? await _js.BitUtilsLockScrollWithOffset(_ContainerId, element.Value, compensate: false)
                    : await _js.BitUtilsLockScrollWithOffset(_ContainerId, ScrollerSelector ?? "body", compensate: false);
            }
            else
            {
                if (_scrollLocked is false) return;

                _scrollLocked = false;

                // The hold is registered under the key, against the scroller it was taken on, so releasing the
                // key hands back that scroller even if ScrollerElement/ScrollerSelector changed since the
                // Dialog was opened.
                await _js.BitUtilsUnlockScroll(_ContainerId);
            }
        }
        catch (JSDisconnectedException) { } // we can ignore this exception here
    }

    // The scroller the Dialog holds still while it is open, where that is an element rather than a selector:
    // the one it was handed by reference, and otherwise the one the application shell it is inside of
    // cascades. The page is the scroller of an ordinary page, but a shell scrolls a region of its own and
    // its body never scrolls at all, so holding the body of such an app would hold nothing. A Dialog pointed
    // at a scroller of its own by name has already said which one it means, so the shell is left out of it.
    private ElementReference? ScrollerElementTarget => ScrollerElement
                                                        ?? (ScrollerSelector.HasValue() ? null : AppShellContainer);

    // Puts the focus where the Dialog was asked to open it, the first of these that can take it: the button
    // AutoFocusButton names on the Dialog itself, what AutoFocusSelector points at, an element the content
    // marks with data-autofocus or autofocus, the button a BitParams ancestor names for every Dialog, the
    // first focusable element, and the Dialog itself. The Dialog's own button is focused from here; the rest
    // of the order is the JS side's, which is the only side that can see the content, so the cascaded button
    // is handed to it as the fallback that comes after what the content asks for.
    private async Task FocusAutoTarget()
    {
        // The cascade writes the button it supplies onto every Dialog that has not set one in its markup, so a
        // value that is not set there and is the very one the cascade supplies is the cascade's - while one the
        // Dialog was given any other way, by a derived class or by code, is its own. The cascaded button is read
        // off the cascade rather than off the parameter, so it is still there to fall back on under a Dialog
        // that has set its own.
        var cascaded = CascadingParameters?.AutoFocusButton;

        var target = GetFocusableButton(OwnAutoFocusButton(cascaded));

        try
        {
            if (target.HasValue)
            {
                await target.Value.FocusAsync();
            }
            else
            {
                await _js.BitUtilsFocusFirstElement(_ContainerId, AutoFocusSelector, GetFocusableButton(cascaded));
            }
        }
        catch (JSDisconnectedException) { } // we can ignore this exception here
        catch (JSException) { } // the element is no longer in the document, failing to focus it is not fatal
    }

    // The button the Dialog itself names to take the focus: the cascade writes the button it supplies onto every Dialog
    // that has not set one in its markup, so a value not set there that is the very one the cascade supplies is the
    // cascade's, not the Dialog's own.
    private BitDialogButton? OwnAutoFocusButton(BitDialogButton? cascaded)
        => HasNotBeenSet(nameof(AutoFocusButton)) && AutoFocusButton == cascaded ? null : AutoFocusButton;

    // The element of the named button where the focus can land on it. A disabled button is not such a place -
    // the browser refuses it and leaves the focus where it was, which for a Dialog that has just opened is the
    // page behind it - so a button that is not being shown and one that is disabled are passed over alike.
    // Whether a button is disabled is read off the very properties the markup disables it by, so the two can
    // never disagree about a button the browser will not take.
    private ElementReference? GetFocusableButton(BitDialogButton? button) => button switch
    {
        BitDialogButton.Ok when ShowOkButton && IsOkButtonDisabled is false => _okButtonRef,
        BitDialogButton.Cancel when ShowCancelButton && IsCancelButtonDisabled is false => _cancelButtonRef,
        BitDialogButton.Close when ShowCloseButton && IsCloseButtonDisabled is false => _closeButtonRef,
        _ => null
    };

    private static readonly BitDialogButton[] _OkCancelActions = [BitDialogButton.Ok, BitDialogButton.Cancel];

    private static readonly BitDialogButton[] _CancelOkActions = [BitDialogButton.Cancel, BitDialogButton.Ok];

    // The action buttons in the order they are rendered in.
    private BitDialogButton[] _Actions => Reversed ? _CancelOkActions : _OkCancelActions;

    // The Ok button is not disabled while its callback is being awaited, only marked aria-disabled: it is the
    // element the focus is on when it is pressed, and a button that turns disabled drops the focus onto the
    // page behind the Dialog. The Cancel and close buttons are, since a press on either would answer a showing
    // the Ok has already answered.
    private bool IsOkButtonDisabled => Disabled || OkButtonDisabled;

    private bool IsCancelButtonDisabled => Disabled || CancelButtonDisabled || _isLoading;

    private bool IsCloseButtonDisabled => Disabled || _isLoading;

    private async Task SetupFocusTrap()
    {
        if (ShouldTrapFocus is false || _focusTrapped) return;

        _focusTrapped = true;

        await InvokeJs(_js.BitUtilsSetupFocusTrap(_ContainerId, _Id));
    }

    // The same for the trap: a Dialog told to stop holding the keyboard while it is standing lets it go
    // there and then, rather than at the end of a showing the caller has just changed its mind about.
    private Task SyncFocusTrap() => ShouldTrapFocus ? SetupFocusTrap() : DisposeFocusTrap();

    private async Task DisposeFocusTrap()
    {
        if (_focusTrapped is false) return;

        _focusTrapped = false;

        await InvokeJs(_js.BitUtilsDisposeFocusTrap(_ContainerId));
    }

    // The Escape key is answered on the JS side, which is the only side that can tell - as the key is pressed -
    // whether it belongs to the Dialog or to something inside it, and which then calls OnEscape only for a key
    // that is the Dialog's. Deciding there costs no round trip of its own: the Dialog is not asked afterwards
    // whether to act on a key it has already been sent. It listens on the root, so the key is answered from
    // anywhere in the Dialog - the root included, which is where a press on the overlay lands the focus.
    private async Task SetupEscape()
    {
        if (_escapeRegistered) return;

        _escapeRegistered = true;

        _escapeId = _Id;

        await InvokeJs(_js.BitUtilsSetupSurfaceEscape(_escapeId, _dotnetObj));
    }

    private async Task DisposeEscape()
    {
        if (_escapeRegistered is false) return;

        _escapeRegistered = false;

        await InvokeJs(_js.BitUtilsDisposeSurfaceEscape(_escapeId ?? _Id));
    }

    private async Task SaveFocus()
    {
        await InvokeJs(_js.BitUtilsStoreFocus(_ContainerId));
    }

    private async Task RestoreSavedFocus()
    {
        if (_focusSaved is false) return;

        _focusSaved = false;

        await InvokeJs(_js.BitUtilsRestoreFocus(_ContainerId));
    }

    // A modal Dialog traps by default and a modeless one does not, since the page behind a modeless
    // Dialog is meant to stay usable - by the keyboard as much as by the pointer.
    private bool ShouldTrapFocus => TrapFocus ?? (Modeless is false);

    private async Task InvokeJs(ValueTask task)
    {
        try
        {
            await task;
        }
        catch (JSDisconnectedException) { } // we can ignore this exception here
    }



    private void OnSetIsOpen()
    {
        if (IsOpen)
        {
            // A fresh showing starts without the answer of the previous one.
            Result = null;
            DismissReason = null;
            return;
        }

        // Whatever closed the Dialog - one of its buttons, a dismissal, or the parent setting IsOpen
        // itself - is what ends the showing, so the awaiter Show handed out is released here rather
        // than in any one of those paths. Anything that came through the Dialog's own gestures has
        // already named itself; what is left is the page closing the Dialog behind its back.
        _isLoading = false;
        DismissReason ??= BitDialogDismissReason.Programmatic;
        CompletePending(Result);
    }

    private void CompletePending(BitDialogResult? result)
    {
        var tcs = _tcs;
        if (tcs is null) return;

        _tcs = null;
        tcs.TrySetResult(result);
    }

    // The one way out of a showing, whichever gesture asked for it. It reports whether the Dialog actually
    // closed, so a caller that has already written down an answer can take it back again when it did not.
    private async Task<bool> DismissDialog(MouseEventArgs e, BitDialogDismissReason reason)
    {
        // AssignIsOpen reports success for a value it did not have to change, so an already-closed Dialog
        // is filtered out here to keep OnDismiss from firing for a dismissal that never happened.
        if (IsOpen is false) return false;

        // OnDismissing is awaited, so a second gesture - another press of Escape while a confirmation of the
        // consumer's own is still open - would otherwise start a second closing alongside the first.
        if (_isDismissing) return false;

        var refused = false;

        _isDismissing = true;

        try
        {
            if (OnDismissing.HasDelegate)
            {
                var args = new BitDialogDismissArgs(reason);
                var opening = CurrentOpening;

                await OnDismissing.InvokeAsync(args);

                // Closed by the page and opened again meanwhile: the answer was about the showing that is over.
                if (IsOpen && CurrentOpening != opening) return false;

                refused = args.Cancel;

                // The consumer had its say and may well have closed the Dialog itself while it did.
                if (refused is false && IsOpen is false) return false;
            }

            if (refused)
            {
                // A refused closing is a showing that was never answered, so an answer one of the two
                // answering buttons had already written down is taken back with it.
                Result = null;
            }
            else
            {
                // Named before the assignment, since that is what runs OnSetIsOpen and raises
                // IsOpenChanged - both of which a handler reads the reason from.
                DismissReason = reason;

                if (await AssignIsOpen(false) is false)
                {
                    // The parent owns IsOpen and offered no way to change it, so the Dialog is still
                    // standing and its showing is still unanswered.
                    DismissReason = null;
                    Result = null;
                    return false;
                }

                await OnDismiss.InvokeAsync(e);

                return true;
            }
        }
        finally
        {
            _isDismissing = false;
        }

        // The refusal is played back with the guard already given up, since it outlasts the animation it
        // starts: holding the guard for it would swallow the next gesture rather than refuse that one too.
        await PreventDismiss(reason);

        return false;
    }

    // A dismissal the Dialog will not act on is answered rather than swallowed: the surface shakes once, so
    // the gesture is visibly refused instead of appearing to have missed. Without it, a blocking Dialog
    // whose way out is not obvious reads as a page that has stopped responding.
    private async Task PreventDismiss(BitDialogDismissReason reason)
    {
        await OnDismissPrevented.InvokeAsync(reason);

        if (NoDismissPreventedAnimation) return;

        // Alternated rather than taken off and put back on, so a second refusal arriving while the first one
        // is still running replays the movement: an animation restarts only when the name it resolves to
        // changes, and re-applying the same class changes nothing at all.
        _dismissPrevented = _dismissPrevented == 1 ? 2 : 1;

        var generation = ++_dismissPreventedGeneration;

        StateHasChanged();

        await Task.Delay(DismissPreventedDuration);

        // Overtaken by a later refusal, which is now the one being played back and owns the clearing of it.
        if (IsDisposed || _dismissPreventedGeneration != generation) return;

        // Handed the played-back state rather than none at all - see the field for why the surface has to go
        // on carrying a class of the set once the movement is over.
        _dismissPrevented = 3;
        StateHasChanged();
    }

    private async Task HandleOnOverlayClick(MouseEventArgs e)
    {
        if (Disabled) return;

        await OnOverlayClick.InvokeAsync(e);

        // The Ok callback is still running, so the showing has already been answered - a dismissal now would
        // answer it a second time, over the top of work that has not finished. A dismissal already in flight
        // is the same story: an OnDismissing that is still deciding has not finished either.
        if (_isLoading || _isDismissing) return;

        if (Blocking || CloseOnOverlayClick is false)
        {
            await PreventDismiss(BitDialogDismissReason.OverlayClick);
            return;
        }

        await DismissDialog(e, BitDialogDismissReason.OverlayClick);
    }

    [JSInvokable("OnEscape")]
    public async Task _OnEscape()
    {
        // Escape pressed inside the Dialog, which the JS side only reports once it has made sure the key is the
        // Dialog's own rather than something's inside it: a combo box or a search box closing the popup it has
        // open, a date picker closing its calendar, a control that took the key, an IME composition being
        // cancelled, a Dialog opened from inside this one (see Utils.setupSurfaceEscape). Closing the Dialog on
        // any of those would throw away the very field the user was still working in.
        // Nothing is awaited before these are read, so an Ok callback that started after the key was pressed
        // holds the Dialog shut as surely as one that was already running.
        if (Disabled || IsOpen is false || _isLoading || _isDismissing) return;

        // A blocking Dialog can only be answered with its buttons, which is as true of the keyboard as
        // it is of a click on the overlay.
        if (CloseOnEscape is false || Blocking)
        {
            await PreventDismiss(BitDialogDismissReason.Escape);
            return;
        }

        await DismissDialog(new MouseEventArgs(), BitDialogDismissReason.Escape);

        // Called from the JS side rather than as an event handler of the markup, so nothing re-renders it on its own.
        await InvokeAsync(StateHasChanged);
    }

    // Never waited for: the steps of opening are the ones the user is looking at.
    private void WatchBackButton()
    {
        var wanted = IsOpen && Visibility == BitVisibility.Visible && CloseOnBack && IsDisposed is false;

        if (_backButtonWatch is null)
        {
            if (wanted is false) return;

            _backButtonWatch = new(_js, _services, _ContainerId, HandleOnBack, DispatchExceptionAsync);
        }

        _ = _backButtonWatch.SetAsync(wanted);
    }

    // Answers whether the Dialog closed, null when it was already: while it has not, the page is not left either.
    private async Task<bool?> HandleOnBack()
    {
        if (IsDisposed || IsOpen is false) return null;

        if (Disabled || _isLoading || _isDismissing) return false;

        if (Blocking)
        {
            await PreventDismiss(BitDialogDismissReason.Back);
            return IsOpen is false;
        }

        await DismissDialog(new MouseEventArgs(), BitDialogDismissReason.Back);

        if (IsDisposed) return true;

        // Called from the JS side rather than as an event handler of the markup, so nothing re-renders it on its own.
        await InvokeAsync(StateHasChanged);

        return IsOpen is false;
    }

    private async Task HandleOnCloseClick(MouseEventArgs e)
    {
        if (Disabled || _isLoading || _isDismissing) return;

        await OnClose.InvokeAsync(e);

        await DismissDialog(e, BitDialogDismissReason.CloseButton);
    }

    private async Task HandleOnCancelClick(MouseEventArgs e)
    {
        if (Disabled || CancelButtonDisabled || _isLoading || _isDismissing) return;

        // The answer is in place before the callback runs, so a callback that closes the Dialog itself
        // still reports the answer it was given - and is taken back again when the callback throws, which
        // leaves the Dialog open and therefore unanswered.
        Result = BitDialogResult.Cancel;

        try
        {
            await OnCancel.InvokeAsync(e);
        }
        catch
        {
            Result = null;
            throw;
        }

        await DismissDialog(e, BitDialogDismissReason.CancelButton);
    }

    private async Task HandleOnOkClick(MouseEventArgs e)
    {
        // A second click while the first one is still being awaited would run the callback twice and
        // resolve the showing twice over, so the Ok button answers only once per showing.
        if (Disabled || OkButtonDisabled || _isLoading || _isDismissing) return;

        Result = BitDialogResult.Ok;

        if (OnOk.HasDelegate)
        {
            // The spinner only means anything while something is actually being waited for, and it only
            // appears at all because the render is asked for here: the render that follows the handler
            // would arrive after the flag had already been put back.
            _isLoading = true;
            StateHasChanged();

            try
            {
                await OnOk.InvokeAsync(e);
            }
            catch
            {
                // The Dialog stays open for another try, so the button has to come back with it - and the
                // render that normally follows an event handler never arrives for one that faulted, which
                // would otherwise leave the spinner turning over a Dialog that is waiting for nothing.
                _isLoading = false;
                Result = null;
                StateHasChanged();
                throw;
            }

            _isLoading = false;
        }

        await DismissDialog(e, BitDialogDismissReason.OkButton);
    }

    // Whether a closed Dialog is still to be rendered. Only one that has been open at least once is kept: a
    // Dialog that has never opened has no state worth keeping, and rendering it up front would put the cost
    // of every Dialog on the page onto that page's first render.
    private bool KeptMounted => KeepMounted && _hasBeenOpened;

    // The refusal marks the surface with two classes: one the reduced-motion fallback and the animation's
    // own timing are written against, and one of the pair that names the movement - see PreventDismiss for
    // why the name has to change from one refusal to the next. Once the movement is over only a third class
    // is left, which carries none of that and says only that the entrance animation is not to be resolved
    // back to and played a second time.
    private string? GetPreventedClasses() => _dismissPrevented switch
    {
        1 => "bit-dlg-prv bit-dlg-pva",
        2 => "bit-dlg-prv bit-dlg-pvb",
        3 => "bit-dlg-pvn",
        _ => null
    };

    private string GetRole() => (Alert ?? (Blocking && Modeless is false)) ? "alertdialog" : "dialog";

    private string GetAriaModal() => Modeless ? "false" : "true";

    private string? GetLabelledBy()
    {
        if (TitleAriaId.HasValue()) return TitleAriaId;

        return Title.HasValue() && HeaderTemplate is null ? _TitleId : null;
    }

    private string? GetDescribedBy()
    {
        if (SubtitleAriaId.HasValue()) return SubtitleAriaId;

        // aria-describedby takes a list, so a Dialog carrying both a subtitle and a message describes itself
        // with the two of them rather than dropping whichever came second - and the message is usually the
        // half that says what is actually being decided.
        if (Subtitle.HasValue() && HeaderTemplate is null)
        {
            return Message.HasValue() ? $"{_SubtitleId} {_MessageId}" : _SubtitleId;
        }

        return Message.HasValue() ? _MessageId : null;
    }

    // The same condition the header is rendered under, so the parts that have to know whether there is one
    // - the drag handle, above all - cannot drift away from what was actually rendered.
    private bool HasHeader => HeaderTemplate is not null || Title.HasValue() || Subtitle.HasValue() || ShowCloseButton;

    private string GetPositionClass() => Position switch
    {
        BitPosition.Center => "bit-dlg-ctr",
        BitPosition.TopLeft => "bit-dlg-tl",
        BitPosition.TopCenter => "bit-dlg-tc",
        BitPosition.TopRight => "bit-dlg-tr",
        BitPosition.CenterLeft => "bit-dlg-cl",
        BitPosition.CenterRight => "bit-dlg-cr",
        BitPosition.BottomLeft => "bit-dlg-bl",
        BitPosition.BottomCenter => "bit-dlg-bc",
        BitPosition.BottomRight => "bit-dlg-br",
        BitPosition.TopStart => "bit-dlg-ts",
        BitPosition.TopEnd => "bit-dlg-te",
        BitPosition.CenterStart => "bit-dlg-cs",
        BitPosition.CenterEnd => "bit-dlg-ce",
        BitPosition.BottomStart => "bit-dlg-bs",
        BitPosition.BottomEnd => "bit-dlg-be",
        _ => "bit-dlg-ctr",
    };

    // The size of the surface is handed to the stylesheet as custom properties rather than as declarations
    // of its own, which is what keeps the size classes (FullWidth and its two neighbours) winning over them
    // - and what lets a consumer's own Styles.Container, which follows these in the same attribute, win
    // over both.
    private string? GetContainerStyle()
    {
        var size = string.Concat(
            Width.HasValue() ? $"--bit-dlg-wid:{Width};" : null,
            MinWidth.HasValue() ? $"--bit-dlg-mnw:{MinWidth};" : null,
            MaxWidth.HasValue() ? $"--bit-dlg-mxw:{MaxWidth};" : DefaultMaxWidth,
            Height.HasValue() ? $"--bit-dlg-hei:{Height};" : null,
            MinHeight.HasValue() ? $"--bit-dlg-mnh:{MinHeight};" : null,
            MaxHeight.HasValue() ? $"--bit-dlg-mxh:{MaxHeight};" : null);

        return size.HasValue() ? $"{size}{Styles?.Container}" : Styles?.Container;
    }

    // A Dialog is as wide as its content, and a message of two sentences is a good deal wider than a Dialog
    // has any business being: without a ceiling a confirmation spans a desktop screen and its message reads
    // as a single line the eye has to walk. The ceiling is the one the design system names, so the packaged
    // presets each keep the width of their own dialog (Fluent 2: 600px, Material: 560px, Cupertino: 270px).
    // It is capped at the area the Dialog is positioned in as well, so it can never be wider than the screen.
    //
    // The public --bit-Dialog-max-width moves that ceiling for every Dialog it reaches - set on :root, on an
    // ancestor or on the Style of one - while leaving the ones given a size of their own alone.
    //
    // It is emitted here rather than declared in the stylesheet so that it applies only where nothing else
    // has already decided how wide the Dialog is: a Dialog given a width of its own would otherwise be
    // squeezed back under this, and a full-width one is asking for the whole of the area by name.
    private string? DefaultMaxWidth => (Width.HasValue() || FullWidth || FullSize)
                                        ? null
                                        : "--bit-dlg-mxw:min(100%,var(--bit-Dialog-max-width,var(--bit-dlg-dmw)));";

    // An attribute selector rather than an id one, since an id is only a valid CSS identifier by accident:
    // a consumer-supplied Id can hold characters (a leading digit, a dot, a colon) that would make "#id"
    // parse as something else entirely.
    private string ContainerSelector => $"[id=\"{_ContainerId}\"]";

    // A window is dragged by its title bar: making the whole surface the handle costs the content underneath
    // it - text selection, pointer-driven fields, touch scrolling - for a gesture the header alone offers
    // just as well. The container is the handle only where there is no header to grab.
    private string GetDragElementSelector()
    {
        if (DragElementSelector.HasValue()) return DragElementSelector!;

        return HasHeader ? $"{ContainerSelector} > .bit-dlg-hdr" : ContainerSelector;
    }



    protected override async ValueTask DisposeAsync(bool disposing)
    {
        if (IsDisposed || disposing is false) return;

        // A Dialog that goes away while it is open still has to release whatever it took: the awaiter of
        // its showing, the focus trap, the drag handlers, and above all the scroll lock - a page left with
        // overflow:hidden on its body cannot be scrolled again without a reload.
        CompletePending(Result = null);

        if (_backButtonWatch is not null)
        {
            await _backButtonWatch.DisposeAsync();
        }

        try
        {
            await DisposeEscape();

            if (_internalIsOpen)
            {
                await DisposeFocusTrap();

                if (_dragElementSelectorOnSetup is not null)
                {
                    await _js.BitDragDropRemove(_ContainerId, _dragElementSelectorOnSetup);
                    _dragElementSelectorOnSetup = null;
                }

                await ToggleScroll(false);
            }

            if (_focusSaved)
            {
                _focusSaved = false;

                // The Dialog is going away rather than closing, so there is no telling whether handing the
                // focus back is what the page wants: the remembered element is only released here.
                await _js.BitUtilsForgetFocus(_ContainerId);
            }
        }
        catch (JSDisconnectedException) { } // we can ignore this exception here

        _dotnetObj?.Dispose();

        await base.DisposeAsync(disposing);
    }



    // The focus trap and the Escape handling find the root by its id.
    internal override bool _NeedsRootId => true;
}
