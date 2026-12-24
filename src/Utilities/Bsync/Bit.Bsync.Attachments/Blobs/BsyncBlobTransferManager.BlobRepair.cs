using System.Text.Json;

namespace Bit.Bsync;

public sealed partial class BsyncBlobTransferManager
{
    private static readonly System.Diagnostics.Metrics.Counter<long> RepairOutcomes = BsyncDiagnostics.Meter.CreateCounter<long>(
        "bsync.blob.repairs", "{repair}", "Durable repair state transitions, without content or account identifiers.");
    private static readonly System.Diagnostics.Metrics.Counter<long> RepairedBytes = BsyncDiagnostics.Meter.CreateCounter<long>(
        "bsync.blob.repaired_bytes", "By", "Verified replacement bytes acknowledged by repair journals.");
    private static readonly System.Diagnostics.Metrics.Histogram<double> RepairDuration = BsyncDiagnostics.Meter.CreateHistogram<double>(
        "bsync.blob.repair_attempt_duration", "s", "Time spent in replacement attempts, including failed or canceled attempts; excludes downtime between retries.");
    private string RepairKey(string hash) => "repair/v1/" + Key(hash, BsyncBlobTransferDirection.Download)["transfers/".Length..];
    private static string EncodeRepair(BsyncBlobRepairJob job) => JsonSerializer.Serialize(job, BsyncRepairJson.Default.BsyncBlobRepairJob);
    private static BsyncBlobRepairJob DecodeRepair(BsyncOrchestrationRecord record)
    {
        var job = JsonSerializer.Deserialize(record.Payload, BsyncRepairJson.Default.BsyncBlobRepairJob)!;
        if (job.SchemaVersion != 1) throw new BsyncLocalStoreUnavailableException("outdated", "Unsupported repair journal; bytes retained.");
        return job;
    }
    private BsyncBlobRepairJob NewRepair(BsyncBlobTransferJob job) => new(1, job.Sha256, job.Size, _transport.Endpoint.AbsoluteUri,
        Guid.NewGuid().ToString("N"), BsyncBlobRepairState.Needed, job.Attempts, null, null);

    /// <summary>Reads the durable repair outcome for this authority/content identity, independently of transfer completion.</summary>
    public async Task<BsyncBlobRepairJob?> GetRepairAsync(string sha256, CancellationToken cancellationToken = default) =>
        await _store.ReadAsync(RepairKey(sha256), cancellationToken).ConfigureAwait(false) is { } record ? DecodeRepair(record) : null;

    // Revalidate under the same physical lock used by import, rotation and transfer. Only Complete can be reopened:
    // paused/canceled/failed jobs must never be implicitly resumed by repeated preparation.
    internal async Task RevalidateDownloadAsync(string hash, long size, CancellationToken ct)
    {
        if (_cache is not BsyncManagedBlobCache managed) return;
        await using var held = await managed.AcquireTransferAsync(hash, ct).ConfigureAwait(false);
        var key = Key(hash, BsyncBlobTransferDirection.Download);
        var record = await _store.ReadAsync(key, ct).ConfigureAwait(false);
        if (record is null || Decode(record) is not { State: BsyncBlobTransferState.Complete } job) return;
        var result = await BsyncBlobVerification.VerifyAsync(_cache, hash, size, ct).ConfigureAwait(false);
        if (result == BsyncBlobVerificationResult.Verified) return;
        var repairKey = RepairKey(hash);
        var previous = await _store.ReadAsync(repairKey, ct).ConfigureAwait(false);
        if (previous is not null) _ = DecodeRepair(previous);
        var repair = NewRepair(job);
        var repairable = result == BsyncBlobVerificationResult.Missing || result == BsyncBlobVerificationResult.InvalidContent && managed.SupportsVerifiedReplacement;
        var code = VerificationCode(result);
        repair = repair with { State = repairable ? BsyncBlobRepairState.Needed : Deferred(result) ? BsyncBlobRepairState.Deferred : BsyncBlobRepairState.RecoveryRequired, ErrorCode = code };
        if (await _store.TryWriteAsync([
            new(key, record.Revision, Encode(job with { State = repairable ? BsyncBlobTransferState.Queued : BsyncBlobTransferState.Failed, ErrorCode = code, NextAttemptUtc = null })),
            new(repairKey, previous?.Revision, EncodeRepair(repair))], cancellationToken: ct).ConfigureAwait(false))
        {
            RecordRepairTransition(repair, previous is null ? null : DecodeRepair(previous));
            Notify();
        }
    }

    private async Task SaveRepairAsync(BsyncBlobRepairJob job, BsyncOrchestrationFence fence, CancellationToken ct)
    {
        var key = RepairKey(job.Sha256);
        var previous = await _store.ReadAsync(key, ct).ConfigureAwait(false);
        if (previous is not null) _ = DecodeRepair(previous);
        if (!await _store.TryWriteAsync([new(key, previous?.Revision, EncodeRepair(job))], fence, ct).ConfigureAwait(false))
            throw new OperationCanceledException("Repair execution ownership was lost.");
        RecordRepairTransition(job, previous is null ? null : DecodeRepair(previous));
    }

    private static void RecordRepairTransition(BsyncBlobRepairJob job, BsyncBlobRepairJob? previous)
    {
        if (previous is null || previous.Generation != job.Generation || previous.State != job.State || previous.Attempts != job.Attempts || previous.ErrorCode != job.ErrorCode)
        {
            RepairOutcomes.Add(1, new KeyValuePair<string, object?>("bsync.state", job.State.ToString()), new KeyValuePair<string, object?>("bsync.error", RepairMetricCode(job.ErrorCode)));
            if (job.State == BsyncBlobRepairState.Completed && (previous?.State != BsyncBlobRepairState.Completed || previous.Generation != job.Generation)) RepairedBytes.Add(job.Size);
        }
    }

    // Durable journals may be host supplied. Keep metric cardinality and content independent of their strings.
    private static string RepairMetricCode(string? code) => code switch
    {
        null => "none",
        "missing-content" or "invalid-content" or "key-locked" or "key-unavailable" or "authentication-failed" or
        "unsupported-format" or "io-failure" or "capacity-required" or "authorization-required" or
        "hash-or-length-mismatch" or "interrupted" or "invalid-transfer-data" or "missing-local-content" or
        "credentials-required" or "not-found" or "too-large" or "unavailable" => code,
        _ => "other",
    };

    private async Task DownloadManagedAsync(BsyncBlobTransferJob job, BsyncOrchestrationFence fence, CancellationToken ct)
    {
        if (_cache is not BsyncManagedBlobCache managed)
        {
            await DownloadAsync(job, ct).ConfigureAwait(false);
            return;
        }
        var result = await BsyncBlobVerification.VerifyAsync(_cache, job.Sha256, job.Size, ct).ConfigureAwait(false);
        if (result == BsyncBlobVerificationResult.Verified) return;
        var repair = await GetRepairAsync(job.Sha256, ct).ConfigureAwait(false);
        if (result != BsyncBlobVerificationResult.Missing && (result != BsyncBlobVerificationResult.InvalidContent || !managed.SupportsVerifiedReplacement))
        {
            repair = (repair ?? NewRepair(job)) with
            {
                State = Deferred(result) ? BsyncBlobRepairState.Deferred : BsyncBlobRepairState.RecoveryRequired,
                Attempts = job.Attempts,
                ErrorCode = VerificationCode(result)
            };
            await SaveRepairAsync(repair, fence, ct).ConfigureAwait(false);
            throw new BlobVerificationException(repair.ErrorCode!);
        }
        if (result == BsyncBlobVerificationResult.InvalidContent || repair is not null)
        {
            repair = (repair is null || repair.State == BsyncBlobRepairState.Completed ? NewRepair(job) : repair)
                with
            { State = BsyncBlobRepairState.Downloading, Attempts = job.Attempts, ErrorCode = null, NextAttemptUtc = null };
            await SaveRepairAsync(repair, fence, ct).ConfigureAwait(false);
        }
        var started = _options.TimeProvider.GetTimestamp();
        try
        {
            if (result == BsyncBlobVerificationResult.InvalidContent)
            {
                Func<CancellationToken, Task> beforePromotion = async token =>
                {
                    if (_options.AuthorizePromotionAsync is { } authorize && !await authorize(job.Sha256, job.Size, token).ConfigureAwait(false))
                        throw new BlobVerificationException("authorization-required");
                    await SaveRepairAsync(repair! with { State = BsyncBlobRepairState.Promoting }, fence, token).ConfigureAwait(false);
                };
                if (_http is not null) await _http.DownloadReplacementAsync(managed, job.Sha256, job.Size, beforePromotion, ct).ConfigureAwait(false);
                else
                {
                    if (!managed.SupportsVerifiedReplacement) throw new NotSupportedException("This provider has not opted into verified replacement.");
                    await BsyncBlobDownloader.DownloadAsync(_transport, managed, job.Sha256, job.Size, true, beforePromotion, ct).ConfigureAwait(false);
                }
            }
            else await DownloadAsync(job, ct).ConfigureAwait(false);
        }
        finally { if (repair is not null) RepairDuration.Record(_options.TimeProvider.GetElapsedTime(started).TotalSeconds); }
    }

    private Task<long> DownloadAsync(BsyncBlobTransferJob job, CancellationToken ct) => _http is not null
        ? _http.DownloadAsync(_cache, job.Sha256, job.Size, ct)
        : BsyncBlobDownloader.DownloadAsync(_transport, _cache, job.Sha256, job.Size, false, null, ct);

    private async Task ReconcileRepairAsync(BsyncBlobTransferJob job, BsyncOrchestrationFence fence)
    {
        if (job.Direction != BsyncBlobTransferDirection.Download) return;
        var repair = await GetRepairAsync(job.Sha256).ConfigureAwait(false);
        if (repair is null) return;
        var state = job.State == BsyncBlobTransferState.Complete ? BsyncBlobRepairState.Completed
            : job.State != BsyncBlobTransferState.Failed || job.ErrorCode is "capacity-required" or "key-locked" or "key-unavailable" or "io-failure" or "authorization-required"
                ? BsyncBlobRepairState.Deferred : BsyncBlobRepairState.RecoveryRequired;
        await SaveRepairAsync(repair with { State = state, Attempts = job.Attempts, NextAttemptUtc = job.NextAttemptUtc, ErrorCode = job.ErrorCode }, fence, CancellationToken.None).ConfigureAwait(false);
    }

    private static bool Deferred(BsyncBlobVerificationResult result) => result is BsyncBlobVerificationResult.KeyLocked or BsyncBlobVerificationResult.KeyUnavailable or BsyncBlobVerificationResult.IoFailure;
    private static string VerificationCode(BsyncBlobVerificationResult result) => result switch
    {
        BsyncBlobVerificationResult.Missing => "missing-content",
        BsyncBlobVerificationResult.InvalidContent => "invalid-content",
        BsyncBlobVerificationResult.KeyLocked => "key-locked",
        BsyncBlobVerificationResult.KeyUnavailable => "key-unavailable",
        BsyncBlobVerificationResult.AuthenticationFailed => "authentication-failed",
        BsyncBlobVerificationResult.UnsupportedFormat => "unsupported-format",
        _ => "io-failure",
    };
    private sealed class BlobVerificationException(string code) : Exception("Content verification requires recovery.")
    { public string Code { get; } = code; }
}
