namespace Bit.Bsync;

/// <summary>A conditional change; null payload deletes. Null expected revision requires absence.</summary>
/// <param name="Key">Record key.</param>
/// <param name="ExpectedRevision">Observed revision, or null for an absent record.</param>
/// <param name="Payload">New payload, or null to delete.</param>
/// <param name="ExpiresAtUnixMilliseconds">New optional expiration.</param>
public sealed record BsyncOrchestrationMutation(string Key, string? ExpectedRevision, string? Payload, long? ExpiresAtUnixMilliseconds = null);
