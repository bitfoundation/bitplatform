using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Bit.Bsync;

/// <summary>
/// Account-scoped staged packages over durable metadata and managed content. Authorization is supplied by the host and
/// evaluated before staging/opening/activation; an offline policy may permit previously granted local access. No network
/// is required to inspect or open prepared content. Retired revision pins are released only by explicit removal.
/// </summary>
public sealed partial class BsyncOfflinePackageManager
{
    private readonly IBsyncOrchestrationStore _store;
    private readonly BsyncManagedBlobCache _cache;
    private readonly BsyncBlobTransferManager _transfers;
    private readonly Func<BsyncOfflinePackageManifest, CancellationToken, Task<bool>> _authorize;
    private readonly IBsyncBlobCacheLock _locks;
    private readonly TimeProvider _time;
    /// <summary>Creates a manager bound to one account and endpoint, sharing the cache's cross-process lock namespace.</summary>
    public BsyncOfflinePackageManager(IBsyncOrchestrationStore store, BsyncManagedBlobCache cache, BsyncBlobTransferManager transfers, IBsyncBlobCacheLock locks,
        Func<BsyncOfflinePackageManifest, CancellationToken, Task<bool>> authorize, TimeProvider? timeProvider = null)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store)); _cache = cache ?? throw new ArgumentNullException(nameof(cache));
        _transfers = transfers ?? throw new ArgumentNullException(nameof(transfers)); _locks = locks ?? throw new ArgumentNullException(nameof(locks));
        _authorize = authorize ?? throw new ArgumentNullException(nameof(authorize)); _time = timeProvider ?? TimeProvider.System;
    }
    private static string Hash(string value) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    private static string Prefix(string package) => "packages/" + Hash(package) + "/";
    private static string RevisionKey(string package, string revision) => Prefix(package) + Hash(revision);
    private static string Owner(BsyncOfflinePackageManifest manifest) => "package/" + Hash(manifest.PackageId) + "/" + Hash(manifest.Revision);
    private static string Encode(BsyncOfflinePackageManifest manifest) => JsonSerializer.Serialize(manifest, BsyncPackageJson.Default.BsyncOfflinePackageManifest);
    private static BsyncOfflinePackageManifest Decode(BsyncOrchestrationRecord record)
    {
        var manifest = JsonSerializer.Deserialize(record.Payload, BsyncPackageJson.Default.BsyncOfflinePackageManifest)!;
        Validate(manifest);
        return manifest;
    }
    /// <summary>Validates bounded manifests, exact identities, dependencies and cycles before any durable mutation.</summary>
    public static void Validate(BsyncOfflinePackageManifest manifest)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        if (manifest.SchemaVersion != 1) throw new BsyncLocalStoreUnavailableException("outdated", "Unsupported package manifest; previous content retained.");
        if (string.IsNullOrWhiteSpace(manifest.PackageId) || manifest.PackageId.Length > 256 || string.IsNullOrWhiteSpace(manifest.Revision) || manifest.Revision.Length > 256)
            throw new ArgumentException("Package and revision identities must contain 1..256 characters.", nameof(manifest));
        if (manifest.Items is null || manifest.Items.Length > 256) throw new ArgumentException("A manifest has at most 256 items.", nameof(manifest));
        var items = new Dictionary<string, BsyncOfflinePackageItem>(StringComparer.Ordinal);
        foreach (var item in manifest.Items)
        {
            if (item is null || string.IsNullOrWhiteSpace(item.Id) || item.Id.Length > 256 || item.Size < 0 || item.Dependencies is null || item.Dependencies.Length > 256
                || !items.TryAdd(item.Id, item)) throw new ArgumentException("Invalid or duplicate package item.", nameof(manifest));
            BsyncFileBlobCacheLock.ValidateName(item.Sha256);
            if (item.Sha256 == "metadata") throw new ArgumentException("Expected item content hash.", nameof(manifest));
        }
        foreach (var group in manifest.Items.GroupBy(i => i.Sha256))
            if (group.Select(i => i.Size).Distinct().Count() != 1) throw new ArgumentException("Identical hashes must have identical lengths.", nameof(manifest));
        var visited = new HashSet<string>(StringComparer.Ordinal); var visiting = new HashSet<string>(StringComparer.Ordinal);
        void Visit(string id)
        {
            if (visited.Contains(id)) return;
            if (!items.TryGetValue(id, out var item)) throw new ArgumentException("Missing package dependency.", nameof(manifest));
            if (!visiting.Add(id)) throw new ArgumentException("Package dependency cycle.", nameof(manifest));
            foreach (var dependency in item.Dependencies) Visit(dependency);
            visiting.Remove(id); visited.Add(id);
        }
        foreach (var id in items.Keys) Visit(id);
        if (Encode(manifest).Length > 524288) throw new ArgumentException("Manifest exceeds persistence bounds.", nameof(manifest));
        _ = checked(manifest.Items.Sum(i => i.Size));
    }
    private async Task Authorize(BsyncOfflinePackageManifest manifest, CancellationToken ct)
    { if (!await _authorize(manifest, ct).ConfigureAwait(false)) throw new UnauthorizedAccessException("Local package access is not permitted by the host policy."); }
    private static HashSet<string> Required(BsyncOfflinePackageManifest manifest)
    {
        var items = manifest.Items.ToDictionary(i => i.Id, StringComparer.Ordinal); var result = new HashSet<string>(StringComparer.Ordinal);
        void Add(string id) { if (result.Add(id)) foreach (var dependency in items[id].Dependencies) Add(dependency); }
        foreach (var item in manifest.Items.Where(i => i.Required)) Add(item.Id);
        return result;
    }
    /// <summary>Persists preparation before pins/jobs, resuming idempotently after interruption. Does not contact the server.</summary>
    public async Task StageAsync(BsyncOfflinePackageManifest manifest, CancellationToken cancellationToken = default)
    {
        Validate(manifest);
        // Copy caller-owned arrays before awaiting or retaining them.
        manifest = Decode(new("manifest", "copy", Encode(manifest)));
        await Authorize(manifest, cancellationToken).ConfigureAwait(false);
        await using var held = await _locks.AcquireAsync(Hash("package/" + manifest.PackageId), cancellationToken).ConfigureAwait(false);
        var key = RevisionKey(manifest.PackageId, manifest.Revision);
        var existing = await _store.ReadAsync(key, cancellationToken).ConfigureAwait(false);
        if (existing is not null && existing.Payload != Encode(manifest)) throw new InvalidOperationException("A package revision is immutable; publish a new revision identity.");
        var latestKey = Prefix(manifest.PackageId) + "latest";
        var latest = await _store.ReadAsync(latestKey, cancellationToken).ConfigureAwait(false);
        if (!await _store.TryWriteAsync([new(key, existing?.Revision, Encode(manifest)), new(latestKey, latest?.Revision, manifest.Revision)], cancellationToken: cancellationToken).ConfigureAwait(false))
            throw new InvalidOperationException("Package state changed outside its ownership boundary.");
        await Queue(manifest, cancellationToken).ConfigureAwait(false);
    }
    private async Task Queue(BsyncOfflinePackageManifest manifest, CancellationToken ct)
    {
        foreach (var group in manifest.Items.GroupBy(i => i.Sha256))
        {
            var item = group.First();
            await _cache.PinAsync(item.Sha256, Owner(manifest), ct).ConfigureAwait(false);
            var job = await _transfers.EnqueueAsync(item.Sha256, item.Size, BsyncBlobTransferDirection.Download, group.Any(i => i.Required) ? 1 : 0, ct).ConfigureAwait(false);
            if (job.State == BsyncBlobTransferState.Complete)
                await _transfers.RevalidateDownloadAsync(item.Sha256, item.Size, ct).ConfigureAwait(false);
        }
    }
    /// <summary>
    /// Repairs active and candidate content, then activates only a verified latest candidate. One cooperative budget covers
    /// authorization, queueing, ownership, transfers, verification and activation. Budget expiry throws cancellation;
    /// durable work remains resumable. Started atomic provider commits are joined and may finish after expiry.
    /// </summary>
    public async Task<BsyncOfflinePackageStatus> PrepareAsync(string packageId, TimeSpan budget, CancellationToken cancellationToken = default)
    {
        using var deadline = new BsyncCooperativeDeadline(budget, _time, cancellationToken, "package_prepare");
        cancellationToken = deadline.Token;
        BsyncOfflinePackageManifest manifest;
        await using (var held = await _locks.AcquireAsync(Hash("package/" + packageId), cancellationToken).ConfigureAwait(false))
        {
            var latest = await _store.ReadAsync(Prefix(packageId) + "latest", cancellationToken).ConfigureAwait(false) ?? throw new KeyNotFoundException("No staged package.");
            manifest = Decode(await _store.ReadAsync(RevisionKey(packageId, latest.Payload), cancellationToken).ConfigureAwait(false) ?? throw new InvalidDataException("Missing staged manifest."));
            await Authorize(manifest, cancellationToken).ConfigureAwait(false);
            // Preparation may discover damage or replace a generation and then be interrupted. Do not leave a cached
            // readiness result whose timestamp predates that work; a successful final status observation replaces it.
            var verification = await _store.ReadAsync(Prefix(packageId) + "verification", cancellationToken).ConfigureAwait(false);
            if (verification is not null && !await _store.TryWriteAsync([new(verification.Key, verification.Revision, null)], cancellationToken: cancellationToken).ConfigureAwait(false))
                throw new InvalidOperationException("Package verification changed outside its ownership boundary.");
            var active = await _store.ReadAsync(Prefix(packageId) + "active", cancellationToken).ConfigureAwait(false);
            if (active is not null && active.Payload != manifest.Revision)
            {
                var previous = Decode(await _store.ReadAsync(RevisionKey(packageId, active.Payload), cancellationToken).ConfigureAwait(false) ?? throw new InvalidDataException("Missing active manifest."));
                await Authorize(previous, cancellationToken).ConfigureAwait(false);
                _ = deadline.Remaining;
                await Queue(previous, cancellationToken).ConfigureAwait(false);
            }
            _ = deadline.Remaining;
            await Queue(manifest, cancellationToken).ConfigureAwait(false);
        }
        await _transfers.DrainAsync(deadline.Remaining, cancellationToken).ConfigureAwait(false);
        _ = deadline.Remaining;
        await TryActivateAsync(packageId, manifest.Revision, cancellationToken).ConfigureAwait(false);
        return await GetStatusAsync(packageId, cancellationToken).ConfigureAwait(false);
    }
    /// <summary>Atomically activates a fully verified candidate only while it remains the latest staged revision.</summary>
    public async Task<bool> TryActivateAsync(string packageId, string revision, CancellationToken cancellationToken = default)
    {
        await using var held = await _locks.AcquireAsync(Hash("package/" + packageId), cancellationToken).ConfigureAwait(false);
        var latestKey = Prefix(packageId) + "latest"; var activeKey = Prefix(packageId) + "active";
        var latest = await _store.ReadAsync(latestKey, cancellationToken).ConfigureAwait(false);
        if (latest?.Payload != revision) return false;
        var manifest = Decode(await _store.ReadAsync(RevisionKey(packageId, revision), cancellationToken).ConfigureAwait(false) ?? throw new InvalidDataException("Missing staged manifest."));
        await Authorize(manifest, cancellationToken).ConfigureAwait(false);
        foreach (var item in manifest.Items.DistinctBy(i => i.Sha256)) await _cache.PinAsync(item.Sha256, Owner(manifest), cancellationToken).ConfigureAwait(false);
        var missing = await Missing(manifest, cancellationToken).ConfigureAwait(false);
        if (missing.Required.Length > 0) return false;
        var active = await _store.ReadAsync(activeKey, cancellationToken).ConfigureAwait(false);
        return await _store.TryWriteAsync([new(activeKey, active?.Revision, revision), new(latestKey, latest.Revision, revision)], cancellationToken: cancellationToken).ConfigureAwait(false);
    }
    private async Task<(string[] Required, string[] Optional, long Bytes)> Missing(BsyncOfflinePackageManifest manifest, CancellationToken ct)
    {
        var required = Required(manifest); var missing = new List<string>(); var optional = new List<string>(); long bytes = 0;
        var counted = new HashSet<string>(StringComparer.Ordinal);
        var verified = new Dictionary<string, BsyncBlobVerificationResult>(StringComparer.Ordinal);
        foreach (var item in manifest.Items)
        {
            ct.ThrowIfCancellationRequested();
            if (!verified.TryGetValue(item.Sha256, out var result))
                verified.Add(item.Sha256, result = await BsyncBlobVerification.VerifyAsync(_cache, item.Sha256, item.Size, ct).ConfigureAwait(false));
            if (result == BsyncBlobVerificationResult.Verified) continue;
            if (required.Contains(item.Id)) { missing.Add(item.Id); if (counted.Add(item.Sha256)) bytes = checked(bytes + item.Size); }
            else optional.Add(item.Id);
        }
        return (missing.ToArray(), optional.ToArray(), bytes);
    }
    /// <summary>Verifies the latest bounded candidate and reports missing items and durable retry reasons without changing active readiness.</summary>
    public async Task<BsyncPackagePreparationStatus?> GetPreparationAsync(string packageId, CancellationToken cancellationToken = default)
    {
        await using var held = await _locks.AcquireAsync(Hash("package/" + packageId), cancellationToken).ConfigureAwait(false);
        var latest = await _store.ReadAsync(Prefix(packageId) + "latest", cancellationToken).ConfigureAwait(false);
        if (latest is null) return null;
        var manifest = Decode(await _store.ReadAsync(RevisionKey(packageId, latest.Payload), cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidDataException("Missing candidate manifest."));
        await Authorize(manifest, cancellationToken).ConfigureAwait(false);
        var missing = await Missing(manifest, cancellationToken).ConfigureAwait(false);
        var required = missing.Required.ToHashSet(StringComparer.Ordinal);
        var unavailable = required.Concat(missing.Optional).ToHashSet(StringComparer.Ordinal);
        var issues = new List<BsyncPackagePreparationIssue>();
        foreach (var item in manifest.Items.Where(item => unavailable.Contains(item.Id)))
        {
            var job = await _transfers.GetAsync(item.Sha256, BsyncBlobTransferDirection.Download, cancellationToken).ConfigureAwait(false);
            issues.Add(new(item.Id, required.Contains(item.Id), job?.State, job?.ErrorCode));
        }
        return new(packageId, manifest.Revision, required.Count == 0, missing.Bytes, issues.ToArray(), _time.GetUtcNow());
    }
    /// <summary>Verifies at most 256 active items. This performs content I/O; hosts may cache displayed results but must label their age.</summary>
    public async Task<BsyncOfflinePackageStatus> GetStatusAsync(string packageId, CancellationToken cancellationToken = default)
    {
        var active = await _store.ReadAsync(Prefix(packageId) + "active", cancellationToken).ConfigureAwait(false);
        var latest = await _store.ReadAsync(Prefix(packageId) + "latest", cancellationToken).ConfigureAwait(false);
        if (active is null)
        {
            if (latest is null) return await Remember(new(packageId, null, null, BsyncOfflinePackageReadiness.NoActiveRevision, [], [], 0, _time.GetUtcNow()), cancellationToken).ConfigureAwait(false);
            var candidate = Decode(await _store.ReadAsync(RevisionKey(packageId, latest.Payload), cancellationToken).ConfigureAwait(false) ?? throw new InvalidDataException("Missing candidate manifest."));
            await Authorize(candidate, cancellationToken).ConfigureAwait(false);
            var unavailable = await Missing(candidate, cancellationToken).ConfigureAwait(false);
            return await Remember(new(packageId, null, latest.Payload, BsyncOfflinePackageReadiness.NoActiveRevision, unavailable.Required, unavailable.Optional, unavailable.Bytes, _time.GetUtcNow()), cancellationToken).ConfigureAwait(false);
        }
        var manifest = Decode(await _store.ReadAsync(RevisionKey(packageId, active.Payload), cancellationToken).ConfigureAwait(false) ?? throw new InvalidDataException("Missing active manifest."));
        await Authorize(manifest, cancellationToken).ConfigureAwait(false);
        var missing = await Missing(manifest, cancellationToken).ConfigureAwait(false);
        return await Remember(new(packageId, active.Payload, latest?.Payload, missing.Required.Length > 0 ? BsyncOfflinePackageReadiness.Incomplete
            : latest?.Payload != active.Payload ? BsyncOfflinePackageReadiness.ReadyKnownOutdated : BsyncOfflinePackageReadiness.ReadyFreshnessUnknown,
            missing.Required, missing.Optional, missing.Bytes, _time.GetUtcNow()), cancellationToken).ConfigureAwait(false);
    }

    private async Task<BsyncOfflinePackageStatus> Remember(BsyncOfflinePackageStatus status, CancellationToken ct)
    {
        var key = Prefix(status.PackageId) + "verification";
        var previous = await _store.ReadAsync(key, ct).ConfigureAwait(false);
        if (previous is not null) _ = DecodeVerification(previous);
        // A concurrent verifier may win. Its valid observation is retained; the caller still receives this observation.
        await _store.TryWriteAsync([new(key, previous?.Revision, JsonSerializer.Serialize(new BsyncPackageVerification(1, status), BsyncPackageJson.Default.BsyncPackageVerification))], cancellationToken: ct).ConfigureAwait(false);
        return status;
    }

    private static BsyncOfflinePackageStatus DecodeVerification(BsyncOrchestrationRecord record)
    {
        var verification = JsonSerializer.Deserialize(record.Payload, BsyncPackageJson.Default.BsyncPackageVerification)!;
        if (verification.SchemaVersion != 1) throw new BsyncLocalStoreUnavailableException("outdated", "Unsupported package verification schema; nothing was changed.");
        return verification.Status;
    }

    /// <summary>
    /// Returns the last durable verification for unchanged active/latest pointers, or null when absent/changed. Reads
    /// bounded metadata only and rechecks host authorization; does not prove bytes still exist. Display VerifiedUtc/age.
    /// Use GetStatusAsync for fresh verification; OpenActiveAsync and item reads always verify actual content.
    /// </summary>
    public async Task<BsyncOfflinePackageStatus?> GetLastVerificationAsync(string packageId, CancellationToken cancellationToken = default)
    {
        await using var held = await _locks.AcquireAsync(Hash("package/" + packageId), cancellationToken).ConfigureAwait(false);
        var record = await _store.ReadAsync(Prefix(packageId) + "verification", cancellationToken).ConfigureAwait(false);
        if (record is null) return null;
        var status = DecodeVerification(record);
        var active = await _store.ReadAsync(Prefix(packageId) + "active", cancellationToken).ConfigureAwait(false);
        var latest = await _store.ReadAsync(Prefix(packageId) + "latest", cancellationToken).ConfigureAwait(false);
        if (status.PackageId != packageId || status.ActiveRevision != active?.Payload || status.LatestKnownRevision != latest?.Payload) return null;
        if ((active?.Payload ?? latest?.Payload) is { } revision)
        {
            var manifest = await _store.ReadAsync(RevisionKey(packageId, revision), cancellationToken).ConfigureAwait(false);
            if (manifest is null) return null;
            await Authorize(Decode(manifest), cancellationToken).ConfigureAwait(false);
        }
        return status;
    }
    /// <summary>Opens one immutable active revision and pins its content until asynchronous disposal.</summary>
    public async Task<BsyncPackageSnapshot> OpenActiveAsync(string packageId, CancellationToken cancellationToken = default)
    {
        await using var held = await _locks.AcquireAsync(Hash("package/" + packageId), cancellationToken).ConfigureAwait(false);
        var active = await _store.ReadAsync(Prefix(packageId) + "active", cancellationToken).ConfigureAwait(false) ?? throw new InvalidOperationException("No complete package revision is active.");
        var manifest = Decode(await _store.ReadAsync(RevisionKey(packageId, active.Payload), cancellationToken).ConfigureAwait(false) ?? throw new InvalidDataException("Missing active manifest."));
        return await OpenSnapshotAsync(manifest, cancellationToken).ConfigureAwait(false);
    }
    private async Task<BsyncPackageSnapshot> OpenSnapshotAsync(BsyncOfflinePackageManifest manifest, CancellationToken cancellationToken)
    {
        await Authorize(manifest, cancellationToken).ConfigureAwait(false);
        var name = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
        var owner = "snapshot-v2/" + name;
        var lifetime = await _locks.AcquireAsync("lifetime-" + name, cancellationToken).ConfigureAwait(false);
        try
        {
            foreach (var item in manifest.Items.DistinctBy(i => i.Sha256)) await _cache.PinAsync(item.Sha256, owner, cancellationToken).ConfigureAwait(false);
            if ((await Missing(manifest, cancellationToken).ConfigureAwait(false)).Required.Length > 0) throw new FileNotFoundException("The active package is incomplete; repair is required.");
            return new(manifest, _cache, owner, lifetime);
        }
        catch
        {
            try { foreach (var item in manifest.Items.DistinctBy(i => i.Sha256)) await _cache.UnpinAsync(item.Sha256, owner).ConfigureAwait(false); }
            finally { await lifetime.DisposeAsync().ConfigureAwait(false); }
            throw;
        }
    }
    /// <summary>Removes a retired manifest and its package pins. Active/latest revisions require explicit replacement first.</summary>
    public async Task RemoveRetiredAsync(string packageId, string revision, CancellationToken cancellationToken = default)
    {
        await using var held = await _locks.AcquireAsync(Hash("package/" + packageId), cancellationToken).ConfigureAwait(false);
        if ((await _store.ReadPageAsync(SetReferencePrefix(packageId, revision), null, 1, cancellationToken).ConfigureAwait(false)).Count != 0)
            throw new InvalidOperationException("A package set still owns this revision; retire that set first.");
        foreach (var pointer in new[] { "active", "latest" })
            if ((await _store.ReadAsync(Prefix(packageId) + pointer, cancellationToken).ConfigureAwait(false))?.Payload == revision)
                throw new InvalidOperationException("The active or preparing revision cannot be retired.");
        var key = RevisionKey(packageId, revision); var record = await _store.ReadAsync(key, cancellationToken).ConfigureAwait(false);
        if (record is null) return;
        var manifest = Decode(record);
        foreach (var item in manifest.Items.DistinctBy(i => i.Sha256)) await _cache.UnpinAsync(item.Sha256, Owner(manifest), cancellationToken).ConfigureAwait(false);
        await _store.TryWriteAsync([new(key, record.Revision, null)], cancellationToken: cancellationToken).ConfigureAwait(false);
    }
}
