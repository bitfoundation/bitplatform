namespace Bit.BlazorUI;

// A row of a BitFileManager: an item as the list draws it. One is made per item instance and kept while the item is: an
// item a provider returns again as the same instance keeps its row, its texts and its handlers; a new instance (renamed,
// changed) gets a new row.
internal sealed class _BitFileManagerRow
{
    public _BitFileManagerRow(BitFileManagerItem item)
    {
        Item = item;
        Kind = _BitFileManagerKinds.Of(item);
    }

    public BitFileManagerItem Item { get; }

    public _BitFileManagerKind Kind { get; }

    // Its place among the rows shown, from 0: the list's index, and its aria-rowindex less 2 (the header row is the first).
    public int Index { get; set; }

    // The build of the rows it was last shown by: one shown by an older build is of an item no longer there.
    public int Generation { get; set; }

    // Its Modified, Type and Size, as written for the version of the words and the formatter they were written with.
    public string? ModifiedText { get; set; }

    public string? TypeText { get; set; }

    public string? SizeText { get; set; }

    public int TextsVersion { get; set; } = -1;

    // Where it is, for a result of a search: the names of the folders from the root down to its own, for the version of the
    // folders the search knows it was written with; null while one of them is not known.
    public string? LocationText { get; set; }

    public int LocationVersion { get; set; } = -1;

    // Its icon, as the IconSelector drew it (its classes and the ligature some sets write as text), for the version of the
    // selector it was read with.
    public string? IconClass { get; set; }

    public string? IconContent { get; set; }

    public int IconVersion { get; set; } = -1;

    // What it is sorted by in a column of the app's own: the column's SortValue, or its text.
    public object? SortKey { get; set; }

    // Its place in the natural order of the names of the rows it was ranked with - the same for two rows of the same name -
    // and the ranking that gave it: a sort compares these, not the names, which a culture compares slowly where .NET is
    // interpreted (WebAssembly).
    public int NameRank { get; set; }

    public int NameRanking { get; set; } = -1;

    // The attributes of its element (the list's item), kept between the renders whose version and index are the same:
    // what is selected, the Escape claim, the handlers.
    public Dictionary<string, object>? Attributes { get; set; }

    public int AttributesVersion { get; set; } = -1;

    public int AttributesIndex { get; set; } = -1;

    // Its handlers, made once and boxed once, so a render hands the list the very same values.
    public object? OnClick { get; set; }

    public object? OnDoubleClick { get; set; }

    public object? OnKeyDown { get; set; }

    public object? OnPointerDown { get; set; }

    public EventCallback<KeyboardEventArgs> OnCellKeyDown { get; set; }

    // Whether the key the row is about to hear was pressed inside a cell the app's template draws (a field, a button), which
    // heard it first.
    public bool KeyInCell { get; set; }

    public EventCallback<MouseEventArgs> OnCheckClick { get; set; }

    public EventCallback<MouseEventArgs> OnMoreClick { get; set; }
}
