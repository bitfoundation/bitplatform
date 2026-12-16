namespace Bit.BlazorUI;

/// <summary>
/// A width of a <see cref="BitDashboard"/> below which its grid has fewer columns (see
/// <see cref="BitDashboard.ColumnBreakpoints"/>): the dashboard's own width, not the viewport's, since a dashboard often
/// sits in a pane.
/// </summary>
public class BitDashboardBreakpoint
{
    /// <summary>The width of the dashboard, in CSS pixels, below which its grid has <see cref="Columns"/>.</summary>
    public int Width { get; set; }

    /// <summary>
    /// How many columns the grid has below <see cref="Width"/>: at most the dashboard's own
    /// <see cref="BitDashboard.Columns"/>.
    /// </summary>
    public int Columns { get; set; }
}