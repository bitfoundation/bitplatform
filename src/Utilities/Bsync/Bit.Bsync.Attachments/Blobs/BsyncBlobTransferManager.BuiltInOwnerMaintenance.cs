
namespace Bit.Bsync;

public sealed partial class BsyncBlobTransferManager
{
    /// <summary>
    /// Restores pins for durable jobs after interruption or a missing pin, without downloading or resuming terminal jobs.
    /// Requires this manager's account under exclusive maintenance ownership. At most 16 job records per page; each job's
    /// full expected size is charged once, even if bytes are missing. Finished downloads that do not keep content offline are
    /// not pinned again (B4); other terminal pins remain until ReleaseTerminalAsync or pruning.
    /// </summary>
    public async Task<BsyncMaintenancePageResult> ReconcilePinsAsync(BsyncAccountWorkScope scope, BsyncMaintenancePageRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(scope); scope.RequireMaintenance(); BsyncMaintenanceOwnerSupport.Validate(request);
        if (_cache is not BsyncManagedBlobCache managed) throw new NotSupportedException("Transfer pin reconciliation requires managed content.");
        if (request.Continuation is not null && !request.Continuation.StartsWith(_prefix, StringComparison.Ordinal)) throw new ArgumentException("Foreign transfer cursor.", nameof(request));
        var after = request.Continuation; var examined = 0; long bytes = 0;
        while (examined < Math.Min(request.MaximumItems, 16))
        {
            cancellationToken.ThrowIfCancellationRequested(); scope.RequireMaintenance();
            var page = await _store.ReadPageAsync(_prefix, after, 1, cancellationToken).ConfigureAwait(false);
            if (page.Count == 0) return new(examined, bytes, null);
            var record = page[0]; var job = Decode(record);
            if (job.Size < 0 || !Enum.IsDefined(job.State) || record.Key != Key(job.Sha256, job.Direction)) throw new InvalidDataException("Transfer inventory identity mismatch.");
            if (job.Size > request.MaximumBytes - bytes) return new(examined, bytes, after, true);
            // A finished download released its pin on purpose (B4), unless it keeps the content offline.
            var released = job is { Direction: BsyncBlobTransferDirection.Download, State: BsyncBlobTransferState.Complete, KeepOffline: false };
            if (!request.DryRun && !released) await managed.PinAsync(job.Sha256, record.Key, cancellationToken).ConfigureAwait(false);
            bytes += job.Size; examined++; after = record.Key;
        }
        return new(examined, bytes, after);
    }
}
