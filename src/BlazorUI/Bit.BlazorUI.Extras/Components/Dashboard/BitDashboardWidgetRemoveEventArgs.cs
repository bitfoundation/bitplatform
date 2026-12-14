namespace Bit.BlazorUI;

/// <summary>
/// Arguments for the OnWidgetRemove callback of <see cref="BitDashboard"/>: a widget is about to be taken off the
/// dashboard. Set <see cref="Cancel"/> to true to keep it.
/// </summary>
public class BitDashboardWidgetRemoveEventArgs
{
    /// <summary>
    /// Creates a new instance of <see cref="BitDashboardWidgetRemoveEventArgs"/>.
    /// </summary>
    /// <param name="widget">The widget about to be removed.</param>
    public BitDashboardWidgetRemoveEventArgs(BitDashboardWidget widget)
    {
        Widget = widget;
    }

    /// <summary>The widget about to be removed.</summary>
    public BitDashboardWidget Widget { get; }

    /// <summary>Set to true to keep the widget.</summary>
    public bool Cancel { get; set; }
}