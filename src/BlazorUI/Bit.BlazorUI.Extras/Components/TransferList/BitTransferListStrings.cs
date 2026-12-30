using System.Globalization;

namespace Bit.BlazorUI;

/// <summary>
/// The words of a <see cref="BitTransferList{TItem, TValue}"/>: assign a customized instance to translate or reword them.
/// Every property defaults to the English text, or to the word of <see cref="BitStrings.Current"/> where the components share
/// one. What an empty list says is the EmptyText of the transfer list, or <see cref="BitStrings.NoItemsFound"/>, and what a
/// search without a match says its NoResultsText, or <see cref="BitStrings.NoResultsFound"/>.
/// </summary>
/// <remarks>
/// An item is <i>selected</i> in a list and <i>chosen</i> once it is in the second one, so a translation needs two words
/// that cannot be taken for each other.
/// </remarks>
public class BitTransferListStrings
{
    /// <summary>The strings used when none are given.</summary>
    internal static BitTransferListStrings Default { get; } = new();

    /// <summary>Fills in one of the words, the default one where this is no valid format: a stray brace in a translation is a
    /// typo, not a reason to throw. A default that BitStrings gives and that is none either stands as it is.</summary>
    internal string Format(Func<BitTransferListStrings, string> format, params object?[] args)
    {
        return TryFormat(format(this), args) ?? TryFormat(format(Default), args) ?? format(Default);
    }

    private static string? TryFormat(string format, object?[] args)
    {
        try
        {
            return string.Format(CultureInfo.CurrentCulture, format, args);
        }
        catch (Exception exception) when (exception is FormatException or ArgumentNullException)
        {
            return null;
        }
    }

    /// <summary>The button that clears a search. Default: <see cref="BitStrings.ClearText"/>.</summary>
    public string ClearSearchText { get => field ?? BitStrings.Current.ClearText; set; }

    /// <summary>Said to screen readers when one item moved: its text ({0}), the list it moved to ({1}) and how many items
    /// are chosen now ({2}).</summary>
    public string ItemMovedFormat { get; set; } = "{0} moved to {1}. {2} chosen.";

    /// <summary>Said to screen readers when one of the chosen items changed its place: its text ({0}), the place it has now
    /// ({1}) and how many items are chosen ({2}).</summary>
    public string ItemReorderedFormat { get; set; } = "{0} moved to position {1} of {2}.";

    /// <summary>The count of a list of several items or none ({0}), while none of them is selected.</summary>
    public string ItemsFormat { get; set; } = "{0} items";

    /// <summary>Said to screen readers when several items moved: how many ({0}), the list they moved to ({1}) and how many
    /// items are chosen now ({2}).</summary>
    public string ItemsMovedFormat { get; set; } = "{0} items moved to {1}. {2} chosen.";

    /// <summary>Said to screen readers when several of the chosen items changed their place: how many ({0}), the place the
    /// first of them has now ({1}) and how many items are chosen ({2}).</summary>
    public string ItemsReorderedFormat { get; set; } = "{0} items moved, the first to position {1} of {2}.";

    /// <summary>The count of a list of a single item, while it is not selected. It also stands for an item with no text of
    /// its own in <see cref="ItemMovedFormat"/> and <see cref="ItemReorderedFormat"/>.</summary>
    public string ItemText { get; set; } = "1 item";

    /// <summary>The button that moves every item to a list ({0}, its title).</summary>
    public string MoveAllFormat { get; set; } = "Move all to {0}";

    /// <summary>The button that moves the selected chosen items one place down.</summary>
    public string MoveDownText { get; set; } = "Move down";

    /// <summary>The button that moves the selected items to a list ({0}, its title).</summary>
    public string MoveFormat { get; set; } = "Move to {0}";

    /// <summary>The button that moves the selected chosen items to the end of their list.</summary>
    public string MoveToBottomText { get; set; } = "Move to bottom";

    /// <summary>The button that moves the selected chosen items to the start of their list.</summary>
    public string MoveToTopText { get; set; } = "Move to top";

    /// <summary>The button that moves the selected chosen items one place up.</summary>
    public string MoveUpText { get; set; } = "Move up";

    /// <summary>The name and the placeholder of the search box of a list ({0}, its title).</summary>
    public string SearchFormat { get; set; } = "Search in {0}";

    /// <summary>Said to screen readers when a search matched several items: how many ({0}). Default:
    /// <see cref="BitStrings.SearchResultsFormat"/>.</summary>
    public string SearchResultsFormat { get => field ?? BitStrings.Current.SearchResultsFormat; set; }

    /// <summary>Said to screen readers when a search matched a single item. Default:
    /// <see cref="BitStrings.OneSearchResult"/>.</summary>
    public string SearchResultText { get => field ?? BitStrings.Current.OneSearchResult; set; }

    /// <summary>The check box that selects every item of a list ({0}, its title).</summary>
    public string SelectAllFormat { get; set; } = "Select all in {0}";

    /// <summary>The count of a list while some of its items are selected: how many ({0}) of how many ({1}).</summary>
    public string SelectedFormat { get; set; } = "{0} of {1} selected";

    /// <summary>The count of a list while a search hides some of its selected items: how many are selected ({0}) of how many
    /// ({1}), and how many of the selected ones are not shown ({2}).</summary>
    public string SelectedHiddenFormat { get; set; } = "{0} of {1} selected, {2} not shown";

    /// <summary>The title of the list of what can still be chosen, unless the transfer list has a SourceTitle.</summary>
    public string SourceTitle { get; set; } = "Available";

    /// <summary>The title of the list of what has been chosen, unless the transfer list has a TargetTitle.</summary>
    public string TargetTitle { get; set; } = "Chosen";
}
