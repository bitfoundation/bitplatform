using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace Bit.Bsync;

/// <summary>
/// The deep-clone function of <see cref="BsyncDocumentCloner.Json{T}"/>. It keeps its JSON metadata, so an engine given
/// this cloner can also compare documents' contents (an own write is recognized by timestamp and content).
/// </summary>
/// <typeparam name="T">The document type.</typeparam>
internal sealed class BsyncJsonCloner<T>(JsonTypeInfo<T> typeInfo)
    where T : class
{
    /// <summary>The source-generated JSON metadata of <typeparamref name="T"/>.</summary>
    public JsonTypeInfo<T> TypeInfo { get; } = typeInfo;

    /// <summary>Returns a deep copy of <paramref name="document"/> through JSON.</summary>
    public T Clone(T document)
    {
        // The JSON goes through a buffer and writer reused per thread: a clone allocates only the new document (D9).
        var buffer = BsyncScratchJson.Write(document, TypeInfo);
        var clone = JsonSerializer.Deserialize(buffer.WrittenSpan, TypeInfo)
            ?? throw new InvalidOperationException($"Failed to clone document of type {typeof(T).Name}.");
        BsyncScratchJson.Release(buffer);
        return clone;
    }

    /// <summary>
    /// The content comparison of <paramref name="cloner"/> when it was made by <see cref="BsyncDocumentCloner.Json{T}"/>,
    /// otherwise <see langword="null"/>.
    /// </summary>
    public static Func<T, T, bool>? ContentComparer(Func<T, T> cloner) =>
        cloner.Target is BsyncJsonCloner<T> json ? ContentComparer(json.TypeInfo) : null;

    /// <summary>Whether two documents serialize to the same JSON with <paramref name="typeInfo"/> (nothing is ignored).</summary>
    public static Func<T, T, bool> ContentComparer(JsonTypeInfo<T> typeInfo) => (a, b) => SameContent(a, b, typeInfo);

    private static bool SameContent(T a, T b, JsonTypeInfo<T> typeInfo)
    {
        var first = BsyncScratchJson.Write(a, typeInfo);
        var second = BsyncScratchJson.Write(b, typeInfo);
        var same = first.WrittenSpan.SequenceEqual(second.WrittenSpan);
        BsyncScratchJson.Release(second);
        BsyncScratchJson.Release(first);
        return same;
    }
}
