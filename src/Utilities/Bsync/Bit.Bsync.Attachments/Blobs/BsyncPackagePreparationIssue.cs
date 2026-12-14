
namespace Bit.Bsync;

/// <summary>One unavailable candidate item with its durable transfer outcome; null state means it has not been queued.</summary>
/// <param name="ItemId">Manifest item identity.</param>
/// <param name="Required">Whether the item is required, including transitive dependencies.</param>
/// <param name="TransferState">Current download job state, independent of complete-content verification.</param>
/// <param name="ErrorCode">Content-free durable transfer failure classification, or null.</param>
public sealed record BsyncPackagePreparationIssue(string ItemId, bool Required, BsyncBlobTransferState? TransferState, string? ErrorCode);
