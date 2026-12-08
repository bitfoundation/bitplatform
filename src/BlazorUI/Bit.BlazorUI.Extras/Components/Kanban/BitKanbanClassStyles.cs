namespace Bit.BlazorUI;

public class BitKanbanClassStyles
{
    /// <summary>
    /// Custom CSS classes/styles for the root element of the BitKanban.
    /// </summary>
    public string? Root { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for every column of the BitKanban.
    /// </summary>
    public string? Column { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for a column of the BitKanban over its WIP limit.
    /// </summary>
    public string? OverLimit { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for a collapsed column of the BitKanban.
    /// </summary>
    public string? Collapsed { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the button that collapses and expands a column of the BitKanban.
    /// </summary>
    public string? Toggle { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the header of every column of the BitKanban.
    /// </summary>
    public string? Header { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the title of every column of the BitKanban.
    /// </summary>
    public string? Title { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the count of cards in every column's header of the BitKanban.
    /// </summary>
    public string? Count { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the list of cards of every column of the BitKanban.
    /// </summary>
    public string? List { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for every card of the BitKanban.
    /// </summary>
    public string? Item { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for what an empty column of the BitKanban shows.
    /// </summary>
    public string? Empty { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the footer of every column of the BitKanban.
    /// </summary>
    public string? Footer { get; set; }
}
