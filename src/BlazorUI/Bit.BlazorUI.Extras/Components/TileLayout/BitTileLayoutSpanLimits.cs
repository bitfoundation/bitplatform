namespace Bit.BlazorUI;

/// <summary>
/// The sizes a tile of a <see cref="BitTileLayout{TItem}"/> may be resized to (see
/// <see cref="BitTileLayout{TItem}.SpanLimits"/>): its fewest and most columns and rows.
/// </summary>
public class BitTileLayoutSpanLimits
{
    /// <summary>The fewest columns the tile spans. Defaults to 1.</summary>
    public int MinColumns { get; set; } = 1;

    /// <summary>The most columns the tile spans; never more than the grid's. Unset, the grid's.</summary>
    public int? MaxColumns { get; set; }

    /// <summary>The fewest rows the tile spans. Defaults to 1.</summary>
    public int MinRows { get; set; } = 1;

    /// <summary>The most rows the tile spans. Unset, as many as it is given.</summary>
    public int? MaxRows { get; set; }
}