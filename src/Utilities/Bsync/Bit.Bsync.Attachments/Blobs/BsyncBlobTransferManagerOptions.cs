
namespace Bit.Bsync;

/// <summary>Bounds for a managed transfer drain.</summary>
public sealed class BsyncBlobTransferManagerOptions
{
    /// <summary>
    /// Optional host authorization recheck after replacement bytes arrive and before provider verification/publication.
    /// False retains staging and reports authorization-required. Runs outside metadata transactions while this content
    /// is owned. Never acquire a package pointer lock here; read the host's authorization state directly.
    /// </summary>
    public Func<string, long, CancellationToken, ValueTask<bool>>? AuthorizePromotionAsync { get; init; }
    /// <summary>Maximum simultaneous jobs, 1..16. Default 2 leaves room for small urgent work.</summary>
    public int Concurrency { get; init; } = 2;
    /// <summary>Maximum attempt duration before rotating to another job. Partial progress is retained.</summary>
    public TimeSpan AttemptBudget { get; init; } = TimeSpan.FromSeconds(30);
    /// <summary>Maximum jobs read during one drain; pagination exposes the remainder to a later drain.</summary>
    public int ScanLimit { get; init; } = 1000;
    /// <summary>Retry base delay.</summary>
    public TimeSpan RetryDelay { get; init; } = TimeSpan.FromSeconds(2);
    /// <summary>Time source for deterministic scheduling tests.</summary>
    public TimeProvider TimeProvider { get; init; } = TimeProvider.System;
    /// <summary>
    /// How long complete or canceled jobs are kept before a drain removes them with <see cref="BsyncBlobTransferManager.ReleaseTerminalAsync"/>
    /// (B4); at most 32 per drain. Removing a job releases its pin, never the content. Default seven days;
    /// <see cref="Timeout.InfiniteTimeSpan"/> keeps them until released explicitly.
    /// </summary>
    public TimeSpan TerminalJobRetention { get; init; } = TimeSpan.FromDays(7);
    /// <summary>
    /// How long a completed upload counts as confirmed by the server for <see cref="BsyncBlobTransferManager.EnsureUploadsAsync"/>
    /// (B8). Within it, ReadyToPush trusts the earlier confirmation instead of asking the server again; afterwards it
    /// re-confirms, since the server may have collected an upload no document referenced. Keep it well below the server's
    /// collection grace period. Default ten minutes; <see cref="TimeSpan.Zero"/> confirms on every call.
    /// </summary>
    public TimeSpan UploadConfirmationValidity { get; init; } = TimeSpan.FromMinutes(10);
}
