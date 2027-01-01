namespace Bit.BlazorUI;

/// <summary>
/// A file or a folder, as a <see cref="BitFileManagerProvider"/> describes it.
/// </summary>
/// <remarks>
/// An item never changes: a provider makes a new one for what changed (<c>item with { Name = name }</c>), and an
/// operation returns the item as it is afterwards, which a file manager puts in place of the one it held by its
/// <see cref="Id"/>. A provider may derive a record of its own from it, with more members.
/// </remarks>
public record BitFileManagerItem
{
    /// <summary>
    /// What the provider knows the item by: a string of its own choosing, stable for as long as the item exists. A file
    /// manager never reads anything into it, never builds one, and never shows one. A provider over a disk or a bucket
    /// may use paths; one over a drive's API uses the API's ids.
    /// </summary>
    public required string Id { get; init; }

    /// <summary>
    /// The <see cref="Id"/> of the folder the item is in, or null for the root.
    /// </summary>
    public string? ParentId { get; init; }

    /// <summary>
    /// The item's name, as the user sees and types it, extension included.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Whether the item is a folder, which holds items, rather than a file, which has content.
    /// </summary>
    public bool IsFolder { get; init; }

    /// <summary>
    /// The file's size in bytes, or null when it is not known (as for most folders).
    /// </summary>
    public long? Size { get; init; }

    /// <summary>
    /// When the item was last changed, if known.
    /// </summary>
    public DateTimeOffset? Modified { get; init; }

    /// <summary>
    /// When the item was created, if known.
    /// </summary>
    public DateTimeOffset? Created { get; init; }

    /// <summary>
    /// The file's media type (<c>image/png</c>), or null to have it read off the name's extension.
    /// </summary>
    public string? ContentType { get; init; }

    /// <summary>
    /// For a folder: whether it holds other folders, which a folder tree shows an expander for. Null while it is not known,
    /// in which case the tree shows one until the folder is listed.
    /// </summary>
    public bool? HasFolders { get; init; }

    /// <summary>
    /// The address of a small picture of the file, which the tiles show. A file manager never makes one by reading the
    /// file, which would download every image of a folder to show it.
    /// </summary>
    public string? ThumbnailUrl { get; init; }

    /// <summary>
    /// What the user may do with the item, which a file manager offers accordingly. A hint only: the provider decides
    /// every call on its own. Defaults to <see cref="BitFileManagerPermissions.All"/>.
    /// </summary>
    public BitFileManagerPermissions Permissions { get; init; } = BitFileManagerPermissions.All;

    /// <summary>
    /// Anything of the provider's or the app's own to keep with the item.
    /// </summary>
    public object? Data { get; init; }



    /// <summary>
    /// Whether <see cref="Permissions"/> holds every one of the given permissions.
    /// </summary>
    public bool Allows(BitFileManagerPermissions permissions) => (Permissions & permissions) == permissions;
}
