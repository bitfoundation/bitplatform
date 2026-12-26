namespace Bit.BlazorUI;

/// <summary>
/// What a <see cref="BitFileManager"/> offers the user to do with the items (its <see cref="BitFileManager.Actions"/>). An
/// action is offered only where three things agree: the provider declares the capability
/// (<see cref="BitFileManagerProvider.Capabilities"/>), the item allows it (<see cref="BitFileManagerItem.Permissions"/>),
/// and these flags hold it.
/// </summary>
[Flags]
public enum BitFileManagerActions
{
    /// <summary>
    /// Nothing but browsing and selecting.
    /// </summary>
    None = 0,

    /// <summary>
    /// Creating a folder, in the toolbar and the context menu.
    /// </summary>
    CreateFolder = 1 << 0,

    /// <summary>
    /// Renaming an item: F2, the toolbar and the context menu.
    /// </summary>
    Rename = 1 << 1,

    /// <summary>
    /// Deleting items: the Delete key, the toolbar and the context menu.
    /// </summary>
    Delete = 1 << 2,

    /// <summary>
    /// Moving items: cutting and pasting them (Ctrl+X, Ctrl+V), Move to, and dragging them onto a folder.
    /// </summary>
    Move = 1 << 3,

    /// <summary>
    /// Copying items: copying and pasting them (Ctrl+C, Ctrl+V), Copy to, and dragging them onto a folder with Ctrl (Option
    /// on macOS) held.
    /// </summary>
    Copy = 1 << 4,

    /// <summary>
    /// Uploading files and folders: the toolbar, the context menu, and files dropped or pasted from the desktop.
    /// </summary>
    Upload = 1 << 5,

    /// <summary>
    /// Downloading files: the toolbar and the context menu.
    /// </summary>
    Download = 1 << 6,

    /// <summary>
    /// Searching: the search box in the header, which searches the folder shown and every folder in it through the
    /// provider (<see cref="BitFileManagerCapabilities.Search"/>), or filters the items of the folder shown by name where the
    /// provider cannot search.
    /// </summary>
    Search = 1 << 7,

    /// <summary>
    /// Every action.
    /// </summary>
    All = CreateFolder | Rename | Delete | Move | Copy | Upload | Download | Search,
}
