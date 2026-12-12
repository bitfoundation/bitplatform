using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace Bit.Bsync;

/// <summary>
/// The function returned by <see cref="BsyncDocumentCloner.JsonFingerprint{T}"/>. The in-memory server recognizes it and hashes
/// the JSON bytes directly instead of building the text (D9); the digest is the same.
/// </summary>
internal sealed class BsyncJsonFingerprint<T>(JsonTypeInfo<T> typeInfo)
    where T : class
{
    public string Compute(T document) => JsonSerializer.Serialize(document, typeInfo);

    /// <summary>Appends the UTF-8 JSON of <paramref name="document"/> (the bytes of <see cref="Compute"/>'s text) to <paramref name="hash"/>.</summary>
    public void AppendTo(System.Security.Cryptography.IncrementalHash hash, T document)
    {
        var buffer = BsyncScratchJson.Write(document, typeInfo);
        hash.AppendData(buffer.WrittenSpan);
        BsyncScratchJson.Release(buffer);
    }
}
