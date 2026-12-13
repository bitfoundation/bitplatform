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
}