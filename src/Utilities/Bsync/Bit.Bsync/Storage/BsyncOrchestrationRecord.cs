namespace Bit.Bsync;

/// <summary>A versioned orchestration record. Payload schemas are owned and versioned by their feature.</summary>
/// <param name="Key">ASCII ordinal key.</param>
/// <param name="Revision">Opaque compare-and-write token; never reused, including after deletion.</param>
/// <param name="Payload">Opaque feature data, normally source-generated JSON. Do not store credentials.</param>
/// <param name="ExpiresAtUnixMilliseconds">Optional UTC expiration used by execution fences.</param>
public sealed record BsyncOrchestrationRecord(string Key, string Revision, string Payload, long? ExpiresAtUnixMilliseconds = null);
