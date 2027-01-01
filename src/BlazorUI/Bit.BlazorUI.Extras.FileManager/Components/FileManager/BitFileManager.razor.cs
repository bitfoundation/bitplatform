using System.Diagnostics;
using System.Globalization;

namespace Bit.BlazorUI;

/// <summary>
/// BitFileManager browses the files and folders of a storage the app supplies through a
/// <see cref="BitFileManagerProvider"/>: a folder's items in a details list (name, date modified, type and size, or the
/// app's own columns) under sortable headers or as tiles, a folder tree beside them, a path of its ancestors above them,
/// Back, Forward and Up, a details pane that previews the current item, and a selection of one item or many.
/// </summary>
/// <remarks>
/// The file manager never reaches a storage by itself: every folder and item comes from the <see cref="Provider"/>, which
/// also decides what the user may see (its <see cref="BitFileManagerItem.Permissions"/> are hints). It calls the provider
/// once it is interactive, never while it is prerendered or rendered statically, which draw its frame with the loading
/// state. A folder's items are drawn as they arrive, in renders a tenth of a second apart, and only the rows in view are
/// in the page (a <see cref="BitVirtualize{TItem}"/>), so a folder of thousands of items stays quick. Navigating away
/// cancels the listing of the folder left, and what it still returns is dropped.
/// <br />
/// What an operation returns, and what a provider that declares <see cref="BitFileManagerCapabilities.Changes"/> raises
/// (<see cref="BitFileManagerProvider.Changed"/>), is applied to what it shows by id, without listing the folder again; a
/// change made elsewhere to the storage of another provider shows once the folder is read again
/// (<see cref="RefreshAsync"/>, the toolbar's Refresh, or going to it).
/// <br />
/// It renames (F2), deletes (Delete), cuts, copies and pastes (Ctrl+X, Ctrl+C, Ctrl+V), moves and copies into a folder
/// picked in a dialog, and creates folders, from the toolbar, the keys and a context menu (a right-click, Shift+F10 or the
/// Menu key, or a row's More button), each offered as the provider's capabilities, the item's permissions and
/// <see cref="Actions"/> agree. An operation over many items runs one item at a time, with its progress and Cancel in the
/// status bar, asks what to do with an item whose name is taken where it goes, and says what it did once it is over.
/// <br />
/// It uploads files and folders picked in the browser's dialog, dropped from the desktop onto the list or a folder, or
/// pasted, three files at a time - through the provider's <see cref="BitFileManagerProvider.UploadAsync"/>, or straight
/// from the browser to an address its <see cref="BitFileManagerProvider.GetUploadTargetAsync"/> gives - and downloads
/// files from the address or the stream its <see cref="BitFileManagerProvider.OpenAsync"/> returns. Items dragged onto a
/// folder move there, or are copied with Ctrl (Option on macOS) held; cut and paste, and Move to, do the same from the
/// keyboard.
/// <br />
/// The list is one tab stop: the arrow keys, Home, End, Page Up and Page Down move the focus and the selection together,
/// Shift extends the selection and Ctrl moves the focus alone, Space selects, Ctrl+A selects everything, Escape clears the
/// selection, typing jumps to a name, Enter opens, and Backspace or Alt+Up goes up, Alt+Left back and Alt+Right forward.
/// A click selects, Ctrl+click toggles, Shift+click selects a range, and a double click opens (a tap, on a touch screen).
/// A file opened raises <see cref="OnOpen"/>. In tiles, Left and Right move along a row and Up and Down between rows.
/// <br />
/// The folder tree lists a folder's subfolders the first time it is expanded, and follows the list: the folder shown is its
/// current one, with its ancestors expanded. It is one tab stop too: Up and Down move between the folders, Right expands
/// one (or goes to its first subfolder) and Left collapses it (or goes to the folder it is in), the two the other way round
/// in a layout read right to left, and Enter or a click shows the folder in the list. The tree and the details pane are
/// resized by dragging the handle beside them, or with the arrow keys on it.
/// </remarks>
public partial class BitFileManager : BitComponentBase
{
    // The height of a row, in pixels, which the stylesheet's $flm-row-height draws: every row is as high, which is what
    // lets the list draw only the rows in view.
    internal const float RowHeight = 36f;

    // The height of a tile, and the narrowest one: as many tiles go to a row as fit at that width (the stylesheet's
    // $flm-tile-height draws the height).
    internal const float TileHeight = 136f;
    internal const float TileMinWidth = 120f;

    // How long the items of a listing are gathered before they are drawn (BL-56 §10).
    private static readonly long FlushTicks = Stopwatch.Frequency / 10;

    // The longest a job runs before it lets go of the thread, for a provider that answers at once: what it drew is sent, a
    // Cancel is heard, and a page on WebAssembly paints and takes input (BL-56 §10).
    private static readonly long SliceTicks = Stopwatch.Frequency / 64;

    // How long a typed name stays one search: a letter typed later starts a new one.
    private const long TypeaheadMilliseconds = 1000;

    // How long the focus a key sent is taken to be on its way: a key from another row later than that is that row's own.
    private const long FocusArrivalMilliseconds = 1000;

    // The keys that move through the list. The script takes them from the browser and from the list's own navigation, so the
    // selection decides where the focus goes.
    private static readonly HashSet<string> NavigationKeys = new(StringComparer.Ordinal)
    {
        "ArrowDown", "ArrowUp", "Home", "End", "PageDown", "PageUp"
    };

    // The provider the items were read from, and what was read of it: its root, the folder shown and its path, and the items
    // of the folder as they arrived.
    private BitFileManagerProvider? _provider;
    private BitFileManagerItem? _root;
    private BitFileManagerItem? _folder;
    private IReadOnlyList<BitFileManagerItem> _path = [];
    private readonly List<BitFileManagerItem> _items = [];
    private readonly Dictionary<string, int> _itemIndex = new(StringComparer.Ordinal);

    // The rows shown - the items the Filter keeps, sorted - and the row of each item, kept while its instance is.
    private List<_BitFileManagerRow> _rows = [];
    private readonly Dictionary<string, _BitFileManagerRow> _rowsById = new(StringComparer.Ordinal);
    private int _rowsGeneration;
    // The ranking of the names the rows carry (NameRank) and the culture it ranked them in.
    private int _nameRanking;
    private CompareInfo? _nameRankCompare;
    private Func<BitFileManagerItem, bool>? _filter;

    // The navigation under way: its token, the folder it goes to (null for the root, until the root is known), and what a
    // Retry asks for again. A listing of a folder no longer asked for is dropped.
    private CancellationTokenSource? _navigation;
    private string? _target;
    private bool _targetKnown;
    private bool _loading;
    private bool _listed;
    // Whether the rows shown are still the folder left's, until the first items of the one gone to take their place.
    private bool _stale;
    private string? _error;
    private (string? Id, _BitFileManagerMove Move)? _retry;
    private Task<bool>? _running;

    // The folders gone to, and where in them the user is: Back and Forward move along them, a new folder drops the ones
    // after it.
    private readonly List<string> _history = [];
    private int _historyIndex = -1;

    // The selection, by id: it survives a listing, and what is gone drops out of it. The anchor is where Shift extends it
    // from, the focus the item the list's keys move from.
    private readonly HashSet<string> _selected = new(StringComparer.Ordinal);
    private string? _anchorId;
    private string? _focusId;

    // What the two-way parameters were last given, or last handed out, so a value that comes back is not taken for a new one.
    private IReadOnlyCollection<string>? _boundSelection;
    // The selection that last did not hold as it was set (NormalizeSelection), until the app takes what was left of it: a
    // parent that keeps setting its own is not answered on each of its renders, which would never end.
    private string[]? _refusedSelection;
    // Whether the binding is still to hear what the parameters changed of the selection.
    private bool _selectionUnsaid;
    private string? _boundFolderId;
    private bool _boundFolderSeen;
    private BitFileManagerSort? _boundSort;
    private BitFileManagerSort _sort;

    // A row to make the list's current one once the render that draws it is made, and whether the focus goes to it.
    private string? _pendingFocusId;
    private bool _pendingFocus;

    // The letters typed, and when the last of them was.
    private string _typed = string.Empty;
    private long _typedAt;

    // The item the focus was last sent to by a key, and when, until a key comes from it.
    private string? _focusSent;
    private long _focusSentAt;

    // The kind of the pointer that last pressed a row: a tap opens what a click selects.
    private string? _pointerType;

    // What the live region says, and which of two spellings of it was said last: the same words twice in a row are said again
    // only when they differ, so every other announcement ends in a no-break space.
    private string? _announcement;
    private bool _announcedAlt;

    // The versions of what the rows draw: their texts (the words, the formatter, the culture) and their attributes (the
    // selection, the Escape claim, the parameters).
    private int _textsVersion;
    private int _attributesVersion;
    private string[] _textsWords = [];
    private Func<long, string>? _textsFormatter;
    private CultureInfo? _textsCulture;

    // The path as the breadcrumb draws it.
    private List<BitBreadcrumbItem> _crumbs = [];

    private bool _interactive;
    private bool _misuseReported;
    private Task? _setup;
    private DotNetObjectReference<BitFileManager>? _dotnetObj;
    private BitVirtualize<_BitFileManagerRow>? _list;
    private BitVirtualizeClassStyles _listClasses = new() { Header = "bit-flm-hdg", Item = "bit-flm-row" };
    private BitVirtualizeClassStyles? _listStyles;

    private readonly Func<_BitFileManagerRow, IReadOnlyDictionary<string, object>?> _rowAttributes;
    private readonly Func<_BitFileManagerRow, object> _rowKey;
    private readonly RenderFragment<_BitFileManagerRow> _renderRow;
    private readonly RenderFragment<_BitFileManagerRow> _renderTile;
    private readonly RenderFragment _renderHeader;

    // The selectors of the icons and of the types last given, and the version of the icons they drew: a row draws its icon
    // again once the version moved, which a selector moves with every parameter pass.
    private Func<BitFileManagerItem, BitIconInfo?>? _iconSelector;
    private Func<BitFileManagerItem, string?>? _typeSelector;
    private int _iconsVersion;



    public BitFileManager()
    {
        // Held in fields rather than created per render, so the list keeps being handed the same delegates.
        _rowAttributes = RowAttributes;
        _rowKey = static row => row.Item.Id;
        _renderRow = row => builder => BuildRow(builder, row);
        _renderTile = row => builder => BuildTile(builder, row);
        _renderHeader = BuildHeader;
    }



    [Inject] private IJSRuntime _js { get; set; } = default!;
    [Inject] private IServiceProvider _serviceProvider { get; set; } = default!;



    /// <summary>
    /// The default values of the parameters of the file manager, cascaded through a <see cref="BitParams"/>. A value set
    /// on the file manager itself wins over it.
    /// </summary>
    [CascadingParameter(Name = BitFileManagerParams.ParamName)]
    public BitFileManagerParams? CascadingParameters { get; set; }



    /// <summary>
    /// The types of file the file manager uploads, written as an input's accept attribute: extensions and media types,
    /// with a wildcard subtype (<c>.pdf, image/*</c>). The browser's picker offers them, and a file of another type
    /// dropped or pasted is turned away before it is sent. The provider still decides what it stores.
    /// <br />
    /// The default value is <strong>null</strong>, which takes every type.
    /// </summary>
    [Parameter] public string? Accept { get; set; }

    /// <summary>
    /// What the file manager offers the user to do with the items: creating folders, renaming, deleting, moving and copying
    /// (by the keys, the menus and dragging), uploading and downloading. An action is offered only where the provider
    /// declares the capability and the item allows it too.
    /// <br />
    /// The default value is <see cref="BitFileManagerActions.All"/>.
    /// </summary>
    [Parameter] public BitFileManagerActions Actions { get; set; } = BitFileManagerActions.All;

    /// <summary>
    /// Custom CSS classes for different parts of the file manager.
    /// </summary>
    [Parameter, ResetClassBuilder] public BitFileManagerClassStyles? Classes { get; set; }

    /// <summary>
    /// The columns of the details view, in their order: the built-in ones (<see cref="BitFileManagerColumn.Name"/>,
    /// <see cref="BitFileManagerColumn.Modified"/>, <see cref="BitFileManagerColumn.Type"/>,
    /// <see cref="BitFileManagerColumn.Size"/>) and the app's own, each showing a value or a template of every item. Keep
    /// the list in a field: columns made anew on every render are taken for new ones.
    /// <br />
    /// The default value is <strong>null</strong>, which shows the four built-in columns.
    /// </summary>
    [Parameter, ResetStyleBuilder] public IEnumerable<BitFileManagerColumn>? Columns { get; set; }

    /// <summary>
    /// The app's own actions (zipping, sharing, opening in an editor), in the context menu, the toolbar, or both, for the
    /// items they are about. Keep the list in a field: commands made anew on every render are taken for new ones.
    /// </summary>
    [Parameter] public IEnumerable<BitFileManagerCommand>? Commands { get; set; }

    /// <summary>
    /// Whether the file manager asks before it deletes items. A provider whose deletes go to a trash
    /// (<see cref="BitFileManagerCapabilities.Trash"/>) is never asked about, since a delete can be undone there.
    /// <br />
    /// The default value is <strong>true</strong>.
    /// </summary>
    [Parameter] public bool ConfirmDelete { get; set; } = true;

    /// <summary>
    /// What to do, without asking, with an item moved or copied into a folder that already has an item of its name: put it
    /// in that one's place, keep both (the provider names the new one), skip it, or fail for it. Null asks the user each
    /// time, with "Do this for the next conflicts".
    /// <br />
    /// The default value is <strong>null</strong>.
    /// </summary>
    [Parameter] public BitFileManagerConflict? ConflictBehavior { get; set; }

    /// <summary>
    /// What the details pane shows of the current item in place of its name and its properties (type, size, dates and
    /// location). The preview above it stays, unless <see cref="PreviewTemplate"/> replaces it too.
    /// </summary>
    [Parameter] public RenderFragment<BitFileManagerItem>? DetailsTemplate { get; set; }

    /// <summary>
    /// What the file manager shows in place of the list for a folder with no items (none the <see cref="Filter"/> keeps),
    /// in place of <see cref="EmptyText"/>.
    /// </summary>
    [Parameter] public RenderFragment? EmptyTemplate { get; set; }

    /// <summary>
    /// What the file manager says in place of the list for a folder with no items.
    /// <br />
    /// The default value is <strong>null</strong>, which uses <see cref="BitStrings.NoItemsFound"/> of
    /// <see cref="BitStrings.Current"/>.
    /// </summary>
    [Parameter] public string? EmptyText { get; set; }

    /// <summary>
    /// Writes a size, in bytes, for the Size column and the status bar. Without it, a size under a kilobyte is written in
    /// bytes, and a larger one in KB, MB, GB or TB with up to one decimal (the size words of the <see cref="Strings"/>).
    /// </summary>
    [Parameter] public Func<long, string>? FileSizeFormatter { get; set; }

    /// <summary>
    /// Which of the items of a folder are shown, applied before anything else: images alone in a picker, no hidden files.
    /// A folder whose every item it leaves out is shown as empty.
    /// </summary>
    [Parameter] public Func<BitFileManagerItem, bool>? Filter { get; set; }

    /// <summary>
    /// The id of the folder shown; null for the root. Bind it (<c>@bind-FolderId</c>) to follow where the user goes - to
    /// keep the folder in the page's address - and set it to send the file manager to a folder, which it goes to as if
    /// the user had. An id of a file shows the folder it is in, with the file current; an id that is not there leaves the
    /// file manager where it is (or at the root), and says so.
    /// </summary>
    [Parameter, TwoWayBound] public string? FolderId { get; set; }

    /// <summary>
    /// The icon of an item, in place of the one of its kind, in the list, the tiles, the tree and the details pane: a glyph
    /// of an icon set (<c>BitIconInfo.Bit("Contact")</c>, <c>BitIconInfo.Bi("person")</c>). Null keeps the one of its kind.
    /// </summary>
    [Parameter] public Func<BitFileManagerItem, BitIconInfo?>? IconSelector { get; set; }

    /// <summary>
    /// The largest file, in bytes, the file manager uploads: a larger one is turned away before it is sent. The provider
    /// still decides what it stores (<see cref="BitFileManagerErrorKind.TooLarge"/>).
    /// <br />
    /// The default value is <strong>0</strong>, which sets no limit.
    /// </summary>
    [Parameter] public long MaxUploadSize { get; set; }

    /// <summary>
    /// What the file manager shows in place of the list when a search or a filter matched none of the items there are, in
    /// place of <see cref="NoResultsText"/>. A folder with no items searched stays empty: <see cref="EmptyTemplate"/> shows.
    /// </summary>
    [Parameter] public RenderFragment? NoResultsTemplate { get; set; }

    /// <summary>
    /// What the file manager says in place of the list when a search or a filter matched none of the items there are.
    /// <br />
    /// The default value is <strong>null</strong>, which uses <see cref="BitStrings.NoResultsFound"/> of
    /// <see cref="BitStrings.Current"/>.
    /// </summary>
    [Parameter] public string? NoResultsText { get; set; }

    /// <summary>
    /// The callback raised before the file manager asks its provider to create a folder, rename, delete, move, copy, upload
    /// or download: set the argument's Cancel to call it off for a reason of the app's own. It is not where access is
    /// checked - the provider decides what the user may do.
    /// </summary>
    [Parameter] public EventCallback<BitFileManagerOperationEventArgs> OnBeforeOperation { get; set; }

    /// <summary>
    /// The callback raised when a call to the provider fails: the operation, the item, the exception, and the words the
    /// user was shown, which are the provider's <see cref="BitFileManagerException.UserMessage"/> or the file manager's
    /// own for its kind - never the message of an exception, which goes to the app here alone.
    /// </summary>
    [Parameter] public EventCallback<BitFileManagerErrorEventArgs> OnError { get; set; }

    /// <summary>
    /// The callback raised when a file is opened: by Enter, a double click or a tap on its row. A folder opened is gone into
    /// instead.
    /// </summary>
    [Parameter] public EventCallback<BitFileManagerItem> OnOpen { get; set; }

    /// <summary>
    /// The callback raised once an operation is over: a folder created, an item renamed, items deleted, moved or copied,
    /// files uploaded or downloaded - what was done, what failed and why, what was skipped over a conflict, and what was
    /// left when it was canceled.
    /// </summary>
    [Parameter] public EventCallback<BitFileManagerOperationResult> OnOperationCompleted { get; set; }

    /// <summary>
    /// What the details pane shows of a PDF: given the bytes the file manager read of it (<see cref="BitFileManagerPdfPreview"/>),
    /// up to 16 MB, typically a <c>BitPdfViewer</c> of the Bit.BlazorUI.Extras.Pdf package -
    /// <c>&lt;BitPdfViewer Source="BitPdfSource.FromBytes(context.Bytes, context.Item.Name)" ShowToolbar="false" /&gt;</c>.
    /// Without it, a PDF is not read and shows the large icon of its kind. A PDF at an address is read by the browser, so
    /// one of another origin has to allow the page's (CORS). <see cref="PreviewTemplate"/> replaces it, with every other
    /// preview.
    /// </summary>
    [Parameter] public RenderFragment<BitFileManagerPdfPreview>? PdfPreviewTemplate { get; set; }

    /// <summary>
    /// What the details pane shows of the current item in place of its preview. Without it, an image is shown in a
    /// <see cref="BitImageViewer"/>, a PDF in the <see cref="PdfPreviewTemplate"/>, text and code up to 256 KB in a
    /// <see cref="BitCodeBlock"/>, and a sound or a video in the browser's own player, all read through the provider's
    /// <see cref="BitFileManagerProvider.OpenAsync"/>; anything else, and a PDF without a PdfPreviewTemplate, shows the
    /// large icon of its kind.
    /// </summary>
    [Parameter] public RenderFragment<BitFileManagerItem>? PreviewTemplate { get; set; }

    /// <summary>
    /// The storage the file manager shows, and the only way it reaches one. Without it, the file manager shows its empty
    /// state and says why in the app's log.
    /// </summary>
    [Parameter] public BitFileManagerProvider? Provider { get; set; }

    /// <summary>
    /// The text of the search box. Bind it (<c>@bind-SearchText</c>) to follow what the user searches for, and set it to
    /// search: the folder shown and every folder in it, through the provider's <see cref="BitFileManagerProvider.SearchAsync"/>
    /// (under <see cref="BitFileManagerCapabilities.Search"/>), or a filter of the folder's items by name where the provider
    /// cannot search. Going to another folder clears it; null or white space searches nothing.
    /// </summary>
    [Parameter, TwoWayBound] public string? SearchText { get; set; }

    /// <summary>
    /// The ids of the selected items. Bind it (<c>@bind-SelectedIds</c>) to follow the selection, and set it to select
    /// items of the folder shown; the ids of items that are not there are dropped once the folder is listed. Going to
    /// another folder clears it.
    /// </summary>
    [Parameter, TwoWayBound] public IReadOnlyCollection<string>? SelectedIds { get; set; }

    /// <summary>
    /// How many items the user can select: none (browsing alone), one, or any number, with Ctrl and Shift and a checkbox on
    /// each row.
    /// <br />
    /// The default value is <see cref="BitSelectionMode.Multiple"/>.
    /// </summary>
    [Parameter, ResetClassBuilder] public BitSelectionMode SelectionMode { get; set; } = BitSelectionMode.Multiple;

    /// <summary>
    /// Whether the details pane is shown beside the list: a preview of the current item, and its properties. The toolbar's
    /// Details pane button shows and hides it; bind it (<c>@bind-ShowDetails</c>) to keep the choice. A narrow file manager
    /// leaves it out.
    /// </summary>
    [Parameter, TwoWayBound] public bool ShowDetails { get; set; }

    /// <summary>
    /// Whether the folder tree is shown beside the list. A narrow file manager leaves it out.
    /// <br />
    /// The default value is <strong>true</strong>.
    /// </summary>
    [Parameter] public bool ShowTree { get; set; } = true;

    /// <summary>
    /// How the items are sorted: by a column, in one direction, with folders first either way. The column headers sort the
    /// list; bind it (<c>@bind-Sort</c>) to keep the choice.
    /// <br />
    /// The default value is <strong>null</strong>, which sorts by name, from A to Z.
    /// </summary>
    [Parameter, TwoWayBound] public BitFileManagerSort? Sort { get; set; }

    /// <summary>
    /// The words of the file manager, to translate or reword them. Without it, the English ones.
    /// </summary>
    [Parameter] public BitFileManagerStrings? Strings { get; set; }

    /// <summary>
    /// Custom CSS styles for different parts of the file manager.
    /// </summary>
    [Parameter, ResetStyleBuilder] public BitFileManagerClassStyles? Styles { get; set; }

    /// <summary>
    /// The type of an item, in place of the one of its kind ("Image", "PSD file"), in the Type column and the details pane,
    /// and what a sort by type compares. Null keeps the one of its kind.
    /// </summary>
    [Parameter] public Func<BitFileManagerItem, string?>? TypeSelector { get; set; }

    /// <summary>
    /// How the items are shown: in rows under column headers, or as tiles. The toolbar switches between the two; bind it
    /// (<c>@bind-View</c>) to keep the choice.
    /// <br />
    /// The default value is <see cref="BitFileManagerView.Details"/>.
    /// </summary>
    [Parameter, TwoWayBound] public BitFileManagerView View { get; set; }



    /// <summary>
    /// Moves the focus to the list, on its current item (the first, when none is yet). Returns false when there is no item
    /// to focus, or the file manager is gone.
    /// </summary>
    public async Task<bool> FocusAsync()
    {
        if (IsDisposed || _list is null || _rows.Count == 0) return false;

        var index = IndexOf(_focusId);
        await _list.ActivateIndexAsync(index < 0 ? 0 : index, focus: true);
        return true;
    }

    /// <summary>
    /// Goes back to the folder shown before, as Alt+Left and the toolbar's Back do. Returns whether it went there: not
    /// when there is nothing to go back to, nor when the folder could not be listed.
    /// </summary>
    public Task<bool> GoBackAsync() => GoBackAsync(focusList: false);

    /// <summary>
    /// Goes forward to the folder Back left, as Alt+Right and the toolbar's Forward do. Returns whether it went there.
    /// </summary>
    public Task<bool> GoForwardAsync() => GoForwardAsync(focusList: false);

    /// <summary>
    /// Goes to the folder the shown one is in, with the folder left as the current item, as Alt+Up, Backspace and the
    /// toolbar's Up do. Returns whether it went there: not at the root.
    /// </summary>
    public Task<bool> GoUpAsync() => GoUpAsync(focusList: false);

    /// <summary>
    /// Goes to a folder, as if the user had: the folder left can be gone back to. Null goes to the root; the id of a file
    /// goes to the folder it is in, with the file as the current item. Returns whether the folder was listed: not without a
    /// provider, for an id that is not there (the file manager stays where it is, and says so), when the listing failed
    /// (the error is shown), or when another navigation took its place.
    /// </summary>
    public Task<bool> NavigateAsync(string? folderId)
    {
        if (IsDisposed || Provider is null) return Task.FromResult(false);

        return NavigateCoreAsync(folderId, _BitFileManagerMove.Push, focusId: null, focusList: false);
    }

    /// <summary>
    /// Reads the folder shown again, keeping its items on the screen until the new ones are in, and keeping the selection
    /// of the items that are still there; while it shows the results of a search, searches again. After a folder could not
    /// be read, it tries it again. Returns whether it was listed.
    /// </summary>
    public Task<bool> RefreshAsync()
    {
        if (IsDisposed || Provider is null) return Task.FromResult(false);

        // After a failure, what failed is asked for again: the folder gone to, the one shown read again, or the search.
        if (_error is not null && _retry is { } retry)
        {
            return NavigateCoreAsync(retry.Id, retry.Move, null, focusList: false, search: retry.Move == _BitFileManagerMove.Search ? _searchApplied : null);
        }

        if (_folder is null) return NavigateCoreAsync(FolderId, _BitFileManagerMove.Push, null, focusList: false);

        if (_searchShown && _searchApplied is { } term) return NavigateCoreAsync(_folder.Id, _BitFileManagerMove.Search, _focusId, focusList: false, search: term);

        return NavigateCoreAsync(_folder.Id, _BitFileManagerMove.Refresh, _focusId, focusList: false);
    }



    /// <summary>
    /// Alt+Left, Alt+Right or Alt+Up pressed anywhere in the file manager but a field: on a row of the list (whose focus then
    /// goes to the folder's current item) or elsewhere (a toolbar button, which keeps it).
    /// </summary>
    [JSInvokable("Shortcut")]
    public async Task _Shortcut(string key, bool inList)
    {
        if (IsDisposing || Disabled) return;

        // Called from the script, where nothing awaits it: a failure of the app's own callbacks goes to the renderer.
        try
        {
            _ = key switch
            {
                "ArrowLeft" => await GoBackAsync(inList),
                "ArrowRight" => await GoForwardAsync(inList),
                "ArrowUp" => await GoUpAsync(inList),
                _ => false
            };
        }
        catch (Exception ex) when (IsDisposed is false)
        {
            await DispatchExceptionAsync(ex);
        }
    }



    // The words in force.
    private BitFileManagerStrings Words => Strings ?? BitFileManagerStrings.Default;

    // Whether the folder shown is still being read, or nothing could be read yet (a prerender, a static render).
    private bool Busy => _loading || (_interactive is false && Provider is not null);

    // The id of the list, which the live region and the status bar describe.
    private string GridId => $"{_Id}-grd";

    // The words the live region last said, for the tests.
    internal string? Announcement => _announcement?.TrimEnd(' ');

    // The navigation under way, for the tests: done once the folder is listed (or the navigation failed).
    internal Task<bool> Running => _running ?? Task.FromResult(false);

    // The folder shown, and what is selected, in the order of the rows shown, for the tests.
    internal BitFileManagerItem? Folder => _folder;

    internal IReadOnlyList<string> Selection => SelectedInOrder();

    // The Escape claim of the rows: the key clears a selection, and is left to the surface around the file manager
    // otherwise (One Escape does one thing, in src/BlazorUI/CLAUDE.md).
    private string? EscapeClaim => _selected.Count > 0 && Disabled is false && SelectionMode != BitSelectionMode.None ? "claim" : null;



    protected override string RootElementClass => "bit-flm";

    // The list hears every key and every press of its rows, and most of them change nothing it draws (a key that moves
    // nothing, a press on a row already selected), so each handler that changes something renders it itself (BL-56 §5a).
    private protected override bool RendersAfterEvents => false;

    protected override void RegisterCssClasses() => ClassBuilder.Register(BuildCssClasses);

    private void BuildCssClasses(BitCssParts parts)
    {
        parts.Add(Classes?.Root);

        parts.Add(SelectionMode != BitSelectionMode.Multiple, "bit-flm-nck");
    }

    protected override void RegisterCssStyles() => StyleBuilder.Register(BuildCssStyle);

    private void BuildCssStyle(BitCssParts parts)
    {
        // The tracks of the app's columns, which the rows and the header are laid out in (the built-in ones are the
        // stylesheet's own).
        if (_gridColumns is not null) parts.Add($"--bit-flm-cols:{_gridColumns}");
        if (_gridNarrowColumns is not null) parts.Add($"--bit-flm-ncols:{_gridNarrowColumns}");

        parts.Add(Styles?.Root);
    }

    protected override void OnInitialized()
    {
        // Neither a prerender nor a static render calls the provider (BL-56 §12.8): a prerender would list the folder twice,
        // and under Auto would call a server's provider and then the browser's.
        _interactive = IsStaticRender(_js) is false;

        base.OnInitialized();
    }

    protected override void OnParametersSet()
    {
        // Before anything below reads the parameters a BitParams may fill in.
        CascadingParameters?.UpdateParameters(this);

        _attributesVersion++;
        // What an app's column template reads can have changed with any parameter: its gated cells are drawn again.
        _columnsVersion++;

        var rebuild = false;

        // The words themselves, not the instance they are in, which the app can reword in place.
        var words = RowWords(Words);
        var cultureChanged = ReferenceEquals(CultureInfo.CurrentCulture, _textsCulture) is false;
        // An app's selector or formatter that is still the same delegate can read what changed with any parameter: what it
        // wrote is written again, as its column templates are.
        var typesSelected = TypeSelector is not null || _typeSelector is not null;
        var wordsChanged = words.AsSpan().SequenceEqual(_textsWords) is false;
        if (cultureChanged || wordsChanged || typesSelected || FileSizeFormatter is not null || _textsFormatter is not null)
        {
            _textsWords = words;
            _textsFormatter = FileSizeFormatter;
            _textsCulture = CultureInfo.CurrentCulture;
            _typeSelector = TypeSelector;
            _textsVersion++;

            // The culture compares the names, which every sort falls back to; the words of the types only sort by type.
            rebuild = _items.Count > 0 && (cultureChanged || (wordsChanged && _sort.Key is null && _sort.Column == BitFileManagerSortColumn.Type));
        }

        if (IconSelector is not null || _iconSelector is not null)
        {
            _iconSelector = IconSelector;
            _iconsVersion++;
        }

        // Read on every pass: the app, or a BitParams, can change the list in place.
        _commands = Commands?.Where(c => c is not null).ToList() ?? [];

        // The values an app's column sorts by are read off its columns.
        if (UpdateColumns() && _sort.Key is not null && _items.Count > 0) rebuild = true;

        UpdateView();

        if (Sort != _boundSort)
        {
            _boundSort = Sort;
            var sort = Sort ?? default;
            if (sort != _sort)
            {
                _sort = sort;
                rebuild = true;
            }
        }

        // A delegate the parent makes again on every render compares equal while it is the same method over the same target.
        var filterChanged = Equals(Filter, _filter) is false;
        if (filterChanged)
        {
            _filter = Filter;
            rebuild = true;
        }

        var selectionSet = ReferenceEquals(SelectedIds, _boundSelection) is false;
        if (selectionSet)
        {
            _boundSelection = SelectedIds;
            _selected.Clear();
            foreach (var id in SelectedIds ?? [])
            {
                if (id is not null) _selected.Add(id);
            }
        }
        else
        {
            _refusedSelection = null;
        }
        var refused = _refusedSelection;

        if (rebuild || SortValuesChanged(typesSelected)) BuildRows();

        // Never thrown on (A component never throws, in src/BlazorUI/CLAUDE.md): with no provider the frame is drawn with
        // its empty state, nothing is called, and the app's log hears why, once.
        if (Provider is null && _misuseReported is false)
        {
            _misuseReported = true;
            BitDiagnostics.ReportMisuse(_serviceProvider, GetType(),
                $"BitFileManager needs a {nameof(Provider)} to show anything: give it a BitFileManagerProvider (BitFileManagerMemoryProvider, or one of the app's own over its storage). Without one it shows its empty state.");
        }

        if (ReferenceEquals(Provider, _provider) is false)
        {
            // The ids are the provider's own: another one's can be the same and name something else. What the app selects
            // along with the new provider is of that one, and so is what it selected before there was any.
            if (_provider is not null && selectionSet is false && _selected.Count > 0)
            {
                _selected.Clear();
                _selectionUnsaid = true;
            }

            SwitchProvider();
        }
        else if (FolderId != _boundFolderId || _boundFolderSeen is false)
        {
            _boundFolderSeen = true;
            _boundFolderId = FolderId;

            // A folder the app sends the file manager to; one that is already shown, or on its way, is left as it is.
            if (_interactive && Provider is not null && IsShownOrGoing(FolderId) is false)
            {
                Start(NavigateCoreAsync(FolderId, _BitFileManagerMove.Push, null, focusList: false));
            }
        }

        // The app's search text: searched for now, or once the folder the navigation goes to is listed.
        TakeBoundSearchText();

        // The tree shows the folders another Filter keeps, and finds the folder shown among them.
        if (filterChanged && RefilterTree()) FollowInTree(_path);

        // The tree shown again finds the folder shown, which it did not follow while it was hidden; a details pane hidden
        // lets its preview go.
        UpdatePanes();

        // After the navigation the parameters started, whose folder is the one the ids are of.
        if (NormalizeSelection() is false)
        {
            // It holds as it was set, unless that navigation has just said otherwise.
            if (ReferenceEquals(_refusedSelection, refused)) _refusedSelection = null;
        }
        else if (refused is null || refused.AsSpan().SequenceEqual(_refusedSelection) is false)
        {
            _selectionUnsaid = true;
        }

        base.OnParametersSet();
    }

    protected override async Task OnParametersSetAsync()
    {
        await base.OnParametersSetAsync();

        if (_selectionUnsaid) await NotifySelectionAsync();
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);

        if (firstRender && IsDisposed is false)
        {
            _dotnetObj ??= DotNetObjectReference.Create(this);
            _setup = SetupAsync();
            await _setup;
        }

        // The folder of the tree a key went to, once the render that draws it is made.
        if (_pendingTreeFocus is { } nodeId && IsDisposed is false)
        {
            _pendingTreeFocus = null;
            await FocusTreeNodeAsync(nodeId);
        }

        // The details pane previews its item, once it shows another one.
        if (ShowDetails && IsDisposed is false) StartPreview();

        // The row a listing or a move left current, once the render that draws it has handed the list its rows.
        if (_pendingFocusId is { } id && _list is not null && IsDisposed is false)
        {
            var focus = _pendingFocus;
            _pendingFocusId = null;
            _pendingFocus = false;

            var index = IndexOf(id);
            if (index >= 0)
            {
                if (focus) SendFocus(id);
                await _list.ActivateIndexAsync(index, focus);
            }
        }

        // The field a name is typed in, once it is drawn.
        if (_renaming is { FocusPending: true } rename && IsDisposed is false)
        {
            rename.FocusPending = false;
            await EditNameAsync(rename);
        }

        // The folder the picker's arrow keys are on, scrolled into view.
        if (_pickerReveal && IsDisposed is false)
        {
            _pickerReveal = false;
            try
            {
                await _js.BitFileManagerRevealOption(PickerListId);
            }
            catch (Exception ex) when (ex is JSException or JSDisconnectedException or OperationCanceledException or ObjectDisposedException) { }
        }
    }

    protected override async ValueTask DisposeAsync(bool disposing)
    {
        if (IsDisposed || disposing is false) return;

        // Nothing is left to draw a listing in: what it still returns is dropped.
        _navigation?.Cancel();
        _navigation?.Dispose();
        _navigation = null;
        ResetTree();
        ResetOperations();
        Unsubscribe();
        await ReleasePreviewAsync();

        if (_setup is { } setup)
        {
            try
            {
                // A setup still loading the script when the file manager goes is waited for: a dispose sent before it ran
                // would find nothing to undo, and the listeners it then added would keep the detached root.
                await setup;
                await _js.BitFileManagerDispose(UniqueId);
            }
            catch (Exception ex) when (ex is JSException or JSDisconnectedException or OperationCanceledException or ObjectDisposedException) { }
        }

        _dotnetObj?.Dispose();

        await base.DisposeAsync(disposing);
    }



    private async Task SetupAsync()
    {
        try
        {
            await _js.BitFileManagerSetup(UniqueId, RootElement, _dotnetObj!);
        }
        catch (Exception ex) when (ex is JSException or JSDisconnectedException or OperationCanceledException) { }
    }

    // A new provider, or none: everything read of the old one goes, and the new one is read from the folder asked for.
    private void SwitchProvider()
    {
        _provider = Provider;

        // What the operations held is the old provider's: its jobs, its clipboard's items, a name being typed.
        ResetOperations();
        Subscribe();

        _navigation?.Cancel();
        _navigation?.Dispose();
        _navigation = null;
        _root = null;
        _folder = null;
        _path = [];
        _crumbs = [];
        _items.Clear();
        _itemIndex.Clear();
        _rowsById.Clear();
        _rows = [];
        _history.Clear();
        _historyIndex = -1;
        _loading = false;
        _listed = false;
        _error = null;
        _retry = null;
        _stale = false;
        _targetKnown = false;
        _target = null;
        _anchorId = null;
        _focusId = null;
        ResetTree();
        _ = ReleasePreviewAsync();

        // The search shown, or the filter applied, was of the old storage; the text in the box is applied to the new one once
        // its folder is listed.
        _searchApplied = null;
        _quickFilter = null;
        _keptCount = 0;
        SetSearchShown(false);

        _boundFolderSeen = true;
        _boundFolderId = FolderId;

        if (Provider is not null && _interactive)
        {
            Start(NavigateCoreAsync(FolderId, _BitFileManagerMove.Push, null, focusList: false));
        }
    }

    // Runs a navigation started by a parameter, which nothing awaits: what the app's own callbacks throw in it reaches the
    // renderer as an event handler's exception would.
    private void Start(Task<bool> navigation)
    {
        _running = navigation;

        if (navigation.IsCompleted is false)
        {
            _ = Observe(navigation);
        }
        else if (navigation.Exception is { } exception)
        {
            _ = DispatchExceptionAsync(exception.InnerException ?? exception);
        }

        async Task Observe(Task task)
        {
            try
            {
                await task;
            }
            catch (Exception ex)
            {
                if (IsDisposed) return;
                await DispatchExceptionAsync(ex);
            }
        }
    }

    private Task<bool> GoBackAsync(bool focusList)
    {
        if (IsDisposed || Provider is null || _historyIndex <= 0) return Task.FromResult(false);

        return NavigateCoreAsync(_history[_historyIndex - 1], _BitFileManagerMove.Back, null, focusList);
    }

    private Task<bool> GoForwardAsync(bool focusList)
    {
        if (IsDisposed || Provider is null || _historyIndex < 0 || _historyIndex >= _history.Count - 1) return Task.FromResult(false);

        return NavigateCoreAsync(_history[_historyIndex + 1], _BitFileManagerMove.Forward, null, focusList);
    }

    private Task<bool> GoUpAsync(bool focusList)
    {
        if (IsDisposed || Provider is null || _path.Count < 2) return Task.FromResult(false);

        return NavigateCoreAsync(_path[^2].Id, _BitFileManagerMove.Push, _folder?.Id, focusList);
    }

    // Goes to a folder: reads it, its path, and its items, as they arrive - or, given a text to search for, the items the
    // provider finds for it in the folder and every folder in it, the folder and its path taken as they are when it is the
    // one shown. A newer navigation, or search, cancels this one, and what this one reads after that is dropped. A refresh
    // keeps the items shown until the new ones are all in.
    private async Task<bool> NavigateCoreAsync(string? folderId, _BitFileManagerMove move, string? focusId, bool focusList, string? search = null)
    {
        if (IsDisposed || Provider is not { } provider) return false;

        // A search of nothing is the folder read again.
        if (move == _BitFileManagerMove.Search && search is null) move = _BitFileManagerMove.Refresh;
        var searching = search is not null;

        _navigation?.Cancel();
        _navigation?.Dispose();
        var cts = new CancellationTokenSource();
        _navigation = cts;
        var token = cts.Token;

        var cameFrom = _folder?.Id;
        _target = folderId;
        _targetKnown = true;
        _loading = true;
        if (move != _BitFileManagerMove.Refresh) _error = null;
        StateHasChanged();

        var operation = BitFileManagerOperationKind.Read;
        string? asked = folderId;
        // Whether the folder became the shown one: a failure after that is a failure to read it, which Retry reads again.
        var committed = false;
        // Whether the app's own callbacks are what runs, whose exceptions are the app's even once this one is superseded.
        var inCallbacks = false;
        ChangeLog? log = null;

        try
        {
            BitFileManagerItem folder;
            IReadOnlyList<BitFileManagerItem> path;

            if (move == _BitFileManagerMove.Search && _root is { } knownRoot && _folder is { } shown && _path.Count > 0 && (folderId ?? knownRoot.Id) == shown.Id)
            {
                // A search of the folder shown: it and its path are as the file manager holds them, kept by the changes.
                folder = shown;
                path = _path;
                asked = shown.Id;
                _target = shown.Id;
            }
            else
            {
                if (_root is not { } root)
                {
                    // Kept only while it is still asked for: a provider that ignores the token can return it after another
                    // provider took its place.
                    root = await provider.GetRootAsync(token);
                    if (IsCurrent(cts) is false) return false;
                    _root = root;
                }

                var id = folderId ?? root.Id;
                asked = id;
                _target = id;

                var read = id == root.Id ? root : await provider.GetItemAsync(id, token);
                if (IsCurrent(cts) is false) return false;

                // The id of a file: the folder it is in, with the file current.
                if (read is { IsFolder: false, ParentId: { } parentId })
                {
                    focusId = read.Id;
                    id = parentId;
                    asked = id;
                    _target = id;
                    read = await provider.GetItemAsync(id, token);
                    if (IsCurrent(cts) is false) return false;
                }

                if (read is not { IsFolder: true })
                {
                    throw new BitFileManagerException(BitFileManagerErrorKind.NotFound);
                }

                folder = read;
                path = folder.Id == root.Id ? [root] : [.. await provider.GetAncestorsAsync(folder.Id, token), folder];
                if (IsCurrent(cts) is false) return false;
            }

            // A search, or the folder's items after one, streams in as a folder gone to does, in place of the rows shown.
            var refresh = move == _BitFileManagerMove.Refresh && _folder?.Id == folder.Id && searching is false && _searchShown is false;

            inCallbacks = true;
            await ShowFolderAsync(folder, path, move, refresh, search);
            inCallbacks = false;
            committed = true;
            if (IsCurrent(cts) is false) return false;

            operation = searching ? BitFileManagerOperationKind.Search : BitFileManagerOperationKind.List;

            // The items as they arrive, drawn a tenth of a second apart; a refresh's all at once, in place of the old ones.
            var batch = new List<BitFileManagerItem>();
            var drawn = Stopwatch.GetTimestamp();

            // What changes from here on can be missing from what the listing returns, a page of it read before the change.
            log = StartLogging();

            var source = searching ? provider.SearchAsync(folder.Id, new BitFileManagerSearch { Text = search! }, token) : provider.ListAsync(folder.Id, token);

            await foreach (var item in source)
            {
                if (IsCurrent(cts) is false) return false;
                if (item is null) continue;

                batch.Add(item);

                if (refresh is false && Stopwatch.GetTimestamp() - drawn >= FlushTicks)
                {
                    TakeOverStaleRows();
                    AddItems(batch);
                    TakeLoggedChanges(log, folder);
                    batch.Clear();
                    BuildRows();
                    StateHasChanged();

                    // What a provider that answers at once streams is drawn as it comes, rather than all at its end.
                    await Task.Yield();
                    if (IsCurrent(cts) is false) return false;
                    drawn = Stopwatch.GetTimestamp();
                }
            }

            if (IsCurrent(cts) is false) return false;

            if (refresh)
            {
                _items.Clear();
                _itemIndex.Clear();
            }

            TakeOverStaleRows();

            AddItems(batch);

            // The results drawn, then the paths of the folders they are in that the file manager does not know, read for their
            // locations.
            if (searching)
            {
                BuildRows();
                StateHasChanged();

                await ReadLocationsAsync(provider, cts);
                if (IsCurrent(cts) is false) return false;
            }

            var again = TakeLoggedChanges(log, folder);
            BuildRows();

            // A reset that reaches the list, or a folder gone that the results may be in, has it listed again below: from here
            // on, one does so by itself.
            again = again || log.Resets.Exists(ResetReachesList);
            StopLogging(log);

            _loading = false;
            _listed = true;
            _error = null;
            _retry = null;
            Done(cts);

            // The folder as it is now: a change that came while it was listed has renamed it, say.
            if (_folder?.Id == folder.Id) folder = _folder;

            // The tree's folder takes its subfolders from the listing, which is newer than any listing of the tree's own (and
            // which a search's results are not).
            if (searching is false) TakeFoldersFromListing(folder);

            // What is gone drops out of the selection; an anchor or a focus on a gone item is let go.
            var pruned = NormalizeSelection() || _selectionDirty;
            _selectionDirty = false;
            if (_anchorId is not null && _rowsById.ContainsKey(_anchorId) is false) _anchorId = null;

            // The focus goes to the item asked for, else to the folder the user came from (Up, Back), else stays where it
            // was (a refresh), else to the first item.
            var focus = focusId is not null && _rowsById.ContainsKey(focusId) ? focusId
                      : refresh && _focusId is not null && _rowsById.ContainsKey(_focusId) ? _focusId
                      : cameFrom is not null && _rowsById.ContainsKey(cameFrom) ? cameFrom
                      : _rows.Count > 0 ? _rows[0].Item.Id : null;

            _focusId = focus;
            if (focus is not null)
            {
                _pendingFocusId = focus;
                _pendingFocus = focusList;
            }

            if (refresh is false)
            {
                Announce(searching ? FoundText(folder) : Format(Words.Navigated, folder.Name, CountText(_rows.Count)));
            }

            StateHasChanged();

            if (pruned) await NotifySelectionAsync();

            if (again && IsDisposed is false && _navigation is null && _folder?.Id == folder.Id)
            {
                Start(NavigateCoreAsync(folder.Id, searching ? _BitFileManagerMove.Search : _BitFileManagerMove.Refresh, _focusId, focusList: _pendingFocus, search));
            }

            // The text the app set meanwhile.
            ApplyPendingSearch();

            return true;
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            // A newer navigation, or the file manager gone: nothing of this one is drawn.
            return false;
        }
        catch (Exception) when (token.IsCancellationRequested && inCallbacks is false)
        {
            // A provider that ignores the token and fails later: its failure is dropped as its items would be.
            return false;
        }
        catch (BitFileManagerException ex) when (ex.Kind == BitFileManagerErrorKind.NotFound && IsCurrent(cts) && asked is not null && asked != _root?.Id)
        {
            return await GoneAsync(cts, asked, move, focusList, ex);
        }
        catch (Exception ex) when (IsCurrent(cts))
        {
            await FailAsync(cts, operation, asked, ex, committed && _folder is not null ? (_folder.Id, searching ? _BitFileManagerMove.Search : _BitFileManagerMove.Refresh) : (folderId, move));
            return false;
        }
        finally
        {
            StopLogging(log);
        }
    }

    // The folder gone to: it is the shown one from now on, with its path, and the history and the binding follow it. Its
    // items are read next - or a search's results, given its text; a folder other than the one shown starts with none, and
    // with nothing selected, and ends what the search box did: a search ends with any navigation but its own, a filter with
    // the folder it filtered.
    private async Task ShowFolderAsync(BitFileManagerItem folder, IReadOnlyList<BitFileManagerItem> path, _BitFileManagerMove move, bool refresh, string? search = null)
    {
        // The first folder shown keeps what the app selected in it before it was listed; going from one to another clears it.
        var changed = _folder is not null && _folder.Id != folder.Id;

        var searchEnds = search is null && _searchApplied is not null && (SearchesProvider || changed);
        // A text the app set since, along with the folder say, is left for the folder gone to (ApplyPendingSearch).
        var textCleared = searchEnds && SearchTerm(_searchText) == _searchApplied;
        if (searchEnds) ClearSearch(textCleared);

        // Whether the folder searched has items of its own is read off the rows before they go.
        SetSearchShown(search is not null);

        _folder = folder;
        _path = path;
        _crumbs = BuildCrumbs(path);
        FollowInTree(path);

        switch (move)
        {
            case _BitFileManagerMove.Back:
                _historyIndex = Math.Max(0, _historyIndex - 1);
                break;
            case _BitFileManagerMove.Forward:
                _historyIndex = Math.Min(_history.Count - 1, _historyIndex + 1);
                break;
            case _BitFileManagerMove.Replace when _historyIndex >= 0:
                _history[_historyIndex] = folder.Id;
                break;
            case _BitFileManagerMove.Refresh or _BitFileManagerMove.Search:
                break;
            default:
                if (_historyIndex < 0 || _history[_historyIndex] != folder.Id)
                {
                    _history.RemoveRange(_historyIndex + 1, _history.Count - _historyIndex - 1);
                    _history.Add(folder.Id);
                    _historyIndex = _history.Count - 1;
                }
                break;
        }

        var selectionCleared = false;
        if (refresh is false)
        {
            // The rows of the folder left stay, dimmed, until the first items of this one take their place: the row the
            // focus is on stays in the page, rather than leaving the focus to the body until the new rows are drawn.
            _stale = _rows.Count > 0;
            _listed = false;

            if (changed)
            {
                _anchorId = null;
                _focusId = null;
                selectionCleared = _selected.Count > 0;
                _selected.Clear();
                _attributesVersion++;
            }
        }

        StateHasChanged();

        // The root is null to the binding (FolderId's null shows it), unless the app named it by its id.
        var root = _root?.Id;
        if (Means(_boundFolderId, folder.Id) is false)
        {
            var bound = folder.Id == root ? null : folder.Id;
            _boundFolderId = bound;
            await AssignFolderId(bound);
        }

        if (selectionCleared) await NotifySelectionAsync();

        // Unless the app set another one: in the callbacks above, or along with the folder and not taken yet
        // (TakeBoundSearchText, which follows the navigation the parameters start).
        if (textCleared && _searchText is null && _boundSearchText is not null && SearchText == _boundSearchText)
        {
            _boundSearchText = null;
            await AssignSearchText(null);
        }
    }

    // The folder asked for is not there (any more): the file manager goes to its nearest ancestor that still is - one of
    // the path it knows - or stays where it was for an id it never showed, and says so.
    private async Task<bool> GoneAsync(CancellationTokenSource cts, string goneId, _BitFileManagerMove move, bool focusList, BitFileManagerException ex)
    {
        var provider = Provider!;
        var token = cts.Token;

        var known = _path.ToList();
        var at = known.FindIndex(i => i.Id == goneId);
        var name = at >= 0 ? known[at].Name : goneId;
        var candidates = at >= 0 ? known.Take(at).Reverse().ToList() : Enumerable.Reverse(known).ToList();
        BitFileManagerItem? instead = null;

        try
        {
            foreach (var candidate in candidates)
            {
                var item = candidate.Id == _root?.Id ? _root : await provider.GetItemAsync(candidate.Id, token);
                if (IsCurrent(cts) is false) return false;
                if (item is not { IsFolder: true }) continue;

                instead = item;
                break;
            }
        }
        catch (Exception) when (token.IsCancellationRequested)
        {
            return false;
        }
        catch (Exception other) when (IsCurrent(cts))
        {
            await FailAsync(cts, BitFileManagerOperationKind.Read, goneId, other, (goneId, move));
            return false;
        }

        // Nothing of the path is left: the root, unless it is what failed.
        if (instead is null && _root is { } root && goneId != root.Id) instead = root;

        if (instead is null)
        {
            await FailAsync(cts, BitFileManagerOperationKind.Read, goneId, ex, (goneId, move));
            return false;
        }

        // The folder shown is read again where it is (an id it never showed was asked for); another one takes the gone
        // folder's place in the history.
        var how = instead.Id == _folder?.Id ? _BitFileManagerMove.Refresh : _BitFileManagerMove.Replace;
        var went = await NavigateCoreAsync(instead.Id, how, null, focusList);
        if (went) Announce(Format(Words.FolderGone, name, _folder?.Name ?? instead.Name));
        StateHasChanged();
        return false;
    }

    // A call that failed: its words in place of the list (the provider's own for the user, else the file manager's for the
    // kind), what a Retry asks for again, and the failure to the app.
    private async Task FailAsync(CancellationTokenSource cts, BitFileManagerOperationKind operation, string? id, Exception ex, (string? Id, _BitFileManagerMove Move) retry)
    {
        var message = MessageOf(ex);

        _loading = false;
        _error = message;
        _retry = retry;

        // What failed draws in place of the list, so the rows of a folder left go with it.
        if (_stale)
        {
            TakeOverStaleRows();
            BuildRows();
        }

        Done(cts);
        StateHasChanged();

        await OnError.InvokeAsync(new BitFileManagerErrorEventArgs(operation, id, ex, message));
    }

    private bool IsCurrent(CancellationTokenSource cts) => ReferenceEquals(_navigation, cts) && cts.IsCancellationRequested is false && IsDisposed is false;

    private void Done(CancellationTokenSource cts)
    {
        if (ReferenceEquals(_navigation, cts) is false) return;

        _navigation = null;
        cts.Dispose();
    }

    private string MessageOf(Exception ex)
    {
        if (ex is not BitFileManagerException error) return Words.ErrorOther;

        if (error.UserMessage is { Length: > 0 } message) return message;

        return error.Kind switch
        {
            BitFileManagerErrorKind.NotFound => Words.ErrorNotFound,
            BitFileManagerErrorKind.Denied => Words.ErrorDenied,
            BitFileManagerErrorKind.Conflict => Words.ErrorConflict,
            BitFileManagerErrorKind.InvalidName => Words.ErrorInvalidName,
            BitFileManagerErrorKind.InvalidTarget => Words.ErrorInvalidTarget,
            BitFileManagerErrorKind.TooLarge => Words.ErrorTooLarge,
            BitFileManagerErrorKind.QuotaExceeded => Words.ErrorQuotaExceeded,
            BitFileManagerErrorKind.Unavailable => Words.ErrorUnavailable,
            BitFileManagerErrorKind.NotSupported => Words.ErrorNotSupported,
            _ => Words.ErrorOther
        };
    }

    // The first items of a folder gone to take the place of the rows of the one left, which were kept shown until then.
    private void TakeOverStaleRows()
    {
        if (_stale is false) return;

        _stale = false;
        _items.Clear();
        _itemIndex.Clear();
    }

    // The items of a listing, the same id twice taking the later one's place. A folder a search found writes the locations
    // of the results inside it.
    private void AddItems(List<BitFileManagerItem> batch)
    {
        foreach (var item in batch)
        {
            if (_searchShown && item.IsFolder) KnowFolder(item);

            if (_itemIndex.TryGetValue(item.Id, out var at))
            {
                _items[at] = item;
            }
            else
            {
                _itemIndex[item.Id] = _items.Count;
                _items.Add(item);
            }
        }
    }

    // The rows shown: the items the Filter keeps, and the search box's filter after it, each in its row (the one it had while
    // it is the same instance), sorted. A new list each time, which tells the list its rows changed.
    private void BuildRows()
    {
        var rows = new List<_BitFileManagerRow>(_items.Count);
        var generation = ++_rowsGeneration;
        // The texts are written as a row is drawn, but a sort by type or by location reads every row's; a sort by an app's
        // column reads the value of each row once. A key no column has sorts by name, and so does the location where no
        // column shows it (outside a search).
        var keyColumn = _sort.Key is { } key ? FindColumn(key) : null;
        var sort = (_sort.Key is not null && keyColumn is null) || (_sort.Key is null && _sort.Column == BitFileManagerSortColumn.Location && HasLocationColumn is false)
            ? new BitFileManagerSort(BitFileManagerSortColumn.Name, _sort.Descending)
            : _sort;
        var byType = sort.Key is null && sort.Column == BitFileManagerSortColumn.Type;
        var byLocation = sort.Key is null && sort.Column == BitFileManagerSortColumn.Location;
        var kept = 0;

        foreach (var item in _items)
        {
            if (_filter is not null && _filter(item) is false) continue;

            kept++;
            if (PassesFilter(item) is false) continue;

            if (_rowsById.TryGetValue(item.Id, out var row) is false || ReferenceEquals(row.Item, item) is false)
            {
                row = new _BitFileManagerRow(item);
                _rowsById[item.Id] = row;
            }

            if (byType) WriteTexts(row);
            if (byLocation) WriteLocation(row);
            if (keyColumn is not null) row.SortKey = SortValueOf(keyColumn, item);
            row.Generation = generation;
            rows.Add(row);
        }

        // The rows of the items no longer shown go.
        if (_rowsById.Count != rows.Count)
        {
            foreach (var id in _rowsById.Where(r => r.Value.Generation != generation).Select(r => r.Key).ToList())
            {
                _rowsById.Remove(id);
            }
        }

        // Ranking the names sorts the rows by name, which is the order asked for when it is by name from A to Z.
        var culture = CultureInfo.CurrentCulture;
        var reranked = RankNames(rows, culture);
        if (reranked is false || sort != new BitFileManagerSort(BitFileManagerSortColumn.Name, false))
        {
            rows.Sort(new _BitFileManagerSorter(sort, culture, ranked: true));
        }

        for (var i = 0; i < rows.Count; i++) rows[i].Index = i;

        _rows = rows;
        _keptCount = kept;
        _attributesVersion++;
    }

    // Gives the rows the places of their names in natural order, unless every one of them already has one of the same ranking
    // in the same culture - a sort, a search narrowing the rows - so the names are compared in the culture once per set of
    // rows rather than at every sort. The ranking sorts them by name from A to Z, folders first (whose ranks are never
    // compared with the files'), and two rows of the same name share a rank: names compare as equal only when they are the
    // same characters. Answers whether it ranked them.
    private bool RankNames(List<_BitFileManagerRow> rows, CultureInfo culture)
    {
        var ranking = _nameRanking;
        if (Equals(_nameRankCompare, culture.CompareInfo) && rows.TrueForAll(r => r.NameRanking == ranking)) return false;

        // A provider usually lists a folder in the order of its names already: one look along the rows tells, where a sort
        // compares each of them with a dozen others.
        var byName = new _BitFileManagerSorter(new BitFileManagerSort(BitFileManagerSortColumn.Name, false), culture);
        if (InOrder(rows, byName) is false) rows.Sort(byName);

        ranking = ++_nameRanking;
        _nameRankCompare = culture.CompareInfo;
        var rank = 0;
        for (var i = 0; i < rows.Count; i++)
        {
            if (i > 0 && string.Equals(rows[i].Item.Name, rows[i - 1].Item.Name, StringComparison.Ordinal) is false) rank++;
            rows[i].NameRank = rank;
            rows[i].NameRanking = ranking;
        }

        return true;
    }

    private static bool InOrder(List<_BitFileManagerRow> rows, _BitFileManagerSorter sorter)
    {
        for (var i = 1; i < rows.Count; i++)
        {
            if (sorter.Compare(rows[i - 1], rows[i]) > 0) return false;
        }

        return true;
    }

    // What a column of the app's own sorts an item by.
    private static object? SortValueOf(BitFileManagerColumn column, BitFileManagerItem item) =>
        column.SortValue is { } value ? value(item) : column.Value?.Invoke(item);

    // Whether what the rows are sorted by, where it is the app's own code that says it (the values of its column, the types
    // of its TypeSelector), is no longer what they were sorted by.
    private bool SortValuesChanged(bool typesSelected)
    {
        if (_sort.Key is { } key)
        {
            return FindColumn(key) is { } column && _rows.Exists(r => Equals(r.SortKey, SortValueOf(column, r.Item)) is false);
        }

        return typesSelected && _sort.Column == BitFileManagerSortColumn.Type && _rows.Exists(r => r.TypeText != TypeOf(r.Item, r.Kind));
    }

    // The texts of a row's Modified, Type and Size, written again only once their version moved (OnParametersSet).
    private void WriteTexts(_BitFileManagerRow row)
    {
        if (row.TextsVersion == _textsVersion) return;

        var item = row.Item;
        row.TypeText = TypeOf(item, row.Kind);
        row.ModifiedText = item.Modified is { } modified ? FormatDate(modified) : null;
        row.SizeText = item.IsFolder || item.Size is not { } size ? null : FormatSize(size);
        row.TextsVersion = _textsVersion;
    }

    // The type of an item: the app's, else the one of its kind.
    private string TypeOf(BitFileManagerItem item, _BitFileManagerKind? kind = null) =>
        TypeSelector?.Invoke(item) ?? _BitFileManagerKinds.Type(kind ?? _BitFileManagerKinds.Of(item), item.Name, Words);

    private static string FormatDate(DateTimeOffset date) => date.ToLocalTime().ToString("g", CultureInfo.CurrentCulture);

    // The icon of an item: the app's (its classes, and the ligature some sets write as text), else the one of its kind.
    private (string Class, string? Content) IconOf(BitFileManagerItem item, _BitFileManagerKind kind)
    {
        if (IconSelector?.Invoke(item) is { IsEmpty: false } icon)
        {
            var css = icon.GetCssClasses();
            return (item.IsFolder ? $"bit-flm-ico bit-flm-fld {css}" : $"bit-flm-ico {css}", icon.Content);
        }

        return (_BitFileManagerKinds.Icon(kind), null);
    }

    // A row's icon, read again only once its version moved (OnParametersSet).
    private void WriteIcon(_BitFileManagerRow row)
    {
        if (row.IconVersion == _iconsVersion) return;

        (row.IconClass, row.IconContent) = IconOf(row.Item, row.Kind);
        row.IconVersion = _iconsVersion;
    }

    // The words the texts of the rows are written with.
    private static string[] RowWords(BitFileManagerStrings words) =>
    [
        words.KindArchive, words.KindAudio, words.KindCode, words.KindDocument, words.KindFile, words.KindFileWithExtension,
        words.KindFolder, words.KindImage, words.KindPdf, words.KindPresentation, words.KindSpreadsheet, words.KindText,
        words.KindVideo, words.SizeBytes, words.SizeGigabytes, words.SizeKilobytes, words.SizeMegabytes, words.SizeOneByte,
        words.SizeTerabytes
    ];

    private string FormatSize(long size)
    {
        if (FileSizeFormatter is { } formatter) return formatter(size);

        var words = Words;
        if (size == 1) return words.SizeOneByte;
        if (size < 1024) return Format(words.SizeBytes, size);

        string[] units = [words.SizeKilobytes, words.SizeMegabytes, words.SizeGigabytes, words.SizeTerabytes];
        double value = size;
        var unit = -1;
        while (value >= 1024 && unit < units.Length - 1)
        {
            value /= 1024;
            unit++;
        }

        // One decimal under ten (2.4 MB), none above it (24 MB), as file managers write them.
        var number = value < 10 ? Math.Round(value, 1, MidpointRounding.AwayFromZero) : Math.Round(value, 0, MidpointRounding.AwayFromZero);
        return Format(units[unit], number.ToString(value < 10 ? "0.#" : "0", CultureInfo.CurrentCulture));
    }

    private List<BitBreadcrumbItem> BuildCrumbs(IReadOnlyList<BitFileManagerItem> path)
    {
        var crumbs = new List<BitBreadcrumbItem>(path.Count);
        for (var i = 0; i < path.Count; i++)
        {
            crumbs.Add(new BitBreadcrumbItem { Key = path[i].Id, Text = path[i].Name, IsSelected = i == path.Count - 1 });
        }

        return crumbs;
    }

    private async Task OpenCrumbAsync(BitBreadcrumbItem crumb)
    {
        if (Disabled || crumb.Key is null || crumb.Key == _folder?.Id) return;

        // A crumb is an ancestor: going to it puts the focus on the folder the user came from inside it, as Up does.
        var from = _path.SkipWhile(p => p.Id != crumb.Key).Skip(1).FirstOrDefault()?.Id;
        await NavigateCoreAsync(crumb.Key, _BitFileManagerMove.Push, from, focusList: false);
    }

    // Whether the binding's value means the folder: null means the root.
    private bool Means(string? bound, string? folderId) => folderId is not null && (bound ?? _root?.Id) == folderId;

    // Whether the folder an id (null: the root) names is the one the latest navigation went to, or is going to.
    private bool IsShownOrGoing(string? folderId)
    {
        if (_targetKnown is false) return false;

        // The root, asked for before it was known.
        if (_target is null) return folderId is null;

        return (folderId ?? _root?.Id) == _target;
    }

    private int IndexOf(string? id) => id is not null && _rowsById.TryGetValue(id, out var row) && row.Index < _rows.Count && ReferenceEquals(_rows[row.Index], row) ? row.Index : -1;



    // A row's attributes: its place among the rows, whether it is selected, the Escape claim, and its handlers. Kept between
    // the renders that change none of them.
    private IReadOnlyDictionary<string, object>? RowAttributes(_BitFileManagerRow row)
    {
        if (row.Attributes is { } kept && row.AttributesVersion == _attributesVersion && row.AttributesIndex == row.Index) return kept;

        var attributes = row.Attributes ??= new Dictionary<string, object>(8, StringComparer.Ordinal);
        attributes.Clear();

        var tiles = View == BitFileManagerView.Tiles;

        if (tiles)
        {
            // An option is named by its name alone, and described by its type and size (a text of its own the tile holds,
            // which would otherwise be read as part of its name).
            attributes["aria-label"] = row.Item.Name;
            attributes["aria-describedby"] = TileDescriptionId(row);
        }
        else
        {
            attributes["aria-rowindex"] = (row.Index + 2).ToString(CultureInfo.InvariantCulture);
        }

        // A cut item is dimmed until it is pasted, and the row a name is typed over is drawn above the rows after it, which
        // its warning reaches over.
        var cut = _cutIds.Count > 0 && _cutIds.Contains(row.Item.Id);
        var renaming = IsRenaming(row.Item.Id, inTree: false);
        string? selectedClasses = null;

        if (SelectionMode != BitSelectionMode.None)
        {
            var selected = _selected.Contains(row.Item.Id);
            attributes["aria-selected"] = selected ? "true" : "false";

            if (selected)
            {
                var (selectedClass, selectedStyle, own) = tiles
                    ? (Classes?.SelectedTile, Styles?.SelectedTile, "bit-flm-tsl")
                    : (Classes?.SelectedRow, Styles?.SelectedRow, "bit-flm-sel");
                selectedClasses = selectedClass is { Length: > 0 } ? $"{own} {selectedClass}" : own;
                if (selectedStyle is { Length: > 0 }) attributes["style"] = selectedStyle;
            }
        }

        if (selectedClasses is not null || cut || renaming)
        {
            attributes["class"] = BitStringJoin.Join(' ', selectedClasses, cut ? "bit-flm-cut" : null, renaming ? "bit-flm-ren" : null) ?? string.Empty;
        }

        if (EscapeClaim is { } claim) attributes["data-bit-esc"] = claim;

        // What a drag does with the item: it can be dragged, and, a folder the user may write into, it takes a drop (BL-56 §7).
        var effects = DragEffects;
        if (IsDraggable(row.Item, effects, renaming)) attributes["draggable"] = "true";
        if (row.Item.IsFolder && Allows(row.Item, BitFileManagerPermissions.Write) && (effects is not null || OffersUpload))
        {
            attributes["data-bit-flm-fld"] = "true";
        }

        if (Disabled is false)
        {
            row.OnClick ??= EventCallback.Factory.Create<MouseEventArgs>(this, e => OnRowClickAsync(row, e));
            row.OnDoubleClick ??= EventCallback.Factory.Create<MouseEventArgs>(this, e => OnRowDoubleClickAsync(row, e));
            row.OnKeyDown ??= EventCallback.Factory.Create<KeyboardEventArgs>(this, e => OnRowKeyDownAsync(row, e));
            row.OnPointerDown ??= EventCallback.Factory.Create<PointerEventArgs>(this, e => _pointerType = e.PointerType);

            attributes["onclick"] = row.OnClick;
            attributes["ondblclick"] = row.OnDoubleClick;
            attributes["onkeydown"] = row.OnKeyDown;
            attributes["onpointerdown"] = row.OnPointerDown;
        }

        row.AttributesVersion = _attributesVersion;
        row.AttributesIndex = row.Index;

        return attributes;
    }

    private async Task OnRowClickAsync(_BitFileManagerRow row, MouseEventArgs e)
    {
        if (IsDisposing || Disabled) return;

        var touch = _pointerType == "touch";
        _pointerType = null;
        _focusSent = null;

        // A tap opens, as a double click does; while something is selected, it adds to the selection or takes from it.
        if (touch && e.ShiftKey is false && e.CtrlKey is false && e.MetaKey is false)
        {
            if (_selected.Count > 0 && SelectionMode != BitSelectionMode.None)
            {
                await ToggleAsync(row);
                return;
            }

            await OpenAsync(row, focusList: true);
            return;
        }

        var ctrl = e.CtrlKey || e.MetaKey;

        if (SelectionMode == BitSelectionMode.Multiple && e.ShiftKey)
        {
            await SelectRangeAsync(_anchorId, row, keepOthers: ctrl, announce: false);
        }
        else if (SelectionMode != BitSelectionMode.None && ctrl)
        {
            await ToggleAsync(row);
        }
        else if (SelectionMode != BitSelectionMode.None)
        {
            await SelectOnlyAsync(row);
        }

        _focusId = row.Item.Id;
        StateHasChanged();

        // The click put the focus on the row: the list's tab stop follows it.
        if (_list is not null) await _list.ActivateIndexAsync(row.Index, focus: false);
    }

    private Task OnRowDoubleClickAsync(_BitFileManagerRow row, MouseEventArgs e)
    {
        if (IsDisposing || Disabled || e.ShiftKey || e.CtrlKey || e.MetaKey) return Task.CompletedTask;

        return OpenAsync(row, focusList: true);
    }

    private async Task OnCheckClickAsync(_BitFileManagerRow row)
    {
        if (IsDisposing || Disabled || SelectionMode == BitSelectionMode.None) return;

        _focusSent = null;
        _pointerType = null;
        await ToggleAsync(row);
        _focusId = row.Item.Id;
        StateHasChanged();

        if (_list is not null) await _list.ActivateIndexAsync(row.Index, focus: false);
    }

    private async Task OnRowKeyDownAsync(_BitFileManagerRow row, KeyboardEventArgs e)
    {
        // A key pressed inside a cell of the app's template is its field's or its button's: Delete takes a letter, never the
        // items. Escape alone is the row's there too, which claims it (EscapeClaim).
        var inCell = row.KeyInCell;
        row.KeyInCell = false;
        if (inCell && e.Key != "Escape") return;

        if (IsDisposing || Disabled || e.IsComposing) return;

        var ctrl = e.CtrlKey || e.MetaKey;
        var key = e.Key;

        // Alt+arrows are the script's (Shortcut): they work anywhere in the file manager.
        if (e.AltKey) return;

        // A key pressed before the focus the last one sent got there (a fast second press, a held key's repeats) was heard
        // by the row the focus was leaving: it goes on from where the focus was sent. Once a key comes from there, the focus
        // has arrived.
        if (_focusSent is { } sent)
        {
            var at = IndexOf(sent);
            if (sent == row.Item.Id || at < 0 || Environment.TickCount64 - _focusSentAt > FocusArrivalMilliseconds)
            {
                _focusSent = null;
            }
            else
            {
                row = _rows[at];
            }
        }

        if (NavigationKeys.Contains(key) && e.MetaKey is false)
        {
            await MoveAsync(row, key, e.ShiftKey, e.CtrlKey);
            return;
        }

        // In tiles, Left and Right move along a row: the other way round in a layout read right to left.
        if (key is "ArrowLeft" or "ArrowRight" && e.MetaKey is false && View == BitFileManagerView.Tiles)
        {
            var rtl = await IsRtlArrowAsync(_js, key);
            await MoveAsync(row, rtl ? (key == "ArrowLeft" ? "ArrowRight" : "ArrowLeft") : key, e.ShiftKey, e.CtrlKey);
            return;
        }

        switch (key)
        {
            case "Enter" when ctrl is false && e.ShiftKey is false:
                await OpenAsync(row, focusList: true);
                return;
            case "Backspace" when ctrl is false && e.ShiftKey is false:
                await GoUpAsync(focusList: true);
                return;
            case " " when e.MetaKey is false:
                await SpaceAsync(row, e.CtrlKey, e.ShiftKey);
                return;
            case "a" or "A" when ctrl && e.ShiftKey is false:
                await SelectAllAsync(announce: true);
                return;
            case "Escape" when ctrl is false && e.ShiftKey is false:
                if (EscapeClaim is not null) await ClearSelectionAsync();
                return;
            case "F2" when ctrl is false && e.ShiftKey is false:
                StartRename(row.Item, inTree: false);
                return;
            case "Delete" when ctrl is false && e.ShiftKey is false:
                await RequestDeleteAsync(Targets(), focusList: true);
                return;
            case "c" or "C" when ctrl && e.ShiftKey is false:
                SetClipboard(Targets(), cut: false);
                return;
            case "x" or "X" when ctrl && e.ShiftKey is false:
                SetClipboard(Targets(), cut: true);
                return;
            case "v" or "V" when ctrl && e.ShiftKey is false:
                await PasteAsync(_folder, focusList: true);
                return;
        }

        if (key.Length == 1 && ctrl is false && char.IsControl(key[0]) is false && char.IsWhiteSpace(key[0]) is false)
        {
            await TypeAheadAsync(row, key);
        }
    }

    // A key that moves through the list: the selection follows the focus, Shift extends it from the anchor, and Ctrl moves
    // the focus alone.
    private async Task MoveAsync(_BitFileManagerRow from, string key, bool shift, bool ctrl)
    {
        if (_list is null || _rows.Count == 0) return;

        var index = _list.KeyTarget(key, from.Index);
        if (index < 0) return;

        var target = _rows[index];

        if (shift && SelectionMode == BitSelectionMode.Multiple)
        {
            await SelectRangeAsync(_anchorId ?? from.Item.Id, target, keepOthers: ctrl, announce: true);
        }
        else if (ctrl is false && SelectionMode != BitSelectionMode.None)
        {
            await SelectOnlyAsync(target);
        }

        SendFocus(target.Item.Id);
        _focusId = target.Item.Id;
        StateHasChanged();

        await _list.ActivateIndexAsync(index, focus: true);
    }

    private async Task SpaceAsync(_BitFileManagerRow row, bool ctrl, bool shift)
    {
        if (SelectionMode == BitSelectionMode.None) return;

        if (shift && SelectionMode == BitSelectionMode.Multiple)
        {
            await SelectRangeAsync(_anchorId ?? row.Item.Id, row, keepOthers: ctrl, announce: true);
        }
        else if (ctrl)
        {
            await ToggleAsync(row);
        }
        else
        {
            await SelectOnlyAsync(row);
        }

        _focusId = row.Item.Id;
        StateHasChanged();
    }

    // Typing jumps to the next item whose name starts with what was typed (within a second of each letter). A letter typed
    // again and again goes from one item starting with it to the next.
    private async Task TypeAheadAsync(_BitFileManagerRow row, string key)
    {
        if (_list is null || _rows.Count == 0) return;

        var now = Environment.TickCount64;
        if (now - _typedAt > TypeaheadMilliseconds) _typed = string.Empty;
        _typedAt = now;
        _typed += key;

        var repeated = _typed.All(c => char.ToUpperInvariant(c) == char.ToUpperInvariant(_typed[0]));
        var search = repeated ? _typed[..1] : _typed;
        var start = repeated ? row.Index + 1 : row.Index;
        var compare = CultureInfo.CurrentCulture.CompareInfo;

        for (var k = 0; k < _rows.Count; k++)
        {
            var candidate = _rows[(start + k) % _rows.Count];
            if (compare.IsPrefix(candidate.Item.Name, search, CompareOptions.IgnoreCase) is false) continue;

            if (SelectionMode != BitSelectionMode.None) await SelectOnlyAsync(candidate);

            SendFocus(candidate.Item.Id);
            _focusId = candidate.Item.Id;
            StateHasChanged();
            await _list.ActivateIndexAsync(candidate.Index, focus: true);
            return;
        }
    }

    private void SendFocus(string id)
    {
        _focusSent = id;
        _focusSentAt = Environment.TickCount64;
    }

    private Task OpenAsync(_BitFileManagerRow row, bool focusList)
    {
        if (row.Item.IsFolder) return NavigateCoreAsync(row.Item.Id, _BitFileManagerMove.Push, null, focusList);

        return OnOpen.InvokeAsync(row.Item);
    }

    private async Task SelectOnlyAsync(_BitFileManagerRow row)
    {
        _anchorId = row.Item.Id;

        if (_selected.Count == 1 && _selected.Contains(row.Item.Id)) return;

        _selected.Clear();
        _selected.Add(row.Item.Id);
        await NotifySelectionAsync();
    }

    private async Task ToggleAsync(_BitFileManagerRow row)
    {
        _anchorId = row.Item.Id;

        if (_selected.Remove(row.Item.Id) is false)
        {
            if (SelectionMode == BitSelectionMode.Single) _selected.Clear();
            _selected.Add(row.Item.Id);
        }

        await NotifySelectionAsync();
    }

    // The rows from the anchor to the row, in place of the selection or added to it; the anchor stays where it is.
    private async Task SelectRangeAsync(string? anchorId, _BitFileManagerRow row, bool keepOthers, bool announce)
    {
        // The range keeps the anchor it starts from, so the next Shift move or click extends it from there.
        var anchor = IndexOf(anchorId);
        if (anchor < 0) anchor = row.Index;
        _anchorId = _rows[anchor].Item.Id;

        if (keepOthers is false) _selected.Clear();

        var (from, to) = anchor <= row.Index ? (anchor, row.Index) : (row.Index, anchor);
        for (var i = from; i <= to; i++) _selected.Add(_rows[i].Item.Id);

        if (announce) Announce(Format(Words.Selected, _selected.Count));

        await NotifySelectionAsync();
    }

    private async Task SelectAllAsync(bool announce)
    {
        if (SelectionMode != BitSelectionMode.Multiple || _rows.Count == 0) return;

        foreach (var row in _rows) _selected.Add(row.Item.Id);

        if (announce) Announce(Format(Words.Selected, _selected.Count));

        await NotifySelectionAsync();
        StateHasChanged();
    }

    private async Task ClearSelectionAsync()
    {
        if (_selected.Count == 0) return;

        _selected.Clear();
        await NotifySelectionAsync();
        StateHasChanged();
    }

    // The header's checkbox: every row shown, or none when all of them are.
    private async Task ToggleAllAsync()
    {
        if (Disabled || SelectionMode != BitSelectionMode.Multiple || _rows.Count == 0) return;

        if (_rows.All(r => _selected.Contains(r.Item.Id)))
        {
            await ClearSelectionAsync();
        }
        else
        {
            await SelectAllAsync(announce: true);
        }
    }

    // Leaves of the selection what the SelectionMode allows and, once the folder is listed, what is in it: until then its
    // ids wait for it. Returns whether anything went.
    private bool NormalizeSelection()
    {
        if (_selected.Count == 0) return false;

        var count = _selected.Count;

        if (SelectionMode == BitSelectionMode.None)
        {
            _selected.Clear();
        }
        else if (_listed)
        {
            if (_loading is false) _selected.RemoveWhere(id => _itemIndex.ContainsKey(id) is false);

            if (SelectionMode == BitSelectionMode.Single && _selected.Count > 1)
            {
                var kept = SelectedIds?.FirstOrDefault(id => id is not null && _selected.Contains(id)) ?? SelectedInOrder()[0];
                _selected.Clear();
                _selected.Add(kept);
            }
        }

        if (_selected.Count == count) return false;

        _attributesVersion++;
        _refusedSelection = SelectedIds?.ToArray();
        return true;
    }

    // The selection changed: the rows draw it again, and the binding hears it, in the order of the rows.
    private async Task NotifySelectionAsync()
    {
        _attributesVersion++;
        _selectionUnsaid = false;

        var ids = SelectedInOrder();
        _boundSelection = ids;
        await AssignSelectedIds(ids);
    }

    private string[] SelectedInOrder()
    {
        if (_selected.Count == 0) return [];

        var ids = new List<string>(_selected.Count);
        foreach (var row in _rows)
        {
            if (_selected.Contains(row.Item.Id)) ids.Add(row.Item.Id);
        }

        // Ids not shown (set by the app before the folder was listed) keep their place after the shown ones.
        if (ids.Count < _selected.Count)
        {
            ids.AddRange(_selected.Where(s => _rowsById.ContainsKey(s) is false));
        }

        return [.. ids];
    }

    private async Task SortByAsync(BitFileManagerColumn column)
    {
        if (Disabled || column.Sortable is false) return;

        // The column sorted already turns around; another one starts from its first direction. The sort names the column
        // clicked, never a key no column has, which only fell back to the names.
        var descending = IsSortedBy(column) && _sort.Descending is false;
        var sort = column.BuiltIn is { } builtIn ? new BitFileManagerSort(builtIn, descending) : BitFileManagerSort.ByKey(column.SortKey!, descending);
        _sort = sort;
        _boundSort = sort;
        BuildRows();
        StateHasChanged();

        await AssignSort(sort);

        // The current item stays current where the sort moved it.
        var index = IndexOf(_focusId);
        if (index >= 0 && _list is not null) await _list.ActivateIndexAsync(index, focus: false);
    }

    private void Announce(string words)
    {
        _announcedAlt = !_announcedAlt;
        _announcement = _announcedAlt ? words : $"{words} ";
    }

    private string CountText(int count) => count == 1 ? Words.OneItem : Format(Words.ItemCount, count);

    // The status bar: how many items there are, and how many are selected, with the size of the files among them.
    private string StatusText
    {
        get
        {
            if (_rows.Count == 0 && _listed is false) return string.Empty;

            // The rows of the folder left, until the new ones arrive, are not what the count would be of.
            if (_stale) return _searchShown ? Words.Searching : Words.Loading;

            var text = CountText(_rows.Count);
            if (_selected.Count == 0) return text;

            return $"{text}, {SelectedText()}";
        }
    }

    // How many items are selected, and the size of the files among them.
    private string SelectedText()
    {
        long size = 0;
        var sized = false;
        foreach (var id in _selected)
        {
            if (_rowsById.TryGetValue(id, out var row) && row.Item is { IsFolder: false, Size: { } bytes })
            {
                size += bytes;
                sized = true;
            }
        }

        return sized ? Format(Words.SelectedWithSize, _selected.Count, FormatSize(size)) : Format(Words.Selected, _selected.Count);
    }

    private string? AriaSort(BitFileManagerColumn column) =>
        IsSortedBy(column) is false ? null : _sort.Descending ? "descending" : "ascending";

    // Whether the items are sorted by the column: a built-in one while no app's column is named, an app's one by its key. A
    // sort by a key no column has sorts by name.
    private bool IsSortedBy(BitFileManagerColumn column)
    {
        if (_sort.Key is { } key)
        {
            if (column.SortKey == key) return true;
            return column.BuiltIn == BitFileManagerSortColumn.Name && FindColumn(key) is null;
        }

        // A sort by location where no column shows it (outside a search) sorts by name.
        if (_sort.Column == BitFileManagerSortColumn.Location && HasLocationColumn is false) return column.BuiltIn == BitFileManagerSortColumn.Name;

        return column.BuiltIn == _sort.Column;
    }

    private string AllChecked
    {
        get
        {
            if (_selected.Count == 0 || _rows.Count == 0) return "false";

            var selected = 0;
            foreach (var row in _rows)
            {
                if (_selected.Contains(row.Item.Id)) selected++;
            }

            return selected == _rows.Count ? "true" : selected == 0 ? "false" : "mixed";
        }
    }

    private static string Format(string format, params object[] args) => string.Format(CultureInfo.CurrentCulture, format, args);

    // A row's cells: its checkbox (with Multiple), then a cell per column - the icon and the name, when it was last changed,
    // its type and its size, or a value or a template of the app's. Text only, never markup: a name is whatever the provider
    // holds. A template that puts components in is drawn behind a gate, again only when the item or a parameter changed.
    private void BuildRow(RenderTreeBuilder builder, _BitFileManagerRow row)
    {
        var item = row.Item;

        WriteTexts(row);

        if (SelectionMode == BitSelectionMode.Multiple)
        {
            builder.OpenElement(0, "div");
            builder.AddAttribute(1, "role", "gridcell");
            builder.AddAttribute(2, "class", "bit-flm-cel bit-flm-cck");
            BuildCheck(builder, row);
            builder.CloseElement();
        }

        foreach (var state in _columns)
        {
            var column = state.Column;
            var renaming = ReferenceEquals(state, RenameColumn) && IsRenaming(item.Id, inTree: false);

            builder.OpenRegion(10);
            builder.OpenElement(0, "div");
            builder.AddAttribute(1, "role", "gridcell");

            // No column of the names is shown: the name is typed in this one, laid out as that one is.
            if (renaming && column.BuiltIn != BitFileManagerSortColumn.Name)
            {
                builder.AddAttribute(2, "class", $"{state.CellClass} bit-flm-cnm");
                BuildRenameInput(builder, _renaming!);
                builder.CloseElement();
                builder.CloseRegion();
                continue;
            }

            builder.AddAttribute(2, "class", state.CellClass);

            if (column.Template is not null && column.BuiltIn is null && Disabled is false)
            {
                if (row.OnCellKeyDown.HasDelegate is false)
                {
                    row.OnCellKeyDown = EventCallback.Factory.Create<KeyboardEventArgs>(this, () => row.KeyInCell = true);
                }

                builder.AddAttribute(3, "onkeydown", row.OnCellKeyDown);
            }

            switch (column.BuiltIn)
            {
                case BitFileManagerSortColumn.Name:
                    WriteIcon(row);
                    builder.OpenElement(4, "i");
                    builder.AddAttribute(5, "class", row.IconClass);
                    builder.AddAttribute(6, "aria-hidden", "true");
                    builder.AddContent(7, row.IconContent);
                    builder.CloseElement();
                    if (renaming)
                    {
                        BuildRenameInput(builder, _renaming!);
                    }
                    else
                    {
                        builder.OpenElement(8, "span");
                        builder.AddAttribute(9, "class", "bit-flm-nam");
                        builder.AddAttribute(10, "title", item.Name);
                        builder.AddContent(11, item.Name);
                        builder.CloseElement();
                        BuildMore(builder, row);
                    }
                    break;
                case BitFileManagerSortColumn.Modified:
                    builder.AddContent(12, row.ModifiedText);
                    break;
                case BitFileManagerSortColumn.Type:
                    builder.AddContent(13, row.TypeText);
                    break;
                case BitFileManagerSortColumn.Size:
                    builder.AddContent(14, row.SizeText);
                    break;
                case BitFileManagerSortColumn.Location:
                    WriteLocation(row);
                    builder.AddAttribute(18, "title", row.LocationText);
                    builder.AddContent(19, row.LocationText);
                    break;
                default:
                    if (column.Template is { } template)
                    {
                        if (state.Gates(item))
                        {
                            builder.OpenRegion(15);
                            BitItemGate.Open(builder, null, new BitItemState<BitFileManagerItem>(item, _columnsVersion), state.Gated);
                            builder.CloseRegion();
                        }
                        else
                        {
                            builder.AddContent(16, template(item));
                        }
                    }
                    else
                    {
                        builder.AddContent(17, column.Value?.Invoke(item));
                    }
                    break;
            }

            builder.CloseElement();
            builder.CloseRegion();
        }
    }

    // A tile: its checkbox (with Multiple), its thumbnail - or the large icon of its kind - and its name over two lines, and
    // its type and size, which describe the option (aria-describedby) and are not shown.
    private void BuildTile(RenderTreeBuilder builder, _BitFileManagerRow row)
    {
        var item = row.Item;

        WriteTexts(row);
        WriteIcon(row);

        builder.OpenElement(0, "div");
        builder.AddAttribute(1, "class", "bit-flm-tcd");

        if (SelectionMode == BitSelectionMode.Multiple) BuildCheck(builder, row);

        // A thumbnail only from an address the browser may load as an image (BL-56 §5): never a script's.
        if (_BitFileManagerKinds.SafeUrl(item.ThumbnailUrl) is { } thumbnail)
        {
            builder.OpenElement(3, "img");
            builder.AddAttribute(4, "class", "bit-flm-thm");
            builder.AddAttribute(5, "src", thumbnail);
            builder.AddAttribute(6, "alt", string.Empty);
            builder.AddAttribute(7, "loading", "lazy");
            builder.AddAttribute(8, "draggable", "false");
            builder.CloseElement();
        }
        else
        {
            builder.OpenElement(9, "i");
            builder.AddAttribute(10, "class", $"{row.IconClass} bit-flm-tic");
            builder.AddAttribute(11, "aria-hidden", "true");
            builder.AddContent(12, row.IconContent);
            builder.CloseElement();
        }

        if (IsRenaming(item.Id, inTree: false))
        {
            BuildRenameInput(builder, _renaming!);
        }
        else
        {
            builder.OpenElement(13, "span");
            builder.AddAttribute(14, "class", "bit-flm-tnm");
            builder.AddAttribute(15, "title", item.Name);
            builder.AddContent(16, item.Name);
            builder.CloseElement();
            BuildMore(builder, row);
        }
        builder.CloseElement();

        builder.OpenElement(17, "span");
        builder.AddAttribute(18, "id", TileDescriptionId(row));
        builder.AddAttribute(19, "class", "bit-flm-tds");
        // A result of a search says where it is too.
        var description = row.SizeText is null ? row.TypeText : $"{row.TypeText}, {row.SizeText}";
        if (_searchShown)
        {
            WriteLocation(row);
            if (row.LocationText is { Length: > 0 } location) description = $"{description}, {location}";
        }

        builder.AddContent(20, description);
        builder.CloseElement();
    }

    // The checkbox of a row or a tile, drawn for the pointer (a screen reader hears aria-selected on the row, and selects
    // with Space); its click selects without leaving the other items.
    private void BuildCheck(RenderTreeBuilder builder, _BitFileManagerRow row)
    {
        builder.OpenRegion(100);
        builder.OpenElement(0, "span");
        builder.AddAttribute(1, "class", "bit-flm-chk");
        builder.AddAttribute(2, "aria-hidden", "true");
        if (Disabled is false)
        {
            if (row.OnCheckClick.HasDelegate is false)
            {
                row.OnCheckClick = EventCallback.Factory.Create<MouseEventArgs>(this, () => OnCheckClickAsync(row));
            }

            builder.AddAttribute(3, "onclick", row.OnCheckClick);
            builder.AddEventStopPropagationAttribute(4, "onclick", true);
            builder.AddEventStopPropagationAttribute(5, "ondblclick", true);
        }
        builder.OpenElement(6, "span");
        builder.AddAttribute(7, "class", "bit-flm-chb");
        builder.OpenElement(8, "i");
        builder.AddAttribute(9, "class", "bit-flm-chi bit-icon bit-icon--CheckMark");
        builder.CloseElement();
        builder.CloseElement();
        builder.CloseElement();
        builder.CloseRegion();
    }

    // A row's or a tile's More button, drawn for the pointer (a keyboard opens the same menu with Shift+F10 or the Menu key,
    // and a touch screen, which has no right-click, shows it always): it opens the item's context menu.
    private void BuildMore(RenderTreeBuilder builder, _BitFileManagerRow row)
    {
        if (Disabled || _interactive is false || Provider is null) return;

        if (row.OnMoreClick.HasDelegate is false)
        {
            row.OnMoreClick = EventCallback.Factory.Create<MouseEventArgs>(this, e => OnMoreClickAsync(row, e));
        }

        builder.OpenRegion(400);
        builder.OpenElement(0, "span");
        builder.AddAttribute(1, "class", "bit-flm-mor");
        builder.AddAttribute(2, "title", Words.MoreOptions);
        builder.AddAttribute(3, "aria-hidden", "true");
        builder.AddAttribute(4, "onclick", row.OnMoreClick);
        builder.AddEventStopPropagationAttribute(5, "onclick", true);
        builder.AddEventStopPropagationAttribute(6, "ondblclick", true);
        builder.OpenElement(7, "i");
        builder.AddAttribute(8, "class", "bit-icon bit-icon--More");
        builder.CloseElement();
        builder.CloseElement();
        builder.CloseRegion();
    }

    // The id of the text that describes a tile.
    private string TileDescriptionId(_BitFileManagerRow row) => string.Create(CultureInfo.InvariantCulture, $"{_Id}-td{row.Index}");
}
