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
}