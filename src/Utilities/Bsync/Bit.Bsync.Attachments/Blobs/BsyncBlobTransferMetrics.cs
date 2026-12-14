namespace Bit.Bsync;

/// <summary>The attachment transfer instruments of the <c>Bsync</c> meter, shared by every transport.</summary>
internal static class BsyncBlobTransferMetrics
{
    public static readonly KeyValuePair<string, object?> Up = new("bsync.direction", "upload");
    public static readonly KeyValuePair<string, object?> Down = new("bsync.direction", "download");

    public static readonly System.Diagnostics.Metrics.Counter<long> Bytes = BsyncDiagnostics.Meter.CreateCounter<long>(
        "bsync.blob.bytes", "By", "Attachment bytes transferred, by direction (upload, download).");

    public static readonly System.Diagnostics.Metrics.Counter<long> VerifiedBytes = BsyncDiagnostics.Meter.CreateCounter<long>(
        "bsync.blob.verified_bytes", "By", "Bytes locally hash-verified or acknowledged complete by the upload authority; repeat verification is counted again.");

    public static readonly System.Diagnostics.Metrics.Counter<long> Transfers = BsyncDiagnostics.Meter.CreateCounter<long>(
        "bsync.blob.transfers", "{transfer}", "Attachment transfers, by direction and result (complete, failed, corrupt).");
}
