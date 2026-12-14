namespace Bit.BlazorUI;

/// <summary>
/// The words of a <see cref="BitDashboard"/>, its own and its tile layout's (<see cref="TileLayout"/>): assign a customized instance to the dashboard's <see cref="BitDashboard.Strings"/> to translate or reword
/// them. Every property defaults to the English text.
/// </summary>
public class BitDashboardStrings
{
    /// <summary>The strings a dashboard uses when it is given none.</summary>
    internal static BitDashboardStrings Default { get; } = new();

    /// <summary>
    /// The words of the dashboard's tile layout (a resize handle's name, its instructions, the size and the place of a
    /// widget a screen reader is told), to translate or reword them. Without it, the layout's own English ones.
    /// </summary>
    public BitTileLayoutStrings? TileLayout { get; set; }

    /// <summary>What the list of the widgets is called for screen readers, when the dashboard has no AriaLabel of its own.</summary>
    public string Widgets { get; set; } = "Widgets";

    /// <summary>What the edit toggle (see <see cref="BitDashboard.EditToggle"/>) says while the dashboard is still.</summary>
    public string Edit { get; set; } = "Customize";

    /// <summary>What the edit toggle says while the dashboard is being customized.</summary>
    public string Done { get; set; } = "Done";

    /// <summary>The name of a widget's hide button, with the widget's title ({0}).</summary>
    public string Hide { get; set; } = "Hide {0}";

    /// <summary>The name of a widget's remove button, with the widget's title ({0}).</summary>
    public string Remove { get; set; } = "Remove {0}";

    /// <summary>What screen readers hear when a widget was hidden, with its title ({0}).</summary>
    public string WidgetHidden { get; set; } = "{0} hidden.";

    /// <summary>What screen readers hear when a widget was removed, with its title ({0}).</summary>
    public string WidgetRemoved { get; set; } = "{0} removed.";

    /// <summary>
    /// What the button that opens the catalog says (beside the edit toggle, while the dashboard is customized), and the
    /// catalog's title.
    /// </summary>
    public string Catalog { get; set; } = "Add widgets";

    /// <summary>The heading of the hidden widgets in the catalog.</summary>
    public string HiddenWidgets { get; set; } = "Hidden widgets";

    /// <summary>The heading of the kinds of widget in the catalog.</summary>
    public string WidgetKinds { get; set; } = "Widgets to add";

    /// <summary>What a hidden widget's button in the catalog says.</summary>
    public string Show { get; set; } = "Show";

    /// <summary>The name of a hidden widget's button in the catalog, with the widget's title ({0}).</summary>
    public string ShowWidget { get; set; } = "Show {0}";

    /// <summary>What a kind's button in the catalog says.</summary>
    public string Add { get; set; } = "Add";

    /// <summary>The name of a kind's button in the catalog, with the kind's title ({0}).</summary>
    public string AddWidget { get; set; } = "Add {0}";

    /// <summary>What screen readers hear when a hidden widget was shown again, with its title ({0}).</summary>
    public string WidgetShown { get; set; } = "{0} shown.";

    /// <summary>What screen readers hear when a widget was added, with its title ({0}).</summary>
    public string WidgetAdded { get; set; } = "{0} added.";

    /// <summary>What the catalog says when the registry has no kinds and no widget is hidden.</summary>
    public string NothingToAdd { get; set; } = "There are no widgets to add.";
}