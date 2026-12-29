namespace Bit.BlazorUI;

public class BitTransferListClassStyles
{
    /// <summary>
    /// Custom CSS classes/styles for the root element of the BitTransferList.
    /// </summary>
    public string? Root { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the label of the BitTransferList.
    /// </summary>
    public string? Label { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the element that lays out the two panels and the buttons between them.
    /// </summary>
    public string? Body { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for each of the two panels: a list with its header and its footer.
    /// </summary>
    public string? Panel { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the header of each panel.
    /// </summary>
    public string? Header { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the check box that selects every item of a list.
    /// </summary>
    public BitCheckboxClassStyles? SelectAll { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the title of each list.
    /// </summary>
    public string? Title { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the count of each list.
    /// </summary>
    public string? Count { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the search box over each list.
    /// </summary>
    public BitSearchBoxClassStyles? SearchBox { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the two lists and the parts of their items.
    /// </summary>
    public BitListBoxClassStyles? ListBox { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for what a list shows when a search matched none of its items.
    /// </summary>
    public string? NoResults { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the footer of each panel.
    /// </summary>
    public string? Footer { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the element that holds the move buttons.
    /// </summary>
    public string? Actions { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for each of the move buttons.
    /// </summary>
    public BitButtonClassStyles? MoveButton { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the element that holds the buttons that order the chosen items.
    /// </summary>
    public string? OrderActions { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for each of the buttons that order the chosen items.
    /// </summary>
    public BitButtonClassStyles? OrderButton { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the error message of the BitTransferList.
    /// </summary>
    public string? ErrorMessage { get; set; }
}
