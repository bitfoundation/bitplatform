namespace Bit.BlazorUI;

/// <summary>
/// What an operation of a <see cref="BitFileManager"/> did, once it is over (its
/// <see cref="BitFileManager.OnOperationCompleted"/>): the items it was done to, the ones that failed and why, the ones
/// skipped over a conflict, and the ones left when it was canceled.
/// </summary>
public class BitFileManagerOperationResult
{
    internal BitFileManagerOperationResult(BitFileManagerOperationKind operation,
                                           string? folderId,
                                           IReadOnlyList<BitFileManagerItem> done,
                                           IReadOnlyList<BitFileManagerOperationFailure> failed,
                                           IReadOnlyList<BitFileManagerItem> skipped,
                                           IReadOnlyList<BitFileManagerItem> canceled)
    {
        Operation = operation;
        FolderId = folderId;
        Done = done;
        Failed = failed;
        Skipped = skipped;
        Canceled = canceled;
    }



    /// <summary>
    /// The items the operation did not get to, because it was canceled.
    /// </summary>
    public IReadOnlyList<BitFileManagerItem> Canceled { get; }

    /// <summary>
    /// What the operation made, as the provider returned it: the folder created, the item renamed, the items as they are
    /// after a move, the copies, the files uploaded; for a delete or a download, the items deleted or downloaded, as they
    /// were. A file downloaded from an address (<see cref="BitFileManagerContent.Url"/>) is done once the browser is handed the
    /// address: the browser does not say whether it could save it.
    /// </summary>
    public IReadOnlyList<BitFileManagerItem> Done { get; }

    /// <summary>
    /// The items the operation failed for, each with why. For an upload, the files as the browser describes them (as
    /// <see cref="BitFileManagerOperationEventArgs.Items"/> names them), and so for <see cref="Skipped"/> and
    /// <see cref="Canceled"/> too.
    /// </summary>
    public IReadOnlyList<BitFileManagerOperationFailure> Failed { get; }

    /// <summary>
    /// The folder the operation was in: the one a folder was created in, the items were moved or copied into, or files were
    /// uploaded into; for a rename, a delete or a download, the folder the items were in, or null when they were in more
    /// than one, as the results of a search can be: each item's <see cref="BitFileManagerItem.ParentId"/> says which.
    /// </summary>
    public string? FolderId { get; }

    /// <summary>
    /// What was done: <see cref="BitFileManagerOperationKind.CreateFolder"/>, <see cref="BitFileManagerOperationKind.Rename"/>,
    /// <see cref="BitFileManagerOperationKind.Delete"/>, <see cref="BitFileManagerOperationKind.Move"/>,
    /// <see cref="BitFileManagerOperationKind.Copy"/>, <see cref="BitFileManagerOperationKind.Upload"/> or
    /// <see cref="BitFileManagerOperationKind.Open"/> (a download).
    /// </summary>
    public BitFileManagerOperationKind Operation { get; }

    /// <summary>
    /// The items left where they were over a conflict: the user, or the file manager's ConflictBehavior, skipped them.
    /// </summary>
    public IReadOnlyList<BitFileManagerItem> Skipped { get; }
}
