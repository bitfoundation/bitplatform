namespace Bit.BlazorUI;

/// <summary>
/// What a <see cref="BitFileManagerChange"/> says happened.
/// </summary>
public enum BitFileManagerChangeKind
{
    /// <summary>
    /// An item was added: created, copied or uploaded.
    /// </summary>
    Created,

    /// <summary>
    /// An item changed: renamed, moved (<see cref="BitFileManagerChange.OldFolderId"/> is where it was), or anything else
    /// it shows.
    /// </summary>
    Updated,

    /// <summary>
    /// An item was deleted, with everything in it.
    /// </summary>
    Deleted,

    /// <summary>
    /// A folder and what is inside it, all the way down, changed in ways the provider cannot tell one by one, so what is
    /// shown of them is listed again. A <see cref="BitFileManagerChange.FolderId"/> of null stands for every folder.
    /// </summary>
    Reset,
}
