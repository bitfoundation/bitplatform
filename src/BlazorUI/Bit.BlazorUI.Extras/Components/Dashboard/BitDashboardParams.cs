using System.Diagnostics.CodeAnalysis;

namespace Bit.BlazorUI;

/// <summary>
/// The parameters for <see cref="BitDashboard"/> component.
/// </summary>
/// <remarks>
/// What belongs here is what the dashboards of an application agree on: the registry of the kinds of widget it has, the
/// grid they are laid out in, the templates every widget is drawn with, whether they can be customized from a button of
/// their own, their strings and their look. The widgets, whether one is being customized or has its catalog open, and the
/// callbacks stay on the dashboard.
/// </remarks>
public partial class BitDashboardParams : BitComponentBaseParams, IBitComponentParams
{
    /// <summary>
    /// Represents the parameter name used to identify the <see cref="BitDashboard"/> cascading parameters within <see cref="BitParams"/>.
    /// </summary>
    /// <remarks>
    /// This constant is typically used when referencing or accessing the BitDashboard value in
    /// parameterized APIs or configuration settings. Using this constant helps ensure consistency and reduces the risk
    /// of typographical errors.
    /// </remarks>
    public const string ParamName = $"{nameof(BitParams)}.{nameof(BitDashboard)}";



    // What BitParams reads of a params object by reflection is kept by its constructor rather than by the component
    // reading it, so the trimmer keeps it only for the params types an app creates.
    [DynamicDependency(DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.PublicParameterlessConstructor, typeof(BitDashboardParams))]
    public BitDashboardParams() { }



    public string Name => ParamName;



    /// <summary>
    /// Custom CSS classes for different parts of the dashboard.
    /// </summary>
    public BitDashboardClassStyles? Classes { get; set; }

    /// <summary>
    /// The widths of the dashboard below which its grid has fewer columns than <see cref="Columns"/>, so it reads on a
    /// narrow screen or in a narrow pane. Empty, the grid always has <see cref="Columns"/>.
    /// </summary>
    public IEnumerable<BitDashboardBreakpoint>? ColumnBreakpoints { get; set; }

    /// <summary>
    /// How many columns the grid has at most (fewer below the <see cref="ColumnBreakpoints"/>); a widget spans some of
    /// them.
    /// </summary>
    public int? Columns { get; set; }

    /// <summary>
    /// Whether a widget fills the first hole it fits in, even one before the widget ahead of it in the order: fewer
    /// holes, but the widgets are no longer shown in their order (see <see cref="BitTileLayout{TItem}.Dense"/>).
    /// </summary>
    public bool? Dense { get; set; }

    /// <summary>
    /// Whether the dashboard has a button above its widgets that switches <c>Editing</c> on and off.
    /// </summary>
    public bool? EditToggle { get; set; }

    /// <summary>
    /// What an empty dashboard shows, in place of <see cref="EmptyText"/>.
    /// </summary>
    public RenderFragment? EmptyTemplate { get; set; }

    /// <summary>
    /// What an empty dashboard says.
    /// </summary>
    public string? EmptyText { get; set; }

    /// <summary>
    /// What the header of every widget shows, in place of its title.
    /// </summary>
    public RenderFragment<BitDashboardWidget>? HeaderTemplate { get; set; }

    /// <summary>
    /// The level of the heading that is a widget's title (h1 to h6), so screen readers move between widgets by their
    /// headings.
    /// </summary>
    public int? HeadingLevel { get; set; }

    /// <summary>
    /// The registry: the kinds of widget the dashboards offer, each drawing its widgets with its template.
    /// </summary>
    public IEnumerable<BitDashboardWidgetKind>? Kinds { get; set; }

    /// <summary>
    /// The id of a widget added from the catalog, from its kind.
    /// </summary>
    public Func<BitDashboardWidgetKind, string>? NewWidgetId { get; set; }

    /// <summary>
    /// The dashboard's own words, to translate or reword them.
    /// </summary>
    public BitDashboardStrings? Strings { get; set; }

    /// <summary>
    /// Custom CSS styles for different parts of the dashboard.
    /// </summary>
    public BitDashboardClassStyles? Styles { get; set; }

    /// <summary>
    /// What a widget whose kind the registry does not have shows under its header. Without it, such a widget is not
    /// shown.
    /// </summary>
    public RenderFragment<BitDashboardWidget>? UnknownTemplate { get; set; }

    /// <summary>
    /// The app's own actions of every widget, shown in its header after its title (a menu, a refresh button).
    /// </summary>
    public RenderFragment<BitDashboardWidget>? WidgetActionsTemplate { get; set; }



    /// <summary>
    /// Updates the properties of the specified <see cref="BitDashboard"/> instance with any values that have been set on
    /// this object, if those properties have not already been set on the <see cref="BitDashboard"/> itself.
    /// </summary>
    /// <remarks>
    /// Only properties that have a value set and have not already been set on the <paramref name="bitDashboard"/> will be updated.
    /// This method does not overwrite existing values on <paramref name="bitDashboard"/>.
    /// </remarks>
    /// <param name="bitDashboard">
    /// The <see cref="BitDashboard"/> instance whose properties will be updated. Cannot be null.
    /// </param>
    public void UpdateParameters(BitDashboard bitDashboard)
    {
        if (bitDashboard is null) return;

        UpdateBaseParameters(bitDashboard);

        if (Classes is not null)
        {
            bitDashboard.TakeFromCascade(nameof(Classes), Classes, static d => d.Classes, static (d, v) => d.Classes = v);
        }

        if (ColumnBreakpoints is not null)
        {
            bitDashboard.TakeFromCascade(nameof(ColumnBreakpoints), ColumnBreakpoints, static d => d.ColumnBreakpoints, static (d, v) => d.ColumnBreakpoints = v);
        }

        if (Columns.HasValue)
        {
            bitDashboard.TakeFromCascade(nameof(Columns), Columns.Value, static d => d.Columns, static (d, v) => d.Columns = v);
        }

        if (Dense.HasValue)
        {
            bitDashboard.TakeFromCascade(nameof(Dense), Dense.Value, static d => d.Dense, static (d, v) => d.Dense = v);
        }

        if (EditToggle.HasValue)
        {
            bitDashboard.TakeFromCascade(nameof(EditToggle), EditToggle.Value, static d => d.EditToggle, static (d, v) => d.EditToggle = v);
        }

        if (EmptyTemplate is not null)
        {
            bitDashboard.TakeFromCascade(nameof(EmptyTemplate), EmptyTemplate, static d => d.EmptyTemplate, static (d, v) => d.EmptyTemplate = v);
        }

        if (EmptyText.HasValue())
        {
            bitDashboard.TakeFromCascade(nameof(EmptyText), EmptyText, static d => d.EmptyText, static (d, v) => d.EmptyText = v);
        }

        if (HeaderTemplate is not null)
        {
            bitDashboard.TakeFromCascade(nameof(HeaderTemplate), HeaderTemplate, static d => d.HeaderTemplate, static (d, v) => d.HeaderTemplate = v);
        }

        if (HeadingLevel.HasValue)
        {
            bitDashboard.TakeFromCascade(nameof(HeadingLevel), HeadingLevel.Value, static d => d.HeadingLevel, static (d, v) => d.HeadingLevel = v);
        }

        if (Kinds is not null)
        {
            bitDashboard.TakeFromCascade(nameof(Kinds), Kinds, static d => d.Kinds, static (d, v) => d.Kinds = v);
        }

        if (NewWidgetId is not null)
        {
            bitDashboard.TakeFromCascade(nameof(NewWidgetId), NewWidgetId, static d => d.NewWidgetId, static (d, v) => d.NewWidgetId = v);
        }

        if (Strings is not null)
        {
            bitDashboard.TakeFromCascade(nameof(Strings), Strings, static d => d.Strings, static (d, v) => d.Strings = v);
        }

        if (Styles is not null)
        {
            bitDashboard.TakeFromCascade(nameof(Styles), Styles, static d => d.Styles, static (d, v) => d.Styles = v);
        }

        if (UnknownTemplate is not null)
        {
            bitDashboard.TakeFromCascade(nameof(UnknownTemplate), UnknownTemplate, static d => d.UnknownTemplate, static (d, v) => d.UnknownTemplate = v);
        }

        if (WidgetActionsTemplate is not null)
        {
            bitDashboard.TakeFromCascade(nameof(WidgetActionsTemplate), WidgetActionsTemplate, static d => d.WidgetActionsTemplate, static (d, v) => d.WidgetActionsTemplate = v);
        }
    }
}
