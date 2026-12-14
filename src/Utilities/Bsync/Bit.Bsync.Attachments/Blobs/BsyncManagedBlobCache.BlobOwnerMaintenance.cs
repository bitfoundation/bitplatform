using System.Text.Json;

namespace Bit.Bsync;

public sealed partial class BsyncManagedBlobCache
{
    private static readonly System.Diagnostics.Metrics.Histogram<long> ProtectedPageBytes = BsyncDiagnostics.Meter.CreateHistogram<long>(
        "bsync.cache.protected_page_bytes", "By", "Accounted protected bytes in one bounded owner maintenance page; repeated samples must not be summed as cache size.");
    /// <summary>
    /// Reconciles app/ pins in at most 100 records under one cooperative budget. Other/legacy/built-in owner kinds are
    /// preserved for their own lifecycle protocols. The caller must hold account lifetime ownership. Callbacks run
    /// outside metadata locks; a changed record is conservatively revisited on a later scan. Dry run mutates nothing.
    /// A timeout throws cancellation; previously committed removals are idempotent and the page can be replayed.
    /// </summary>
    public Task<BsyncBlobOwnerMaintenanceResult> MaintainOwnersAsync(IBsyncBlobOwnerResolver resolver, TimeSpan budget,
        string? afterHash = null, int recordLimit = 16, bool dryRun = false, CancellationToken cancellationToken = default) =>
        MaintainOwnersAsync(resolver, "app/", budget, afterHash, recordLimit, dryRun, cancellationToken);

    /// <summary>
    /// As the public overload, for the pins whose owner starts with <paramref name="ownerPrefix"/>: <c>app/</c>, or the
    /// <c>attachment/</c> pins <see cref="BsyncAttachments.MaintainPinsAsync"/> resolves.
    /// </summary>
    internal async Task<BsyncBlobOwnerMaintenanceResult> MaintainOwnersAsync(IBsyncBlobOwnerResolver resolver, string ownerPrefix, TimeSpan budget,
        string? afterHash, int recordLimit, bool dryRun, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(resolver);
        if (ownerPrefix is not ("app/" or BsyncAttachments.OwnerPrefix))
        {
            throw new ArgumentOutOfRangeException(nameof(ownerPrefix), ownerPrefix, "Only app/ and attachment/ pins are resolved by the host; the others follow their own protocols.");
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(recordLimit, 1); ArgumentOutOfRangeException.ThrowIfGreaterThan(recordLimit, 100);
        using var deadline = new BsyncCooperativeDeadline(budget, _time, cancellationToken, "cache_owner_maintenance");
        var token = deadline.Token;
        var records = await _store.ReadPageAsync(Prefix, afterHash is null ? null : Key(afterHash), recordLimit, token).ConfigureAwait(false);
        var examined = 0; var released = 0; var unknown = 0; var unavailable = 0; long protectedBytes = 0;
        foreach (var record in records)
        {
            var hash = record.Key[Prefix.Length..]; var entry = Decode(record);
            var owners = new List<string>(); var retired = 0;
            foreach (var owner in entry.Owners)
            {
                if (!owner.StartsWith(ownerPrefix, StringComparison.Ordinal)) { owners.Add(owner); continue; }
                _ = deadline.Remaining;
                var resolution = await resolver.ResolveAsync(hash, owner, token).ConfigureAwait(false);
                _ = deadline.Remaining; examined++;
                if (!Enum.IsDefined(resolution)) throw new InvalidDataException("Unknown owner resolution.");
                if (resolution == BsyncBlobOwnerResolution.Released) { retired++; continue; }
                owners.Add(owner);
                if (resolution == BsyncBlobOwnerResolution.Unknown) unknown++;
                if (resolution == BsyncBlobOwnerResolution.Unavailable) unavailable++;
            }
            var applied = dryRun;
            if (!dryRun && retired > 0)
            {
                await using var metadata = await _locks.AcquireAsync("metadata", token).ConfigureAwait(false);
                applied = await _store.TryWriteAsync([new(record.Key, record.Revision,
                    JsonSerializer.Serialize(entry with { Owners = owners.ToArray() }, BsyncCacheJson.Default.BsyncBlobCacheEntry))], cancellationToken: token).ConfigureAwait(false);
            }
            if (applied) released += retired;
            if ((applied ? owners.Count : entry.Owners.Length) > 0) protectedBytes = checked(protectedBytes + entry.Bytes);
        }
        _ = deadline.Remaining;
        ProtectedPageBytes.Record(protectedBytes, new KeyValuePair<string, object?>("bsync.dry_run", dryRun));
        return new(examined, released, unknown, unavailable, protectedBytes, records.Count == recordLimit ? records[^1].Key[Prefix.Length..] : null);
    }
}
