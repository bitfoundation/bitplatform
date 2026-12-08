
namespace Bit.Bsync;

/// <summary>Durable progress; an interrupted rebuild remains visible and does not replace Active.</summary>
/// <param name="FormatVersion">Library metadata format.</param>
/// <param name="Active">Last complete generation, possibly stale.</param>
/// <param name="BuildingGeneration">Incomplete generation, if any.</param>
/// <param name="AppliedRows">Rows durably committed to the incomplete generation.</param>
public sealed record BsyncReadModelStatus(int FormatVersion, BsyncReadModelGeneration? Active, string? BuildingGeneration, long AppliedRows);
