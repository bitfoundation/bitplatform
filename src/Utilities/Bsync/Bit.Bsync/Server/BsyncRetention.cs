namespace Bit.Bsync;

/// <summary>
/// Purges tombstones and receipts older than a time horizon (task D5). Authorities purge by version, so this samples every
/// feed's head version over time and purges through the head that was current a horizon ago. Authorities that implement
/// <see cref="IBsyncRetentionState"/> (PostgreSQL, SQL Server) keep the samples in their database, purge receipts of every
/// kind by age, and let one instance at a time do the work (P4). For other targets the samples live in memory: after a
/// restart nothing is purged until one horizon has passed again, which only delays purging.
/// </summary>
public sealed class BsyncRetention
{
    private readonly BsyncRetentionOptions _options;
    private readonly IReadOnlyList<IBsyncRetentionTarget> _targets;
    private readonly Dictionary<(IBsyncRetentionTarget Target, string Scope), List<(DateTimeOffset At, long Head)>> _samples = [];

    /// <summary>Creates the policy. Throws if <paramref name="options"/> are invalid.</summary>
    public BsyncRetention(BsyncRetentionOptions options, IEnumerable<IBsyncRetentionTarget>? targets = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (options.Validate() is [_, ..] problems)
        {
            throw new ArgumentException(string.Join(" ", problems), nameof(options));
        }

        _options = options;
        _targets = [.. options.Targets, .. targets ?? []];
    }

    /// <summary>Samples every feed's head and purges what is older than the horizons. Returns tombstones and receipts removed.</summary>
    public async Task<(int Tombstones, int Receipts)> RunOnceAsync(CancellationToken cancellationToken = default)
    {
        var now = _options.TimeProvider.GetUtcNow();
        var tombstones = 0;
        var receipts = 0;
        foreach (var target in _targets)
        {
            if (target is IBsyncRetentionState durable)
            {
                var (purgedTombstones, purgedReceipts) = await RunDurableAsync(target, durable, now, cancellationToken).ConfigureAwait(false);
                tombstones += purgedTombstones;
                receipts += purgedReceipts;
                continue;
            }

            foreach (var (scope, head) in await target.GetFeedHeadsAsync(cancellationToken).ConfigureAwait(false))
            {
                var samples = _samples.TryGetValue((target, scope), out var list) ? list : _samples[(target, scope)] = [];
                samples.Add((now, head));
                if (HeadAt(samples, now - _options.MaxOfflineHorizon) is { } tombstoneHorizon)
                {
                    tombstones += await target.PurgeTombstonesAsync(scope, tombstoneHorizon, cancellationToken).ConfigureAwait(false);
                }

                if (HeadAt(samples, now - (_options.ReceiptHorizon ?? _options.MaxOfflineHorizon)) is { } receiptHorizon)
                {
                    receipts += await target.PurgeReceiptsAsync(scope, receiptHorizon, cancellationToken).ConfigureAwait(false);
                }

                // Keep only what a later run can still need.
                var oldest = now - TimeSpan.FromTicks(Math.Max(_options.MaxOfflineHorizon.Ticks, (_options.ReceiptHorizon ?? TimeSpan.Zero).Ticks));
                var keepFrom = samples.FindLastIndex(s => s.At <= oldest);
                if (keepFrom > 0)
                {
                    samples.RemoveRange(0, keepFrom);
                }
            }
        }

        // Replica acknowledgements by age: their ids come from clients, so only a horizon bounds them (task H).
        if (_options.ReplicaAuditHorizon is { } auditHorizon)
        {
            foreach (var audit in _options.ReplicaAudits)
            {
                await audit.PurgeAsync(now - auditHorizon, cancellationToken).ConfigureAwait(false);
            }
        }

        return (tombstones, receipts);
    }

    private async Task<(int Tombstones, int Receipts)> RunDurableAsync(IBsyncRetentionTarget target, IBsyncRetentionState state, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var lease = await state.TryAcquireRetentionLeaseAsync(cancellationToken).ConfigureAwait(false);
        if (lease is null)
        {
            return (0, 0); // another instance is purging this collection
        }

        await using (lease.ConfigureAwait(false))
        {
            await state.RecordHeadsAsync(now, cancellationToken).ConfigureAwait(false);
            var tombstones = 0;
            foreach (var (scope, head) in await state.GetHeadsAtAsync(now - _options.MaxOfflineHorizon, cancellationToken).ConfigureAwait(false))
            {
                tombstones += await target.PurgeTombstonesAsync(scope, head, cancellationToken).ConfigureAwait(false);
            }

            var receipts = await state.PurgeReceiptsOlderThanAsync(now - (_options.ReceiptHorizon ?? _options.MaxOfflineHorizon), cancellationToken).ConfigureAwait(false);
            var oldest = now - TimeSpan.FromTicks(Math.Max(_options.MaxOfflineHorizon.Ticks, (_options.ReceiptHorizon ?? TimeSpan.Zero).Ticks));
            await state.PruneHeadSamplesAsync(oldest, cancellationToken).ConfigureAwait(false);
            return (tombstones, receipts);
        }
    }

    // The newest head sampled at or before the cutoff: everything at or below it is at least that old.
    private static long? HeadAt(List<(DateTimeOffset At, long Head)> samples, DateTimeOffset cutoff)
    {
        long? head = null;
        foreach (var sample in samples)
        {
            if (sample.At > cutoff)
            {
                break;
            }

            head = sample.Head;
        }

        return head;
    }
}
