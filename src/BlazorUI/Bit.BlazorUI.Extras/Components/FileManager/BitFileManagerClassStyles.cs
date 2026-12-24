namespace Bit.BlazorUI;

public class BitFileManagerClassStyles
{
    /// <summary>
    /// Custom CSS classes/styles for the root element of the BitFileManager.
    /// </summary>
    public string? Root { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the toolbar of the BitFileManager: the Back, Forward, Up and Refresh buttons.
    /// </summary>
    public string? Toolbar { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the path of the BitFileManager: the breadcrumb of the shown folder and its ancestors.
    /// </summary>
    public string? Address { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the thin bar under the toolbar that runs while the BitFileManager reads a folder.
    /// </summary>
    public string? Progress { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the list of the items of the BitFileManager: the grid of their rows.
    /// </summary>
    public string? List { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the row of the column headers of the BitFileManager.
    /// </summary>
    public string? HeaderRow { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for each row of an item of the BitFileManager.
    /// </summary>
    public string? Row { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for each selected row of the BitFileManager, on top of its <see cref="Row"/>.
    /// </summary>
    public string? SelectedRow { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for what the BitFileManager shows in place of the list while it reads a folder it has no
    /// item of yet.
    /// </summary>
    public string? Loading { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for what the BitFileManager shows in place of the list for a folder with no items.
    /// </summary>
    public string? Empty { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for what the BitFileManager shows in place of the list when a folder could not be read:
    /// the error and its Retry button.
    /// </summary>
    public string? Error { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the status bar of the BitFileManager: how many items the folder shows, and how many
    /// of them are selected.
    /// </summary>
    public string? StatusBar { get; set; }
}
