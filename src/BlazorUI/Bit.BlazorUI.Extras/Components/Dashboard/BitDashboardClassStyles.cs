namespace Bit.BlazorUI;

public class BitDashboardClassStyles
{
    /// <summary>
    /// Custom CSS classes/styles for the root element of the BitDashboard.
    /// </summary>
    public string? Root { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the bar above the widgets that holds the edit toggle of the BitDashboard.
    /// </summary>
    public string? Toolbar { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for every widget of the BitDashboard.
    /// </summary>
    public string? Widget { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the header of every widget of the BitDashboard.
    /// </summary>
    public string? Header { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the title of every widget of the BitDashboard.
    /// </summary>
    public string? Title { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the actions in the header of every widget of the BitDashboard.
    /// </summary>
    public string? Actions { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the hide and remove buttons of every widget of the BitDashboard, while it is customized.
    /// The buttons are drawn again when the dashboard is given another Classes or Styles object, not when this one is
    /// changed in place.
    /// </summary>
    public string? ActionButton { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the content of every widget of the BitDashboard.
    /// </summary>
    public string? Content { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for what an empty BitDashboard shows.
    /// </summary>
    public string? Empty { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the content of the catalog panel of the BitDashboard (its hidden widgets and the kinds
    /// to add).
    /// </summary>
    public string? Catalog { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for every entry of the catalog of the BitDashboard: a hidden widget, or a kind to add.
    /// </summary>
    public string? CatalogItem { get; set; }
}