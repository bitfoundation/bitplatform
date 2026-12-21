namespace Bit.Bsync;

/// <summary>
/// The latest version of one document of a feed, tombstones included (table <c>bs_documents</c>). Added to the
/// application's model by <see cref="BitBsyncServerEntityFrameworkCore.AddBitBsync"/>.
/// </summary>
public sealed class BsyncDocumentRow
{
    /// <summary>The feed (<c>feed_id</c>).</summary>
    public long FeedId { get; set; }

    /// <summary>The document id (<c>id</c>).</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>
    /// The id's UTF-16 code units in big-endian order, as hexadecimal (<c>id_key</c>), and with <see cref="FeedId"/> the
    /// row's key. The column stores the bytes, so documents are found and kept unique by ordinal id, and direct reads page
    /// in ordinal id order, whatever the database's collation.
    /// </summary>
    public string IdKey { get; set; } = string.Empty;

    /// <summary>The version of the document's last change (<c>version</c>).</summary>
    public long Version { get; set; }

    /// <summary>Whether the document is a tombstone (<c>deleted</c>).</summary>
    public bool Deleted { get; set; }

    /// <summary>The document's JSON (<c>document</c>).</summary>
    public string Document { get; set; } = string.Empty;
}
