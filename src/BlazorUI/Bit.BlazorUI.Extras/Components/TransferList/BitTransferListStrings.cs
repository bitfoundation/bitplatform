using System.Globalization;

namespace Bit.BlazorUI;

/// <summary>
/// The words of a <see cref="BitTransferList{TItem, TValue}"/>: assign a customized instance to translate or reword them.
/// Every property defaults to the English text. What an empty list says is the EmptyText of the transfer list, or
/// <see cref="BitStrings.NoItemsFound"/>.
/// </summary>
/// <remarks>
/// An item is <i>selected</i> in a list and <i>chosen</i> once it is in the second one, so a translation needs two words
/// that cannot be taken for each other.
/// </remarks>
public class BitTransferListStrings
{
    /// <summary>The strings used when none are given.</summary>
    internal static BitTransferListStrings Default { get; } = new();

    /// <summary>Fills in one of the words, the English one where this is no valid format: a stray brace in a translation is a
    /// typo, not a reason to throw.</summary>
    internal string Format(Func<BitTransferListStrings, string> format, params object?[] args)
    {
        try
        {
            return string.Format(CultureInfo.CurrentCulture, format(this), args);
        }
        catch (Exception exception) when (exception is FormatException or ArgumentNullException)
        {
            return string.Format(CultureInfo.CurrentCulture, format(Default), args);
        }
    }

    /// <summary>Said to screen readers when one item moved: its text ({0}), the list it moved to ({1}) and how many items
    /// are chosen now ({2}).</summary>
    public string ItemMovedFormat { get; set; } = "{0} moved to {1}. {2} chosen.";

    /// <summary>The count of a list of several items or none ({0}), while none of them is selected.</summary>
    public string ItemsFormat { get; set; } = "{0} items";

    /// <summary>Said to screen readers when several items moved: how many ({0}), the list they moved to ({1}) and how many
    /// items are chosen now ({2}).</summary>
    public string ItemsMovedFormat { get; set; } = "{0} items moved to {1}. {2} chosen.";

    /// <summary>The count of a list of a single item, while it is not selected. It also stands for an item with no text of
    /// its own in <see cref="ItemMovedFormat"/>.</summary>
    public string ItemText { get; set; } = "1 item";

    /// <summary>The button that moves every item to a list ({0}, its title).</summary>
    public string MoveAllFormat { get; set; } = "Move all to {0}";

    /// <summary>The button that moves the selected items to a list ({0}, its title).</summary>
    public string MoveFormat { get; set; } = "Move to {0}";

    /// <summary>The check box that selects every item of a list ({0}, its title).</summary>
    public string SelectAllFormat { get; set; } = "Select all in {0}";

    /// <summary>The count of a list while some of its items are selected: how many ({0}) of how many ({1}).</summary>
    public string SelectedFormat { get; set; } = "{0} of {1} selected";

    /// <summary>The title of the list of what can still be chosen, unless the transfer list has a SourceTitle.</summary>
    public string SourceTitle { get; set; } = "Available";

    /// <summary>The title of the list of what has been chosen, unless the transfer list has a TargetTitle.</summary>
    public string TargetTitle { get; set; } = "Chosen";
}
