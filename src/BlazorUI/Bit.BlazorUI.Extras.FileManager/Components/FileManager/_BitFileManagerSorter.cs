using System.Globalization;

namespace Bit.BlazorUI;

// Sorts the rows of a BitFileManager (BL-56 §9): folders first, then by the column in its direction (a built-in one, or one of
// the app's own by the values read once per row into its SortKey), then by name and, for names the culture takes as equal,
// by their characters and their ids, so two sorts of the same rows always agree. Rows whose names were ranked (NameRank) are
// compared by their ranks instead, which order them the same way.
internal sealed class _BitFileManagerSorter : IComparer<_BitFileManagerRow>
{
    private readonly BitFileManagerSort _sort;
    private readonly CompareInfo _compare;
    private readonly bool _ranked;

    public _BitFileManagerSorter(BitFileManagerSort sort, CultureInfo culture, bool ranked = false)
    {
        _sort = sort;
        _compare = culture.CompareInfo;
        _ranked = ranked;
    }

    public int Compare(_BitFileManagerRow? x, _BitFileManagerRow? y)
    {
        if (ReferenceEquals(x, y)) return 0;
        if (x is null) return -1;
        if (y is null) return 1;

        var a = x.Item;
        var b = y.Item;

        if (a.IsFolder != b.IsFolder) return a.IsFolder ? -1 : 1;

        var order = _sort.Key is not null ? CompareKeys(x.SortKey, y.SortKey) : _sort.Column switch
        {
            BitFileManagerSortColumn.Modified => Nullable.Compare(a.Modified, b.Modified),
            BitFileManagerSortColumn.Size => Nullable.Compare(a.Size, b.Size),
            BitFileManagerSortColumn.Type => _compare.Compare(x.TypeText, y.TypeText, CompareOptions.IgnoreCase),
            BitFileManagerSortColumn.Location => _compare.Compare(x.LocationText, y.LocationText, CompareOptions.IgnoreCase),
            _ => 0
        };

        // The column turns around; the names that break its ties stay from A to Z (folders, whose sizes are not known, keep
        // their order whichever way the sizes run), unless the names are the column.
        if (order != 0) return _sort.Descending ? -order : order;

        order = _ranked ? x.NameRank.CompareTo(y.NameRank) : CompareNames(a.Name, b.Name, _compare);
        if (_sort.Descending && _sort.Key is null && _sort.Column == BitFileManagerSortColumn.Name) order = -order;

        return order != 0 ? order : string.CompareOrdinal(a.Id, b.Id);
    }

    // The values of a column of the app's own: none first, then as they compare (text in natural order); values of two types
    // (a column whose SortValue returns either) keep their types apart rather than compare what cannot be.
    private int CompareKeys(object? a, object? b)
    {
        if (a is null || b is null) return a is null ? (b is null ? 0 : -1) : 1;

        if (a is string textA && b is string textB) return CompareNames(textA, textB, _compare);

        if (a.GetType() != b.GetType()) return string.CompareOrdinal(a.GetType().FullName, b.GetType().FullName);

        return a is IComparable comparable ? Math.Sign(comparable.CompareTo(b)) : 0;
    }

    // Natural order: a run of digits is compared by the number it writes ("file2" before "file10"), the rest the way the
    // culture compares text with its case ignored; equal ones by their characters, so "a" and "A" still have an order.
    internal static int CompareNames(string a, string b, CompareInfo compare)
    {
        int i = 0, j = 0;

        while (i < a.Length && j < b.Length)
        {
            var digitA = char.IsAsciiDigit(a[i]);
            var digitB = char.IsAsciiDigit(b[j]);

            if (digitA && digitB)
            {
                var startA = i;
                var startB = j;
                while (i < a.Length && char.IsAsciiDigit(a[i])) i++;
                while (j < b.Length && char.IsAsciiDigit(b[j])) j++;

                var numberA = a.AsSpan(startA, i - startA).TrimStart('0');
                var numberB = b.AsSpan(startB, j - startB).TrimStart('0');

                // The longer number is the larger one, once its leading zeros are gone; two as long compare digit by digit.
                if (numberA.Length != numberB.Length) return numberA.Length < numberB.Length ? -1 : 1;

                var digits = numberA.SequenceCompareTo(numberB);
                if (digits != 0) return digits < 0 ? -1 : 1;

                continue;
            }

            if (digitA != digitB)
            {
                // A number against text: the culture decides between their first characters, as it would in a plain sort.
                var first = compare.Compare(a.AsSpan(i, 1), b.AsSpan(j, 1), CompareOptions.IgnoreCase);
                if (first != 0) return first;

                return digitA ? -1 : 1;
            }

            var textStartA = i;
            var textStartB = j;
            while (i < a.Length && char.IsAsciiDigit(a[i]) is false) i++;
            while (j < b.Length && char.IsAsciiDigit(b[j]) is false) j++;

            // The same characters are equal in every culture: names that share a prefix or an extension (log-, .txt) are
            // only compared in the culture where they differ, which is slow where .NET is interpreted (WebAssembly).
            var textA = a.AsSpan(textStartA, i - textStartA);
            var textB = b.AsSpan(textStartB, j - textStartB);
            if (textA.SequenceEqual(textB)) continue;

            var text = compare.Compare(textA, textB, CompareOptions.IgnoreCase);
            if (text != 0) return text;
        }

        // One ran out first: the shorter comes first.
        if (i < a.Length || j < b.Length) return i < a.Length ? 1 : -1;

        return string.CompareOrdinal(a, b);
    }
}
