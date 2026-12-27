namespace Bit.BlazorUI;

public class BitFilterBuilderClassStyles
{
    /// <summary>
    /// Custom CSS classes/styles for the root element of the BitFilterBuilder.
    /// </summary>
    public string? Root { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for every group of the BitFilterBuilder, the outermost one included.
    /// </summary>
    public string? Group { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the header of every group of the BitFilterBuilder: its logic picker and its buttons.
    /// </summary>
    public string? GroupHeader { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the picker of whether a group matches all or any of its parts, with the words around it.
    /// </summary>
    public string? Logic { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the button of the BitFilterBuilder that opens the menu of its presets.
    /// </summary>
    public string? Presets { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for every condition of the BitFilterBuilder.
    /// </summary>
    public string? Condition { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the field picker of every condition of the BitFilterBuilder.
    /// </summary>
    public string? Field { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the operator picker of every condition of the BitFilterBuilder.
    /// </summary>
    public string? Operator { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the part of every condition of the BitFilterBuilder that holds its value's editors.
    /// </summary>
    public string? Value { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the buttons of the BitFilterBuilder that add a condition or a group.
    /// </summary>
    public string? AddButton { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the buttons of the BitFilterBuilder that remove a condition or a group.
    /// </summary>
    public string? RemoveButton { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for what a BitFilterBuilder with no conditions shows.
    /// </summary>
    public string? Empty { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the sentence of the filter under the BitFilterBuilder.
    /// </summary>
    public string? Summary { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the message of a problem of the BitFilterBuilder.
    /// </summary>
    public string? Issue { get; set; }
}
