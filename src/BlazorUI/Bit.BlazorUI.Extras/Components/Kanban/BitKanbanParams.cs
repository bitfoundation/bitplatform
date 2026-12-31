using System.Diagnostics.CodeAnalysis;

namespace Bit.BlazorUI;

/// <summary>
/// The parameters for <see cref="BitKanban{TItem}"/> component.
/// </summary>
/// <remarks>
/// The board is generic over its cards, but the parameters worth sharing between the boards of an app are not, so one object
/// fits every board under it: what the user can do with the columns and the cards, the templates of the columns and the
/// swimlanes, the strings and the look. The cards, the columns, the swimlanes, the functions that read or change a card,
/// the search text, the selection and the callbacks stay on the board.
/// </remarks>
public partial class BitKanbanParams : BitComponentBaseParams, IBitComponentParams
{
    /// <summary>
    /// Represents the parameter name used to identify the <see cref="BitKanban{TItem}"/> cascading parameters within <see cref="BitParams"/>.
    /// </summary>
    /// <remarks>
    /// This constant is typically used when referencing or accessing the BitKanban value in
    /// parameterized APIs or configuration settings. Using this constant helps ensure consistency and reduces the risk
    /// of typographical errors.
    /// <br />
    /// The name is the bare name of the component, so a single cascade reaches every board whatever it is generic over.
    /// </remarks>
    public const string ParamName = $"{nameof(BitParams)}.{nameof(BitKanban<object>)}";



    // What BitParams reads of a params object by reflection is kept by its constructor rather than by the component
    // reading it, so the trimmer keeps it only for the params types an app creates.
    [DynamicDependency(DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.PublicParameterlessConstructor, typeof(BitKanbanParams))]
    public BitKanbanParams() { }



    public string Name => ParamName;



    /// <summary>
    /// Custom CSS classes for different parts of the board.
    /// </summary>
    public BitKanbanClassStyles? Classes { get; set; }

    /// <summary>
    /// Whether each column's header has a button that collapses the column to a narrow strip of its title and count,
    /// and expands it again (see <see cref="BitKanbanColumn.Collapsed"/>); and each swimlane's header one that
    /// collapses the swimlane to its header (see <see cref="BitKanbanSwimlane.Collapsed"/>).
    /// </summary>
    public bool? Collapsible { get; set; }

    /// <summary>
    /// What is shown under the cards of every column, such as a button that adds a card to it.
    /// </summary>
    public RenderFragment<BitKanbanColumn>? ColumnFooterTemplate { get; set; }

    /// <summary>
    /// What the header of every column shows, in place of its title and its number of cards.
    /// </summary>
    public RenderFragment<BitKanbanColumn>? ColumnHeaderTemplate { get; set; }

    /// <summary>
    /// What an empty column shows, in place of <see cref="EmptyText"/>.
    /// </summary>
    public RenderFragment<BitKanbanColumn>? EmptyTemplate { get; set; }

    /// <summary>
    /// What an empty column says.
    /// </summary>
    public string? EmptyText { get; set; }

    /// <summary>
    /// How many cards a column (with swimlanes, a column in a swimlane) shows at first, for a board too large to draw
    /// whole: a button under them shows as many more each time, and a card dropped past them lands after the last one
    /// shown.
    /// </summary>
    public int? ItemsPerColumn { get; set; }

    /// <summary>
    /// Whether cards can be selected - a click, Shift+click for a run, Shift+Space from the keyboard - and dragged
    /// together: a card dragged takes the cards selected in its column with it.
    /// </summary>
    public bool? MultiDrag { get; set; }

    /// <summary>
    /// What a column shows when the filter or the search hides every card it holds, in place of
    /// <see cref="NoResultsText"/>.
    /// </summary>
    public RenderFragment<BitKanbanColumn>? NoResultsTemplate { get; set; }

    /// <summary>
    /// What a column says when the filter or the search hides every card it holds.
    /// </summary>
    public string? NoResultsText { get; set; }

    /// <summary>
    /// Whether the columns can be reordered: a column is dragged by its header, by the mouse, a finger or a pen, and
    /// moved from the keyboard as a card is (Space on the column, the arrows, Space).
    /// </summary>
    public bool? ReorderColumns { get; set; }

    /// <summary>
    /// Whether the board has a search box above its columns, which shows only the cards whose label holds what is typed
    /// into it (see <c>SearchText</c>).
    /// </summary>
    public bool? ShowSearchBox { get; set; }

    /// <summary>
    /// Whether a column at its <see cref="BitKanbanColumn.WipLimit"/> takes no more cards, rather than taking them and
    /// showing that it is over its limit.
    /// </summary>
    public bool? StrictWipLimits { get; set; }

    /// <summary>
    /// The board's own words, to translate or reword them.
    /// </summary>
    public BitKanbanStrings? Strings { get; set; }

    /// <summary>
    /// Custom CSS styles for different parts of the board.
    /// </summary>
    public BitKanbanClassStyles? Styles { get; set; }

    /// <summary>
    /// What the header of every swimlane shows, in place of its title and its number of cards.
    /// </summary>
    public RenderFragment<BitKanbanSwimlane>? SwimlaneHeaderTemplate { get; set; }



    /// <summary>
    /// Updates the properties of the specified <see cref="BitKanban{TItem}"/> instance with any values that have been set on
    /// this object, if those properties have not already been set on the <see cref="BitKanban{TItem}"/> itself.
    /// </summary>
    /// <remarks>
    /// Only properties that have a value set and have not already been set on the <paramref name="bitKanban"/> will be updated.
    /// This method does not overwrite existing values on <paramref name="bitKanban"/>.
    /// </remarks>
    /// <param name="bitKanban">
    /// The <see cref="BitKanban{TItem}"/> instance whose properties will be updated. Cannot be null.
    /// </param>
    public void UpdateParameters<TItem>(BitKanban<TItem> bitKanban)
    {
        if (bitKanban is null) return;

        UpdateBaseParameters(bitKanban);

        if (Classes is not null)
        {
            bitKanban.TakeFromCascade(nameof(Classes), Classes, static k => k.Classes, static (k, v) => k.Classes = v);
        }

        if (Collapsible.HasValue)
        {
            bitKanban.TakeFromCascade(nameof(Collapsible), Collapsible.Value, static k => k.Collapsible, static (k, v) => k.Collapsible = v);
        }

        if (ColumnFooterTemplate is not null)
        {
            bitKanban.TakeFromCascade(nameof(ColumnFooterTemplate), ColumnFooterTemplate, static k => k.ColumnFooterTemplate, static (k, v) => k.ColumnFooterTemplate = v);
        }

        if (ColumnHeaderTemplate is not null)
        {
            bitKanban.TakeFromCascade(nameof(ColumnHeaderTemplate), ColumnHeaderTemplate, static k => k.ColumnHeaderTemplate, static (k, v) => k.ColumnHeaderTemplate = v);
        }

        if (EmptyTemplate is not null)
        {
            bitKanban.TakeFromCascade(nameof(EmptyTemplate), EmptyTemplate, static k => k.EmptyTemplate, static (k, v) => k.EmptyTemplate = v);
        }

        if (EmptyText.HasValue())
        {
            bitKanban.TakeFromCascade(nameof(EmptyText), EmptyText, static k => k.EmptyText, static (k, v) => k.EmptyText = v);
        }

        if (ItemsPerColumn.HasValue)
        {
            bitKanban.TakeFromCascade(nameof(ItemsPerColumn), ItemsPerColumn.Value, static k => k.ItemsPerColumn, static (k, v) => k.ItemsPerColumn = v);
        }

        if (MultiDrag.HasValue)
        {
            bitKanban.TakeFromCascade(nameof(MultiDrag), MultiDrag.Value, static k => k.MultiDrag, static (k, v) => k.MultiDrag = v);
        }

        if (NoResultsTemplate is not null)
        {
            bitKanban.TakeFromCascade(nameof(NoResultsTemplate), NoResultsTemplate, static k => k.NoResultsTemplate, static (k, v) => k.NoResultsTemplate = v);
        }

        if (NoResultsText.HasValue())
        {
            bitKanban.TakeFromCascade(nameof(NoResultsText), NoResultsText, static k => k.NoResultsText, static (k, v) => k.NoResultsText = v);
        }

        if (ReorderColumns.HasValue)
        {
            bitKanban.TakeFromCascade(nameof(ReorderColumns), ReorderColumns.Value, static k => k.ReorderColumns, static (k, v) => k.ReorderColumns = v);
        }

        if (ShowSearchBox.HasValue)
        {
            bitKanban.TakeFromCascade(nameof(ShowSearchBox), ShowSearchBox.Value, static k => k.ShowSearchBox, static (k, v) => k.ShowSearchBox = v);
        }

        if (StrictWipLimits.HasValue)
        {
            bitKanban.TakeFromCascade(nameof(StrictWipLimits), StrictWipLimits.Value, static k => k.StrictWipLimits, static (k, v) => k.StrictWipLimits = v);
        }

        if (Strings is not null)
        {
            bitKanban.TakeFromCascade(nameof(Strings), Strings, static k => k.Strings, static (k, v) => k.Strings = v);
        }

        if (Styles is not null)
        {
            bitKanban.TakeFromCascade(nameof(Styles), Styles, static k => k.Styles, static (k, v) => k.Styles = v);
        }

        if (SwimlaneHeaderTemplate is not null)
        {
            bitKanban.TakeFromCascade(nameof(SwimlaneHeaderTemplate), SwimlaneHeaderTemplate, static k => k.SwimlaneHeaderTemplate, static (k, v) => k.SwimlaneHeaderTemplate = v);
        }
    }
}
