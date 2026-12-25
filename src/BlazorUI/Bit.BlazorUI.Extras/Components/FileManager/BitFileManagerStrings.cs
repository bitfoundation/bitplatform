namespace Bit.BlazorUI;

/// <summary>
/// The words of a <see cref="BitFileManager"/>: assign a customized instance to the file manager's
/// <see cref="BitFileManager.Strings"/> to translate or reword them. Every property defaults to the English text. What
/// it shows for an empty folder is not here but its EmptyText, which falls back to <see cref="BitStrings.NoItemsFound"/>.
/// </summary>
public class BitFileManagerStrings
{
    /// <summary>The strings a file manager uses when it is given none.</summary>
    internal static BitFileManagerStrings Default { get; } = new();

    /// <summary>The toolbar's button that goes back to the folder shown before (Alt+Left).</summary>
    public string Back { get; set; } = "Back";

    /// <summary>The label of when an item was made, in the details pane.</summary>
    public string Created { get; set; } = "Date created";

    /// <summary>The name of the details pane, and of the toolbar's button that shows or hides it.</summary>
    public string DetailsPane { get; set; } = "Details pane";

    /// <summary>The toolbar's button that shows the items in rows, under column headers.</summary>
    public string DetailsView { get; set; } = "Details";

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

    /// <summary>The label of the folder an item is in, in the details pane.</summary>
    public string Location { get; set; } = "Location";

    /// <summary>What the file manager says while it reads a folder it has nothing of yet.</summary>
    public string Loading { get; set; } = "Loading...";

    /// <summary>The header of the column of when each item was last changed.</summary>
    public string Modified { get; set; } = "Date modified";

    /// <summary>The header of the column of the names.</summary>
    public string Name { get; set; } = "Name";

    /// <summary>
    /// What the file manager announces once a folder it went to is listed: the folder's name ({0}) and how many items it
    /// shows ({1}, the <see cref="ItemCount"/> or <see cref="OneItem"/>).
    /// </summary>
    public string Navigated { get; set; } = "{0}, {1}";

    /// <summary>How many items a folder shows, when it is one.</summary>
    public string OneItem { get; set; } = "1 item";

    /// <summary>The name of the path of the folder, above the list.</summary>
    public string Path { get; set; } = "Path";

    /// <summary>The toolbar's button that reads the folder again.</summary>
    public string Refresh { get; set; } = "Refresh";

    /// <summary>The handle between the list and the details pane, which resizes the pane.</summary>
    public string ResizeDetails { get; set; } = "Resize the details pane";

    /// <summary>The handle between the folder tree and the list, which resizes the tree.</summary>
    public string ResizeTree { get; set; } = "Resize the folder tree";

    /// <summary>The button that asks the provider again after a folder could not be read.</summary>
    public string Retry { get; set; } = "Retry";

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

    /// <summary>The toolbar's button that shows the items as tiles.</summary>
    public string TilesView { get; set; } = "Tiles";

    /// <summary>The name of the toolbar.</summary>
    public string Toolbar { get; set; } = "Folders";

    /// <summary>The header of the column of the kinds of the items.</summary>
    public string Type { get; set; } = "Type";

    /// <summary>The toolbar's button that goes to the folder the shown one is in (Alt+Up or Backspace).</summary>
    public string Up { get; set; } = "Up";
}
