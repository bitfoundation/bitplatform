namespace Bit.BlazorUI;

/// <summary>
/// The words of a <see cref="BitFileManager"/>: assign a customized instance to the file manager's
/// <see cref="BitFileManager.Strings"/> to translate or reword them. Every property defaults to the English text. What
/// it shows for an empty folder is not here but its EmptyText, which falls back to <see cref="BitStrings.NoItemsFound"/>,
/// nor what it shows for a search that found nothing: its NoResultsText, which falls back to
/// <see cref="BitStrings.NoResultsFound"/>.
/// </summary>
public class BitFileManagerStrings
{
    /// <summary>The strings a file manager uses when it is given none.</summary>
    internal static BitFileManagerStrings Default { get; } = new();

    /// <summary>The toolbar's button that goes back to the folder shown before (Alt+Left).</summary>
    public string Back { get; set; } = "Back";

    /// <summary>
    /// The button that cancels an operation that runs, and the one that closes a dialog without doing anything.
    /// </summary>
    public string Cancel { get; set; } = "Cancel";

    /// <summary>
    /// What the file manager says once items are copied for pasting ({0}, the <see cref="ItemCount"/>, <see
    /// cref="OneItem"/> or the name of the one item).
    /// </summary>
    public string ClipboardCopy { get; set; } = "{0} copied";

    /// <summary>
    /// What the file manager says once items are cut for pasting ({0}, as for <see cref="ClipboardCopy"/>).
    /// </summary>
    public string ClipboardCut { get; set; } = "{0} cut";

    /// <summary>
    /// The checkbox of the conflict dialog that answers the same for the conflicts still to come ({0}, how many items
    /// are left), when it is not one.
    /// </summary>
    public string ConflictApplyToNext { get; set; } = "Do this for the next {0} conflicts";

    /// <summary>The checkbox of the conflict dialog that answers the same for the one item still to come.</summary>
    public string ConflictApplyToNextOne { get; set; } = "Do this for the next conflict";

    /// <summary>
    /// What the conflict dialog says: the name of the item in the way ({0}) and of the folder it is in ({1}).
    /// </summary>
    public string ConflictMessage { get; set; } = "{1} already has an item named {0}.";

    /// <summary>
    /// The title of the dialog that asks what to do with an item whose name is already taken where it goes.
    /// </summary>
    public string ConflictTitle { get; set; } = "Replace or skip?";

    /// <summary>The action that copies the selected items for pasting (Ctrl+C).</summary>
    public string Copy { get; set; } = "Copy";

    /// <summary>
    /// What the file manager says once items are copied: how many ({0}, the <see cref="ItemCount"/> or <see
    /// cref="OneItem"/>) and where to ({1}).
    /// </summary>
    public string CopyDone { get; set; } = "{0} copied to {1}";

    /// <summary>The button of the Copy to dialog that copies the items into the folder it shows.</summary>
    public string CopyHere { get; set; } = "Copy here";

    /// <summary>What the status bar says while items are copied: how many are done ({0}) of how many ({1}).</summary>
    public string Copying { get; set; } = "Copying {0} of {1}";

    /// <summary>
    /// The action that copies the selected items into a folder picked in a dialog, and the title of that dialog.
    /// </summary>
    public string CopyTo { get; set; } = "Copy to";

    /// <summary>The label of when an item was made, in the details pane.</summary>
    public string Created { get; set; } = "Date created";

    /// <summary>The action that cuts the selected items for pasting elsewhere (Ctrl+X).</summary>
    public string Cut { get; set; } = "Cut";

    /// <summary>
    /// The action that deletes the selected items (Delete), and the button of the dialog that asks first.
    /// </summary>
    public string Delete { get; set; } = "Delete";

    /// <summary>
    /// What the file manager says once items are deleted ({0}, the <see cref="ItemCount"/> or <see cref="OneItem"/>).
    /// </summary>
    public string DeleteDone { get; set; } = "{0} deleted";

    /// <summary>What the dialog that asks before items are deleted says under its title.</summary>
    public string DeleteMessage { get; set; } = "This can't be undone.";

    /// <summary>
    /// The title of the dialog that asks before items are deleted: what is deleted ({0}, the name of the one item, or
    /// the <see cref="ItemCount"/>).
    /// </summary>
    public string DeleteTitle { get; set; } = "Delete {0}?";

    /// <summary>What the status bar says while items are deleted: how many are done ({0}) of how many ({1}).</summary>
    public string Deleting { get; set; } = "Deleting {0} of {1}";

    /// <summary>The name of the details pane, and of the toolbar's button that shows or hides it.</summary>
    public string DetailsPane { get; set; } = "Details pane";

    /// <summary>The toolbar's button that shows the items in rows, under column headers.</summary>
    public string DetailsView { get; set; } = "Details";

    /// <summary>The button that takes what an operation said out of the status bar.</summary>
    public string Dismiss { get; set; } = "Dismiss";

    /// <summary>The action that downloads the selected files, in the toolbar and the context menu.</summary>
    public string Download { get; set; } = "Download";

    /// <summary>
    /// What the file manager says once files are downloaded ({0}, the <see cref="ItemCount"/> or <see cref="OneItem"/>).
    /// </summary>
    public string DownloadDone { get; set; } = "{0} downloaded";

    /// <summary>What the status bar says while files are downloaded: the one under way ({0}) of how many ({1}).</summary>
    public string Downloading { get; set; } = "Downloading {0} of {1}";

    /// <summary>What the user is shown when an item with the same name is already there.</summary>
    public string ErrorConflict { get; set; } = "An item with that name is already there.";

    /// <summary>What the user is shown when the storage refuses what was asked of it.</summary>
    public string ErrorDenied { get; set; } = "You don't have permission to do that.";

    /// <summary>What the user is shown when the storage does not take a name.</summary>
    public string ErrorInvalidName { get; set; } = "That name can't be used.";

    /// <summary>What the user is shown when items can't go where they were sent.</summary>
    public string ErrorInvalidTarget { get; set; } = "The items can't go there.";

    /// <summary>What the user is shown when an item is no longer there.</summary>
    public string ErrorNotFound { get; set; } = "The item is no longer there.";

    /// <summary>What the user is shown when the storage can't do that with this item.</summary>
    public string ErrorNotSupported { get; set; } = "That can't be done with this item.";

    /// <summary>
    /// What the user is shown for any other failure: the provider's own message is never shown, since it can hold a
    /// server's path or a connection string.
    /// </summary>
    public string ErrorOther { get; set; } = "Something went wrong.";

    /// <summary>What the user is shown when the storage has no room left.</summary>
    public string ErrorQuotaExceeded { get; set; } = "There is no room left in the storage.";

    /// <summary>What the user is shown when a file is larger than the storage takes.</summary>
    public string ErrorTooLarge { get; set; } = "The file is too large.";

    /// <summary>What the user is shown when the storage can't be reached for now, beside a Retry button.</summary>
    public string ErrorUnavailable { get; set; } = "The storage can't be reached right now.";

    /// <summary>The name of the file manager's region, unless its AriaLabel names it.</summary>
    public string FileManager { get; set; } = "File manager";

    /// <summary>
    /// The placeholder and the name of the search box where the provider cannot search, and the box filters the items of the
    /// folder shown by name, with that folder's name ({0}).
    /// </summary>
    public string FilterPlaceholder { get; set; } = "Filter {0}";

    /// <summary>
    /// What the file manager says when the folder it showed or was sent to is gone, with that folder's name, or its id
    /// when its name is not known ({0}), and the name of the folder it went to instead ({1}).
    /// </summary>
    public string FolderGone { get; set; } = "{0} is no longer there. Showing {1}.";

    /// <summary>The name of the tree of the folders, beside the list.</summary>
    public string FolderTree { get; set; } = "Folder tree";

    /// <summary>The toolbar's button that goes forward to the folder Back left (Alt+Right).</summary>
    public string Forward { get; set; } = "Forward";

    /// <summary>How many items a folder shows ({0}), when it is not one.</summary>
    public string ItemCount { get; set; } = "{0} items";

    /// <summary>What the file manager adds to what an operation did when it was canceled.</summary>
    public string JobCanceled { get; set; } = "canceled";

    /// <summary>
    /// What the file manager adds to what an operation did for the items it failed for ({0}, the <see
    /// cref="ItemCount"/> or <see cref="OneItem"/>).
    /// </summary>
    public string JobFailed { get; set; } = "{0} failed";

    /// <summary>
    /// What the file manager says of files dropped or pasted while an operation runs, which it does not upload.
    /// </summary>
    public string JobRunning { get; set; } = "Wait for the operation under way to end, then try again.";

    /// <summary>
    /// What the file manager adds to what an operation did for the items it skipped over a conflict ({0}, as for <see
    /// cref="JobFailed"/>).
    /// </summary>
    public string JobSkipped { get; set; } = "{0} skipped";

    /// <summary>
    /// The button of the conflict dialog that keeps the item in the way and gives the new one another name.
    /// </summary>
    public string KeepBoth { get; set; } = "Keep both";

    /// <summary>The type of a compressed archive (zip, 7z, tar).</summary>
    public string KindArchive { get; set; } = "Archive";

    /// <summary>The type of a sound file.</summary>
    public string KindAudio { get; set; } = "Audio";

    /// <summary>The type of a source code or data file (cs, js, json, xml).</summary>
    public string KindCode { get; set; } = "Source code";

    /// <summary>The type of a word processor's document.</summary>
    public string KindDocument { get; set; } = "Document";

    /// <summary>The type of a file of no kind the file manager knows, and with no extension.</summary>
    public string KindFile { get; set; } = "File";

    /// <summary>The type of a file of no kind the file manager knows, with its extension in capitals ({0}).</summary>
    public string KindFileWithExtension { get; set; } = "{0} file";

    /// <summary>The type of a folder.</summary>
    public string KindFolder { get; set; } = "Folder";

    /// <summary>The type of a picture.</summary>
    public string KindImage { get; set; } = "Image";

    /// <summary>The type of a PDF.</summary>
    public string KindPdf { get; set; } = "PDF document";

    /// <summary>The type of a slide deck.</summary>
    public string KindPresentation { get; set; } = "Presentation";

    /// <summary>The type of a spreadsheet, a CSV file included.</summary>
    public string KindSpreadsheet { get; set; } = "Spreadsheet";

    /// <summary>The type of a plain text file.</summary>
    public string KindText { get; set; } = "Text document";

    /// <summary>The type of a video.</summary>
    public string KindVideo { get; set; } = "Video";

    /// <summary>What the file manager says while it reads a folder it has nothing of yet.</summary>
    public string Loading { get; set; } = "Loading...";

    /// <summary>The label of the folder an item is in, in the details pane.</summary>
    public string Location { get; set; } = "Location";

    /// <summary>The header of the column of when each item was last changed.</summary>
    public string Modified { get; set; } = "Date modified";

    /// <summary>The button of a row, and of a narrow toolbar, that opens a menu of what can be done.</summary>
    public string MoreOptions { get; set; } = "More options";

    /// <summary>
    /// What the file manager says once items are moved: how many ({0}, the <see cref="ItemCount"/> or <see
    /// cref="OneItem"/>) and where to ({1}).
    /// </summary>
    public string MoveDone { get; set; } = "{0} moved to {1}";

    /// <summary>The button of the Move to dialog that moves the items into the folder it shows.</summary>
    public string MoveHere { get; set; } = "Move here";

    /// <summary>
    /// The action that moves the selected items into a folder picked in a dialog, and the title of that dialog.
    /// </summary>
    public string MoveTo { get; set; } = "Move to";

    /// <summary>
    /// The action that deletes the selected items, for a provider whose deletes go to a trash (Delete).
    /// </summary>
    public string MoveToTrash { get; set; } = "Move to trash";

    /// <summary>What the status bar says while items are moved: how many are done ({0}) of how many ({1}).</summary>
    public string Moving { get; set; } = "Moving {0} of {1}";

    /// <summary>The header of the column of the names.</summary>
    public string Name { get; set; } = "Name";

    /// <summary>What the file manager says of a name typed with a control character in it.</summary>
    public string NameControl { get; set; } = "A name can't hold control characters.";

    /// <summary>What the file manager says of a name typed that is . or ..</summary>
    public string NameDots { get; set; } = "A name can't be . or ..";

    /// <summary>What the file manager says of a name typed that is empty.</summary>
    public string NameEmpty { get; set; } = "Type a name.";

    /// <summary>What the file manager says of a name typed with a / or a \ in it.</summary>
    public string NameSeparator { get; set; } = "A name can't hold / or \\.";

    /// <summary>What the file manager says of a name typed that starts or ends with a space.</summary>
    public string NameSpaces { get; set; } = "A name can't start or end with a space.";

    /// <summary>What the file manager says of a name typed that another item of the folder has ({0}).</summary>
    public string NameTaken { get; set; } = "There's already an item named {0} here.";

    /// <summary>What the file manager says of a name typed that is longer than 255 characters.</summary>
    public string NameTooLong { get; set; } = "That name is too long.";

    /// <summary>
    /// What the file manager announces once a folder it went to is listed: the folder's name ({0}) and how many items it
    /// shows ({1}, the <see cref="ItemCount"/> or <see cref="OneItem"/>).
    /// </summary>
    public string Navigated { get; set; } = "{0}, {1}";

    /// <summary>
    /// The action that creates a folder, and the name it is created with ("New folder (2)" when that is taken).
    /// </summary>
    public string NewFolder { get; set; } = "New folder";

    /// <summary>How many items a folder shows, when it is one.</summary>
    public string OneItem { get; set; } = "1 item";

    /// <summary>The context menu's item that opens an item: a folder is gone into, a file raises OnOpen.</summary>
    public string Open { get; set; } = "Open";

    /// <summary>
    /// The context menu's item that goes from a result of a search to the folder it is in, with the item current there.
    /// </summary>
    public string OpenFileLocation { get; set; } = "Open file location";

    /// <summary>The action that pastes the items cut or copied into a folder (Ctrl+V).</summary>
    public string Paste { get; set; } = "Paste";

    /// <summary>The name of the path of the folder, above the list.</summary>
    public string Path { get; set; } = "Path";

    /// <summary>The context menu's item that shows an item in the details pane.</summary>
    public string Properties { get; set; } = "Properties";

    /// <summary>The toolbar's button that reads the folder again.</summary>
    public string Refresh { get; set; } = "Refresh";

    /// <summary>The action that renames an item (F2), and the name of the field the name is typed in.</summary>
    public string Rename { get; set; } = "Rename";

    /// <summary>The button of the conflict dialog that puts the new item in the place of the one in the way.</summary>
    public string Replace { get; set; } = "Replace";

    /// <summary>The handle between the list and the details pane, which resizes the pane.</summary>
    public string ResizeDetails { get; set; } = "Resize the details pane";

    /// <summary>The handle between the folder tree and the list, which resizes the tree.</summary>
    public string ResizeTree { get; set; } = "Resize the folder tree";

    /// <summary>The button that asks the provider again after a folder could not be read.</summary>
    public string Retry { get; set; } = "Retry";

    /// <summary>
    /// What the file manager says once a search is over, or a filter is applied: how many items it found ({0}: "3 items",
    /// "1 item") in the folder searched or filtered ({1}).
    /// </summary>
    public string SearchDone { get; set; } = "{0} found in {1}";

    /// <summary>What the file manager says in place of the list and in its status bar while a search is under way.</summary>
    public string Searching { get; set; } = "Searching...";

    /// <summary>
    /// The placeholder and the name of the search box, which searches the folder shown and every folder in it, with that
    /// folder's name ({0}).
    /// </summary>
    public string SearchPlaceholder { get; set; } = "Search {0}";

    /// <summary>The checkbox of the column header that selects every item shown, or none.</summary>
    public string SelectAll { get; set; } = "Select all";

    /// <summary>How many items are selected ({0}).</summary>
    public string Selected { get; set; } = "{0} selected";

    /// <summary>How many items are selected ({0}), and the size of the files among them ({1}).</summary>
    public string SelectedWithSize { get; set; } = "{0} selected ({1})";

    /// <summary>The header of the column of the sizes.</summary>
    public string Size { get; set; } = "Size";

    /// <summary>A size of a number of bytes ({0}) under a kilobyte, when it is not one.</summary>
    public string SizeBytes { get; set; } = "{0} bytes";

    /// <summary>A size in gigabytes ({0}).</summary>
    public string SizeGigabytes { get; set; } = "{0} GB";

    /// <summary>A size in kilobytes ({0}).</summary>
    public string SizeKilobytes { get; set; } = "{0} KB";

    /// <summary>A size in megabytes ({0}).</summary>
    public string SizeMegabytes { get; set; } = "{0} MB";

    /// <summary>A size of one byte.</summary>
    public string SizeOneByte { get; set; } = "1 byte";

    /// <summary>A size in terabytes ({0}).</summary>
    public string SizeTerabytes { get; set; } = "{0} TB";

    /// <summary>The button of the conflict dialog that leaves the item where it is.</summary>
    public string Skip { get; set; } = "Skip";

    /// <summary>The Sort by menu's item that sorts from A to Z, oldest first, smallest first.</summary>
    public string SortAscending { get; set; } = "Ascending";

    /// <summary>The context menu's submenu that sorts the items by a column.</summary>
    public string SortBy { get; set; } = "Sort by";

    /// <summary>The Sort by menu's item that sorts from Z to A, newest first, largest first.</summary>
    public string SortDescending { get; set; } = "Descending";

    /// <summary>The toolbar's button that shows the items as tiles.</summary>
    public string TilesView { get; set; } = "Tiles";

    /// <summary>The name of the toolbar.</summary>
    public string Toolbar { get; set; } = "Folders";

    /// <summary>
    /// What the file manager says once items are moved to the trash ({0}, the <see cref="ItemCount"/> or <see
    /// cref="OneItem"/>).
    /// </summary>
    public string TrashDone { get; set; } = "{0} moved to trash";

    /// <summary>The header of the column of the kinds of the items.</summary>
    public string Type { get; set; } = "Type";

    /// <summary>The toolbar's button that goes to the folder the shown one is in (Alt+Up or Backspace).</summary>
    public string Up { get; set; } = "Up";

    /// <summary>The toolbar's button that uploads files or a folder into the folder shown.</summary>
    public string Upload { get; set; } = "Upload";

    /// <summary>
    /// What the file manager says once files are uploaded ({0}, as for <see cref="DownloadDone"/>; {1}, the name of the
    /// folder they went into).
    /// </summary>
    public string UploadDone { get; set; } = "{0} uploaded to {1}";

    /// <summary>The action that picks files to upload, in the Upload menu and the context menu.</summary>
    public string UploadFiles { get; set; } = "Upload files";

    /// <summary>
    /// The action that picks a folder to upload with everything in it, in the Upload menu and the context menu.
    /// </summary>
    public string UploadFolder { get; set; } = "Upload folder";

    /// <summary>What the status bar says while files are uploaded: the one under way ({0}) of how many ({1}).</summary>
    public string Uploading { get; set; } = "Uploading {0} of {1}";

    /// <summary>Why a file is not uploaded whose type is not one the file manager's Accept names.</summary>
    public string UploadNotAccepted { get; set; } = "Files of this type can't be uploaded here.";

    /// <summary>
    /// Why a file is not uploaded that is larger than the file manager's MaxUploadSize ({0}, that size).
    /// </summary>
    public string UploadTooLarge { get; set; } = "The file is larger than {0}, the most that can be uploaded.";

    /// <summary>Why a file is not uploaded that the browser could not read.</summary>
    public string UploadUnreadable { get; set; } = "The file couldn't be read.";

    /// <summary>The context menu's submenu that shows the items in rows or as tiles.</summary>
    public string View { get; set; } = "View";
}
