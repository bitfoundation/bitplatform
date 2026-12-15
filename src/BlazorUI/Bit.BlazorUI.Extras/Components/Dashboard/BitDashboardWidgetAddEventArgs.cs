namespace Bit.BlazorUI;

/// <summary>
/// Arguments for the OnWidgetAdd callback of <see cref="BitDashboard"/>: a widget is about to be added from the catalog.
/// Change the widget (its title, its size) before it is added, or set <see cref="Cancel"/> to true to add nothing.
/// </summary>
public class BitDashboardWidgetAddEventArgs
{
    /// <summary>
    /// Creates a new instance of <see cref="BitDashboardWidgetAddEventArgs"/>.
    /// </summary>
    /// <param name="widget">The widget about to be added.</param>
    /// <param name="kind">The kind it is a widget of.</param>
    public BitDashboardWidgetAddEventArgs(BitDashboardWidget widget, BitDashboardWidgetKind kind)
    {
        Widget = widget;
        Kind = kind;
    }

    /// <summary>The widget about to be added, at the end of the widgets.</summary>
    public BitDashboardWidget Widget { get; }

    /// <summary>The kind of the registry the widget is one of.</summary>
    public BitDashboardWidgetKind Kind { get; }

    /// <summary>Set to true to add nothing.</summary>
    public bool Cancel { get; set; }
}