namespace Bit.BlazorUI;

/// <summary>
/// A widget on a <see cref="BitDashboard"/>: one instance of a kind of the dashboard's registry (see
/// <see cref="BitDashboard.Kinds"/>), its title and its size. Two widgets of one kind are two instances. Its data is the
/// app's: the kind's template draws it from the widget.
/// </summary>
public class BitDashboardWidget
{
    /// <summary>What tells the widget apart from every other one on the dashboard.</summary>
    public string Id { get; set; } = "";

    /// <summary>The key of the widget's kind (see <see cref="BitDashboardWidgetKind.Key"/>), whose template draws it.</summary>
    public string Kind { get; set; } = "";

    /// <summary>What the widget is called: its header's title. Defaults to its kind's title.</summary>
    public string? Title { get; set; }

    /// <summary>How many columns the widget spans. Unset, its kind's.</summary>
    public int? Columns { get; set; }

    /// <summary>How many rows the widget spans. Unset, its kind's.</summary>
    public int? Rows { get; set; }

    /// <summary>
    /// Whether the widget is hidden: not shown, and kept among the widgets with its size and its place, so the catalog
    /// shows it again where it was.
    /// </summary>
    public bool Hidden { get; set; }
}