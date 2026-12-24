namespace Bit.BlazorUI;

/// <summary>
/// A change to a provider's store (<see cref="BitFileManagerProvider.Changed"/>), which a file manager applies to what it
/// shows.
/// </summary>
/// <remarks>
/// Changes are applied in the order they are raised, by the item's <see cref="BitFileManagerItem.Id"/>: an item added is
/// put in, an item updated takes the place of the one of its id, an item deleted is taken out. Applying one twice changes
/// nothing more, so a provider may report a change made by a file manager's own call as well, which a second file manager
/// over the same provider then shows.
/// </remarks>
public sealed class BitFileManagerChange
{
    private BitFileManagerChange(BitFileManagerChangeKind kind, string? folderId, string? itemId, BitFileManagerItem? item, string? oldFolderId)
    {
        Kind = kind;
        FolderId = folderId;
        ItemId = itemId;
        Item = item;
        OldFolderId = oldFolderId;
    }



    /// <summary>
    /// What happened.
    /// </summary>
    public BitFileManagerChangeKind Kind { get; }

    /// <summary>
    /// The folder whose contents changed: the item's folder, as it is now. Null for a <see cref="BitFileManagerChangeKind.Reset"/>
    /// of every folder, and for a change of the root itself.
    /// </summary>
    public string? FolderId { get; }

    /// <summary>
    /// The id of the item that changed, or null for a <see cref="BitFileManagerChangeKind.Reset"/>.
    /// </summary>
    public string? ItemId { get; }

    /// <summary>
    /// The item as it is now, for an item added or updated.
    /// </summary>
    public BitFileManagerItem? Item { get; }

    /// <summary>
    /// For an item moved: the folder it was in before.
    /// </summary>
    public string? OldFolderId { get; }



    /// <summary>
    /// An item was added.
    /// </summary>
    public static BitFileManagerChange Created(BitFileManagerItem item)
    {
        ArgumentNullException.ThrowIfNull(item);

        return new(BitFileManagerChangeKind.Created, item.ParentId, item.Id, item, null);
    }

    /// <summary>
    /// An item changed; for one that moved, <paramref name="oldFolderId"/> is the folder it was in.
    /// </summary>
    public static BitFileManagerChange Updated(BitFileManagerItem item, string? oldFolderId = null)
    {
        ArgumentNullException.ThrowIfNull(item);

        return new(BitFileManagerChangeKind.Updated, item.ParentId, item.Id, item, oldFolderId);
    }

    /// <summary>
    /// An item was deleted from the given folder, with everything in it.
    /// </summary>
    public static BitFileManagerChange Deleted(string itemId, string? folderId)
    {
        ArgumentNullException.ThrowIfNull(itemId);

        return new(BitFileManagerChangeKind.Deleted, folderId, itemId, null, null);
    }

    /// <summary>
    /// A folder changed in ways that cannot be told one by one, or, for a <paramref name="folderId"/> of null, every
    /// folder did.
    /// </summary>
    public static BitFileManagerChange Reset(string? folderId = null) => new(BitFileManagerChangeKind.Reset, folderId, null, null, null);
}
