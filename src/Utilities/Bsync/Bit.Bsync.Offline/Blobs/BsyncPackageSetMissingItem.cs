
namespace Bit.Bsync;

/// <summary>Missing required content in one child; identities are separate fields to avoid delimiter ambiguity.</summary>
public sealed record BsyncPackageSetMissingItem(string PackageId, string ItemId, string Sha256, long Size);
