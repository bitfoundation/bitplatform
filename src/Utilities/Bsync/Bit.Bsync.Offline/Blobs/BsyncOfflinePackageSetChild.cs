using System.Text.Json.Serialization;

namespace Bit.Bsync;

/// <summary>An exact child package revision and its canonical manifest SHA-256.</summary>
public sealed record BsyncOfflinePackageSetChild(string PackageId, string Revision, string ManifestSha256)
{
    /// <summary>Schema 2 only: missing content or revoked access does not block required-child activation.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Optional { get; init; }
}
