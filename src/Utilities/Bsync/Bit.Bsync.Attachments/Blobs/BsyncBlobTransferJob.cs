
namespace Bit.Bsync;

/// <summary>Durable transfer record, schema 1. It contains no credentials, file paths or presigned URLs.</summary>
/// <param name="SchemaVersion">Payload schema.</param>
/// <param name="Sha256">Content identity.</param>
/// <param name="Size">Expected verified length.</param>
/// <param name="Direction">Upload or download.</param>
/// <param name="State">Persisted state.</param>
/// <param name="Priority">Higher numbers run first.</param>
/// <param name="Attempts">Number of execution attempts.</param>
/// <param name="NextAttemptUtc">Backoff boundary.</param>
/// <param name="ErrorCode">Content-free failure classification.</param>
public sealed record BsyncBlobTransferJob(int SchemaVersion, string Sha256, long Size, BsyncBlobTransferDirection Direction,
    BsyncBlobTransferState State, int Priority, int Attempts, DateTimeOffset? NextAttemptUtc, string? ErrorCode)
{
    /// <summary>Initial enqueue time. Null for older schema-1 records whose original age is unknown.</summary>
    public DateTimeOffset? CreatedUtc { get; init; }

    /// <summary>When the job became complete or canceled; null while it is not terminal, and for older records.</summary>
    public DateTimeOffset? FinishedUtc { get; init; }

    /// <summary>
    /// Whether a finished download keeps its content pinned (B4). Otherwise the pin is released on completion and the
    /// content stays in the cache only until capacity needs the space, unless another owner (a package, a pending
    /// document) pins it.
    /// </summary>
    public bool KeepOffline { get; init; }
}
