namespace Bit.BlazorUI;

/// <summary>
/// A column of the details view of a <see cref="BitFileManager"/>: one of the built-in ones (<see cref="Name"/>,
/// <see cref="Modified"/>, <see cref="Type"/>, <see cref="Size"/>, and <see cref="Location"/> in a search), or one of the app's own, which shows a
/// <see cref="Value"/> or a <see cref="Template"/> of each item.
/// </summary>
/// <remarks>
/// The file manager's <see cref="BitFileManager.Columns"/> are the columns it shows, in their order: to add a column to
/// the built-in ones, list them too (<c>[BitFileManagerColumn.Name, owner, BitFileManagerColumn.Size]</c>). The name is
/// the one to keep: it is the column the rows are read by.
/// </remarks>
public sealed class BitFileManagerColumn
{
    /// <summary>
    /// The built-in column of the names, each beside the icon of its kind.
    /// </summary>
    public static BitFileManagerColumn Name { get; } = new(BitFileManagerSortColumn.Name, "minmax(0, 1fr)");

    /// <summary>
    /// The built-in column of when each item was last changed. A narrow file manager leaves it out.
    /// </summary>
    public static BitFileManagerColumn Modified { get; } = new(BitFileManagerSortColumn.Modified, "minmax(8rem, 11rem)");

    /// <summary>
    /// The built-in column of the type of each item ("Image", "PDF document"). A narrow file manager leaves it out.
    /// </summary>
    public static BitFileManagerColumn Type { get; } = new(BitFileManagerSortColumn.Type, "minmax(6rem, 9rem)");

    /// <summary>
    /// The built-in column of the size of each file.
    /// </summary>
    public static BitFileManagerColumn Size { get; } = new(BitFileManagerSortColumn.Size, "minmax(4.5rem, 6rem)");

    /// <summary>
    /// The built-in column of the folder each item is in, shown only while the file manager shows the results of a search,
    /// which come from the folder shown and every folder in it. Without it among the columns, a search shows it after the
    /// names; list it to put it elsewhere.
    /// </summary>
    public static BitFileManagerColumn Location { get; } = new(BitFileManagerSortColumn.Location, "minmax(6rem, 14rem)");

    /// <summary>
    /// A column of the app's own.
    /// </summary>
    public BitFileManagerColumn() { }

    private BitFileManagerColumn(BitFileManagerSortColumn builtIn, string width)
    {
        BuiltIn = builtIn;
        Width = width;
    }



    /// <summary>
    /// The built-in column this is, or null for one of the app's own.
    /// </summary>
    internal BitFileManagerSortColumn? BuiltIn { get; }

    /// <summary>
    /// The CSS class of the column's header and of each of its cells.
    /// </summary>
    public string? Class { get; init; }

    /// <summary>
    /// The name of the column in the file manager's <see cref="BitFileManager.Sort"/> (<see cref="BitFileManagerSort.Key"/>),
    /// which keeps a sort by it across renders and in the app's binding. Without one, the <see cref="Title"/> names it.
    /// </summary>
    public string? Key { get; init; }

    /// <summary>
    /// What the column sorts by: the value of each item, compared with the others' (a number, a date, a string). Items whose
    /// value is null come first. Without it, a column with a <see cref="Value"/> sorts by that text, and one with a
    /// <see cref="Template"/> alone does not sort.
    /// </summary>
    public Func<BitFileManagerItem, IComparable?>? SortValue { get; init; }

    /// <summary>
    /// What each cell of the column shows, in place of its <see cref="Value"/>.
    /// </summary>
    public RenderFragment<BitFileManagerItem>? Template { get; init; }

    /// <summary>
    /// The header of the column.
    /// </summary>
    public string? Title { get; init; }

    /// <summary>
    /// The text each cell of the column shows: the value of the item, written for the user.
    /// </summary>
    public Func<BitFileManagerItem, string?>? Value { get; init; }

    /// <summary>
    /// How wide the column is, as a track of a CSS grid: a length (<c>8rem</c>), a share of what is left (<c>1fr</c>) or a
    /// range (<c>minmax(6rem, 10rem)</c>).
    /// <br />
    /// The default value is <strong>null</strong>, which is <c>minmax(6rem, 10rem)</c> for a column of the app's own.
    /// </summary>
    public string? Width { get; init; }



    // The name a sort by the column goes by.
    internal string? SortKey => BuiltIn is null ? Key ?? Title : null;

    // Whether the column's header sorts by it.
    internal bool Sortable => BuiltIn is not null || (SortKey is not null && (SortValue is not null || Value is not null));
}
