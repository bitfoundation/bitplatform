namespace Bit.BlazorUI;

/// <summary>
/// The JSON element a view built what it draws from, so it builds it again only for another element.
/// </summary>
/// <remarks>
/// Blazor takes a <see cref="JsonElement"/> parameter for changed on every render of the parent, and a streamed value is a
/// new element on every frame, so a view that reads its element once per element - rather than once per render - asks
/// this whether the element it is handed is the one it read last.
/// </remarks>
internal struct BitAiBuiltFrom
{
    private JsonElement _element;
    private JsonValueKind _kind;
    private bool _set;

    /// <summary>
    /// Whether <paramref name="element"/> is the element last remembered.
    /// </summary>
    /// <remarks>
    /// <see cref="JsonElement"/> defines no equality of its own - its static <c>DeepEquals</c> walks the contents - so
    /// <c>Equals</c> falls to <c>ValueType.Equals</c>, which compares the two private fields of the struct, the document
    /// and the index into it: the same element of the same document, which is what is wanted, since a document never
    /// changes once parsed. The kinds are compared first, which settles the default element and an element of another
    /// kind without it. The kind remembered is the one read then, as the document may have been disposed of since.
    /// </remarks>
    /// <param name="element">The element the view is handed.</param>
    /// <returns><see langword="true"/> when it is the element remembered.</returns>
    public readonly bool Matches(JsonElement element)
    {
        if (_set is false) return false;

        var kind = element.ValueKind;

        if (kind != _kind) return false;
        if (kind is JsonValueKind.Undefined) return true;

        return element.Equals(_element);
    }

    /// <summary>
    /// Remembers <paramref name="element"/> as the one the view built from.
    /// </summary>
    /// <param name="element">The element.</param>
    public void Remember(JsonElement element)
    {
        _element = element;
        _kind = element.ValueKind;
        _set = true;
    }
}
