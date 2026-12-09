namespace Bit.BlazorUI;

/// <summary>
/// The words of a <see cref="BitKanban{TItem}"/> of its own, beside what each column's sortable says (picked up, moved,
/// dropped): assign a customized instance to the board's <see cref="BitKanban{TItem}.Strings"/> to translate or reword
/// them. Every property defaults to the English text.
/// </summary>
public class BitKanbanStrings
{
    /// <summary>The strings a board uses when it is given none.</summary>
    internal static BitKanbanStrings Default { get; } = new();

    /// <summary>
    /// The count of a column with a WIP limit, with how many cards it holds ({0}) and its limit ({1}).
    /// </summary>
    public string CountWithLimit { get; set; } = "{0} / {1}";

    /// <summary>
    /// What screen readers hear of a column over its WIP limit - in its name, and when a card is dropped into it - with
    /// the column's title ({0}) and its limit ({1}).
    /// </summary>
    public string OverLimit { get; set; } = "{0} is over its limit of {1} cards.";

    /// <summary>
    /// What the list of the columns is called, when they can be reordered: screen readers hear a column moved in it.
    /// </summary>
    public string Columns { get; set; } = "Columns";

    /// <summary>The name of the button that collapses a column, with the column's title ({0}).</summary>
    public string CollapseColumn { get; set; } = "Collapse {0}";

    /// <summary>The name of the button that expands a collapsed column, with the column's title ({0}).</summary>
    public string ExpandColumn { get; set; } = "Expand {0}";

    /// <summary>
    /// What the cards of a column in a swimlane are called - screen readers hear a card dropped "in" it - with the
    /// column's title ({0}) and the swimlane's ({1}).
    /// </summary>
    public string Cell { get; set; } = "{0}, {1}";

    /// <summary>The name of the button that collapses a swimlane, with the swimlane's title ({0}).</summary>
    public string CollapseSwimlane { get; set; } = "Collapse {0}";

    /// <summary>The name of the button that expands a collapsed swimlane, with the swimlane's title ({0}).</summary>
    public string ExpandSwimlane { get; set; } = "Expand {0}";

    /// <summary>
    /// The count of a column (or a swimlane) some of whose cards the filter or the search hides, with how many it shows
    /// ({0}) and how many it holds ({1}).
    /// </summary>
    public string FilteredCount { get; set; } = "{0} of {1}";

    /// <summary>What the board's search box is called, and what it says while it is empty.</summary>
    public string SearchLabel { get; set; } = "Search cards";
}
