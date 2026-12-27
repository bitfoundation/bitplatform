using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;

namespace Bit.Bsync;

/// <summary>
/// Account-scoped cache decorator with durable owner pins and deterministic eviction. All cache users must use this
/// decorator and the same non-expiring lock provider; direct mutation of the underlying cache bypasses these guarantees.
/// Import requires a seekable stream and reserves capacity before writing. Unknown legacy files are retained and counted
/// by reconciliation. Reader/snapshot lifetime pins are reclaimed only after their physical locks can be acquired;
/// custom/legacy pins remain conservative and require host reconciliation.
/// </summary>
public sealed partial class BsyncManagedBlobCache : IBsyncBlobCacheReplacement, IBsyncBlobSizeLimit
{
    /// <inheritdoc />
    public bool SupportsVerifiedReplacement => _inner is IBsyncBlobCacheReplacement { SupportsVerifiedReplacement: true };
    // The hard budget bounds one blob too: its stored bytes must fit, and with an inner cache that reports a storage
    // overhead, at the peak of a download's completion (see LargestCompletableWithin).
    long IBsyncBlobSizeLimit.MaximumBlobBytes
    {
        get
        {
            var budget = _inner is IBsyncBlobStorageOverhead overhead ? LargestCompletableWithin(overhead, _hard) : _hard;
            return _inner is IBsyncBlobSizeLimit limit ? Math.Min(budget, limit.MaximumBlobBytes) : budget;
        }
    }
    private readonly IBsyncBlobCache _inner;
    private readonly IBsyncBlobCacheInventory _inventory;
    private readonly IBsyncOrchestrationStore _store;
    private readonly IBsyncBlobCacheLock _locks;
    private readonly long _soft;
    private readonly long _hard;
    private readonly TimeProvider _time;
    private const string Prefix = "cache/";
    private const string SummaryKey = "cache-index/summary";
    // Unpinned, nonempty entries keyed by last access then hash, so eviction reads the oldest without a scan (B2).
    private const string LruPrefix = "cache-index/lru/";
    /// <summary>What a managed cache keeps in the metadata store, for deleting an account's attachments.</summary>
    internal static IReadOnlyList<string> MetadataPrefixes { get; } = [Prefix, "cache-index/"];
    private static readonly System.Diagnostics.Metrics.Counter<long> CapacityRefusals = BsyncDiagnostics.Meter.CreateCounter<long>(
        "bsync.cache.capacity_refusals", "{operation}", "Writes refused because protected content/reservations exhaust the configured hard budget.");
    private static BsyncBlobCapacityException CapacityExceeded() { CapacityRefusals.Add(1); return new(); }

    /// <summary>Creates an account-scoped cache. Budgets include partial bytes and conservative write reservations.</summary>
    public BsyncManagedBlobCache(IBsyncBlobCache inner, IBsyncOrchestrationStore store, IBsyncBlobCacheLock locks, long softBudgetBytes, long hardBudgetBytes, TimeProvider? timeProvider = null)
    {
        ArgumentNullException.ThrowIfNull(inner); ArgumentNullException.ThrowIfNull(store); ArgumentNullException.ThrowIfNull(locks);
        _inventory = inner as IBsyncBlobCacheInventory ?? throw new NotSupportedException("Managed capacity requires an inventory that includes partial/staging bytes.");
        ArgumentOutOfRangeException.ThrowIfNegative(softBudgetBytes);
        if (hardBudgetBytes < softBudgetBytes || hardBudgetBytes <= 0) throw new ArgumentOutOfRangeException(nameof(hardBudgetBytes));
        _inner = inner; _store = store; _locks = locks; _soft = softBudgetBytes; _hard = hardBudgetBytes; _time = timeProvider ?? TimeProvider.System;
    }
    /// <summary>
    /// The most content bytes a download can complete within <paramref name="budget"/>. A cache with per-part overhead
    /// stores the partial as one part (<see cref="AppendPartialAsync"/> rewrites it), and completing it writes the complete
    /// object beside it: <see cref="CompletePartialAsync"/> reserves the content plus its stored form on top of the stored
    /// partial, which the reservation measures. So both stored forms (<see cref="IBsyncBlobStorageOverhead.StoredBytes"/>,
    /// which grows with the content) must fit at once; a larger download would pass the size check and fail at completion.
    /// </summary>
    private static long LargestCompletableWithin(IBsyncBlobStorageOverhead overhead, long budget)
    {
        bool Fits(long logical)
        {
            try { return checked(2 * overhead.StoredBytes(logical)) <= budget; }
            catch (OverflowException) { return false; }
        }

        if (!Fits(0)) return -1;
        long low = 0, high = budget;
        while (low < high)
        {
            var middle = high - (high - low) / 2; // rounds up, without overflowing at long.MaxValue
            if (Fits(middle)) low = middle; else high = middle - 1;
        }
        return low;
    }
    private static string Key(string hash) { BsyncFileBlobCacheLock.ValidateName(hash); if (hash.Length != 64) throw new ArgumentException("Expected a hash.", nameof(hash)); return Prefix + hash; }
    private static BsyncBlobCacheEntry Decode(BsyncOrchestrationRecord record)
    {
        var entry = JsonSerializer.Deserialize(record.Payload, BsyncCacheJson.Default.BsyncBlobCacheEntry)!;
        if (entry.SchemaVersion != 1) throw new BsyncLocalStoreUnavailableException("outdated", "Unsupported blob cache metadata; content retained.");
        return entry;
    }
    private async Task<BsyncBlobCacheEntry> Read(string hash, CancellationToken ct) =>
        await _store.ReadAsync(Key(hash), ct).ConfigureAwait(false) is { } record ? Decode(record) : new(1, 0, _time.GetUtcNow(), []);
    private static bool Evictable(BsyncBlobCacheEntry entry) => entry.Owners.Length == 0 && entry.Bytes > 0;
    private static string LruKey(string hash, BsyncBlobCacheEntry entry) =>
        LruPrefix + entry.LastAccessUtc.UtcTicks.ToString("D19", CultureInfo.InvariantCulture) + "/" + hash;

    /// <summary>
    /// Writes an entry. Once the summary exists, the same atomic write moves the running total by the entry's byte change and
    /// keeps the entry's LRU index record in step (B2); before that, the first reservation or reconciliation builds both.
    /// </summary>
    private async Task Save(string hash, BsyncBlobCacheEntry entry, CancellationToken ct)
    {
        var record = await _store.ReadAsync(Key(hash), ct).ConfigureAwait(false);
        List<BsyncOrchestrationMutation> mutations = [new(Key(hash), record?.Revision, JsonSerializer.Serialize(entry, BsyncCacheJson.Default.BsyncBlobCacheEntry))];
        if (await _store.ReadAsync(SummaryKey, ct).ConfigureAwait(false) is { } summaryRecord)
        {
            var previous = record is null ? null : Decode(record);
            var summary = DecodeSummary(summaryRecord);
            mutations.Add(new(SummaryKey, summaryRecord.Revision, JsonSerializer.Serialize(
                summary with { Bytes = checked(summary.Bytes - (previous?.Bytes ?? 0) + entry.Bytes) }, BsyncCacheJson.Default.BsyncBlobCacheSummary)));
            var before = previous is not null && Evictable(previous) ? LruKey(hash, previous) : null;
            var after = Evictable(entry) ? LruKey(hash, entry) : null;
            if (before != after)
            {
                if (before is not null && await _store.ReadAsync(before, ct).ConfigureAwait(false) is { } stale) mutations.Add(new(before, stale.Revision, null));
                if (after is not null) mutations.Add(new(after, (await _store.ReadAsync(after, ct).ConfigureAwait(false))?.Revision, "1"));
            }
        }
        if (!await _store.TryWriteAsync(mutations, cancellationToken: ct).ConfigureAwait(false))
            throw new InvalidOperationException("Cache metadata changed outside its exclusive lock.");
    }
    private static BsyncBlobCacheSummary DecodeSummary(BsyncOrchestrationRecord record)
    {
        var summary = JsonSerializer.Deserialize(record.Payload, BsyncCacheJson.Default.BsyncBlobCacheSummary)!;
        if (summary.Schema != 1) throw new BsyncLocalStoreUnavailableException("outdated", "Unsupported blob cache summary; content retained.");
        return summary;
    }
    private async Task<BsyncBlobCacheSummary?> ReadSummary(CancellationToken ct) =>
        await _store.ReadAsync(SummaryKey, ct).ConfigureAwait(false) is { } record ? DecodeSummary(record) : null;
    private async Task<BsyncBlobCacheSummary> WriteSummary(long recorded, long total, CancellationToken ct)
    {
        var summary = new BsyncBlobCacheSummary(1, recorded, Math.Max(0, total - recorded), _time.GetUtcNow());
        var record = await _store.ReadAsync(SummaryKey, ct).ConfigureAwait(false);
        if (!await _store.TryWriteAsync([new(SummaryKey, record?.Revision, JsonSerializer.Serialize(summary, BsyncCacheJson.Default.BsyncBlobCacheSummary))], cancellationToken: ct).ConfigureAwait(false))
            throw new InvalidOperationException("Cache metadata changed outside its exclusive lock.");
        return summary;
    }
    private async Task<long> Stored(string hash, CancellationToken ct) =>
        checked((await _inner.SizeAsync(hash, ct).ConfigureAwait(false) ?? 0) + await _inner.PartialLengthAsync(hash, ct).ConfigureAwait(false));

    /// <summary>Makes the LRU index match the entries exactly: removes stale records and adds missing ones.</summary>
    private async Task RebuildIndex(CancellationToken ct)
    {
        var desired = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (hash, entry) in await Entries(ct).ConfigureAwait(false))
            if (Evictable(entry)) desired.Add(LruKey(hash, entry));
        string? after = null;
        while (true)
        {
            var page = await _store.ReadPageAsync(LruPrefix, after, 1000, ct).ConfigureAwait(false);
            var stale = page.Where(r => !desired.Remove(r.Key)).Select(r => new BsyncOrchestrationMutation(r.Key, r.Revision, null)).ToList();
            if (stale.Count > 0 && !await _store.TryWriteAsync(stale, cancellationToken: ct).ConfigureAwait(false))
                throw new InvalidOperationException("Cache metadata changed outside its exclusive lock.");
            if (page.Count < 1000) break;
            after = page[^1].Key;
        }
        foreach (var batch in desired.Order(StringComparer.Ordinal).Chunk(1000))
            if (!await _store.TryWriteAsync(batch.Select(key => new BsyncOrchestrationMutation(key, null, "1")).ToList(), cancellationToken: ct).ConfigureAwait(false))
                throw new InvalidOperationException("Cache metadata changed outside its exclusive lock.");
    }
    private async Task<List<(string Hash, BsyncBlobCacheEntry Entry)>> Entries(CancellationToken ct)
    {
        var result = new List<(string, BsyncBlobCacheEntry)>(); string? after = null;
        while (true)
        {
            var page = await _store.ReadPageAsync(Prefix, after, 1000, ct).ConfigureAwait(false);
            result.AddRange(page.Select(r => (r.Key[Prefix.Length..], Decode(r))));
            if (page.Count < 1000) return result;
            after = page[^1].Key;
        }
    }
    /// <summary>Serializes transfers of the same content across endpoints and workers, independently of metadata operations.</summary>
    public ValueTask<IAsyncDisposable> AcquireTransferAsync(string hash, CancellationToken cancellationToken = default)
    { _ = Key(hash); return _locks.AcquireAsync(hash, cancellationToken); }

    /// <summary>Pins even missing content before a side effect. Repeating the same stable owner is idempotent.</summary>
    public async Task PinAsync(string hash, string owner, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(owner);
        if (owner.Length > 256) throw new ArgumentException("Pin owners are bounded to 256 characters.", nameof(owner));
        await using var held = await _locks.AcquireAsync("metadata", cancellationToken).ConfigureAwait(false);
        var entry = await Read(hash, cancellationToken).ConfigureAwait(false);
        if (entry.Owners.Contains(owner, StringComparer.Ordinal)) return;
        if (entry.Owners.Length >= 1000) throw new InvalidOperationException("Content has reached its pin owner limit.");
        await Save(hash, entry with { Owners = [.. entry.Owners, owner], LastAccessUtc = _time.GetUtcNow() }, cancellationToken).ConfigureAwait(false);
    }
    /// <summary>Releases only this owner. Hosts must reconcile abandoned owners from durable work, never by age alone.</summary>
    public async Task UnpinAsync(string hash, string owner, CancellationToken cancellationToken = default)
    {
        await using var held = await _locks.AcquireAsync("metadata", cancellationToken).ConfigureAwait(false);
        var entry = await Read(hash, cancellationToken).ConfigureAwait(false);
        await Save(hash, entry with { Owners = entry.Owners.Where(o => o != owner).ToArray() }, cancellationToken).ConfigureAwait(false);
    }
    /// <summary>Returns durable pin/accounting information.</summary>
    public async Task<BsyncBlobCacheEntry> GetEntryAsync(string hash, CancellationToken cancellationToken = default)
    {
        await using var held = await _locks.AcquireAsync("metadata", cancellationToken).ConfigureAwait(false);
        return await Read(hash, cancellationToken).ConfigureAwait(false);
    }
    /// <summary>
    /// How long the measured bytes outside any entry (legacy files, staging, replaced content awaiting its last reader) are
    /// trusted before a reservation measures the whole cache again (B2). Between measurements a reservation reads the
    /// running total and the oldest index records only. Default five minutes.
    /// </summary>
    public TimeSpan MeasurementInterval { get; init; } = TimeSpan.FromMinutes(5);

    private async Task Reserve(string hash, long bytes, CancellationToken ct)
    {
        if (_inner is IBsyncRetiredContentCollector retired) await retired.CollectRetiredAsync(cancellationToken: ct).ConfigureAwait(false);
        if (_inner is not IBsyncPlainBlobCache)
        {
            // Encryption or chunking adds stored bytes no entry records, so only a full measurement is safe.
            await ReserveExact(hash, bytes, ct).ConfigureAwait(false);
            return;
        }
        var summary = await ReadSummary(ct).ConfigureAwait(false);
        if (summary is null)
        {
            // First reservation on this cache (or on one written by an older version): build the index, then the total.
            await RebuildIndex(ct).ConfigureAwait(false);
            summary = await Measure(ct).ConfigureAwait(false);
        }
        else if (_time.GetUtcNow() - summary.MeasuredUtc >= MeasurementInterval)
        {
            summary = await Measure(ct).ConfigureAwait(false);
        }
        if (await TryReserveIndexed(hash, bytes, summary, ct).ConfigureAwait(false)) return;
        // The running estimate (or the evictable index) is not enough: decide on an exact measurement before refusing.
        await ReserveExact(hash, bytes, ct).ConfigureAwait(false);
    }

    private async Task<BsyncBlobCacheSummary> Measure(CancellationToken ct)
    {
        var (total, recorded, _) = await Scan(null, ct).ConfigureAwait(false);
        return await WriteSummary(recorded, total, ct).ConfigureAwait(false);
    }

    /// <summary>Reserves from the running total, evicting the oldest unpinned entries the index lists; false when not enough.</summary>
    private async Task<bool> TryReserveIndexed(string hash, long bytes, BsyncBlobCacheSummary summary, CancellationToken ct)
    {
        var current = await Read(hash, ct).ConfigureAwait(false);
        var currentStored = await Stored(hash, ct).ConfigureAwait(false);
        var accountedCurrent = Math.Max(currentStored, current.Bytes);
        var additional = Math.Max(0, bytes - accountedCurrent);
        if (additional > _hard) throw CapacityExceeded();
        var total = checked(summary.Bytes + summary.Unaccounted + Math.Max(0, currentStored - current.Bytes));
        string? after = null;
        while (total > _soft - additional)
        {
            var page = await _store.ReadPageAsync(LruPrefix, after, 32, ct).ConfigureAwait(false);
            foreach (var record in page)
            {
                after = record.Key;
                if (total <= _soft - additional) break;
                var id = record.Key[^64..];
                if (id == hash) continue;
                var entry = await Read(id, ct).ConfigureAwait(false);
                if (!Evictable(entry) || LruKey(id, entry) != record.Key) continue; // Stale; the next rebuild removes it.
                ct.ThrowIfCancellationRequested();
                var removed = Math.Max(entry.Bytes, await Stored(id, ct).ConfigureAwait(false));
                await _inner.DeleteAsync(id, CancellationToken.None).ConfigureAwait(false);
                await _inner.DiscardPartialAsync(id, CancellationToken.None).ConfigureAwait(false);
                await Save(id, entry with { Bytes = 0 }, ct).ConfigureAwait(false);
                total -= removed;
            }
            if (page.Count < 32) break;
        }
        if (total > _hard - additional) return false;
        // Persist reservation before bytes. Crash between stores can overcount, never undercount a reported write.
        await Save(hash, current with { Bytes = Math.Max(bytes, accountedCurrent), LastAccessUtc = _time.GetUtcNow() }, ct).ConfigureAwait(false);
        return true;
    }

    /// <summary>Measures every entry against the stored bytes: the accounted total, the recorded entry bytes and the oldest eviction candidates.</summary>
    private async Task<(long Total, long Recorded, List<(string Hash, BsyncBlobCacheEntry Entry)> Candidates)> Scan(string? exclude, CancellationToken ct)
    {
        long total = 0, recorded = 0, knownStored = 0;
        var candidates = new List<(string Hash, BsyncBlobCacheEntry Entry)>();
        string? after = null;
        while (true)
        {
            var page = await _store.ReadPageAsync(Prefix, after, 128, ct).ConfigureAwait(false);
            foreach (var record in page)
            {
                var id = record.Key[Prefix.Length..]; var entry = Decode(record);
                var actual = await Stored(id, ct).ConfigureAwait(false);
                knownStored = checked(knownStored + actual);
                recorded = checked(recorded + entry.Bytes);
                total = checked(total + Math.Max(entry.Bytes, actual));
                if (id != exclude && entry.Owners.Length == 0 && Math.Max(entry.Bytes, actual) > 0) candidates.Add((id, entry));
            }
            candidates = candidates.OrderBy(e => e.Entry.LastAccessUtc).ThenBy(e => e.Hash, StringComparer.Ordinal).Take(32).ToList();
            if (page.Count < 128) break;
            after = page[^1].Key;
        }
        var stored = await _inventory.GetStoredBytesAsync(ct).ConfigureAwait(false);
        total = checked(total + Math.Max(0, stored - knownStored)); // Unknown legacy/staging bytes are protected capacity.
        return (total, recorded, candidates);
    }

    private async Task ReserveExact(string hash, long bytes, CancellationToken ct)
    {
        while (true)
        {
            var current = await Read(hash, ct).ConfigureAwait(false);
            var (total, recorded, candidates) = await Scan(hash, ct).ConfigureAwait(false);
            var currentStored = await Stored(hash, ct).ConfigureAwait(false);
            var accountedCurrent = Math.Max(currentStored, current.Bytes);
            var additional = Math.Max(0, bytes - accountedCurrent);
            if (additional > _hard) throw CapacityExceeded();
            foreach (var candidate in candidates)
            {
                if (total <= _soft - additional) break;
                ct.ThrowIfCancellationRequested();
                var removed = Math.Max(candidate.Entry.Bytes, await Stored(candidate.Hash, ct).ConfigureAwait(false));
                await _inner.DeleteAsync(candidate.Hash, CancellationToken.None).ConfigureAwait(false);
                await _inner.DiscardPartialAsync(candidate.Hash, CancellationToken.None).ConfigureAwait(false);
                await Save(candidate.Hash, candidate.Entry with { Bytes = 0 }, ct).ConfigureAwait(false);
                total -= removed;
                recorded -= candidate.Entry.Bytes;
            }
            if (total > _hard - additional)
            {
                // A bounded candidate page may be insufficient. Rescan after its durable evictions instead of
                // materializing an unbounded global LRU list. Each successful pass removes at least one nonempty entry.
                if (candidates.Count > 0) continue;
                throw CapacityExceeded();
            }
            if (_inner is IBsyncPlainBlobCache) await WriteSummary(recorded, total, ct).ConfigureAwait(false);
            // Persist reservation before bytes. Crash between stores can overcount, never undercount a reported write.
            await Save(hash, current with { Bytes = Math.Max(bytes, accountedCurrent), LastAccessUtc = _time.GetUtcNow() }, ct).ConfigureAwait(false);
            return;
        }
    }
    /// <summary>Import staging untouched this long is treated as left behind by a crash (B6).</summary>
    public static TimeSpan AbandonedImportAge { get; } = TimeSpan.FromHours(1);

    /// <summary>
    /// Reconciles known bytes after crashes and adopts complete legacy objects without deleting them. Also removes import
    /// staging untouched for <see cref="AbandonedImportAge"/> (B6; in the browser store, on a later reconciliation than the
    /// one that first found it idle). Call before enabling
    /// writes on an existing cache. Reclaims v2 reader/snapshot pins only after a successful nonblocking lifetime-lock probe.
    /// Unknown/custom/legacy owners and unknown partial files are retained. Repeat later if OS lock cleanup is still pending.
    /// </summary>
    public async Task ReconcileAsync(CancellationToken cancellationToken = default)
    {
        await using var held = await _locks.AcquireAsync("metadata", cancellationToken).ConfigureAwait(false);
        if (_inner is IBsyncRetiredContentCollector retired) await retired.CollectRetiredAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
        if (_inner is IBsyncImportStagingCollector staging)
            await staging.CollectAbandonedImportsAsync(AbandonedImportAge, cancellationToken: cancellationToken).ConfigureAwait(false);
        var hashes = (await Entries(cancellationToken).ConfigureAwait(false)).Select(e => e.Hash)
            .Concat(await _inner.ListAsync(cancellationToken).ConfigureAwait(false)).Distinct(StringComparer.Ordinal);
        foreach (var hash in hashes) await ReconcileEntry(hash, cancellationToken).ConfigureAwait(false);
        // Rebuild the index and the running total from what is actually stored (B2).
        if (_inner is IBsyncPlainBlobCache)
        {
            await RebuildIndex(cancellationToken).ConfigureAwait(false);
            await Measure(cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// One bounded step of <see cref="ReconcileAsync"/>, for periodic maintenance (<see cref="BsyncAttachments.RunMaintenanceAsync"/>):
    /// reconciles at most <paramref name="limit"/> recorded entries after <paramref name="after"/>, each under the metadata
    /// lock on its own, and stops early once <paramref name="budget"/> has elapsed (after at least one entry). A pass begins
    /// (<paramref name="after"/> is null) by collecting retired content and abandoned import staging. Returns where the
    /// next step continues, or null once the pass is complete. Objects that have no entry (legacy files) are adopted by
    /// <see cref="ReconcileAsync"/> alone: every write of this cache records its entry before its bytes. The running total
    /// and the LRU index stay in step through each entry's write, and a reservation measures again after
    /// <see cref="MeasurementInterval"/>.
    /// </summary>
    internal async Task<string?> ReconcileStepAsync(string? after, int limit, TimeSpan budget, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);
        var started = _time.GetTimestamp();
        if (after is null)
        {
            await using var held = await _locks.AcquireAsync("metadata", cancellationToken).ConfigureAwait(false);
            if (_inner is IBsyncRetiredContentCollector retired) await retired.CollectRetiredAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
            if (_inner is IBsyncImportStagingCollector staging)
                await staging.CollectAbandonedImportsAsync(AbandonedImportAge, cancellationToken: cancellationToken).ConfigureAwait(false);
        }
        var page = await _store.ReadPageAsync(Prefix, after is null ? null : Key(after), limit, cancellationToken).ConfigureAwait(false);
        foreach (var record in page)
        {
            var hash = record.Key[Prefix.Length..];
            await using (var held = await _locks.AcquireAsync("metadata", cancellationToken).ConfigureAwait(false))
                await ReconcileEntry(hash, cancellationToken).ConfigureAwait(false);
            after = hash;
            if (_time.GetElapsedTime(started) >= budget) return after;
        }
        return page.Count < limit ? null : after;
    }

    /// <summary>
    /// Releases the reader/snapshot pins of lifetimes that ended (a successful nonblocking probe of their lifetime lock) and
    /// records the stored bytes of one entry, adopting an object no entry records under a conservative owner. Writes only
    /// when something changed. Returns the recorded bytes. The caller holds the metadata lock.
    /// </summary>
    private async Task<long> ReconcileEntry(string hash, CancellationToken ct)
    {
        var record = await _store.ReadAsync(Key(hash), ct).ConfigureAwait(false);
        var entry = record is null ? new BsyncBlobCacheEntry(1, 0, _time.GetUtcNow(), []) : Decode(record);
        var owners = new List<string>();
        foreach (var owner in entry.Owners)
        {
            if (owner.StartsWith("reader-v2/", StringComparison.Ordinal) || owner.StartsWith("snapshot-v2/", StringComparison.Ordinal))
            {
                var name = owner[(owner.IndexOf('/') + 1)..];
                if (name.Length == 64 && name.All(char.IsAsciiHexDigitLower))
                {
                    await using var abandoned = await _locks.TryAcquireAsync("lifetime-" + name, ct).ConfigureAwait(false);
                    if (abandoned is not null) continue; // Only a dead/released lifetime can relinquish this unique lock.
                }
            }
            owners.Add(owner); // Unknown/custom/legacy owners remain conservative.
        }
        var bytes = checked((await _inner.SizeAsync(hash, ct).ConfigureAwait(false) ?? 0) + await _inner.PartialLengthAsync(hash, ct).ConfigureAwait(false));
        // A live operation can have reserved bytes it has not written yet. Never lower that reservation.
        if (owners.Any(o => o.StartsWith("reader-v2/", StringComparison.Ordinal))) bytes = Math.Max(bytes, entry.Bytes);
        // The owners kept are a subsequence of the recorded ones, so an equal count means none was released.
        if (record is null || bytes != entry.Bytes || owners.Count != entry.Owners.Length)
            await Save(hash, entry with { Bytes = bytes, Owners = record is not null ? owners.ToArray() : ["recovered/unknown"] }, ct).ConfigureAwait(false);
        return bytes;
    }
    /// <inheritdoc />
    public Task<long?> SizeAsync(string sha256, CancellationToken cancellationToken = default) => _inner.SizeAsync(sha256, cancellationToken);
    /// <inheritdoc />
    public Task<long> PartialLengthAsync(string sha256, CancellationToken cancellationToken = default) => _inner.PartialLengthAsync(sha256, cancellationToken);
    /// <inheritdoc />
    public async Task AppendPartialAsync(string sha256, ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken = default)
    {
        await using var held = await _locks.AcquireAsync("metadata", cancellationToken).ConfigureAwait(false);
        var next = checked(await _inner.PartialLengthAsync(sha256, cancellationToken).ConfigureAwait(false) + bytes.Length + (await _inner.SizeAsync(sha256, cancellationToken).ConfigureAwait(false) ?? 0));
        // A cache with per-part overhead rewrites the whole partial: the old and the new stored part exist together.
        var overhead = _inner as IBsyncBlobStorageOverhead;
        if (overhead is not null)
            next = checked(next + overhead.StoredBytes(await _inner.PartialLengthAsync(sha256, cancellationToken).ConfigureAwait(false)));
        await Reserve(sha256, next, cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        await _inner.AppendPartialAsync(sha256, bytes, CancellationToken.None).ConfigureAwait(false);
        if (overhead is not null) await UpdateBytes(sha256, cancellationToken).ConfigureAwait(false);
    }
    /// <inheritdoc />
    public async Task<bool> CompletePartialAsync(string sha256, CancellationToken cancellationToken = default)
    {
        var lifetimeName = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
        var owner = "reader-v2/" + lifetimeName;
        await using var lifetime = await _locks.AcquireAsync("lifetime-" + lifetimeName, cancellationToken).ConfigureAwait(false);
        await PinAsync(sha256, owner, cancellationToken).ConfigureAwait(false);
        try
        {
            if (_inner is IBsyncBlobStorageOverhead overhead)
            {
                await using var reservation = await _locks.AcquireAsync("metadata", cancellationToken).ConfigureAwait(false);
                var partial = await _inner.PartialLengthAsync(sha256, cancellationToken).ConfigureAwait(false);
                await Reserve(sha256, checked((await _inner.SizeAsync(sha256, cancellationToken).ConfigureAwait(false) ?? 0) + partial + overhead.StoredBytes(partial)), cancellationToken).ConfigureAwait(false);
            }
            cancellationToken.ThrowIfCancellationRequested();
            // The durable lifetime pin protects bytes while full verification runs outside global metadata ownership.
            // Transfer/import callers still serialize the same physical content identity for the complete operation.
            var complete = await _inner.CompletePartialAsync(sha256, cancellationToken).ConfigureAwait(false);
            await using var update = await _locks.AcquireAsync("metadata", cancellationToken).ConfigureAwait(false);
            await UpdateBytes(sha256, cancellationToken).ConfigureAwait(false);
            return complete;
        }
        finally { await UnpinAsync(sha256, owner, CancellationToken.None).ConfigureAwait(false); }
    }
    private async Task UpdateBytes(string hash, CancellationToken ct)
    {
        var entry = await Read(hash, ct).ConfigureAwait(false);
        await Save(hash, entry with { Bytes = await Stored(hash, ct).ConfigureAwait(false) }, ct).ConfigureAwait(false);
    }
    /// <inheritdoc />
    public async Task DiscardPartialAsync(string sha256, CancellationToken cancellationToken = default)
    {
        await using var held = await _locks.AcquireAsync("metadata", cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        await _inner.DiscardPartialAsync(sha256, CancellationToken.None).ConfigureAwait(false);
        await UpdateBytes(sha256, cancellationToken).ConfigureAwait(false);
    }
    /// <inheritdoc />
    public async Task<Stream?> OpenReadAsync(string sha256, CancellationToken cancellationToken = default)
    {
        var name = Convert.ToHexStringLower(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));
        var owner = "reader-v2/" + name;
        var lifetime = await _locks.AcquireAsync("lifetime-" + name, cancellationToken).ConfigureAwait(false);
        try
        {
            await PinAsync(sha256, owner, cancellationToken).ConfigureAwait(false);
            var stream = await _inner.OpenReadAsync(sha256, cancellationToken).ConfigureAwait(false);
            if (stream is not null) return new PinnedStream(stream, async () =>
            {
                try { await UnpinAsync(sha256, owner).ConfigureAwait(false); }
                finally { await lifetime.DisposeAsync().ConfigureAwait(false); }
            });
            await UnpinAsync(sha256, owner, CancellationToken.None).ConfigureAwait(false);
            await lifetime.DisposeAsync().ConfigureAwait(false);
            return null;
        }
        catch
        {
            try { await UnpinAsync(sha256, owner, CancellationToken.None).ConfigureAwait(false); }
            finally { await lifetime.DisposeAsync().ConfigureAwait(false); }
            throw;
        }
    }
    /// <summary>Imports and pins before returning, so saving a reference cannot race eviction. Release owner after durable work retires.</summary>
    public async Task<(string Sha256, long Size)> ImportPinnedAsync(Stream content, string owner, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(owner);
        if (owner.Length > 256) throw new ArgumentException("Pin owner too long.", nameof(owner));
        return await Import(content, owner, cancellationToken).ConfigureAwait(false);
    }
    /// <summary>
    /// Imports verified bytes. Reimporting correct content repairs a corrupt existing object while retaining its pins;
    /// replacement is promoted only after verification and requires capacity for both old and staged bytes.
    /// </summary>
    public Task<(string Sha256, long Size)> ImportAsync(Stream content, CancellationToken cancellationToken = default) => Import(content, null, cancellationToken);
    private async Task<(string Sha256, long Size)> Import(Stream content, string? owner, CancellationToken ct)
    {
        if (!content.CanSeek) throw new NotSupportedException("Managed import requires a seekable stream to reserve capacity before writing.");
        var start = content.Position; var size = checked(content.Length - start);
        // Refused before anything is reserved (reserving evicts): content the budget or the inner cache cannot hold.
        if (size > _hard || _inner is IBsyncBlobSizeLimit limit && size > limit.MaximumBlobBytes) throw CapacityExceeded();
        var hash = Convert.ToHexStringLower(await BsyncStreamingSha256.HashDataAsync(content, ct).ConfigureAwait(false));
        content.Position = start;
        await using var transfer = await AcquireTransferAsync(hash, ct).ConfigureAwait(false);
        var lifetimeName = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
        var operationOwner = "reader-v2/" + lifetimeName;
        await using var lifetime = await _locks.AcquireAsync("lifetime-" + lifetimeName, ct).ConfigureAwait(false);
        await PinAsync(hash, operationOwner, ct).ConfigureAwait(false);
        try
        {
            if (owner is not null) await PinAsync(hash, owner, ct).ConfigureAwait(false);
            var existingSize = await _inner.SizeAsync(hash, ct).ConfigureAwait(false) ?? 0;
            await using (var existing = await _inner.OpenReadAsync(hash, ct).ConfigureAwait(false))
                if (existing is not null && existing.Length == size &&
                    Convert.ToHexStringLower(await BsyncStreamingSha256.HashDataAsync(existing, ct).ConfigureAwait(false)) == hash) return (hash, size);
            if (_inner is BsyncEncryptedBlobCache encrypted)
            {
                await using (var reservation = await _locks.AcquireAsync("metadata", ct).ConfigureAwait(false))
                    await Reserve(hash, checked(existingSize + await _inner.PartialLengthAsync(hash, ct).ConfigureAwait(false) + size + 28), ct).ConfigureAwait(false);
                var imported = await encrypted.ImportVerifiedAsync(content, hash, ct).ConfigureAwait(false);
                await using (var update = await _locks.AcquireAsync("metadata", ct).ConfigureAwait(false))
                    await UpdateBytes(hash, ct).ConfigureAwait(false);
                return imported;
            }
            // Never delete corrupt bytes before a verified replacement exists. Old readers keep their handles, while
            // durable pins protect the logical identity. Include old bytes and any interrupted staging in the reservation.
            await using (var reservation = await _locks.AcquireAsync("metadata", ct).ConfigureAwait(false))
                await Reserve(hash, checked(existingSize + size + await _inner.PartialLengthAsync(hash, ct).ConfigureAwait(false)), ct).ConfigureAwait(false);
            ct.ThrowIfCancellationRequested();
            await _inner.DiscardPartialAsync(hash, CancellationToken.None).ConfigureAwait(false);
            var buffer = new byte[81920];
            long written = 0;
            // An empty append creates the empty-content partial too.
            await _inner.AppendPartialAsync(hash, ReadOnlyMemory<byte>.Empty, CancellationToken.None).ConfigureAwait(false);
            while (written < size)
            {
                var count = await content.ReadAsync(buffer.AsMemory(0, (int)Math.Min(buffer.Length, size - written)), ct).ConfigureAwait(false);
                if (count == 0) throw new BsyncBlobCorruptedException("Import source changed during reading.");
                await _inner.AppendPartialAsync(hash, buffer.AsMemory(0, count), CancellationToken.None).ConfigureAwait(false);
                written += count;
            }
            ct.ThrowIfCancellationRequested();
            if (!await _inner.CompletePartialAsync(hash, CancellationToken.None).ConfigureAwait(false)) throw new BsyncBlobCorruptedException("Import source changed during reading.");
            await using (var update = await _locks.AcquireAsync("metadata", ct).ConfigureAwait(false))
                await UpdateBytes(hash, ct).ConfigureAwait(false);
            return (hash, size);
        }
        finally { await UnpinAsync(hash, operationOwner, CancellationToken.None).ConfigureAwait(false); }
    }
    /// <inheritdoc />
    public async Task DeleteAsync(string sha256, CancellationToken cancellationToken = default)
    {
        await using var held = await _locks.AcquireAsync("metadata", cancellationToken).ConfigureAwait(false);
        var entry = await Read(sha256, cancellationToken).ConfigureAwait(false);
        if (entry.Owners.Length > 0) throw new InvalidOperationException("Pinned content cannot be deleted.");
        cancellationToken.ThrowIfCancellationRequested();
        await _inner.DeleteAsync(sha256, CancellationToken.None).ConfigureAwait(false);
        await UpdateBytes(sha256, cancellationToken).ConfigureAwait(false);
    }
    /// <inheritdoc />
    public Task<IReadOnlyList<string>> ListAsync(CancellationToken cancellationToken = default) => _inner.ListAsync(cancellationToken);

    /// <summary>
    /// Re-encrypts one object of an inner cache that implements <see cref="IBsyncBlobCacheRotation"/>
    /// (<see cref="BsyncEncryptedBlobCache"/>, <see cref="BsyncChunkedEncryptedBlobCache"/> or a cache of your own) while
    /// preserving pins and reserving space for both ciphertext generations (with the inner cache's
    /// <see cref="IBsyncBlobStorageOverhead"/>, when it has one).
    /// </summary>
    /// <exception cref="NotSupportedException">The inner cache does not implement <see cref="IBsyncBlobCacheRotation"/>.</exception>
    public async Task RotateEncryptionAsync(string sha256, CancellationToken cancellationToken = default)
    {
        if (_inner is not IBsyncBlobCacheRotation rotation)
            throw new NotSupportedException("The managed cache's inner cache cannot re-encrypt content: it does not implement IBsyncBlobCacheRotation.");
        await using var transfer = await AcquireTransferAsync(sha256, cancellationToken).ConfigureAwait(false);
        var lifetimeName = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
        var owner = "reader-v2/" + lifetimeName;
        await using var lifetime = await _locks.AcquireAsync("lifetime-" + lifetimeName, cancellationToken).ConfigureAwait(false);
        await PinAsync(sha256, owner, cancellationToken).ConfigureAwait(false);
        try
        {
            var logical = checked((await _inner.SizeAsync(sha256, cancellationToken).ConfigureAwait(false) ?? 0) + await _inner.PartialLengthAsync(sha256, cancellationToken).ConfigureAwait(false));
            await using (var reservation = await _locks.AcquireAsync("metadata", cancellationToken).ConfigureAwait(false))
                await Reserve(sha256, checked(2 * (_inner is IBsyncBlobStorageOverhead overhead ? overhead.StoredBytes(logical) : logical)), cancellationToken).ConfigureAwait(false);
            await rotation.RotateAsync(sha256, cancellationToken).ConfigureAwait(false);
            await using var update = await _locks.AcquireAsync("metadata", cancellationToken).ConfigureAwait(false);
            await UpdateBytes(sha256, cancellationToken).ConfigureAwait(false);
        }
        finally { await UnpinAsync(sha256, owner, CancellationToken.None).ConfigureAwait(false); }
    }

    private sealed class PinnedStream(Stream inner, Func<Task> release) : Stream
    {
        private bool _disposed;
        public override bool CanRead => inner.CanRead;
        public override bool CanSeek => inner.CanSeek;
        public override bool CanWrite => false;
        public override long Length => inner.Length;
        public override long Position { get => inner.Position; set => inner.Position = value; }
        public override void Flush() => inner.Flush();
        public override int Read(byte[] buffer, int offset, int count) => inner.Read(buffer, offset, count);
        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) => inner.ReadAsync(buffer, offset, count, cancellationToken);
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) => inner.ReadAsync(buffer, cancellationToken);
        public override long Seek(long offset, SeekOrigin origin) => inner.Seek(offset, origin);
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        protected override void Dispose(bool disposing)
        {
            // A synchronous disposal cannot block on JS interop or file locks, so the pin and the lifetime lock are released
            // in the background (B7). Should that fail, the pin stays (the safe side) until owner reconciliation.
            if (disposing && !_disposed)
            {
                _disposed = true;
                // Released even when the inner stream throws: a later DisposeAsync returns early and would never release.
                try { inner.Dispose(); }
                finally { _ = ReleaseInBackgroundAsync(); }
            }

            base.Dispose(disposing);
        }

        private async Task ReleaseInBackgroundAsync()
        {
            try
            {
                await Task.Yield();
                await release().ConfigureAwait(false);
            }
            catch (Exception error) when (error is not OutOfMemoryException)
            {
                // Retained pin: the content stays protected until reconciliation removes the abandoned reader owner.
            }
        }
        public override async ValueTask DisposeAsync()
        {
            if (_disposed) return;
            _disposed = true;
            try { await inner.DisposeAsync().ConfigureAwait(false); }
            finally { await release().ConfigureAwait(false); }
            GC.SuppressFinalize(this);
        }
    }
}
