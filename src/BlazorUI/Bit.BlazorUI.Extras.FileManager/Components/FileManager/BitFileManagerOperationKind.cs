namespace Bit.BlazorUI;

/// <summary>
/// The kinds of call a file manager makes to its <see cref="BitFileManagerProvider"/>.
/// </summary>
public enum BitFileManagerOperationKind
{
    /// <summary>
    /// Reading one item, the root or an item's ancestors.
    /// </summary>
    Read,

    /// <summary>
    /// Listing a folder, or its folders alone.
    /// </summary>
    List,

    /// <summary>
    /// Searching a folder.
    /// </summary>
    Search,

    /// <summary>
    /// Creating a folder.
    /// </summary>
    CreateFolder,

    /// <summary>
    /// Renaming an item.
    /// </summary>
    Rename,

    /// <summary>
    /// Deleting an item.
    /// </summary>
    Delete,

    /// <summary>
    /// Moving an item to another folder.
    /// </summary>
    Move,

    /// <summary>
    /// Copying an item to a folder.
    /// </summary>
    Copy,

    /// <summary>
    /// Uploading a file.
    /// </summary>
    Upload,

    /// <summary>
    /// Reading a file's content, to download or preview it.
    /// </summary>
    Open,
}
