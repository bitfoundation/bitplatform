
namespace Bit.Bsync;

/// <summary>One retained generation's key obligation. A null key means legacy/unknown: retain all potentially used keys.</summary>
/// <param name="Generation">Opaque immutable generation.</param>
/// <param name="Sha256">Logical plaintext identity.</param>
/// <param name="Key">Known key reference, or null when the generation predates the retention journal.</param>
public sealed record BsyncChunkKeyRetention(string Generation, string Sha256, BsyncLocalKeyReference? Key);
