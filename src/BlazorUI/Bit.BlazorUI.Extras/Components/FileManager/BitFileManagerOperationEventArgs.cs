namespace Bit.BlazorUI;

/// <summary>
/// An operation a <see cref="BitFileManager"/> is about to ask its provider for (its
/// <see cref="BitFileManager.OnBeforeOperation"/>), which the app may call off for reasons of its own. It is not where
/// access is checked: the provider decides what the user may do.
/// </summary>
public class BitFileManagerOperationEventArgs
{
    internal BitFileManagerOperationEventArgs(BitFileManagerOperationKind operation, IReadOnlyList<BitFileManagerItem> items, string? folderId, string? name)
    {
        Operation = operation;
        Items = items;
        FolderId = folderId;
        Name = name;
    }



    /// <summary>
    /// Set it to true to call the operation off: nothing is asked of the provider, and nothing is said to the user.
    /// </summary>
    public bool Cancel { get; set; }

    /// <summary>
    /// The folder the operation is in: the one a folder is created in, the items are moved or copied into, or files are
    /// uploaded into; for a rename, a delete or a download, the folder the items are in, or null when they are in more than
    /// one, as the results of a search can be: each item's <see cref="BitFileManagerItem.ParentId"/> says which.
    /// </summary>
    public string? FolderId { get; }

    /// <summary>
    /// The items the operation is about: the ones renamed, deleted, moved, copied or downloaded; none for a folder created.
    /// For an upload, the files as the browser describes them: each named, sized and typed as the user's file says, under
    /// its path in what was picked or dropped as its id (<c>photos/sea.jpg</c>), which is no provider's.
    /// </summary>
    public IReadOnlyList<BitFileManagerItem> Items { get; }

    /// <summary>
    /// The name of a folder created, or the new name of an item renamed; null for the other operations.
    /// </summary>
    public string? Name { get; }

    /// <summary>
    /// What is about to be done: <see cref="BitFileManagerOperationKind.CreateFolder"/>,
    /// <see cref="BitFileManagerOperationKind.Rename"/>, <see cref="BitFileManagerOperationKind.Delete"/>,
    /// <see cref="BitFileManagerOperationKind.Move"/>, <see cref="BitFileManagerOperationKind.Copy"/>,
    /// <see cref="BitFileManagerOperationKind.Upload"/> or <see cref="BitFileManagerOperationKind.Open"/> (a download).
    /// </summary>
    public BitFileManagerOperationKind Operation { get; }
}
