namespace Bit.BlazorUI;

/// <summary>
/// How a <see cref="BitFileManager"/> sorts the items of a folder: by a column, in one direction. Folders come first
/// either way.
/// </summary>
/// <param name="Column">What the items are sorted by, unless a <see cref="Key"/> names one of the app's columns.</param>
/// <param name="Descending">Whether the largest, the latest or the last in the alphabet comes first.</param>
public readonly record struct BitFileManagerSort(BitFileManagerSortColumn Column, bool Descending = false)
{
    /// <summary>
    /// The <see cref="BitFileManagerColumn.Key"/> of one of the app's <see cref="BitFileManager.Columns"/> the items are
    /// sorted by, in place of the <see cref="Column"/>; null for a built-in column. A key no column has sorts by name.
    /// </summary>
    public string? Key { get; init; }

    /// <summary>
    /// Sorts by one of the app's columns, the one whose <see cref="BitFileManagerColumn.Key"/> is the given one.
    /// </summary>
    public static BitFileManagerSort ByKey(string key, bool descending = false) => new(BitFileManagerSortColumn.Name, descending) { Key = key };
}
