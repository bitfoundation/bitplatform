namespace Bit.BlazorUI;

/// <summary>
/// What a <see cref="BitFileManagerProvider"/> can do beyond reading: each flag stands for the method of the same name,
/// and a file manager offers an operation only while its provider declares the flag for it.
/// </summary>
/// <remarks>
/// The flags are declared, never read off which methods a provider overrides: a provider can override a method and
/// still turn its operation off for one deployment, and nothing has to reflect over the provider to find out.
/// </remarks>
[Flags]
public enum BitFileManagerCapabilities
{
    /// <summary>
    /// Reading only: the provider lists folders and reads items, and changes nothing.
    /// </summary>
    None = 0,

    /// <summary>
    /// Searching a folder and the folders below it (<see cref="BitFileManagerProvider.SearchAsync"/>). Without it, a file
    /// manager filters the items of the folder it shows by name instead.
    /// </summary>
    Search = 1 << 0,

    /// <summary>
    /// Creating folders (<see cref="BitFileManagerProvider.CreateFolderAsync"/>).
    /// </summary>
    CreateFolder = 1 << 1,

    /// <summary>
    /// Renaming items (<see cref="BitFileManagerProvider.RenameAsync"/>).
    /// </summary>
    Rename = 1 << 2,

    /// <summary>
    /// Deleting items (<see cref="BitFileManagerProvider.DeleteAsync"/>).
    /// </summary>
    Delete = 1 << 3,

    /// <summary>
    /// Moving items to another folder (<see cref="BitFileManagerProvider.MoveAsync"/>).
    /// </summary>
    Move = 1 << 4,

    /// <summary>
    /// Copying items to a folder (<see cref="BitFileManagerProvider.CopyAsync"/>).
    /// </summary>
    Copy = 1 << 5,

    /// <summary>
    /// Uploading files (<see cref="BitFileManagerProvider.UploadAsync"/>, and
    /// <see cref="BitFileManagerProvider.GetUploadTargetAsync"/> for an upload straight from the browser).
    /// </summary>
    Upload = 1 << 6,

    /// <summary>
    /// Reading a file's content, to download or to preview it (<see cref="BitFileManagerProvider.OpenAsync"/>).
    /// </summary>
    Download = 1 << 7,

    /// <summary>
    /// A deleted item goes to a trash it can be restored from, so a delete is worded "Move to trash" and needs no
    /// confirmation. It says how <see cref="Delete"/> behaves, and means nothing without it.
    /// </summary>
    Trash = 1 << 8,

    /// <summary>
    /// The provider raises <see cref="BitFileManagerProvider.Changed"/> when its store changes, for whoever listens to it.
    /// <see cref="BitFileManager"/> does not yet: it shows a change made elsewhere once it is refreshed
    /// (<see cref="BitFileManager.RefreshAsync"/>) or the folder is gone to again.
    /// </summary>
    Changes = 1 << 9,
}
