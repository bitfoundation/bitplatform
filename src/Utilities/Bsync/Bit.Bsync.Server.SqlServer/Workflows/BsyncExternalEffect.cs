
namespace Bit.Bsync;

/// <summary>An immutable application effect. The receiver must deduplicate IdempotencyKey, including after lost replies.</summary>
public sealed record BsyncExternalEffect(string Scope, string CommandId, string Payload, string IdempotencyKey);
