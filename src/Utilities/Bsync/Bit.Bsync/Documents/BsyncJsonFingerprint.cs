using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace Bit.Bsync;

/// <summary>
/// The function returned by <see cref="BsyncDocumentCloner.JsonFingerprint{T}"/>. The in-memory server recognizes it and takes its
/// JSON metadata to fingerprint operations over canonical JSON (protocol §4).
/// </summary>
internal sealed class BsyncJsonFingerprint<T>(JsonTypeInfo<T> typeInfo)
    where T : class
{
    /// <summary>The metadata the fingerprint text is written with.</summary>
    public JsonTypeInfo<T> TypeInfo => typeInfo;

    public string Compute(T document) => JsonSerializer.Serialize(document, typeInfo);
}
