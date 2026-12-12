
namespace Bit.Bsync;

/// <summary>Authenticated immutable session layout and reconciled service receipts, schema 1.</summary>
public sealed record BsyncMultipartUploadSession(int SchemaVersion, string SessionId, string Sha256, long Size,
    int PartSize, BsyncMultipartPartReceipt[] Parts, bool VerifiedComplete);
