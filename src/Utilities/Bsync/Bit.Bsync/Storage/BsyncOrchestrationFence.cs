namespace Bit.Bsync;

/// <summary>A commit must find this lease payload and an expiration strictly later than the store's current UTC time.</summary>
/// <param name="Key">Lease record key.</param>
/// <param name="Token">Unique ownership generation, stored as the lease payload.</param>
public sealed record BsyncOrchestrationFence(string Key, string Token);
