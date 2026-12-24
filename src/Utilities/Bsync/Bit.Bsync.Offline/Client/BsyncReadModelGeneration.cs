
namespace Bit.Bsync;

/// <summary>An immutable, completely applied generation. SourceVersion identifies a host-captured stable snapshot, not current freshness.</summary>
/// <param name="Generation">Opaque local generation.</param>
/// <param name="SchemaVersion">Host projection schema.</param>
/// <param name="SourceVersion">Host source epoch and snapshot boundary.</param>
/// <param name="RowCount">Number of committed rows.</param>
/// <param name="CompletedAt">Activation time, not a source cursor.</param>
public sealed record BsyncReadModelGeneration(string Generation, string SchemaVersion, string SourceVersion, long RowCount, DateTimeOffset CompletedAt);
