
namespace Bit.Bsync;

/// <summary>The body of <c>POST {prefix}/epoch</c> (O2).</summary>
/// <param name="VersionFloor">At or above every version the lost history may have issued.</param>
public sealed record BsyncAdminEpochRequest(long VersionFloor);
