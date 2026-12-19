namespace Bit.Bsync;

/// <summary>
/// Read membership (table <c>bs_document_access</c>): one row per document and principal that can or could read it, at the
/// version of the document's last change. Added to the application's model by
/// <see cref="BitBsyncServerEntityFrameworkCore.AddBitBsync"/>.
/// </summary>
public sealed class BsyncDocumentAccessRow
{
    /// <summary>The feed (<c>feed_id</c>).</summary>
    public int FeedId { get; set; }

    /// <summary>The principal key (<c>principal_key</c>).</summary>
    public string PrincipalKey { get; set; } = string.Empty;

    /// <summary>The version of the document's last change (<c>version</c>).</summary>
    public long Version { get; set; }

    /// <summary>The document id (<c>id</c>).</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Whether the principal can read the document; <see langword="false"/> records a revocation (<c>granted</c>).</summary>
    public bool Granted { get; set; }
}
