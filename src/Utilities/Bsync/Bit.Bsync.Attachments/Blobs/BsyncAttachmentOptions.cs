
namespace Bit.Bsync;

/// <summary>Limits and budgets of <see cref="BsyncAttachments"/> (D7).</summary>
public sealed class BsyncAttachmentOptions
{
    /// <summary>Cache size above which unpinned content is evicted, least recently used first. Default 128 MiB.</summary>
    public long SoftBudgetBytes { get; init; } = 128L * 1024 * 1024;

    /// <summary>Cache size that is never exceeded; an import or download beyond it fails. Default 256 MiB.</summary>
    public long HardBudgetBytes { get; init; } = 256L * 1024 * 1024;

    /// <summary>The largest file imported from a stream that cannot seek (it is staged in memory). Default 50 MiB.</summary>
    public long MaxUnseekableImportBytes { get; init; } = 50L * 1024 * 1024;

    /// <summary>How long <see cref="BsyncAttachments.EnsureUploadedAsync"/> works before the document waits for the next sync. Default 20 seconds.</summary>
    public TimeSpan UploadBudget { get; init; } = TimeSpan.FromSeconds(20);

    /// <summary>How long <see cref="BsyncAttachments.EnsureLocalAsync"/> works before it gives up (the download resumes later). Default two minutes.</summary>
    public TimeSpan DownloadBudget { get; init; } = TimeSpan.FromMinutes(2);

    /// <summary>Transfer options (chunk sizes, download tickets).</summary>
    public BsyncHttpBlobTransferOptions? Transfer { get; init; }

    /// <summary>Durable job options (attempt budgets, retry delays, retention).</summary>
    public BsyncBlobTransferManagerOptions? Jobs { get; init; }
}
