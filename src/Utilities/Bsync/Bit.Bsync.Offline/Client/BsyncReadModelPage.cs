
namespace Bit.Bsync;

/// <summary>One bounded immutable-generation page. Pass Continuation to the same snapshot only.</summary>
/// <param name="Rows">Derived rows in opaque, deterministic key order.</param>
/// <param name="Continuation">Opaque continuation; null when enumeration is complete.</param>
public sealed record BsyncReadModelPage(IReadOnlyList<BsyncReadModelRow> Rows, string? Continuation);
