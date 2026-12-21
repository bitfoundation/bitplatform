namespace Bit.Bsync;

/// <summary>
/// Read membership (table <c>bs_document_access</c>): one row per document and principal that can or could read it, at the
/// version of the document's last change. Added to the application's model by
/// <see cref="BitBsyncServerEntityFrameworkCore.AddBitBsync"/>.
/// </summary>
public sealed class BsyncDocumentAccessRow
{
    /// <summary>The feed (<c>feed_id</c>).</summary>
    public long FeedId { get; set; }

    /// <summary>
    /// The principal key's UTF-16 code units in big-endian order, as hexadecimal (<c>principal_key</c>). The column stores
    /// the bytes, so principals are matched ordinally whatever the database's collation.
    /// </summary>
    public string PrincipalKey { get; set; } = string.Empty;

    /// <summary>The principal key (<c>principal</c>).</summary>
    public string Principal { get; set; } = string.Empty;

    /// <summary>The version of the document's last change (<c>version</c>).</summary>
    public long Version { get; set; }

    /// <summary>The document id's UTF-16 code units in big-endian order, as hexadecimal (<c>id_key</c>), as in <see cref="BsyncDocumentRow.IdKey"/>.</summary>
    public string IdKey { get; set; } = string.Empty;

    /// <summary>The document id (<c>id</c>).</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Whether the principal can read the document; <see langword="false"/> records a revocation (<c>granted</c>).</summary>
    public bool Granted { get; set; }
}
