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
}
