
namespace Bit.Bsync;

/// <summary>A bounded observation, not permission to delete keys. Scan under exclusive account ownership; include v1 and other stores.</summary>
/// <param name="Generations">Obligations including partial, retired, reader-held and quarantined generations.</param>
/// <param name="Continuation">Last generation key, or null at end. Concurrent mutation requires a fresh scan.</param>
public sealed record BsyncChunkKeyRetentionPage(IReadOnlyList<BsyncChunkKeyRetention> Generations, string? Continuation);
