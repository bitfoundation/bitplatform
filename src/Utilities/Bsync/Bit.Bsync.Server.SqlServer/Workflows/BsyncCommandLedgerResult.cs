
namespace Bit.Bsync;

/// <summary>Durable command outcome. Expired results retain immutable identities and cannot execute again.</summary>
public sealed record BsyncCommandLedgerResult(bool Replayed, bool ResultExpired, string? Result);
