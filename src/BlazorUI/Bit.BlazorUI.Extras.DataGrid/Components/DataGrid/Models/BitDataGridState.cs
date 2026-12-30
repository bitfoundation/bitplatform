namespace Bit.BlazorUI;

/// <summary>
/// A serializable snapshot of a <see cref="BitDataGrid{TItem}"/>'s user-adjustable state
/// (page, page size, sorts, filters, groups and per-column layout), obtained via
/// <c>GetState()</c> and restored via <c>ApplyStateAsync()</c>. Enables persisting grid state
/// across sessions (e.g. to local storage or a user-preferences store).
/// </summary>
/// <remarks>
/// Filter <see cref="BitDataGridFilterDescriptor.Value"/> is typed <see cref="object"/>, so a state
/// snapshot round-tripped through System.Text.Json deserializes those values as
/// <see cref="System.Text.Json.JsonElement"/>. <c>ApplyStateAsync</c> re-coerces such values back to
/// the bound column's CLR type (number/date/bool/enum) before the filters are applied, so no manual
/// conversion is needed when restoring a JSON-persisted snapshot.
/// </remarks>
public sealed class BitDataGridState
{
    /// <summary>The 1-based current page. Only meaningful while paging is active.</summary>
    public int CurrentPage { get; set; } = 1;

    /// <summary>The user-selected page size, or <c>null</c> when the grid's <c>PageSize</c> parameter applies.</summary>
    public int? PageSize { get; set; }

    /// <summary>The grid-wide quick-search term, or <c>null</c> when no search was active.</summary>
    public string? Search { get; set; }

    /// <summary>The sorts that were active, each with its priority.</summary>
    public List<BitDataGridSortDescriptor> Sorts { get; set; } = new();

    /// <summary>The column filters that were active.</summary>
    public List<BitDataGridFilterDescriptor> Filters { get; set; } = new();

    /// <summary>The filter tree that was applied (the grid's <c>AdvancedFilter</c>), or <c>null</c> when there was none.</summary>
    public BitDataGridFilterGroup? AdvancedFilter { get; set; }

    /// <summary>The groupings that were active, in nesting order.</summary>
    public List<BitDataGridGroupDescriptor> Groups { get; set; } = new();

    /// <summary>
    /// Whether groups were collapsed by default when the snapshot was taken (the state
    /// <c>GroupsInitiallyCollapsed</c> sets and <c>ExpandAllGroupsAsync</c>/<c>CollapseAllGroupsAsync</c>
    /// flip). Only meaningful together with <see cref="Groups"/>.
    /// </summary>
    public bool GroupsCollapsed { get; set; }

    /// <summary>
    /// The groups whose expanded state differs from <see cref="GroupsCollapsed"/>, as the stable paths
    /// the grid identifies them by. Restoring both fields brings back exactly which groups were open,
    /// so a persisted view opens the way the user left it.
    /// <para>Tree-node expansion is deliberately not captured: a tree node is identified by whatever
    /// <c>KeyField</c> returns, which is not guaranteed to be serializable.</para>
    /// </summary>
    public List<string> GroupExpansionOverrides { get; set; } = new();

    /// <summary>Per-column layout state (visibility, resized width, display order).</summary>
    public List<BitDataGridColumnState> Columns { get; set; } = new();
}

/// <summary>Layout state of a single column inside a <see cref="BitDataGridState"/> snapshot.</summary>
public sealed class BitDataGridColumnState
{
    /// <summary>The column's resolved id (<c>ColumnId</c> or <c>Field</c>).</summary>
    public string ColumnId { get; set; } = string.Empty;

    /// <summary>Whether the column was shown, rather than hidden from the column chooser or by code.</summary>
    public bool Visible { get; set; } = true;

    /// <summary>The user-resized width in pixels, or <c>null</c> when the column keeps its declared width.</summary>
    public double? Width { get; set; }

    /// <summary>Zero-based display order of the column.</summary>
    public int Order { get; set; }
}
