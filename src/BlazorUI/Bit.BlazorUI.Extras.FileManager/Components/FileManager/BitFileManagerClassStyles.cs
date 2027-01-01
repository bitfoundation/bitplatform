namespace Bit.BlazorUI;

public class BitFileManagerClassStyles
{
    /// <summary>
    /// Custom CSS classes/styles for the root element of the BitFileManager.
    /// </summary>
    public string? Root { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the toolbar of the BitFileManager: its buttons that go between the folders, act on the
    /// items and switch the view.
    /// </summary>
    public string? Toolbar { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the path of the BitFileManager: the breadcrumb of the shown folder and its ancestors.
    /// </summary>
    public string? Address { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the search box of the BitFileManager, at the end of its header: what searches the folder
    /// shown and the folders in it, or filters its items by name.
    /// </summary>
    public string? SearchBox { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the thin bar under the toolbar that runs while the BitFileManager reads a folder.
    /// </summary>
    public string? Progress { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the folder tree of the BitFileManager, beside the list.
    /// </summary>
    public string? Tree { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for each folder of the folder tree of the BitFileManager.
    /// </summary>
    public string? TreeNode { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the handles that resize the folder tree and the details pane of the BitFileManager.
    /// </summary>
    public string? Splitter { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the list of the items of the BitFileManager: the grid of their rows, or the list of their tiles.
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
    /// Custom CSS classes/styles for each tile of an item of the BitFileManager, in its tiles view.
    /// </summary>
    public string? Tile { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for each selected tile of the BitFileManager, on top of its <see cref="Tile"/>.
    /// </summary>
    public string? SelectedTile { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the field a name is typed in, over the name of an item renamed or a folder created.
    /// </summary>
    public string? RenameInput { get; set; }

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
    /// Custom CSS classes/styles for what the BitFileManager shows in place of the list when a search or a filter matched none
    /// of the items there are.
    /// </summary>
    public string? NoResults { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for what the BitFileManager shows in place of the list when a folder could not be read:
    /// the error and its Retry button.
    /// </summary>
    public string? Error { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the details pane of the BitFileManager: the preview and the properties of the current
    /// item.
    /// </summary>
    public string? DetailsPane { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the preview of the current item, in the details pane of the BitFileManager.
    /// </summary>
    public string? Preview { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the properties of the current item, in the details pane of the BitFileManager.
    /// </summary>
    public string? Properties { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the status bar of the BitFileManager: how many items the folder shows, and how many
    /// of them are selected.
    /// </summary>
    public string? StatusBar { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for an operation in the status bar of the BitFileManager: its progress and its Cancel button
    /// while it runs, then what it did, with the items it failed for.
    /// </summary>
    public string? Job { get; set; }
}
