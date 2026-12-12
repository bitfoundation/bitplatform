namespace Bit.BlazorUI;

/// <summary>
/// The words of a <see cref="BitDashboard"/> of its own, beside what its tile layout says (picked up, moved, dropped,
/// resized): assign a customized instance to the dashboard's <see cref="BitDashboard.Strings"/> to translate or reword
/// them. Every property defaults to the English text.
/// </summary>
public class BitDashboardStrings
{
    /// <summary>The strings a dashboard uses when it is given none.</summary>
    internal static BitDashboardStrings Default { get; } = new();

    /// <summary>What the list of the widgets is called for screen readers, when the dashboard has no AriaLabel of its own.</summary>
    public string Widgets { get; set; } = "Widgets";

    /// <summary>What the edit toggle (see <see cref="BitDashboard.EditToggle"/>) says while the dashboard is still.</summary>
    public string Edit { get; set; } = "Customize";

    /// <summary>What the edit toggle says while the dashboard is being customized.</summary>
    public string Done { get; set; } = "Done";
}