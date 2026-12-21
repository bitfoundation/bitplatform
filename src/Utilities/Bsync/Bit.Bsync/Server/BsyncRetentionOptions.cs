namespace Bit.Bsync;

/// <summary>Retention policy (task D5, F18).</summary>
public sealed class BsyncRetentionOptions
{
    /// <summary>
    /// The longest time a replica may stay offline and still continue incrementally. Tombstones older than this are purged
    /// (a replica offline longer resets with reason <c>expired</c>). Default 45 days.
    /// </summary>
    public TimeSpan MaxOfflineHorizon { get; set; } = TimeSpan.FromDays(45);

    /// <summary>
    /// How long receipts are kept. Must be at least <see cref="MaxOfflineHorizon"/>: a replica that resends an accepted
    /// write after its receipt is gone gets a conflict for its own write. Default: <see cref="MaxOfflineHorizon"/>.
    /// </summary>
    public TimeSpan? ReceiptHorizon { get; set; }

    /// <summary>How often feed heads are sampled and purges run. Default one hour.</summary>
    public TimeSpan Interval { get; set; } = TimeSpan.FromHours(1);

    /// <summary>The authorities to purge (in addition to those registered as <see cref="IBsyncRetentionTarget"/> services).</summary>
    public IList<IBsyncRetentionTarget> Targets { get; } = [];

    /// <summary>
    /// How long replica acknowledgements are kept in <see cref="ReplicaAudits"/> (task H). Replica ids come from clients,
    /// so without a horizon a caller can grow the audit by one row per completed pull. Default 400 days. Set it to as long
    /// as you must prove which revision a device had; <see langword="null"/> keeps the listed audits forever (or list
    /// no audit in <see cref="ReplicaAudits"/>).
    /// </summary>
    public TimeSpan? ReplicaAuditHorizon { get; set; } = TimeSpan.FromDays(400);

    /// <summary>The replica audits to purge after <see cref="ReplicaAuditHorizon"/> (the endpoints' <c>ReplicaAudit</c>).</summary>
    public IList<IBsyncReplicaAudit> ReplicaAudits { get; } = [];

    /// <summary>Time source (tests).</summary>
    public TimeProvider TimeProvider { get; set; } = TimeProvider.System;

    /// <summary>Returns the problems with these options, or an empty list.</summary>
    public IReadOnlyList<string> Validate()
    {
        var problems = new List<string>();
        if (MaxOfflineHorizon <= TimeSpan.Zero)
        {
            problems.Add("MaxOfflineHorizon must be positive.");
        }

        if (ReceiptHorizon is { } receipts && receipts < MaxOfflineHorizon)
        {
            problems.Add(
                $"ReceiptHorizon ({receipts.TotalDays:0.##} days) is shorter than MaxOfflineHorizon ({MaxOfflineHorizon.TotalDays:0.##} days). " +
                "A replica offline longer than the receipt horizon would get conflicts for its own accepted writes. Keep receipts at least as long as replicas may stay offline.");
        }

        if (Interval <= TimeSpan.Zero)
        {
            problems.Add("Interval must be positive.");
        }

        if (ReplicaAuditHorizon is { } audits && audits <= TimeSpan.Zero)
        {
            problems.Add("ReplicaAuditHorizon must be positive.");
        }

        return problems;
    }
}
