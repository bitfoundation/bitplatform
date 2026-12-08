using System.Text.Json;

namespace Bit.Bsync;

public sealed partial class BsyncManagedBlobCache
{
    /// <summary>
    /// Reconciles at most 16 cache records (at most 1000 owners each). Requires the exact cache account's exclusive
    /// scope and shared physical lock namespace. Bytes charge each record's conservative reservation once, including
    /// protected bytes; no blob content is read. An oversized next record is left untouched and requests a larger budget.
    /// Package/transfer pins consult durable records; missing records release only under exclusive account ownership.
    /// Unresolved repair journals and unknown/custom owners remain protected. Reader/snapshot/rotation lifetimes require
    /// a successful physical probe, never elapsed time. Reconcile durable package/transfer pins before this scan.
    /// </summary>
    public async Task<BsyncBlobBuiltInMaintenanceResult> ReconcileBuiltInOwnersAsync(BsyncAccountWorkScope scope, BsyncMaintenancePageRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(scope); scope.RequireMaintenance(); BsyncMaintenanceOwnerSupport.Validate(request);
        var after = request.Continuation;
        if (after is not null) _ = Key(after);
        int examined = 0, released = 0, retained = 0, unknown = 0, conflicts = 0; long bytes = 0;
        BsyncBlobBuiltInMaintenanceResult Result(string? next, bool larger = false) => new(new(examined, bytes, next, larger), released, retained, unknown, conflicts);
        while (examined < Math.Min(request.MaximumItems, 16))
        {
            cancellationToken.ThrowIfCancellationRequested(); scope.RequireMaintenance();
            var records = await _store.ReadPageAsync(Prefix, after is null ? null : Key(after), 1, cancellationToken).ConfigureAwait(false);
            if (records.Count == 0) return Result(null);
            var record = records[0]; var hash = record.Key[Prefix.Length..]; _ = Key(hash);
            var entry = Decode(record);
            if (entry.Bytes < 0 || entry.Owners is null || entry.Owners.Length > 1000 || entry.Owners.Any(o => string.IsNullOrEmpty(o) || o.Length > 256))
                throw new InvalidDataException("Invalid cache owner inventory; preserved.");
            if (entry.Bytes > request.MaximumBytes - bytes) return Result(after, true);
            var owners = new List<string>(); var removable = 0; var uncertain = 0;
            foreach (var owner in entry.Owners)
            {
                var resolution = await ResolveBuiltInOwner(hash, owner, cancellationToken).ConfigureAwait(false);
                if (resolution == BsyncBlobOwnerResolution.Released) removable++;
                else { owners.Add(owner); if (resolution == BsyncBlobOwnerResolution.Unknown) uncertain++; }
            }
            cancellationToken.ThrowIfCancellationRequested(); scope.RequireMaintenance();
            var applied = request.DryRun || removable == 0;
            if (!request.DryRun && removable > 0)
            {
                await using var held = await _locks.AcquireAsync("metadata", cancellationToken).ConfigureAwait(false);
                applied = await _store.TryWriteAsync([new(record.Key, record.Revision, JsonSerializer.Serialize(entry with { Owners = owners.ToArray() }, BsyncCacheJson.Default.BsyncBlobCacheEntry))], cancellationToken: cancellationToken).ConfigureAwait(false);
            }
            if (applied) { released += removable; retained += owners.Count; }
            else { conflicts++; retained += entry.Owners.Length; }
            unknown += uncertain; examined++; bytes += entry.Bytes; after = hash;
        }
        return Result(after);
    }

    private async Task<BsyncBlobOwnerResolution> ResolveBuiltInOwner(string hash, string owner, CancellationToken ct)
    {
        if (owner.StartsWith("reader-v2/", StringComparison.Ordinal) || owner.StartsWith("snapshot-v2/", StringComparison.Ordinal))
        {
            var id = owner[(owner.IndexOf('/') + 1)..];
            if (!BsyncMaintenanceOwnerSupport.Hash(id)) return BsyncBlobOwnerResolution.Unknown;
            await using var abandoned = await _locks.TryAcquireAsync("lifetime-" + id, ct).ConfigureAwait(false);
            return abandoned is null ? BsyncBlobOwnerResolution.Live : BsyncBlobOwnerResolution.Released;
        }
        try
        {
            var parts = owner.Split('/');
            if (parts is ["package", var package, var revision] && BsyncMaintenanceOwnerSupport.Hash(package) && BsyncMaintenanceOwnerSupport.Hash(revision))
            {
                var record = await _store.ReadAsync("packages/" + package + "/" + revision, ct).ConfigureAwait(false);
                if (record is null)
                {
                    foreach (var pointer in new[] { "active", "latest" })
                    {
                        var current = await _store.ReadAsync("packages/" + package + "/" + pointer, ct).ConfigureAwait(false);
                        if (current is not null && (string.IsNullOrWhiteSpace(current.Payload) || current.Payload.Length > 256 || BsyncMaintenanceOwnerSupport.Digest(current.Payload) == revision))
                            return BsyncBlobOwnerResolution.Unknown;
                    }
                    return BsyncBlobOwnerResolution.Released;
                }
                // Package manifests belong to Bit.Bsync.Offline, which registers their reader when it loads (D1). Without it
                // no package of this process can be checked, so the owner is kept (unknown).
                if (BsyncPackageOwnerManifests.Read?.Invoke(record.Payload) is not { } manifest) return BsyncBlobOwnerResolution.Unknown;
                if (BsyncMaintenanceOwnerSupport.Digest(manifest.PackageId) != package || BsyncMaintenanceOwnerSupport.Digest(manifest.Revision) != revision)
                    return BsyncBlobOwnerResolution.Unknown;
                return manifest.Hashes.Contains(hash) ? BsyncBlobOwnerResolution.Live : BsyncBlobOwnerResolution.Unknown;
            }
            if (parts is ["transfers", var authority, var direction, var content] && BsyncMaintenanceOwnerSupport.Hash(authority) && content == hash && direction is "up" or "down")
            {
                var record = await _store.ReadAsync(owner, ct).ConfigureAwait(false);
                if (record is not null)
                {
                    var job = JsonSerializer.Deserialize(record.Payload, BsyncTransferJson.Default.BsyncBlobTransferJob);
                    return job is not null && job.SchemaVersion == 1 && job.Sha256 == hash && job.Size >= 0 && Enum.IsDefined(job.State)
                        && job.Direction == (direction == "up" ? BsyncBlobTransferDirection.Upload : BsyncBlobTransferDirection.Download)
                        ? BsyncBlobOwnerResolution.Live : BsyncBlobOwnerResolution.Unknown;
                }
                var cleanup = await _store.ReadAsync("transfer-cleanup/v1/" + owner, ct).ConfigureAwait(false);
                if (cleanup is not null && cleanup.Payload != "1") return BsyncBlobOwnerResolution.Unknown;
                var repairRecord = await _store.ReadAsync("repair/v1/" + owner["transfers/".Length..], ct).ConfigureAwait(false);
                if (repairRecord is null) return BsyncBlobOwnerResolution.Released;
                var repair = JsonSerializer.Deserialize(repairRecord.Payload, BsyncRepairJson.Default.BsyncBlobRepairJob);
                return repair is { SchemaVersion: 1, State: BsyncBlobRepairState.Completed } && repair.Sha256 == hash
                    ? BsyncBlobOwnerResolution.Released : BsyncBlobOwnerResolution.Unknown;
            }
        }
        catch (Exception error) when (error is JsonException or ArgumentException or BsyncLocalStoreUnavailableException or OverflowException) { return BsyncBlobOwnerResolution.Unknown; }
        return BsyncBlobOwnerResolution.Unknown;
    }
}
