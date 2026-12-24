namespace Bit.BlazorUI;

/// <summary>
/// What the user may do with one item (<see cref="BitFileManagerItem.Permissions"/>), as its provider tells it.
/// </summary>
/// <remarks>
/// These are hints, never the check: a file manager hides or disables what an item does not allow, so the user is not
/// offered what would be refused, but the provider decides every call it gets on its own, whatever the item said.
/// </remarks>
[Flags]
public enum BitFileManagerPermissions
{
    /// <summary>
    /// Nothing but seeing the item where it is listed.
    /// </summary>
    None = 0,

    /// <summary>
    /// Opening the item: listing a folder's contents, previewing a file.
    /// </summary>
    Read = 1 << 0,

    /// <summary>
    /// Downloading a file's content.
    /// </summary>
    Download = 1 << 1,

    /// <summary>
    /// Copying the item to another folder.
    /// </summary>
    Copy = 1 << 2,

    /// <summary>
    /// Renaming the item.
    /// </summary>
    Rename = 1 << 3,

    /// <summary>
    /// Moving the item to another folder.
    /// </summary>
    Move = 1 << 4,

    /// <summary>
    /// Deleting the item.
    /// </summary>
    Delete = 1 << 5,

    /// <summary>
    /// For a folder: creating folders in it, uploading files into it, and moving or copying items into it.
    /// </summary>
    Write = 1 << 6,

    /// <summary>
    /// Everything.
    /// </summary>
    All = Read | Download | Copy | Rename | Move | Delete | Write,
}
