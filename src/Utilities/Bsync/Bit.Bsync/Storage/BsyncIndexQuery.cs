
namespace Bit.Bsync;

/// <summary>
/// A range of one index, in ascending or descending order (equal keys by id, in the same direction). Bounds are encoded
/// keys; build queries with <see cref="BsyncIndex{TDocument, TValue}"/>.
/// </summary>
/// <param name="Index">The index.</param>
/// <param name="Lower">The lower bound, or <see langword="null"/> for none.</param>
/// <param name="LowerExclusive">Whether the lower bound itself is excluded.</param>
/// <param name="Upper">The upper bound, or <see langword="null"/> for none.</param>
/// <param name="UpperExclusive">Whether the upper bound itself is excluded.</param>
/// <param name="IsDescending">Whether the order is descending.</param>
public sealed record BsyncIndexQuery<TDocument>(
    BsyncIndex<TDocument> Index,
    string? Lower,
    bool LowerExclusive,
    string? Upper,
    bool UpperExclusive,
    bool IsDescending)
    where TDocument : class, IBsyncEntity
{
    /// <summary>The same range in descending order.</summary>
    public BsyncIndexQuery<TDocument> Descending() => this with { IsDescending = true };

    /// <summary>Whether <paramref name="key"/> is within the range.</summary>
    public bool Contains(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (Lower is not null)
        {
            var c = string.CompareOrdinal(key, Lower);
            if (c < 0 || (c == 0 && LowerExclusive))
            {
                return false;
            }
        }

        if (Upper is not null)
        {
            var c = string.CompareOrdinal(key, Upper);
            if (c > 0 || (c == 0 && UpperExclusive))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Compares two entries in this query's order (key, then id; reversed when descending).</summary>
    public int Compare(BsyncIndexCursor a, BsyncIndexCursor b)
    {
        var c = string.CompareOrdinal(a.Key, b.Key);
        if (c == 0)
        {
            c = string.CompareOrdinal(a.Id, b.Id);
        }

        return IsDescending ? -c : c;
    }
}
