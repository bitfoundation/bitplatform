
namespace Bit.Bsync;

/// <summary>A sealed current-state capture boundary. It is not an immutable business-event history.</summary>
public sealed record BsyncChangeTrackingBatch(Guid Id, long? LowerVersion, long UpperVersion, bool InitialSnapshot,
    IReadOnlyList<BsyncChangeTrackingSourceKey> Keys);
