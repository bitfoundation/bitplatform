using System.Runtime.InteropServices;

namespace Bit.BlazorUI;

/// <summary>
/// The @key values of the items a list renders. Blazor throws over two siblings of the same key, and the data of a list
/// may well hold an item twice: with one added at the top while the list is read page by page, the next page starts with
/// the last item of the page before. So the first item of a key carries it, and each later one a key of its own.
/// </summary>
internal sealed class BitItemKeys
{
    private readonly Dictionary<object, int> _counts = [];

    /// <summary>
    /// Starts over, before the items are rendered again.
    /// </summary>
    internal void Clear() => _counts.Clear();

    /// <summary>
    /// The key to render the next item with. A null key stays null.
    /// </summary>
    internal object? Next(object? key)
    {
        if (key is null) return null;

        ref var count = ref CollectionsMarshal.GetValueRefOrAddDefault(_counts, key, out _);

        return count++ == 0 ? key : new RepeatedKey(key, count);
    }

    private sealed record RepeatedKey(object Key, int Occurrence);
}
