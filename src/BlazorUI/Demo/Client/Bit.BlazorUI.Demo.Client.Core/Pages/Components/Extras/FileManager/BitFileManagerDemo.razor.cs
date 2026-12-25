using System.Text;

namespace Bit.BlazorUI.Demo.Client.Core.Pages.Components.Extras.FileManager;

public partial class BitFileManagerDemo
{
    private readonly List<ComponentParameter> componentParameters =
    [
        new()
        {
            Name = "Classes",
            Type = "BitFileManagerClassStyles?",
            DefaultValue = "null",
            Description = "Custom CSS classes for different parts of the file manager.",
            LinkType = LinkType.Link,
            Href = "#class-styles",
        },
        new()
        {
            Name = "Columns",
            Type = "IEnumerable<BitFileManagerColumn>?",
            DefaultValue = "null",
            Description = "The columns of the details view, in their order: the built-in ones (BitFileManagerColumn.Name, Modified, Type, Size) and the app's own, each showing a value or a template of every item. Keep the list in a field: columns made anew on every render are taken for new ones. Unset, the four built-in columns.",
            LinkType = LinkType.Link,
            Href = "#file-manager-column",
        },
        new()
        {
            Name = "DetailsTemplate",
            Type = "RenderFragment<BitFileManagerItem>?",
            DefaultValue = "null",
            Description = "What the details pane shows of the current item in place of its name and its properties (type, size, dates and location). The preview above it stays, unless PreviewTemplate replaces it too.",
            LinkType = LinkType.Link,
            Href = "#file-manager-item",
        },
        new()
        {
            Name = "EmptyTemplate",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "What the file manager shows in place of the list for a folder with no items (none the Filter keeps), in place of EmptyText.",
        },
        new()
        {
            Name = "EmptyText",
            Type = "string?",
            DefaultValue = "null",
            Description = "What the file manager says in place of the list for a folder with no items. Unset, the NoItemsFound of BitStrings.Current.",
        },
        new()
        {
            Name = "FileSizeFormatter",
            Type = "Func<long, string>?",
            DefaultValue = "null",
            Description = "Writes a size, in bytes, for the Size column and the status bar. Without it, a size under a kilobyte is written in bytes, and a larger one in KB, MB, GB or TB with up to one decimal (the size words of the Strings).",
        },
        new()
        {
            Name = "Filter",
            Type = "Func<BitFileManagerItem, bool>?",
            DefaultValue = "null",
            Description = "Which of the items of a folder are shown, applied before anything else: images alone in a picker, no hidden files. A folder whose every item it leaves out is shown as empty.",
            LinkType = LinkType.Link,
            Href = "#file-manager-item",
        },
        new()
        {
            Name = "FolderId",
            Type = "string?",
            DefaultValue = "null",
            Description = "The id of the folder shown; null for the root. Bind it (@bind-FolderId) to follow where the user goes, and set it to send the file manager to a folder, which it goes to as if the user had. An id of a file shows the folder it is in, with the file current; an id that is not there leaves the file manager where it is (or at the root), and says so.",
        },
        new()
        {
            Name = "FolderIdChanged",
            Type = "EventCallback<string?>",
            DefaultValue = "",
            Description = "The callback raised with the id of the folder the file manager went to (null for the root).",
        },
        new()
        {
            Name = "IconSelector",
            Type = "Func<BitFileManagerItem, BitIconInfo?>?",
            DefaultValue = "null",
            Description = "The icon of an item, in place of the one of its kind, in the list, the tiles, the tree and the details pane: a glyph of an icon set (BitIconInfo.Bit(\"Contact\"), BitIconInfo.Bi(\"person\")). Null keeps the one of its kind.",
        },
        new()
        {
            Name = "OnError",
            Type = "EventCallback<BitFileManagerErrorEventArgs>",
            DefaultValue = "",
            Description = "The callback raised when a call to the provider fails: the operation, the item, the exception, and the words the user was shown, which are the provider's UserMessage or the file manager's own for its kind - never the message of an exception, which goes to the app here alone.",
            LinkType = LinkType.Link,
            Href = "#file-manager-error-event-args",
        },
        new()
        {
            Name = "OnOpen",
            Type = "EventCallback<BitFileManagerItem>",
            DefaultValue = "",
            Description = "The callback raised when a file is opened: by Enter, a double click or a tap on its row. A folder opened is gone into instead.",
            LinkType = LinkType.Link,
            Href = "#file-manager-item",
        },
        new()
        {
            Name = "PreviewTemplate",
            Type = "RenderFragment<BitFileManagerItem>?",
            DefaultValue = "null",
            Description = "What the details pane shows of the current item in place of its preview. Without it, an image is shown in a BitImageViewer, a PDF in a BitPdfViewer, text and code up to 256 KB in a BitCodeBlock, and a sound or a video in the browser's own player, all read through the provider's OpenAsync; anything else shows the large icon of its kind. A PDF at an address is read by the browser, up to 16 MB, so one of another origin has to allow the page's (CORS).",
            LinkType = LinkType.Link,
            Href = "#file-manager-item",
        },
        new()
        {
            Name = "Provider",
            Type = "BitFileManagerProvider?",
            DefaultValue = "null",
            Description = "The storage the file manager shows, and the only way it reaches one. Without it, the file manager shows its empty state and says why in the app's log.",
            LinkType = LinkType.Link,
            Href = "#file-manager-provider",
        },
        new()
        {
            Name = "SelectedIds",
            Type = "IReadOnlyCollection<string>?",
            DefaultValue = "null",
            Description = "The ids of the selected items. Bind it (@bind-SelectedIds) to follow the selection, and set it to select items of the folder shown; the ids of items that are not there are dropped once the folder is listed. Going to another folder clears it.",
        },
        new()
        {
            Name = "SelectedIdsChanged",
            Type = "EventCallback<IReadOnlyCollection<string>?>",
            DefaultValue = "",
            Description = "The callback raised with the ids of the selected items, in the order of the rows, whenever the selection changes.",
        },
        new()
        {
            Name = "SelectionMode",
            Type = "BitSelectionMode",
            DefaultValue = "BitSelectionMode.Multiple",
            Description = "How many items the user can select: None (browsing alone), Single, or Multiple (with Ctrl and Shift, and a checkbox on each row).",
            LinkType = LinkType.Link,
            Href = "#selection-mode-enum",
        },
        new()
        {
            Name = "ShowDetails",
            Type = "bool",
            DefaultValue = "false",
            Description = "Whether the details pane is shown beside the list: a preview of the current item, and its properties. The toolbar's Details pane button shows and hides it; bind it (@bind-ShowDetails) to keep the choice. A narrow file manager leaves it out.",
        },
        new()
        {
            Name = "ShowDetailsChanged",
            Type = "EventCallback<bool>",
            DefaultValue = "",
            Description = "The callback raised when the toolbar's Details pane button shows or hides the details pane.",
        },
        new()
        {
            Name = "ShowTree",
            Type = "bool",
            DefaultValue = "true",
            Description = "Whether the folder tree is shown beside the list. A narrow file manager leaves it out.",
        },
        new()
        {
            Name = "Sort",
            Type = "BitFileManagerSort?",
            DefaultValue = "null",
            Description = "How the items are sorted: by a column, in one direction, with folders first either way. The column headers sort the list; bind it (@bind-Sort) to keep the choice. Unset, by name from A to Z.",
            LinkType = LinkType.Link,
            Href = "#file-manager-sort",
        },
        new()
        {
            Name = "SortChanged",
            Type = "EventCallback<BitFileManagerSort?>",
            DefaultValue = "",
            Description = "The callback raised with the sort a column header chose.",
        },
        new()
        {
            Name = "Strings",
            Type = "BitFileManagerStrings?",
            DefaultValue = "null",
            Description = "The words of the file manager, to translate or reword them. Without it, the English ones.",
            LinkType = LinkType.Link,
            Href = "#strings",
        },
        new()
        {
            Name = "Styles",
            Type = "BitFileManagerClassStyles?",
            DefaultValue = "null",
            Description = "Custom CSS styles for different parts of the file manager.",
            LinkType = LinkType.Link,
            Href = "#class-styles",
        },
        new()
        {
            Name = "TypeSelector",
            Type = "Func<BitFileManagerItem, string?>?",
            DefaultValue = "null",
            Description = "The type of an item, in place of the one of its kind (\"Image\", \"PSD file\"), in the Type column and the details pane, and what a sort by type compares. Null keeps the one of its kind.",
        },
        new()
        {
            Name = "View",
            Type = "BitFileManagerView",
            DefaultValue = "BitFileManagerView.Details",
            Description = "How the items are shown: in rows under column headers, or as tiles. The toolbar switches between the two; bind it (@bind-View) to keep the choice.",
            LinkType = LinkType.Link,
            Href = "#file-manager-view-enum",
        },
        new()
        {
            Name = "ViewChanged",
            Type = "EventCallback<BitFileManagerView>",
            DefaultValue = "",
            Description = "The callback raised when the toolbar switches the view.",
        },    ];

    private readonly List<ComponentParameter> componentPublicMembers =
    [
        new()
        {
            Name = "FocusAsync",
            Type = "Func<Task<bool>>",
            DefaultValue = "",
            Description = "Moves the focus to the list, on its current item (the first, when none is yet). Returns false when there is no item to focus.",
        },
        new()
        {
            Name = "GoBackAsync",
            Type = "Func<Task<bool>>",
            DefaultValue = "",
            Description = "Goes back to the folder shown before, as Alt+Left and the toolbar's Back do. Returns whether it went there.",
        },
        new()
        {
            Name = "GoForwardAsync",
            Type = "Func<Task<bool>>",
            DefaultValue = "",
            Description = "Goes forward to the folder Back left, as Alt+Right and the toolbar's Forward do. Returns whether it went there.",
        },
        new()
        {
            Name = "GoUpAsync",
            Type = "Func<Task<bool>>",
            DefaultValue = "",
            Description = "Goes to the folder the shown one is in, with the folder left as the current item, as Alt+Up, Backspace and the toolbar's Up do. Returns whether it went there: not at the root.",
        },
        new()
        {
            Name = "NavigateAsync",
            Type = "Func<string?, Task<bool>>",
            DefaultValue = "",
            Description = "NavigateAsync(string? folderId) - goes to a folder, as if the user had: null goes to the root, and the id of a file to the folder it is in, with the file current. Returns whether the folder was listed: not without a provider, for an id that is not there (the file manager stays where it is, and says so), when the listing failed, or when another navigation took its place.",
        },
        new()
        {
            Name = "RefreshAsync",
            Type = "Func<Task<bool>>",
            DefaultValue = "",
            Description = "Reads the folder shown again, keeping its items on the screen until the new ones are in and the selection of the items still there. After a failure, it tries what failed again. Returns whether it was listed.",
        },
    ];

    private readonly List<ComponentSubClass> componentSubClasses =
    [
        new()
        {
            Id = "file-manager-provider",
            Title = "BitFileManagerProvider",
            Description = "The storage a BitFileManager shows: an abstract class an app derives from, over its own storage. Reading is required; each change is offered only under the capability the provider declares. Its ids are its own strings, never taken for paths, and every call takes a cancellation token. A refusal is a BitFileManagerException.",
            Parameters =
            [
                new() { Name = "Capabilities", Type = "BitFileManagerCapabilities", DefaultValue = "None", Description = "What the provider can do besides reading.", LinkType = LinkType.Link, Href = "#file-manager-capabilities-enum" },
                new() { Name = "NameComparer", Type = "StringComparer", DefaultValue = "OrdinalIgnoreCase", Description = "Whether two names in one folder are the same name." },
                new() { Name = "GetRootAsync", Type = "Func<CancellationToken, ValueTask<BitFileManagerItem>>", DefaultValue = "", Description = "The root folder (abstract)." },
                new() { Name = "GetItemAsync", Type = "Func<string, CancellationToken, ValueTask<BitFileManagerItem?>>", DefaultValue = "", Description = "An item by its id, or null when it is not there (abstract)." },
                new() { Name = "ListAsync", Type = "Func<string, CancellationToken, IAsyncEnumerable<BitFileManagerItem>>", DefaultValue = "", Description = "The items of a folder, as they arrive (abstract)." },
                new() { Name = "GetAncestorsAsync", Type = "Func<string, CancellationToken, ValueTask<IReadOnlyList<BitFileManagerItem>>>", DefaultValue = "", Description = "The folders from the root down to the item's own; the default walks ParentId through GetItemAsync." },
                new() { Name = "ListFoldersAsync", Type = "Func<string, CancellationToken, IAsyncEnumerable<BitFileManagerItem>>", DefaultValue = "", Description = "The folders of a folder, which the folder tree lists; the default filters ListAsync." },
                new() { Name = "OpenAsync", Type = "Func<string, CancellationToken, ValueTask<BitFileManagerContent>>", DefaultValue = "", Description = "A file's content, an address or a stream, which the details pane previews (under the Download capability)." },                new() { Name = "Changed", Type = "event Action<BitFileManagerChange>?", DefaultValue = "", Description = "Raised by a provider with the Changes capability, through OnChanged." },
            ],
        },
        new()
        {
            Id = "file-manager-memory-provider",
            Title = "BitFileManagerMemoryProvider",
            Description = "A BitFileManagerProvider holding its files in memory, with every capability but Trash: for demos, tests and small trees in an app. Its ids are generated (i1, i2, ...), never paths.",
            Parameters =
            [
                new() { Name = "AddFolder", Type = "Func<string, BitFileManagerItem>", DefaultValue = "", Description = "AddFolder(string path) - adds the folders of a path (Documents/Reports), each unless it is there, and returns the last." },
                new() { Name = "AddFile", Type = "Func<string, long, ..., BitFileManagerItem>", DefaultValue = "", Description = "AddFile(string path, long size = 0, DateTimeOffset? modified = null, string? contentType = null, byte[]? content = null, string? contentUrl = null, string? thumbnailUrl = null) - adds a file at a path, with the folders it is in." },
                new() { Name = "Find", Type = "Func<string, BitFileManagerItem?>", DefaultValue = "", Description = "Find(string path) - the item at a path, or null." },
                new() { Name = "SetReadOnly", Type = "Action<string, bool>", DefaultValue = "", Description = "SetReadOnly(string id, bool readOnly = true) - marks an item, and everything inside a folder, read-only." },
                new() { Name = "Latency", Type = "TimeSpan", DefaultValue = "TimeSpan.Zero", Description = "How long each call waits before it answers, to simulate a slow storage." },
                new() { Name = "FailWith", Type = "Func<BitFileManagerOperationKind, string, BitFileManagerException?>?", DefaultValue = "null", Description = "The exception a call throws, by its operation and the id it was made for; null lets it through." },
                new() { Name = "MaxFileSize", Type = "long", DefaultValue = "0", Description = "The largest upload it takes, in bytes; 0 for no limit." },
                new() { Name = "RootId", Type = "string", DefaultValue = "", Description = "The id of the root." },
            ],
        },
        new()
        {
            Id = "file-manager-item",
            Title = "BitFileManagerItem",
            Description = "A file or a folder of a provider: an immutable record, which an operation replaces by its id.",
            Parameters =
            [
                new() { Name = "Id", Type = "string", DefaultValue = "", Description = "The provider's own id of the item, stable while it exists." },
                new() { Name = "ParentId", Type = "string?", DefaultValue = "null", Description = "The id of the folder it is in; null for the root." },
                new() { Name = "Name", Type = "string", DefaultValue = "", Description = "Its name, shown as text." },
                new() { Name = "IsFolder", Type = "bool", DefaultValue = "false", Description = "Whether it is a folder." },
                new() { Name = "Size", Type = "long?", DefaultValue = "null", Description = "Its size in bytes; null when unknown, as for most folders." },
                new() { Name = "Modified", Type = "DateTimeOffset?", DefaultValue = "null", Description = "When it was last changed." },
                new() { Name = "Created", Type = "DateTimeOffset?", DefaultValue = "null", Description = "When it was created." },
                new() { Name = "ContentType", Type = "string?", DefaultValue = "null", Description = "Its media type; null reads its kind off its extension." },
                new() { Name = "HasFolders", Type = "bool?", DefaultValue = "null", Description = "Whether a folder has folders in it; null when unknown." },
                new() { Name = "ThumbnailUrl", Type = "string?", DefaultValue = "null", Description = "The address of a small picture of it." },
                new() { Name = "Permissions", Type = "BitFileManagerPermissions", DefaultValue = "All", Description = "What the user may do with it: hints that hide or disable actions, never the check, which is the provider's.", LinkType = LinkType.Link, Href = "#file-manager-permissions-enum" },
                new() { Name = "Data", Type = "object?", DefaultValue = "null", Description = "The provider's or the app's own data." },
            ],
        },
        new()
        {
            Id = "file-manager-sort",
            Title = "BitFileManagerSort",
            Description = "How a BitFileManager sorts the items of a folder (a record struct). Folders come first either way.",
            Parameters =
            [
                new() { Name = "Column", Type = "BitFileManagerSortColumn", DefaultValue = "Name", Description = "What the items are sorted by.", LinkType = LinkType.Link, Href = "#file-manager-sort-column-enum" },
                new() { Name = "Descending", Type = "bool", DefaultValue = "false", Description = "Whether the largest, the latest or the last in the alphabet comes first." },
                new() { Name = "Key", Type = "string?", DefaultValue = "null", Description = "The Key of one of the app's Columns the items are sorted by, in place of the Column; null for a built-in column." },
                new() { Name = "ByKey", Type = "Func<string, bool, BitFileManagerSort>", DefaultValue = "", Description = "BitFileManagerSort.ByKey(string key, bool descending = false) - a sort by one of the app's columns." },            ],
        },
        new()
        {
            Id = "file-manager-column",
            Title = "BitFileManagerColumn",
            Description = "A column of the details view: one of the four built-in ones, or one of the app's own, which shows a Value or a Template of each item.",
            Parameters =
            [
                new() { Name = "Name / Modified / Type / Size", Type = "BitFileManagerColumn", DefaultValue = "", Description = "The built-in columns (static): the name with its icon, when each item was last changed, its type and its size. A narrow file manager leaves out the date and the type." },
                new() { Name = "Title", Type = "string?", DefaultValue = "null", Description = "The header of the column." },
                new() { Name = "Value", Type = "Func<BitFileManagerItem, string?>?", DefaultValue = "null", Description = "The text each cell shows, which the column also sorts by when it has no SortValue." },
                new() { Name = "Template", Type = "RenderFragment<BitFileManagerItem>?", DefaultValue = "null", Description = "What each cell shows, in place of its Value." },
                new() { Name = "SortValue", Type = "Func<BitFileManagerItem, IComparable?>?", DefaultValue = "null", Description = "What the column sorts by: a number, a date, a string. A column with a Template alone does not sort." },
                new() { Name = "Key", Type = "string?", DefaultValue = "null", Description = "The name of the column in the Sort (BitFileManagerSort.Key); without one, the Title names it." },
                new() { Name = "Width", Type = "string?", DefaultValue = "null", Description = "How wide the column is, as a track of a CSS grid (8rem, 1fr, minmax(6rem, 10rem)). Unset, minmax(6rem, 10rem)." },
                new() { Name = "Class", Type = "string?", DefaultValue = "null", Description = "The CSS class of the column's header and of each of its cells." },
            ],
        },
        new()
        {
            Id = "file-manager-error-event-args",
            Title = "BitFileManagerErrorEventArgs",
            Description = "A call to the provider that failed, as OnError reports it.",
            Parameters =
            [
                new() { Name = "Operation", Type = "BitFileManagerOperationKind", DefaultValue = "", Description = "What was asked of the provider.", LinkType = LinkType.Link, Href = "#file-manager-operation-kind-enum" },
                new() { Name = "Id", Type = "string?", DefaultValue = "null", Description = "The id of the item the call was made for." },
                new() { Name = "Exception", Type = "Exception", DefaultValue = "", Description = "What the provider threw." },
                new() { Name = "Message", Type = "string", DefaultValue = "", Description = "What the user was shown." },
            ],
        },
        new()
        {
            Id = "file-manager-exception",
            Title = "BitFileManagerException",
            Description = "A refusal of a provider, which a BitFileManager shows to the user by its words.",
            Parameters =
            [
                new() { Name = "Kind", Type = "BitFileManagerErrorKind", DefaultValue = "", Description = "Why the call was refused.", LinkType = LinkType.Link, Href = "#file-manager-error-kind-enum" },
                new() { Name = "UserMessage", Type = "string?", DefaultValue = "null", Description = "Words the provider wrote for the user; without them, the file manager's own for the kind." },
                new() { Name = "Existing", Type = "BitFileManagerItem?", DefaultValue = "null", Description = "The item in the way of a Conflict." },
            ],
        },
        new()
        {
            Id = "strings",
            Title = "BitFileManagerStrings",
            Description = "The words of a BitFileManager. Every property defaults to the English text.",
            Parameters =
            [
                new() { Name = "Back / Forward / Up / Refresh", Type = "string", DefaultValue = "\"Back\", \"Forward\", \"Up\", \"Refresh\"", Description = "The toolbar's buttons." },
                new() { Name = "Name / Modified / Type / Size", Type = "string", DefaultValue = "\"Name\", \"Date modified\", \"Type\", \"Size\"", Description = "The column headers." },
                new() { Name = "ItemCount / OneItem", Type = "string", DefaultValue = "\"{0} items\", \"1 item\"", Description = "How many items a folder shows." },
                new() { Name = "Selected / SelectedWithSize", Type = "string", DefaultValue = "\"{0} selected\", \"{0} selected ({1})\"", Description = "How many items are selected, and the size of the files among them." },
                new() { Name = "Navigated", Type = "string", DefaultValue = "\"{0}, {1}\"", Description = "What is announced once a folder is listed: its name and how many items it shows." },
                new() { Name = "FolderGone", Type = "string", DefaultValue = "\"{0} is no longer there. Showing {1}.\"", Description = "What is announced when a folder is gone, and the folder shown instead." },
                new() { Name = "KindFolder / KindImage / KindVideo / KindAudio / KindPdf / KindText / KindCode / KindArchive / KindDocument / KindSpreadsheet / KindPresentation / KindFile / KindFileWithExtension", Type = "string", DefaultValue = "\"Folder\", \"Image\", ..., \"{0} file\"", Description = "The Type column." },
                new() { Name = "SizeOneByte / SizeBytes / SizeKilobytes / SizeMegabytes / SizeGigabytes / SizeTerabytes", Type = "string", DefaultValue = "\"1 byte\", \"{0} bytes\", \"{0} KB\", ...", Description = "The sizes." },
                new() { Name = "ErrorNotFound / ErrorDenied / ErrorConflict / ErrorInvalidName / ErrorInvalidTarget / ErrorTooLarge / ErrorQuotaExceeded / ErrorUnavailable / ErrorNotSupported / ErrorOther", Type = "string", DefaultValue = "", Description = "What the user is shown for each kind of error the provider did not word itself." },
                new() { Name = "FileManager / Toolbar / Path / Loading / Retry / SelectAll", Type = "string", DefaultValue = "\"File manager\", \"Folders\", \"Path\", \"Loading...\", \"Retry\", \"Select all\"", Description = "The names of the region, the toolbar and the path, the loading state, the Retry button and the header's checkbox." },
                new() { Name = "DetailsView / TilesView / DetailsPane", Type = "string", DefaultValue = "\"Details\", \"Tiles\", \"Details pane\"", Description = "The toolbar's view buttons and its details pane button, and the name of the details pane." },
                new() { Name = "FolderTree / ResizeTree / ResizeDetails", Type = "string", DefaultValue = "\"Folder tree\", \"Resize the folder tree\", \"Resize the details pane\"", Description = "The name of the folder tree, and of the handles that resize it and the details pane." },
                new() { Name = "Created / Location", Type = "string", DefaultValue = "\"Date created\", \"Location\"", Description = "The labels of the details pane's properties beside the column headers' words." },            ],
        },
        new()
        {
            Id = "class-styles",
            Title = "BitFileManagerClassStyles",
            Parameters =
            [
                new() { Name = "Root", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the root element of the BitFileManager." },
                new() { Name = "Toolbar", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the toolbar: the Back, Forward, Up and Refresh buttons, the view buttons and the details pane button." },
                new() { Name = "Address", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the path of the folder." },
                new() { Name = "Progress", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the bar that runs while a folder is read." },
                new() { Name = "Tree", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the folder tree." },
                new() { Name = "TreeNode", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for each folder of the folder tree." },
                new() { Name = "Splitter", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the handles that resize the folder tree and the details pane." },                new() { Name = "List", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the list of the items: the grid of their rows, or the list of their tiles." },
                new() { Name = "HeaderRow", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the row of the column headers." },
                new() { Name = "Row", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for each row of an item." },
                new() { Name = "SelectedRow", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for each selected row, on top of its Row." },
                new() { Name = "Tile", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for each tile of an item, in the tiles view." },
                new() { Name = "SelectedTile", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for each selected tile, on top of its Tile." },                new() { Name = "Loading", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for what stands in place of the list while a folder with no item yet is read." },
                new() { Name = "Empty", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for what stands in place of the list for a folder with no items." },
                new() { Name = "Error", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the error and its Retry button." },
                new() { Name = "DetailsPane", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the details pane." },
                new() { Name = "Preview", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the preview of the current item, in the details pane." },
                new() { Name = "Properties", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the properties of the current item, in the details pane." },                new() { Name = "StatusBar", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the status bar." },
            ],
        },
    ];

    private readonly List<ComponentSubEnum> componentSubEnums =
    [
        new()
        {
            Id = "file-manager-view-enum",
            Name = "BitFileManagerView",
            Description = "How a BitFileManager shows the items of a folder.",
            Items =
            [
                new() { Name = "Details", Value = "0", Description = "A row per item, under the column headers that sort them." },
                new() { Name = "Tiles", Value = "1", Description = "A tile per item, as many to a row as fit: its thumbnail (or the large icon of its kind) and its name." },
            ]
        },        new()
        {
            Id = "file-manager-sort-column-enum",
            Name = "BitFileManagerSortColumn",
            Description = "What a BitFileManager sorts its items by. Folders always come first.",
            Items =
            [
                new() { Name = "Name", Value = "0", Description = "The name, in natural order, compared the way the current culture compares text, with its case ignored." },
                new() { Name = "Modified", Value = "1", Description = "When the item was last changed; an item with no date comes first." },
                new() { Name = "Type", Value = "2", Description = "The kind of the item, then its name." },
                new() { Name = "Size", Value = "3", Description = "The size in bytes; an item whose size is not known comes first." },
            ]
        },
        new()
        {
            Id = "file-manager-capabilities-enum",
            Name = "BitFileManagerCapabilities",
            Description = "What a provider can do besides reading. A [Flags] enum.",
            Items =
            [
                new() { Name = "None", Value = "0", Description = "Reading alone." },
                new() { Name = "Search", Value = "1", Description = "SearchAsync." },
                new() { Name = "CreateFolder", Value = "2", Description = "CreateFolderAsync." },
                new() { Name = "Rename", Value = "4", Description = "RenameAsync." },
                new() { Name = "Delete", Value = "8", Description = "DeleteAsync." },
                new() { Name = "Move", Value = "16", Description = "MoveAsync." },
                new() { Name = "Copy", Value = "32", Description = "CopyAsync." },
                new() { Name = "Upload", Value = "64", Description = "UploadAsync, or GetUploadTargetAsync and CompleteUploadAsync." },
                new() { Name = "Download", Value = "128", Description = "OpenAsync." },
                new() { Name = "Trash", Value = "256", Description = "A delete can be undone." },
                new() { Name = "Changes", Value = "512", Description = "The provider raises Changed." },
            ]
        },
        new()
        {
            Id = "file-manager-permissions-enum",
            Name = "BitFileManagerPermissions",
            Description = "What the user may do with an item: hints, never the check. A [Flags] enum.",
            Items =
            [
                new() { Name = "None", Value = "0", Description = "Nothing." },
                new() { Name = "Read", Value = "1", Description = "See it, and list a folder." },
                new() { Name = "Download", Value = "2", Description = "Open a file's content." },
                new() { Name = "Copy", Value = "4", Description = "Copy it." },
                new() { Name = "Rename", Value = "8", Description = "Rename it." },
                new() { Name = "Move", Value = "16", Description = "Move it." },
                new() { Name = "Delete", Value = "32", Description = "Delete it." },
                new() { Name = "Write", Value = "64", Description = "Create and upload into a folder." },
                new() { Name = "All", Value = "127", Description = "Everything." },
            ]
        },
        new()
        {
            Id = "file-manager-error-kind-enum",
            Name = "BitFileManagerErrorKind",
            Description = "Why a provider refused a call.",
            Items =
            [
                new() { Name = "Other", Value = "0", Description = "Any other failure." },
                new() { Name = "NotFound", Value = "1", Description = "The item is not there; a folder gone sends the file manager to its nearest ancestor." },
                new() { Name = "Denied", Value = "2", Description = "The user may not do it." },
                new() { Name = "Conflict", Value = "3", Description = "An item with the same name is there." },
                new() { Name = "InvalidName", Value = "4", Description = "The storage does not take the name." },
                new() { Name = "InvalidTarget", Value = "5", Description = "The items can't go where they were sent." },
                new() { Name = "TooLarge", Value = "6", Description = "The file is larger than the storage takes." },
                new() { Name = "QuotaExceeded", Value = "7", Description = "The storage has no room left." },
                new() { Name = "Unavailable", Value = "8", Description = "The storage can't be reached for now." },
                new() { Name = "NotSupported", Value = "9", Description = "That can't be done with this item." },
            ]
        },
        new()
        {
            Id = "file-manager-operation-kind-enum",
            Name = "BitFileManagerOperationKind",
            Description = "What was asked of a provider.",
            Items =
            [
                new() { Name = "Read", Value = "0", Description = "An item, the root or the ancestors were read." },
                new() { Name = "List", Value = "1", Description = "A folder was listed." },
                new() { Name = "Search", Value = "2", Description = "A folder was searched." },
                new() { Name = "CreateFolder", Value = "3", Description = "A folder was created." },
                new() { Name = "Rename", Value = "4", Description = "An item was renamed." },
                new() { Name = "Delete", Value = "5", Description = "An item was deleted." },
                new() { Name = "Move", Value = "6", Description = "An item was moved." },
                new() { Name = "Copy", Value = "7", Description = "An item was copied." },
                new() { Name = "Upload", Value = "8", Description = "A file was uploaded." },
                new() { Name = "Open", Value = "9", Description = "A file's content was opened." },
            ]
        },
        DemoSharedEnums.BitSelectionMode(),
    ];

    private readonly List<ComponentCssVariable> componentCssVariables =
    [
        new() { Name = "--bit-FileManager-height", DefaultValue = "30rem", Description = "Height of the file manager, whose list scrolls." },
        new() { Name = "--bit-FileManager-background", DefaultValue = "--bit-clr-bg-pri", Description = "Background of the file manager." },
        new() { Name = "--bit-FileManager-color", DefaultValue = "--bit-clr-fg-pri", Description = "Text color of the names." },
        new() { Name = "--bit-FileManager-secondary-color", DefaultValue = "--bit-clr-fg-sec", Description = "The dates, types and sizes, the column headers and the status bar." },
        new() { Name = "--bit-FileManager-border-color", DefaultValue = "--bit-clr-brd-sec", Description = "Border of the file manager and between its parts." },
        new() { Name = "--bit-FileManager-radius", DefaultValue = "--bit-shp-radius-surface", Description = "Corner radius of the file manager." },
        new() { Name = "--bit-FileManager-font-size", DefaultValue = "--bit-tg-fs-sm", Description = "Text size of the rows, the tiles and the tree." },
        new() { Name = "--bit-FileManager-row-hover-background", DefaultValue = "--bit-clr-bg-pri-hover", Description = "A row, a tile or a folder of the tree under the pointer." },
        new() { Name = "--bit-FileManager-selected-background", DefaultValue = "14% of --bit-clr-pri", Description = "A selected row or tile, and the folder of the tree shown in the list. Classes.SelectedRow and Styles.SelectedRow restyle one file manager's rows." },
        new() { Name = "--bit-FileManager-selected-hover-background", DefaultValue = "22% of --bit-clr-pri", Description = "A selected row or tile, or the folder of the tree shown in the list, under the pointer." },
        new() { Name = "--bit-FileManager-folder-color", DefaultValue = "--bit-clr-wrn", Description = "The icon of a folder." },
        new() { Name = "--bit-FileManager-icon-color", DefaultValue = "--bit-clr-fg-sec", Description = "The icon of a file." },
        new() { Name = "--bit-FileManager-check-color", DefaultValue = "--bit-clr-pri", Description = "The checkbox of a selected row, and of the header." },
        new() { Name = "--bit-FileManager-progress-color", DefaultValue = "--bit-clr-pri", Description = "The bar that runs while a folder is read." },
        new() { Name = "--bit-FileManager-splitter-color", DefaultValue = "--bit-FileManager-border-color", Description = "The line of a handle that resizes the folder tree or the details pane." },
        new() { Name = "--bit-FileManager-splitter-active-color", DefaultValue = "--bit-clr-pri", Description = "The line of a handle under the pointer, dragged or focused." },    ];



    private const string picturesPath = "Pictures";
    private const string assets = "/_content/Bit.BlazorUI.Demo.Client.Core";

    private static readonly DateTimeOffset Day = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);

    private readonly BitFileManagerMemoryProvider files = CreateFiles();
    private readonly BitFileManagerMemoryProvider emptyFiles = new("Empty");
    private BitFileManagerMemoryProvider slowFiles = default!;
    private BitFileManagerMemoryProvider largeFiles = default!;

    private BitFileManager navigationManager = default!;
    private string? folderId;
    private IReadOnlyCollection<string>? selectedIds;
    private IReadOnlyCollection<string>? singleSelectedIds;
    private BitFileManagerItem? openedFile;
    private BitFileManagerSort? sort;
    private bool failListing;
    private string? lastError;
    private bool showTree = true;
    private BitFileManagerView view = BitFileManagerView.Tiles;
    private bool showDetails = true;
    private BitFileManagerSort? columnSort;

    // The items the Columns example tags as shared.
    private static readonly HashSet<string> sharedNames = ["Pictures", "Budget.xlsx", "README.md"];
    private readonly BitFileManagerStrings frenchStrings = new()
    {
        Name = "Nom",
        Modified = "Modifié le",
        Type = "Type",
        Size = "Taille",
        ItemCount = "{0} éléments",
        OneItem = "1 élément",
        Selected = "{0} sélectionné(s)",
        SelectedWithSize = "{0} sélectionné(s) ({1})",
        KindFolder = "Dossier",
        Back = "Précédent",
        Forward = "Suivant",
        Up = "Dossier parent",
        Refresh = "Actualiser",
    };

    protected override void OnInitialized()
    {
        slowFiles = CreateFiles();
        slowFiles.Latency = TimeSpan.FromMilliseconds(600);
        slowFiles.FailWith = (operation, id) => failListing && operation == BitFileManagerOperationKind.List
            ? new BitFileManagerException(BitFileManagerErrorKind.Unavailable, "The storage is offline for maintenance.")
            : null;

        largeFiles = new BitFileManagerMemoryProvider("Logs");
        for (var i = 1; i <= 10_000; i++)
        {
            largeFiles.AddFile($"log-{i:00000}.txt", 1_024 + i * 7, Day.AddMinutes(-i));
        }

        base.OnInitialized();
    }

    private static BitFileManagerMemoryProvider CreateFiles()
    {
        var files = new BitFileManagerMemoryProvider("My files");

        files.AddFile("Documents/Reports/Annual report 2025.pdf", 2_457_600, Day.AddDays(-40), contentUrl: $"{assets}/samples/sample-pdf.pdf");
        files.AddFile("Documents/Reports/Q1 summary.docx", 48_200, Day.AddDays(-30));
        files.AddFile("Documents/Reports/Q2 summary.docx", 51_900, Day.AddDays(-20));
        files.AddFile("Documents/Invoices/Invoice 2.pdf", 182_000, Day.AddDays(-12));
        files.AddFile("Documents/Invoices/Invoice 10.pdf", 176_400, Day.AddDays(-2));
        files.AddFile("Documents/Budget.xlsx", 96_300, Day.AddDays(-5));
        files.AddFile("Documents/Pitch.pptx", 4_200_000, Day.AddDays(-8));
        files.AddFile("Pictures/Vacation/Beach.jpg", 3_145_728, Day.AddDays(-60), contentUrl: $"{assets}/images/carousel/img1.jpg", thumbnailUrl: $"{assets}/images/carousel/img1.jpg");
        files.AddFile("Pictures/Vacation/Mountains.jpg", 5_242_880, Day.AddDays(-58), contentUrl: $"{assets}/images/carousel/img4.jpg", thumbnailUrl: $"{assets}/images/carousel/img4.jpg");
        files.AddFile("Pictures/Forest.jpg", 2_516_582, Day.AddDays(-45), contentUrl: $"{assets}/images/carousel/img3.jpg", thumbnailUrl: $"{assets}/images/carousel/img3.jpg");
        files.AddFile("Pictures/Profile.png", 204_800, Day.AddDays(-90), contentUrl: $"{assets}/images/persona/persona-female.png", thumbnailUrl: $"{assets}/images/persona/persona-female.png");
        files.AddFile("Music/Song.mp3", 6_291_456, Day.AddDays(-120));
        files.AddFile("Videos/Intro.mp4", 52_428_800, Day.AddDays(-15));
        files.AddFile("Projects/App/Program.cs", 0, Day.AddDays(-1), content: Encoding.UTF8.GetBytes(ProgramCs));
        files.AddFile("Projects/App/App.csproj", 0, Day.AddDays(-1), content: Encoding.UTF8.GetBytes(AppCsproj));
        files.AddFile("Projects/Archive.zip", 10_485_760, Day.AddDays(-200));
        files.AddFile("Notes.txt", 0, Day.AddDays(-3), content: Encoding.UTF8.GetBytes("Call the printer.\nRenew the domain before the 15th.\nBack up the photos."));
        files.AddFile("README.md", 0, Day, content: Encoding.UTF8.GetBytes("# My files\n\nWhat is kept here, and where."));

        return files;
    }

    private const string ProgramCs = "var builder = WebApplication.CreateBuilder(args);\nvar app = builder.Build();\n\napp.MapGet(\"/\", () => \"Hello!\");\n\napp.Run();";

    private const string AppCsproj = "<Project Sdk=\"Microsoft.NET.Sdk.Web\">\n  <PropertyGroup>\n    <TargetFramework>net10.0</TargetFramework>\n  </PropertyGroup>\n</Project>";

    // The icons and types of the Icons and types example: a folder of each kind of media drawn as that kind, and a markdown
    // file called one.
    private static BitIconInfo? IconOf(BitFileManagerItem item) => item.Name switch
    {
        "Music" when item.IsFolder => BitIconInfo.Bit(BitIconName.MusicInCollection),
        "Pictures" when item.IsFolder => BitIconInfo.Bit(BitIconName.Photo2),
        "Videos" when item.IsFolder => BitIconInfo.Bit(BitIconName.Video),
        _ when item.Name.EndsWith(".md", StringComparison.OrdinalIgnoreCase) => BitIconInfo.Bit(BitIconName.MarkDownLanguage),
        _ => null
    };

    private static string? TypeOf(BitFileManagerItem item) =>
        item.Name.EndsWith(".md", StringComparison.OrdinalIgnoreCase) ? "Markdown document" :
        item.Name.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase) ? "C# project" : null;

    private static bool IsFolderOrPicture(BitFileManagerItem item) =>
        item.IsFolder || item.Name.EndsWith(".png", StringComparison.OrdinalIgnoreCase) || item.Name.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase);
}
