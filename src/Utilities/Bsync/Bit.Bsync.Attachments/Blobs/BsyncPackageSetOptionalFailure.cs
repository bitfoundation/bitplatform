
namespace Bit.Bsync;

/// <summary>An optional child unavailable at observation/open time: incomplete or unauthorized.</summary>
public sealed record BsyncPackageSetOptionalFailure(string PackageId, string Revision, string Reason);
