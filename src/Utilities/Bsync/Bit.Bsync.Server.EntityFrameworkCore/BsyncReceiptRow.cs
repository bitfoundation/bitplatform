namespace Bit.Bsync;

/// <summary>
/// The recorded outcome of one pushed operation, so a resend is answered the same way without a second effect (table
/// <c>bs_receipts</c>). Added to the application's model by <see cref="BitBsyncServerEntityFrameworkCore.AddBitBsync"/>.
/// </summary>
public sealed class BsyncReceiptRow
{
    /// <summary>The feed (<c>feed_id</c>).</summary>
    public long FeedId { get; set; }

    /// <summary>The operation id (<c>operation_id</c>).</summary>
    public string OperationId { get; set; } = string.Empty;

    /// <summary>
    /// The operation id's UTF-16 code units in big-endian order, as hexadecimal (<c>operation_key</c>), and with
    /// <see cref="FeedId"/> the row's key. The column stores the bytes, so operations are found and kept unique by ordinal
    /// id whatever the database's collation.
    /// </summary>
    public string OperationKey { get; set; } = string.Empty;

    /// <summary>A hash of the operation, to tell a resend from a reused operation id (<c>fingerprint</c>).</summary>
    public string Fingerprint { get; set; } = string.Empty;

    /// <summary>The outcome's <see cref="BsyncPushOutcomeKind"/> (<c>kind</c>).</summary>
    public short Kind { get; set; }

    /// <summary>The accepted or current version (<c>version</c>).</summary>
    public long? Version { get; set; }

    /// <summary>The error code of a rejection (<c>error_code</c>).</summary>
    public string? ErrorCode { get; set; }

    /// <summary>The message of a rejection (<c>message</c>).</summary>
    public string? Message { get; set; }

    /// <summary>The outcome's document when it differs from the submitted one (<c>document</c>).</summary>
    public string? Document { get; set; }

    /// <summary>The arguments of a rejection, as JSON (<c>arguments</c>).</summary>
    public string? Arguments { get; set; }

    /// <summary>When the receipt was written, in Unix milliseconds (<c>created_at</c>).</summary>
    public long CreatedAt { get; set; }
}
