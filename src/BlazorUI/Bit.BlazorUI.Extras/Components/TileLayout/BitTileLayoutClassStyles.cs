namespace Bit.BlazorUI;

public class BitTileLayoutClassStyles
{
    /// <summary>
    /// Custom CSS classes/styles for the root element of the BitTileLayout.
    /// </summary>
    public string? Root { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the grid the tiles of the BitTileLayout are laid out in.
    /// </summary>
    public string? Grid { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for every tile of the BitTileLayout.
    /// </summary>
    public string? Tile { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the header of every tile of the BitTileLayout, which it is moved by.
    /// </summary>
    public string? Header { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the title of every tile of the BitTileLayout.
    /// </summary>
    public string? Title { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the content of every tile of the BitTileLayout.
    /// </summary>
    public string? Content { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the resize handle of every tile of the BitTileLayout.
    /// </summary>
    public string? ResizeHandle { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for what an empty BitTileLayout shows.
    /// </summary>
    public string? Empty { get; set; }
}