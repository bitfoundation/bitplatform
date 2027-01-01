using System.Diagnostics.CodeAnalysis;

namespace Bit.BlazorUI;

/// <summary>
/// BitNavPanel is a navigation component specialized to be rendered in a vertical panel.
/// </summary>
/// <remarks>
/// The panel wraps a <see cref="BitNav{TItem}"/> in the chrome a side navigation needs: a header with a logo
/// and the button that collapses the panel down to a rail of icons, a search box that filters the items as
/// they are typed, and a footer. Below <see cref="DrawerBreakpoint"/> it turns into an off-canvas drawer that
/// opens over the page with an overlay behind it, and closes on a click on that overlay, on the Escape key, on
/// a swipe towards the side it came from, and on the navigation of an item.
/// <br />
/// The drawer is a modal surface for as long as it covers the page: it reports itself as a dialog, holds the
/// page it covers from scrolling, takes the focus as it opens and keeps it from leaving, and hands it back to
/// whatever had it once it closes - each of which <see cref="NoScrollLock"/>, <see cref="NoFocusTrap"/> and
/// <see cref="NoRestoreFocus"/> give back, and none of which a panel with <see cref="NoOverlay"/> takes in
/// the first place.
/// </remarks>
public partial class BitNavPanel<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TItem> : BitComponentBase where TItem : class
{
    // The accessible names the panel falls back to. They are only ever read where the API offers no name of
    // its own (ToggleAriaLabel, SearchBoxPlaceholder), so a localized app overrides them through those.
    private const string DefaultLogoAriaLabel = "Home";
    private const string DefaultSearchAriaLabel = "Search";
    private const string DefaultPanelAriaLabel = "Navigation";
    private const string DefaultCloseAriaLabel = "Close the navigation panel";
    private const string DefaultExpandAriaLabel = "Expand the navigation panel";
    private const string DefaultCollapseAriaLabel = "Collapse the navigation panel";

    // The rail that expands while the keyboard is inside it collapses again a moment after the focus has
    // left, since the focus leaving one item and landing on the next arrives as two separate events: a
    // collapse applied to the first of them would flicker the rail shut and open again on every arrow key.
    private const int FOCUS_OUT_DELAY_MS = 250;

    // How far a finger may travel between touching the overlay and lifting off it for the touch to still be a tap,
    // in CSS pixels: about the slop the browsers give a tap before they take it for a drag.
    private const double OverlayTapSlop = 10;

    // Where the one finger on the overlay came down, or null once the touch is no tap (see HandleOverlayTouchEnd).
    private (double X, double Y)? _overlayTouch;
    // Bound to a receiver that is not the component: a touch that only notes where it began has nothing to render.
    private EventCallback<TouchEventArgs> _onOverlayTouchStart;

    private bool _isHovered;
    private bool _isDrawer;
    private bool _isFocused;
    private bool _screenChecked;
    // Whether the content of the panel has been rendered once (see _RendersContent), after which it stays.
    private bool _contentRendered;
    // Whether a method of the panel that acts on the nav has asked for the content of a drawer never opened (see GetNav).
    private bool _contentRequested;
    // Completed by the render that renders the content a method asked for, which that method waits for (see GetNavAsync).
    private TaskCompletionSource? _contentRendering;
    // Whether the browser has said, before the first render, that the screen is one the panel is a drawer on (see
    // IsDrawerAtStart). Only read until the media query reports the shape for itself.
    private bool _drawerAtStart;
    private int _focusOutToken;
    private bool _scrollLocked;
    private bool _focusTrapped;
    // The id the focus trap was set up under: the root is found by it, and it is torn down under the same id even
    // where the Id changed while it was up.
    private string? _focusTrapId;
    private bool _focusTaken;
    private decimal _diffXPanel;
    // Where the panel was last drawn by a swipe (see _SwipeOffset).
    private decimal _renderedSwipeOffset;
    private Task<bool>? _swipeRtl;
    private string? _searchText;
    private bool _focusOriginStored;
    // Set as the drawer closes on a link to a place in the page, which has just scrolled there: the focus is then handed
    // back without scrolling the page to what opened the drawer.
    private bool _keepScroll;
    private BitInPageHref? _inPageHref;
    private bool _focusSearchBoxPending;
    private BitNav<TItem>? _bitNavRef;
    private BitSearchBox? _searchBoxRef;
    // The items the search in place found, or null while there is none.
    private List<TItem>? _foundNavItems;
    // Whether the options have changed since the search last went through them (see OnOptionsChanged).
    private bool _optionsSearchPending;
    // Whether what the last search found is still to be drawn.
    private bool _foundUndrawn;
    // The options that have reported a change since the page (or the browser) last had its turn (see OnOptionEdited).
    private HashSet<TItem>? _editedOptions;
    // Which Escapes a part of the panel claimed first (see _OnEscapeVerdict), for the key handler. Made on first use,
    // so a panel disposed before it rendered never starts watching.
    private BitEscapeClaimWatch<BitNavPanel<TItem>>? _escapeWatch;
    // Only made for a panel with CloseOnBack, as its drawer first opens (see WatchBackButton).
    private BitBackButtonWatch? _backButtonWatch;



    [Inject] private IJSRuntime _js { get; set; } = default!;

    [Inject] private NavigationManager _navigationManager { get; set; } = default!;

    [Inject] private IServiceProvider _services { get; set; } = default!;



    // The scroller of the application shell the panel was declared inside of, cascaded by BitAppShell under
    // this name. What the drawer holds while it covers the page is whatever actually scrolls behind it,
    // which in a shell is the region the shell scrolls rather than the document.
    [CascadingParameter(Name = "BitAppShell.Container")]
    private ElementReference? AppShellContainer { get; set; }

    // The theme of an enclosing BitThemeProvider, whose breakpoints win over the stylesheet's ones: the media query the
    // panel renders reads them off it too, so the shape asked for before the first render is asked of the same scale.
    [CascadingParameter]
    private BitTheme? CascadingTheme { get; set; }

    /// <summary>
    /// Gets or sets the cascading parameters for the nav panel component.
    /// </summary>
    /// <remarks>
    /// This property receives its value from an ancestor component via Blazor's cascading parameter mechanism.
    /// <br />
    /// The intended use is to allow shared configuration or settings to be applied to multiple nav panel
    /// components through the <see cref="BitParams"/> component.
    /// </remarks>
    [CascadingParameter(Name = BitNavPanelParams.ParamName)]
    public BitNavPanelParams? CascadingParameters { get; set; }



    /// <summary>
    /// The accent color of the nav panel: it paints the background of the panel and of the hovered and the
    /// selected item.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public BitColor? Accent { get; set; }

    /// <summary>
    /// Expands all items on first render.
    /// </summary>
    [Parameter] public bool AllExpanded { get; set; }

    /// <summary>
    /// Moves the focus onto the search box of the drawer as it opens - or onto the first item of a panel
    /// without one - instead of onto the drawer itself, where a modal drawer puts it otherwise.
    /// It also moves the focus into a drawer that does not trap it (<see cref="NoFocusTrap"/>,
    /// <see cref="NoOverlay"/>), which takes none of its own.
    /// </summary>
    /// <remarks>
    /// Only the drawer takes the focus: on a wide screen the panel is a column that was on screen all along,
    /// and nothing opened for the keyboard to be moved into. The search box is left alone by default because
    /// focusing a text input opens the on-screen keyboard of a touch device over the drawer that just opened.
    /// </remarks>
    [Parameter] public bool AutoFocus { get; set; }

    /// <summary>
    /// Keeps the order of the options (what the arrow keys, Home, End and type-ahead walk), at every level of the tree, in
    /// sync with their markup order when options are added, removed or reordered after the first render, as an
    /// AuthorizeView does once it knows the user. Opt-in, since it reads the DOM order back after each change.
    /// </summary>
    [Parameter] public bool AutoReorderOptions { get; set; }

    /// <summary>
    /// The icon for the chevron-down element of each nav item.
    /// Takes precedence over <see cref="ChevronDownIconName"/> when both are set.
    /// Use this property to render icons from external libraries like FontAwesome, Material Icons, or Bootstrap Icons.
    /// For built-in Fluent UI icons, use <see cref="ChevronDownIconName"/> instead.
    /// </summary>
    [Parameter] public BitIconInfo? ChevronDownIcon { get; set; }

    /// <summary>
    /// The custom icon name of the chevron-down element of each nav item.
    /// </summary>
    [Parameter] public string? ChevronDownIconName { get; set; }

    /// <summary>
    /// The items of the nav panel as <see cref="BitNavOption"/> children, with <c>TItem="BitNavOption"</c>. They take the
    /// place of the <see cref="Items"/>, and the search box filters them the same way.
    /// </summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>
    /// Custom CSS classes for different parts of the nav panel.
    /// </summary>
    [Parameter, ResetClassBuilder] public BitNavPanelClassStyles? Classes { get; set; }

    /// <summary>
    /// The aria-label and the tooltip of the close button of the nav panel.
    /// </summary>
    [Parameter] public string? CloseAriaLabel { get; set; }

    /// <summary>
    /// The icon of the close button of the nav panel.
    /// Takes precedence over <see cref="CloseIconName"/> when both are set.
    /// </summary>
    [Parameter] public BitIconInfo? CloseIcon { get; set; }

    /// <summary>
    /// The name of the icon of the close button of the nav panel.
    /// </summary>
    [Parameter] public string? CloseIconName { get; set; }

    /// <summary>
    /// Closes the open drawer of a small screen instead of leaving the page when the user goes back - with the Back button of
    /// the browser, or the back button or gesture of a phone. It does nothing on a wide screen, where the panel is a column
    /// beside the page.
    /// </summary>
    /// <remarks>
    /// While it is open the drawer has an entry of its own in the browser's history, at the same url, which is what going
    /// back takes; closed any other way, it takes the entry out again. Where several surfaces are open, going back closes
    /// the last one opened. A surface opened over the drawer that holds the page without closing on Back itself (a message
    /// box, a BitModal without its CloseOnBack) keeps the press from closing the drawer under it: going back does nothing
    /// until it is closed, so set CloseOnBack on that one too. A menu, a dropdown or another popup opened from inside the
    /// drawer closes first, and the drawer with the next press.
    /// <br />
    /// Going back closes the drawer whether a search is in place or not, which stays as it is. Like every other gesture of
    /// the user, it does not close a disabled one: the drawer and the page then both stay.
    /// <br />
    /// A browser may skip an entry added before the user has touched the page, so a drawer opened as the page loads
    /// can still be left together with it.
    /// <br />
    /// In an app without an interactive Router (interactivity per page or component), bit.blazorui.js has to be loaded before
    /// Blazor's own script: Blazor's enhanced navigation otherwise fetches the page again each time the
    /// drawer closes. Lazily loaded scripts always come after it.
    /// </remarks>
    [Parameter] public bool CloseOnBack { get; set; }

    /// <summary>
    /// The default aria-label of the expand/collapse button of an expanded item of the nav.
    /// </summary>
    [Parameter] public string? CollapseAriaLabel { get; set; }

    /// <summary>
    /// The general color of the nav.
    /// </summary>
    [Parameter]
    public BitColor? Color { get; set; }

    /// <summary>
    /// The initially selected item of the nav in manual mode.
    /// </summary>
    [Parameter] public TItem? DefaultSelectedItem { get; set; }

    /// <summary>
    /// The screen width below which the panel turns into an off-canvas drawer opened by <see cref="IsOpen"/>.
    /// <see cref="BitNavPanelBreakpoint.Never"/> keeps it a column on every screen and
    /// <see cref="BitNavPanelBreakpoint.Always"/> makes it a drawer on every screen. The default is
    /// <see cref="BitNavPanelBreakpoint.Md"/>.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public BitNavPanelBreakpoint? DrawerBreakpoint { get; set; }

    /// <summary>
    /// The default aria-label of the expand/collapse button of a collapsed item of the nav.
    /// </summary>
    [Parameter] public string? ExpandAriaLabel { get; set; }

    /// <summary>
    /// Expands the toggled (rail) nav panel back to its full width while the pointer is over it.
    /// The panel widens in place, so the content beside it moves along with it.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool ExpandOnHover { get; set; }

    /// <summary>
    /// Renders the nav panel with fit-content width.
    /// </summary>
    /// <remarks>
    /// The width is then the items' rather than the panel's, and the items lose their text the moment the
    /// panel collapses into its rail - so this is the one mode whose toggle resizes the panel in a single
    /// step instead of travelling between the two widths.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public bool FitWidth { get; set; }

    /// <summary>
    /// The custom template to render as the footer of the nav panel.
    /// </summary>
    [Parameter] public RenderFragment? Footer { get; set; }

    /// <summary>
    /// Renders the nav panel with full (100%) width: it fills its container, its padding included, and
    /// ignores the <see cref="Width"/>.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool FullWidth { get; set; }

    /// <summary>
    /// The custom template to render as the header of the nav panel.
    /// Replacing the header also replaces the buttons it holds - the toggle button, and the close button of
    /// <see cref="ShowCloseButton"/> - so a custom header that wants either of them renders a control of its
    /// own that calls <see cref="Toggle"/> or <see cref="Close"/>.
    /// </summary>
    [Parameter] public RenderFragment? Header { get; set; }

    /// <summary>
    /// Used to customize how nav content inside the group header is rendered.
    /// </summary>
    [Parameter] public RenderFragment<TItem>? HeaderTemplate { get; set; }

    /// <summary>
    /// The render mode of the custom HeaderTemplate of the nav.
    /// </summary>
    [Parameter] public BitNavItemTemplateRenderMode HeaderTemplateRenderMode { get; set; }

    /// <summary>
    /// The title shown beside the logo in the header of the nav panel - typically the name of the app. It is
    /// part of the link of <see cref="IconNavUrl"/> and names it, and it is hidden in the rail together with the
    /// logo. Unlike <see cref="Header"/>, it keeps the built-in buttons of the header.
    /// </summary>
    [Parameter] public string? HeaderText { get; set; }

    /// <summary>
    /// Removes the toggle button.
    /// </summary>
    [Parameter] public bool HideToggle { get; set; }

    /// <summary>
    /// The accessible name of the logo in the header of the nav panel: the name of the link an
    /// <see cref="IconNavUrl"/> wraps it in, and the alternative text of the image otherwise.
    /// The panel falls back to <see cref="BitComponentBase.AriaLabel"/> and then to a built-in name, so set
    /// this whenever the name of the navigation landmark is not what the logo itself should be called. Beside a
    /// <see cref="HeaderText"/> the title is the name instead, and the logo is left unnamed.
    /// </summary>
    [Parameter] public string? IconAriaLabel { get; set; }

    /// <summary>
    /// Renders an anchor wrapping the icon (and the <see cref="HeaderText"/>) to navigate to the specified url.
    /// </summary>
    [Parameter] public string? IconNavUrl { get; set; }

    /// <summary>
    /// The icon url to show in the header of the nav panel.
    /// </summary>
    [Parameter] public string? IconUrl { get; set; }

    /// <summary>
    /// The width in px of the chevron, which the items without children keep as padding in its place so every text lines up.
    /// </summary>
    [Parameter] public int IndentPadding { get; set; } = 27;

    /// <summary>
    /// The indentation padding in px for items in reversed mode.
    /// </summary>
    [Parameter] public int IndentReversedPadding { get; set; } = 4;

    /// <summary>
    /// The indentation value in px for each level of depth of child item.
    /// </summary>
    [Parameter] public int IndentValue { get; set; } = 16;

    /// <summary>
    /// Determines if the nav panel is open while it is an off-canvas drawer (see <see cref="DrawerBreakpoint"/>).
    /// </summary>
    [Parameter, TwoWayBound, ResetClassBuilder]
    [CallOnSet(nameof(OnIsOpenSet))]
    public bool IsOpen { get; set; }

    /// <summary>
    /// A collection of items to display in the nav panel.
    /// </summary>
    [Parameter, CallOnSet(nameof(OnItemsSet))]
    public IList<TItem> Items { get; set; } = [];

    /// <summary>
    /// Used to render custom content at the end of every item, after its text and ahead of its badge, while the item
    /// keeps its default content. The SuffixTemplate of an item takes precedence over it, and the toggled panel, which
    /// is down to the icons of its items, keeps their badges alone.
    /// </summary>
    [Parameter] public RenderFragment<TItem>? ItemSuffixTemplate { get; set; }

    /// <summary>
    /// Used to customize how content inside each item is rendered.
    /// </summary>
    [Parameter] public RenderFragment<TItem>? ItemTemplate { get; set; }

    /// <summary>
    /// The render mode of the custom ItemTemplate.
    /// </summary>
    [Parameter] public BitNavItemTemplateRenderMode ItemTemplateRenderMode { get; set; }

    /// <summary>
    /// Names and selectors of the custom input type properties.
    /// </summary>
    [Parameter] public BitNavNameSelectors<TItem>? NameSelectors { get; set; }

    /// <summary>
    /// Custom CSS classes for different parts of the nav component of the nav panel.
    /// </summary>
    [Parameter] public BitNavClassStyles? NavClasses { get; set; }

    /// <summary>
    /// Determines the global URL matching behavior of the nav.
    /// </summary>
    [Parameter] public BitNavMatch? NavMatch { get; set; }

    /// <summary>
    /// Determines how the navigation will be handled.
    /// </summary>
    [Parameter] public BitNavMode NavMode { get; set; }

    /// <summary>
    /// Custom CSS styles for different parts of the nav component of the nav panel.
    /// </summary>
    [Parameter] public BitNavClassStyles? NavStyles { get; set; }

    /// <summary>
    /// Keeps the nav panel open when an item with a URL is clicked, instead of closing it.
    /// </summary>
    [Parameter] public bool NoAutoClose { get; set; }

    /// <summary>
    /// Keeps every item of the nav expanded and hides its collapse/expand buttons.
    /// </summary>
    [Parameter] public bool NoCollapse { get; set; }

    /// <summary>
    /// Stops the open drawer of a small screen from taking the focus as it opens and holding it inside itself.
    /// The focus is only ever held while the panel actually covers the page, which is the state its overlay
    /// is rendered in, so a panel with <see cref="NoOverlay"/> never holds it in the first place.
    /// </summary>
    [Parameter] public bool NoFocusTrap { get; set; }

    /// <summary>
    /// Renders the content of the drawer of a small screen while it is still closed, rather than the first time
    /// it opens.
    /// </summary>
    /// <remarks>
    /// Below <see cref="DrawerBreakpoint"/> the panel is a drawer nobody sees until it is opened, so by default the
    /// content of a drawer that has never been opened - the header, the search box, the nav and the footer - is left
    /// out until the drawer first opens, and kept from then on, so the start of the app does not build what is not on
    /// screen. That takes knowing the shape of the panel before its first render, which only a WebAssembly app can ask
    /// the browser synchronously (from the start with the bundled scripts, once the media query script is loaded with
    /// the lazy ones). Everywhere else - Server, Hybrid, the first page of a lazy-scripts app - the first render cannot
    /// tell a drawer from a column, and the content is rendered as before, since a column must never be drawn empty.
    /// A prerender and a static SSR page always render it, so the links are in the HTML that is sent.
    /// <br />
    /// The content is rendered at once, as if this were set, while the app listens to the selection the automatic
    /// <see cref="NavMode"/> reads off the current URL (<see cref="SelectedItemChanged"/>, <c>@bind-SelectedItem</c>,
    /// <see cref="OnSelectItem"/>), so it hears it as the app starts. A method that acts on the nav
    /// (<see cref="SelectItem"/>, <see cref="ExpandItem"/>, <see cref="IsItemExpanded"/>, ...) renders it the moment
    /// it is called.
    /// <br />
    /// So is the content of a panel with <see cref="BitNavOption"/> children, which only exist once they are rendered: a
    /// page that holds a reference to one can hand it to those methods whether the drawer has been opened or not.
    /// <br />
    /// Set it to <c>true</c> when the app reads any other navigation state before the drawer has ever been opened,
    /// such as the side effects of a template: a nav that is not rendered calls no template.
    /// </remarks>
    [Parameter] public bool NoLazyDrawer { get; set; }

    /// <summary>
    /// Removes the overlay that is rendered behind the open nav panel in small screens.
    /// Without it the drawer no longer covers the page: it stops holding the focus and the page behind it
    /// keeps scrolling.
    /// </summary>
    [Parameter] public bool NoOverlay { get; set; }

    /// <summary>
    /// Disables the padded mode of the nav panel.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool NoPad { get; set; }

    /// <summary>
    /// Stops the closing drawer of a small screen from handing the focus back to the element that had it
    /// when the drawer opened. Only ever read by a panel that took the focus in the first place: a modal drawer,
    /// or one with <see cref="AutoFocus"/>.
    /// </summary>
    [Parameter] public bool NoRestoreFocus { get; set; }

    /// <summary>
    /// The custom template for when the search result is empty, which takes the place of <see cref="NoResultsText"/>.
    /// </summary>
    [Parameter] public RenderFragment? NoResultsTemplate { get; set; }

    /// <summary>
    /// The custom message for when the search result is empty.
    /// Defaults to <see cref="BitStrings.NoResultsFound"/> of <see cref="BitStrings.Current"/>.
    /// </summary>
    [Parameter] public string? NoResultsText { get; set; }

    /// <summary>
    /// Lets the page behind the open drawer of a small screen keep scrolling.
    /// The page is only ever held while the panel actually covers it, which is the state its overlay is
    /// rendered in, so a panel with <see cref="NoOverlay"/> never holds it in the first place.
    /// </summary>
    [Parameter] public bool NoScrollLock { get; set; }

    /// <summary>
    /// Removes the search box from the nav panel.
    /// </summary>
    [Parameter] public bool NoSearchBox { get; set; }

    /// <summary>
    /// Disables the swipe gesture that closes the open nav panel in small screens.
    /// </summary>
    [Parameter] public bool NoSwipe { get; set; }

    /// <summary>
    /// Disables the toggle feature of the nav panel.
    /// </summary>
    [Parameter] public bool NoToggle { get; set; }

    /// <summary>
    /// Event fired up when an item is clicked.
    /// </summary>
    [Parameter] public EventCallback<TItem> OnItemClick { get; set; }

    /// <summary>
    /// Callback invoked when a group header is clicked and Expanded or Collapse.
    /// </summary>
    [Parameter] public EventCallback<TItem> OnItemToggle { get; set; }

    /// <summary>
    /// Callback invoked when the search text of the nav panel changes.
    /// </summary>
    [Parameter] public EventCallback<string?> OnSearch { get; set; }

    /// <summary>
    /// Callback invoked when an item is selected.
    /// </summary>
    [Parameter] public EventCallback<TItem> OnSelectItem { get; set; }

    /// <summary>
    /// Alias of <see cref="ChildContent"/>.
    /// </summary>
    [Parameter] public RenderFragment? Options { get; set; }

    /// <summary>
    /// The edge the off-canvas drawer of a small screen comes from, and the side it is docked to while it
    /// is open. Start and End are the honoured values; they are the logical edges, so they follow the reading
    /// direction. It defaults to Start.
    /// It has no effect on a wide screen, where the panel is a column in the normal flow of the page.
    /// </summary>
    /// <remarks>
    /// Every other value (Top, Bottom, Left, Right, Center and the two combined values) names no edge the
    /// drawer is docked to and renders the default Start.
    /// </remarks>
    [Parameter, ResetClassBuilder]
    public BitPlacement? Placement { get; set; }

    /// <summary>
    /// The way to render nav items.
    /// </summary>
    [Parameter] public BitNavRenderType RenderType { get; set; }

    /// <summary>
    /// Enables recalling the select events when the same item is selected.
    /// </summary>
    [Parameter] public bool Reselectable { get; set; }

    /// <summary>
    /// Reverses the location of the expander chevron.
    /// </summary>
    [Parameter] public bool ReversedChevron { get; set; }

    /// <summary>
    /// Builds the text that the screen reader announces through the live region of the nav panel whenever the
    /// search filters the items, in place of the built-in English announcement. The argument is the number of
    /// items the search matched. Returning null or an empty string announces nothing.
    /// </summary>
    [Parameter] public Func<int, string?>? SearchAnnouncementProvider { get; set; }

    /// <summary>
    /// Custom CSS classes for different parts of the search box of the nav panel.
    /// </summary>
    [Parameter] public BitSearchBoxClassStyles? SearchBoxClasses { get; set; }

    /// <summary>
    /// The placeholder of the input element of the search box of the nav panel.
    /// </summary>
    [Parameter] public string? SearchBoxPlaceholder { get; set; }

    /// <summary>
    /// Custom CSS styles for different parts of the search box of the nav panel.
    /// </summary>
    [Parameter] public BitSearchBoxClassStyles? SearchBoxStyles { get; set; }

    /// <summary>
    /// The debounce time in milliseconds of the search box of the nav panel.
    /// </summary>
    [Parameter] public int SearchDebounceTime { get; set; } = 500;

    /// <summary>
    /// The custom function to decide whether an item matches a search term, replacing the default matching
    /// over the text, the description and the data of an item.
    /// </summary>
    [Parameter] public Func<TItem, string, bool>? SearchFilter { get; set; }

    /// <summary>
    /// The icon of the button that the collapsed (rail) nav panel shows in place of its search box.
    /// Takes precedence over <see cref="SearchIconName"/> when both are set.
    /// </summary>
    [Parameter] public BitIconInfo? SearchIcon { get; set; }

    /// <summary>
    /// The name of the icon of the button that the collapsed (rail) nav panel shows in place of its search
    /// box.
    /// </summary>
    [Parameter] public string? SearchIconName { get; set; }

    /// <summary>
    /// The search text of the nav panel that filters its items.
    /// </summary>
    [Parameter, TwoWayBound, CallOnSet(nameof(OnSearchTextSet))]
    public string? SearchText { get; set; }

    /// <summary>
    /// The selected item of the nav in manual mode.
    /// </summary>
    [Parameter, TwoWayBound]
    public TItem? SelectedItem { get; set; }

    /// <summary>
    /// Renders a close button in the header of the nav panel, on the screens the panel is an off-canvas
    /// drawer on. It is the control the toggle button is not there: the toggle collapses a permanent panel
    /// into a rail, which a drawer that is either open or gone has no state for, and a drawer that is only
    /// dismissed by its overlay, the Escape key or a swipe offers a touch user nothing to aim at.
    /// </summary>
    [Parameter] public bool ShowCloseButton { get; set; }

    /// <summary>
    /// Enables the single-expand mode in the BitNav.
    /// </summary>
    [Parameter] public bool SingleExpand { get; set; }

    /// <summary>
    /// The size of the nav items.
    /// </summary>
    [Parameter] public BitSize? Size { get; set; }

    /// <summary>
    /// Pins the two ends of the nav panel - the header with its search box, and the footer - in place and
    /// scrolls only the items between them, instead of scrolling the whole panel as one.
    /// </summary>
    [Parameter, ResetClassBuilder]
    public bool StickyEnds { get; set; }

    /// <summary>
    /// Custom CSS styles for different parts of the nav panel.
    /// </summary>
    [Parameter, ResetStyleBuilder] public BitNavPanelClassStyles? Styles { get; set; }

    /// <summary>
    /// The aria-label of the toggle button of the nav panel.
    /// </summary>
    [Parameter] public string? ToggleAriaLabel { get; set; }

    /// <summary>
    /// Determines if the nav panel is in the toggled state.
    /// </summary>
    [Parameter, TwoWayBound]
    public bool Toggled { get; set; }

    /// <summary>
    /// The width of the nav panel in px in its toggled (rail) state.
    /// </summary>
    [Parameter, ResetStyleBuilder]
    public int ToggledWidth { get; set; }

    /// <summary>
    /// The icon of the toggle button of the nav panel.
    /// Takes precedence over <see cref="ToggleIconName"/> when both are set.
    /// </summary>
    [Parameter] public BitIconInfo? ToggleIcon { get; set; }

    /// <summary>
    /// The name of the icon of the toggle button of the nav panel.
    /// </summary>
    [Parameter] public string? ToggleIconName { get; set; }

    /// <summary>
    /// The top CSS property value of the root element of the nav panel in px.
    /// </summary>
    /// <remarks>
    /// The height of the column already leaves out the safe area at the top of the screen, but the column sticks at the very
    /// top. On a page that scrolls the window itself with viewport-fit=cover and has no BitAppShell, leave Top unset and set
    /// <c>Style="top:var(--bit-env-inset-top)"</c> to keep the column below the status bar.
    /// </remarks>
    [Parameter, ResetStyleBuilder]
    public int Top { get; set; }

    /// <summary>
    /// The width of the nav panel in px. It is ignored in the FitWidth and FullWidth modes.
    /// </summary>
    [Parameter, ResetStyleBuilder]
    public int Width { get; set; }



    /// <summary>
    /// Clears the search text of the nav panel, so the whole list of items is shown again.
    /// Nothing happens when there is no search in place.
    /// </summary>
    public async Task ClearSearch()
    {
        if (_searchText.HasNoValue() && SearchText.HasNoValue()) return;

        _searchText = null;

        await AssignSearchText(null);

        SearchNavItems(null);

        await OnSearch.InvokeAsync(null);

        StateHasChanged();
    }

    /// <summary>
    /// Closes the nav panel.
    /// </summary>
    public async Task Close()
    {
        await AssignIsOpen(false);
    }

    /// <summary>
    /// Collapses all items of the nav.
    /// </summary>
    public void CollapseAll()
    {
        if (GetNav() is { } nav)
        {
            nav.CollapseAll();
            return;
        }

        _ = WithNavAsync(static nav => nav.CollapseAll());
    }

    /// <summary>
    /// Collapses an item of the nav, and does nothing when it is already collapsed.
    /// </summary>
    public async Task CollapseItem(TItem item)
    {
        if (await GetNavAsync() is { } nav) await nav.CollapseItem(item);
    }

    /// <summary>
    /// Expands all items of the nav in non-SingleExpand mode.
    /// </summary>
    public void ExpandAll()
    {
        if (GetNav() is { } nav)
        {
            nav.ExpandAll();
            return;
        }

        _ = WithNavAsync(static nav => nav.ExpandAll());
    }

    /// <summary>
    /// Expands an item of the nav, and does nothing when it is already expanded.
    /// </summary>
    public async Task ExpandItem(TItem item)
    {
        if (await GetNavAsync() is { } nav) await nav.ExpandItem(item);
    }

    /// <summary>
    /// Moves the focus to an item of the nav, opening the branches it is nested in when it is not rendered yet.
    /// </summary>
    public async ValueTask FocusItem(TItem item)
    {
        if (await GetNavAsync() is not { } nav) return;

        // The end of a search the same handler asked for (ClearSearch) brings the item back on screen with the render after
        // it, and nothing hidden takes the focus. A prerender has no render to wait for, and no focus to move.
        if (_foundUndrawn && IsRendered && IsDisposed is false)
        {
            StateHasChanged();

            await (_contentRendering ??= new(TaskCreationOptions.RunContinuationsAsynchronously)).Task;

            if (IsDisposed) return;
        }

        await nav.FocusItem(item);
    }

    /// <summary>
    /// Moves the focus to the search box of the nav panel, opening the panel out of its toggled state first
    /// when the search box is not on screen.
    /// </summary>
    public async Task FocusSearchBox()
    {
        if (NoSearchBox) return;

        // The state the markup renders rather than the parameter behind it: a rail that is currently expanded
        // over its neighbours (ExpandOnHover) already shows the search box, and un-toggling it for good is not
        // what asking for the focus asked for.
        if (_Toggled)
        {
            await ToggleForSearch();
            return;
        }

        if (_searchBoxRef is null) return;

        await _searchBoxRef.FocusAsync();
    }

    /// <summary>
    /// Whether an item of the nav is currently expanded.
    /// </summary>
    /// <remarks>
    /// The nav of a drawer never opened is rendered by this call (see <see cref="NoLazyDrawer"/>), which answers at
    /// once unless the panel is in the middle of a render - called from the markup of a page, say - where it is false
    /// until that render is over.
    /// </remarks>
    public bool IsItemExpanded(TItem item) => GetNav()?.IsItemExpanded(item) is true;

    /// <summary>
    /// Opens the nav panel.
    /// </summary>
    public async Task Open()
    {
        await AssignIsOpen(true);
    }

    /// <summary>
    /// Selects an item of the nav programmatically, exactly like a click on that item would in the manual mode.
    /// </summary>
    public async Task SelectItem(TItem? item)
    {
        if (await GetNavAsync() is { } nav) await nav.SelectItem(item);
    }

    /// <summary>
    /// Toggles the nav panel if possible.
    /// </summary>
    public async Task Toggle()
    {
        await ToggleNavPanel();
    }

    /// <summary>
    /// Toggles an item of the nav.
    /// </summary>
    public async Task ToggleItem(TItem item)
    {
        if (await GetNavAsync() is { } nav) await nav.ToggleItem(item);
    }



    /// <summary>
    /// Sent by the browser as each Escape goes down inside the panel while its root claims the key, ahead of the
    /// keydown Blazor then dispatches, with whether a part of the panel claimed it first - the search box emptying its
    /// own text - so the key handler that runs next leaves that press alone.
    /// <br />
    /// <strong>This method is intended for internal use and should not be called directly.</strong>
    /// </summary>
    [JSInvokable("OnEscapeVerdict")]
    public void _OnEscapeVerdict(bool foreign)
    {
        EscapeWatch.SetVerdict(foreign);
    }



    protected override string RootElementClass => "bit-npn";

    protected override void RegisterCssClasses() => ClassBuilder.Register(BuildCssClasses);

    private void BuildCssClasses(BitCssParts parts)
    {
        parts.Add(Classes?.Root);

        parts.Add(FitWidth, "bit-npn-fiw");
        parts.Add(FullWidth, "bit-npn-fuw");

        parts.Add(IsOpen is false, "bit-npn-cls");
        parts.Add(NoPad, "bit-npn-npd");
        parts.Add(ExpandOnHover, "bit-npn-eoh");
        parts.Add(Placement is BitPlacement.End, "bit-npn-end");
        parts.Add(StickyEnds, "bit-npn-ste");
        parts.Add(_ShapeClass);

        parts.Add(Accent switch
        {
            BitColor.Primary => "bit-nav-apri",
            BitColor.Secondary => "bit-nav-asec",
            BitColor.Tertiary => "bit-nav-ater",
            BitColor.Info => "bit-nav-ainf",
            BitColor.Success => "bit-nav-asuc",
            BitColor.Warning => "bit-nav-awrn",
            BitColor.SevereWarning => "bit-nav-aswr",
            BitColor.Error => "bit-nav-aerr",
            BitColor.PrimaryBackground => "bit-nav-apbg",
            BitColor.SecondaryBackground => "bit-nav-asbg",
            BitColor.TertiaryBackground => "bit-nav-atbg",
            BitColor.PrimaryForeground => "bit-nav-apfg",
            BitColor.SecondaryForeground => "bit-nav-asfg",
            BitColor.TertiaryForeground => "bit-nav-atfg",
            BitColor.PrimaryBorder => "bit-nav-apbr",
            BitColor.SecondaryBorder => "bit-nav-asbr",
            BitColor.TertiaryBorder => "bit-nav-atbr",
            _ => string.Empty,
        });
    }

    protected override void RegisterCssStyles() => StyleBuilder.Register(BuildCssStyle);

    private void BuildCssStyle(BitCssParts parts)
    {
        parts.Add(Styles?.Root);
        if (Top > 0)
        {
            parts.Add($"top:{Top}px;height:calc(var(--bit-env-height-avl) - {Top}px)");
        }
        // The widths travel as custom properties instead of as a width declaration, so the stylesheet stays
        // the one deciding which of them applies to the current state (rail, padded, small screen, ...).
        if (Width > 0)
        {
            parts.Add($"--bit-npn-w:{Width}px");
        }

        if (ToggledWidth > 0)
        {
            parts.Add($"--bit-npn-tw:{ToggledWidth}px");
        }
    }

    protected override async Task OnInitializedAsync()
    {
        _onOverlayTouchStart = EventCallback.Factory.Create<TouchEventArgs>(new object(), HandleOverlayTouchStart);

        _searchText = SearchText;

        SearchNavItems(_searchText);

        // The nav reads its own DefaultSelectedItem only while nothing has assigned its SelectedItem, and the
        // panel always hands it one (it two-way binds the selection through), so the initial selection is
        // resolved here instead, where the two parameters of the panel are the ones being read.
        // The automatic mode has no initial selection of its own to make: the current URL is what decides
        // there, and seeding a selection would light up an item the page is not on.
        // This runs before OnParametersSet applies the cascade, so the one parameter of it read here - the
        // NavMode - is resolved on the spot rather than by applying the whole cascade a second time.
        var navMode = CascadingParameters?.NavMode is { } cascadedNavMode && HasNotBeenSet(nameof(NavMode)) ? cascadedNavMode : NavMode;

        if (navMode is BitNavMode.Manual && SelectedItem is null && DefaultSelectedItem is not null)
        {
            await AssignSelectedItem(DefaultSelectedItem);
        }

        await base.OnInitializedAsync();
    }

    protected override void OnParametersSet()
    {
        // The cascade is applied before anything reads the parameters it may fill in.
        CascadingParameters?.UpdateParameters(this);

        // The two breakpoints that decide the shape on every screen need no media query to find it out, so the
        // shape is known right away and nothing waiting for it has to wait for the browser.
        if (_ScreenQuery is null)
        {
            var isDrawer = DrawerBreakpoint is BitNavPanelBreakpoint.Always;

            // The shape is a class of the root, so a shape that changes here rebuilds it.
            if (_screenChecked is false || _isDrawer != isDrawer)
            {
                ClassBuilder.Reset();
            }

            _isDrawer = isDrawer;
            _screenChecked = true;
        }

        // A drag under way is let go of: the swipe trap that would have reported its end is turned off.
        if (Disabled || NoSwipe) _diffXPanel = 0;

        // Asked before the first render, which is the one it decides (see _RendersContent).
        if (IsRendered is false)
        {
            _drawerAtStart = IsDrawerAtStart();
        }

        _editedOptions?.Clear();

        // Only the page can have reordered its options, which registers nothing the nav would see.
        if (AutoReorderOptions) _bitNavRef?.FlagOptionsOrder();

        // The Items collection is re-read here rather than only when the parameter is assigned a new
        // instance, so a collection that is mutated in place (an item appended to the same list) reaches
        // the filtered list a search is showing as well.
        if (_searchText.HasValue())
        {
            SearchNavItems(_searchText);
        }

        base.OnParametersSet();
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        _editedOptions?.Clear();

        // The content a method of the panel asked for is in place, and with it the nav (and the items) that method acts on.
        if (_contentRendered && _foundUndrawn is false && _contentRendering is { } contentRendering)
        {
            _contentRendering = null;
            contentRendering.TrySetResult();
        }

        WatchBackButton();

        // Everything the drawer of a small screen holds while it covers the page - the page it stops from
        // scrolling, the focus it keeps inside itself - is taken and handed back here rather than at the
        // moment a single parameter changes: whether the panel covers the page at all is decided by three
        // of them together (the screen, the open state and the overlay), and each step of it does nothing
        // unless it is the one that has actually changed.
        // It runs before the two focus moves below: the element the focus is handed back to on the way out
        // is the one that had it on the way in, which is no longer true once the panel has taken it.
        await UpdateModalState();

        if (firstRender && IsDisposed is false)
        {
            // The root hears every key pressed inside the panel, so the browser tells it which Escapes a part of it
            // claimed first (see _OnEscapeVerdict, Utils.watchEscapeClaim).
            await EscapeWatch.WatchAsync(RootElement);
        }

        // The search box only exists once the panel has left its toggled state, so the focus is moved in the
        // render that brought it back rather than after a guessed delay.
        if (_focusSearchBoxPending && _searchBoxRef is not null)
        {
            _focusSearchBoxPending = false;

            await ElementReferenceExtensions.FocusSafelyAsync(_searchBoxRef.FocusAsync);
        }

        // The panel that has just become an open drawer takes the focus with it, so the keyboard lands in the
        // drawer that covers the page rather than on the page behind it - whether IsOpen opened it, or a screen
        // that shrank (or a DrawerBreakpoint that changed) turned an open column into one. Only the drawer does:
        // on a wide screen the panel is a column that was on screen all along, and nothing opened for the focus
        // to be moved into - which is also why nothing is recorded there to hand the focus back to.
        // The move waits for the browser to report which of the two shapes the panel has, since the first
        // render of the panel happens before the media query has answered for the first time.
        if (_screenChecked)
        {
            var takesFocus = _isDrawer && IsOpen && (AutoFocus || _IsTrappingDrawer);
            var tookFocus = _focusTaken;

            _focusTaken = takesFocus;

            if (takesFocus && tookFocus is false)
            {
                await FocusOnOpen();
            }
        }

        await base.OnAfterRenderAsync(firstRender);
    }



    private async Task HandleNavItemClick(TItem item)
    {
        await OnItemClick.InvokeAsync(item);

        await CloseOnItem(item);
    }

    // What a click on an item does to the panel, one on the item of the current page included: that page is what the user
    // wants to see, and where no interactive router is told of the navigation the item is selected before the click gets here.
    private async Task CloseOnItem(TItem item)
    {
        // An item without a URL navigates nowhere: it only expands its children, so the panel stays open and
        // the search that led to it stays in place.
        if (_bitNavRef?.GetUrl(item).HasNoValue() is true) return;

        await ClearSearch();

        if (NoAutoClose) return;

        _keepScroll = BitNavUrlMatcher.LeadsInPage(_bitNavRef?.GetUrl(item), _navigationManager);

        await ClosePanel();

        // A page that holds the panel open leaves nothing to hand back yet.
        if (IsOpen) _keepScroll = false;

        // The history entry is given up ahead of the render, so the navigation of the item finds none to move to its page.
        WatchBackButton();
    }

    // An in-page href names the page it is on (see BitInPageHref), any other one is rendered as it is.
    private string? ResolveHref(string? href)
        => BitInPageHref.IsInPage(href) ? (_inPageHref ??= new(_navigationManager, () => InvokeAsync(StateHasChanged))).Resolve(href!) : href;

    private Task HandleSelectedItemChanged(TItem? item) => AssignSelectedItem(item);

    // Where the focus goes as the drawer opens. AutoFocus puts it on the search box, the first thing in the panel,
    // and on the first item of a panel without one on screen.
    // A modal drawer that kept the focus where it was would claim the page behind it is inert while the keyboard
    // is still on that page: the focus trap only wraps a Tab pressed inside it, and the Escape that closes it is
    // only heard there too. So short of the search box, the drawer takes the focus onto itself first - its dialog
    // role and name are announced - and only then hands it on to the item: the nav reports nothing about whether
    // that item took it (a disabled one, a static group header or a templated row may not), so the drawer has
    // to be holding it already whatever happens next.
    // Whatever it goes to can have left the page meanwhile, with the drawer: there is nothing to focus then.
    private async Task FocusOnOpen()
    {
        if (AutoFocus && NoSearchBox is false && _Toggled is false && _searchBoxRef is not null)
        {
            await ElementReferenceExtensions.FocusSafelyAsync(_searchBoxRef.FocusAsync);
            return;
        }

        if (_IsTrappingDrawer)
        {
            await RootElement.FocusSafelyAsync(preventScroll: true);
        }

        if (AutoFocus && _bitNavRef is not null && _ShownNavItems.Count > 0)
        {
            var nav = _bitNavRef;
            var item = _ShownNavItems[0];
            await ElementReferenceExtensions.FocusSafelyAsync(() => nav.FocusItem(item));
        }
    }

    private async Task ClosePanel()
    {
        await AssignIsOpen(false);
    }

    // However the drawer closes, in the middle of a drag too, it opens where it belongs the next time.
    private void OnIsOpenSet() => _diffXPanel = 0;

    private async Task HandleOverlayClick()
    {
        if (Disabled) return;

        await ClosePanel();
    }

    private void HandleOverlayTouchStart(TouchEventArgs e)
    {
        _overlayTouch = e.Touches.Length == 1 && e.ChangedTouches.Length > 0
            ? (e.ChangedTouches[0].ClientX, e.ChangedTouches[0].ClientY)
            : null;
    }

    // Only a touch that is a tap closes the panel, which is all that ever made a click before: one finger, lifted where
    // it came down. A touchend also ends a drag, a scroll attempt or a pinch begun on the overlay, none of which did.
    private async Task HandleOverlayTouchEnd(TouchEventArgs e)
    {
        if (_overlayTouch is not { } start) return;

        // A finger still down is a gesture of more than one, which no lift of one of them turns into a tap.
        if (e.Touches.Length > 0 || e.ChangedTouches.Length == 0)
        {
            _overlayTouch = null;
            return;
        }

        _overlayTouch = null;

        var end = e.ChangedTouches[0];

        if (Math.Abs(end.ClientX - start.X) > OverlayTapSlop || Math.Abs(end.ClientY - start.Y) > OverlayTapSlop) return;

        await HandleOverlayClick();
    }

    private async Task HandleOnKeyDown(KeyboardEventArgs e)
    {
        if (Disabled) return;
        // Only the plain key, the one the root claims (_EscapeClaim): an Escape with a modifier is left to the
        // surface the panel sits in, and neither empties the search nor closes the drawer.
        if (e.IsPlainEscape() is false) return;

        // One Escape does one thing: a press a part of the panel claimed first (the search box, emptying its own
        // text) is that part's, so it neither empties the search a second time nor closes the drawer as well. The
        // verdict is read once, so it never outlives the press it was given for.
        if (EscapeWatch.TakeForeign()) return;

        // The first Escape empties an active search - which is what the search box does on its own when the
        // focus is in it, and what the key is expected to do from anywhere else in the panel - and only the
        // next one closes the panel, exactly like a filtered list inside any other dismissible surface.
        if (_searchText.HasValue())
        {
            await ClearSearch();
            return;
        }

        if (_ClosesOnEscape is false) return;

        await ClosePanel();
    }

    // Whether an Escape with no search to empty closes the panel, read by HandleOnKeyDown and _EscapeClaim alike.
    // Only the open drawer of a small screen is dismissed by the key: the column of a wide one is not a surface
    // over the page, and closing it there would flip the open state - and report it - with nothing on screen to
    // show for it.
    private bool _ClosesOnEscape => IsOpen && _isDrawer;

    // What marks the panel as one of the surfaces of the page (data-bit-surface, see Utils.SURFACES): one whose drawer covers
    // the page, or closes on Back. The script stacks them in the order they were opened, which tells what is over what.
    // The mark stays for as long as the panel is open, whatever shape it has: a drawer that is a column for a while (a tablet
    // turned over and back) has not been opened anew. Meanwhile it is idle, as is one that is not on the screen, or that a
    // Disabled panel leaves without an overlay, which holds nothing back. A closed drawer keeps the mark too, and is inert,
    // as the other surfaces are.
    private string? _SurfaceMark
    {
        get
        {
            if (CloseOnBack is false && NoOverlay) return null;
            if (IsOpen is false && _isDrawer is false) return null;

            var covers = _isDrawer && Visibility is BitVisibility.Visible && (CloseOnBack || Disabled is false);

            return covers ? string.Empty : "idle";
        }
    }

    // Whether going back closes the panel, which is the open drawer's alone too.
    private bool _ClosesOnBack => CloseOnBack && IsOpen && _isDrawer && Visibility is BitVisibility.Visible;

    // The element the script finds the drawer by. An id of its own, since the Id of the root can change while it is open.
    private string? _ContentId => CloseOnBack ? $"BitNavPanel-{UniqueId}-content" : null;

    // Never waited for: the steps of opening are the ones the user is looking at.
    private void WatchBackButton()
    {
        var wanted = _ClosesOnBack && IsDisposed is false;

        if (_backButtonWatch is null)
        {
            if (wanted is false) return;

            _backButtonWatch = new(_js, _services, _ContentId!, HandleOnBack, DispatchExceptionAsync);
        }

        _ = _backButtonWatch.SetAsync(wanted);
    }

    // Answers whether the drawer closed, null when there was none that closes on Back any more: while it has not, the page is
    // not left either.
    private async Task<bool?> HandleOnBack()
    {
        if (IsDisposed || _ClosesOnBack is false) return null;

        if (Disabled) return false;

        await ClosePanel();

        if (IsDisposed) return true;

        await InvokeAsync(StateHasChanged);

        return IsOpen is false;
    }

    // When HandleOnKeyDown acts on Escape, written onto the root for Utils.claimEscape: read off the same state it
    // decides on - an active search, which the press empties, or else the open drawer, which it closes - so a
    // surface the panel sits in (a dialog, a BitPanel) closes on neither press. The root hears every key pressed
    // inside the panel; a part of it that acts on the key itself (the search box, emptying its own text) claims
    // it first. A column with no search to empty leaves the key alone.
    private string? _EscapeClaim => Disabled is false && (_searchText.HasValue() || _ClosesOnEscape) ? "claim" : null;

    // The attributes of the root element: the ones the caller passed, plus the listeners of the panel itself.
    // Those are added to the splatted set rather than written out beside it in the markup, where an attribute
    // of the same name silently replaces the caller's - so a panel handed an onkeydown of its own still closes
    // on Escape, and still runs the handler it was given.
    // The hover listeners are only added in the mode that reads them, since an attached handler re-renders the
    // whole panel every time the pointer enters or leaves it, whether it changes anything or not.
    private Dictionary<string, object> GetRootAttributes()
    {
        Dictionary<string, object> attributes = new(HtmlAttributes);

        AddRootHandler<KeyboardEventArgs>(attributes, "onkeydown", HandleOnKeyDown);

        if (ExpandOnHover)
        {
            AddRootHandler<MouseEventArgs>(attributes, "onmouseenter", _ => { _isHovered = true; return Task.CompletedTask; });
            AddRootHandler<MouseEventArgs>(attributes, "onmouseleave", _ => { _isHovered = false; return Task.CompletedTask; });
            // The keyboard reaches the rail the way the pointer does: an item that takes the focus opens the
            // panel it sits in, otherwise the text of the items would be readable by pointer only.
            AddRootHandler<FocusEventArgs>(attributes, "onfocusin", _ => { _isFocused = true; return Task.CompletedTask; });
            AddRootHandler<FocusEventArgs>(attributes, "onfocusout", _ => HandleOnFocusOut());
        }

        return attributes;
    }

    // Adds a listener of the panel's own without dropping one the caller splatted under the same name: both
    // run, the panel's first, so nothing the panel does for itself can be turned off by accident.
    private void AddRootHandler<T>(Dictionary<string, object> attributes, string name, Func<T, Task> handler)
    {
        attributes.TryGetValue(name, out var splatted);

        attributes[name] = EventCallback.Factory.Create<T>(this, async (T args) =>
        {
            await handler(args);

            switch (splatted)
            {
                case EventCallback<T> callback: await callback.InvokeAsync(args); break;
                case EventCallback callback: await callback.InvokeAsync(args); break;
                case Func<T, Task> func: await func(args); break;
                case Action<T> action: action(args); break;
                case Action action: action(); break;
            }
        });
    }

    // The focus leaving an item and landing on the next one arrives as two events, in that order, so the
    // collapse waits to see whether anything inside the panel has taken the focus in the meantime.
    private async Task HandleOnFocusOut()
    {
        var token = ++_focusOutToken;

        await Task.Delay(FOCUS_OUT_DELAY_MS);

        if (IsDisposed || token != _focusOutToken) return;

        try
        {
            // The delay above leaves the renderer's thread behind, so the state change is handed back to it
            // rather than applied from whichever thread the timer completed on. A component torn down while
            // the delay was running has no renderer to hand it back to, and nothing left to render either.
            await InvokeAsync(() =>
            {
                _isFocused = false;

                StateHasChanged();
            });
        }
        catch (ObjectDisposedException) { } // we can ignore this exception here
    }

    private async Task ToggleNavPanel()
    {
        if (NoToggle) return;

        if (await AssignToggled(!Toggled) is false) return;

        if (Toggled)
        {
            // The pointer that clicked the toggle button is still over the panel, and the focus is still on
            // the button itself - which is inside it - so a rail that expands on either of them would open
            // again in the same frame and the click would look like it did nothing. Both are let go of here
            // instead: the next pointer that enters the rail, and the next element inside it that takes the
            // focus, expand it again.
            _isHovered = false;
            _isFocused = false;

            // A rail has no room for a search box, so the panel that collapses into one drops the search it
            // was showing instead of keeping a filtered list the user can no longer see the reason for.
            await ClearSearch();
        }
    }

    private async Task ToggleForSearch()
    {
        if (await AssignToggled(false) is false) return;

        _focusSearchBoxPending = true;
    }

    private async Task HandleSearchChange(string? searchText)
    {
        _searchText = searchText;

        await AssignSearchText(searchText);

        SearchNavItems(searchText);

        await OnSearch.InvokeAsync(searchText);
    }

    private void OnSearchTextSet()
    {
        _searchText = SearchText;

        SearchNavItems(_searchText);
    }

    // Reduces the items to the ones the search text points at: an item that matches keeps the whole branch
    // under it, so the items it groups stay reachable and no descendant of a match is listed a second time
    // on its own.
    private void SearchNavItems(string? searchText)
    {
        _foundUndrawn = true;
        _optionsSearchPending = false;

        _foundNavItems = FindNavItems(searchText);

        _bitNavRef?.FilterItems(_FiltersInPlace ? _foundNavItems : null, _NavItems);
    }

    private List<TItem>? FindNavItems(string? searchText)
    {
        if (searchText.HasNoValue() || _bitNavRef is null) return null;

        var terms = searchText!.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (terms.Length == 0) return null;

        List<TItem> result = [];

        Collect(_NavItems);

        return result;

        void Collect(IList<TItem> list)
        {
            foreach (var item in list)
            {
                if (IsSearchMatch(item, terms))
                {
                    result.Add(item);
                    continue;
                }

                Collect(_bitNavRef!.GetChildItems(item));
            }
        }
    }

    // What the live region announces once a search has filtered the list: how many items it matched, or
    // nothing at all while there is no search in place.
    private string? GetSearchAnnouncement()
    {
        if (_searchText.HasNoValue()) return null;

        var count = _ShownNavItems.Count;

        if (SearchAnnouncementProvider is not null) return SearchAnnouncementProvider(count);

        return count switch
        {
            0 => "No item found.",
            1 => "1 item found.",
            _ => $"{count} items found."
        };
    }

    private bool IsSearchMatch(TItem item, string[] terms)
    {
        // Every word of the search term has to be somewhere in the item, which is what narrows the list as
        // more of them are typed. Matching any one of them would widen it with every keystroke instead.
        if (SearchFilter is not null)
        {
            return terms.All(t => SearchFilter(item, t));
        }

        var haystack = $"{_bitNavRef!.GetText(item)} {_bitNavRef.GetDescription(item)} {_bitNavRef.GetData(item)}";

        return terms.All(t => haystack.Contains(t, StringComparison.InvariantCultureIgnoreCase));
    }

    // The edge the drawer is docked to turns with the direction it is laid out in, which only the browser knows when
    // Dir names none (the page's, or the content's for Auto), so it is read as a swipe starts. The swipe trap hands
    // its start, moves and trigger over as separate calls, and the moves of a quick flick can arrive before that
    // round trip returns, so the read is kept as a task every later handler of the same swipe awaits.
    // Only the open drawer follows the finger and closes on a swipe: IsOpen stays true when an open drawer turns into the
    // column of a wide screen, which a drag leaves where it is.
    private void HandleOnSwipeStart(BitSwipeTrapEventArgs args)
    {
        // The direction is read for the moves to come: nothing drawn now follows it.
        SkipEventRender();

        if (NoSwipe) return;
        if (IsOpen is false || _isDrawer is false) return;
        if (ExplicitRtl is not null) return;

        _swipeRtl = IsRtlAsync(_js).AsTask();
    }

    private async Task HandleOnSwipeMove(BitSwipeTrapEventArgs args)
    {
        if (NoSwipe || Disabled || IsOpen is false || _isDrawer is false)
        {
            SkipEventRender();
            return;
        }

        _diffXPanel = args.DiffX;

        if (ResolveSwipeDirection() is { IsCompleted: false } resolving)
        {
            // Which way the panel follows the finger is not known yet, so there is nothing to draw until it is.
            SkipEventRender();
            await resolving;
        }

        SkipUnmovedRender();
    }

    private void HandleOnSwipeEnd(BitSwipeTrapEventArgs args)
    {
        if (NoSwipe || IsOpen is false)
        {
            SkipEventRender();
            return;
        }

        _diffXPanel = 0;

        SkipUnmovedRender();
    }

    // The event of a swipe renders the whole panel to move it, so one that leaves it where it was drawn renders nothing.
    private void SkipUnmovedRender()
    {
        if (_SwipeOffset == _renderedSwipeOffset) SkipEventRender();
    }

    private async Task HandleOnSwipeTrigger(BitSwipeTrapTriggerArgs args)
    {
        if (NoSwipe || Disabled || IsOpen is false || _isDrawer is false)
        {
            SkipEventRender();
            return;
        }

        await ResolveSwipeDirection();

        // The swipe that closes the drawer goes towards the edge the drawer came from.
        if (args.Direction == (_IsDockedAtEnd ? BitPlacement.Right : BitPlacement.Left))
        {
            _diffXPanel = 0; // also where the page holds the panel open
            await ClosePanel();
            StateHasChanged();
        }
    }

    // Waits for the direction read as the swipe started, which _IsDockedAtEnd then answers from (read here when no
    // start was reported before it).
    private async Task ResolveSwipeDirection()
    {
        if (ExplicitRtl is not null) return;

        _swipeRtl ??= IsRtlAsync(_js).AsTask();

        if (_swipeRtl.IsCompleted) return;

        await _swipeRtl;
    }

    private string? GetPanelStyle(bool isToggled)
    {
        _renderedSwipeOffset = _SwipeOffset;

        if (IsOpen is false) return $"{StyleBuilder.Value};{(isToggled ? Styles?.Toggled : string.Empty)}".Trim(';');

        var translate = _renderedSwipeOffset != 0
                            ? FormattableString.Invariant($"transform: translateX({_renderedSwipeOffset}px)")
                            : string.Empty;
        return $"{translate};{StyleBuilder.Value};{(isToggled ? Styles?.Toggled : string.Empty)}".Trim(';');
    }

    // How far the swipe has moved the panel: towards the edge it is docked to alone, the way it closes. A drawer that turned
    // into a column in the middle of a swipe is left where the column belongs.
    private decimal _SwipeOffset => _isDrawer && (_IsDockedAtEnd ? _diffXPanel > 0 : _diffXPanel < 0) ? _diffXPanel : 0;

    private void OnItemsSet()
    {
        SearchNavItems(_searchText);
    }

    // The options register with the nav (and leave it) one by one as they render, after the panel has: an active search
    // is run again once for all of them, by the render asked for here, which a prerender goes through as well.
    private void OnOptionsChanged()
    {
        if (IsDisposed || _searchText.HasNoValue()) return;

        _optionsSearchPending = true;

        StateHasChanged();
    }

    // An option that says something else than it did is searched again the same way. Each is heard once until the page or the
    // browser has had its turn: the render asked for here hands every option its parameters again, and one given another
    // value each time it is (a new Guid) would keep the panel rendering for good.
    private void OnOptionEdited(TItem option)
    {
        if (_searchText.HasNoValue()) return;

        if ((_editedOptions ??= new(ReferenceEqualityComparer.Instance)).Add(option) is false) return;

        OnOptionsChanged();
    }

    private bool _HasOptions => (Options ?? ChildContent) is not null;

    // Whether the nav is handed every item, and hides the ones a search left out itself, rather than the found ones alone as
    // its roots. The options are in its markup, so nothing else can leave them out, and the roots of the Grouped render type
    // are its groups: a found item among them would be drawn as the header of one, and away from the group it is in.
    private bool _FiltersInPlace => _HasOptions || RenderType is BitNavRenderType.Grouped;

    // Every item of the panel, whichever way it was given them, and the ones a search has left of them.
    private IList<TItem> _NavItems => _HasOptions ? (_bitNavRef?._items ?? []) : (Items ?? []);

    private IList<TItem> _ShownNavItems => _foundNavItems ?? _NavItems;

    // The item accessors of the nav (which know how to read a custom item type) are what a search reads the
    // items through, so a search text that arrived as a parameter can filter nothing before there is a nav. The
    // nav is handed over as soon as the render that creates it is processed - before the nav renders, and long
    // before any after-render pass - so the search is applied right here and the panel renders again within the
    // same batch: the HTML a prerender (or a static SSR page) sends is already filtered, and an interactive
    // render never paints the unfiltered list first.
    private BitNav<TItem>? _BitNavRef
    {
        get => _bitNavRef;
        set
        {
            if (ReferenceEquals(_bitNavRef, value)) return;

            _bitNavRef = value;

            if (value is not null)
            {
                value.IsOptionsOrderTold = true;
                value.OnOptionEdited = OnOptionEdited;
                value.OnOptionsChanged = OnOptionsChanged;
                value.OnSelectedItemClick = EventCallback.Factory.Create<TItem>(this, CloseOnItem);
            }

            if (value is null || _searchText.HasNoValue()) return;

            SearchNavItems(_searchText);
            StateHasChanged();
        }
    }

    // A rail that expands on hover renders everything the open panel does while the pointer is over it - or
    // while the keyboard is inside it - so this, rather than Toggled, is the rail state everything reads: the
    // markup that lays the panel out, and the two focus moves that go to what that markup put on screen.
    private bool _Toggled => (NoToggle is false) && Toggled && (ExpandOnHover is false || (_isHovered is false && _isFocused is false));

    // Which edge the drawer is docked to, and so which way the swipe that closes it goes. The placement is
    // expressed in the text direction, so the End of a right-to-left layout is the left of the screen; every
    // value but End docks it at the Start. A direction Dir does not name is the one read as the last swipe started
    // (left to right until that read has returned, which every swipe handler waits for).
    private bool _IsDockedAtEnd => (Placement is BitPlacement.End) != (ExplicitRtl ?? (_swipeRtl is { IsCompletedSuccessfully: true } t && t.Result));

    // The class that gives the panel its shape. Once the browser has reported the screen it is the shape itself
    // (the drawer or the column), so the stylesheet and everything decided in C# - the dialog role, the page held
    // from scrolling, the focus held inside - read one and the same answer: the media query that answered is
    // built from the live theme breakpoints, which a stylesheet media query has no way to read.
    // Until then (the first render, a prerendered page) it is the breakpoint instead, which the stylesheet splits
    // at the default breakpoints - so the panel is never without a shape while the browser has not answered yet.
    // The overlay carries it too, since it is rendered beside the panel and is only ever shown with the drawer.
    private string _ShapeClass => _screenChecked
        ? (_isDrawer ? "bit-npn-drw" : "bit-npn-col")
        : DrawerBreakpoint switch
        {
            BitNavPanelBreakpoint.Sm => "bit-npn-bsm",
            BitNavPanelBreakpoint.Lg => "bit-npn-blg",
            BitNavPanelBreakpoint.Xl => "bit-npn-bxl",
            _ => "bit-npn-bmd",
        };

    // The query that reports the screens the panel is a drawer on, or none for the two breakpoints whose
    // answer is the same on every screen.
    private BitScreenQuery? _ScreenQuery => DrawerBreakpoint switch
    {
        BitNavPanelBreakpoint.Never or BitNavPanelBreakpoint.Always => null,
        BitNavPanelBreakpoint.Sm => BitScreenQuery.LtSm,
        BitNavPanelBreakpoint.Lg => BitScreenQuery.LtLg,
        BitNavPanelBreakpoint.Xl => BitScreenQuery.LtXl,
        _ => BitScreenQuery.LtMd,
    };

    // Whether the content of the panel is rendered. A drawer nobody has opened yet is off the screen, so the content is
    // left out until the drawer first opens (see NoLazyDrawer), and kept from then on: its open and close transitions
    // play on the root, which is always there, and the parts of the content keep their state. Until the browser has
    // reported the shape, the content is left out only when it said before the first render that the screen is a
    // drawer's, so a column is never rendered empty while the answer is on its way.
    private bool _RendersContent
    {
        get
        {
            if (_contentRendered || _contentRequested || IsOpen || _LeavesDrawerContentOut is false) return true;

            // What a prerender or a static SSR page sends is all there is of it until the page is interactive (and all
            // a search engine reads), so it holds the links whatever the screen.
            if (IsStaticRender(_js)) return true;

            return _screenChecked ? _isDrawer is false : _drawerAtStart is false;
        }
    }

    // Whether the content of a drawer never opened may be left out. Not with NoLazyDrawer, not with options, which only
    // exist once rendered (the page's references to them are null until then), and not while the app listens to the
    // selection the automatic mode reads off the current URL: the nav reports it as it first renders, which the app hears
    // as it starts rather than in the middle of the first opening of the drawer.
    private bool _LeavesDrawerContentOut => NoLazyDrawer is false && _HasOptions is false
        && (NavMode is not BitNavMode.Automatic || (SelectedItemChanged.HasDelegate is false && OnSelectItem.HasDelegate is false));

    // The breakpoints the stylesheet lays the panel out at until the browser has reported its shape (see _ShapeClass):
    // the defaults of media-queries.scss, every one of them, so a query built off them reads no token of the page.
    private static readonly Dictionary<string, string> StylesheetBreakpoints = new()
    {
        ["xs"] = "0",
        ["sm"] = "600px",
        ["md"] = "960px",
        ["lg"] = "1280px",
        ["xl"] = "1920px",
        ["xxl"] = "2560px",
    };

    // Whether the screen is one the panel is a drawer on, asked before the first render - which the media query only
    // answers after - so a phone's start does not render the content of a drawer it does not show. It is asked the way
    // BitMediaQuery asks it before its own first render (BitMediaQuery.MatchNow), which only a WebAssembly app with the
    // script in the page can do; everywhere else the answer is no, and the first render keeps the content.
    // It is a drawer only when both shapes it has until the media query reports agree: the one the media query is about
    // to report (off the live breakpoints, those of an enclosing BitThemeProvider first) and the one the stylesheet
    // draws meanwhile (off the default breakpoints, see _ShapeClass) - a column either of them shows is never rendered
    // empty. The stylesheet's is asked first, since it needs no token of the page read and is no on every wide screen.
    // The answer is only ever a hint: a column reported as a drawer keeps the content it rendered, and a drawer reported
    // as a column gets its content as the media query reports it.
    private bool IsDrawerAtStart()
    {
        if (_LeavesDrawerContentOut is false || _ScreenQuery is not { } screenQuery || IsStaticRender(_js)) return false;

        var query = screenQuery.ToString();

        return BitMediaQuery.MatchNow(_js, null, query, StylesheetBreakpoints) is true
            && BitMediaQuery.MatchNow(_js, null, query, BitMediaQuery.ToScriptBreakpoints(CascadingTheme)) is true;
    }

    // The nav the methods of the panel act on. A drawer never opened has none (see _RendersContent), so a call that needs
    // it asks for the content to be rendered: at once when the panel is free to render, which hands the nav over before
    // this returns, else with the render under way (a call from the markup of a page, from an after-render callback).
    private BitNav<TItem>? GetNav()
    {
        if (_bitNavRef is null && _contentRendered is false && _contentRequested is false && IsDisposed is false)
        {
            _contentRequested = true;

            StateHasChanged();
        }

        return _bitNavRef;
    }

    // The same, for a call that can wait for the render the content is in when the nav is not there at once.
    private async Task<BitNav<TItem>?> GetNavAsync()
    {
        if (GetNav() is { } nav || _contentRendered || IsDisposed) return _bitNavRef;

        await (_contentRendering ??= new(TaskCreationOptions.RunContinuationsAsynchronously)).Task;

        return _bitNavRef;
    }

    // Runs what a method that returns nothing does to the nav once the nav is there. A failure is handed to Blazor's error
    // handling, since nothing awaits this to see it.
    private async Task WithNavAsync(Action<BitNav<TItem>> action)
    {
        try
        {
            if (await GetNavAsync() is { } nav) action(nav);
        }
        catch (Exception ex)
        {
            await DispatchExceptionAsync(ex);
        }
    }

    // The panel is a modal drawer while it covers the page: only on a small screen, only while it is open,
    // and only with the overlay that is what makes it cover anything at all.
    private bool _IsModalDrawer => _isDrawer && IsOpen && NoOverlay is false && Disabled is false;

    // The modal drawer that also holds the focus inside itself: the one that reports itself as aria-modal, takes
    // the focus as it opens, and is made programmatically focusable to take it.
    private bool _IsTrappingDrawer => _IsModalDrawer && NoFocusTrap is false;

    // Reports the screen the panel renders on: below the breakpoint it is an off-canvas drawer, above it a
    // column of the page. A render is only asked for when the answer actually changes.
    private async Task HandleScreenChange(bool isDrawer)
    {
        // The first report is acted on whatever it says: it is the render that follows it which everything
        // waiting for the shape of the panel to be known runs in.
        var reported = _screenChecked;

        _screenChecked = true;

        if (reported && _isDrawer == isDrawer) return;

        _isDrawer = isDrawer;

        ClassBuilder.Reset();

        await UpdateModalState();

        StateHasChanged();
    }

    private async Task UpdateModalState()
    {
        if (_IsModalDrawer)
        {
            await StoreFocusOrigin();
            await LockScroll();
            await SetupFocusTrap();
        }
        else
        {
            await DisposeFocusTrap();
            await UnlockScroll();
            await RestoreFocusOrigin();
        }
    }

    private BitEscapeClaimWatch<BitNavPanel<TItem>> EscapeWatch => _escapeWatch ??= new(_js, this);

    private async Task SetupFocusTrap()
    {
        // The drawer can have closed while the step before this one was on its way, and with it what this would take.
        if (_IsTrappingDrawer is false || _focusTrapped || IsDisposed || IsRendered is false) return;

        _focusTrapped = true;

        try
        {
            _focusTrapId = _Id;
            await _js.BitUtilsSetupFocusTrap(_focusTrapId);

            // Handed back meanwhile, ahead of a script that was still loading: that call had nothing to undo yet.
            if (_focusTrapped is false) await _js.BitUtilsDisposeFocusTrap(_focusTrapId);
        }
        catch (JSDisconnectedException) { } // we can ignore this exception here
    }

    private async Task DisposeFocusTrap()
    {
        // Only what was taken is handed back, and the hold is given up whether or not the call goes
        // through, so the panel can never end up holding a focus it has already let go of.
        if (_focusTrapped is false) return;

        _focusTrapped = false;

        try
        {
            await _js.BitUtilsDisposeFocusTrap(_focusTrapId ?? _Id);
        }
        catch (JSDisconnectedException) { } // we can ignore this exception here
    }

    private async Task StoreFocusOrigin()
    {
        // Nothing is handed back by a panel that never takes the focus (neither trapping it nor told to take
        // it), or by one that was told not to hand anything back, so nothing is recorded for either of them.
        if ((AutoFocus is false && _IsTrappingDrawer is false) || NoRestoreFocus || _focusOriginStored || IsDisposed || IsRendered is false) return;

        _focusOriginStored = true;

        try
        {
            await _js.BitUtilsStoreFocus(UniqueId, scopeId: _Id);
        }
        catch (JSDisconnectedException) { } // we can ignore this exception here
    }

    private async Task RestoreFocusOrigin()
    {
        if (_focusOriginStored is false) return;

        _focusOriginStored = false;

        var keepScroll = _keepScroll;
        _keepScroll = false;

        if (NoRestoreFocus || IsDisposed) return;

        try
        {
            await _js.BitUtilsRestoreFocus(UniqueId, onlyWhenLost: true, scopeId: _Id, preventScroll: keepScroll);
        }
        catch (JSDisconnectedException) { } // we can ignore this exception here
    }

    private async Task LockScroll()
    {
        // See SetupFocusTrap.
        if (_IsModalDrawer is false || NoScrollLock || _scrollLocked || IsDisposed || IsRendered is false) return;

        _scrollLocked = true;

        try
        {
            if (AppShellContainer.HasValue)
            {
                await _js.BitUtilsLockScroll(UniqueId, AppShellContainer.Value);
            }
            else
            {
                await _js.BitUtilsLockScroll(UniqueId);
            }

            if (_scrollLocked is false) await _js.BitUtilsUnlockScroll(UniqueId);
        }
        catch (JSDisconnectedException) { } // we can ignore this exception here
    }

    private async Task UnlockScroll()
    {
        if (_scrollLocked is false) return;

        _scrollLocked = false;

        try
        {
            await _js.BitUtilsUnlockScroll(UniqueId);
        }
        catch (JSDisconnectedException) { } // we can ignore this exception here
    }



    protected override async ValueTask DisposeAsync(bool disposing)
    {
        if (IsDisposed || disposing is false) return;

        _inPageHref?.Dispose();

        if (_backButtonWatch is not null)
        {
            await _backButtonWatch.DisposeAsync();
        }

        // The page and the focus are handed back before the component goes: a drawer disposed while it is
        // open would otherwise leave the page held by a key nothing will ever release again.
        await DisposeFocusTrap();
        await UnlockScroll();

        try
        {
            if (_focusOriginStored)
            {
                _focusOriginStored = false;

                await _js.BitUtilsForgetFocus(UniqueId);
            }
        }
        catch (JSDisconnectedException) { } // we can ignore this exception here

        // Disposed even when it never started, so a first render still on its way does not start it afterwards.
        await EscapeWatch.DisposeAsync();

        // A method waiting for content that will now never be rendered goes on, and finds no nav.
        _contentRendering?.TrySetResult();
        _contentRendering = null;

        await base.DisposeAsync(disposing);
    }



    // The toggle controls the panel (aria-controls), and the focus trap and restore find it by its id.
    internal override bool _NeedsRootId => true;
}
