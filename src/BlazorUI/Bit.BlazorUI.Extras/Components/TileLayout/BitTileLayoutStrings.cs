namespace Bit.BlazorUI;

/// <summary>
/// The words of a <see cref="BitTileLayout{TItem}"/> of its own, beside what its sortable says (picked up, moved,
/// dropped): assign a customized instance to the layout's <see cref="BitTileLayout{TItem}.Strings"/> to translate or
/// reword them. Every property defaults to the English text.
/// </summary>
public class BitTileLayoutStrings
{
    /// <summary>The strings a layout uses when it is given none.</summary>
    internal static BitTileLayoutStrings Default { get; } = new();

    /// <summary>
    /// What the list of the tiles is called for screen readers, when the layout has no AriaLabel of its own.
    /// </summary>
    public string Tiles { get; set; } = "Tiles";

    /// <summary>
    /// Where a tile is in the grid, said after it is picked up, moved and dropped, with its row ({0}) and its column
    /// ({1}), both counted from 1 and the column from the start of the row.
    /// </summary>
    public string Place { get; set; } = "Row {0}, column {1}.";

    /// <summary>
    /// The name of a tile's resize handle (see <see cref="BitTileLayout{TItem}.Resizable"/>), with the tile's title ({0}).
    /// </summary>
    public string Resize { get; set; } = "Resize {0}";

    /// <summary>What a resize handle tells screen readers it is used with.</summary>
    public string ResizeInstructions { get; set; } = "Use the arrow keys to change the size.";

    /// <summary>
    /// What screen readers hear when a tile was resized: from the tile's title, the columns and the rows it spans.
    /// </summary>
    public Func<string, int, int, string> Size { get; set; } = (title, columns, rows) =>
        $"{title}: {columns} {(columns == 1 ? "column" : "columns")} by {rows} {(rows == 1 ? "row" : "rows")}.";
}