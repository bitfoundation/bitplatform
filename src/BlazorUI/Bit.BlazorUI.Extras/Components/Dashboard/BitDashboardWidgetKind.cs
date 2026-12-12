namespace Bit.BlazorUI;

/// <summary>
/// A kind of widget a <see cref="BitDashboard"/> offers (see <see cref="BitDashboard.Kinds"/>): what it is called, the size
/// a new one has and the sizes it may be given, and the template that draws one.
/// </summary>
public class BitDashboardWidgetKind
{
    /// <summary>The key the widgets of the kind have (see <see cref="BitDashboardWidget.Kind"/>).</summary>
    public string Key { get; set; } = "";

    /// <summary>What the kind is called: the title of its widgets that have none of their own. Defaults to its key.</summary>
    public string? Title { get; set; }

    /// <summary>What the kind shows, told where a widget of it is offered.</summary>
    public string? Description { get; set; }

    /// <summary>The name of the icon of the kind, shown where a widget of it is offered.</summary>
    public string? IconName { get; set; }

    /// <summary>How many columns a widget of the kind spans unless it says otherwise. Defaults to 1.</summary>
    public int Columns { get; set; } = 1;

    /// <summary>How many rows a widget of the kind spans unless it says otherwise. Defaults to 1.</summary>
    public int Rows { get; set; } = 1;

    /// <summary>The fewest and most columns and rows a widget of the kind may be resized to.</summary>
    public BitTileLayoutSpanLimits? Limits { get; set; }

    /// <summary>What a widget of the kind shows under its header.</summary>
    public RenderFragment<BitDashboardWidget>? Template { get; set; }
}