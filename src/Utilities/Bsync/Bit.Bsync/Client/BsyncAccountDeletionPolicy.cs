
namespace Bit.Bsync;

/// <summary>Explicit treatment of local work when deleting an account.</summary>
public enum BsyncAccountDeletionPolicy
{
    /// <summary>Refuse deletion if work is pending, conflicted or rejected (default).</summary>
    PreservePending,
    /// <summary>Run the configured durable export before deleting.</summary>
    ExportPending,
    /// <summary>Explicitly discard local work.</summary>
    DiscardPending,
}
