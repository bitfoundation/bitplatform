
namespace Bit.Bsync;

/// <summary>The aggregate of a <see cref="BsyncCoordinator"/>'s collections.</summary>
/// <param name="State">The most severe state of any collection.</param>
/// <param name="Pending">Local changes not yet accepted, in all collections.</param>
/// <param name="Conflicts">Kept conflicts, in all collections.</param>
/// <param name="Rejected">Parked rejections, in all collections.</param>
/// <param name="Detail">For <see cref="BsyncState.AttentionRequired"/>, <see cref="BsyncState.Locked"/> or <see cref="BsyncState.Offline"/>: which collections and why.</param>
/// <param name="Collections">Each collection's own status.</param>
public sealed record BsyncCoordinatorStatus(BsyncState State, int Pending, int Conflicts, int Rejected, string? Detail, IReadOnlyDictionary<string, BsyncStatus> Collections)
{
    /// <summary>No collections yet.</summary>
    public static BsyncCoordinatorStatus Empty { get; } = new(BsyncState.Starting, 0, 0, 0, null, new Dictionary<string, BsyncStatus>());

    internal bool SameAs(BsyncCoordinatorStatus other) =>
        State == other.State && Pending == other.Pending && Conflicts == other.Conflicts && Rejected == other.Rejected && Detail == other.Detail
        && Collections.Count == other.Collections.Count
        && Collections.All(kv => other.Collections.TryGetValue(kv.Key, out var o) && (kv.Value.State, kv.Value.Pending, kv.Value.Conflicts, kv.Value.Rejected, kv.Value.Detail) == (o.State, o.Pending, o.Conflicts, o.Rejected, o.Detail));
}
