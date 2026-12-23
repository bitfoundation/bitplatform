
namespace Bit.Bsync;

/// <summary>Versioned repair journal, separate from document operations. No credentials or signed URLs are persisted.</summary>
/// <param name="SchemaVersion">Journal schema, currently 1.</param>
/// <param name="Sha256">Plaintext identity.</param>
/// <param name="Size">Expected plaintext length.</param>
/// <param name="SourceAuthority">Credential-free blob route identity.</param>
/// <param name="Generation">Unique repair attempt lineage; a physical lock fences the observed content through promotion.</param>
/// <param name="State">Recoverable progress.</param>
/// <param name="Attempts">Transfer attempts observed by this journal.</param>
/// <param name="NextAttemptUtc">Retry boundary, if applicable.</param>
/// <param name="ErrorCode">Content-free diagnostic.</param>
public sealed record BsyncBlobRepairJob(int SchemaVersion, string Sha256, long Size, string SourceAuthority, string Generation,
    BsyncBlobRepairState State, int Attempts, DateTimeOffset? NextAttemptUtc, string? ErrorCode);
