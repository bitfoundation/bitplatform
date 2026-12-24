namespace Bit.BlazorUI;

/// <summary>
/// How a <see cref="BitFileManager"/> sorts the items of a folder: by a column, in one direction. Folders come first
/// either way.
/// </summary>
/// <param name="Column">What the items are sorted by.</param>
/// <param name="Descending">Whether the largest, the latest or the last in the alphabet comes first.</param>
public readonly record struct BitFileManagerSort(BitFileManagerSortColumn Column, bool Descending = false);
