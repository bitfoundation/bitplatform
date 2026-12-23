
namespace Bit.Bsync;

/// <summary>A transient transfer observation. Partial bytes are durable/acknowledged but not verified complete content.</summary>
/// <param name="Sha256">Application content identity; never emitted as a metric tag.</param>
/// <param name="Direction">Transfer direction.</param>
/// <param name="AvailableBytes">Current cache/server offset, including bytes from prior attempts; it may regress after repair.</param>
/// <param name="TotalBytes">Expected content length.</param>
/// <param name="Verified">True only after local hash verification or the authority's completed-upload acknowledgement.</param>
public sealed record BsyncBlobTransferProgress(string Sha256, BsyncBlobTransferDirection Direction, long AvailableBytes, long TotalBytes, bool Verified);
