using System.Text;

namespace Bit.BlazorUI.Demo.Client.Core.Pages.Components.Extras.FileManager;

public partial class BitFileManagerDemo
{
    private readonly List<ComponentParameter> componentParameters =
    [
        new()
        {
            Name = "Accept",
            Type = "string?",
            DefaultValue = "null",
            Description = "The types of file the file manager uploads, written as an input's accept attribute: extensions and media types, with a wildcard subtype (.pdf, image/*). The browser's picker offers them, and a file of another type dropped or pasted is turned away before it is sent. The provider still decides what it stores. Null takes every type.",
        },
        new()
        {
            Name = "Actions",
            Type = "BitFileManagerActions",
            DefaultValue = "BitFileManagerActions.All",
            Description = "What the file manager offers the user to do with the items: creating folders, renaming, deleting, moving and copying (by the keys, the menus and dragging), uploading, downloading and searching. An action is offered only where the provider declares the capability and the item allows it too.",
            LinkType = LinkType.Link,
            Href = "#file-manager-actions-enum",
        },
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
            Description = "The columns of the details view, in their order: the built-in ones (BitFileManagerColumn.Name, Modified, Type, Size, and Location, which a search shows after the names unless it is listed) and the app's own, each showing a value or a template of every item. Keep the list in a field: columns made anew on every render are taken for new ones. Unset, the four built-in columns.",
            LinkType = LinkType.Link,
            Href = "#file-manager-column",
        },
        new()
        {
            Name = "Commands",
            Type = "IEnumerable<BitFileManagerCommand>?",
            DefaultValue = "null",
            Description = "The app's own actions (zipping, sharing, opening in an editor), in the context menu, the toolbar, or both, for the items they are about. Keep the list in a field: commands made anew on every render are taken for new ones.",
            LinkType = LinkType.Link,
            Href = "#file-manager-command",
        },
        new()
        {
            Name = "ConfirmDelete",
            Type = "bool",
            DefaultValue = "true",
            Description = "Whether the file manager asks before it deletes items. A provider whose deletes go to a trash (BitFileManagerCapabilities.Trash) is never asked about, since a delete can be undone there.",
        },
        new()
        {
            Name = "ConflictBehavior",
            Type = "BitFileManagerConflict?",
            DefaultValue = "null",
            Description = "What to do, without asking, with an item moved or copied into a folder that already has an item of its name: put it in that one's place, keep both (the provider names the new one), skip it, or fail for it. Null asks the user each time, with \"Do this for the next conflicts\".",
            LinkType = LinkType.Link,
            Href = "#file-manager-conflict-enum",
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
            Name = "MaxUploadSize",
            Type = "long",
            DefaultValue = "0",
            Description = "The largest file, in bytes, the file manager uploads: a larger one is turned away before it is sent. The provider still decides what it stores (TooLarge). 0 sets no limit.",
        },
        new()
        {
            Name = "NoResultsTemplate",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "What the file manager shows in place of the list when a search or a filter matched none of the items there are, in place of NoResultsText. A folder with no items searched stays empty: EmptyTemplate shows.",
        },
        new()
        {
            Name = "NoResultsText",
            Type = "string?",
            DefaultValue = "null",
            Description = "What the file manager says in place of the list when a search or a filter matched none of the items there are. Unset, the NoResultsFound of BitStrings.Current.",
        },
        new()
        {
            Name = "OnBeforeOperation",
            Type = "EventCallback<BitFileManagerOperationEventArgs>",
            DefaultValue = "",
            Description = "The callback raised before the file manager asks its provider to create a folder, rename, delete, move, copy, upload or download: set the argument's Cancel to call it off for a reason of the app's own. It is not where access is checked - the provider decides what the user may do.",
            LinkType = LinkType.Link,
            Href = "#file-manager-operation-event-args",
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
            Name = "OnOperationCompleted",
            Type = "EventCallback<BitFileManagerOperationResult>",
            DefaultValue = "",
            Description = "The callback raised once an operation is over: a folder created, an item renamed, items deleted, moved or copied, files uploaded or downloaded - what was done, what failed and why, what was skipped over a conflict, and what was left when it was canceled.",
            LinkType = LinkType.Link,
            Href = "#file-manager-operation-result",
        },
        new()
        {
            Name = "PdfPreviewTemplate",
            Type = "RenderFragment<BitFileManagerPdfPreview>?",
            DefaultValue = "null",
            Description = "What the details pane shows of a PDF, given the bytes the file manager read of it (up to 16 MB) and its item: typically a BitPdfViewer of the Bit.BlazorUI.Extras.Pdf package, <BitPdfViewer Source=\"BitPdfSource.FromBytes(context.Bytes, context.Item.Name)\" ShowToolbar=\"false\" />. Without it, a PDF is not read and shows the large icon of its kind. A PDF at an address is read by the browser, so one of another origin has to allow the page's (CORS). PreviewTemplate replaces it, with every other preview.",
            LinkType = LinkType.Link,
            Href = "#file-manager-pdf-preview",
        },
        new()
        {
            Name = "PreviewTemplate",
            Type = "RenderFragment<BitFileManagerItem>?",
            DefaultValue = "null",
            Description = "What the details pane shows of the current item in place of its preview. Without it, an image is shown in a BitImageViewer, a PDF in the PdfPreviewTemplate, text and code up to 256 KB in a BitCodeBlock, and a sound or a video in the browser's own player, all read through the provider's OpenAsync; anything else, and a PDF without a PdfPreviewTemplate, shows the large icon of its kind.",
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
            Name = "SearchText",
            Type = "string?",
            DefaultValue = "null",
            Description = "The text of the search box. Bind it (@bind-SearchText) to follow what the user searches for, and set it to search: the folder shown and every folder in it, through the provider's SearchAsync (under the Search capability), or a filter of the folder's items by name where the provider cannot search. Going to another folder clears it; null or white space searches nothing.",
        },
        new()
        {
            Name = "SearchTextChanged",
            Type = "EventCallback<string?>",
            DefaultValue = "",
            Description = "The callback raised with the text of the search box once the typing rests, and with null when a navigation ends the search.",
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
        },
    ];

    private readonly List<ComponentParameter> componentPublicMembers =
    [
        new()
        {
            Name = "CreateFolderAsync",
            Type = "Func<Task<bool>>",
            DefaultValue = "",
            Description = "Creates a folder in the folder shown, as the toolbar's New folder does: named \"New folder\" (or \"New folder (2)\" where that name is taken), selected, and opened for renaming. Returns whether it was created: not while the results of a search are shown.",
        },
        new()
        {
            Name = "DownloadAsync",
            Type = "Func<IEnumerable<string>?, Task<bool>>",
            DefaultValue = "",
            Description = "DownloadAsync(IEnumerable<string>? ids) - downloads files, as the toolbar's Download does: each from the address or the stream the provider's OpenAsync returns, one after the other, with the progress and a Cancel in the status bar. Returns whether the download ran: not without a provider and Actions that download, for a folder, an item the user may not download or no id the provider knows, nor while another operation runs.",
        },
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
            Description = "Reads the folder shown again, keeping its items on the screen until the new ones are in and the selection of the items still there; while it shows the results of a search, searches again. After a failure, it tries what failed again. Returns whether it was listed.",
        },
        new()
        {
            Name = "UploadAsync",
            Type = "Func<bool, Task<bool>>",
            DefaultValue = "",
            Description = "UploadAsync(bool folder = false) - opens the browser's dialog that picks files to upload into the folder shown, or a folder uploaded with everything in it, as the toolbar's Upload does. Returns whether the dialog was asked for: not without a provider and Actions that upload, into a folder the user may not write into, nor while another operation runs. A browser opens the dialog only in answer to the user, so call it from a click or a key.",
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
                new() { Name = "SearchAsync", Type = "Func<string, BitFileManagerSearch, CancellationToken, IAsyncEnumerable<BitFileManagerItem>>", DefaultValue = "", Description = "The items of a folder and of every folder in it whose names hold the search's Text, as they are found (under the Search capability); the search box's results, each canceled by the next." },
                new() { Name = "OpenAsync", Type = "Func<string, CancellationToken, ValueTask<BitFileManagerContent>>", DefaultValue = "", Description = "A file's content, an address or a stream, which the file manager downloads and the details pane previews (under the Download capability).", LinkType = LinkType.Link, Href = "#file-manager-content" },
                new() { Name = "UploadAsync", Type = "Func<BitFileManagerUpload, CancellationToken, ValueTask<BitFileManagerItem>>", DefaultValue = "", Description = "Stores a file the browser sends through the app, read off its Content (under the Upload capability).", LinkType = LinkType.Link, Href = "#file-manager-upload" },
                new() { Name = "GetUploadTargetAsync", Type = "Func<BitFileManagerUpload, CancellationToken, ValueTask<BitFileManagerUploadTarget?>>", DefaultValue = "", Description = "Where the browser sends a file straight to the store (a presigned S3 or Azure SAS address, an endpoint of the app's), or null - the default - to send it through UploadAsync. A large file on Blazor Server goes much faster this way, as it does not cross the circuit.", LinkType = LinkType.Link, Href = "#file-manager-upload-target" },
                new() { Name = "CompleteUploadAsync", Type = "Func<BitFileManagerUploadTarget, CancellationToken, ValueTask<BitFileManagerItem>>", DefaultValue = "", Description = "The file the browser sent to a target GetUploadTargetAsync gave, once it is there; never canceled, as the store has the file already. A target whose file never arrives is not handed back: what is left of it is the provider's to expire." },
                new() { Name = "Changed", Type = "event Action<BitFileManagerChange>?", DefaultValue = "", Description = "Raised by a provider with the Changes capability, through OnChanged." },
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
                new() { Name = "ByKey", Type = "Func<string, bool, BitFileManagerSort>", DefaultValue = "", Description = "BitFileManagerSort.ByKey(string key, bool descending = false) - a sort by one of the app's columns." },
            ],
        },
        new()
        {
            Id = "file-manager-column",
            Title = "BitFileManagerColumn",
            Description = "A column of the details view: one of the built-in ones, or one of the app's own, which shows a Value or a Template of each item.",
            Parameters =
            [
                new() { Name = "Name / Modified / Type / Size", Type = "BitFileManagerColumn", DefaultValue = "", Description = "The built-in columns (static): the name with its icon, when each item was last changed, its type and its size. A narrow file manager leaves out the date and the type." },
                new() { Name = "Location", Type = "BitFileManagerColumn", DefaultValue = "", Description = "The built-in column (static) of the folder each item is in, shown only while the results of a search are: after the names, unless it is listed elsewhere." },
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
            Title = "BitFileManagerCommand",
            Id = "file-manager-command",
            Description = "An action of the app's own (Commands), for the items it is about: the selected ones, or the item the context menu was opened on.",
            Parameters =
            [
                new() { Name = "Text", Type = "string?", DefaultValue = "null", Description = "The name of the command, in the context menu, and in the toolbar (as the title of its icon when it has one)." },
                new() { Name = "Icon", Type = "BitIconInfo?", DefaultValue = "null", Description = "The icon of the command, beside its text in the menu and in place of it in the toolbar." },
                new() { Name = "IsVisible", Type = "Func<IReadOnlyList<BitFileManagerItem>, bool>?", DefaultValue = "null", Description = "Whether the command is shown for the items; without it, whatever is selected." },
                new() { Name = "OnClick", Type = "Func<IReadOnlyList<BitFileManagerItem>, Task>?", DefaultValue = "null", Description = "What the command does with the items." },
                new() { Name = "ShowInContextMenu", Type = "bool", DefaultValue = "true", Description = "Whether the command is in the context menu of an item and of the list's empty space." },
                new() { Name = "ShowInToolbar", Type = "bool", DefaultValue = "false", Description = "Whether the command is in the toolbar, after the file manager's own actions." },
            ]
        },
        new()
        {
            Title = "BitFileManagerOperationEventArgs",
            Id = "file-manager-operation-event-args",
            Description = "An operation the file manager is about to ask its provider for (OnBeforeOperation).",
            Parameters =
            [
                new() { Name = "Operation", Type = "BitFileManagerOperationKind", DefaultValue = "", Description = "CreateFolder, Rename, Delete, Move, Copy, Upload or Open (a download).", LinkType = LinkType.Link, Href = "#file-manager-operation-kind-enum" },
                new() { Name = "Items", Type = "IReadOnlyList<BitFileManagerItem>", DefaultValue = "", Description = "The items it is about; none for a folder created." },
                new() { Name = "FolderId", Type = "string?", DefaultValue = "null", Description = "The folder it is in: the one created in, or moved or copied into; for a rename, a delete or a download, the items' folder, or null when they are in more than one, as the results of a search can be." },
                new() { Name = "Name", Type = "string?", DefaultValue = "null", Description = "The name of a folder created, or the new name of an item renamed." },
                new() { Name = "Cancel", Type = "bool", DefaultValue = "false", Description = "Set it to true to call the operation off." },
            ]
        },
        new()
        {
            Title = "BitFileManagerOperationResult",
            Id = "file-manager-operation-result",
            Description = "What an operation did, once it is over (OnOperationCompleted).",
            Parameters =
            [
                new() { Name = "Operation", Type = "BitFileManagerOperationKind", DefaultValue = "", Description = "CreateFolder, Rename, Delete, Move, Copy, Upload or Open (a download).", LinkType = LinkType.Link, Href = "#file-manager-operation-kind-enum" },
                new() { Name = "FolderId", Type = "string?", DefaultValue = "null", Description = "The folder it was in; null for a delete or a download of items in more than one, as the results of a search can be." },
                new() { Name = "Done", Type = "IReadOnlyList<BitFileManagerItem>", DefaultValue = "", Description = "What it made, as the provider returned it; for a delete or a download, the items deleted or downloaded, as they were. A file downloaded from an address is done once the browser is handed the address: it does not say whether it could save it." },
                new() { Name = "Failed", Type = "IReadOnlyList<BitFileManagerOperationFailure>", DefaultValue = "", Description = "The items it failed for, each with why.", LinkType = LinkType.Link, Href = "#file-manager-operation-failure" },
                new() { Name = "Skipped", Type = "IReadOnlyList<BitFileManagerItem>", DefaultValue = "", Description = "The items left where they were over a conflict." },
                new() { Name = "Canceled", Type = "IReadOnlyList<BitFileManagerItem>", DefaultValue = "", Description = "The items it did not get to, because it was canceled." },
            ]
        },
        new()
        {
            Title = "BitFileManagerOperationFailure",
            Id = "file-manager-operation-failure",
            Description = "An item an operation failed for, and why.",
            Parameters =
            [
                new() { Name = "Item", Type = "BitFileManagerItem", DefaultValue = "", Description = "The item." },
                new() { Name = "Exception", Type = "Exception", DefaultValue = "", Description = "What the provider threw (or the file manager, for a folder it refused to put inside itself)." },
                new() { Name = "Message", Type = "string", DefaultValue = "", Description = "What the user was shown." },
            ]
        },
        new()
        {
            Title = "BitFileManagerUpload",
            Id = "file-manager-upload",
            Description = "A file to upload into a folder (UploadAsync), or to ask an upload target for (GetUploadTargetAsync, with no Content yet). Everything here comes from the browser: the provider checks the name against its store's rules and the content's size as it reads it.",
            Parameters =
            [
                new() { Name = "FolderId", Type = "string", DefaultValue = "", Description = "The folder to upload into." },
                new() { Name = "Name", Type = "string", DefaultValue = "", Description = "The file's name." },
                new() { Name = "Size", Type = "long", DefaultValue = "0", Description = "The file's size in bytes, as the browser reported it." },
                new() { Name = "ContentType", Type = "string?", DefaultValue = "null", Description = "The file's media type, as the browser reported it." },
                new() { Name = "Modified", Type = "DateTimeOffset?", DefaultValue = "null", Description = "When the file was last changed, as the browser reported it." },
                new() { Name = "Content", Type = "Stream?", DefaultValue = "null", Description = "The file's content, read off the browser; null when an upload target is asked for. The file manager disposes it once the call is over." },
                new() { Name = "Conflict", Type = "BitFileManagerConflict", DefaultValue = "Fail", Description = "What to do when the folder already holds an item of that name.", LinkType = LinkType.Link, Href = "#file-manager-conflict-enum" },
                new() { Name = "Existing", Type = "BitFileManagerItem?", DefaultValue = "null", Description = "For a Replace: the only item it may replace, as the user was shown it." },
                new() { Name = "Progress", Type = "IProgress<long>?", DefaultValue = "null", Description = "Where the provider reports how many bytes it has taken, if it can; the file manager counts what it reads of Content as well." },
            ]
        },
        new()
        {
            Title = "BitFileManagerUploadTarget",
            Id = "file-manager-upload-target",
            Description = "Where the browser sends a file itself, straight to the store (GetUploadTargetAsync): the file manager sends it from the browser, with its progress and Cancel, then hands the target back to CompleteUploadAsync.",
            Parameters =
            [
                new() { Name = "Url", Type = "string", DefaultValue = "", Description = "The address the browser sends the file to (http, https or relative)." },
                new() { Name = "Method", Type = "string", DefaultValue = "\"PUT\"", Description = "The HTTP method of the request." },
                new() { Name = "Headers", Type = "IReadOnlyDictionary<string, string>?", DefaultValue = "null", Description = "The headers the request carries (x-ms-blob-type for Azure, an authorization of the app's)." },
                new() { Name = "FormField", Type = "string?", DefaultValue = "null", Description = "The form field the file goes in, for a multipart/form-data request; null sends the file as the whole body, as a presigned address expects." },
                new() { Name = "State", Type = "object?", DefaultValue = "null", Description = "Anything of the provider's own that CompleteUploadAsync needs to find the file again." },
            ]
        },
        new()
        {
            Title = "BitFileManagerPdfPreview",
            Id = "file-manager-pdf-preview",
            Description = "A PDF the details pane previews, handed to the PdfPreviewTemplate. The same instance, holding the same bytes, comes with every render of the pane until another item is previewed, so a BitPdfViewer given BitPdfSource.FromBytes(context.Bytes, ...) keeps the document it opened.",
            Parameters =
            [
                new() { Name = "Bytes", Type = "byte[]", DefaultValue = "", Description = "The bytes of the PDF, up to 16 MB." },
                new() { Name = "Item", Type = "BitFileManagerItem", DefaultValue = "", Description = "The item previewed.", LinkType = LinkType.Link, Href = "#file-manager-item" },
            ]
        },
        new()
        {
            Title = "BitFileManagerContent",
            Id = "file-manager-content",
            Description = "A file's content (OpenAsync), which the file manager downloads and previews: an address the browser reads it from (FromUrl), or a stream (FromStream). An address is the better of the two; one of another origin has to send Content-Disposition: attachment for the browser to download it under its name.",
            Parameters =
            [
                new() { Name = "Url", Type = "string?", DefaultValue = "null", Description = "The address the browser reads the content from." },
                new() { Name = "Stream", Type = "Stream?", DefaultValue = "null", Description = "The content as a stream, sent to the browser and saved there; disposed with the content." },
                new() { Name = "ContentType", Type = "string?", DefaultValue = "null", Description = "The content's media type." },
                new() { Name = "FileName", Type = "string?", DefaultValue = "null", Description = "The name to save it under; null for the item's own." },
            ]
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
                new() { Name = "Created / Location", Type = "string", DefaultValue = "\"Date created\", \"Location\"", Description = "The labels of the details pane's properties beside the column headers' words." },
                new() { Name = "NewFolder / Cut / Copy / Paste / Rename / Delete / MoveToTrash / MoveTo / CopyTo / Open / Properties / MoreOptions", Type = "string", DefaultValue = "\"New folder\", \"Cut\", \"Copy\", \"Paste\", \"Rename\", \"Delete\", \"Move to trash\", \"Move to\", \"Copy to\", \"Open\", \"Properties\", \"More options\"", Description = "The actions, in the toolbar and the context menu; NewFolder is also the name a folder is created with." },
                new() { Name = "View / SortBy / SortAscending / SortDescending", Type = "string", DefaultValue = "\"View\", \"Sort by\", \"Ascending\", \"Descending\"", Description = "The context menu's submenus of the list's empty space." },
                new() { Name = "NameEmpty / NameTooLong / NameDots / NameSpaces / NameSeparator / NameControl / NameTaken", Type = "string", DefaultValue = "\"Type a name.\", ..., \"There's already an item named {0} here.\"", Description = "What is wrong with a name typed." },
                new() { Name = "DeleteTitle / DeleteMessage / Cancel", Type = "string", DefaultValue = "\"Delete {0}?\", \"This can't be undone.\", \"Cancel\"", Description = "The dialog that asks before items are deleted, and every Cancel." },
                new() { Name = "ConflictTitle / ConflictMessage / Replace / KeepBoth / Skip / ConflictApplyToNext / ConflictApplyToNextOne", Type = "string", DefaultValue = "\"Replace or skip?\", \"{1} already has an item named {0}.\", ...", Description = "The dialog that asks what to do with an item whose name is taken where it goes." },
                new() { Name = "MoveHere / CopyHere", Type = "string", DefaultValue = "\"Move here\", \"Copy here\"", Description = "The buttons of the Move to and Copy to dialog." },
                new() { Name = "Deleting / Moving / Copying", Type = "string", DefaultValue = "\"Deleting {0} of {1}\", ...", Description = "What the status bar says while an operation runs." },
                new() { Name = "DeleteDone / TrashDone / MoveDone / CopyDone / JobFailed / JobSkipped / JobCanceled / Dismiss", Type = "string", DefaultValue = "\"{0} deleted\", ..., \"Dismiss\"", Description = "What an operation says once it is over, and the button that takes it out of the status bar." },
                new() { Name = "ClipboardCut / ClipboardCopy", Type = "string", DefaultValue = "\"{0} cut\", \"{0} copied\"", Description = "What is announced once items are cut or copied for pasting." },
                new() { Name = "Upload / UploadFiles / UploadFolder / Download", Type = "string", DefaultValue = "\"Upload\", \"Upload files\", \"Upload folder\", \"Download\"", Description = "The toolbar's Upload and its menu, and Download, in the toolbar and the menus." },
                new() { Name = "Uploading / Downloading / UploadDone / DownloadDone", Type = "string", DefaultValue = "\"Uploading {0} of {1}\", ..., \"{0} uploaded to {1}\", \"{0} downloaded\"", Description = "What the status bar says while files are uploaded or downloaded, and once they are." },
                new() { Name = "SearchPlaceholder / FilterPlaceholder", Type = "string", DefaultValue = "\"Search {0}\", \"Filter {0}\"", Description = "The placeholder and the name of the search box, with the name of the folder shown: it searches through the provider, or filters where the provider cannot search." },
                new() { Name = "Searching / SearchDone / OpenFileLocation", Type = "string", DefaultValue = "\"Searching...\", \"{0} found in {1}\", \"Open file location\"", Description = "What the list and the status bar say while a search runs, what is announced once it is over (how many items were found where), and the context menu's item that goes to the folder of a result." },
                new() { Name = "UploadNotAccepted / UploadTooLarge / UploadUnreadable / JobRunning", Type = "string", DefaultValue = "\"Files of this type can't be uploaded here.\", ...", Description = "Why a file is not uploaded (a type Accept does not name, a size over MaxUploadSize, a file the browser could not read), and what files dropped while an operation runs are told." },
            ],
        },
        new()
        {
            Id = "class-styles",
            Title = "BitFileManagerClassStyles",
            Parameters =
            [
                new() { Name = "Root", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the root element of the BitFileManager." },
                new() { Name = "Toolbar", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the toolbar: its buttons that go between the folders, act on the items and switch the view." },
                new() { Name = "Address", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the path of the folder." },
                new() { Name = "SearchBox", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the search box, at the end of the header." },
                new() { Name = "Progress", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the bar that runs while a folder is read." },
                new() { Name = "Tree", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the folder tree." },
                new() { Name = "TreeNode", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for each folder of the folder tree." },
                new() { Name = "Splitter", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the handles that resize the folder tree and the details pane." },
                new() { Name = "List", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the list of the items: the grid of their rows, or the list of their tiles." },
                new() { Name = "HeaderRow", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the row of the column headers." },
                new() { Name = "Row", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for each row of an item." },
                new() { Name = "SelectedRow", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for each selected row, on top of its Row." },
                new() { Name = "Tile", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for each tile of an item, in the tiles view." },
                new() { Name = "SelectedTile", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for each selected tile, on top of its Tile." },
                new() { Name = "RenameInput", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the field a name is typed in, over the name of an item renamed or a folder created." },
                new() { Name = "Loading", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for what stands in place of the list while a folder with no item yet is read." },
                new() { Name = "Empty", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for what stands in place of the list for a folder with no items." },
                new() { Name = "NoResults", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for what stands in place of the list when a search or a filter matched none of the items there are." },
                new() { Name = "Error", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the error and its Retry button." },
                new() { Name = "DetailsPane", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the details pane." },
                new() { Name = "Preview", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the preview of the current item, in the details pane." },
                new() { Name = "Properties", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the properties of the current item, in the details pane." },
                new() { Name = "StatusBar", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the status bar." },
                new() { Name = "Job", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for an operation in the status bar: its progress and its Cancel while it runs, then what it did, with the items it failed for." },
            ],
        },
    ];

    private readonly List<ComponentSubEnum> componentSubEnums =
    [
        new()
        {
            Id = "file-manager-actions-enum",
            Name = "BitFileManagerActions",
            Description = "What the file manager offers the user to do (Actions), flags.",
            Items =
            [
                new() { Name = "None", Value = "0", Description = "Nothing but browsing and selecting." },
                new() { Name = "CreateFolder", Value = "1", Description = "Creating a folder." },
                new() { Name = "Rename", Value = "2", Description = "Renaming an item." },
                new() { Name = "Delete", Value = "4", Description = "Deleting items." },
                new() { Name = "Move", Value = "8", Description = "Cutting and pasting items, Move to, and dragging them onto a folder." },
                new() { Name = "Copy", Value = "16", Description = "Copying and pasting items, Copy to, and dragging them onto a folder with Ctrl (Option on macOS) held." },
                new() { Name = "Upload", Value = "32", Description = "Uploading files and folders: picked, dropped from the desktop or pasted." },
                new() { Name = "Download", Value = "64", Description = "Downloading files." },
                new() { Name = "Search", Value = "128", Description = "The search box: a search through the provider, or a filter of the folder by name where the provider cannot search." },
                new() { Name = "All", Value = "255", Description = "Every action." },
            ]
        },
        new()
        {
            Id = "file-manager-conflict-enum",
            Name = "BitFileManagerConflict",
            Description = "What to do with an item moved or copied into a folder that already has an item of its name (ConflictBehavior).",
            Items =
            [
                new() { Name = "Fail", Value = "0", Description = "Fail for the item." },
                new() { Name = "Replace", Value = "1", Description = "Put it in the place of the item in the way." },
                new() { Name = "KeepBoth", Value = "2", Description = "Keep the item in the way, and give the new one another name (the provider's, as \"report (2).pdf\")." },
                new() { Name = "Skip", Value = "3", Description = "Leave it where it is." },
            ]
        },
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
        },
        new()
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
                new() { Name = "Location", Value = "4", Description = "The folder the item is in, the column of a search's results; outside a search, by name." },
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
        new() { Name = "--bit-FileManager-splitter-active-color", DefaultValue = "--bit-clr-pri", Description = "The line of a handle under the pointer, dragged or focused." },
        new() { Name = "--bit-FileManager-drop-color", DefaultValue = "--bit-clr-pri", Description = "The ring of where a drag would land: a folder's row, tile or tree node, or the list." },
    ];



    private const string picturesPath = "Pictures";
    private const string assets = "/_content/Bit.BlazorUI.Demo.Client.Core";

    private static readonly DateTimeOffset Day = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);

    private readonly BitFileManagerMemoryProvider files = CreateFiles();
    private readonly BitFileManagerMemoryProvider emptyFiles = new("Empty");
    private readonly BitFileManagerMemoryProvider filterFiles = CreateFiles(new FilterOnlyProvider("My files"));
    private BitFileManagerMemoryProvider slowFiles = default!;
    private BitFileManagerMemoryProvider largeFiles = default!;
    private BitFileManagerMemoryProvider operationFiles = default!;
    private BitFileManagerMemoryProvider transferFiles = default!;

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
    private string? lastOperation;
    private string? lastTransfer;
    private string? commandMessage;
    private string? searchText;

    // The commands of the Actions and commands example: one in the toolbar and the menu for any selection, one in the menu
    // for a single file.
    private BitFileManagerCommand[] commands = [];

    // The items the Columns example tags as shared.
    private static readonly HashSet<string> sharedNames = ["Pictures", "Budget.xlsx", "README.md"];

    private readonly BitFileManagerParams[] managerParams =
    [
        new()
        {
            Columns = [BitFileManagerColumn.Name, BitFileManagerColumn.Size],
            FileSizeFormatter = size => $"{size:N0} bytes",
            ShowTree = false,
            Style = "--bit-FileManager-height: 18rem;",
        }
    ];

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

        operationFiles = CreateFiles();
        operationFiles.Latency = TimeSpan.FromMilliseconds(300);

        transferFiles = CreateFiles();
        transferFiles.MaxFileSize = 50 * 1024 * 1024;

        commands =
        [
            new()
            {
                Text = "Share",
                Icon = BitIconInfo.Bit(BitIconName.Share),
                ShowInToolbar = true,
                IsVisible = items => items.Count > 0,
                OnClick = items =>
                {
                    commandMessage = $"Shared {string.Join(", ", items.Select(i => i.Name))}.";
                    StateHasChanged();
                    return Task.CompletedTask;
                }
            },
            new()
            {
                Text = "Open in editor",
                IsVisible = items => items is [{ IsFolder: false }],
                OnClick = items =>
                {
                    commandMessage = $"Opened {items[0].Name} in the editor.";
                    StateHasChanged();
                    return Task.CompletedTask;
                }
            }
        ];

        largeFiles = new BitFileManagerMemoryProvider("Logs");
        for (var i = 1; i <= 10_000; i++)
        {
            largeFiles.AddFile($"log-{i:00000}.txt", 1_024 + i * 7, Day.AddMinutes(-i));
        }

        base.OnInitialized();
    }

    private static BitFileManagerMemoryProvider CreateFiles(BitFileManagerMemoryProvider? files = null)
    {
        files ??= new BitFileManagerMemoryProvider("My files");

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

    // What the Operations example says of the last operation.
    private static string Describe(BitFileManagerOperationResult result)
    {
        var text = $"{result.Operation}: {result.Done.Count} done";
        if (result.Failed.Count > 0) text += $", {result.Failed.Count} failed ({result.Failed[0].Message})";
        if (result.Skipped.Count > 0) text += $", {result.Skipped.Count} skipped";
        if (result.Canceled.Count > 0) text += $", {result.Canceled.Count} canceled";
        return text;
    }

    // The Actions and commands example keeps its README.md: a delete of it is called off.
    private void KeepReadme(BitFileManagerOperationEventArgs args)
    {
        if (args.Operation != BitFileManagerOperationKind.Delete || args.Items.Any(i => i.Name == "README.md") is false) return;

        args.Cancel = true;
        commandMessage = "README.md is kept: OnBeforeOperation called the delete off.";
    }

    private static bool IsFolderOrPicture(BitFileManagerItem item) =>
        item.IsFolder || item.Name.EndsWith(".png", StringComparison.OrdinalIgnoreCase) || item.Name.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase);

    // The in-memory provider, taken to have no search of its own: the file manager's box filters the folder instead (the Search example).
    private sealed class FilterOnlyProvider(string rootName) : BitFileManagerMemoryProvider(rootName)
    {
        public override BitFileManagerCapabilities Capabilities => base.Capabilities & ~BitFileManagerCapabilities.Search;
    }
}
