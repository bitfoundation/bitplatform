
namespace Bit.Bsync;

/// <summary>The body of <c>POST {prefix}/epoch</c> (O2).</summary>
/// <param name="VersionFloor">
/// At or above every version the lost history may have issued. Required: a body without <c>versionFloor</c> is answered
/// 400, since continuing from the restored sequence could reuse versions (protocol section 6.1).
/// </param>
public sealed record BsyncAdminEpochRequest([property: System.Text.Json.Serialization.JsonRequired] long VersionFloor);
