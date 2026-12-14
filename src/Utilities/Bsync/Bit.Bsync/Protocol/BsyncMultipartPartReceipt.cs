
namespace Bit.Bsync;

/// <summary>One service-confirmed part receipt. ETag is opaque and is never a full-object SHA-256.</summary>
public sealed record BsyncMultipartPartReceipt(int Number, long Offset, int Length, string Receipt);
