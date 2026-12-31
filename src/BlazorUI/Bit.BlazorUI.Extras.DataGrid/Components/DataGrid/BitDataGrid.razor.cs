using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.Web.Virtualization;
using Microsoft.JSInterop;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace Bit.BlazorUI;

// Where a walk of the tree goes after a node (see WalkTree).
internal enum BitDataGridTreeStep { Over, Into, Stop }

/// <summary>
/// A feature-rich, generic data grid for Blazor: sorting, filtering, paging,
/// virtualization, selection, inline editing, column resize/reorder, frozen
/// columns, grouping, aggregates and theming.
/// </summary>
/// <typeparam name="TItem">The row item type.</typeparam>
[CascadingTypeParameter(nameof(TItem))]
public partial class BitDataGrid<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TItem> : BitComponentBase
{
    [Inject] private IJSRuntime JS { get; set; } = default!;
    [Inject] private IServiceProvider _serviceProvider { get; set; } = default!;

    /// <summary>
    /// The params object a <see cref="BitParams"/> ancestor shares with every BitDataGrid below it, whose values apply
    /// wherever the grid does not set the parameter itself.
    /// </summary>
    [CascadingParameter(Name = BitDataGridParams.ParamName)]
    public BitDataGridParams? CascadingParameters { get; set; }

    /// <summary>The icon of the Add row button, from an external icon library. Takes precedence over
    /// <see cref="AddRowIconName"/> when both are set. See <see cref="ToolbarIconOnly"/>.</summary>
    [Parameter] public BitIconInfo? AddRowIcon { get; set; }

    /// <summary>The name of the icon of the Add row button, from the Fluent UI icon set of the <c>Bit.BlazorUI.Icons</c>
    /// nuget package (e.g. <c>BitIconName.CirclePlus</c>). See <see cref="ToolbarIconOnly"/>.</summary>
    [Parameter] public string? AddRowIconName { get; set; }

    /// <summary>
    /// The filter tree: conditions and groups of them, all or any of whose parts a row has to match, applied together with
    /// the quick search and the column filters. It reaches every data mode: rows in memory (a tree is pruned to the matching
    /// branches), an <see cref="IQueryable{T}"/> as one more <c>Where</c>, and an <see cref="OnRead"/> or
    /// <see cref="OnLoadMore"/> handler as <see cref="BitDataGridReadRequest.AdvancedFilter"/>. Exports carry it too. The
    /// filter builder (a <see cref="BitDataGridFilterBuilder{TItem}"/> beside the columns) edits it, and so can a
    /// <see cref="BitFilterBuilder"/> of the app's own.
    /// </summary>
    /// <remarks>
    /// A condition names a column by its id, or one of the <see cref="FilterFields"/>; one that names neither, or is not
    /// complete, is left out. The grid applies another filter as it is given one - a new instance with the same content
    /// changes nothing - and a filter changed in place once <see cref="RefreshAsync()"/> is called. A lazy tree
    /// (<see cref="ChildrenProvider"/>, <see cref="OnLoadChildren"/>) is not filtered. In memory the text operators match the
    /// text a column's <c>ValueText</c> writes, as its filter does; an <see cref="IQueryable{T}"/> matches the stored text.
    /// </remarks>
    [Parameter] public BitDataGridFilterGroup? AdvancedFilter { get; set; }

    /// <summary>Raised with the new filter tree once it changes from the filter builder, Clear filters or the programmatic
    /// API; with <c>null</c> once there is none.</summary>
    [Parameter] public EventCallback<BitDataGridFilterGroup?> AdvancedFilterChanged { get; set; }

    /// <summary>
    /// Whether clicking a sorted header a third time returns the column to its unsorted state.
    /// Default: <c>true</c> (ascending → descending → unsorted). Set <c>false</c> to cycle between
    /// ascending and descending only, which is what a grid whose rows are meaningless in their source
    /// order wants - the equivalent of dropping <c>null</c> from AG Grid's <c>sortingOrder</c>.
    /// Overridable per column with <c>BitDataGridColumn.AllowUnsorted</c>.
    /// </summary>
    [Parameter] public bool AllowUnsorted { get; set; } = true;

    /// <summary>The id of the element that describes the grid - a caption, or how its keyboard works - read after its name.</summary>
    [Parameter] public string? AriaDescribedBy { get; set; }

    /// <summary>
    /// The id of the element - a visible heading, say - that names the grid, in place of <see cref="BitComponentBase.AriaLabel"/>.
    /// It lands on the element that carries the grid role, where a name is read, rather than on the root.
    /// </summary>
    [Parameter] public string? AriaLabelledBy { get; set; }

    /// <summary>Draws the outer border and the lines between columns; the lines between rows are always drawn. Default: true.</summary>
    [Parameter, ResetClassBuilder] public bool Bordered { get; set; } = true;

    /// <summary>
    /// Enables keyboard cell navigation. Cells become focusable via a roving tabindex and
    /// respond to arrow keys, <kbd>Home</kbd>/<kbd>End</kbd>, <kbd>PageUp</kbd>/<kbd>PageDown</kbd>
    /// (and <kbd>Ctrl</kbd> variants). <kbd>Enter</kbd>/<kbd>F2</kbd> begins editing an editable
    /// cell and <kbd>Esc</kbd> cancels. Mirrors react-data-grid's Cell Navigation. No JavaScript
    /// is used - focus is driven by Blazor's built-in <c>FocusAsync</c>. Always on for an editable grid
    /// whose <see cref="EditMode"/> is <see cref="BitDataGridEditMode.Cell"/>, and for Single <see cref="SelectionMode"/>.
    /// Without it the grid is announced as a table (<c>role="table"</c>, its cells <c>cell</c>), since none of its
    /// cells can take the focus, unless it is a tree (<c>treegrid</c>).
    /// </summary>
    [Parameter] public bool CellNavigation { get; set; }

    /// <summary>Column definitions and other declarative children.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>
    /// Async children provider for a <b>lazily-loaded</b> tree grid: children are fetched (e.g. from a
    /// backend) the first time a node is expanded and cached for later toggles. Pair it with
    /// <see cref="HasChildrenSelector"/> so unloaded nodes know whether to render an expand toggle.
    /// Mutually exclusive with <see cref="ChildrenSelector"/>.
    /// <para>The grid cannot tell it to stop: <see cref="OnLoadChildren"/> loads the same way and also hands over a
    /// token the grid cancels once it no longer needs the children.</para>
    /// </summary>
    [Parameter] public Func<TItem, Task<IEnumerable<TItem>?>>? ChildrenProvider { get; set; }

    /// <summary>
    /// Optional child selector that turns the grid into a hierarchical <b>tree grid</b>.
    /// Return the direct children of an item, or <c>null</c>/empty for a leaf. When set,
    /// the bound <see cref="Items"/> are treated as the root nodes and rows render with
    /// expand/collapse toggles and indentation. Mirrors react-data-grid's Tree View.
    /// </summary>
    [Parameter] public Func<TItem, IEnumerable<TItem>?>? ChildrenSelector { get; set; }

    /// <summary>Custom CSS classes for the different parts of the grid.</summary>
    [Parameter, ResetClassBuilder] public BitDataGridClassStyles? Classes { get; set; }

    /// <summary>The icon of the Clear filters button, from an external icon library. Takes precedence over
    /// <see cref="ClearFiltersIconName"/> when both are set. See <see cref="ToolbarIconOnly"/>.</summary>
    [Parameter] public BitIconInfo? ClearFiltersIcon { get; set; }

    /// <summary>The name of the icon of the Clear filters button, from the Fluent UI icon set of the
    /// <c>Bit.BlazorUI.Icons</c> nuget package (e.g. <c>BitIconName.FilterSolid</c>). See <see cref="ToolbarIconOnly"/>.</summary>
    [Parameter] public string? ClearFiltersIconName { get; set; }

    /// <summary>
    /// Enables copying the grid's data to the system clipboard with <kbd>Ctrl</kbd>/<kbd>⌘</kbd>+<kbd>C</kbd>
    /// while a cell is focused (requires <see cref="CellNavigation"/>), and through
    /// <see cref="CopyToClipboardAsync(TItem)"/> from code. The selected rows are copied when there is a
    /// selection, otherwise the focused row; the payload is tab-separated text with a header line, so
    /// it pastes straight into Excel or Google Sheets as columns. Mirrors AG Grid's and
    /// react-data-grid's clipboard copy.
    /// </summary>
    [Parameter] public bool ClipboardCopy { get; set; }

    /// <summary>The icon of the Columns button, which opens the column chooser, from an external icon library. Takes
    /// precedence over <see cref="ColumnChooserIconName"/> when both are set. See <see cref="ToolbarIconOnly"/>.</summary>
    [Parameter] public BitIconInfo? ColumnChooserIcon { get; set; }

    /// <summary>The name of the icon of the Columns button, from the Fluent UI icon set of the <c>Bit.BlazorUI.Icons</c>
    /// nuget package (e.g. <c>BitIconName.TripleColumn</c>). See <see cref="ToolbarIconOnly"/>.</summary>
    [Parameter] public string? ColumnChooserIconName { get; set; }

    /// <summary>Alias of <see cref="ChildContent"/>, letting column definitions read declaratively as
    /// <c>&lt;Columns&gt;...&lt;/Columns&gt;</c>. Both fragments are rendered when both are set.</summary>
    [Parameter] public RenderFragment? Columns { get; set; }

    /// <summary>The icon of the CSV export button, from an external icon library. Takes precedence over
    /// <see cref="CsvExportIconName"/> when both are set. See <see cref="ToolbarIconOnly"/>.</summary>
    [Parameter] public BitIconInfo? CsvExportIcon { get; set; }

    /// <summary>The name of the icon of the CSV export button, from the Fluent UI icon set of the <c>Bit.BlazorUI.Icons</c>
    /// nuget package (e.g. <c>BitIconName.Download</c>). See <see cref="ToolbarIconOnly"/>.</summary>
    [Parameter] public string? CsvExportIconName { get; set; }

    /// <summary>Content rendered under a row while it is expanded - a form, a chart, a nested grid - with a toggle
    /// column to open it (see <see cref="ShowDetailToggle"/>).</summary>
    [Parameter] public RenderFragment<TItem>? DetailTemplate { get; set; }

    // -------------------------------------------------------------- Editing
    /// <summary>Lets the rows be edited inline, in editors that follow each column's data type, and adds the command
    /// column. Edits are buffered and written to the row only once saved. Overridable per column.</summary>
    [Parameter] public bool Editable { get; set; }

    /// <summary>
    /// How much of a row an inline edit opens: the whole row with Save/Cancel (<see cref="BitDataGridEditMode.Row"/>,
    /// the default), or one cell at a time, spreadsheet-style (<see cref="BitDataGridEditMode.Cell"/>) - opened by
    /// Enter, F2 or a double-click and committed by Enter, by Tab (which opens the next editable cell) or by moving
    /// the focus out of it, each commit raising
    /// <see cref="OnRowSave"/>. Cell mode makes the cells keyboard-navigable (<see cref="CellNavigation"/>).
    /// </summary>
    [Parameter] public BitDataGridEditMode EditMode { get; set; }

    // ------------------------------------------------------------ Templates
    /// <summary>Custom content shown in place of the rows when there are none.</summary>
    [Parameter] public RenderFragment? EmptyTemplate { get; set; }

    /// <summary>The icon of the Excel export button, from an external icon library. Takes precedence over
    /// <see cref="ExcelExportIconName"/> when both are set. See <see cref="ToolbarIconOnly"/>.</summary>
    [Parameter] public BitIconInfo? ExcelExportIcon { get; set; }

    /// <summary>The name of the icon of the Excel export button, from the Fluent UI icon set of the <c>Bit.BlazorUI.Icons</c>
    /// nuget package (e.g. <c>BitIconName.ExcelLogo</c>). See <see cref="ToolbarIconOnly"/>.</summary>
    [Parameter] public string? ExcelExportIconName { get; set; }

    /// <summary>When true, Excel exports (the toolbar button as well as
    /// <see cref="ToExcelAsync"/>/<see cref="ExportExcelAsync"/>) also carry the grid's current
    /// visual theme: the rendered header/row colors, striped alternating rows, border color and
    /// bold/italic fonts are sampled from the live DOM (so the active theme - including dark mode -
    /// is what lands in the workbook) and baked into the file's style sheet. Falls back to the
    /// plain bold-header styling when JS is unavailable (prerendering, disconnected circuit).</summary>
    [Parameter] public bool ExcelExportStyled { get; set; }

    /// <summary>
    /// Expands (and collapses) a row's detail content when the row itself is clicked, so the toggle
    /// button is no longer the only way in. Combines with <see cref="SelectionMode"/>: a click both
    /// selects the row and toggles its detail. Clicks inside the reorder/detail/select/command cells and on a
    /// control in a cell (see <see cref="OnRowClick"/>) are excluded, since those own their own interaction.
    /// </summary>
    [Parameter] public bool ExpandDetailOnRowClick { get; set; }

    /// <summary>
    /// Rows whose detail content is expanded, as a two-way bindable list. Binding it takes control of
    /// the expanded state (the grid then only reports changes back through it), which is what lets a
    /// parent expand or collapse details declaratively. Leave it unset to let the grid keep the state
    /// itself and use <see cref="ExpandDetailAsync"/>/<see cref="CollapseDetailAsync"/> instead.
    /// </summary>
    [Parameter] public IReadOnlyList<TItem>? ExpandedDetailItems { get; set; }

    /// <summary>Raised with the new set of expanded rows whenever a detail row is expanded or collapsed.</summary>
    [Parameter] public EventCallback<IReadOnlyList<TItem>> ExpandedDetailItemsChanged { get; set; }

    /// <summary>
    /// Base name (without extension) of the downloaded export files, so a grid can name its own
    /// downloads instead of the generic default. <c>"orders"</c> produces <c>orders.csv</c> and
    /// <c>orders.xlsx</c>. Defaults to <c>"export"</c>.
    /// </summary>
    [Parameter] public string? ExportFileName { get; set; }

    /// <summary>Renders the filter row under the headers, with an editor that follows each column's data type.
    /// Overridable per column.</summary>
    [Parameter] public bool Filterable { get; set; }

    /// <summary>The icon of the Filter builder button (see <see cref="BitDataGridFilterBuilder{TItem}"/>), from an external
    /// icon library. Takes precedence over <see cref="FilterBuilderIconName"/> when both are set. See
    /// <see cref="ToolbarIconOnly"/>.</summary>
    [Parameter] public BitIconInfo? FilterBuilderIcon { get; set; }

    /// <summary>The name of the icon of the Filter builder button, from the Fluent UI icon set of the
    /// <c>Bit.BlazorUI.Icons</c> nuget package (e.g. <c>BitIconName.QueryList</c>). See <see cref="ToolbarIconOnly"/>.</summary>
    [Parameter] public string? FilterBuilderIconName { get; set; }

    /// <summary>
    /// How long (in milliseconds) a text or number filter box waits after the last keystroke before it
    /// applies, so the grid filters as the user types. Default: 300. <c>0</c> applies each keystroke;
    /// a negative value applies only on Enter or when the box loses focus. Date, boolean and enum
    /// editors apply on every change regardless.
    /// </summary>
    [Parameter] public int FilterDebounce { get; set; } = 300;

    /// <summary>
    /// Fields the <see cref="AdvancedFilter"/> and the filter builder have beside those of the columns: one of a property no
    /// column shows, or one that takes the place of the column's of the same <see cref="BitDataGridFilterField.Id"/> - to
    /// list fewer operators, say. A field that takes a column's place says everything about it: its title, its options and
    /// the rest are not taken from the column.
    /// </summary>
    /// <remarks>
    /// Every column with a <c>Property</c> / <c>Field</c> is a field, hidden or not, whose id is the column's own, unless its
    /// <c>Filterable</c> is <c>false</c>. These fields are what a filter may read of the rows: a condition on anything else
    /// is left out.
    /// </remarks>
    [Parameter] public IEnumerable<BitDataGridFilterField>? FilterFields { get; set; }

    /// <summary>
    /// Shows a compact operator dropdown next to each text/number/date filter editor so users can pick
    /// the comparison (contains/starts with/=/≠/&gt;/≥/&lt;/≤ …) instead of the fixed default
    /// (Contains for text, Equals otherwise). Overridable per column.
    /// </summary>
    [Parameter] public bool FilterOperators { get; set; }

    /// <summary>Adds a group-by toggle to the headers; grouping by several columns nests the groups. Client-side data
    /// only. Overridable per column.</summary>
    [Parameter] public bool Groupable { get; set; }

    /// <summary>
    /// Groups start collapsed instead of expanded, so a grouped grid opens as a compact list of
    /// group headers the user drills into. Flipped at runtime by
    /// <see cref="ExpandAllGroupsAsync"/>/<see cref="CollapseAllGroupsAsync"/>.
    /// </summary>
    [Parameter] public bool GroupsInitiallyCollapsed { get; set; }

    /// <summary>
    /// Tells whether a node can have children before they are loaded, so the expand toggle renders on
    /// unloaded lazy nodes. Only used with <see cref="ChildrenProvider"/> or <see cref="OnLoadChildren"/>; when
    /// omitted, a node shows a toggle only after its children have been loaded (i.e. never for the initial render),
    /// so providing it is strongly recommended.
    /// </summary>
    [Parameter] public Func<TItem, bool>? HasChildrenSelector { get; set; }

    // ------------------------------------------------------------ Appearance
    /// <summary>Height of the scroll viewport, e.g. "480px". Required for virtualization.</summary>
    [Parameter] public string? Height { get; set; }

    /// <summary>Highlights the row under the pointer. Default: true.</summary>
    [Parameter, ResetClassBuilder] public bool Hoverable { get; set; } = true;

    /// <summary>
    /// Optional predicate that returns <c>true</c> when a given row may not be selected.
    /// Mirrors react-data-grid's <c>isRowSelectionDisabled</c>; such rows are skipped by
    /// select-all and render a disabled checkbox.
    /// </summary>
    [Parameter] public Func<TItem, bool>? IsRowSelectionDisabled { get; set; }

    // ---------------------------------------------------------------- Data
    /// <summary>The rows. A plain collection is sorted, filtered and paged in memory; an <see cref="IQueryable{T}"/>
    /// (an EF Core <c>DbSet</c>, say) has them translated into an expression the provider runs at the source. A Native
    /// AOT app cannot generate that code, so it enumerates the queryable and works the view out in memory - with the
    /// limits a queryable source has on every runtime: it does not group or reorder rows, and only a column with a
    /// <c>Property</c> / <c>Field</c> sorts. That suits an in-memory queryable (<c>list.AsQueryable()</c>), but not a
    /// <c>DbSet</c>: EF Core in a Native AOT app runs only the queries precompiled from the app's own code, so the
    /// grid's enumeration fails there - hand the grid <c>OnRead</c> and query the data in it instead.
    /// The view is worked out again when another collection or another count is handed in; an item edited in place, the count
    /// kept, shows once <see cref="RefreshAsync()"/> is called.</summary>
    [Parameter] public IEnumerable<TItem>? Items { get; set; }

    /// <summary>Optional key selector used for selection/edit identity. Defaults to reference equality.</summary>
    [Parameter] public Func<TItem, object>? KeyField { get; set; }

    /// <summary>
    /// Replaces the grid body with a loading row (<see cref="LoadingTemplate"/>, or a spinner and the
    /// localized loading text) while data is being fetched, and marks the grid <c>aria-busy</c>. The
    /// rows are hidden for as long as it is set rather than dimmed behind an overlay.
    /// <para>A server grid (<see cref="OnRead"/>) needs it for none of that: it marks itself <c>aria-busy</c> while it
    /// reads, and shows the loading row while it has no rows yet. Rows already on screen stay up while it reads the
    /// next ones, unless this is set.</para>
    /// </summary>
    [Parameter] public bool Loading { get; set; }

    /// <summary>Custom content rendered in place of the built-in spinner while <see cref="Loading"/>
    /// is true, and while a server grid (<see cref="OnRead"/>) with no rows yet reads its first ones.</summary>
    [Parameter] public RenderFragment? LoadingTemplate { get; set; }

    /// <summary>Number of rows fetched per batch in infinite-scrolling mode. Default: 50.</summary>
    [Parameter] public int LoadMoreBatchSize { get; set; } = 50;

    /// <summary>Lets Ctrl/Cmd or Shift+click add a column to the sort instead of replacing it. Default: true.</summary>
    [Parameter] public bool MultiSort { get; set; } = true;

    /// <summary>Builds the blank row that the toolbar's Add button (and <see cref="AddNewRowAsync"/>) opens for editing.</summary>
    [Parameter] public Func<TItem>? NewItemFactory { get; set; }

    /// <summary>Raised when a data cell is clicked, unless the click is on a control in it (see <see cref="OnRowClick"/>).</summary>
    [Parameter] public EventCallback<BitDataGridCellEventArgs<TItem>> OnCellClick { get; set; }

    /// <summary>Raised when a data cell is right-clicked. Useful for custom context menus: the browser's own menu is
    /// suppressed while it is set. A right-click on a control in the cell (see <see cref="OnRowClick"/>) raises nothing
    /// and keeps the browser's menu - a link's "open in a new tab", a field's "paste".</summary>
    [Parameter] public EventCallback<BitDataGridCellEventArgs<TItem>> OnCellContextMenu { get; set; }

    /// <summary>Raised when a data cell is double-clicked, unless the double-click is on a control in it, which opens no
    /// editor either (see <see cref="OnRowClick"/>).</summary>
    [Parameter] public EventCallback<BitDataGridCellEventArgs<TItem>> OnCellDoubleClick { get; set; }

    /// <summary>Raised when a single row's detail content is expanded or collapsed.</summary>
    [Parameter] public EventCallback<BitDataGridDetailEventArgs<TItem>> OnDetailToggle { get; set; }

    /// <summary>Raised with the new filter descriptors whenever the filtering changes.</summary>
    [Parameter] public EventCallback<IReadOnlyList<BitDataGridFilterDescriptor>> OnFilterChange { get; set; }

    /// <summary>Raised with the new group descriptors whenever the grouping changes.</summary>
    [Parameter] public EventCallback<IReadOnlyList<BitDataGridGroupDescriptor>> OnGroupChange { get; set; }

    /// <summary>
    /// The <see cref="ChildrenProvider"/> that can be cancelled: it loads a node's children the same way, and is called
    /// with a <see cref="BitDataGridChildrenRequest{TItem}"/> carrying the node and a <see cref="CancellationToken"/>.
    /// The grid cancels that token once it no longer needs the children - a new <see cref="Items"/> reference replaced
    /// the hierarchy, or the grid was disposed - and then ignores the <see cref="OperationCanceledException"/> the fetch
    /// throws. Set only one of <see cref="ChildrenSelector"/>, <see cref="ChildrenProvider"/> and this.
    /// </summary>
    [Parameter] public Func<BitDataGridChildrenRequest<TItem>, Task<IEnumerable<TItem>?>>? OnLoadChildren { get; set; }

    /// <summary>
    /// Infinite-scrolling data callback. When set, the grid loads rows in batches and appends the
    /// next batch automatically as the user scrolls to the end of the viewport - with no paging UI
    /// and no knowledge of the total row count. Each call receives a <see cref="BitDataGridReadRequest"/>
    /// whose <c>Skip</c> is the number of rows already loaded and whose <c>Take</c> is
    /// <see cref="LoadMoreBatchSize"/>. The grid stops requesting more once a batch returns fewer rows
    /// than requested (signalling the end of the data). Exports are the one exception to the batch
    /// shape: they issue a request with <c>Skip = 0</c> and <c>Take = null</c> ("all rows") so the
    /// exported file covers the full matching set, not just the batches already scrolled into view.
    /// Mirrors react-data-grid's Infinite Scrolling.
    /// Requires a fixed <see cref="Height"/>. The returned <c>TotalCount</c> is ignored in this mode.
    /// </summary>
    [Parameter] public Func<BitDataGridReadRequest, Task<BitDataGridReadResult<TItem>>>? OnLoadMore { get; set; }

    /// <summary>Raised with the new 1-based page number whenever the page or the page size changes.</summary>
    [Parameter] public EventCallback<int> OnPageChange { get; set; }

    /// <summary>Server-side data callback. When set, the grid delegates sort/filter/page to the caller.</summary>
    [Parameter] public Func<BitDataGridReadRequest, Task<BitDataGridReadResult<TItem>>>? OnRead { get; set; }

    /// <summary>
    /// Raised with the exception <see cref="OnRead"/> threw while the grid was reading the rows it shows - a page, or a
    /// window of a virtualized grid. Setting it is what makes the grid handle the failure itself: it shows an error row
    /// in place of the rows, with a Retry button that reads them again, and tells screen readers the rows could not be
    /// loaded. A read the grid cancelled because a newer one replaced it is not a failure and never raises it.
    /// </summary>
    /// <remarks>
    /// Without this callback the exception propagates, as it always has. Exports read through <see cref="OnRead"/>
    /// too, but a failed export throws to whatever started it and never raises this callback.
    /// </remarks>
    [Parameter] public EventCallback<Exception> OnReadError { get; set; }

    /// <summary>Raised with the row once an edit is cancelled and its values are restored.</summary>
    [Parameter] public EventCallback<TItem> OnRowCancel { get; set; }

    /// <summary>
    /// Raised when a row is clicked. A click on a control in one of its cells is the control's, not the row's: a
    /// button, a link or a field of a template, an ARIA widget, an element in the tab sequence, an element marked
    /// <c>data-bit-interactive</c>, the grid's own checkbox and toggles, and anything in a dialog or a grid rendered in a
    /// cell raise neither this nor <see cref="OnCellClick"/>, and select or expand nothing. <c>data-bit-interactive</c>
    /// opts an element of a template in (an icon with an <c>@onclick</c>), and <c>data-bit-interactive="false"</c>
    /// opts a control out, whose clicks then reach the cell and the row too.
    /// </summary>
    [Parameter] public EventCallback<TItem> OnRowClick { get; set; }

    /// <summary>Raised with the blank row <see cref="NewItemFactory"/> built, as it opens for editing.</summary>
    [Parameter] public EventCallback<TItem> OnRowCreate { get; set; }

    /// <summary>Raised with the row that its Delete button (or the Delete key) removes; take it out of the data here.</summary>
    [Parameter] public EventCallback<TItem> OnRowDelete { get; set; }

    /// <summary>
    /// Raised when a row is double-clicked - the row-level counterpart of
    /// <see cref="OnCellDoubleClick"/>, and the usual hook for "open this record" or for starting an
    /// inline edit with <see cref="BeginEdit"/>. Not raised for a double-click on a control in one of its cells
    /// (see <see cref="OnRowClick"/>).
    /// </summary>
    [Parameter] public EventCallback<TItem> OnRowDoubleClick { get; set; }

    /// <summary>
    /// Raised when a row is dropped onto another row during reordering. The grid reorders the
    /// bound <see cref="Items"/> list in place when it is a mutable <see cref="IList{T}"/>;
    /// use this callback to persist or override the change.
    /// </summary>
    [Parameter] public EventCallback<BitDataGridRowReorderEventArgs<TItem>> OnRowReorder { get; set; }

    /// <summary>Raised with the row once an edit is saved and its values are written to it.</summary>
    [Parameter] public EventCallback<TItem> OnRowSave { get; set; }

    // --------------------------------------------------------- View events
    /// <summary>Raised with the new sort descriptors whenever the sorting changes (by header click or
    /// through the programmatic API). Useful for persisting the view alongside <see cref="GetState"/>.</summary>
    [Parameter] public EventCallback<IReadOnlyList<BitDataGridSortDescriptor>> OnSortChange { get; set; }

    /// <summary>
    /// Raised with a fresh <see cref="GetState"/> snapshot once the grid has re-rendered after anything that snapshot
    /// captures changed - the sorting, filters, quick search, grouping and which groups are open, the page and page
    /// size, and the columns' order, widths and visibility - whether by the user or through the programmatic API.
    /// It is the one hook a persisted view needs (Radzen's <c>SettingsChanged</c>, Telerik's <c>OnStateChanged</c>,
    /// MUI X's <c>onStateChange</c>): save the snapshot here and hand it back to <see cref="ApplyStateAsync"/> later.
    /// <see cref="ApplyStateAsync"/> itself does not raise it.
    /// </summary>
    [Parameter] public EventCallback<BitDataGridState> OnStateChange { get; set; }

    /// <summary>
    /// Raised with the rows of the view across every page (see <see cref="GetViewItems"/>) once the grid has
    /// re-rendered after they changed - the search, the filters or the sorts took rows in or out or put them in another
    /// order, or <see cref="Items"/> did - so a map or a chart of the same rows can stay in step with the grid. Rows are
    /// told apart by <see cref="KeyField"/> (by reference without one), so a source handing over new instances of the
    /// same rows on every render needs a <see cref="KeyField"/> not to be taken for a new view each time. Raised only in
    /// the modes that work the view out of <see cref="Items"/> (a list, a tree, or an <see cref="IQueryable{T}"/>, where
    /// a change that can alter the view costs a query of the whole of it, unless one page holds it all); server
    /// (<see cref="OnRead"/>) and infinite-scrolling (<see cref="OnLoadMore"/>) modes only ever hold a window of it,
    /// which <see cref="GetViewItemsAsync"/> reads in full. The list handed over is read-only.
    /// </summary>
    [Parameter] public EventCallback<IReadOnlyList<TItem>> OnViewChange { get; set; }

    // --------------------------------------------------------------- Paging
    /// <summary>Splits the rows into pages and renders the pager. Ignored while grouping, in tree mode and with
    /// <see cref="OnLoadMore"/>, which show every row they hold.</summary>
    [Parameter] public bool Pageable { get; set; }

    /// <summary>Where the pager renders: below the rows (the default), above them, or both.</summary>
    [Parameter] public BitPlacement PagerPlacement { get; set; } = BitPlacement.Bottom;

    /// <summary>The number of rows per page. Default: 20.</summary>
    [Parameter] public int PageSize { get; set; } = 20;

    /// <summary>The page sizes the pager's dropdown offers; the <see cref="PageSize"/> in effect is added when it is not among them.</summary>
    [Parameter] public int[] PageSizeOptions { get; set; } = { 10, 20, 50, 100 };

    /// <summary>Lets the columns be reordered: drag a header (mouse, touch or pen), press Ctrl+Left/Right on anything
    /// focused in it, or use the move buttons of the column chooser (<see cref="ShowColumnChooser"/>).</summary>
    [Parameter] public bool Reorderable { get; set; }

    /// <summary>Lets the columns be resized: drag the edge of a header, double-click it to fit the content, or focus it
    /// - it is a separator - and use Left/Right (Shift for bigger steps), Home/End for MinWidth/MaxWidth and Enter to fit.</summary>
    [Parameter] public bool Resizable { get; set; }

    // ----------------------------------------------------- Row appearance
    /// <summary>
    /// Optional per-row CSS class selector, appended to the row's own classes - the conditional
    /// row styling every professional grid offers (AG Grid's <c>rowClassRules</c>, MUI X's
    /// <c>getRowClassName</c>). Return <c>null</c> for no extra class.
    /// </summary>
    [Parameter] public Func<TItem, string?>? RowClass { get; set; }

    /// <summary>The minimum height of a row in pixels - with <see cref="Virtualize"/>, the exact height of every row. Default: 36.</summary>
    [Parameter] public float RowHeight { get; set; } = 36f;

    /// <summary>
    /// Optional per-row height selector (in pixels). Mirrors react-data-grid's functional
    /// <c>rowHeight</c>. Ignored while <see cref="Virtualize"/> is enabled, which requires a
    /// uniform <see cref="RowHeight"/>.
    /// </summary>
    [Parameter] public Func<TItem, float>? RowHeightSelector { get; set; }

    /// <summary>
    /// Enables drag-and-drop row reordering using native HTML drag-and-drop (no JS interop).
    /// Provide <see cref="OnRowReorder"/> to persist the new order.
    /// </summary>
    [Parameter] public bool RowReorderable { get; set; }

    /// <summary>Optional per-row inline style selector, appended to the row's layout style.
    /// Return <c>null</c> for no extra style.</summary>
    [Parameter] public Func<TItem, string?>? RowStyle { get; set; }

    /// <summary>
    /// How long (in milliseconds) the search box waits after the last keystroke before applying the
    /// term, so a grid searches as the user types without re-querying on every character. Default:
    /// 300. Set <c>0</c> to apply each keystroke immediately - sensible for a small in-memory grid,
    /// but a busy one against <see cref="OnRead"/> or an <see cref="IQueryable{T}"/> provider issues
    /// one request per character. Mirrors MUI X's <c>debounceMs</c> on its quick filter.
    /// </summary>
    [Parameter] public int SearchDebounce { get; set; } = 300;

    /// <summary>The quick-search term, as a two-way bindable value. Setting it applies the search
    /// exactly as typing into the search box would; the search box itself is only rendered when
    /// <see cref="ShowSearchBox"/> is set, so this can also drive an external search field.</summary>
    [Parameter] public string? SearchText { get; set; }

    /// <summary>Raised whenever the quick-search term changes.</summary>
    [Parameter] public EventCallback<string?> SearchTextChanged { get; set; }

    /// <summary>The selected rows, as a two-way bindable list. Tracked by <see cref="KeyField"/>, so a selection
    /// survives a refresh that hands the grid new instances of the same rows.</summary>
    [Parameter] public IReadOnlyList<TItem>? SelectedItems { get; set; }

    /// <summary>Raised with the new selection whenever it changes.</summary>
    [Parameter] public EventCallback<IReadOnlyList<TItem>> SelectedItemsChanged { get; set; }

    // ------------------------------------------------------------- Selection
    /// <summary>How rows are selected: not at all, by a row click (Single; a click on a control in a cell selects
    /// nothing, see <see cref="OnRowClick"/>), or by a checkbox column with a select-all box (Multiple). Single makes the cells keyboard-navigable (<see cref="CellNavigation"/>), so Space can select the
    /// focused row.</summary>
    [Parameter] public BitSelectionMode SelectionMode { get; set; } = BitSelectionMode.None;

    /// <summary>
    /// Gives every data cell a native tooltip carrying its full text, so a value the column is too
    /// narrow to show stays readable on hover. Overridable per column with
    /// <c>BitDataGridColumn.ShowTooltip</c>; only cells rendering the column's own value get one
    /// (a <c>Template</c> owns its markup, and its tooltip with it).
    /// </summary>
    [Parameter] public bool ShowCellTooltips { get; set; }

    /// <summary>Renders the toolbar button that opens the column chooser, which shows, hides and - with Reorderable -
    /// moves the columns.</summary>
    [Parameter] public bool ShowColumnChooser { get; set; }

    /// <summary>Renders the toolbar button that exports every matching row to CSV.</summary>
    [Parameter] public bool ShowCsvExport { get; set; }

    // -------------------------------------------------------- Master detail
    /// <summary>
    /// Renders the expand/collapse toggle column on the inline-start edge of every row while a
    /// <see cref="DetailTemplate"/> is set. Default: <c>true</c>. Turn it off to drive the detail
    /// rows purely from the row itself (<see cref="ExpandDetailOnRowClick"/>) or from code
    /// (<see cref="ToggleDetailAsync"/> and friends); the detail rows still render, only the toggle
    /// column disappears.
    /// </summary>
    [Parameter] public bool ShowDetailToggle { get; set; } = true;

    /// <summary>Renders an Excel (.xlsx) export button in the toolbar. The export is generated
    /// in-process with no external dependency; in server mode it covers all matching rows.</summary>
    [Parameter] public bool ShowExcelExport { get; set; }

    /// <summary>Renders the footer row with the columns' aggregates (see <c>BitDataGridColumn.Aggregate</c>).</summary>
    [Parameter] public bool ShowFooter { get; set; }

    /// <summary>Renders the header rows (column titles, header groups and the filter row). Default: true.</summary>
    [Parameter] public bool ShowHeader { get; set; } = true;

    /// <summary>
    /// Renders a narrow leading column numbering the rows, the line-number gutter every desktop grid
    /// offers (AG Grid's row numbers, Syncfusion's row-index column). The number is the row's position
    /// in the whole dataset, so it keeps counting across pages, scrolled virtual windows and
    /// infinite-scroll batches rather than restarting at each page. It is chrome, not data: exports and
    /// clipboard copies never carry it.
    /// </summary>
    [Parameter] public bool ShowRowNumbers { get; set; }

    /// <summary>
    /// Renders a quick-search box in the toolbar that filters rows across <b>every</b> searchable
    /// column at once (the grid-wide counterpart of the per-column filter row). Matching is
    /// case-insensitive and runs against each column's formatted display text, so what the user sees
    /// is what they can search for. In server and infinite-scrolling modes the term is forwarded as
    /// <see cref="BitDataGridReadRequest.Search"/>; in queryable mode it is translated into an OR of
    /// <c>Contains</c> predicates over the string-typed columns so the provider runs it at the source.
    /// Mirrors MUI X's Quick Filter and AG Grid's Quick Filter.
    /// </summary>
    [Parameter] public bool ShowSearchBox { get; set; }

    /// <summary>Renders the toolbar, which hosts the Clear filters button while a filter is on. The other toolbar
    /// features (search, the filter builder, export, the column chooser, Add, ToolbarTemplate) show it on their own, and a bar with nothing
    /// in it takes no room.</summary>
    [Parameter] public bool ShowToolbar { get; set; }

    // -------------------------------------------------------- Feature toggles
    /// <summary>Lets a header click sort by its column. Overridable per column. Default: true.</summary>
    [Parameter] public bool Sortable { get; set; } = true;

    // ---------------------------------------------------------- Localization
    /// <summary>All user-visible strings rendered by the grid. Assign a customized
    /// <see cref="BitDataGridStrings"/> to localize the UI; defaults to English.</summary>
    [Parameter] public BitDataGridStrings Strings { get; set; } = new();

    /// <summary>Shades every other row. Default: true.</summary>
    [Parameter, ResetClassBuilder] public bool Striped { get; set; } = true;

    /// <summary>Custom CSS styles for the different parts of the grid.</summary>
    [Parameter, ResetStyleBuilder] public BitDataGridClassStyles? Styles { get; set; }

    /// <summary>Renders the toolbar's buttons - Add row, Clear filters, Filter builder, the CSV and Excel exports and Columns - as icons
    /// alone, for a compact toolbar. Each button's text (<see cref="Strings"/>) stays its accessible name and is shown in a
    /// tooltip on hover, on keyboard focus and on a touch. A button given no icon of its own draws a built-in one, from a
    /// font the package ships: Add, ClearFilter, Filter, TextDocument, ExcelDocument and ColumnOptions.</summary>
    /// <remarks>Each button takes its icon from a pair of parameters - <c>XIcon</c> for an external icon library (a
    /// ligature set like Material Icons included), <c>XIconName</c> for the Fluent UI icon set of the
    /// <c>Bit.BlazorUI.Icons</c> nuget package - shown beside the text, or in place of it in this mode. A name is drawn by
    /// that package's stylesheet, so the app links it, and is written as a literal (a <c>BitIconName</c> constant) for a
    /// trimmed publish to keep its glyph; a button left without either keeps its built-in glyph, which needs
    /// neither.</remarks>
    [Parameter] public bool ToolbarIconOnly { get; set; }

    /// <summary>Custom content at the start of the toolbar, before the built-in controls.</summary>
    [Parameter] public RenderFragment? ToolbarTemplate { get; set; }

    /// <summary>When tree mode is active, controls whether nodes start expanded. Default: collapsed.
    /// Ignored in lazy mode (<see cref="ChildrenProvider"/> or <see cref="OnLoadChildren"/>), where children aren't
    /// known up front.</summary>
    [Parameter] public bool TreeInitiallyExpanded { get; set; }

    // --------------------------------------------------------- Virtualization
    /// <summary>
    /// Renders only the rows in (and near) the viewport. Requires a fixed <see cref="Height"/> and a
    /// uniform <see cref="RowHeight"/>. In client mode the current view is virtualized in memory; in
    /// server mode (<see cref="OnRead"/>) with paging disabled, row windows are fetched on demand
    /// through <see cref="OnRead"/> as the user scrolls, so arbitrarily large remote datasets can be
    /// browsed without a pager. A grouped view is virtualized as well: its group rows are rows like the others,
    /// <see cref="RowHeight"/> tall, with their title, count and aggregates kept on one line.
    /// <para>
    /// Because the scroll math assumes every row is exactly <see cref="RowHeight"/> tall, anything that
    /// makes a row taller breaks it: <see cref="RowHeightSelector"/> and <see cref="WrapCellText"/> are
    /// ignored while this is on, and an expanded <see cref="DetailTemplate"/> row is not accounted for -
    /// pair master-detail with paging rather than with virtualization.
    /// </para>
    /// </summary>
    [Parameter] public bool Virtualize { get; set; }

    /// <summary>
    /// Renders only the columns in (and near) the horizontal viewport, replacing scrolled-out runs
    /// with spacer cells - for grids with very many columns. Column x-positions are computed from
    /// pixel widths, so give columns explicit px <c>Width</c>s (non-px widths fall back to their
    /// resize default). Not applied while column header groups or per-row <c>ColSpan</c>s are used
    /// (both can span across the skipped runs); keyboard cell navigation can only reach rendered
    /// columns while this is active.
    /// </summary>
    [Parameter] public bool VirtualizeColumns { get; set; }

    /// <summary>
    /// Lets long cell values wrap onto several lines instead of being clipped to one, with each row
    /// growing to fit its tallest cell - the "auto wrap / auto row height" every professional grid
    /// offers (AG Grid's <c>wrapText</c> + <c>autoHeight</c>, Syncfusion's AutoWrap). Column headers
    /// wrap too, so a long title no longer ellipsises. Overridable per column with
    /// <c>BitDataGridColumn.WrapText</c>. Not compatible with <see cref="Virtualize"/>, which requires
    /// every row to be exactly <see cref="RowHeight"/> tall.
    /// </summary>
    [Parameter] public bool WrapCellText { get; set; }

    // ---------------------------------------------------------------- State
    private readonly List<BitDataGridColumn<TItem>> _columns = new();
    private readonly Dictionary<string, BitDataGridColumn<TItem>> _columnsById = new();
    private readonly List<BitDataGridSortDescriptor> _sorts = new();
    private readonly List<BitDataGridFilterDescriptor> _filters = new();
    private readonly List<BitDataGridGroupDescriptor> _groups = new();
    // Per-column operator chosen in the filter-operator dropdown, and the raw editor text it applies
    // to (kept so an operator change can re-apply the current filter text under the new operator).
    private readonly Dictionary<string, BitDataGridFilterOperator> _filterOps = new();
    private readonly Dictionary<string, string?> _filterRaw = new();
    // The active quick-search term (the grid-wide counterpart of the per-column filters), and the last
    // SearchText parameter value seen, so a parent-driven change is applied exactly once.
    private string? _search;
    private string? _lastSearchParameter;
    // What the search box shows. Tracked separately from the applied term because the box applies its
    // input on a debounce: rendering the applied term would let a render that lands mid-burst reset the
    // input to the last *applied* text and swallow the characters typed since. Null means "no input of
    // its own yet", so the box falls back to the applied term (initial render, a programmatic search).
    private string? _searchBoxText;
    // Tracks the selected rows by their key (via GetKey) rather than by object reference, so a
    // selection survives data refreshes that produce new TItem instances with the same key.
    private HashSet<TItem>? _selectedSet;
    private HashSet<TItem> _selected => _selectedSet ??= new HashSet<TItem>(new KeySelectionComparer(GetKey));
    // Expanded detail rows, keyed the same way as the selection so an expanded row survives a data
    // refresh that produces a new TItem instance with the same key.
    private HashSet<TItem>? _expandedDetailsSet;
    private HashSet<TItem> _expandedDetails => _expandedDetailsSet ??= new HashSet<TItem>(new KeySelectionComparer(GetKey));
    // Group expand/collapse is stored as a set of exceptions to the current default rather than as the
    // collapsed paths, so "collapse all"/"expand all" (and GroupsInitiallyCollapsed) are a single flag
    // flip that also discards every stale path from a previous grouping.
    private readonly HashSet<object> _groupStateOverrides = new();
    private bool _groupsCollapsedByDefault;
    private bool _lastGroupsInitiallyCollapsed;

    // The row a Shift+click selection range extends from, and whether the pending selection change
    // was initiated with Shift held (captured on mousedown, which precedes the checkbox's change event).
    // _hasSelectionAnchor is tracked separately from the value: TItem may be a value type, where
    // default(TItem) is not null and a "is not null" check would treat the never-set field as a real anchor.
    private TItem? _selectionAnchor;
    private bool _hasSelectionAnchor;
    // The key of the row whose checkbox took a Shift+mousedown, or null. Keyed on the row rather than
    // held as a bare flag because a mousedown is not guaranteed to produce a change event (the pointer
    // can be released elsewhere): scoping the modifier to the row that captured it keeps an abandoned
    // gesture from arming an unrelated later selection.
    private object? _rangeSelectPendingKey;

    // tree mode
    private readonly HashSet<object> _expandedTree = new();
    private readonly Dictionary<object, (int Level, bool HasChildren)> _treeMeta = new();
    private List<TItem>? _treeRows;
    private bool _treeInitialized;
    // lazy tree mode (ChildrenProvider or OnLoadChildren): children fetched on first expand, cached by node key
    private readonly Dictionary<object, IReadOnlyList<TItem>> _loadedChildren = new();
    private readonly HashSet<object> _loadingNodes = new();
    // Which tree hierarchy the two sets above belong to: moved on whenever a new Items reference clears them, so a
    // lazy fetch started for the previous hierarchy can tell, once it returns, that its rows are gone.
    private int _treeGeneration;
    // Gives every OnLoadChildren fetch of the current hierarchy its token. Cancelled, and dropped for a new one, when
    // the generation moves on, and cancelled when the grid is disposed; never disposed, for the reason
    // ResetLoadCancellation gives.
    private CancellationTokenSource? _treeLoadCts;

    // cell navigation
    private TItem? _focusedRow;
    private int _focusedCol;
    private bool _focusPending;
    // Counts the requests for a cell to take the focus (RequestFocus): a request for the cell that had the last one is a
    // new one, which the rows tell apart by it (RowsRenderVersion).
    private int _focusRequest;

    private IReadOnlyList<TItem> _view = Array.Empty<TItem>();      // filtered + sorted (full)
    // The last sort of the client-side view, handed back when a refresh sorts the same rows by the same keys again.
    private readonly BitDataGridSortCache<TItem> _sortCache = new();
    private IReadOnlyList<TItem> _pageItems = Array.Empty<TItem>(); // current page slice
    // The rows OnViewChange was last raised with (a read-only copy: the view can be the parent's own list, changed in
    // place, and the handler gets this very list), and whether a refresh since the last render may have changed them.
    private IReadOnlyList<TItem>? _lastViewItems;
    private bool _viewMayHaveChanged;
    // The row RevealItemAsync scrolls into view once the render it asked for has put it on screen.
    private TItem? _revealItem;
    private bool _revealPending;
    private List<BitDataGridGroup<TItem>>? _viewGroups;
    private List<BitDataGridAggregateResult> _footerAggregates = new();
    // The total the last OnRead answer gave; null until one has come in, which a total of 0 is told apart from by.
    private int? _totalCount;
    // Whether Items has been given while not Loading, so an empty view is one the app loaded (see TotalCountPending).
    private bool _itemsLoaded;

    private int _currentPage = 1;
    private int _effectivePageSize;
    // The page size the user picked in the pager. Kept separate from the PageSize parameter (which a
    // component must never write to: the parent's next render would silently revert it). A subsequent
    // PageSize parameter change from the parent supersedes the user's choice.
    private int? _pageSizeOverride;
    private bool _showColumnChooserPanel;
    // Stable per-instance id tying the column-chooser toggle button (aria-controls/aria-expanded) to
    // the chooser panel it shows, so assistive tech can announce whether the chooser is open.
    private readonly string _columnChooserPanelId = $"bit-dtg-cc-{BitShortId.NewId()}";

    // Tracks external data inputs so we only (re)load when they actually change,
    // rather than on every parent re-render (which would loop in server mode).
    private bool _dataInitialized;
    private IEnumerable<TItem>? _lastItems;
    // Whether the source was a queryable one at the last parameter set (see DropWhatAQueryableSourceCannotDoAsync).
    private bool _lastQueryableSource;
    private int _lastPageSize;
    private BitSelectionMode? _lastSelectionMode;

    // editing
    private TItem? _editItem;
    private TItem? _pendingNew;
    private bool _isNewItem;
    // The one cell open in Cell mode (null in Row mode), and a counter identifying each edit, so a
    // focus-out reported by JS for an edit that is already over cannot commit the one opened after it.
    private string? _editColumnId;
    private int _editVersion;
    // The editor the focus moves into after the next render: a column id, or "" for the row's first editor.
    private string? _editorFocusRequest;
    // Whether that editor was opened by typing into its cell, so it takes the typed text in place of its value.
    private bool _editorFocusTyped;
    // The row whose command button takes the focus back once its Save/Cancel button is gone.
    private TItem? _commandFocusItem;
    private bool _commandFocusPending;
    private IJSObjectReference? _cellEditBlurHandle;
    private bool _cellEditBlurAttached;
    private Dictionary<string, object?>? _editSnapshot;
    // Built-in editors write into this buffer instead of the live object, so the row's data is only
    // mutated when the edit is committed - Cancel simply discards the buffer. (Custom EditTemplates
    // bind straight to the item and are covered by the snapshot/restore path instead.)
    private Dictionary<string, object?>? _editBuffer;
    // Per-column validation errors for the row being edited (conversion failures and Validate results).
    // While non-empty, committing is blocked and the messages render under their editors.
    private Dictionary<string, string>? _editErrors;

    // resizing
    private BitDataGridColumn<TItem>? _resizingColumn;
    private double _resizeStartX;
    // The direction the drag started in, so every move of one drag mirrors the delta the same way.
    private bool _resizeRtl;
    private double _resizeStartWidth;

    // reordering
    private BitDataGridColumn<TItem>? _dragColumn;
    private TItem? _dragRow;
    // touch/pen reorder (pointer events; mouse keeps native HTML5 DnD)
    // Shared .NET reference for every JS feature that calls back into this grid instance
    // (pointer reorder, horizontal scroll); disposed once in DisposeAsync.
    private DotNetObjectReference<BitDataGrid<TItem>>? _gridSelfRef;
    private IJSObjectReference? _pointerReorderHandle;
    private bool _pointerReorderAttached;
    private bool _nestedTargetsWatched;

    // select-all indeterminate state ("some but not all selected") is a DOM property, not an HTML
    // attribute, so Blazor markup can't express it; it is synced via a small JS call after render.
    private ElementReference _selectAllCheckbox;

    // The buttons of the toolbar, built on the first parameters and brought up to date by every later set of them
    // (UpdateToolbarButtons), so the grid's own renders - a sort, a keystroke of a filter, a page - resolve no icon and
    // build no class again. The column chooser's toggle also takes the focus back when Escape closes the panel.
    private ToolbarButton? _addRowButton;
    private ToolbarButton? _clearFiltersButton;
    private ToolbarButton? _filterBuilderButton;
    private ToolbarButton? _csvExportButton;
    private ToolbarButton? _excelExportButton;
    private ToolbarButton? _columnChooserButton;
    private bool? _lastIndeterminate;

    // Maps row key -> absolute 0-based position in the full data view, rebuilt whenever the view
    // changes. Backs aria-rowindex, which must reflect a row's position in the whole dataset when
    // paging/virtualization means the DOM holds only a subset of the rows.
    private Dictionary<object, int>? _rowIndexByKey;

    // Text pushed to the visually-hidden aria-live region so screen readers hear sort/filter/page
    // changes, which are otherwise silent view mutations.
    private string? _srAnnouncement;

    // infinite scrolling
    private readonly List<TItem> _infiniteItems = new();
    private bool _infiniteHasMore = true;
    private bool _infiniteLoading;
    private ElementReference _infiniteViewport;
    private ElementReference _infiniteSentinel;
    private DotNetObjectReference<BitDataGrid<TItem>>? _infiniteSelfRef;
    private IJSObjectReference? _infiniteHandle;
    private bool _infiniteObserverAttached;

    // server-side virtualization (Virtualize + OnRead without paging)
    private Virtualize<TItem>? _serverVirtualize;
    private bool _serverVirtualizeEmpty;
    // The first window of rows, read before Virtualize is mounted and rendered in its place until it has rows of its
    // own (see LoadServerHeadAsync); _serverHeadLoad is that read, still to be handed to Virtualize's first request.
    // _serverHeadLoading has placeholder rows stand in instead: while that read is in flight, or after a refresh
    // Virtualize has not answered yet.
    private BitDataGridReadResult<TItem>? _serverHead;
    private bool _serverHeadLoading;
    private Task? _serverHeadLoad;

    // The load version of the page read of a server grid (LoadServerDataAsync) in flight. It reads only while that is
    // still the current version: whatever replaced it - a newer read, another data mode - owns the busy state from then.
    private int _pageReadVersion = -1;
    // What OnRead threw on the last read, when OnReadError handles it: the error row stands in for the rows until a
    // read succeeds.
    private Exception? _readError;

    // True while the footer shows aggregates provided by the OnRead result (computed server-side over
    // the whole dataset); local per-page recomputation must not overwrite them.
    private bool _serverAggregates;

    // ------------------------------------------------- Column virtualization
    private const double ColumnOverscanPx = 200;
    // Hysteresis for the JS scroll reporter; kept below the overscan so a re-render always lands
    // before the user can scroll past the pre-rendered columns.
    private const double HScrollReportThresholdPx = 100;
    private IReadOnlyList<BitDataGridColumnSlot<TItem>>? _columnSlotsCache;
    private double _hScrollLeft;
    private double _hViewportWidth;
    private IJSObjectReference? _hScrollHandle;
    private bool _hScrollAttached;

    // Publishes the height of the sticky header and footer on the viewport (see BitDataGrid.ts), which the
    // stylesheet turns into scroll padding so a control scrolled into view is never left under them.
    private IJSObjectReference? _stickyBandsHandle;
    private bool _stickyBandsAttached;

    /// <summary>
    /// Column virtualization only engages once the viewport has been measured, and never together
    /// with column header groups or per-row column spans (both can span across a skipped run).
    /// Until then the slots are simply all visible columns, i.e. plain unvirtualized rendering.
    /// </summary>
    internal bool ColumnVirtualizationActive
        => VirtualizeColumns
        && _hViewportWidth > 0
        && !HasColumnGroups
        && !_columns.Any(c => c.ColSpan is not null);

    /// <summary>The horizontal render slots every row-like element iterates: all visible columns, or -
    /// while column virtualization is active - the on-screen window with spacers for skipped runs.</summary>
    internal IReadOnlyList<BitDataGridColumnSlot<TItem>> ColumnSlots => _columnSlotsCache ??= BuildColumnSlots();

    private IReadOnlyList<BitDataGridColumnSlot<TItem>> BuildColumnSlots()
    {
        var cols = VisibleColumns;
        var slots = new List<BitDataGridColumnSlot<TItem>>(cols.Count);

        if (!ColumnVirtualizationActive)
        {
            for (int i = 0; i < cols.Count; i++) slots.Add(new(cols[i], i, 0));
            return slots;
        }

        var windowStart = _hScrollLeft - ColumnOverscanPx;
        var windowEnd = _hScrollLeft + _hViewportWidth + ColumnOverscanPx;

        // Column x-positions start after the special (reorder/detail/select) columns; contiguous
        // scrolled-out runs collapse into a single spacer so total row width (and the scrollbar)
        // stays exactly the same.
        var x = SpecialStickyWidth;
        double pendingSpacer = 0;
        for (int i = 0; i < cols.Count; i++)
        {
            var column = cols[i];
            var width = ColumnPixelWidth(column);
            var rendered = IsSticky(column) || (x + width >= windowStart && x <= windowEnd);
            if (rendered)
            {
                if (pendingSpacer > 0)
                {
                    slots.Add(new(null, -1, pendingSpacer));
                    pendingSpacer = 0;
                }
                slots.Add(new(column, i, 0));
            }
            else
            {
                pendingSpacer += width;
            }
            x += width;
        }
        if (pendingSpacer > 0) slots.Add(new(null, -1, pendingSpacer));
        return slots;
    }

    /// <summary>Invoked from JavaScript when the viewport scrolls horizontally (or resizes), so the
    /// rendered column window can follow. RTL browsers report negative offsets - normalized here.</summary>
    [JSInvokable]
    public Task OnHorizontalScrollAsync(double scrollLeft, double clientWidth)
    {
        _hScrollLeft = Math.Abs(scrollLeft);
        _hViewportWidth = clientWidth;
        if (VirtualizeColumns)
        {
            _columnSlotsCache = null;
            StateHasChanged();
        }
        return Task.CompletedTask;
    }

    // Cancels superseded in-flight OnRead/OnLoadMore requests.
    private CancellationTokenSource? _loadCts;
    // Cancelled when the grid is disposed, for the reads a caller starts (GetViewItemsAsync) that are not superseded by
    // the grid's own loads.
    private readonly CancellationTokenSource _disposalCts = new();
    // Monotonic load version; bumped on every (re)load so a superseded response can detect it is stale.
    private int _loadVersion;
    // Moved on whenever a column registers, changes or goes, which can change the aggregates the footer declares; and
    // the version AggregatesNeedARead last looked at, so it reads again at most once for each.
    private int _aggregateColumnsVersion;
    private int _aggregatesCheckedFor;

    internal IReadOnlyList<BitDataGridColumn<TItem>> AllColumns => _columns;
    // Cached: VisibleColumns is read many times per render (per row, per cell, in layout helpers), so
    // rebuilding the filtered list on every access would allocate O(rows × cells) lists per render.
    // Every mutation of _columns or a column's visibility must call InvalidateVisibleColumns().
    internal IReadOnlyList<BitDataGridColumn<TItem>> VisibleColumns => _visibleColumnsCache ??= _columns.Where(c => c.Visible).ToList();
    private List<BitDataGridColumn<TItem>>? _visibleColumnsCache;
    private void InvalidateVisibleColumns()
    {
        _visibleColumnsCache = null;
        _columnSlotsCache = null;
        _hasColumnGroups = null;
        _rowHeaderColumn = null;
    }

    // Read by every row and cell, and changed by nothing but what InvalidateVisibleColumns is called for: a column's
    // Group and RowHeader are part of its presentation.
    private bool? _hasColumnGroups;
    private BitDataGridColumn<TItem>? _rowHeaderColumn;

    /// <summary>The column that heads the rows (RowHeader), else the first visible one; null without a visible column.</summary>
    internal BitDataGridColumn<TItem>? RowHeaderColumn
        => _rowHeaderColumn ??= VisibleColumns.FirstOrDefault(c => c.RowHeader) ?? VisibleColumns.FirstOrDefault();

    // ------------------------------------------------- What the rows draw

    // The rows and cells are handed the grid and their item, references, so every render of the grid gave each of them a
    // parameter pass and rendered all of them: a selection click, an arrow key or a page render with nothing new for the
    // grid rendered rows x columns. Each now renders only when what it draws changed: its own state (selected, edited,
    // expanded, its position, the focus on it; _BitDataGridRow.ShouldRender) or this version of everything the rows read
    // of the grid, which moves when any of it changes (RowsRenderInputs), when the data is refreshed (RefreshAsync), and
    // on any parameter pass while a template or a selector draws part of a row - a delegate that equals the one before
    // whenever its method and target do, whatever it reads of the page.
    private int _rowsRenderVersion;
    private RowsRenderInputs _rowsRenderInputs;
    private bool _rowsParametersPassed;
    // Moved by what changes the data the rows show without a new list of rows: a refresh (an item edited in place, the
    // list of an infinite grid read again), an edit committed into its item.
    private int _rowsDataVersion;
    // Moved by every change to the edit under way (a value typed, an error found), which only its row draws.
    private int _editStateVersion;

    internal int RowsRenderVersion => _rowsRenderVersion;

    internal int FocusRequest => _focusRequest;

    // The edit's state as the row being edited draws it.
    internal int EditStateVersion => _editStateVersion;

    private void RequestFocus()
    {
        _focusPending = true;
        _focusRequest++;
    }

    // The columns are given another parameters pass only with one of the grid's own, which is when their markup can have
    // changed: a render the grid asks for itself (a selection, a width dragged, a page of rows) ran the app's fragment
    // again, and with it every column's Property expression. In C#, since the Razor compiler takes an internal component
    // written in C# for an HTML element.
    private int _columnsVersion;

    private void RenderColumns(RenderTreeBuilder builder)
    {
        builder.OpenComponent<_BitDataGridColumnsGate>(0);
        builder.AddComponentParameter(1, nameof(_BitDataGridColumnsGate.Version), _columnsVersion);
        builder.AddComponentParameter(2, nameof(_BitDataGridColumnsGate.ChildContent), ChildContent);
        builder.AddComponentParameter(3, nameof(_BitDataGridColumnsGate.Columns), Columns);
        builder.AddComponentParameter(4, nameof(_BitDataGridColumnsGate.OnRendering), _columnsRendering ??= ColumnsRendering);
        builder.CloseComponent();
    }

    // The inline style of each pinned column, for the cells of every row: worked out as the grid renders, since what it is
    // made of (the columns before it and their widths) is drawn by the grid as well.
    private readonly Dictionary<BitDataGridColumn<TItem>, string> _frozenStyles = [];

    internal string CellFrozenStyle(BitDataGridColumn<TItem> column)
        => IsSticky(column) is false ? string.Empty : _frozenStyles.TryGetValue(column, out var style) ? style : FrozenStyle(column);

    // Called as the grid renders, ahead of its rows.
    private void UpdateRowsRenderVersion()
    {
        var passed = _rowsParametersPassed;
        _rowsParametersPassed = false;

        var columns = VisibleColumns;
        var frozen = string.Empty;
        _frozenStyles.Clear();
        var readsPage = RowClass is not null || RowStyle is not null || DetailTemplate is not null || IsRowSelectionDisabled is not null ||
                        RowHeightSelector is not null;
        foreach (var column in columns)
        {
            if (IsSticky(column)) frozen += _frozenStyles[column] = FrozenStyle(column);
            readsPage |= column.Template is not null || column.EditTemplate is not null || column.CellClassSelector is not null ||
                         column.CellStyleSelector is not null || column.ColSpan is not null || column.ValueText is not null;
        }

        // The rows an infinite grid appends to its one list change nothing of the ones before them, whose own positions the
        // rows compare themselves; every other change of that list comes with a refresh, which moves _rowsDataVersion.
        var appends = IsInfiniteMode;

        var inputs = new RowsRenderInputs(
            _rowsDataVersion, _view, appends ? 0 : _view.Count, _pageItems, appends ? 0 : _pageItems.Count, _pendingNew, columns, ColumnSlots, _aggregateColumnsVersion, frozen,
            Disabled, BitDataGridRowTexts.From(Strings), BitDataGridRowParts.From(Classes), BitDataGridRowParts.From(Styles), CellRole, CellNavigationActive, Editable, EditMode,
            SelectionMode, RowReorderEnabled, IsTreeMode, ShowDetailToggle, ExpandDetailOnRowClick, ShowRowNumbers, ShowCellTooltips,
            WrapCellText, Virtualize, RowHeight, OnCellClick.HasDelegate, OnCellDoubleClick.HasDelegate, OnCellContextMenu.HasDelegate,
            _editItem, _editVersion, _editColumnId, SelectStickyStyle, DetailStickyStyle, ReorderStickyStyle, CultureInfo.CurrentCulture,
            CultureInfo.CurrentUICulture, CultureInfo.CurrentCulture.DateTimeFormat, CultureInfo.CurrentCulture.NumberFormat, readsPage);

        if (inputs == _rowsRenderInputs && (passed is false || readsPage is false)) return;

        _rowsRenderInputs = inputs;
        _rowsRenderVersion++;
    }

    // The column of an item's row that is the grid's one tab stop, or -1 (CellTabIndex, a row at a time).
    internal int TabStopColumn(TItem item)
    {
        if (!CellNavigationActive) return -1;

        var rows = NavigableRows;
        if (_focusedRow is not null && FocusedRowVisible(rows) && FocusedColumnRendered())
            return KeyEquals(_focusedRow, item) ? _focusedCol : -1;

        return rows.Count > 0 && KeyEquals(rows[0], item) ? 0 : -1;
    }

    // The focus request a cell of an item's row is to take, or 0.
    internal int FocusRequestFor(TItem item) => _focusPending && _focusedRow is not null && KeyEquals(_focusedRow, item) ? _focusRequest : 0;

    // Everything of the grid the rows and cells read (UpdateRowsRenderVersion). References are compared as references. The cultures
    // are among them: the cells write their values, and an enum its display name, in the culture of the moment. A culture equals
    // another one of its name, a customized copy of it included, so the formats the values are written with stand beside it. So is whether
    // a template or a selector draws part of the rows, so that the last one taken away is not left drawn.
    private readonly record struct RowsRenderInputs(
        int DataVersion, object View, int ViewCount, object PageItems, int PageCount, object? PendingNew, object Columns, object Slots,
        int ColumnsVersion, string Frozen, bool Disabled, BitDataGridRowTexts Texts, BitDataGridRowParts Classes, BitDataGridRowParts Styles, string CellRole,
        bool CellNavigation, bool Editable, BitDataGridEditMode EditMode, BitSelectionMode SelectionMode, bool Reorder, bool Tree,
        bool DetailToggle, bool ExpandOnClick, bool RowNumbers, bool Tooltips, bool Wrap, bool Virtualize, float RowHeight,
        bool OnCellClick, bool OnCellDoubleClick, bool OnCellContextMenu, object? EditItem, int EditVersion, string? EditColumn,
        string SelectSticky, string DetailSticky, string ReorderSticky, CultureInfo Culture, CultureInfo UICulture,
        DateTimeFormatInfo DateFormat, NumberFormatInfo NumberFormat, bool ReadsPage);

    internal IReadOnlyList<BitDataGridSortDescriptor> Sorts => _sorts;
    // One data mode at a time, whatever the parameters name: OnRead wins over OnLoadMore, and either remote callback
    // over a tree (tree data comes through Items) - the misuse is reported once, never thrown.
    internal bool IsServerMode => OnRead is not null;
    internal bool IsInfiniteMode => OnLoadMore is not null && OnRead is null;
    /// <summary>Items is an <see cref="IQueryable{T}"/> the grid works the view out of. It decides what the grid offers
    /// (which columns sort, whether rows group or reorder), the same on every runtime, so a Native AOT app offers what
    /// the JIT build it was developed with does; <see cref="IsQueryableMode"/> decides how the view is worked out.</summary>
    internal bool IsQueryableSource => Items is IQueryable<TItem> && !IsTreeMode && !IsServerMode && !IsInfiniteMode;
    /// <summary>A queryable source whose filters/sorts/paging are translated into expression trees and executed by the
    /// provider (e.g. EF Core → SQL) instead of in memory. Where code cannot be generated at run time (Native AOT) the
    /// queryable is enumerated and processed in memory instead.</summary>
    internal bool IsQueryableMode => RuntimeFeature.IsDynamicCodeSupported && IsQueryableSource;
    internal bool IsTreeMode => OnRead is null && OnLoadMore is null && (ChildrenSelector is not null || IsLazyTreeMode);
    // ChildrenSelector wins over the lazy sources when more than one children source is given.
    private bool IsLazyTreeMode => ChildrenSelector is null && (ChildrenProvider is not null || OnLoadChildren is not null);
    internal bool IsEditing(TItem item) => _editItem is not null && KeyEquals(_editItem, item);
    internal bool IsRowSelected(TItem item) => _selected.Contains(item);
    /// <summary>Total number of rows in the current (filtered) view; the provider-reported total in
    /// server and queryable modes.</summary>
    public int TotalCount => IsServerMode ? _totalCount ?? 0 : IsQueryableMode ? _queryableTotal : _view.Count;
    private int _queryableTotal;
    // Paging is suppressed while grouping is active: the grouped view renders every row, so a pager
    // would misrepresent the data and leave page math out of sync with what is displayed. Treat paging
    // as off in that case so the pager UI, TotalPages and GoToPageAsync all agree with the rendered rows.
    // Tree mode also flattens every visible node without paging (ProcessTreeData ignores paging), so the
    // pager is suppressed there too to stay consistent with the rendered rows. Infinite-scrolling mode
    // streams batches with no paging UI and no known total, so paging is suppressed there as well.
    internal bool PagingActive => Pageable && _groups.Count == 0 && !IsTreeMode && !IsInfiniteMode;
    /// <summary>Total number of pages while paging is active; 1 otherwise.</summary>
    public int TotalPages => (!PagingActive || _effectivePageSize <= 0) ? 1 : Math.Max(1, (int)Math.Ceiling(TotalCount / (double)_effectivePageSize));

    /// <summary>The 1-based current page.</summary>
    public int CurrentPage => _currentPage;

    // The pager's first / previous and next / last buttons, each pair disabled by the one condition both of its
    // attributes read.
    private bool PreviousPagesDisabled => Disabled || CurrentPage <= 1;

    private bool NextPagesDisabled => Disabled || CurrentPage >= TotalPages;

    // Whether the total is 0 only because no rows have come in yet: the first of them are loading, or no read of them has
    // succeeded. The pager names no range and no page until it is known, rather than "0–0 of 0". Once it is, a total of 0
    // holds while the rows are read again, as any other does.
    private bool TotalCountPending => TotalCount == 0 && (IsServerMode ? _totalCount is null : Loading && !_itemsLoaded);

    /// <summary>
    /// The page sizes the pager dropdown offers. The size actually in effect is always among them:
    /// a <c>PageSize</c> that isn't one of the declared <see cref="PageSizeOptions"/> would otherwise
    /// leave the select with no matching option, so the browser would show the first one while the
    /// grid paged by a different number.
    /// </summary>
    internal IReadOnlyList<int> EffectivePageSizeOptions
    {
        get
        {
            var options = (PageSizeOptions ?? Array.Empty<int>()).Where(s => s > 0).Distinct().ToList();
            if (_effectivePageSize > 0 && _effectivePageSize != int.MaxValue && !options.Contains(_effectivePageSize))
                options.Add(_effectivePageSize);
            options.Sort();
            return options;
        }
    }
    internal IReadOnlyList<BitDataGridAggregateResult> FooterAggregates => _footerAggregates;
    internal TItem? PendingNewItem => _pendingNew;

    // ------------------------------------------------- Column registration
    // A column of a @foreach without @key is reused for whichever field comes to its place: removing the first of
    // [Name, Price, Stock] hands the first column Price and the second Stock while the third still holds Stock, and the
    // third leaves only once the render is over. So an id another column holds may be one that column is about to give
    // up, and nothing about the columns is decided until the render batch is over (SettleColumns): a column whose id
    // changes keeps its place and its registry entry until then, and one that registers under a taken id waits.
    private readonly List<BitDataGridColumn<TItem>> _waitingColumns = new();
    // Where an evicted column stood, so it goes back to its place once its id is its own again.
    private readonly Dictionary<BitDataGridColumn<TItem>, int> _evictedAt = new();
    // The ids of the columns that left since the columns last settled, whose sorts, filters and groups go with them
    // unless another column has taken the id over.
    private readonly HashSet<string> _releasedColumnIds = new();
    // The waiting columns reported, so each is reported once rather than every time the columns settle.
    private readonly HashSet<BitDataGridColumn<TItem>> _reportedIdClashes = new();
    private bool _columnsUnsettled;
    private bool _columnsSettleScheduled;

    internal void AddColumn(BitDataGridColumn<TItem> column)
    {
        if (_columns.Contains(column) || _waitingColumns.Contains(column)) return;

        // Never a second column under an id that is taken: overwriting the registry entry while both columns remain in
        // _columns would desync the two collections, so sort/filter/group/footer lookups (which resolve a column by id)
        // could resolve to the wrong instance. The column waits for the columns to settle instead - the one holding
        // the id may be giving it up - and so does every column registering while they are unsettled, so they join in
        // the order they rendered in.
        if (_columnsUnsettled || _columnsById.ContainsKey(column.Id))
        {
            _waitingColumns.Add(column);
            MarkColumnsUnsettled();
            return;
        }

        _columns.Add(column);
        _columnsById[column.Id] = column;
        InvalidateVisibleColumns();
        _aggregateColumnsVersion++;

        MarkViewStale();
    }

    // The columns of a grid register, and change, one at a time within one render, and working the view out for each of
    // them ran the whole of it - for a queryable source, its queries - once per column. So a column only notes that the
    // view is stale, and the grid's next render, which comes once all of them are in, works it out ahead of what it draws.
    private bool _viewStale;
    // Set until the columns have first rendered: a view worked out before them would be thrown away the moment they
    // register, so the grid's first render draws its columns alone and leaves the rest to the render they ask for.
    private bool _awaitingColumns;
    // Rows dropped from the same Items instance leave the per-row state after the render that noticed, as it may notify
    // the parent.
    private bool _rowStatePrunePending;
    private Action? _columnsRendering;

    private void MarkViewStale()
    {
        _viewStale = true;
        InvokeAsync(StateHasChanged);
    }

    // Called by the columns gate as it renders: the render asked for here is queued behind that one, so it finds every
    // column the grid's markup declares registered, and comes as well when it declares none.
    private void ColumnsRendering()
    {
        if (_awaitingColumns is false) return;

        _awaitingColumns = false;
        StateHasChanged();
    }

    // Called as the grid renders, ahead of everything that reads the view.
    private void UpdateStaleView()
    {
        if (_viewStale is false) return;
        _viewStale = false;

        // A column must not trigger a fresh data fetch in server/infinite modes: only the footer values are worked out
        // again, from the rows already loaded, so a late-registered footer column still gets its value. Server-provided
        // aggregates cover the whole dataset, and a page-local recomputation must not take their place.
        if (IsServerMode || IsInfiniteMode)
        {
            if (!_serverAggregates) _footerAggregates = BitDataGridDataProcessor.Aggregate(_pageItems, _columns);
            return;
        }

        _rowsDataVersion++;
        _appliedAdvancedFilterKey = FilterKey(_advancedFilter);
        ProcessClientData();
        _viewMayHaveChanged = true;
        _rowStatePrunePending = IsTreeMode is false;
    }

    /// <summary>
    /// Recomputes the grid's view and aggregates after a registered column's semantic parameters
    /// (Field/Aggregate/Format/AggregateFormat/Filterable) change without its <see cref="BitDataGridColumn{TItem}.Id"/>
    /// changing. Mirrors <see cref="AddColumn"/>'s mode-aware refresh so the active view never goes stale.
    /// </summary>
    internal void NotifyColumnChanged()
    {
        _aggregateColumnsVersion++;
        MarkViewStale();
    }

    internal void RemoveColumn(BitDataGridColumn<TItem> column)
    {
        // The columns unregister while they are being disposed, which also happens when the grid goes away with
        // them: dropping the descriptors they held would refresh, and in server mode re-query, a grid that is gone.
        if (IsDisposing) return;

        _reportedIdClashes.Remove(column);
        _evictedAt.Remove(column);
        if (_waitingColumns.Remove(column)) return;

        // Remove by the key the column is actually registered under: a column whose ColumnId/Field changed keeps its
        // old key until the columns settle.
        var key = RegisteredId(column);
        if (!_columns.Remove(column)) return;

        if (key is not null)
        {
            _columnsById.Remove(key);
            // What the id carries (its sorts, filters and groups, its filter editor's text) is decided once the
            // columns settle: another column of the same render may be taking the id over.
            _releasedColumnIds.Add(key);
        }
        InvalidateVisibleColumns();
        _aggregateColumnsVersion++;
        if (ReferenceEquals(_resizePressColumn, column)) _resizePressColumn = null;
        MarkColumnsUnsettled();
    }

    /// <summary>
    /// Called by a column whose <see cref="BitDataGridColumn{TItem}.Id"/> changed (its <c>ColumnId</c>/<c>Field</c>
    /// parameters were mutated after it registered). The column keeps its place and its registry entry until the
    /// columns settle, where it is re-keyed - a sort, filter or group follows it when nothing else holds the old id or
    /// held the new one - or, when the new id belongs to another column, leaves the grid until its id is unique.
    /// </summary>
    internal void UpdateColumnRegistration(BitDataGridColumn<TItem> column)
    {
        if (_columns.Contains(column) || _waitingColumns.Contains(column)) MarkColumnsUnsettled();
    }

    private string? RegisteredId(BitDataGridColumn<TItem> column)
    {
        if (_columnsById.TryGetValue(column.Id, out var byId) && ReferenceEquals(byId, column)) return column.Id;
        foreach (var (id, registered) in _columnsById)
        {
            if (ReferenceEquals(registered, column)) return id;
        }
        return null;
    }

    // The columns settle once the render batch that moved them is over: in the grid's OnAfterRenderAsync when the
    // grid rendered them, and otherwise (columns a component of the app renders inside the grid, which renders on its
    // own) on the next turn of the dispatcher - whichever comes first.
    private void MarkColumnsUnsettled()
    {
        _columnsUnsettled = true;
        if (_columnsSettleScheduled) return;
        _columnsSettleScheduled = true;
        _ = SettleColumnsSoonAsync();
    }

    private async Task SettleColumnsSoonAsync()
    {
        await Task.Yield();
        _columnsSettleScheduled = false;
        if (_columnsUnsettled && !IsDisposing) await InvokeAsync(SettleColumns);
    }

    // Decides the columns' ids at once, after every column of a render has taken its new parameters and every column
    // that left has gone: a column keeping its id keeps it ahead of one moving onto it, the columns moving take theirs
    // in order, the waiting ones join after them, and a column whose id is still taken waits for it to come free.
    // State belongs to the id - a sort, a filter or a group stays with the id while a column holds it, follows a
    // column renamed to an id nobody held, and goes with the last column holding it.
    private void SettleColumns()
    {
        if (_columnsUnsettled is false || IsDisposing) return;
        _columnsUnsettled = false;

        var previous = new Dictionary<BitDataGridColumn<TItem>, string>();
        foreach (var (id, column) in _columnsById) previous[column] = id;
        var previousIds = new HashSet<string>(_columnsById.Keys);
        previousIds.UnionWith(_releasedColumnIds);

        var settled = new Dictionary<string, BitDataGridColumn<TItem>>();
        foreach (var column in _columns)
        {
            if (previous.TryGetValue(column, out var id) && id == column.Id) settled[id] = column;
        }

        var evicted = new List<BitDataGridColumn<TItem>>();
        foreach (var column in _columns)
        {
            if (settled.TryGetValue(column.Id, out var holder))
            {
                if (ReferenceEquals(holder, column) is false) evicted.Add(column);
                continue;
            }
            settled[column.Id] = column;
        }

        var joined = new List<BitDataGridColumn<TItem>>();
        foreach (var column in _waitingColumns)
        {
            if (settled.TryAdd(column.Id, column)) joined.Add(column);
        }

        var membershipChanged = evicted.Count > 0 || joined.Count > 0 || _releasedColumnIds.Count > 0;
        foreach (var column in evicted)
        {
            _evictedAt[column] = _columns.IndexOf(column);
            _columns.Remove(column);
            _waitingColumns.Add(column);
        }
        foreach (var column in joined)
        {
            _waitingColumns.Remove(column);
            _reportedIdClashes.Remove(column);
            if (_evictedAt.Remove(column, out var index)) _columns.Insert(Math.Min(index, _columns.Count), column);
            else _columns.Add(column);
        }

        foreach (var column in _waitingColumns)
        {
            if (_reportedIdClashes.Add(column) is false) continue;
            BitDiagnostics.ReportMisuse(_serviceProvider, GetType(),
                $"Another column already has the id '{column.Id}'; the column is left out until its id is unique. " +
                $"Column ids (ColumnId/Field) must be unique.");
        }

        // A column renamed to an id nobody held, from one nobody holds any more, takes the old id's state along.
        var renamed = new Dictionary<string, string>();
        var movedColumns = new List<BitDataGridColumn<TItem>>();
        foreach (var column in _columns)
        {
            if (previous.TryGetValue(column, out var oldId) is false || oldId == column.Id) continue;
            movedColumns.Add(column);
            if (settled.ContainsKey(oldId) is false && previousIds.Contains(column.Id) is false) renamed[oldId] = column.Id;
        }

        _columnsById.Clear();
        foreach (var (id, column) in settled) _columnsById[id] = column;
        _releasedColumnIds.Clear();

        if (membershipChanged is false && movedColumns.Count == 0) return;

        var descriptorsChanged = false;
        foreach (var (oldId, newId) in renamed)
        {
            // Descriptors are immutable on ColumnId, so the affected entries are rebuilt under the new id.
            for (int i = 0; i < _sorts.Count; i++)
            {
                if (_sorts[i].ColumnId == oldId)
                {
                    _sorts[i] = new BitDataGridSortDescriptor { ColumnId = newId, Direction = _sorts[i].Direction, Priority = _sorts[i].Priority };
                    descriptorsChanged = true;
                }
            }
            for (int i = 0; i < _filters.Count; i++)
            {
                if (_filters[i].ColumnId == oldId)
                {
                    _filters[i] = new BitDataGridFilterDescriptor { ColumnId = newId, Operator = _filters[i].Operator, Value = _filters[i].Value };
                    descriptorsChanged = true;
                }
            }
            for (int i = 0; i < _groups.Count; i++)
            {
                if (_groups[i].ColumnId == oldId)
                {
                    _groups[i] = new BitDataGridGroupDescriptor { ColumnId = newId, Direction = _groups[i].Direction };
                    descriptorsChanged = true;
                }
            }
            CancelFilterDebounce(oldId);
            if (_filterOps.Remove(oldId, out var op)) _filterOps[newId] = op;
            if (_filterRaw.Remove(oldId, out var raw)) _filterRaw[newId] = raw;
        }

        // The ids no column holds any more take their state with them, so later refreshes and remote reads no longer
        // carry descriptors for a column that is gone, and a later column taking the id does not inherit a stale
        // operator or filter text.
        foreach (var id in previousIds)
        {
            if (settled.ContainsKey(id) || renamed.ContainsKey(id)) continue;
            _filterOps.Remove(id);
            _filterRaw.Remove(id);
            CancelFilterDebounce(id);
            if (_sorts.RemoveAll(s => s.ColumnId == id) + _filters.RemoveAll(f => f.ColumnId == id) + _groups.RemoveAll(g => g.ColumnId == id) > 0)
                descriptorsChanged = true;
        }

        // A server-sortable template column that lost its ColumnId now goes by a generated id, which no server orders
        // by: its sort goes rather than travel under that id.
        var sortDropped = false;
        foreach (var column in movedColumns) sortDropped |= DropSortWithoutKey(column);
        if (descriptorsChanged && sortDropped is false) Reprioritize();

        InvalidateVisibleColumns();
        _aggregateColumnsVersion++;

        // Rebuild the view/aggregates the same mode-aware way AddColumn does. In server/infinite modes a changed
        // descriptor (or a column read under another id) changes the active query, so the remote data is read again;
        // otherwise only the aggregates and the render need refreshing, as when a column registers.
        if (sortDropped)
        {
            InvokeAsync(RefreshWithoutDroppedSortAsync);
        }
        else if ((IsServerMode || IsInfiniteMode) && descriptorsChanged is false && movedColumns.Count == 0)
        {
            if (!_serverAggregates)
            {
                _footerAggregates = BitDataGridDataProcessor.Aggregate(_pageItems, _columns);
            }
            InvokeAsync(StateHasChanged);
        }
        else
        {
            InvokeAsync(RefreshAsync);
        }
    }

    // The conflicting data sources reported so far, so each is reported once rather than on every parameter set.
    private bool _reportedRemoteModes;
    private bool _reportedTreeWithRemote;
    private bool _reportedChildrenSources;
    private bool _reportedShortTotal;

    private void ReportConflictingDataModes()
    {
        if (OnRead is not null && OnLoadMore is not null && !_reportedRemoteModes)
        {
            _reportedRemoteModes = true;
            BitDiagnostics.ReportMisuse(_serviceProvider, GetType(),
                $"{nameof(OnRead)} (server mode) and {nameof(OnLoadMore)} (infinite-scrolling mode) are both set; " +
                $"the grid reads through {nameof(OnRead)} and ignores {nameof(OnLoadMore)}. Provide only one data callback.");
        }

        var childrenSources = (ChildrenSelector is null ? 0 : 1) + (ChildrenProvider is null ? 0 : 1) + (OnLoadChildren is null ? 0 : 1);

        if (childrenSources > 0 && (OnRead is not null || OnLoadMore is not null) && !_reportedTreeWithRemote)
        {
            _reportedTreeWithRemote = true;
            BitDiagnostics.ReportMisuse(_serviceProvider, GetType(),
                $"Tree mode ({nameof(ChildrenSelector)}/{nameof(ChildrenProvider)}/{nameof(OnLoadChildren)}) cannot be combined with " +
                $"{nameof(OnRead)} or {nameof(OnLoadMore)}; the grid reads through the remote callback and shows no tree. " +
                $"Tree data must be provided through {nameof(Items)}.");
        }

        if (childrenSources > 1 && !_reportedChildrenSources)
        {
            _reportedChildrenSources = true;
            BitDiagnostics.ReportMisuse(_serviceProvider, GetType(),
                $"Only one of {nameof(ChildrenSelector)}, {nameof(ChildrenProvider)} and {nameof(OnLoadChildren)} can be used at a time; " +
                $"the grid uses {(ChildrenSelector is not null ? nameof(ChildrenSelector) : nameof(OnLoadChildren))} and ignores the rest.");
        }
    }

    // ------------------------------------------------------- Lifecycle
    protected override async Task OnParametersSetAsync()
    {
        _rowsParametersPassed = true;
        _columnsVersion++;

        // Applied first: every decision below reads the parameters, and a cascaded one is a parameter like any other.
        CascadingParameters?.UpdateParameters(this);

        // The razor markup dereferences Strings unconditionally; tolerate an explicit null.
        Strings ??= new BitDataGridStrings();

        UpdateToolbarButtons();

        _filterBuilder?.GridChanged();

        // Without a handler the rows OnViewChange was last raised with are of no use, and holding them would keep every
        // row of that view alive; a handler bound (again) is told the view after the render, whatever it last was.
        if (!OnViewChange.HasDelegate) _lastViewItems = null;
        else if (_lastViewItems is null) _viewMayHaveChanged = true;

        if (Items is not null && !Loading) _itemsLoaded = true;

        // Server mode (OnRead) and infinite-scrolling mode (OnLoadMore) drive paging, total count and ARIA state in
        // mutually exclusive ways, tree mode flattens the bound Items and never calls the remote callbacks, and the
        // synchronous selector and the async lazy providers resolve children in incompatible ways. A grid given more
        // than one of them does not throw: IsServerMode/IsInfiniteMode/IsTreeMode/IsLazyTreeMode pick one (OnRead,
        // then OnLoadMore, then the tree; ChildrenSelector, then OnLoadChildren, then ChildrenProvider), and the
        // developer is told once.
        ReportConflictingDataModes();

        // The parent owns the quick-search term while it binds SearchText, so an actual parameter
        // change is applied like a user edit. _lastSearchParameter shadows the parameter (not the
        // applied term), so a parent that never binds it can't clear a search the user typed.
        var searchChanged = false;
        if (SearchText != _lastSearchParameter)
        {
            _lastSearchParameter = SearchText;
            var incoming = string.IsNullOrWhiteSpace(SearchText) ? null : SearchText;
            if (incoming != _search)
            {
                _search = incoming;
                _searchBoxText = incoming;
                _currentPage = 1;
                searchChanged = true;
            }
        }

        var advancedFilterChanged = TakeAdvancedFilterParameters();

        // Grouping starts collapsed or expanded per the parameter; a later Expand/CollapseAllGroupsAsync
        // flips the same default, and a parameter change re-establishes it (dropping the per-group
        // exceptions, which belong to the previous default).
        if (!_dataInitialized || GroupsInitiallyCollapsed != _lastGroupsInitiallyCollapsed)
        {
            _lastGroupsInitiallyCollapsed = GroupsInitiallyCollapsed;
            _groupsCollapsedByDefault = GroupsInitiallyCollapsed;
            _groupStateOverrides.Clear();
            _groupExpansionVersion++;
        }

        // A PageSize parameter change from the parent supersedes any page size the user picked in the pager.
        if (PageSize != _lastPageSize) _pageSizeOverride = null;
        _effectivePageSize = Pageable ? Math.Max(1, _pageSizeOverride ?? PageSize) : int.MaxValue;

        // Reset the current selection whenever the selection mode changes
        // (e.g. switching between Single and Multiple), since the previous
        // selection no longer makes sense under the new semantics.
        if (_lastSelectionMode is not null && _lastSelectionMode != SelectionMode)
        {
            // A parent may change SelectionMode and provide SelectedItems in the same render cycle.
            // When selection is controlled, apply the (mode-normalized) incoming selection directly
            // without first emitting a transient cleared selection back to the parent.
            if (SelectedItems is not null)
            {
                ApplyControlledSelection();
            }
            else if (_selected.Count > 0)
            {
                // Uncontrolled: the previous selection no longer fits the new mode, so clear and notify.
                _selected.Clear();
                await NotifySelectionAsync();
            }
        }
        else if (SelectedItems is not null)
        {
            ApplyControlledSelection();
        }
        _lastSelectionMode = SelectionMode;

        // Expanded detail rows are controlled the same way as the selection: while the parent binds
        // ExpandedDetailItems it owns the state, so it is re-applied on every parameter set.
        if (ExpandedDetailItems is not null) ApplyControlledExpandedDetails();

        // A source that became a queryable one neither groups nor sorts by a delegate (GroupingAllowed, HasSortKey), on
        // any runtime: what an earlier source left of either goes, and is reported, rather than linger with no header
        // left to undo it - keeping paging off for a flat view, and reporting a sort the view does not apply.
        var queryableSource = IsQueryableSource;
        var dropped = queryableSource && !_lastQueryableSource && await DropWhatAQueryableSourceCannotDoAsync();
        _lastQueryableSource = queryableSource;

        // Only (re)load data when an external input that affects it actually changes.
        // Refreshing on every parameter set would cause an infinite loop in server mode:
        // OnRead -> caller StateHasChanged -> parent re-render -> OnParametersSetAsync -> OnRead...
        // In client mode there is no such loop, but working the view out again - search, filter, sort, aggregates,
        // groups, the row map - on a parent render that changed nothing of it cost a pass over every item. So it is
        // worked out again when the Items reference or count changes, or a parameter the view is made with
        // (ClientViewInputs); an item edited in place, the count kept, shows after RefreshAsync. A sequence whose count
        // cannot be read without enumerating it is worked out again every time.
        // A queryable source is treated like server mode: every refresh re-executes the query against the provider (a
        // database round trip), so only a genuinely changed input may trigger one.
        // Noted on every pass, whatever else changed, so the next pass compares against this one.
        var clientViewChanged = !IsServerMode && !IsInfiniteMode && Items is not IQueryable<TItem> && ClientViewInputsChanged();
        var inputsChanged = !ReferenceEquals(Items, _lastItems)
            || PageSize != _lastPageSize
            // A quick-search term arriving through the SearchText parameter changes the view exactly
            // like a filter does, so it must reload even in the modes that only refresh on real input
            // changes (server, infinite and queryable).
            || searchChanged
            || advancedFilterChanged
            || clientViewChanged;
        if (!_dataInitialized || inputsChanged || dropped)
        {
            // A genuinely new Items reference means a new tree hierarchy: clear the tree bootstrap
            // state so ProcessTreeData re-applies TreeInitiallyExpanded to the new roots instead of
            // carrying over the previous source's expand/collapse state.
            if (IsTreeMode && !ReferenceEquals(Items, _lastItems))
            {
                _treeInitialized = false;
                _expandedTree.Clear();
                _treeFilterCollapsed.Clear();
                // A new hierarchy invalidates lazily-fetched children of the previous one, so the fetches still out for
                // it can stop.
                _loadedChildren.Clear();
                _loadingNodes.Clear();
                _treeGeneration++;
                _treeLoadCts?.Cancel();
                _treeLoadCts = null;
            }

            // A replaced client-side data source drops rows for good; prune per-row state keyed on the
            // old rows (selection, expanded details) so removed items neither linger in SelectedItems
            // nor stay strongly referenced (preventing GC) through these sets.
            if (_dataInitialized && !ReferenceEquals(Items, _lastItems) && !IsServerMode && !IsInfiniteMode && !IsTreeMode)
            {
                await PruneStaleRowStateAsync();
            }

            // The view of a client grid waits for the columns it is made with (see _awaitingColumns).
            var awaitsColumns = !_dataInitialized && !IsServerMode && !IsInfiniteMode && _columns.Count == 0 &&
                                (ChildContent is not null || Columns is not null);

            _lastItems = Items;
            _lastPageSize = PageSize;
            _dataInitialized = true;

            if (awaitsColumns)
            {
                _awaitingColumns = true;
                _viewStale = true;
            }
            else
            {
                await RefreshAsync();
            }
        }
    }

    // The parameters the view of a client grid is made with, noted on each pass (see OnParametersSetAsync). Delegates are
    // compared as Equals does - their method and target - so a lambda Razor makes anew over the same page is the same one.
    private ClientViewInputs _clientViewInputs;
    private bool _clientViewInputsNoted;

    private bool ClientViewInputsChanged()
    {
        var inputs = new ClientViewInputs(CountOf(Items), Pageable, KeyField, ChildrenSelector, ChildrenProvider, HasChildrenSelector, OnLoadChildren,
                                          TreeInitiallyExpanded, GroupsInitiallyCollapsed, Sortable, Filterable, Groupable, MultiSort, AllowUnsorted,
                                          CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture, CultureInfo.CurrentCulture.DateTimeFormat,
                                          CultureInfo.CurrentCulture.NumberFormat);

        // A sequence that is not a collection has no count to compare, so it is worked out again every time, as it was.
        var changed = _clientViewInputsNoted is false || inputs.ItemsCount < 0 || inputs != _clientViewInputs;
        _clientViewInputs = inputs;
        _clientViewInputsNoted = true;
        return changed;
    }

    // The number of items without enumerating them, or -1 for a sequence that is not a collection.
    private static int CountOf(IEnumerable<TItem>? items) => items switch
    {
        null => 0,
        IReadOnlyCollection<TItem> collection => collection.Count,
        ICollection<TItem> collection => collection.Count,
        _ => -1
    };

    private readonly record struct ClientViewInputs(int ItemsCount, bool Pageable, Delegate? KeyField, Delegate? ChildrenSelector, Delegate? ChildrenProvider,
                                                    Delegate? HasChildrenSelector, Delegate? OnLoadChildren, bool TreeInitiallyExpanded,
                                                    bool GroupsInitiallyCollapsed, bool Sortable, bool Filterable, bool Groupable, bool MultiSort,
                                                    bool AllowUnsorted, CultureInfo Culture, CultureInfo UICulture, DateTimeFormatInfo DateFormat,
                                                    NumberFormatInfo NumberFormat);

    /// <summary>
    /// Recomputes the data view (filter → sort → group → page). A grid of <see cref="Items"/> works its view out again on
    /// its own when the Items reference or count changes, or another parameter the view is made with; an item edited in
    /// place, the count kept, shows once this is called.
    /// </summary>
    public Task RefreshAsync() => RefreshAsync(viewRowsKept: false);

    // viewRowsKept: what changed only moves which rows of the view are on screen - another page or page size, a tree
    // branch opened or closed - so the rows OnViewChange reports, every page's and every branch's, are as they were.
    private async Task RefreshAsync(bool viewRowsKept)
    {
        // What the rows show may have changed in place (RowsRenderVersion).
        _rowsDataVersion++;
        _appliedAdvancedFilterKey = FilterKey(_advancedFilter);

        if (IsInfiniteMode)
        {
            // True infinite scroll: reset the accumulated rows and load the first batch.
            // Further batches are appended as the user scrolls toward the end.
            await ResetInfiniteAsync();
            return;
        }

        if (UseServerVirtualization)
        {
            // Virtualize owns data fetching in this mode: ask it to discard its cached windows and
            // re-query through the ItemsProvider with the current sorts/filters. Before the first
            // render the reference is still null, and Virtualize will not ask for a row until its JS
            // has measured the viewport - which a prerender never gets to - so the first window is
            // read here instead, the way the paged server mode reads its first page.
            if (_serverVirtualize is not null)
            {
                // Rows read ahead belong to the query being replaced, and so does a read of them still in flight:
                // superseding it (a new load version) keeps it from committing the old query's rows, total and
                // aggregates over the ones Virtualize is about to read. Done unconditionally: _serverHeadLoading
                // can already be cleared by a window Virtualize answered while that read is still pending.
                // Stand-ins still on screen (Virtualize has not answered yet) turn into placeholders rather than
                // going: Virtualize renders nothing until its JS has measured, so dropping them would blank the body.
                var standInsShown = _serverHead is not null || _serverHeadLoading;
                ResetLoadCancellation();
                _serverHead = null;
                _serverHeadLoad = null;
                _serverHeadLoading = standInsShown;
                await _serverVirtualize.RefreshDataAsync();
            }
            else
            {
                await (_serverHeadLoad = LoadServerHeadAsync());
            }
            StateHasChanged();
            return;
        }

        if (IsServerMode)
        {
            await LoadServerDataAsync();
        }
        else
        {
            _viewStale = false;
            ProcessClientData();

            // The parent may drop rows by mutating the same Items instance in place, which leaves the
            // reference unchanged - so OnParametersSetAsync's replaced-source prune never fires for it
            // and the removed rows would stay selected/expanded (and strongly referenced). Pruning here
            // covers that path too; tree sources keep their own expand state and are left alone.
            if (!IsTreeMode) await PruneStaleRowStateAsync();

            // Whether the rows did change is worked out once, after the render (see TakeViewChange), however many
            // refreshes led up to it.
            if (!viewRowsKept) _viewMayHaveChanged = true;
        }
        StateHasChanged();
    }

    // The rows of the view when they differ from the ones OnViewChange was last raised with, or null when they do not,
    // when nothing handles the event, or when the grid holds only a window of the view. Compared rather than raised on
    // every refresh: a list source refreshes on every render of the parent, which the callback itself re-renders - and
    // compared by KeyEquals, so a parent handing over new instances of the same rows does not raise it all over again.
    private IReadOnlyList<TItem>? TakeViewChange()
    {
        if (!OnViewChange.HasDelegate || IsServerMode || IsInfiniteMode)
        {
            _lastViewItems = null;
            return null;
        }

        var rows = GetSyncExportRows();
        if (_lastViewItems is not null && SameRows(_lastViewItems, rows)) return null;

        return _lastViewItems = Array.AsReadOnly(rows.ToArray());
    }

    // Whether two lists hold the same rows in the same order, told apart the way the grid tells rows apart.
    private bool SameRows(IReadOnlyList<TItem> a, IReadOnlyList<TItem> b)
    {
        if (a.Count != b.Count) return false;
        for (var i = 0; i < a.Count; i++)
        {
            if ((a[i] is null) != (b[i] is null) || (a[i] is not null && !KeyEquals(a[i], b[i]))) return false;
        }
        return true;
    }

    // ---------------------------------------------- Server-side virtualization
    /// <summary>
    /// Active when <see cref="Virtualize"/> is combined with server mode and paging is off: row windows
    /// are fetched on demand through <see cref="OnRead"/> as the user scrolls, so the whole remote
    /// dataset is browsable without a pager and without loading it all.
    /// </summary>
    internal bool UseServerVirtualization => Virtualize && IsServerMode && !Pageable;

    private async ValueTask<ItemsProviderResult<TItem>> ProvideVirtualizedRowsAsync(ItemsProviderRequest request)
    {
        // Virtualize's first request starts inside the window already read to render before it was mounted (see
        // LoadServerHeadAsync), so that window answers as much of it as it holds and only the rows past it are read -
        // the window is sized for an assumed viewport, which the measured one rarely matches exactly. It answers once:
        // every later request reads afresh, as it always has.
        BitDataGridReadResult<TItem>? head = null;
        if (request.Count > 0 && _serverHeadLoad is { } headLoad)
        {
            _serverHeadLoad = null;
            try
            {
                await headLoad;
            }
            catch
            {
                // A failed read was already reported by the RefreshAsync that awaited it; this request reads afresh.
            }

            if (_serverHead is { } h && request.StartIndex < h.Items.Count)
            {
                head = h;
            }
        }

        // A failure the grid handles itself takes this Virtualize out of the page (see FailReadAsync), so a request it
        // made before that - one waiting on the window read ahead of it, say - is not read: Retry reads afresh.
        if (_readError is not null) return new ItemsProviderResult<TItem>(Array.Empty<TItem>(), _totalCount ?? 0);

        BitDataGridReadResult<TItem>? result;
        if (head is null)
        {
            result = await ReadServerWindowAsync(request.StartIndex, request.Count, request.CancellationToken);
        }
        else
        {
            var end = Math.Min(request.StartIndex + request.Count, head.TotalCount);
            var fromHead = head.Items.Skip(request.StartIndex).Take(Math.Max(0, end - request.StartIndex)).ToList();
            var restStart = request.StartIndex + fromHead.Count;
            if (restStart >= end)
            {
                result = new BitDataGridReadResult<TItem>(fromHead, head.TotalCount) { Aggregates = head.Aggregates };
            }
            else
            {
                var rest = await ReadServerWindowAsync(restStart, end - restStart, request.CancellationToken);
                // The later read is the one that counts: rows deleted since the window was read leave a total that
                // can no longer hold every row the two reads returned, so the rows past it go rather than make a
                // result that is larger than its own total.
                if (rest is null)
                {
                    result = null;
                }
                else
                {
                    List<TItem> merged = [.. fromHead, .. rest.Items];
                    var room = Math.Max(0, rest.TotalCount - request.StartIndex);
                    if (rest.TotalCount > 0 && merged.Count > room) merged.RemoveRange(room, merged.Count - room);
                    result = new BitDataGridReadResult<TItem>(merged, rest.TotalCount) { Aggregates = rest.Aggregates };
                }
            }
        }

        // An OnRead that never observes the token can still complete normally after cancellation.
        // Mirroring LoadServerDataAsync's stale-response guard, bail out before committing anything so
        // this superseded window can't overwrite state the newer request owns.
        if (result is null || request.CancellationToken.IsCancellationRequested)
            return new ItemsProviderResult<TItem>(Array.Empty<TItem>(), _totalCount ?? 0);

        var previousAggregates = _footerAggregates;
        CommitServerWindow(result, request.StartIndex);

        // The empty message and the footer render outside the Virtualize component (which only
        // re-renders its own rows), so surface total-count transitions into/out of empty and changed
        // footer aggregates with an explicit re-render - as well as the end of the rows rendered in
        // Virtualize's place, which it now has rows of its own to replace. That render is deferred
        // until Virtualize has rendered those rows (this method returns them to it first): dropping
        // the stand-ins sooner would blank the body in between. A window without rows (the empty one
        // Virtualize asks for when refreshed before its JS has measured) gives it nothing to replace
        // them with, so they stay - unless there is nothing to show at all.
        var empty = result.TotalCount == 0;
        var footerChanged = ShowFooter && !FooterAggregatesEqual(previousAggregates, _footerAggregates);
        var standInsDropped = (_serverHead is not null || _serverHeadLoading) && (result.Items.Count > 0 || empty);
        if (standInsDropped)
        {
            _serverHead = null;
            _serverHeadLoading = false;
            if (_retryFocusVersion == _focusVersion) RequestFocus();
            _retryFocusVersion = -1;
        }
        if (empty != _serverVirtualizeEmpty || footerChanged || standInsDropped)
        {
            _serverVirtualizeEmpty = empty;
            _ = InvokeAsync(async () =>
            {
                await Task.Yield();
                StateHasChanged();
            });
        }

        return new ItemsProviderResult<TItem>(result.Items, result.TotalCount);
    }

    /// <summary>
    /// Reads the first window of a server-virtualized grid before Virtualize is mounted. Virtualize asks for no row
    /// until its JS has measured the viewport, which never happens before the grid is interactive (a prerender, a
    /// static SSR page), so these rows are rendered in its place - the same read the paged server mode makes for its
    /// first page - and then handed to Virtualize's own first request.
    /// </summary>
    private async Task LoadServerHeadAsync()
    {
        var read = CreateServerWindowRequest(0, EstimatedRowWindow, ResetLoadCancellation());
        // Capture this request's version right after ResetLoadCancellation; a newer one supersedes it.
        var version = _loadVersion;
        _serverHead = null;
        _serverHeadLoading = true;
        StateHasChanged();

        BitDataGridReadResult<TItem> result;
        try
        {
            result = await OnRead!(read);
        }
        catch (OperationCanceledException) when (read.CancellationToken.IsCancellationRequested)
        {
            // Superseded by a newer request, which owns the loading state.
            if (version == _loadVersion) _serverHeadLoading = false;
            return;
        }
        catch (Exception) when (JS.IsRuntimeInvalid())
        {
            // Before the page is interactive this read runs on the server, where an OnRead written for the browser
            // (a relative URL against an HttpClient with no BaseAddress) commonly fails - a read Virtualize alone
            // never made there. The placeholders stay up and Virtualize's own first request, made in the browser
            // once it has measured, reads the window again; a failure there is the grid's own and is reported.
            return;
        }
        catch (Exception exception) when (OnReadError.HasDelegate)
        {
            // A read a newer one replaced failing late is no news: the newer one tells how it went.
            if (version != _loadVersion) return;
            _serverHeadLoading = false;
            await FailReadAsync(exception);
            return;
        }
        catch
        {
            if (version == _loadVersion) _serverHeadLoading = false;
            throw;
        }
        if (version != _loadVersion) return;

        _serverHeadLoading = false;
        _readError = null;
        _serverHead = result;
        _serverVirtualizeEmpty = result.TotalCount == 0;
        CommitServerWindow(result, 0);
    }

    // Reads a window of a server-virtualized grid for Virtualize; null when a newer window superseded it, or when the
    // read failed and the grid handles that itself.
    private async Task<BitDataGridReadResult<TItem>?> ReadServerWindowAsync(int skip, int take, CancellationToken cancellationToken)
    {
        try
        {
            return await OnRead!(CreateServerWindowRequest(skip, take, cancellationToken));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Superseded by a newer scroll window; Virtualize discards this result, so the content is
            // irrelevant - the caller just keeps the last known total.
            return null;
        }
        catch (Exception exception) when (OnReadError.HasDelegate)
        {
            // Virtualize can have several windows out at once; the first to fail reports it, and takes Virtualize out
            // of the page with the others still waiting on theirs.
            if (_readError is null && cancellationToken.IsCancellationRequested is false)
            {
                await FailReadAsync(exception);
                StateHasChanged();
            }
            return null;
        }
    }

    // What a failed read the grid handles itself leaves: no rows, the error row in their place (with a Retry that reads
    // them again), the failure told to screen readers, and to the app through OnReadError. The total read before stays,
    // so the pager still pages. A server-virtualized grid takes its Virtualize out of the page: the error row stands in
    // for it, and Retry reads the first window ahead of a new one, the way the grid's first render does. A read that
    // fails once the grid is going away has no rows left to stand in for, and no one to tell.
    private async Task FailReadAsync(Exception exception)
    {
        if (IsDisposing) return;

        _readError = exception;
        _pageItems = [];
        _view = [];
        RebuildRowIndexMap(_pageItems, 0);
        ReconcileEditState();
        if (UseServerVirtualization)
        {
            _serverVirtualize = null;
            _serverHead = null;
            _serverHeadLoad = null;
            _serverHeadLoading = false;
        }
        Announce(Strings.ReadErrorText);
        await OnReadError.InvokeAsync(exception);
    }

    /// <summary>Whether the error row stands in for the rows: the last read failed, and the app handles that.</summary>
    internal bool ReadErrorShown => _readError is not null && IsServerMode;

    /// <summary>Whether the grid is reading the rows it shows through <see cref="OnRead"/>: a page, or the first window of
    /// a virtualized grid - which Virtualize's own placeholders stand in for while it reads the later ones.</summary>
    internal bool IsReading => _pageReadVersion == _loadVersion || _serverHeadLoading;

    // Reads the rows again after a failure. A read already on its way is waited out instead (the button is marked
    // disabled meanwhile, not made so, so it keeps the focus it holds, and keeps it when this read fails too). When the
    // rows come back the button goes with the error row, so the focus moves to their first cell, where a cell can take
    // it, rather than falling to the page.
    private async Task RetryReadAsync()
    {
        if (Disabled || IsReading) return;

        await RefreshAsync();

        if (_readError is null && CellNavigationActive && NavigableRows is { Count: > 0 } rows && VisibleColumns.Count > 0)
        {
            _focusedRow = rows[0];
            _focusedCol = 0;
            _focusVersion++;
            RequestFocus();
            // A virtualized grid shows the rows read ahead until Virtualize has rows of its own, and those replace the
            // cell the focus goes to: it goes to theirs then, unless it has moved on to another cell since.
            if (UseServerVirtualization) _retryFocusVersion = _focusVersion;
        }
    }

    // The focus version RetryReadAsync left the focus at, for the rows Virtualize renders in place of the ones read
    // ahead to take it over from them; -1 when there is none to take over.
    private int _retryFocusVersion = -1;

    // A server read asks for the aggregates the footer shows (BitDataGridReadRequest.Aggregates), but the first one goes
    // out before the columns register, and a column can change its aggregate later. So once the columns have rendered,
    // a data source that computes aggregates (its last result had them) and left out one the columns now declare is
    // read again, asking for it: at most once for each change of the columns, so a source that never returns that
    // aggregate costs one read, not one per render. A source that returns no aggregates is never read again for them:
    // the footer aggregates its rows itself, as before.
    private bool AggregatesNeedARead()
    {
        if (!IsServerMode || !_serverAggregates || _aggregatesCheckedFor == _aggregateColumnsVersion) return false;
        if (IsReading || _readError is not null || IsDisposing) return false;

        _aggregatesCheckedFor = _aggregateColumnsVersion;
        return BitDataGridDataProcessor.AggregateDescriptors(_columns)
            .Any(d => !_footerAggregates.Any(a => a.ColumnId == d.ColumnId && a.Type == d.Type));
    }

    private BitDataGridReadRequest CreateServerWindowRequest(int skip, int take, CancellationToken cancellationToken) => new()
    {
        Skip = skip,
        Take = take,
        Sorts = _sorts.Where(s => s.Direction != BitDataGridSortDirection.None).OrderBy(s => s.Priority).ToList(),
        Filters = _filters.ToList(),
        Groups = _groups.ToList(),
        Search = _search,
        AdvancedFilter = AdvancedFilterForRequest(),
        // Every window commits the result's aggregates to the footer (CommitServerWindow).
        Aggregates = BitDataGridDataProcessor.AggregateDescriptors(_columns),
        CancellationToken = cancellationToken
    };

    // Makes a window of a server-virtualized grid its current rows.
    private void CommitServerWindow(BitDataGridReadResult<TItem> result, int startIndex)
    {
        _totalCount = result.TotalCount;

        // The loaded window doubles as the grid's "current rows" so select-all, keyboard navigation
        // and page-scoped CSV export keep operating on what is actually rendered.
        _view = result.Items;
        _pageItems = result.Items;

        // Prefer aggregates the data source computed over the whole filtered dataset (mirroring
        // LoadServerDataAsync); the local fallback covers only the loaded window.
        _serverAggregates = result.Aggregates is not null;
        _footerAggregates = result.Aggregates?.ToList() ?? BitDataGridDataProcessor.Aggregate(result.Items, _columns);

        RebuildRowIndexMap(result.Items, startIndex);
        ReconcileEditState();
    }

    /// <summary>
    /// The number of rows a virtualized grid renders before anything has been measured (see
    /// <see cref="BitVirtualizeWindow"/>), with the overscan of the Virtualize it renders its rows in.
    /// </summary>
    internal int EstimatedRowWindow => BitVirtualizeWindow.Estimate(RowHeight);

    // The CSS height, in px, of a spacer standing in for that many rows.
    private string SpacerHeight(int rows) => (Math.Max(0, rows) * RowHeight).ToString(CultureInfo.InvariantCulture);

    // The view RenderVirtualRows hands Virtualize, kept across renders while it views the same rows from the same row.
    private RowsAfter<TItem>? _rowsAfter;

    private RowsAfter<TItem> GetRowsAfter(IReadOnlyList<TItem> rows, int start) =>
        _rowsAfter is { } cached && ReferenceEquals(cached.Rows, rows) && cached.Start == start
            ? cached
            : _rowsAfter = new RowsAfter<TItem>(rows, start);

    // The entries of a grouped view RenderVirtualGroupedRows hands Virtualize, kept the same way.
    private RowsAfter<GroupedEntry>? _entriesAfter;

    private RowsAfter<GroupedEntry> GetEntriesAfter(IReadOnlyList<GroupedEntry> entries, int start) =>
        _entriesAfter is { } cached && ReferenceEquals(cached.Rows, entries) && cached.Start == start
            ? cached
            : _entriesAfter = new RowsAfter<GroupedEntry>(entries, start);

    // The rows of a list after its first ones, as the ICollection Virtualize takes, without copying them; an IList so
    // that the Skip/Take Virtualize reads its window with index straight into the list.
    private sealed class RowsAfter<TRow>(IReadOnlyList<TRow> rows, int start) : IList<TRow>
    {
        public IReadOnlyList<TRow> Rows => rows;

        public int Start => start;

        public TRow this[int index]
        {
            get => (uint)index < (uint)Count ? rows[start + index] : throw new ArgumentOutOfRangeException(nameof(index));
            set => throw new NotSupportedException();
        }

        public int Count => Math.Max(0, rows.Count - start);

        public bool IsReadOnly => true;

        public int IndexOf(TRow item)
        {
            var comparer = EqualityComparer<TRow>.Default;
            for (var i = 0; i < Count; i++)
            {
                if (comparer.Equals(rows[start + i], item)) return i;
            }
            return -1;
        }

        public bool Contains(TRow item) => IndexOf(item) >= 0;

        public void CopyTo(TRow[] array, int arrayIndex)
        {
            for (var i = 0; i < Count; i++) array[arrayIndex + i] = rows[start + i];
        }

        public IEnumerator<TRow> GetEnumerator()
        {
            for (var i = 0; i < Count; i++) yield return rows[start + i];
        }

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();

        public void Add(TRow item) => throw new NotSupportedException();
        public void Insert(int index, TRow item) => throw new NotSupportedException();
        public bool Remove(TRow item) => throw new NotSupportedException();
        public void RemoveAt(int index) => throw new NotSupportedException();
        public void Clear() => throw new NotSupportedException();
    }

    private static bool FooterAggregatesEqual(IReadOnlyList<BitDataGridAggregateResult> a, IReadOnlyList<BitDataGridAggregateResult> b)
    {
        if (a.Count != b.Count) return false;
        for (int i = 0; i < a.Count; i++)
        {
            if (a[i].ColumnId != b[i].ColumnId || a[i].FormattedValue != b[i].FormattedValue) return false;
        }
        return true;
    }

    private void ProcessClientData()
    {
        var source = Items ?? Enumerable.Empty<TItem>();
        PrepareAdvancedFilter();

        if (IsTreeMode)
        {
            _sortCache.Clear();
            ProcessTreeData(source);
            return;
        }

        if (RuntimeFeature.IsDynamicCodeSupported && source is IQueryable<TItem> queryable)
        {
            _sortCache.Clear();
            ProcessQueryableData(queryable);
            return;
        }

        var searched = BitDataGridDataProcessor.Search(WithoutNullRows(source), _search, _columns);
        var filtered = BitDataGridDataProcessor.Filter(searched, _filters, _columnsById);
        if (_advancedMatch is not null) filtered = filtered.Where(_advancedMatch).ToList();
        _view = _sortCache.Sort(filtered, _sorts, _columnsById);
        _footerAggregates = BitDataGridDataProcessor.Aggregate(_view, _columns);

        ClampPage();

        if (_groups.Count > 0)
        {
            _viewGroups = BitDataGridDataProcessor.Group(_view, _groups, _columnsById);
            _pageItems = _view; // grouping ignores paging in this implementation
        }
        else
        {
            _viewGroups = null;
            _pageItems = Pageable
                ? _view.Skip((_currentPage - 1) * _effectivePageSize).Take(_effectivePageSize).ToList()
                : _view;
        }

        // A grouped view shows its rows in group order, which is what the row numbers count by.
        RebuildRowIndexMap(_viewGroups is not null ? ViewInDisplayOrder : _pageItems,
            _groups.Count == 0 && Pageable ? (_currentPage - 1) * _effectivePageSize : 0);
        ReconcileEditState();
    }

    // A null entry of Items is no row: it has no value to show, sort, filter, search or export, and a row the grid cannot
    // render must not be counted by TotalCount, aria-rowcount, paging or SelectAll either. So it is left out before any of
    // them sees it, as the tree walk leaves out a null node. The list comes back as it is when it holds none, so the sort
    // cache keeps recognizing it.
    private static IReadOnlyList<TItem> WithoutNullRows(IEnumerable<TItem> source)
    {
        var rows = source as IReadOnlyList<TItem> ?? source.ToList();
        for (int i = 0; i < rows.Count; i++)
        {
            if (rows[i] is null) return rows.Where(row => row is not null).ToList();
        }
        return rows;
    }

    /// <summary>
    /// Executes the view against an <see cref="IQueryable{T}"/> source: filters and sorts are composed
    /// as expression trees and the page window is fetched with Skip/Take, so a remote provider
    /// (e.g. EF Core) runs them at the source and only the visible rows are materialized.
    /// Grouping and row reordering are unavailable in this mode (they need the full set in memory).
    /// </summary>
    private void ProcessQueryableData(IQueryable<TItem> source)
    {
        // A RequiresDynamicCode here would reach every app that renders the grid, through the members Blazor keeps of it.
        if (!RuntimeFeature.IsDynamicCodeSupported) return;

        source = ApplyAdvancedFilter(source);
        var query = BitDataGridQueryableProcessor.Apply(source, _search, _filters, _sorts, _columnsById);

        _queryableTotal = query.Count();
        ClampPage();

        var items = Pageable
            ? query.Skip((_currentPage - 1) * _effectivePageSize).Take(_effectivePageSize).ToList()
            : query.ToList();
        _view = items;
        _pageItems = items;
        _viewGroups = null;

        // Footer aggregates need the whole filtered set; enumerate it only when a column actually
        // requests an aggregate, since that is a second full query against the provider.
        _footerAggregates = _columns.Any(c => c.Aggregate != BitDataGridAggregateType.None || c.AggregateBy is not null)
            ? BitDataGridDataProcessor.Aggregate(
                BitDataGridQueryableProcessor.ApplyFilters(BitDataGridQueryableProcessor.ApplySearch(source, _search, _columns), _filters, _columnsById).ToList(), _columns)
            : new List<BitDataGridAggregateResult>();

        RebuildRowIndexMap(_pageItems, Pageable ? (_currentPage - 1) * _effectivePageSize : 0);
        ReconcileEditState();
    }

    /// <summary>
    /// Flattens the hierarchical source into the list of currently-visible rows, honouring
    /// per-sibling sorting, the active search, filters and filter tree, and the expand/collapse state. Paging and
    /// grouping do not apply in tree mode.
    /// </summary>
    private void ProcessTreeData(IEnumerable<TItem> roots)
    {
        // Lazy mode can't expand up-front: children aren't known until fetched on first expand.
        if (!_treeInitialized && TreeInitiallyExpanded && ChildrenSelector is not null)
        {
            ExpandTreeRecursive(roots);
            _treeInitialized = true;
        }

        // While a search or a column filter is active the hierarchy is pruned to the branches that
        // contain a match, and those branches start expanded whatever the user's own expand state
        // says - a match hidden behind a collapsed ancestor would look like no match at all. The
        // expand state itself is never written to, so it comes back untouched once the criteria are
        // cleared; a branch the user collapses while the criteria are applied is recorded separately
        // (see IsTreeRowExpanded), which is also what the chevron and aria-expanded read, so a row
        // never reports one state while rendering the other.
        // See TreeFilteringActive for why only the synchronous children selector qualifies.
        var filtering = TreeFilteringActive;
        SyncTreeFilterCollapse(filtering);
        _treeMatchCache = filtering ? new Dictionary<object, bool>() : null;
        _treeFilterOperands = filtering ? BitDataGridFilterOperand.From(_filters) : [];

        var flat = new List<TItem>();
        _treeMeta.Clear();
        WalkTree(roots, (item, ancestors, children) =>
        {
            // In lazy mode an unloaded node's expandability comes from HasChildrenSelector (the
            // children themselves don't exist locally yet). Once the children are loaded (or a
            // selector provides them) the real list wins, so a node whose fetch returned no
            // children drops its expand toggle even when the selector claimed it had some.
            var hasChildren = IsLazyTreeMode && children is null
                ? HasChildrenSelector?.Invoke(item) ?? false
                : children is { Count: > 0 };
            _treeMeta[GetKey(item)] = (ancestors.Count, hasChildren);
            flat.Add(item);
            return IsTreeRowExpanded(item) ? BitDataGridTreeStep.Into : BitDataGridTreeStep.Over;
        });

        _treeRows = flat;
        _view = flat;
        _pageItems = flat;
        _viewGroups = null;
        _footerAggregates = BitDataGridDataProcessor.Aggregate(flat, _columns);
        RebuildRowIndexMap(flat, 0);
        ReconcileEditState();
    }

    /// <summary>
    /// Walks the hierarchy the way the view shows it - every level sorted, and while a search or a filter is active only
    /// the branches that hold a match, all of a node's subtree when the node matched the criteria itself (the way Excel's
    /// and AG Grid's tree filters treat a matching group) - the one walk behind the rendered rows, the exports and
    /// RevealItemAsync, so they never disagree on which rows are in the view. <paramref name="visit"/> gets each node,
    /// the nodes it sits under (outermost first; a live list, copied to keep it) and its children as the view keeps them
    /// (null while a lazy node's are not loaded), and says whether to walk into them, past them or no further. A node is
    /// never walked into from beneath itself, so a self-referencing hierarchy ends.
    /// </summary>
    private void WalkTree(IEnumerable<TItem> roots, Func<TItem, IReadOnlyList<TItem>, IReadOnlyList<TItem>?, BitDataGridTreeStep> visit)
    {
        var filtering = TreeFilteringActive;
        var ancestors = new List<TItem>();
        var ancestorKeys = new HashSet<object>();
        IReadOnlyList<TItem> top = roots as IReadOnlyList<TItem> ?? roots.ToList();
        Walk(filtering ? top.Where(Kept).ToList() : top, keepAll: false);

        bool Kept(TItem node) => node is not null && KeepTreeNode(node);

        // Walks siblings the criteria already pruned; false once the visit has stopped the walk.
        bool Walk(IReadOnlyList<TItem> siblings, bool keepAll)
        {
            var sorted = _sorts.Count > 0 ? BitDataGridDataProcessor.Sort(siblings, _sorts, _columnsById) : siblings;
            foreach (var item in sorted)
            {
                if (item is null) continue;
                var key = GetKey(item);
                // A node turning up beneath itself is a cycle in the hierarchy, not another row.
                if (ancestorKeys.Contains(key)) continue;

                var subtreeKept = filtering && (keepAll || TreeNodeSelfMatches(item));
                var children = ResolveTreeChildren(item);
                if (filtering && !subtreeKept && children is { Count: > 0 }) children = children.Where(Kept).ToList();

                var step = visit(item, ancestors, children);
                if (step == BitDataGridTreeStep.Stop) return false;
                if (step == BitDataGridTreeStep.Over || children is not { Count: > 0 }) continue;

                ancestors.Add(item);
                ancestorKeys.Add(key);
                var finished = Walk(children, subtreeKept);
                ancestors.RemoveAt(ancestors.Count - 1);
                ancestorKeys.Remove(key);
                if (!finished) return false;
            }
            return true;
        }
    }

    // Memoizes KeepTreeNode for one pass over the hierarchy: a node's subtree is examined once even
    // though its ancestors, its own row and the export walk all ask about it. Rebuilt (or dropped)
    // on every ProcessTreeData, so a changed term or filter never reuses a stale verdict.
    private Dictionary<object, bool>? _treeMatchCache;

    // The filters as that pass compares the nodes with them.
    private List<BitDataGridFilterOperand> _treeFilterOperands = [];

    /// <summary>Whether tree rows can be pruned by the search/filters at all: the synchronous
    /// <see cref="ChildrenSelector"/> can be walked to find a match deeper in a collapsed branch,
    /// while a lazy tree's unloaded children (<see cref="ChildrenProvider"/>, <see cref="OnLoadChildren"/>) cannot
    /// be examined without fetching the whole tree - so a lazy tree keeps rendering unfiltered rather than pruning on
    /// a half-known hierarchy.</summary>
    internal bool TreeFilteringSupported => ChildrenSelector is not null;

    private bool TreeFilteringActive
        => IsTreeMode && TreeFilteringSupported && (_search is not null || _filters.Count > 0 || _advancedTree is not null);

    /// <summary>Whether the node itself satisfies the active search and filters, ignoring its
    /// descendants.</summary>
    private bool TreeNodeSelfMatches(TItem item)
        => BitDataGridDataProcessor.MatchesSearch(item, _search, _columns)
        && BitDataGridDataProcessor.MatchesFilters(item, _treeFilterOperands, _columnsById)
        && (_advancedMatch is null || _advancedMatch(item));

    /// <summary>Whether a node survives the active criteria: it matches them itself, or one of its
    /// descendants does (an ancestor is kept so the match it contains stays reachable).</summary>
    private bool KeepTreeNode(TItem item)
    {
        var key = GetKey(item);
        _treeMatchCache ??= new Dictionary<object, bool>();
        if (_treeMatchCache.TryGetValue(key, out var cached)) return cached;

        // Seed the entry before recursing so a self-referencing hierarchy terminates instead of
        // recursing forever.
        _treeMatchCache[key] = false;

        var keep = TreeNodeSelfMatches(item);
        if (!keep && ResolveTreeChildren(item) is { Count: > 0 } children)
        {
            foreach (var child in children)
            {
                if (child is not null && KeepTreeNode(child)) { keep = true; break; }
            }
        }

        _treeMatchCache[key] = keep;
        return keep;
    }

    /// <summary>
    /// The node's currently-known children: resolved through <see cref="ChildrenSelector"/> in
    /// synchronous mode, or from the lazy-load cache (null while not yet fetched) in provider mode.
    /// Materialized once because a selector may return a lazy or single-pass sequence.
    /// </summary>
    private IReadOnlyList<TItem>? ResolveTreeChildren(TItem item)
    {
        if (ChildrenSelector is not null)
            return ChildrenSelector(item) is { } c ? c as IReadOnlyList<TItem> ?? c.ToList() : null;

        return _loadedChildren.TryGetValue(GetKey(item), out var loaded) ? loaded : null;
    }

    private void ExpandTreeRecursive(IEnumerable<TItem> siblings)
    {
        foreach (var item in siblings)
        {
            // Snapshot the children once to avoid re-enumerating a lazy/single-pass sequence.
            var children = ChildrenSelector!(item) is { } c ? c as IReadOnlyList<TItem> ?? c.ToList() : null;
            if (children is not null && children.Count > 0)
            {
                _expandedTree.Add(GetKey(item));
                ExpandTreeRecursive(children);
            }
        }
    }

    // ------------------------------------------------------------- Tree view
    internal int TreeLevel(TItem item) => _treeMeta.TryGetValue(GetKey(item), out var m) ? m.Level : 0;
    internal bool TreeHasChildren(TItem item) => _treeMeta.TryGetValue(GetKey(item), out var m) && m.HasChildren;
    internal bool IsTreeExpanded(TItem item) => _expandedTree.Contains(GetKey(item));

    /// <summary>
    /// Whether the row renders its children expanded. While the tree is pruned by a search or a filter
    /// every surviving branch starts expanded, so the answer comes from the per-criteria collapse set
    /// rather than the user's own expand state, which is left untouched for when the criteria clear.
    /// The flattening walk, the chevron and <c>aria-expanded</c> all read this one answer, so a row
    /// never reports a state it is not rendering.
    /// </summary>
    internal bool IsTreeRowExpanded(TItem item)
        => TreeFilteringActive
            ? _treeFilterCollapsed.Contains(GetKey(item)) is false
            : IsTreeExpanded(item);

    // Branches the user collapsed by hand while the current criteria were applied. Kept apart from
    // _expandedTree so a collapse made against a pruned tree never rewrites the real expand state, and
    // dropped whenever the criteria change - a branch collapsed against one term must come back
    // expanded for the next one, which may keep it for an entirely different match.
    private readonly HashSet<object> _treeFilterCollapsed = new();
    private string? _treeFilterSignature;

    private void SyncTreeFilterCollapse(bool filtering)
    {
        // Joined with control characters no column id, operator name or typed value carries, so two
        // different sets of criteria can never come out with the same signature.
        var signature = filtering
            ? string.Join("\u0001", _filters.Select(f => $"{f.ColumnId}\u0002{f.Operator}\u0002{f.Value}").Prepend(_search ?? "").Append(_advancedTree is null ? "" : BitDataGridFilterJson.Write(_advancedFilter)))
            : null;
        if (signature == _treeFilterSignature) return;
        _treeFilterSignature = signature;
        _treeFilterCollapsed.Clear();
    }

    /// <summary>True while a lazy node's children are being fetched (renders a loading toggle).</summary>
    internal bool IsTreeNodeLoading(TItem item) => _loadingNodes.Contains(GetKey(item));

    internal async Task ToggleTreeNodeAsync(TItem item)
    {
        var key = GetKey(item);

        // While the tree is pruned every kept branch is expanded by the pruning itself, so the toggle
        // records the exception in the per-criteria collapse set instead of the real expand state.
        // Nothing is ever fetched here: pruning only runs on the synchronous ChildrenSelector, whose
        // children are all in hand already.
        if (TreeFilteringActive)
        {
            if (_treeFilterCollapsed.Remove(key) is false) _treeFilterCollapsed.Add(key);
            await RefreshAsync(viewRowsKept: true);
            return;
        }

        // Children a lazy node loads join the view; opening or closing a branch otherwise leaves its rows as they are.
        var childrenLoaded = false;
        if (_expandedTree.Add(key))
        {
            // Expanding a lazy node for the first time: fetch and cache its children. A re-entrant
            // toggle while the fetch is in flight is ignored so the provider isn't called twice.
            if (IsLazyTreeMode && !_loadedChildren.ContainsKey(key))
            {
                if (!_loadingNodes.Add(key))
                {
                    _expandedTree.Remove(key);
                    return;
                }
                StateHasChanged();
                // A new Items reference arriving while the fetch is out clears the caches for the new hierarchy
                // (OnParametersSetAsync), whose rows may reuse this key (KeyField). Nothing the fetch brings back
                // may then be cached, collapsed or unflagged under that key: it would show the old hierarchy's
                // children on the next expand without a fetch, or clear a newer fetch's loading flag.
                var generation = _treeGeneration;
                // Only OnLoadChildren takes a token, so ChildrenProvider's fetch keeps one that never cancels.
                var cancellationToken = OnLoadChildren is null ? CancellationToken.None : (_treeLoadCts ??= new()).Token;
                try
                {
                    var children = OnLoadChildren is not null
                        ? await OnLoadChildren(new() { Parent = item, CancellationToken = cancellationToken })
                        : await ChildrenProvider!(item);
                    if (generation != _treeGeneration) return;
                    _loadedChildren[key] = children as IReadOnlyList<TItem> ?? children?.ToList() ?? (IReadOnlyList<TItem>)Array.Empty<TItem>();
                    childrenLoaded = true;
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    // The grid cancelled this fetch itself, because the hierarchy it was for is gone or the grid is.
                    // That is not a failure, and there is nothing left to put back.
                    return;
                }
                catch
                {
                    // A failed fetch collapses the node again so a later expand retries, instead of
                    // caching an empty result that would permanently swallow the branch.
                    if (generation == _treeGeneration) _expandedTree.Remove(key);
                    throw;
                }
                finally
                {
                    if (generation == _treeGeneration) _loadingNodes.Remove(key);
                }
            }
        }
        else
        {
            _expandedTree.Remove(key);
        }
        await RefreshAsync(viewRowsKept: !childrenLoaded);
    }

    /// <summary>Expands every node in the tree. No-op outside tree mode. In lazy mode
    /// (<see cref="ChildrenProvider"/> or <see cref="OnLoadChildren"/>) only already-loaded branches expand -
    /// recursively fetching the whole tree could be unbounded.</summary>
    public async Task ExpandAllAsync()
    {
        if (!IsTreeMode) return;
        // A pruned tree renders from the collapse set, so dropping it is what "expand all" means there.
        _treeFilterCollapsed.Clear();
        _expandedTree.Clear();
        if (IsLazyTreeMode)
        {
            foreach (var key in _loadedChildren.Keys) _expandedTree.Add(key);
        }
        else
        {
            ExpandTreeRecursive(Items ?? Enumerable.Empty<TItem>());
        }
        await RefreshAsync(viewRowsKept: true);
    }

    /// <summary>Collapses every node in the tree. No-op outside tree mode.</summary>
    public async Task CollapseAllAsync()
    {
        if (!IsTreeMode) return;
        _expandedTree.Clear();
        // A pruned tree renders from the collapse set, so every branch currently on screen has to be
        // named in it for the collapse to be visible; the roots survive, as they do unfiltered.
        if (TreeFilteringActive)
        {
            foreach (var (key, meta) in _treeMeta)
            {
                if (meta.HasChildren) _treeFilterCollapsed.Add(key);
            }
        }
        await RefreshAsync(viewRowsKept: true);
    }

    // --------------------------------------------------- Infinite scrolling
    internal IReadOnlyList<TItem> InfiniteItems => _infiniteItems;
    internal bool InfiniteLoading => _infiniteLoading;
    internal bool InfiniteHasMore => _infiniteHasMore;

    /// <summary>Clears the accumulated rows and (re)loads the first batch. Used on init and whenever
    /// sorting/filtering changes in infinite-scrolling mode.</summary>
    private async Task ResetInfiniteAsync()
    {
        _infiniteItems.Clear();
        _infiniteHasMore = true;
        _infiniteLoading = false;
        _view = _infiniteItems;
        _pageItems = _infiniteItems;

        // Recompute footer aggregates against the now-empty list so ShowFooter doesn't keep displaying
        // totals from the pre-reset data while the first batch is still loading. LoadNextBatchAsync will
        // recompute them again once rows arrive.
        _footerAggregates = BitDataGridDataProcessor.Aggregate(_infiniteItems, _columns);

        // Bump the load version up-front so any batch still in flight from before this reset is
        // recognised as stale (by the version check in LoadNextBatchAsync) and won't append rows to
        // the freshly cleared list while we await scrollToTop below.
        _loadVersion++;

        if (_infiniteHandle is not null)
        {
            try { await _infiniteHandle.InvokeVoidAsync("scrollToTop"); }
            catch (JSException) { }
            catch (JSDisconnectedException) { }
        }

        await LoadNextBatchAsync();
    }

    /// <summary>
    /// Appends the next batch of rows. No total count is assumed: the end of the data is detected
    /// when a batch returns fewer rows than requested (or none at all). Re-entrancy is guarded so
    /// rapid scroll events coalesce into a single in-flight request. Returns <c>true</c> only when a
    /// batch was actually appended (so callers can decide whether a viewport re-check is warranted);
    /// a no-op call (load already in flight, no more data, or a superseded/cancelled request) returns
    /// <c>false</c>.
    /// </summary>
    private async Task<bool> LoadNextBatchAsync()
    {
        if (!IsInfiniteMode || _infiniteLoading || !_infiniteHasMore) return false;

        _infiniteLoading = true;
        StateHasChanged();

        var batch = Math.Max(1, LoadMoreBatchSize);
        var read = new BitDataGridReadRequest
        {
            Skip = _infiniteItems.Count,
            Take = batch,
            Sorts = _sorts.Where(s => s.Direction != BitDataGridSortDirection.None).OrderBy(s => s.Priority).ToList(),
            Filters = _filters.ToList(),
            Groups = _groups.ToList(),
            Search = _search,
            AdvancedFilter = AdvancedFilterForRequest(),
            CancellationToken = ResetLoadCancellation()
        };
        var version = _loadVersion;
        var appended = false;

        try
        {
            var result = await OnLoadMore!(read);
            // A newer request superseded this one (e.g. sort/filter changed mid-flight); drop the stale response.
            if (version != _loadVersion) return false;

            var loaded = result.Items;
            var loadedFrom = _infiniteItems.Count;
            _infiniteItems.AddRange(loaded);
            if (loaded.Count < batch) _infiniteHasMore = false;

            _view = _infiniteItems;
            _pageItems = _infiniteItems;
            _footerAggregates = BitDataGridDataProcessor.Aggregate(_infiniteItems, _columns);
            if (loadedFrom == 0) RebuildRowIndexMap(_infiniteItems, 0);
            else AddToRowIndexMap(_infiniteItems, loadedFrom, 0);
            ReconcileEditState();
            appended = true;
        }
        catch (OperationCanceledException) when (read.CancellationToken.IsCancellationRequested)
        {
            // The in-flight batch was superseded by a newer load (sort/filter change or reset) whose
            // cancellation token fired. Cancellation from our own token is expected here, so drop this
            // batch and let the newer load own the loading state. Any other cancellation (e.g. a
            // provider-side timeout) is a real error and propagates.
            return false;
        }
        finally
        {
            // Only clear the loading flag if we are still the current request; a superseding request
            // owns the loading state otherwise.
            if (version == _loadVersion)
            {
                _infiniteLoading = false;
                StateHasChanged();
            }
        }

        // Only after a batch was genuinely appended do we ask JS whether the viewport still isn't
        // filled (e.g. a short first batch) and therefore needs another load. Gating the re-check on a
        // real append is essential: re-checking after a no-op load would spin a tight JS<->.NET loop -
        // while the initial batch is still in flight the viewport is empty (so it always looks "near the
        // end"), every check() would re-enter here, hit the _infiniteLoading guard, return immediately
        // and re-check again, starving the in-flight batch's continuation and freezing the UI thread.
        if (appended && _infiniteHasMore && _infiniteHandle is not null)
        {
            try { await _infiniteHandle.InvokeVoidAsync("check"); }
            catch (JSException) { }
            catch (JSDisconnectedException) { }
        }

        return appended;
    }

    /// <summary>Invoked from JavaScript when the end of the rows comes near the bottom of the viewport.</summary>
    [JSInvokable]
    public Task<bool> OnInfiniteScrollNearEndAsync() => OnInfiniteScrollNearEndAsync(measuredAfterLoad: false);

    /// <summary>
    /// Invoked from JavaScript when the end of the rows comes near the bottom of the viewport, saying whether the watcher
    /// measured it once the last batch had reached the page.
    /// </summary>
    [JSInvokable("OnInfiniteScrollNearEndMeasuredAsync")]
    public async Task<bool> OnInfiniteScrollNearEndAsync(bool measuredAfterLoad)
    {
        if (IsDisposing || !IsInfiniteMode || _infiniteLoading || !_infiniteHasMore) return false;

        // The watcher measured the end in reach on the rows the page showed then, which can be fewer than the grid holds by
        // the time this call is handled: on Blazor Server its first look can find the body still empty while the first
        // batch is on its way to the page, and its report then arrives once that batch has landed and filled the viewport.
        // Loading on it would load a batch nobody scrolled to, so the page is asked again first, behind the render of every
        // row the grid holds. When the end is out of reach there, the watcher looks again rather than waits for a change:
        // one it reported while this call was in flight went unheard. A sort, filter or reset during that answer makes it
        // stale too: the rows it measured are gone. A report the watcher measured after a check - which only ever follows a
        // batch reaching the page - already counts every row, so it is not asked again: a viewport filled batch by batch
        // costs no extra round trip per batch.
        if (measuredAfterLoad is false)
        {
            var version = _loadVersion;
            var inReach = await InfiniteEndInReachAsync();
            // The grid may have gone while the page answered; its OnLoadMore is then no one's to call.
            if (IsDisposing) return false;
            if (inReach is false || version != _loadVersion) return true;
        }

        // Returns whether the JS watcher should re-check the viewport: only when this load actually
        // appended a batch and more data may remain. At end-of-data (or a no-op load) this returns
        // false so the watcher stops re-invoking, instead of spinning a tight JS<->.NET loop.
        var appended = await LoadNextBatchAsync();
        return appended && _infiniteHasMore;
    }

    // Whether the end of the rows is in reach on the page as it is now (see OnInfiniteScrollNearEndAsync). With no watcher
    // to ask, the report stands. A question that fails - a script error, the interop timing out on a page that ran no
    // frame - answers "out of reach" instead, so the watcher looks again rather than a batch loads on a stale report: the
    // look that follows is measured after a check, so it is not asked again and cannot loop.
    private async Task<bool> InfiniteEndInReachAsync()
    {
        if (_infiniteHandle is null) return true;

        try
        {
            return await _infiniteHandle.InvokeAsync<bool>("endInReach");
        }
        catch (Exception ex) when (IsInteropFailure(ex))
        {
            return false;
        }
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        // The columns this render added, changed or removed are all where they belong now.
        SettleColumns();

        // What the script does on the page's keys and pointer it does as it loads, called by nothing: with the lazy scripts
        // on (BitBlazorUIScripts), the grid loads it before anything else of it is called.
        if (firstRender) await JS.EnsureScriptAsync("Bit.BlazorUI.Extras.DataGrid", "BitDataGrid");

        if (_stateChangePending)
        {
            _stateChangePending = false;
            if (OnStateChange.HasDelegate) await OnStateChange.InvokeAsync(GetState());
        }

        if (_rowStatePrunePending)
        {
            _rowStatePrunePending = false;
            await PruneStaleRowStateAsync();
        }

        if (AggregatesNeedARead()) await RefreshAsync(viewRowsKept: true);

        if (_revealPending)
        {
            _revealPending = false;
            var item = _revealItem;
            _revealItem = default;
            if (item is not null && AriaRowIndex(item) is { } rowIndex)
            {
                // A virtualized row may not be rendered yet, so its place among the body's rows (each RowHeight tall
                // there) goes along to scroll to when it is not. In a grouped view the group rows above it count too,
                // which its aria-rowindex already does.
                var position = UseGroupedVirtualization
                    ? rowIndex - HeaderRowCount - 1
                    : (UseVirtualization || UseServerVirtualization) && RowDataIndex(item) is { } index
                        ? index - (PagingActive ? (_currentPage - 1) * _effectivePageSize : 0) + PendingRowCount
                        : -1;
                try { await JS.InvokeScriptVoidAsync("BitBlazorUI.DataGrid.revealRow", RootElement, rowIndex, position, RowHeight); }
                catch (JSException) { }
                catch (JSDisconnectedException) { }
            }
        }

        if (_editorFocusRequest is { } editorColumn && _editItem is not null)
        {
            _editorFocusRequest = null;
            var typed = _editorFocusTyped;
            _editorFocusTyped = false;
            try { await JS.InvokeScriptVoidAsync("BitBlazorUI.DataGrid.focusEditor", RootElement, editorColumn, typed); }
            catch (JSException) { }
            catch (JSDisconnectedException) { }
        }

        if (_commandFocusPending)
        {
            _commandFocusPending = false;
            var row = _commandFocusItem;
            _commandFocusItem = default;
            if (row is not null && AriaRowIndex(row) is { } rowIndex)
            {
                try { await JS.InvokeScriptVoidAsync("BitBlazorUI.DataGrid.focusRowCommand", RootElement, rowIndex); }
                catch (JSException) { }
                catch (JSDisconnectedException) { }
            }
        }

        // Cell mode commits when the focus leaves the open cell - to another cell, another control or the
        // page - which only a DOM listener can see: the focusout's relatedTarget is not in Blazor's event args.
        // Each of these JS bridges is claimed before its call is awaited and released again however the call fails:
        // the OnAfterRenderAsync of a render that lands while the call is in flight would otherwise attach a second
        // one, whose listeners then answer every event twice (a touch drop moving two rows) and outlive the grid's
        // disposal. A failure of the interop itself (IsInteropFailure) is swallowed so a later render retries it;
        // anything else is rethrown.
        if (Editable && IsCellEditMode && !_cellEditBlurAttached)
        {
            _cellEditBlurAttached = true;
            _gridSelfRef ??= DotNetObjectReference.Create(this);
            try
            {
                _cellEditBlurHandle = await JS.InvokeScriptAsync<IJSObjectReference>("BitBlazorUI.DataGrid.initCellEditBlur", RootElement, _gridSelfRef);
            }
            catch (Exception ex)
            {
                _cellEditBlurAttached = false;
                if (IsInteropFailure(ex) is false) throw;
            }
        }

        if (_focusAfterRender is { } focusTargets)
        {
            _focusAfterRender = null;
            try { await JS.InvokeScriptVoidAsync("BitBlazorUI.DataGrid.focusFirst", RootElement, focusTargets); }
            catch (JSException) { }
            catch (JSDisconnectedException) { }
        }

        if (_pagerFocusAfterRender is { } pagerFocusTargets)
        {
            _pagerFocusAfterRender = null;
            try { await JS.InvokeScriptVoidAsync("BitBlazorUI.DataGrid.focusFirst", RootElement, pagerFocusTargets, true); }
            catch (JSException) { }
            catch (JSDisconnectedException) { }
        }

        if (_focusHeaderColumn is { } movedColumn)
        {
            _focusHeaderColumn = null;
            try { await JS.InvokeScriptVoidAsync("BitBlazorUI.DataGrid.focusHeader", RootElement, movedColumn.Id); }
            catch (JSException) { }
            catch (JSDisconnectedException) { }
        }
        if (HasSelectColumn && ShowHeader)
        {
            // Sync the select-all checkbox's indeterminate DOM property. Only invoke when the value
            // actually changed (or on first render) to avoid a JS round trip on every render.
            var indeterminate = PageSelectionState.Some;
            if (firstRender || indeterminate != _lastIndeterminate)
            {
                _lastIndeterminate = indeterminate;
                try { await JS.InvokeScriptVoidAsync("BitBlazorUI.DataGrid.setIndeterminate", _selectAllCheckbox, indeterminate); }
                catch (JSException) { }
                catch (JSDisconnectedException) { }
            }
        }
        else
        {
            // The checkbox element is gone (selection mode changed / header hidden); forget the last
            // synced value so a re-created checkbox gets re-synced instead of matching a stale cache.
            _lastIndeterminate = null;
        }

        // Touch/pen reorder needs a JS pointer-event bridge (native HTML5 DnD is mouse-only). Attached
        // once; the .NET drop handlers re-validate the feature gates, so a later parameter change that
        // disables reordering simply makes the callbacks no-ops.
        if ((RowReorderable || Reorderable) && !_pointerReorderAttached)
        {
            _pointerReorderAttached = true;
            _gridSelfRef ??= DotNetObjectReference.Create(this);
            try
            {
                _pointerReorderHandle = await JS.InvokeScriptAsync<IJSObjectReference>(
                    "BitBlazorUI.DataGrid.initPointerReorder", RootElement, _gridSelfRef);
            }
            // Released on failure, so a failed init (transient JS error, a timed-out call) is retried on a later render
            // instead of permanently disabling touch reorder.
            catch (Exception ex)
            {
                _pointerReorderAttached = false;
                if (IsInteropFailure(ex) is false) throw;
            }
        }

        // Column virtualization needs the viewport's horizontal scroll offset and width, which Blazor
        // event args don't expose; a JS observer reports them (rAF-throttled, with hysteresis).
        if (VirtualizeColumns && !_hScrollAttached)
        {
            _hScrollAttached = true;
            _gridSelfRef ??= DotNetObjectReference.Create(this);
            try
            {
                _hScrollHandle = await JS.InvokeScriptAsync<IJSObjectReference>(
                    "BitBlazorUI.DataGrid.initHorizontalScroll", _infiniteViewport, _gridSelfRef, HScrollReportThresholdPx);
            }
            // Released on failure so a failed init retries on a later render.
            catch (Exception ex)
            {
                _hScrollAttached = false;
                if (IsInteropFailure(ex) is false) throw;
            }
        }

        // The keys pressed in a surface rendered in a cell's or a header's template reach their handlers too, and so do
        // the clicks on a control in a cell, which the script tells apart for them (see KeyInNestedSurface and
        // ClickOnCellControl).
        if (!_nestedTargetsWatched)
        {
            _nestedTargetsWatched = true;
            _gridSelfRef ??= DotNetObjectReference.Create(this);
            try
            {
                await JS.InvokeScriptVoidAsync("BitBlazorUI.DataGrid.watchNestedTargets", RootElement, _gridSelfRef);
            }
            // Released on failure so a failed call retries on a later render.
            catch (Exception ex)
            {
                _nestedTargetsWatched = false;
                if (IsInteropFailure(ex) is false) throw;
            }
        }

        if (!_stickyBandsAttached)
        {
            _stickyBandsAttached = true;
            try
            {
                _stickyBandsHandle = await JS.InvokeScriptAsync<IJSObjectReference>("BitBlazorUI.DataGrid.observeStickyBands", _infiniteViewport);
            }
            // Released on failure so a failed init retries on a later render.
            catch (Exception ex)
            {
                _stickyBandsAttached = false;
                if (IsInteropFailure(ex) is false) throw;
            }
        }

        if (IsInfiniteMode && !_infiniteObserverAttached)
        {
            _infiniteObserverAttached = true;
            _infiniteSelfRef ??= DotNetObjectReference.Create(this);
            try
            {
                _infiniteHandle = await JS.InvokeScriptAsync<IJSObjectReference>(
                    "BitBlazorUI.DataGrid.initInfiniteScroll", _infiniteViewport, _infiniteSentinel, _infiniteSelfRef, 200);
            }
            // Released on failure so a failed init retries on a later render.
            catch (Exception ex)
            {
                _infiniteObserverAttached = false;
                if (IsInteropFailure(ex) is false) throw;
            }
        }
        else if (!IsInfiniteMode && _infiniteObserverAttached)
        {
            // Infinite mode was turned off (OnLoadMore became null) after the observer was attached.
            // Tear the JS observer down so it can't keep firing OnInfiniteScrollNearEndAsync against a
            // grid that no longer streams batches, and reset the state so a later re-enable re-attaches.
            _infiniteObserverAttached = false;
            var handle = _infiniteHandle;
            _infiniteHandle = null;
            if (handle is not null)
            {
                try
                {
                    await handle.InvokeVoidAsync("dispose");
                    await handle.DisposeAsync();
                }
                catch (JSDisconnectedException) { }
                catch (JSException) { }
            }
            // Drop the callback reference too; a later re-enable recreates it via the ??= above.
            _infiniteSelfRef?.Dispose();
            _infiniteSelfRef = null;
        }

        // Last, so a slow handler (a map redrawn over interop) holds up none of the scrolling and focusing above.
        if (_viewMayHaveChanged)
        {
            _viewMayHaveChanged = false;
            if (TakeViewChange() is { } viewItems) await OnViewChange.InvokeAsync(viewItems);
        }
    }

    // Whether an interop call failed in a way a later render may simply retry: a script error, the circuit going away,
    // the call timing out or being cancelled with the renderer's teardown, or the JS runtime of a WebAssembly host
    // disposed before the component.
    private static bool IsInteropFailure(Exception ex)
        => ex is JSException or JSDisconnectedException or OperationCanceledException or ObjectDisposedException;

    protected override async ValueTask DisposeAsync(bool disposing)
    {
        if (IsDisposed || disposing is false) return;

        try
        {
            if (_infiniteHandle is not null)
            {
                await _infiniteHandle.InvokeVoidAsync("dispose");
                await _infiniteHandle.DisposeAsync();
            }
        }
        catch (JSDisconnectedException) { }
        catch (JSException) { }
        _infiniteSelfRef?.Dispose();
        try
        {
            if (_pointerReorderHandle is not null)
            {
                await _pointerReorderHandle.InvokeVoidAsync("dispose");
                await _pointerReorderHandle.DisposeAsync();
            }
        }
        catch (JSDisconnectedException) { }
        catch (JSException) { }
        try
        {
            if (_hScrollHandle is not null)
            {
                await _hScrollHandle.InvokeVoidAsync("dispose");
                await _hScrollHandle.DisposeAsync();
            }
        }
        catch (JSDisconnectedException) { }
        catch (JSException) { }
        try
        {
            if (_cellEditBlurHandle is not null)
            {
                await _cellEditBlurHandle.InvokeVoidAsync("dispose");
                await _cellEditBlurHandle.DisposeAsync();
            }
        }
        catch (JSDisconnectedException) { }
        catch (JSException) { }
        try
        {
            if (_stickyBandsHandle is not null)
            {
                await _stickyBandsHandle.InvokeVoidAsync("dispose");
                await _stickyBandsHandle.DisposeAsync();
            }
        }
        catch (JSDisconnectedException) { }
        catch (JSException) { }
        _gridSelfRef?.Dispose();
        // Drop any keystroke still waiting out its debounce so it can't run a search against a
        // disposed grid.
        _searchDebounce.Cancel();
        CancelFilterDebounce();
        // Only signal cancellation here; deterministic disposal of _loadCts belongs to the request
        // lifecycle (ResetLoadCancellation). Disposing it during teardown could surface an
        // ObjectDisposedException for an OnRead/OnLoadMore call still holding the token.
        _loadCts?.Cancel();
        _disposalCts.Cancel();
        _treeLoadCts?.Cancel();

        await base.DisposeAsync(disposing);
    }

    /// <summary>
    /// Cancels any in-flight data request and returns a fresh token for the next one,
    /// so superseded requests can stop early.
    /// </summary>
    private CancellationToken ResetLoadCancellation()
    {
        // Cancel but do NOT dispose the previous source: an OnRead/OnLoadMore call may still be holding
        // its token and disposing it now would surface an ObjectDisposedException (e.g. on token
        // registration) instead of the expected OperationCanceledException. The orphaned source has no
        // timer or registrations of its own, so it is cheap to let the GC reclaim it once the in-flight
        // operation observes cancellation and completes.
        _loadCts?.Cancel();
        _loadCts = new CancellationTokenSource();
        _loadVersion++;
        return _loadCts.Token;
    }

    private async Task LoadServerDataAsync()
    {
        var request = new BitDataGridReadRequest
        {
            Skip = Pageable ? (_currentPage - 1) * _effectivePageSize : 0,
            Take = Pageable ? _effectivePageSize : null,
            Sorts = _sorts.Where(s => s.Direction != BitDataGridSortDirection.None).OrderBy(s => s.Priority).ToList(),
            Filters = _filters.ToList(),
            Groups = _groups.ToList(),
            Search = _search,
            AdvancedFilter = AdvancedFilterForRequest(),
            Aggregates = BitDataGridDataProcessor.AggregateDescriptors(_columns),
            CancellationToken = ResetLoadCancellation()
        };
        // Capture this request's version right after ResetLoadCancellation; bail out below if a newer
        // request has since superseded it so a stale response can't overwrite fresher state.
        var version = _loadVersion;
        _pageReadVersion = version;
        BitDataGridReadResult<TItem> result;
        try
        {
            result = await OnRead!(request);
        }
        catch (OperationCanceledException) when (request.CancellationToken.IsCancellationRequested)
        {
            // Superseded by a newer request whose cancellation token fired; cancellation from our own
            // token is expected, so keep the existing state and let the newer load complete. Any other
            // cancellation (e.g. a provider-side timeout) is a real error and propagates - or, when the
            // app handles read errors, is reported like any other.
            return;
        }
        catch (Exception exception) when (OnReadError.HasDelegate)
        {
            // A read a newer one replaced failing late is no news: the newer one tells how it went.
            if (version != _loadVersion) return;
            _pageReadVersion = -1;
            await FailReadAsync(exception);
            return;
        }
        catch
        {
            if (version == _loadVersion) _pageReadVersion = -1;
            throw;
        }
        if (version != _loadVersion) return;
        _pageReadVersion = -1;
        _readError = null;

        // Enforce the OnRead (server-mode) contract here, where the data mode is unambiguous, rather
        // than in the shared BitDataGridReadResult constructor: a single page can never legitimately
        // hold more rows than the reported grand total, and accepting that would feed paging math an
        // inconsistent _pageItems/_totalCount pair. The constructor stays lenient so the infinite-
        // scrolling (OnLoadMore) path can keep returning batches with an unknown (0) total. A page that
        // breaks it is shown with the total raised to the rows it proves there are - the ones the pages
        // before it skipped as well as its own, so the page it was read for stays in range rather than
        // clamping back to the first - and reported, never thrown.
        var totalCount = result.TotalCount;
        if (result.Items.Count > totalCount)
        {
            totalCount = request.Skip + result.Items.Count;
            if (!_reportedShortTotal)
            {
                _reportedShortTotal = true;
                BitDiagnostics.ReportMisuse(_serviceProvider, GetType(),
                    $"{nameof(OnRead)} returned a page with more items ({result.Items.Count}) than the reported " +
                    $"{nameof(BitDataGridReadResult<TItem>.TotalCount)} ({result.TotalCount}); the grid counts the items it was given.");
            }
        }

        _pageItems = result.Items;
        _view = result.Items;
        _totalCount = totalCount;
        // Prefer aggregates the data source computed over the whole filtered dataset; falling back to a
        // local computation covers only the current page (a per-page number shown as if it were a total).
        _serverAggregates = result.Aggregates is not null;
        _footerAggregates = result.Aggregates?.ToList() ?? BitDataGridDataProcessor.Aggregate(_pageItems, _columns);
        _viewGroups = null;
        RebuildRowIndexMap(_pageItems, Pageable ? (_currentPage - 1) * _effectivePageSize : 0);

        // If the server reported fewer rows than the requested page range implies, the page we just
        // fetched is out of range and produced an empty/short slice. Clamp to the last valid page and,
        // when that actually moved us, re-fetch so the UI shows the clamped page's data instead of the
        // stale out-of-range result. The clamped page is valid for the new TotalCount, so this recurses
        // at most once.
        var pageBeforeClamp = _currentPage;
        ClampPage();
        if (Pageable && _currentPage != pageBeforeClamp)
        {
            await LoadServerDataAsync();
        }

        ReconcileEditState();
    }

    private void ClampPage()
    {
        var pages = TotalPages;
        if (_currentPage > pages) _currentPage = pages;
        if (_currentPage < 1) _currentPage = 1;
    }

    // ------------------------------------------------------------- Sorting
    internal bool ColumnSortable(BitDataGridColumn<TItem> column) => HasSortKey(column) && (column.Sortable ?? Sortable);

    // Whether the grid's source can order the column at all; Sortable only decides whether its header does. Every
    // source orders a field-backed column, by its field or by its id. A template-only column has no field: on the
    // client its SortBy delegate is the key. In server and infinite mode the read request carries the column's id
    // rather than a delegate, so such a column sorts there only when the app opted it in with ServerSortable and
    // named it with a ColumnId its server orders by - a generated id means nothing to a server. A queryable source
    // needs an expression tree, which a delegate cannot give it, so only field-backed columns sort there - in a
    // Native AOT app too, which sorts it in memory, so the grid offers the same headers on every runtime.
    private bool HasSortKey(BitDataGridColumn<TItem> column)
    {
        if (column.HasField) return true;
        if (IsQueryableSource) return false;
        if (IsServerMode || IsInfiniteMode) return column.ServerSortable && column.HasExplicitId;
        return column.SortBy is not null;
    }

    // Drops the sort of a column that lost its sort key (its SortBy, its ServerSortable or its ColumnId), so the
    // source is not asked to order by a key that is gone and the header, no longer a sort button, does not show a
    // sort nobody can clear. Returns whether a sort went.
    private bool DropSortWithoutKey(BitDataGridColumn<TItem> column)
    {
        if (HasSortKey(column) || _sorts.RemoveAll(s => s.ColumnId == column.Id) == 0) return false;
        Reprioritize();
        return true;
    }

    private async Task RefreshWithoutDroppedSortAsync()
    {
        await NotifySortChangeAsync();
        await RefreshAsync();
    }

    // Drops the groups and the sorts without a key a list source left behind when the source turns queryable, and
    // reports each change. Returns whether anything went.
    private async Task<bool> DropWhatAQueryableSourceCannotDoAsync()
    {
        var sortsDropped = false;
        foreach (var column in _columns) sortsDropped |= DropSortWithoutKey(column);
        if (sortsDropped) await NotifySortChangeAsync();

        if (_groups.Count == 0) return sortsDropped;
        _groups.Clear();
        ResetGroupExpansionState();
        await NotifyGroupChangeAsync();
        return true;
    }

    internal BitDataGridSortDescriptor? GetSort(BitDataGridColumn<TItem> column)
        => _sorts.FirstOrDefault(s => s.ColumnId == column.Id);

    internal async Task ToggleSortAsync(BitDataGridColumn<TItem> column, bool additive)
    {
        if (!ColumnSortable(column)) return;
        var existing = GetSort(column);

        if (!additive)
        {
            // Non-additive action (plain click): clear all prior sorts regardless of MultiSort,
            // keeping only this column. Additive (Ctrl/⌘+click) preserves existing sorts.
            var keep = existing;
            _sorts.Clear();
            if (keep is not null) _sorts.Add(keep);
        }

        if (existing is null)
        {
            var initial = column.SortDescendingFirst
                ? BitDataGridSortDirection.Descending
                : BitDataGridSortDirection.Ascending;
            _sorts.Add(new BitDataGridSortDescriptor { ColumnId = column.Id, Direction = initial, Priority = _sorts.Count + 1 });
        }
        else if (existing.Direction == (column.SortDescendingFirst ? BitDataGridSortDirection.Descending : BitDataGridSortDirection.Ascending))
        {
            existing.Direction = column.SortDescendingFirst
                ? BitDataGridSortDirection.Ascending
                : BitDataGridSortDirection.Descending;
        }
        else if (column.AllowUnsorted ?? AllowUnsorted)
        {
            _sorts.Remove(existing);
        }
        else
        {
            // The unsorted step is disabled, so the third click starts the cycle over instead of
            // leaving the rows in an order the grid can no longer explain.
            existing.Direction = column.SortDescendingFirst
                ? BitDataGridSortDirection.Descending
                : BitDataGridSortDirection.Ascending;
        }
        Reprioritize();

        Announce(GetSort(column) switch
        {
            null => string.Format(Strings.AnnouncementSortCleared, column.DisplayTitle),
            { Direction: BitDataGridSortDirection.Descending } => string.Format(Strings.AnnouncementSortedDescending, column.DisplayTitle),
            _ => string.Format(Strings.AnnouncementSortedAscending, column.DisplayTitle),
        });

        await NotifySortChangeAsync();
        await RefreshAsync();
    }

    private void Reprioritize()
    {
        for (int i = 0; i < _sorts.Count; i++) _sorts[i].Priority = i + 1;
    }

    // ------------------------------------------------- View change events
    // Each reports a snapshot (never the live backing list) so a handler holding the payload can't
    // observe - or induce - later mutations of the grid's descriptor state.
    private Task NotifySortChangeAsync()
    {
        MarkStateChanged();
        return OnSortChange.HasDelegate ? OnSortChange.InvokeAsync(ActiveSorts) : Task.CompletedTask;
    }

    private Task NotifyFilterChangeAsync()
    {
        MarkStateChanged();
        return OnFilterChange.HasDelegate ? OnFilterChange.InvokeAsync(ActiveFilters) : Task.CompletedTask;
    }

    private Task NotifyGroupChangeAsync()
    {
        MarkStateChanged();
        return OnGroupChange.HasDelegate ? OnGroupChange.InvokeAsync(ActiveGroups) : Task.CompletedTask;
    }

    private Task NotifyPageChangeAsync()
    {
        MarkStateChanged();
        return OnPageChange.HasDelegate ? OnPageChange.InvokeAsync(_currentPage) : Task.CompletedTask;
    }

    // OnStateChange is raised from the next OnAfterRenderAsync rather than from where the change is made: the
    // change is usually followed by a refresh that can still move the page (a filter clamps it), and the snapshot
    // has to describe the view the user ends up looking at. A burst of changes in one interaction is one event.
    private bool _stateChangePending;

    private void MarkStateChanged() => _stateChangePending = true;

    // ----------------------------------------------------------- Filtering
    internal bool ColumnFilterable(BitDataGridColumn<TItem> column)
        // A tree grid filters by pruning the hierarchy to the branches containing a match, which needs
        // the whole hierarchy in hand; a lazily-loaded tree (ChildrenProvider, OnLoadChildren) cannot see its
        // unloaded children, so the filter row is suppressed there rather than appearing active while silently
        // ignoring most of the data.
        => column.HasField && (!IsTreeMode || TreeFilteringSupported) && (column.Filterable ?? Filterable);

    internal BitDataGridFilterDescriptor? GetFilter(BitDataGridColumn<TItem> column)
        => _filters.FirstOrDefault(f => f.ColumnId == column.Id);

    /// <summary>Whether the column renders a filter-operator dropdown next to its filter editor.</summary>
    internal bool ColumnFilterOperators(BitDataGridColumn<TItem> column)
        => ColumnFilterable(column) && (column.FilterOperators ?? FilterOperators);

    /// <summary>The operator the column's filter editor applies: the user's dropdown choice when one
    /// was made, otherwise the type default (Contains for text, Equals for everything else).</summary>
    internal BitDataGridFilterOperator EffectiveFilterOperator(BitDataGridColumn<TItem> column)
        => _filterOps.TryGetValue(column.Id, out var op) ? op
            : column.EffectiveDataType == BitDataGridColumnDataType.Text
                ? BitDataGridFilterOperator.Contains
                : BitDataGridFilterOperator.Equals;

    // keepEditorText: the call comes from the column's own filter box, whose text stays exactly what was
    // typed ("2.50" is not rewritten to "2.5" under the caret); any other caller resyncs the box.
    internal async Task SetFilterAsync(BitDataGridColumn<TItem> column, BitDataGridFilterOperator op, object? value, bool keepEditorText = false)
    {
        if (!keepEditorText) CancelFilterDebounce(column.Id);

        // Always replace every descriptor the column holds, not just the first match: a date Equals
        // filter is stored as a paired half-open range (two descriptors), so updating one in place
        // (e.g. when the user switches the filter operator) would leave the partner descriptor
        // dangling and silently AND it into the new filter.
        _filters.RemoveAll(f => f.ColumnId == column.Id);

        // Treat a null, empty or whitespace-only value as "no filter" so a box cleared to spaces clears
        // the filter rather than being stored as a criterion. This matches the data processor, which
        // also ignores whitespace-only filter values, keeping remote and client modes consistent.
        // Unspecified is the omitted/invalid operator (see the enum), so it never produces a
        // descriptor either - the filter list and OnRead payload only ever carry real operators.
        // An empty set ("is any of" nothing) carries no criterion either.
        var isEmpty = value is null || (value is string s && string.IsNullOrWhiteSpace(s))
            || (BitDataGridDataProcessor.TryGetSetMembers(value, out var members) && members.Count == 0);
        var active = op is not BitDataGridFilterOperator.Unspecified
            && (!isEmpty || op is BitDataGridFilterOperator.IsEmpty or BitDataGridFilterOperator.IsNotEmpty);
        if (active)
        {
            _filters.Add(new BitDataGridFilterDescriptor { ColumnId = column.Id, Operator = op, Value = value });
            // Keep the filter editor's UI state aligned with the descriptor so a programmatic
            // ApplyFilterAsync shows up in the header (operator dropdown + raw text) like a user edit.
            _filterOps[column.Id] = op;
            if (!keepEditorText) _filterRaw[column.Id] = FormatFilterRaw(value);
        }
        else if (!keepEditorText)
        {
            _filterRaw.Remove(column.Id);
        }
        _currentPage = 1;
        await NotifyFilterChangeAsync();
        await RefreshAndAnnounceResultsAsync(string.Format(active ? Strings.AnnouncementFiltered : Strings.AnnouncementFilterCleared, column.DisplayTitle));
    }

    /// <summary>
    /// Refreshes after a filter or search change, then announces it together with the number of rows it
    /// leaves (WCAG 4.1.3: the result of a filter is a status message). Announced only once the count is
    /// known, so the live region changes once. Infinite and tree grids have no meaningful total, so they
    /// announce the change alone. A read that failed left no rows to count, and has said so itself.
    /// </summary>
    private async Task RefreshAndAnnounceResultsAsync(string message)
    {
        await RefreshAsync();
        if (ReadErrorShown is false) Announce(IsInfiniteMode || IsTreeMode ? message : string.Format(Strings.AnnouncementResultsFormat, message, TotalCount));
        StateHasChanged();
    }

    // Applies a half-open [start, endExclusive) range for a column as two standard comparison descriptors
    // (>= start AND < endExclusive), which the data processor, the queryable translator and OnRead
    // consumers all AND together. This keeps day-level date filtering boundary-safe for server-side
    // consumers that compare against the raw values, instead of a single midnight Equals descriptor an
    // exact match would never satisfy - and it is the shape a "between" criterion takes for any comparable
    // type (see the public ApplyRangeFilterAsync). A null bound clears the column's filter.
    internal async Task SetRangeFilterAsync(BitDataGridColumn<TItem> column, object? start, object? endExclusive)
    {
        _filters.RemoveAll(f => f.ColumnId == column.Id);
        var active = start is not null && endExclusive is not null;
        if (active)
        {
            _filters.Add(new BitDataGridFilterDescriptor { ColumnId = column.Id, Operator = BitDataGridFilterOperator.GreaterThanOrEqual, Value = start });
            _filters.Add(new BitDataGridFilterDescriptor { ColumnId = column.Id, Operator = BitDataGridFilterOperator.LessThan, Value = endExclusive });
        }
        // A day-level date filter is applied as a range pair, so without this the single most common
        // date filter would be the one view change screen-reader users never hear about.
        _currentPage = 1;
        await NotifyFilterChangeAsync();
        await RefreshAndAnnounceResultsAsync(string.Format(active ? Strings.AnnouncementFiltered : Strings.AnnouncementFilterCleared, column.DisplayTitle));
    }

    // The keystrokes still waiting out FilterDebounce, per column: superseded by the next keystroke in
    // the same box, flushed by Enter/blur, and dropped by anything else that sets the column's filter.
    private readonly Dictionary<string, BitDataGridDebouncer> _filterDebounces = new();

    private void CancelFilterDebounce(string? columnId = null)
    {
        if (columnId is null)
        {
            foreach (var debounce in _filterDebounces.Values) debounce.Cancel();
        }
        else if (_filterDebounces.TryGetValue(columnId, out var debounce))
        {
            debounce.Cancel();
        }
    }

    /// <summary>A keystroke in a text/number filter box: records the text, then applies it after
    /// <see cref="FilterDebounce"/> milliseconds of quiet (immediately at 0, never at a negative value).</summary>
    internal async Task OnFilterInputAsync(BitDataGridColumn<TItem> column, string? raw)
    {
        // Recorded before anything awaits, so every render in between shows what was typed.
        _filterRaw[column.Id] = raw;

        // The box shows what was typed already (see RenderTypedBox), so neither the keystroke nor a wait a later one
        // superseded renders the grid: SetFilterAsync renders it when the filter applies.
        SkipEventRender();

        CancelFilterDebounce(column.Id);
        if (FilterDebounce < 0) return;

        if (FilterDebounce == 0)
        {
            await SetTypedFilterAsync(column, raw);
            SkipEventRender();
            return;
        }

        if (!_filterDebounces.TryGetValue(column.Id, out var debounce)) _filterDebounces[column.Id] = debounce = new();
        if (await debounce.WaitAsync(FilterDebounce)) await SetTypedFilterAsync(column, raw);
        SkipEventRender();
    }

    /// <summary>Enter or blur on a text/number filter box: applies at once what is still waiting out the
    /// debounce. Text the box already applied is not applied again, which would re-announce it.</summary>
    internal Task OnFilterCommitAsync(BitDataGridColumn<TItem> column, string? raw)
    {
        var pending = _filterDebounces.TryGetValue(column.Id, out var debounce) && debounce.IsPending;
        CancelFilterDebounce(column.Id);
        var typed = _filterRaw.TryGetValue(column.Id, out var text) ? text : null;
        return FilterDebounce < 0 || pending || typed != raw
            ? SetTypedFilterAsync(column, raw)
            : Task.CompletedTask;
    }

    // The handlers of each column's filter box, made once per column: a box keeps the same handlers for as long as it is
    // on the page (see RenderTypedBox). They find their column by its id when they run, so a column registered again under
    // the same id is the one they act on.
    private readonly Dictionary<string, (EventCallback<ChangeEventArgs> Input, EventCallback<ChangeEventArgs> Commit)> _filterBoxHandlers = new();

    private (EventCallback<ChangeEventArgs> Input, EventCallback<ChangeEventArgs> Commit) FilterBoxHandlers(BitDataGridColumn<TItem> column)
    {
        var id = column.Id;
        if (_filterBoxHandlers.TryGetValue(id, out var handlers)) return handlers;

        handlers = (EventCallback.Factory.Create<ChangeEventArgs>(this, e => _columnsById.TryGetValue(id, out var c) ? OnFilterInputAsync(c, e.Value as string) : Task.CompletedTask),
                    EventCallback.Factory.Create<ChangeEventArgs>(this, e => _columnsById.TryGetValue(id, out var c) ? OnFilterCommitAsync(c, e.Value as string) : Task.CompletedTask));
        _filterBoxHandlers[id] = handlers;
        return handlers;
    }

    // The search box's handler, made once (see RenderTypedBox).
    private EventCallback<ChangeEventArgs>? _searchBoxInput;

    private EventCallback<ChangeEventArgs> SearchBoxInput => _searchBoxInput ??= EventCallback.Factory.Create<ChangeEventArgs>(this, e => DebouncedSearchAsync(e.Value as string));

    /// <summary>
    /// A box the user types into - the search box, the filter box of a text or number column - written here rather than
    /// bound with @bind:get/@bind:set. A binding makes its box a new input handler on every render, and a grid on Blazor
    /// Server renders several times for each key typed into it (the key, then its read starting and ending), so the keys
    /// typed meanwhile reach the server naming a handler a newer render has replaced. One that comes in after the server
    /// let go of that handler fails ("There is no event handler associated with this event"); one whose handler no longer
    /// leads to the box in what the server last rendered is handled without the box's text taken as what it shows, and a
    /// render then writes an older text over the keys typed since. A box made here keeps the handlers it was given, which
    /// are the same on every render, so the browser always names the one the server holds; and it tells Blazor, as
    /// @bind does, that the text each key's event carries is what the box shows, so a render writes nothing over it.
    /// </summary>
    private RenderFragment RenderTypedBox(string? text, EventCallback<ChangeEventArgs> onInput, EventCallback<ChangeEventArgs>? onCommit,
                                          string? type, string cssClass, string? placeholder, string ariaLabel,
                                          string? inputMode = null, string? autocomplete = null) => builder =>
    {
        builder.OpenElement(0, "input");
        builder.AddAttribute(1, "disabled", Disabled);
        builder.AddAttribute(2, "aria-disabled", Disabled ? "true" : null);
        builder.AddAttribute(3, "type", type);
        builder.AddAttribute(4, "class", cssClass);
        builder.AddAttribute(5, "inputmode", inputMode);
        builder.AddAttribute(6, "autocomplete", autocomplete);
        builder.AddAttribute(7, "placeholder", placeholder);
        builder.AddAttribute(8, "aria-label", ariaLabel);
        builder.AddAttribute(9, "value", text);
        builder.AddAttribute(10, "oninput", onInput);
        builder.SetUpdatesAttributeName("value");
        if (onCommit is { } commit)
        {
            builder.AddAttribute(11, "onchange", commit);
        }
        builder.CloseElement();
    };

    /// <summary>Removes every column filter, along with the operators chosen beside them, and the
    /// <see cref="AdvancedFilter"/>. Each raises its own callback, when there was one to remove.</summary>
    public async Task ClearFiltersAsync()
    {
        CancelFilterDebounce();
        var columnFilters = _filters.Count > 0 || _filterRaw.Count > 0;
        var advancedFilter = IsAdvancedFilterApplied(null) is false;
        if (columnFilters is false && advancedFilter is false) return;
        _filters.Clear();
        _filterRaw.Clear();
        // The chosen operators go with the filters: a value-less one ("is blank") renders no editor, so
        // leaving it selected after a clear would show a criterion that is no longer applied and give the
        // user nothing to type into.
        _filterOps.Clear();
        _advancedFilter = null;
        _appliedAdvancedFilterKey = null;
        _currentPage = 1;
        if (columnFilters) await NotifyFilterChangeAsync();
        if (advancedFilter) await NotifyAdvancedFilterChangeAsync();
        await RefreshAndAnnounceResultsAsync(Strings.AnnouncementFiltersCleared);
    }

    // ------------------------------------------------------- Quick search
    /// <summary>The active quick-search term, or <c>null</c>/empty when no search is applied.</summary>
    public string? ActiveSearch => _search;

    /// <summary>Whether the grid renders (and applies) the quick-search box. A tree grid searches by
    /// pruning the hierarchy to the branches containing a match; a lazily-loaded tree
    /// (<see cref="ChildrenProvider"/>, <see cref="OnLoadChildren"/>) cannot see its unloaded children, so the box is
    /// suppressed there rather than appearing active while searching only part of the data - mirroring how the
    /// filter row behaves.</summary>
    internal bool SearchActive => ShowSearchBox && (!IsTreeMode || TreeFilteringSupported);

    /// <summary>
    /// Applies the grid-wide quick-search term, resetting to the first page. Passing <c>null</c> or an
    /// empty string clears the search. Raises <see cref="SearchTextChanged"/>.
    /// </summary>
    public Task SearchAsync(string? text) => SearchAsync(text, typed: false);

    // typed: the term comes from the search box, whose text stays exactly what was typed - and is never written back
    // from here, after the awaits below: a keystroke typed while they run has put a newer text in the box, which an
    // older one written back would overwrite under the caret.
    private async Task SearchAsync(string? text, bool typed)
    {
        var normalized = string.IsNullOrWhiteSpace(text) ? null : text;

        // This call is now the search, so a keystroke still waiting out its debounce is superseded -
        // otherwise the clear button (or a programmatic search) would be undone a fraction of a second
        // later by the term the user had half-typed. A debounced search that has already run its delay
        // has dropped its own source by the time it lands here, so it never cancels itself.
        _searchDebounce.Cancel();

        // The box always shows the term that is actually applied - including when a programmatic
        // search (or the clear button) supersedes what the user had typed into it.
        if (typed is false) _searchBoxText = normalized;
        if (_search == normalized) return;

        _search = normalized;
        _currentPage = 1;

        // Deliberately not touching _lastSearchParameter: it shadows the SearchText *parameter*, so a
        // parent that doesn't bind SearchText must not look like it is clearing the search on its next
        // render. A parent that does bind sends the same value straight back, which SearchAsync then
        // short-circuits on the equality check above.
        if (SearchTextChanged.HasDelegate) await SearchTextChanged.InvokeAsync(normalized);

        MarkStateChanged();

        await RefreshAndAnnounceResultsAsync(normalized is null
            ? Strings.AnnouncementSearchCleared
            : string.Format(Strings.AnnouncementSearched, normalized));
    }

    // Cancels a pending debounced search when a newer keystroke arrives (or the grid goes away), so
    // only the last one in a burst ever reaches SearchAsync.
    private readonly BitDataGridDebouncer _searchDebounce = new();

    /// <summary>
    /// Handles a keystroke in the search box: applies the term after <see cref="SearchDebounce"/>
    /// milliseconds of quiet, or immediately when the debounce is disabled. Each keystroke supersedes
    /// the pending one, so a burst of typing issues a single search.
    /// </summary>
    internal async Task DebouncedSearchAsync(string? text)
    {
        // Record the keystroke before anything can await, so every render in between shows what the
        // user has actually typed rather than the term applied a moment ago.
        _searchBoxText = text ?? string.Empty;

        // The box shows what was typed already (see RenderTypedBox), so neither the keystroke nor a wait a later one
        // superseded renders the grid: SearchAsync renders it when the term applies. Each part of the handler asks for
        // it, as each part would render.
        SkipEventRender();

        if (SearchDebounce <= 0)
        {
            _searchDebounce.Cancel();
            await ApplyTypedSearchAsync(text);
            SkipEventRender();
            return;
        }

        // A wait superseded by a later keystroke, a programmatic search or teardown leaves the search to that.
        if (await _searchDebounce.WaitAsync(SearchDebounce)) await ApplyTypedSearchAsync(text);
        SkipEventRender();
    }

    /// <summary>
    /// Applies a term the user typed and leaves the box showing exactly what they typed. <see cref="SearchAsync(string?)"/>
    /// syncs the box to the <i>normalized</i> term so a programmatic search is reflected there, which for a typed term
    /// would silently rewrite the input under the caret (a run of spaces normalizes to "no search" and would be wiped
    /// from the box while the user is still typing); and nothing is put back once the search has run, which would
    /// write this keystroke's text over the ones typed while it ran.
    /// </summary>
    private Task ApplyTypedSearchAsync(string? text) => SearchAsync(text, typed: true);

    // The raw filter-editor text equivalent of a descriptor value, used to backfill _filterRaw when a
    // filter is applied programmatically or restored from a snapshot. Invariant formatting matches how
    // the typed editors parse their input back (see SetTypedFilterAsync).
    // A set is written back as the comma-separated list the "is any of" editor parses.
    private static string? FormatFilterRaw(object? value)
        => BitDataGridDataProcessor.TryGetSetMembers(value, out var members)
            ? string.Join(", ", members.Select(FormatFilterRaw))
            : value is IFormattable f ? f.ToString(null, CultureInfo.InvariantCulture) : value?.ToString();

    // Values in a state snapshot that was round-tripped through System.Text.Json deserialize as
    // JsonElement, which never equals the CLR values the filter pipeline compares against (so such
    // filters would fail closed). Unwrap the element to its primitive and coerce it to the column's
    // member type when one is known.
    private static object? NormalizeFilterValue(object? value, BitDataGridColumn<TItem> column)
    {
        if (value is not JsonElement json) return value;

        // A set operand ("is any of") comes back as a JSON array; each member is coerced on its own.
        if (json.ValueKind == JsonValueKind.Array)
            return json.EnumerateArray().Select(e => NormalizeFilterValue(e, column)).ToList();

        object? raw = json.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.Number => json.TryGetInt64(out var l) ? l : json.TryGetDecimal(out var m) ? m : json.GetDouble(),
            JsonValueKind.String => json.GetString(),
            JsonValueKind.Null or JsonValueKind.Undefined => null,
            _ => json.ToString(),
        };

        return raw is not null && column.Accessor is { } accessor && accessor.TryConvertValue(raw, out var converted)
            ? converted
            : raw;
    }

    // ----------------------------------------------------------- Grouping
    // Grouping is a client-side operation: it reshapes the locally-held _view into _viewGroups.
    // Server mode (OnRead) and infinite-scrolling mode (OnLoadMore) only forward sorts and filters
    // to the data callback and render the returned rows flat, so a group would appear active without
    // affecting the list. Tree mode likewise flattens the hierarchy without grouping, and a queryable
    // source holds only the current page in memory (a Native AOT app, which reads it whole, is kept to the
    // same rule, so the grid offers the same on every runtime). Grouping is rejected in those flows - both in the
    // UI (ColumnGroupable) and on the programmatic/restore paths (GroupByAsync, ApplyStateAsync).
    private bool GroupingAllowed => !IsServerMode && !IsInfiniteMode && !IsTreeMode && !IsQueryableSource;

    internal bool ColumnGroupable(BitDataGridColumn<TItem> column)
        => column.HasField && GroupingAllowed && (column.Groupable ?? Groupable);

    internal bool IsGrouped(BitDataGridColumn<TItem> column) => _groups.Any(g => g.ColumnId == column.Id);

    internal async Task ToggleGroupAsync(BitDataGridColumn<TItem> column)
    {
        var existing = _groups.FirstOrDefault(g => g.ColumnId == column.Id);
        if (existing is null)
        {
            // Append as the next (nested) grouping level.
            _groups.Add(new BitDataGridGroupDescriptor { ColumnId = column.Id });
        }
        else
        {
            _groups.Remove(existing);
        }
        ResetGroupExpansionState();
        Announce(string.Format(
            IsGrouped(column) ? Strings.AnnouncementGrouped : Strings.AnnouncementUngrouped, column.DisplayTitle));
        await NotifyGroupChangeAsync();
        await RefreshAsync();
    }

    /// <summary>Removes all active groupings.</summary>
    public async Task ClearGroupsAsync()
    {
        if (_groups.Count == 0) return;
        _groups.Clear();
        ResetGroupExpansionState();
        Announce(Strings.AnnouncementGroupsCleared);
        await NotifyGroupChangeAsync();
        await RefreshAsync();
    }

    internal int GroupLevel(BitDataGridColumn<TItem> column)
    {
        var idx = _groups.FindIndex(g => g.ColumnId == column.Id);
        return idx < 0 ? -1 : idx + 1;
    }

    internal bool IsGroupCollapsed(BitDataGridGroup<TItem> group)
        => _groupStateOverrides.Contains(group.Path) ? !_groupsCollapsedByDefault : _groupsCollapsedByDefault;

    internal void ToggleGroup(BitDataGridGroup<TItem> group)
    {
        if (Disabled) return;

        if (!_groupStateOverrides.Add(group.Path)) _groupStateOverrides.Remove(group.Path);
        _groupExpansionVersion++;
        MarkStateChanged();
        StateHasChanged();
    }

    /// <summary>Expands every group at every nesting level (and makes newly-built groups expanded).</summary>
    public Task ExpandAllGroupsAsync() => SetAllGroupsCollapsedAsync(false);

    /// <summary>Collapses every group at every nesting level (and makes newly-built groups collapsed).</summary>
    public Task CollapseAllGroupsAsync() => SetAllGroupsCollapsedAsync(true);

    private Task SetAllGroupsCollapsedAsync(bool collapsed)
    {
        // Flipping the default and dropping the per-group exceptions applies to every group at once -
        // including groups that don't exist yet, so the state survives a regrouping or a data refresh.
        _groupsCollapsedByDefault = collapsed;
        _groupStateOverrides.Clear();
        _groupExpansionVersion++;
        MarkStateChanged();
        StateHasChanged();
        return Task.CompletedTask;
    }

    // The group paths encode the grouping columns and levels, so any change to the grouping makes the
    // recorded per-group exceptions meaningless; drop them rather than letting them accumulate and
    // silently apply to an unrelated group that happens to rebuild under the same path.
    private void ResetGroupExpansionState()
    {
        _groupStateOverrides.Clear();
        _groupExpansionVersion++;
    }

    // ---------------------------------------------------------- Selection
    internal bool SelectionEnabled => SelectionMode != BitSelectionMode.None;

    /// <summary>True when the given row is allowed to be selected.</summary>
    // A null entry of a page (OnRead, OnLoadMore) draws no row, so it is no row to select either: select-all, the header
    // checkbox's state and a range skip it, and the app's IsRowSelectionDisabled is never asked about it.
    internal bool CanSelectRow(TItem item) => item is not null && (IsRowSelectionDisabled is null || !IsRowSelectionDisabled(item));

    /// <summary>
    /// Records that <paramref name="item"/>'s checkbox took a <kbd>Shift</kbd>ed mousedown. Captured on
    /// <c>mousedown</c>, which is dispatched before the <c>change</c> that carries the new value but
    /// exposes no modifier keys of its own; the change event that follows on that same row is the only
    /// one it applies to.
    /// </summary>
    internal void SetRangeSelectPending(TItem item, bool shiftKey)
        => _rangeSelectPendingKey = shiftKey ? GetKey(item) : null;

    /// <param name="item">The row whose selection is being toggled.</param>
    /// <param name="value">The selected state to apply, or <c>null</c> to flip the row's current one.</param>
    /// <param name="range">Whether this toggle extends the selection from the anchor. Passed by the
    /// callers that know the modifier first-hand (the keyboard's Shift+Space); left <c>null</c> by the
    /// checkbox, whose <c>change</c> event carries no modifiers, so the mousedown captured for that row
    /// answers instead.</param>
    internal async Task ToggleRowSelectionAsync(TItem item, bool? value = null, bool? range = null)
    {
        // Consume the captured modifier regardless of the outcome, so a mousedown released without a
        // change event can never arm a later, unmodified selection. It counts only for the row it was
        // captured on, and never for a caller that stated the modifier itself.
        var pendingKey = _rangeSelectPendingKey;
        _rangeSelectPendingKey = null;
        range ??= pendingKey is not null && Equals(pendingKey, GetKey(item));

        if (SelectionMode == BitSelectionMode.None) return;
        if (!CanSelectRow(item)) return;
        var selected = value ?? !_selected.Contains(item);
        if (SelectionMode == BitSelectionMode.Single)
        {
            _selected.Clear();
            if (selected) _selected.Add(item);
            _selectionAnchor = selected ? item : default;
            _hasSelectionAnchor = selected;
        }
        else if (range is true && _hasSelectionAnchor)
        {
            // Shift+click extends from the last plainly-clicked row to this one, applying the clicked
            // checkbox's new value to the whole run - the range-selection gesture every desktop grid
            // (and file manager) shares. The anchor stays put so the range can be re-dragged from it.
            SelectRange(_selectionAnchor!, item, selected);
        }
        else
        {
            if (selected) _selected.Add(item); else _selected.Remove(item);
            _selectionAnchor = item;
            _hasSelectionAnchor = true;
        }
        await NotifySelectionAsync();
    }

    /// <summary>Applies <paramref name="selected"/> to every selectable row between (and including)
    /// the two rows, as they appear on screen. A row that is no longer rendered (the anchor was paged
    /// or filtered away, or its group collapsed) degrades to selecting just the clicked row.</summary>
    private void SelectRange(TItem from, TItem to, bool selected)
    {
        var rows = NavigableRows;
        int start = -1, end = -1;
        for (int i = 0; i < rows.Count; i++)
        {
            if (start < 0 && KeyEquals(rows[i], from)) start = i;
            if (end < 0 && KeyEquals(rows[i], to)) end = i;
        }
        if (start < 0 || end < 0)
        {
            if (selected) _selected.Add(to); else _selected.Remove(to);
            return;
        }
        if (start > end) (start, end) = (end, start);
        for (int i = start; i <= end; i++)
        {
            if (!CanSelectRow(rows[i])) continue;
            if (selected) _selected.Add(rows[i]); else _selected.Remove(rows[i]);
        }
    }

    /// <summary>Selects every selectable row of the current view (the whole filtered set in local mode;
    /// the loaded rows in server, queryable and infinite modes).</summary>
    public async Task SelectAllAsync()
    {
        if (SelectionMode != BitSelectionMode.Multiple) return;
        foreach (var item in _view)
        {
            if (CanSelectRow(item)) _selected.Add(item);
        }
        // A bulk selection change leaves no visible trace at the point that triggered it, so - unlike a
        // single checkbox, which announces itself - it is spelled out for screen-reader users.
        Announce(string.Format(Strings.AnnouncementRowsSelected, _selected.Count));
        await NotifySelectionAsync();
    }

    /// <summary>Clears the row selection.</summary>
    public async Task ClearSelectionAsync()
    {
        if (_selectedSet is not { Count: > 0 }) return;
        _selectedSet.Clear();
        _selectionAnchor = default;
        _hasSelectionAnchor = false;
        Announce(Strings.AnnouncementSelectionCleared);
        await NotifySelectionAsync();
    }

    /// <summary>
    /// Single-pass, allocation-free page selection summary: <c>All</c> drives the select-all checkbox's
    /// checked state, <c>Some</c> its indeterminate state (some but not all selectable rows selected).
    /// </summary>
    internal (bool All, bool Some) PageSelectionState
    {
        get
        {
            // Read by every render, so a grid with nothing selected does not go over its rows for it.
            if (_selectedSet is not { Count: > 0 }) return (false, false);

            int selectable = 0, selected = 0;
            foreach (var item in _pageItems)
            {
                if (!CanSelectRow(item)) continue;
                selectable++;
                if (_selected.Contains(item)) selected++;
            }
            return (selectable > 0 && selected == selectable, selected > 0 && selected < selectable);
        }
    }

    internal async Task ToggleSelectAllAsync(bool value)
    {
        foreach (var item in _pageItems)
        {
            if (!CanSelectRow(item)) continue;
            if (value) _selected.Add(item); else _selected.Remove(item);
        }
        // The select-all checkbox reports its own checked state, but not how many rows that turned into.
        Announce(_selected.Count > 0
            ? string.Format(Strings.AnnouncementRowsSelected, _selected.Count)
            : Strings.AnnouncementSelectionCleared);
        await NotifySelectionAsync();
    }

    private async Task NotifySelectionAsync()
    {
        if (SelectedItemsChanged.HasDelegate)
            await SelectedItemsChanged.InvokeAsync(_selected.ToList());
        StateHasChanged();
    }

    /// <summary>
    /// Applies the parent-controlled <see cref="SelectedItems"/> into the internal selection set,
    /// normalized to the current <see cref="SelectionMode"/> (None selects nothing, Single keeps at
    /// most one item). Does not notify the parent, since the selection is incoming rather than changed here.
    /// </summary>
    /// <summary>
    /// Removes selection and expanded-detail entries whose rows are no longer present in the (replaced)
    /// client-side data source. A null source counts as empty (all row state is dropped); otherwise only
    /// materialized sources (<see cref="ICollection{T}"/>) are pruned so a lazy
    /// <see cref="IEnumerable{T}"/> isn't enumerated an extra time. Controlled state is skipped
    /// (<see cref="SelectedItems"/>/<see cref="ExpandedDetailItems"/> are authoritative there and are
    /// re-applied on every parameter set). A pruned row goes from expanded to collapsed like any other
    /// collapse, so it is reported through <see cref="OnDetailToggle"/> too.
    /// </summary>
    private async Task PruneStaleRowStateAsync()
    {
        // A cleared source (Items set to null) drops every row, so all keyed row state goes with it;
        // returning early here would leave removed rows selected/expanded (and strongly referenced).
        if (Items is null)
        {
            if (ExpandedDetailItems is null && _expandedDetailsSet is { Count: > 0 })
            {
                var collapsed = _expandedDetailsSet.ToList();
                _expandedDetailsSet.Clear();
                await NotifyDetailsChangedAsync(collapsed, false);
            }
            if (SelectedItems is null && _selectedSet is { Count: > 0 })
            {
                _selectedSet.Clear();
                await NotifySelectionAsync();
            }
            return;
        }

        if (Items is not ICollection<TItem> source) return;

        // Only rows the grid itself keeps selected or expanded can go stale. With none, there is nothing to prune, and
        // the keys of every row of the source - read on every refresh, so on every render of the parent - are not read.
        var prunesDetails = ExpandedDetailItems is null && _expandedDetailsSet is { Count: > 0 };
        var prunesSelection = SelectedItems is null && _selectedSet is { Count: > 0 };
        if (prunesDetails is false && prunesSelection is false) return;

        var keys = new HashSet<object>();
        foreach (var item in source) keys.Add(GetKey(item));

        if (prunesDetails)
        {
            var collapsed = _expandedDetailsSet.Where(i => !keys.Contains(GetKey(i))).ToList();
            if (collapsed.Count > 0)
            {
                foreach (var item in collapsed) _expandedDetailsSet.Remove(item);
                await NotifyDetailsChangedAsync(collapsed, false);
            }
        }

        if (SelectedItems is null && _selectedSet is { Count: > 0 })
        {
            var removed = _selectedSet.RemoveWhere(i => !keys.Contains(GetKey(i)));
            if (removed > 0) await NotifySelectionAsync();
        }
    }

    private void ApplyControlledSelection()
    {
        _selected.Clear();
        if (SelectedItems is null || SelectionMode == BitSelectionMode.None) return;
        foreach (var i in SelectedItems)
        {
            _selected.Add(i);
            if (SelectionMode == BitSelectionMode.Single) break;
        }
    }

    internal async Task HandleRowClickAsync(TItem item)
    {
        // A disabled grid answers no pointer on its rows, its own events included, the way a disabled button raises no click.
        if (Disabled) return;

        if (OnRowClick.HasDelegate) await OnRowClick.InvokeAsync(item);

        // While a row is being edited, clicks must not disturb the edit: moving the single-selection or
        // expanding a detail row would shift the editors out from under the pointer mid-edit.
        if (_editItem is not null) return;

        if (SelectionMode == BitSelectionMode.Single)
            await ToggleRowSelectionAsync(item, true);

        if (ExpandDetailOnRowClick)
            await ToggleDetailAsync(item);
    }

    internal async Task HandleRowDoubleClickAsync(TItem item)
    {
        if (Disabled) return;

        if (OnRowDoubleClick.HasDelegate) await OnRowDoubleClick.InvokeAsync(item);
    }

    // ------------------------------------------------------ Detail rows
    /// <summary>True when the given row's <see cref="DetailTemplate"/> content is currently expanded.</summary>
    public bool IsDetailExpanded(TItem item) => _expandedDetails.Contains(item);

    /// <summary>Expands the given row's detail content. No-op without a <see cref="DetailTemplate"/>,
    /// or when the row is already expanded.</summary>
    public Task ExpandDetailAsync(TItem item) => SetDetailExpandedAsync(item, true);

    /// <summary>Collapses the given row's detail content.</summary>
    public Task CollapseDetailAsync(TItem item) => SetDetailExpandedAsync(item, false);

    /// <summary>Expands the given row's detail content when it is collapsed, and collapses it otherwise.</summary>
    public Task ToggleDetailAsync(TItem item) => SetDetailExpandedAsync(item, !IsDetailExpanded(item));

    /// <summary>Expands or collapses a row's detail content. No-op without a <see cref="DetailTemplate"/>
    /// or when the row is already in the requested state.</summary>
    public async Task SetDetailExpandedAsync(TItem item, bool expanded)
    {
        if (!HasDetailTemplate) return;

        var changed = expanded ? _expandedDetails.Add(item) : _expandedDetails.Remove(item);
        if (!changed) return;

        if (OnDetailToggle.HasDelegate)
            await OnDetailToggle.InvokeAsync(new BitDataGridDetailEventArgs<TItem> { Item = item, Expanded = expanded });

        await NotifyDetailsAsync();
    }

    /// <summary>Expands the detail content of every row of the current view. In local mode that is
    /// every row matching the active filters, not only the rendered page; in server, queryable and
    /// infinite modes the grid only holds the rows fetched so far, so only those are expanded.
    /// Raises <see cref="OnDetailToggle"/> once per newly expanded row.
    /// No-op without a <see cref="DetailTemplate"/>.</summary>
    public async Task ExpandAllDetailsAsync()
    {
        if (!HasDetailTemplate) return;

        var changed = new List<TItem>();
        foreach (var item in _view)
        {
            if (_expandedDetails.Add(item)) changed.Add(item);
        }
        if (changed.Count == 0) return;

        await NotifyDetailsChangedAsync(changed, true);
    }

    /// <summary>Collapses every expanded detail row, raising <see cref="OnDetailToggle"/> once per row.</summary>
    public async Task CollapseAllDetailsAsync()
    {
        if (_expandedDetailsSet is not { Count: > 0 }) return;

        var changed = _expandedDetailsSet.ToList();
        _expandedDetailsSet.Clear();

        await NotifyDetailsChangedAsync(changed, false);
    }

    /// <summary>
    /// Reports a batch of rows whose expanded state just changed: <see cref="OnDetailToggle"/> once per
    /// row (so a per-row listener sees the same events it would for one-at-a-time toggling), then the
    /// new set through <see cref="ExpandedDetailItemsChanged"/>.
    /// </summary>
    private async Task NotifyDetailsChangedAsync(List<TItem> changed, bool expanded)
    {
        if (OnDetailToggle.HasDelegate)
        {
            foreach (var item in changed)
                await OnDetailToggle.InvokeAsync(new BitDataGridDetailEventArgs<TItem> { Item = item, Expanded = expanded });
        }

        await NotifyDetailsAsync();
    }

    private async Task NotifyDetailsAsync()
    {
        if (ExpandedDetailItemsChanged.HasDelegate)
            await ExpandedDetailItemsChanged.InvokeAsync(_expandedDetails.ToList());

        StateHasChanged();
    }

    /// <summary>
    /// Applies the parent-controlled <see cref="ExpandedDetailItems"/> into the internal set. Does not
    /// notify the parent, since the state is incoming rather than changed here.
    /// </summary>
    private void ApplyControlledExpandedDetails()
    {
        _expandedDetails.Clear();
        if (ExpandedDetailItems is null) return;
        foreach (var item in ExpandedDetailItems) _expandedDetails.Add(item);
    }

    // ---------------------------------------------------------- Editing
    internal bool IsCellEditMode => EditMode == BitDataGridEditMode.Cell;

    /// <summary>Whether cells take the focus and the keyboard: <see cref="CellNavigation"/>, which an editable
    /// grid in Cell mode always has - a cell that only a double-click could open would shut out the keyboard - and so
    /// does a grid whose rows are selected by a click (Single), which has no checkbox the keyboard could use instead.</summary>
    internal bool CellNavigationActive => CellNavigation || (Editable && IsCellEditMode) || SelectionMode == BitSelectionMode.Single;

    /// <summary>Whether assistive technologies are told the grid is a table (<c>role="table"</c>, cells <c>cell</c>)
    /// rather than a grid. The grid role promises the keyboard of the ARIA grid pattern - a cell takes the focus and the
    /// arrow keys move it - which only <see cref="CellNavigationActive"/> provides: without it no cell can be focused.
    /// A tree stays a treegrid, whose rows nest and open from the keyboard.</summary>
    internal bool IsStaticTable => CellNavigationActive is false && IsTreeMode is false;

    /// <summary>The role of every cell that heads nothing: <c>cell</c> in a table (<see cref="IsStaticTable"/>),
    /// <c>gridcell</c> in a grid or a treegrid.</summary>
    internal string CellRole => IsStaticTable ? "cell" : "gridcell";

    /// <summary>Whether this cell shows its editor: every cell of the edited row in Row mode, only the
    /// opened one in Cell mode.</summary>
    internal bool IsEditingCell(TItem item, BitDataGridColumn<TItem> column)
        => IsEditing(item) && (!IsCellEditMode || _editColumnId == column.Id);

    // Whether an Escape on a navigable cell cancels an edit, the one rule the cells' keyboard handling
    // (_BitDataGridCell.HandleKeyDown, HandleCellKeyDownAsync) and their Escape claim both go by: the open cell
    // cancels its own edit, and any other cell the one that is open, so the key is the grid's while an edit is.
    internal bool CancelsEditOnEscape => _editItem is not null;

    // Whether the key the cells, the rows and the headers are about to hear was pressed inside a surface rendered in
    // their content - a dialog, a panel or a modal of a template - rather than in the grid itself. No surface stops a
    // key, so the page's shortcuts keep working while one is open, and the grid's handlers hear its keys on their way
    // out too; they leave them to it. The script reports it ahead of the keydown, whenever it changes.
    internal bool KeyInNestedSurface { get; private set; }

    /// <summary>Invoked from JavaScript ahead of a keydown when whether it was pressed inside a surface rendered in the
    /// grid's content changes (see <c>KeyInNestedSurface</c>).</summary>
    [JSInvokable]
    public void OnNestedSurfaceKey(bool nested) => KeyInNestedSurface = nested;

    // Whether the click, double-click or right-click the cells and the rows are about to hear landed on a control in a
    // cell - a button, a link or an input of a template, an element marked data-bit-interactive, the grid's own control
    // cells - or in a surface or a grid rendered in a cell's content, rather than on the cell itself. The click is the
    // control's: the cells and the rows hear it on its way out too, and leave it to it - no row selected or expanded,
    // no editor opened, none of their click events raised. The script reports it ahead of the click, whenever it
    // changes, and again after a report that may not have arrived (BitDataGrid.ts, reportCellControlClick).
    internal bool ClickOnCellControl { get; private set; }

    /// <summary>Invoked from JavaScript ahead of a click, a double-click or a right-click when whether it landed on a
    /// control in a cell of the grid changes (see <c>ClickOnCellControl</c>).</summary>
    [JSInvokable]
    public void OnCellControlClick(bool onControl) => ClickOnCellControl = onControl;

    internal int EditVersion => _editVersion;

    /// <summary>The column of the cell open for editing in <see cref="BitDataGridEditMode.Cell"/> mode, or <c>null</c>.</summary>
    public string? EditingColumnId => _editColumnId;

    internal bool ColumnEditable(BitDataGridColumn<TItem> column)
        // Value-type rows are excluded from inline editing: TItem is held (and passed to the property
        // setter) by value, so edits would mutate a throwaway copy and never persist back to the bound
        // data. Disallowing the editor here avoids silently discarding the user's input.
        => !typeof(TItem).IsValueType
        && column.HasField && column.Accessor?.CanWrite == true && (column.Editable ?? Editable);

    /// <summary>The row currently in inline-edit mode, or <c>null</c> when no edit is open.</summary>
    public TItem? EditingItem => _editItem;

    /// <summary>
    /// Puts the given row into inline-edit mode, exactly as its Edit button (or <kbd>Enter</kbd>/
    /// <kbd>F2</kbd> on a navigable cell) does - the hook for starting an edit from a row
    /// double-click, a context menu or any chrome of your own. The row's current values are
    /// snapshotted so <see cref="CancelEditAsync"/> can restore them.
    /// </summary>
    public void BeginEdit(TItem item)
    {
        // Re-opening the row that is already being edited would reset the buffer and throw away
        // whatever the user has typed so far. A second Edit click (or a double-click on an already
        // open row) must leave the edit exactly as it is.
        if (_editItem is not null && KeyEquals(_editItem, item)) return;

        OpenEdit(item, IsCellEditMode ? FirstEditableColumn()?.Id : null);
        StateHasChanged();
    }

    /// <summary>
    /// Opens an inline edit at a given cell and moves the focus into its editor: in Row mode the whole
    /// row opens, in Cell mode only that cell, after committing any other cell that is open (and staying
    /// put if that commit is refused by a validation error). No-op for a column that is not editable.
    /// </summary>
    public async Task BeginEditAsync(TItem item, string columnId)
    {
        if (item is null || columnId is null) return;
        if (_columnsById.TryGetValue(columnId, out var column)) await BeginEditAtAsync(item, column);
    }

    /// <param name="item">The row to edit.</param>
    /// <param name="column">The column whose editor takes the focus.</param>
    /// <param name="typed">Whether the edit was opened by typing into the cell: the editor then takes the typed text
    /// (gathered by BitDataGrid.ts while it opens) in place of the value, the way a spreadsheet cell does.</param>
    internal async Task BeginEditAtAsync(TItem item, BitDataGridColumn<TItem> column, bool typed = false)
    {
        if (Disabled || !ColumnEditable(column)) return;

        // Moving on from an open edit commits it, in either mode, so a key pressed on another row (Enter, F2 or the
        // first character typed into it) never throws away what was typed there - and a commit refused by a
        // validation error keeps that edit open instead.
        var sameEdit = _editItem is not null && KeyEquals(_editItem, item) && (!IsCellEditMode || _editColumnId == column.Id);
        if (!sameEdit)
        {
            if (_editItem is not null)
            {
                await CommitEditAsync();
                if (_editItem is not null) return;
            }
            OpenEdit(item, IsCellEditMode ? column.Id : null);
        }

        _editorFocusRequest = column.Id;
        _editorFocusTyped = typed;
        StateHasChanged();
    }

    /// <summary>
    /// Whether typing into the column's focused cell opens its editor with what was typed - the cells of the built-in
    /// text and number editors. A custom EditTemplate, and the date, boolean and enum editors (which are pickers, not
    /// boxes to type into), open with Enter or F2 instead.
    /// </summary>
    internal bool OpensEditorByTyping(BitDataGridColumn<TItem> column)
        => Disabled is false && CellNavigationActive && column.EditTemplate is null && ColumnEditable(column)
        && column.EffectiveDataType is BitDataGridColumnDataType.Text or BitDataGridColumnDataType.Number;

    // The keys that start an edit by typing: a printable character (Space is the selection's), or Backspace, which
    // opens the editor empty. A number cell takes only what a number can start with.
    private static bool IsTypingKey(KeyboardEventArgs e, BitDataGridColumnDataType type)
    {
        if (e.CtrlKey || e.MetaKey || e.AltKey) return false;
        if (e.Key == "Backspace") return true;
        if (e.Key is not { Length: 1 } key || key == " ") return false;
        return type is not BitDataGridColumnDataType.Number || key[0] is (>= '0' and <= '9') or '-' or '+' or '.' or ',';
    }

    // The command column's Edit button: it is replaced by Save the moment it is pressed, so the focus
    // it held moves into the row's first editor instead of dropping to the document.
    internal void BeginEditFromCommand(TItem item)
    {
        if (Disabled) return;
        BeginEdit(item);
        _editorFocusRequest = string.Empty;
    }

    internal async Task CommitEditFromCommandAsync(TItem item)
    {
        await CommitEditAsync();
        if (_editItem is null) RequestCommandFocus(item);
    }

    internal async Task CancelEditFromCommandAsync(TItem item)
    {
        await CancelEditAsync();
        RequestCommandFocus(item);
    }

    private void RequestCommandFocus(TItem item)
    {
        _commandFocusItem = item;
        _commandFocusPending = true;
        StateHasChanged();
    }

    private BitDataGridColumn<TItem>? FirstEditableColumn() => VisibleColumns.FirstOrDefault(ColumnEditable);

    private void OpenEdit(TItem item, string? columnId)
    {
        _editItem = item;
        _isNewItem = false;
        _editBuffer = null;
        _editErrors = null;
        _editColumnId = columnId;
        _editVersion++;
        SnapshotEdit(item);
    }

    /// <summary>
    /// Tab / Shift+Tab in the cell open in Cell mode: commits it, then opens the next (or previous) editable
    /// cell, running on to the next row at the end of one. A commit refused by a validation error keeps the
    /// cell open; past the last editable cell the focus returns to the cell just committed.
    /// </summary>
    internal async Task MoveCellEditAsync(TItem item, BitDataGridColumn<TItem> column, bool backwards)
    {
        await CommitEditAsync();
        if (_editItem is not null) return;

        // Read after the commit: its refresh may have re-sorted the row elsewhere.
        var rows = NavigableRows;
        var cols = VisibleColumns;
        var r = IndexOfRow(rows, item);
        var c = -1;
        for (int i = 0; i < cols.Count; i++) if (ReferenceEquals(cols[i], column)) c = i;
        var step = backwards ? -1 : 1;

        if (r >= 0 && c >= 0)
        {
            c += step;
            while (r >= 0 && r < rows.Count)
            {
                for (; c >= 0 && c < cols.Count; c += step)
                {
                    if (!ColumnEditable(cols[c])) continue;
                    await BeginEditAtAsync(rows[r], cols[c]);
                    return;
                }
                r += step;
                c = backwards ? cols.Count - 1 : 0;
            }
        }

        RefocusFocusedCell();
    }

    /// <summary>Invoked from JavaScript when the focus leaves the cell open in Cell mode: the edit
    /// commits, exactly as Enter would. A report for an edit that is already over is ignored.</summary>
    [JSInvokable]
    public async Task OnCellEditBlurAsync(int editVersion)
    {
        if (!IsCellEditMode || _editItem is null || editVersion != _editVersion) return;
        await CommitEditAsync();
    }

    /// <summary>
    /// Appends a blank row built by <see cref="NewItemFactory"/> above the view and opens it for
    /// editing, exactly as the toolbar Add button does. No-op without a factory; the new row reaches
    /// the caller through <see cref="OnRowCreate"/> and, once committed, <see cref="OnRowSave"/>.
    /// </summary>
    public async Task AddNewRowAsync()
    {
        if (NewItemFactory is null) return;
        var item = NewItemFactory();
        _pendingNew = item;
        _editItem = item;
        _isNewItem = true;
        _editSnapshot = null;
        _editBuffer = null;
        _editErrors = null;
        _editColumnId = IsCellEditMode ? FirstEditableColumn()?.Id : null;
        _editVersion++;
        // The Add button stays where it is, but the row it added is where the user types next.
        _editorFocusRequest = string.Empty;
        if (OnRowCreate.HasDelegate) await OnRowCreate.InvokeAsync(item);
        StateHasChanged();
    }

    private void SnapshotEdit(TItem item)
    {
        _editSnapshot = new Dictionary<string, object?>();
        foreach (var col in _columns.Where(ColumnEditable))
            _editSnapshot[col.Id] = col.GetValue(item);
    }

    /// <summary>
    /// Commits the open inline edit: the buffered values are written to the row and
    /// <see cref="OnRowSave"/> is raised. Refuses to commit while any editor holds an invalid value
    /// (the row simply stays in edit mode with its messages shown).
    /// </summary>
    public async Task CommitEditAsync()
    {
        if (_editItem is null) return;

        // Saving is blocked while any editor holds an invalid value; the errors are already rendered
        // under their editors, so just stay in edit mode.
        if (HasEditErrors)
        {
            StateHasChanged();
            return;
        }

        var item = _editItem;

        // Apply the buffered edits to the live object only now, at commit. Until this point the
        // built-in editors never touched the row, so a Cancel (or an abandoned edit) leaves it intact.
        if (_editBuffer is not null)
        {
            foreach (var (colId, value) in _editBuffer)
                if (_columnsById.TryGetValue(colId, out var col))
                    col.Accessor?.SetValue(item, value);
                    _rowsDataVersion++;
        }

        ClearEditState();
        if (OnRowSave.HasDelegate) await OnRowSave.InvokeAsync(item);
        await RefreshAsync();
    }

    /// <summary>Abandons the open inline edit, restoring the row to the values it had when the edit
    /// began, and raises <see cref="OnRowCancel"/>.</summary>
    public async Task CancelEditAsync()
    {
        if (_editItem is null) return;
        var item = _editItem;
        // Built-in editors only wrote to the (now discarded) buffer, so the snapshot restore below is
        // solely for custom EditTemplates, which bind straight to the item.
        if (!_isNewItem && _editSnapshot is not null)
        {
            foreach (var (colId, value) in _editSnapshot)
                if (_columnsById.TryGetValue(colId, out var col))
                    col.Accessor?.SetValue(item, value);
                    _rowsDataVersion++;
        }
        ClearEditState();
        if (OnRowCancel.HasDelegate) await OnRowCancel.InvokeAsync(item);
        StateHasChanged();
    }

    private void ClearEditState()
    {
        _editItem = default;
        _editColumnId = null;
        _editorFocusRequest = null;
        _pendingNew = default;
        _editSnapshot = null;
        _isNewItem = false;
        _editBuffer = null;
        _editErrors = null;
    }

    /// <summary>Removes the row from the selection and raises <see cref="OnRowDelete"/> so the caller
    /// can drop it from the data source, then refreshes the view. The grid never deletes from the
    /// bound collection itself.</summary>
    public async Task DeleteRowAsync(TItem item)
    {
        if (OnRowDelete.HasDelegate)
        {
            await OnRowDelete.InvokeAsync(item);
            // Deleting leaves no visible trace at the trigger point (button or Delete key), so tell
            // screen-reader users it happened; only announce when a handler actually processed it.
            Announce(Strings.AnnouncementRowDeleted);
        }
        _selected.Remove(item);
        await RefreshAsync();
    }

    internal void SetEditValue(BitDataGridColumn<TItem> column, object? value)
    {
        if (_editItem is null || column.Accessor is null) return;

        _editBuffer ??= new Dictionary<string, object?>();
        _editErrors ??= new Dictionary<string, string>();

        // Convert first (same coercion a direct write would apply), but into the buffer, not the row.
        if (!column.Accessor.TryConvertValue(value, out var converted))
        {
            // Keep the raw input so the editor doesn't wipe what the user typed, and surface the
            // conversion failure - previously unparseable input was silently discarded.
            _editBuffer[column.Id] = value;
            _editStateVersion++;
            _editErrors[column.Id] = string.Format(Strings.InvalidValueError, column.DisplayTitle);
            StateHasChanged();
            return;
        }

        var error = column.Validate?.Invoke(_editItem, converted);
        if (error is not null) _editErrors[column.Id] = error;
        else _editErrors.Remove(column.Id);

        _editBuffer[column.Id] = converted;
        _editStateVersion++;
        StateHasChanged();
    }

    /// <summary>The value an editor should display: the buffered pending edit when one exists,
    /// otherwise the row's current value.</summary>
    internal object? GetEditValue(BitDataGridColumn<TItem> column, TItem item)
        => _editBuffer is not null && _editBuffer.TryGetValue(column.Id, out var pending)
            ? pending
            : column.GetValue(item);

    /// <summary>The active validation error for a column of the row being edited, or null.</summary>
    internal string? GetEditError(BitDataGridColumn<TItem> column)
        => _editErrors is not null && _editErrors.TryGetValue(column.Id, out var error) ? error : null;

    /// <summary>True while any editor of the row being edited holds an invalid value.</summary>
    internal bool HasEditErrors => _editErrors is { Count: > 0 };

    /// <summary>
    /// Drops a dangling inline edit whose row is no longer in the rendered view (it was filtered,
    /// sorted or paged away, or the data source was replaced mid-edit). The snapshot is restored first
    /// so the abandoned row doesn't keep half-committed values, mirroring an explicit Cancel.
    /// A pending new row is exempt: it renders above the view and is never part of _pageItems.
    /// </summary>
    private void ReconcileEditState()
    {
        if (_editItem is null || _isNewItem) return;

        foreach (var item in _pageItems)
        {
            if (KeyEquals(item, _editItem)) return;
        }

        var item2 = _editItem;
        if (_editSnapshot is not null)
        {
            foreach (var (colId, value) in _editSnapshot)
                if (_columnsById.TryGetValue(colId, out var col))
                    col.Accessor?.SetValue(item2, value);
                    _rowsDataVersion++;
        }
        _editItem = default;
        _editSnapshot = null;
        _isNewItem = false;
        _editBuffer = null;
        _editErrors = null;
    }

    // ---------------------------------------------------------- Resizing
    internal async Task StartResizeAsync(BitDataGridColumn<TItem> column, double clientX)
    {
        var press = ++_resizePress;
        _resizePressColumn = column;
        // Everything the drag reads is gathered before it starts: setting _resizingColumn renders the
        // overlay that feeds OnResizeMove, which must not see a start width or direction still pending.
        var rtl = await IsRtlAsync(JS);
        // Prefer the header cell's real rendered width: a %/fr-sized column has no px width .NET could
        // parse, and even a px-declared one may be constrained by min/max at render time. Falls back to
        // parsing the declared width when JS is unavailable (prerendering, disconnected circuit).
        var startWidth = column.ResizedWidth ?? await MeasureColumnWidthAsync(column);
        // The handle was released while those were read - a click, a double-click to fit the column - so there is
        // no drag to follow: the overlay would only cover the page and resize the column after the button is up.
        if (press != _resizePress) return;
        _resizeRtl = rtl;
        _resizeStartX = clientX;
        _resizeStartWidth = startWidth;
        _resizingColumn = column;
        StateHasChanged();
    }

    private async Task<double> MeasureColumnWidthAsync(BitDataGridColumn<TItem> column)
    {
        try
        {
            var width = await JS.InvokeScriptAsync<double>("BitBlazorUI.DataGrid.getWidth", column.HeaderCellRef);
            if (width > 0) return width;
        }
        catch (JSException) { }
        catch (JSDisconnectedException) { }
        return ParseInitialWidth(column);
    }

    // Bumped by every press and every release of a resize handle, so a drag whose start is still being read knows
    // the handle has been let go in the meantime.
    private int _resizePress;

    // The column of the resize handle pressed last, which the second press of a double click that lands on the overlay
    // the first press put up still belongs to (see OnResizeOverlayMouseDownAsync). It is let go of once that press could
    // no longer be the first of a double click: the press became a drag, or another press came after it.
    private BitDataGridColumn<TItem>? _resizePressColumn;

    // How far the pointer may move from a press of a resize handle, in CSS pixels, before the press is a drag rather than
    // the first press of a double click - about the distance within which the platforms still count two presses as one.
    private const double ResizeDoubleClickSlop = 4;

    /// <summary>The release of a resize handle's press, before the overlay that follows a drag has been rendered: a drag
    /// still being started is called off, and one the overlay is already on its way to the browser for is ended - the
    /// overlay would otherwise stay over the page with no button down, resizing the column as the pointer moves.</summary>
    internal void ReleaseResizeHandle()
    {
        _resizePress++;
        if (_resizingColumn is not null) EndResize();
    }

    /// <summary>The second press of a double click on a resize handle fits the column to its content. It is read off the
    /// press (its click count) rather than the dblclick event: every press starts a drag whose overlay covers the page,
    /// and where that overlay is rendered before the button comes back up - in WebAssembly, or over a fast link - the
    /// release lands on it rather than on the handle, and the dblclick with it. The drag the press started is called off,
    /// since there is nothing to follow.</summary>
    internal async Task OnResizerMouseDownAsync(BitDataGridColumn<TItem> column, MouseEventArgs e)
    {
        if (e.Detail < 2 || e.Button != 0) return;

        _resizePressColumn = null;
        ReleaseResizeHandle();
        await AutoFitAsync(column);
    }

    /// <summary>The second press of a double click on a resize handle that lands on the drag overlay instead. Where the
    /// overlay of the first press reaches the browser before that press is released - over a fast link - it is taken down
    /// only a round trip after the release, and a second press that follows quickly finds it still over the handle. That
    /// is the handle's second press all the same, so it fits the column the first press was on, as OnResizerMouseDownAsync
    /// does. Only the first press on the overlay after the handle's can be that one, and only while the handle's press is
    /// still a click rather than a drag: a press after a drag, or the second press of a double click whose first press
    /// already landed on the overlay (a cell double-clicked under an overlay a slow link keeps up), fits nothing. Nor does
    /// a column whose handle is gone by then - the grid disabled, the column made fixed - which the press of a handle
    /// that is still there could not have reached either.</summary>
    internal Task OnResizeOverlayMouseDownAsync(MouseEventArgs e)
    {
        var column = _resizePressColumn;
        _resizePressColumn = null;

        if (column is null || ColumnResizable(column) is false) return Task.CompletedTask;

        return OnResizerMouseDownAsync(column, e);
    }

    internal void OnResizeMove(double clientX)
    {
        if (_resizingColumn is null) return;
        var delta = clientX - _resizeStartX;
        // A press that has become a drag is no first press of a double click (see OnResizeOverlayMouseDownAsync).
        if (Math.Abs(delta) > ResizeDoubleClickSlop) _resizePressColumn = null;
        if (_resizeRtl) delta = -delta;
        var newWidth = Math.Max(_resizingColumn.MinWidth, _resizeStartWidth + delta);
        if (_resizingColumn.MaxWidth is { } max) newWidth = Math.Min(max, newWidth);
        // A width held at a bound, or a pointer that only moved up or down, changes nothing.
        if (_resizingColumn.ResizedWidth == newWidth)
        {
            SkipEventRender();
            return;
        }
        _resizingColumn.ResizedWidth = newWidth;
        StateHasChanged();
    }

    internal void EndResize()
    {
        if (_resizingColumn is not null) MarkStateChanged();
        _resizingColumn = null;
        StateHasChanged();
    }

    // The arrow keys move the edge by this many pixels, and by five times as many with Shift held.
    private const double KeyboardResizeStep = 10;

    /// <summary>
    /// The keyboard side of a column's resize handle, a focusable separator: Left/Right move its edge (mirrored in a
    /// right-to-left grid, so the arrow always points the way the edge goes), Home and End take the column to its
    /// MinWidth and MaxWidth, and Enter fits it to its content like a double-click. Ctrl+Arrow is passed on to the
    /// header, which moves the column.
    /// </summary>
    internal async Task OnResizerKeyDownAsync(BitDataGridColumn<TItem> column, KeyboardEventArgs e)
    {
        if (e.CtrlKey)
        {
            await OnHeaderKeyDownAsync(column, e);
            return;
        }

        if (!ColumnResizable(column) || e.AltKey || e.MetaKey) return;

        switch (e.Key)
        {
            case "Enter":
                await AutoFitAsync(column);
                return;

            case "Home":
                SetColumnWidth(column, column.MinWidth);
                return;

            case "End":
                if (column.MaxWidth is { } max) SetColumnWidth(column, max);
                return;

            case "ArrowLeft":
            case "ArrowRight":
                var widen = (e.Key == "ArrowRight") != await IsRtlArrowAsync(JS, e.Key);
                var step = KeyboardResizeStep * (e.ShiftKey ? 5 : 1);
                var current = column.ResizedWidth ?? await MeasureColumnWidthAsync(column);
                SetColumnWidth(column, current + (widen ? step : -step));
                return;
        }
    }

    private void SetColumnWidth(BitDataGridColumn<TItem> column, double width)
    {
        width = Math.Max(column.MinWidth, width);
        if (column.MaxWidth is { } max) width = Math.Min(max, width);
        if (column.ResizedWidth == width) return;

        column.ResizedWidth = width;
        InvalidateVisibleColumns();
        MarkStateChanged();
        StateHasChanged();
    }

    internal bool IsResizing => _resizingColumn is not null;

    private static double ParseInitialWidth(BitDataGridColumn<TItem> column)
    {
        if (!string.IsNullOrEmpty(column.Width) && column.Width.EndsWith("px")
            && double.TryParse(column.Width[..^2], NumberStyles.Any, CultureInfo.InvariantCulture, out var px))
            return px;
        return 150;
    }

    // -------------------------------------------------------- Reordering
    internal void StartColumnDrag(BitDataGridColumn<TItem> column) => _dragColumn = column;

    internal void DropColumn(BitDataGridColumn<TItem> target)
    {
        if (_dragColumn is null || _dragColumn == target) { _dragColumn = null; return; }
        if (!ColumnReorderable(_dragColumn) || !ColumnReorderable(target)) { _dragColumn = null; return; }
        var from = _columns.IndexOf(_dragColumn);
        var to = _columns.IndexOf(target);
        if (from < 0 || to < 0) { _dragColumn = null; return; }
        _columns.RemoveAt(from);
        _columns.Insert(to, _dragColumn);
        _dragColumn = null;
        InvalidateVisibleColumns();
        MarkStateChanged();
        StateHasChanged();
    }

    // The column whose header takes the focus back after the render that moved it: moving the keyed header element
    // in the DOM takes the focus off it, so it is put back once the render is done.
    private BitDataGridColumn<TItem>? _focusHeaderColumn;

    // Where the focus goes after the next render, when the control that held it is about to disappear or move: CSS
    // selectors tried in order inside this grid (never a nested one), the first focusable match taking it.
    private string[]? _focusAfterRender;

    // The same for a pager button that is about to be disabled, but only if the focus was indeed lost with it: the user
    // may have moved on to another control by the time the render is there.
    private string[]? _pagerFocusAfterRender;

    private static string AttributeValue(string value) => value.Replace("\\", "\\\\").Replace("\"", "\\\"");

    /// <summary>The toolbar's Clear filters button: it disappears with the filters, so the focus moves on to where the
    /// next filter is typed - the filter row, else the search box, else the toolbar - instead of dropping to the page.</summary>
    internal async Task ClearFiltersFromToolbarAsync()
    {
        await ClearFiltersAsync();
        _focusAfterRender = [".bit-dtg-filter-row :is(input, select, button)", ".bit-dtg-search-input", ".bit-dtg-toolbar button"];
        StateHasChanged();
    }

    /// <summary>The search box's clear button: it disappears with the term, so the focus goes back into the box.</summary>
    internal async Task ClearSearchFromButtonAsync()
    {
        await SearchAsync(null);
        _focusAfterRender = [".bit-dtg-search-input"];
        StateHasChanged();
    }

    /// <summary>A move button of the column chooser: the keyed item moves with its column, which takes the focus off
    /// the button, so it is put back on the same button - or on the other one when the column reached an end.</summary>
    internal async Task MoveColumnFromChooserAsync(BitDataGridColumn<TItem> column, int delta)
    {
        await MoveColumnByAsync(column, delta);
        var item = $".bit-dtg-chooser-item[data-col-id=\"{AttributeValue(column.Id)}\"]";
        _focusAfterRender = [FormattableString.Invariant($"{item} [data-move=\"{delta}\"]"), $"{item} [data-move]", $"{item} input"];
        StateHasChanged();
    }

    /// <summary>
    /// Moves a column to the given 0-based position among all the columns (hidden ones included), the order
    /// <see cref="GetState"/> records. Works whatever the column's <c>Reorderable</c> says, as the other programmatic
    /// APIs do; an unknown id is ignored and the index is clamped.
    /// </summary>
    public Task MoveColumnAsync(string columnId, int index)
    {
        if (columnId is null || !_columnsById.TryGetValue(columnId, out var column)) return Task.CompletedTask;

        var from = _columns.IndexOf(column);
        var to = Math.Clamp(index, 0, _columns.Count - 1);
        if (from < 0 || from == to) return Task.CompletedTask;

        _columns.RemoveAt(from);
        _columns.Insert(to, column);
        InvalidateVisibleColumns();
        MarkStateChanged();
        StateHasChanged();
        return Task.CompletedTask;
    }

    // The neighbour a step moves a column past: among the visible columns for the header (moving past a hidden one
    // would change nothing on screen), among all of them for the column chooser, which lists the hidden ones too.
    // Null when there is none, or when it is not reorderable - the same rule a drop onto it follows.
    private BitDataGridColumn<TItem>? ColumnMoveTarget(BitDataGridColumn<TItem> column, int delta, bool visibleOnly)
    {
        if (!ColumnReorderable(column)) return null;

        var list = visibleOnly ? VisibleColumns : _columns;
        var index = -1;
        for (int i = 0; i < list.Count; i++)
        {
            if (ReferenceEquals(list[i], column)) { index = i; break; }
        }
        if (index < 0) return null;

        var target = index + Math.Sign(delta);
        if (target < 0 || target >= list.Count) return null;

        return ColumnReorderable(list[target]) ? list[target] : null;
    }

    internal bool CanMoveColumn(BitDataGridColumn<TItem> column, int delta) => ColumnMoveTarget(column, delta, visibleOnly: false) is not null;

    /// <summary>Moves a column one place toward the start (<paramref name="delta"/> -1) or the end (+1), the way the
    /// column chooser's buttons and Ctrl+Arrow on a header do, and announces where it landed.</summary>
    internal Task MoveColumnByAsync(BitDataGridColumn<TItem> column, int delta, bool visibleOnly = false)
    {
        if (ColumnMoveTarget(column, delta, visibleOnly) is not { } target) return Task.CompletedTask;

        var from = _columns.IndexOf(column);
        var to = _columns.IndexOf(target);
        _columns.RemoveAt(from);
        _columns.Insert(to, column);
        InvalidateVisibleColumns();
        MarkStateChanged();

        var visible = VisibleColumns;
        var position = 0;
        for (int i = 0; i < visible.Count; i++)
        {
            if (ReferenceEquals(visible[i], column)) { position = i + 1; break; }
        }
        if (position > 0) Announce(string.Format(Strings.AnnouncementColumnMoved, column.DisplayTitle, position, visible.Count));

        StateHasChanged();
        return Task.CompletedTask;
    }

    /// <summary>Ctrl+Left/Right on anything focused in a reorderable header moves its column one place, mirrored in a
    /// right-to-left grid, and keeps the focus on the moved header.</summary>
    internal async Task OnHeaderKeyDownAsync(BitDataGridColumn<TItem> column, KeyboardEventArgs e)
    {
        if (KeyInNestedSurface) return;
        if (!e.CtrlKey || e.AltKey || e.MetaKey || e.ShiftKey) return;
        if (e.Key is not ("ArrowLeft" or "ArrowRight")) return;
        if (!ColumnReorderable(column)) return;

        var forward = (e.Key == "ArrowRight") != await IsRtlArrowAsync(JS, e.Key);
        if (ColumnMoveTarget(column, forward ? 1 : -1, visibleOnly: true) is null) return;

        _focusHeaderColumn = column;
        await MoveColumnByAsync(column, forward ? 1 : -1, visibleOnly: true);
    }

    /// <summary>Whether the column's cells render a native tooltip with their full text.</summary>
    internal bool ColumnShowsTooltip(BitDataGridColumn<TItem> column) => column.ShowTooltip ?? ShowCellTooltips;

    /// <summary>
    /// Whether the column's header and cells wrap their text over several lines (letting the row grow)
    /// instead of clipping it to one. Suppressed while <see cref="Virtualize"/> is on, which needs
    /// every row to be exactly <see cref="RowHeight"/> tall - a wrapped row would desync the
    /// virtualizer's scroll math from the rendered rows.
    /// </summary>
    internal bool ColumnWrapsText(BitDataGridColumn<TItem> column) => !Virtualize && (column.WrapText ?? WrapCellText);

    // A disabled grid offers neither pointer gesture: the resizer is not rendered and no header is draggable.
    internal bool ColumnResizable(BitDataGridColumn<TItem> column) => Disabled is false && (column.Resizable ?? Resizable);
    internal bool ColumnReorderable(BitDataGridColumn<TItem> column) => Disabled is false && (column.Reorderable ?? Reorderable);

    /// <summary>Whether the header of the column renders as the button that sorts it: a disabled grid keeps the
    /// sort it shows (aria-sort included) but offers no way to change it.</summary>
    internal bool HeaderSortable(BitDataGridColumn<TItem> column) => Disabled is false && ColumnSortable(column);

    // ----------------------------------------------------- Row reordering
    // Row reordering moves items by index within the bound source list (see DropRowAsync). That is only
    // coherent when the rendered order maps 1:1 to that source, so it is disabled whenever the view is
    // transformed (sorting, filtering, quick search, grouping, tree mode) or driven remotely
    // (server/infinite), where _view no longer matches the underlying Items list. The quick search is
    // gated exactly like the per-column filters: it removes rows from the view too, so dropping onto the
    // visually-next row would move the dragged row past every row the search hid. Centralizing the gate
    // here keeps the drag handle, drag start, keyboard move and drop all consistent.
    internal bool RowReorderEnabled => RowReorderable
        && _sorts.Count == 0
        && _filters.Count == 0
        && _advancedTree is null
        && _search is null
        && _groups.Count == 0
        && !IsTreeMode
        && !IsServerMode
        && !IsInfiniteMode
        // A query has no list to move a row in, whether or not the runtime translates it.
        && !IsQueryableSource;

    internal void StartRowDrag(TItem row)
    {
        if (!RowReorderEnabled || Disabled) return;
        _dragRow = row;
    }

    /// <summary>Invoked from JavaScript when a touch/pen drag drops a row onto another row. Indices
    /// are the rows' data-ri attributes (absolute dataset positions).</summary>
    [JSInvokable]
    public async Task OnPointerRowDropAsync(int fromIndex, int toIndex)
    {
        if (!RowReorderEnabled || Disabled) return;
        if (!TryGetRowAtDataIndex(fromIndex, out var from) || !TryGetRowAtDataIndex(toIndex, out var to)) return;
        _dragRow = from;
        await DropRowAsync(to);
    }

    /// <summary>Invoked from JavaScript when a touch/pen drag drops a header cell onto another,
    /// identified by their data-col attributes (column ids).</summary>
    [JSInvokable]
    public async Task OnPointerColumnDropAsync(string fromId, string toId)
    {
        if (fromId is null || toId is null || !_columnsById.TryGetValue(fromId, out var from) || !_columnsById.TryGetValue(toId, out var to)) return;
        StartColumnDrag(from);
        DropColumn(to);
        await Task.CompletedTask;
    }

    /// <summary>Resolves a rendered row from its absolute dataset index (the row's data-ri value).</summary>
    private bool TryGetRowAtDataIndex(int index, out TItem item)
    {
        var offset = PagingActive ? (_currentPage - 1) * _effectivePageSize : 0;
        var i = index - offset;
        if (i >= 0 && i < _pageItems.Count)
        {
            item = _pageItems[i];
            return true;
        }
        item = default!;
        return false;
    }

    /// <summary>
    /// Moves a row one position toward the start (<paramref name="delta"/> = -1) or end (+1) of the
    /// current view, reusing the same reorder pipeline as drag-and-drop. Backs the keyboard-accessible
    /// reorder handle so row reordering is not pointer-only.
    /// </summary>
    internal async Task MoveRowAsync(TItem row, int delta)
    {
        if (!RowReorderEnabled || Disabled) return;

        // Confine neighbor selection to the current page slice so keyboard reordering never jumps across
        // pages. With no sort/filter/group active (RowReorderEnabled requires that), _pageItems is either
        // the visible page (when paging) or the full view, so it is always the correct lookup set.
        var view = _pageItems;
        int from = -1;
        for (int i = 0; i < view.Count; i++)
        {
            if (KeyEquals(view[i], row)) { from = i; break; }
        }
        if (from < 0) return;

        var to = from + delta;
        if (to < 0 || to >= view.Count) return;

        _dragRow = row;
        await DropRowAsync(view[to]);
    }

    internal async Task DropRowAsync(TItem target)
    {
        if (!RowReorderEnabled || Disabled) { _dragRow = default; return; }
        if (_dragRow is null || KeyEquals(_dragRow, target)) { _dragRow = default; return; }

        var dragged = _dragRow;
        _dragRow = default;

        // Determine indices within the bound source.
        if (Items is IList<TItem> list)
        {
            var from = IndexOfByKey(list, dragged);
            var to = IndexOfByKey(list, target);
            if (from < 0 || to < 0) return;

            if (!list.IsReadOnly)
            {
                list.RemoveAt(from);
                list.Insert(to, dragged);
            }

            if (OnRowReorder.HasDelegate)
                await OnRowReorder.InvokeAsync(new BitDataGridRowReorderEventArgs<TItem>
                {
                    DraggedItem = dragged,
                    TargetItem = target,
                    FromIndex = from,
                    ToIndex = to
                });

            await RefreshAsync();
        }
        else if (OnRowReorder.HasDelegate)
        {
            await OnRowReorder.InvokeAsync(new BitDataGridRowReorderEventArgs<TItem>
            {
                DraggedItem = dragged,
                TargetItem = target,
                FromIndex = null,
                ToIndex = null
            });
        }
    }

    // -------------------------------------------------------- Cell events
    internal async Task HandleCellClickAsync(BitDataGridColumn<TItem> column, TItem item, MouseEventArgs e)
    {
        if (Disabled) return;

        if (OnCellClick.HasDelegate)
            await OnCellClick.InvokeAsync(MakeCellArgs(column, item, e));
    }

    internal async Task HandleCellDoubleClickAsync(BitDataGridColumn<TItem> column, TItem item, MouseEventArgs e)
    {
        if (Disabled) return;

        if (OnCellDoubleClick.HasDelegate)
            await OnCellDoubleClick.InvokeAsync(MakeCellArgs(column, item, e));

        // Cell mode opens a cell the spreadsheet way; Row mode leaves the double-click to OnRowDoubleClick.
        if (IsCellEditMode && !IsEditingCell(item, column)) await BeginEditAtAsync(item, column);
    }

    internal async Task HandleCellContextMenuAsync(BitDataGridColumn<TItem> column, TItem item, MouseEventArgs e)
    {
        if (Disabled) return;

        if (OnCellContextMenu.HasDelegate)
            await OnCellContextMenu.InvokeAsync(MakeCellArgs(column, item, e));
    }

    internal bool HasCellEvents => OnCellClick.HasDelegate || OnCellDoubleClick.HasDelegate || OnCellContextMenu.HasDelegate;

    private BitDataGridCellEventArgs<TItem> MakeCellArgs(BitDataGridColumn<TItem> column, TItem item, MouseEventArgs e)
        => new() { Item = item, Column = column, Value = column.GetValue(item), Mouse = e };

    // ------------------------------------------------- Keyboard cell navigation
    /// <summary>The flat, ordered list of rows the keyboard navigation moves across: the rows on screen, in the order
    /// they are shown - group order, without the rows of a collapsed group, while grouped.</summary>
    internal IReadOnlyList<TItem> NavigableRows => CurrentGroupedLayout()?.NavigableRows ?? (IReadOnlyList<TItem>)_pageItems;

    internal bool IsCellFocused(TItem item, int colIndex)
        => _focusedRow is not null && KeyEquals(_focusedRow, item) && _focusedCol == colIndex;

    // Memoizes "is the focused row still in the current view?" for CellTabIndex. That check can be an
    // O(rows) scan, and CellTabIndex runs for every rendered cell, so recomputing it per cell would be
    // O(rows² × cols) per render. The cache is keyed on the view instance and a focus version that is
    // bumped whenever _focusedRow changes, so any focus move or view swap recomputes exactly once.
    private int _focusVersion;
    private (IReadOnlyList<TItem>? Rows, int Version, bool Visible) _focusedRowVisibleCache;

    private bool FocusedRowVisible(IReadOnlyList<TItem> rows)
    {
        if (_focusedRow is null) return false;
        if (!ReferenceEquals(_focusedRowVisibleCache.Rows, rows) || _focusedRowVisibleCache.Version != _focusVersion)
        {
            _focusedRowVisibleCache = (rows, _focusVersion, IndexOfRow(rows, _focusedRow) >= 0);
        }
        return _focusedRowVisibleCache.Visible;
    }

    /// <summary>Roving tabindex: only one cell is in the tab order at a time.</summary>
    internal int CellTabIndex(TItem item, int colIndex)
    {
        var rows = NavigableRows;

        // If a focused row is set and still present in the current view - and its column is still
        // rendered - keep its cell tabbable.
        if (_focusedRow is not null && FocusedRowVisible(rows) && FocusedColumnRendered())
            return IsCellFocused(item, colIndex) ? 0 : -1;

        // Otherwise the focused cell is gone: the row was paged/filtered/sorted away, or its column was
        // hidden through the column chooser (or scrolled out of a virtualized column window). Without
        // this fallback no cell would carry tabindex 0 and the grid would drop out of the tab order
        // entirely, so land the roving tab stop back on the first cell.
        return rows.Count > 0 && KeyEquals(rows[0], item) && colIndex == 0 ? 0 : -1;
    }

    /// <summary>Whether the focused column index still maps to a cell that is actually rendered: it
    /// must be within the visible columns and, while column virtualization is active, inside the
    /// rendered slot window.</summary>
    private bool FocusedColumnRendered()
    {
        if (_focusedCol < 0 || _focusedCol >= VisibleColumns.Count) return false;
        if (!ColumnVirtualizationActive) return true;

        foreach (var slot in ColumnSlots)
        {
            if (slot.Column is not null && slot.ColIndex == _focusedCol) return true;
        }
        return false;
    }

    /// <summary>Records the focused cell when the user clicks/tabs into it (no re-focus needed).</summary>
    internal void SetFocusedCell(TItem item, int colIndex)
    {
        if (IsCellFocused(item, colIndex)) return;
        // While keyboard moves are still on their way to the DOM, the focus reaching a cell one of them went to and the
        // next one has already moved past is that move arriving late, not the user going elsewhere: it must not take
        // the focus back. Anywhere else, the user moved the focus, and the keys come from there again.
        if (_focusMoving && _focusMoveTargets.Contains((GetKey(item), colIndex))) return;
        _focusMoving = false;
        _focusMoveTargets.Clear();
        _focusedRow = item;
        _focusedCol = colIndex;
        _focusVersion++;
        StateHasChanged();
    }

    internal bool ShouldFocusCell(TItem item, int colIndex) => _focusPending && IsCellFocused(item, colIndex);
    internal void ClearFocusPending() => _focusPending = false;

    // Whether a move of the focus the keyboard asked for has not reached the DOM yet: the browser delivers the keys
    // pressed in the meantime (a held arrow, a quick typist, a slow connection) to the cell the focus is leaving, so
    // they are applied from the cell the move goes to instead (see HandleCellKeyDownAsync).
    private bool _focusMoving;

    // The cells the keyboard moves still on their way to the DOM went to.
    private readonly HashSet<(object Key, int Col)> _focusMoveTargets = new();

    internal int FocusVersion => _focusVersion;

    /// <summary>Called by the cell a keyboard move went to once its DOM focus call has returned: from then on the keys
    /// the browser delivers come from that cell itself. A move made since is still on its way.</summary>
    internal void SettleFocusMove(int version)
    {
        if (version != _focusVersion) return;
        _focusMoving = false;
        _focusMoveTargets.Clear();
    }

    // Records a keyboard move of the focus to the cell now held as the focused one.
    private void StartFocusMove()
    {
        _focusVersion++;
        RequestFocus();
        _focusMoving = true;
        _focusMoveTargets.Add((GetKey(_focusedRow!), _focusedCol));
    }

    // The cell a key applies to: the one it was pressed on, unless a keyboard move has not reached the DOM yet.
    private bool TryGetMovingFocus(out TItem item, out int colIndex)
    {
        item = _focusedRow!;
        colIndex = _focusedCol;
        return _focusMoving && _focusedRow is not null;
    }

    /// <summary>Requests that the currently focused cell regain DOM focus on the next render
    /// (e.g. after leaving inline edit mode via the keyboard).</summary>
    internal void RefocusFocusedCell()
    {
        if (_focusedRow is null) return;
        RequestFocus();
        StateHasChanged();
    }

    internal async Task HandleCellKeyDownAsync(TItem item, int colIndex, KeyboardEventArgs e)
    {
        if (TryGetMovingFocus(out var movedItem, out var movedCol))
        {
            item = movedItem;
            colIndex = movedCol;
        }

        var rows = NavigableRows;
        if (rows.Count == 0) return;
        var colCount = VisibleColumns.Count;
        if (colCount == 0) return;

        var rowIdx = IndexOfRow(rows, item);
        if (rowIdx < 0) rowIdx = 0;

        // Ctrl/⌘+C copies before any navigation is computed: it moves nothing, so it returns straight
        // away rather than falling through to the clamp/focus logic below. Ctrl/⌘+A selects every row
        // of the view, the other clipboard-era shortcut users expect from a grid.
        if (e.CtrlKey || e.MetaKey)
        {
            if (ClipboardCopy && (e.Key == "c" || e.Key == "C"))
            {
                await CopyToClipboardAsync(item);
                return;
            }
            if ((e.Key == "a" || e.Key == "A") && SelectionMode == BitSelectionMode.Multiple && Disabled is false)
            {
                await SelectAllAsync();
                return;
            }
        }

        // Space toggles the focused row's selection, the keyboard equivalent of its checkbox - with
        // Shift, the equivalent of Shift+clicking it: the range extends from the anchor. The modifier
        // is read off this event rather than from a captured mousedown, so a pointer gesture the user
        // began elsewhere has no say in what the keyboard does.
        if (e.Key == " " && SelectionEnabled)
        {
            if (Disabled is false) await ToggleRowSelectionAsync(item, range: e.ShiftKey);
            return;
        }

        // Typing into a cell edits it, replacing its value, as a spreadsheet does (Enter and F2 keep the value).
        if (colIndex >= 0 && colIndex < colCount && VisibleColumns[colIndex] is { } typedColumn
            && OpensEditorByTyping(typedColumn) && IsTypingKey(e, typedColumn.EffectiveDataType))
        {
            await BeginEditAtAsync(item, typedColumn, typed: true);
            return;
        }

        // A disabled grid can still be read cell by cell - and copied - but nothing it shows can be changed from it.
        if (Disabled && e.Key is "Enter" or "F2" or "Delete") return;

        // Only the horizontal arrows depend on the direction, so only they pay for reading it.
        var versionBeforeRead = _focusVersion;
        var rtl = await IsRtlArrowAsync(JS, e.Key);

        // A key pressed after this one can be handled while the direction is read; when it moved the focus, this one
        // goes on from there.
        if (_focusVersion != versionBeforeRead && TryGetMovingFocus(out movedItem, out movedCol))
        {
            item = movedItem;
            colIndex = movedCol;
            rows = NavigableRows;
            rowIdx = Math.Max(0, IndexOfRow(rows, item));
        }

        int row = rowIdx, col = colIndex;

        // A treegrid opens and closes its nodes from the cell that holds their toggle, as the APG treegrid does: the
        // forward arrow expands a collapsed node, the backward one collapses an expanded node or else moves up to the
        // parent row. Past that the arrows move between cells as anywhere else, so the toggle needs no tab stop.
        if (IsTreeMode && Disabled is false && colIndex == 0 && e.Key is "ArrowLeft" or "ArrowRight" && !e.CtrlKey && !e.AltKey && !e.MetaKey)
        {
            var forward = (e.Key == "ArrowRight") != rtl;
            if (TreeHasChildren(item) && IsTreeRowExpanded(item) != forward && !IsTreeNodeLoading(item))
            {
                await ToggleTreeNodeAsync(item);
                RefocusFocusedCell();
                return;
            }
            if (!forward)
            {
                var level = TreeLevel(item);
                for (var parent = rowIdx - 1; level > 0 && parent >= 0; parent--)
                {
                    if (TreeLevel(rows[parent]) != level - 1) continue;
                    _focusedRow = rows[parent];
                    _focusedCol = 0;
                    StartFocusMove();
                    StateHasChanged();
                    break;
                }
                return;
            }
        }

        var handled = true;
        // Horizontal travel direction in column-index space (used to skip over spanned-away columns).
        int colDir = 0;

        switch (e.Key)
        {
            case "ArrowRight": col += rtl ? -1 : 1; colDir = rtl ? -1 : 1; break;
            case "ArrowLeft": col += rtl ? 1 : -1; colDir = rtl ? 1 : -1; break;
            case "ArrowDown": row += 1; break;
            case "ArrowUp": row -= 1; break;
            case "Home": if (e.CtrlKey) { row = 0; col = 0; } else col = 0; break;
            case "End": if (e.CtrlKey) { row = rows.Count - 1; col = colCount - 1; } else col = colCount - 1; colDir = -1; break;
            case "PageDown": row += 10; break;
            case "PageUp": row -= 10; break;
            case "Enter":
            case "F2":
                var ec = VisibleColumns[Math.Clamp(col, 0, colCount - 1)];
                if (ColumnEditable(ec)) await BeginEditAtAsync(item, ec);
                // When the cell has no editor to open, Enter toggles the row's detail content wherever the
                // user can toggle it at all (the toggle column, or a row click): the cells are the grid's one
                // tab stop, so the toggle button is not one, and a grid whose toggle column is hidden would
                // otherwise be unreachable without a pointer. Details driven from code alone stay that way.
                // Gated on no edit being active for the same reason as HandleRowClickAsync: another row's
                // cells still route here while an edit is open, and expanding a detail would shift the
                // editors mid-edit.
                else if (e.Key == "Enter" && (HasDetailColumn || (HasDetailTemplate && ExpandDetailOnRowClick)) && _editItem is null)
                    await ToggleDetailAsync(item);
                return;
            // Only the plain key, the one the cells claim: an Escape with a modifier is the surrounding surface's.
            case "Escape" when e.IsPlainEscape():
                if (CancelsEditOnEscape) await CancelEditAsync();
                return;
            case "Delete":
                // Keyboard parity with the command column's Delete button, gated the same way
                // (Editable). An editing row's cells never route here (see _BitDataGridCell), so
                // Delete inside an editor keeps deleting text instead of the row.
                if (!Editable) { handled = false; break; }
                await DeleteRowAsync(item);
                // The focused row is gone; land on the row that took its place (or the new last
                // row) so the roving tab stop stays inside the grid.
                rows = NavigableRows;
                if (rows.Count == 0) { _focusedRow = default; return; }
                row = Math.Min(rowIdx, rows.Count - 1);
                break;
            default: handled = false; break;
        }
        if (!handled) return;

        row = Math.Clamp(row, 0, rows.Count - 1);
        col = Math.Clamp(col, 0, colCount - 1);
        // The target row may span columns; snap focus to the actually-rendered cell so it always
        // lands on a real _BitDataGridCell with tabindex=0 instead of a spanned-away column index.
        col = SnapToRenderedColumn(rows[row], col, colDir);
        // While column virtualization is active only the ColumnSlots window exists in the DOM, so the
        // target must additionally snap to a rendered slot or focus would land on a spacer-collapsed
        // column with no cell (and no tabindex) to receive it.
        col = SnapToVirtualizedColumn(col, colDir);
        _focusedRow = rows[row];
        _focusedCol = col;
        StartFocusMove();
        StateHasChanged();
    }

    private int IndexOfRow(IReadOnlyList<TItem> rows, TItem item)
    {
        // An arrow key asks for the row it leaves, so the row map answers where it can: it holds each row's position in
        // the view, which starts before the page's. What it says is checked, as it need not be about these rows.
        if (RowDataIndex(item) is { } index)
        {
            if (Pageable) index -= (_currentPage - 1) * _effectivePageSize;
            if (index >= 0 && index < rows.Count && rows[index] is not null && KeyEquals(rows[index], item)) return index;
        }

        for (int i = 0; i < rows.Count; i++)
            if (rows[i] is not null && KeyEquals(rows[i], item)) return i;
        return -1;
    }

    // ----------------------------------------------------- Column spanning
    /// <summary>Resolves the effective column span for a data cell (clamped to remaining columns).</summary>
    internal int ResolveColSpan(BitDataGridColumn<TItem> column, TItem item)
    {
        if (column.ColSpan is null) return 1;
        var span = column.ColSpan(item) ?? 1;
        if (span < 1) span = 1;
        var cols = VisibleColumns;
        var idx = -1;
        for (int i = 0; i < cols.Count; i++)
        {
            if (cols[i] == column) { idx = i; break; }
        }
        if (idx < 0) return 1;
        return Math.Min(span, cols.Count - idx);
    }

    /// <summary>
    /// Maps a desired visible-column index to the index of the cell actually rendered in the given
    /// row, accounting for column spanning (columns covered by a preceding span are not rendered).
    /// When travelling horizontally (<paramref name="dir"/> ≠ 0) the focus advances past the span in
    /// the travel direction so keyboard navigation never stalls inside a spanned-over column.
    /// </summary>
    private int SnapToRenderedColumn(TItem item, int target, int dir)
    {
        var cols = VisibleColumns;
        var count = cols.Count;
        if (count == 0) return 0;
        target = Math.Clamp(target, 0, count - 1);

        // For every column position compute the index of the rendered (span-start) cell that covers it
        // and the last column the span covers.
        var starts = new int[count];
        var ends = new int[count];
        int i = 0;
        while (i < count)
        {
            var span = Math.Max(1, ResolveColSpan(cols[i], item));
            var end = Math.Min(count - 1, i + span - 1);
            for (int j = i; j <= end; j++) { starts[j] = i; ends[j] = end; }
            i = end + 1;
        }

        var start = starts[target];
        // Moving right but the target fell inside a span that starts earlier: jump to the next span start.
        if (dir > 0 && start < target)
        {
            var next = ends[target] + 1;
            return next <= count - 1 ? starts[next] : start;
        }
        // Moving left (or stationary): the span start is the rendered cell to focus.
        return start;
    }

    /// <summary>
    /// Maps a desired visible-column index to a column actually present in <see cref="ColumnSlots"/>
    /// while column virtualization is active (a scrolled-out column has no rendered cell to focus).
    /// Advances past the skipped run in the travel direction; with no direction (vertical moves,
    /// Home) the nearest rendered column at or after the target wins. Spans never coexist with
    /// column virtualization, so this composes safely with <see cref="SnapToRenderedColumn"/>.
    /// </summary>
    private int SnapToVirtualizedColumn(int target, int dir)
    {
        if (!ColumnVirtualizationActive) return target;

        int before = -1, after = -1;
        foreach (var slot in ColumnSlots)
        {
            if (slot.Column is null) continue;
            if (slot.ColIndex == target) return target;
            if (slot.ColIndex < target) { if (slot.ColIndex > before) before = slot.ColIndex; }
            else if (after < 0 || slot.ColIndex < after) after = slot.ColIndex;
        }

        var preferred = dir < 0 ? before : after;
        var fallback = dir < 0 ? after : before;
        return preferred >= 0 ? preferred : fallback >= 0 ? fallback : target;
    }

    // ------------------------------------------------- Column header groups
    internal bool HasColumnGroups => _hasColumnGroups ??= VisibleColumns.Any(c => !string.IsNullOrEmpty(c.Group));

    /// <summary>Builds the contiguous spans of the grouped header row (group name + column count).</summary>
    internal IReadOnlyList<(string? Name, int Span)> ColumnGroupSpans()
    {
        var spans = new List<(string?, int)>();
        string? current = null;
        int count = 0;
        bool started = false;
        foreach (var col in VisibleColumns)
        {
            var name = string.IsNullOrEmpty(col.Group) ? null : col.Group;
            if (started && name == current)
            {
                count++;
            }
            else
            {
                if (started) spans.Add((current, count));
                current = name;
                count = 1;
                started = true;
            }
        }
        if (started) spans.Add((current, count));
        return spans;
    }

    // ------------------------------------------------------------- Paging
    /// <summary>Navigates to the given 1-based page (clamped to the valid range).</summary>
    public async Task GoToPageAsync(int page)
    {
        _currentPage = Math.Clamp(page, 1, TotalPages);
        Announce(string.Format(Strings.AnnouncementPage, _currentPage, TotalPages));
        await NotifyPageChangeAsync();
        await RefreshAsync(viewRowsKept: true);
    }

    /// <summary>A button of the pager. The first and the last page disable the buttons that lead there, which drops the
    /// focus of the one just pressed, so it goes to the button beside them that leads back, in the same pager.</summary>
    private Task GoToPageFromPagerAsync(int page, bool top)
    {
        var back = page < CurrentPage;
        var navigation = GoToPageAsync(page);

        // Before the navigation is awaited: the button is disabled by the first render, ahead of the rows a server reads.
        if (back ? PreviousPagesDisabled : NextPagesDisabled)
        {
            var pager = top ? ":scope > .bit-dtg-pager:has(~ .bit-dtg-viewport)" : ":scope > .bit-dtg-viewport ~ .bit-dtg-pager";
            _pagerFocusAfterRender = [$"{pager} .bit-dtg-pager-btn:nth-of-type({(back ? 3 : 2)})"];
        }

        return navigation;
    }

    /// <summary>Changes the page size and resets to the first page. Overrides the <see cref="PageSize"/>
    /// parameter until the parent changes that parameter again.</summary>
    public async Task SetPageSizeAsync(int size)
    {
        _pageSizeOverride = Math.Max(1, size);
        _effectivePageSize = Pageable ? _pageSizeOverride.Value : int.MaxValue;
        _currentPage = 1;
        await NotifyPageChangeAsync();
        await RefreshAsync(viewRowsKept: true);
        // A new page size starts over at page 1 of a different number of pages, which the dropdown alone does not say.
        Announce(string.Format(Strings.AnnouncementPage, _currentPage, TotalPages));
        StateHasChanged();
    }

    // --------------------------------------------------------------- View
    /// <summary>
    /// The rows of the current view across every page, in the order the grid shows them: what the quick search and
    /// the filters leave, sorted - in group order while grouped (collapsed groups included), and a tree's matching
    /// rows with their collapsed branches. Queryable mode runs the query without the page window. Server and
    /// infinite-scrolling modes hold only the rows loaded so far; use <see cref="GetViewItemsAsync"/> there.
    /// </summary>
    public IReadOnlyList<TItem> GetViewItems() => GetSyncExportRows().ToList();

    /// <summary>
    /// The rows of the current view across every page, like <see cref="GetViewItems"/>, in every data mode: server
    /// and infinite-scrolling modes read them through <see cref="OnRead"/>/<see cref="OnLoadMore"/> with no paging
    /// (<c>Take = null</c>) and the active search, filters and sorts.
    /// </summary>
    /// <param name="cancellationToken">
    /// Goes to the provider with the read, which the grid also cancels when it is disposed. A caller following the
    /// view cancels the read it no longer needs when it starts the next one, so an older view cannot land last.
    /// </param>
    public async Task<IReadOnlyList<TItem>> GetViewItemsAsync(CancellationToken cancellationToken = default)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _disposalCts.Token);
        return (await GetExportRowsAsync(cancellationToken: cts.Token)).ToList();
    }

    /// <summary>
    /// Brings a row of the view into sight, for a row picked outside the grid (on a map or a chart of the same rows):
    /// goes to the page that holds it, opens the collapsed groups or tree branches it is in, and scrolls it into the
    /// viewport - also when the grid is virtualized and the row is not rendered yet. Returns <c>false</c>, changing
    /// nothing, when the row is not in the view: left out by the search or the filters, under a branch of a lazy tree
    /// not loaded yet, or - in server and infinite-scrolling modes, where the grid cannot tell where an unloaded row
    /// is - not among the rows loaded.
    /// </summary>
    public async Task<bool> RevealItemAsync(TItem item)
    {
        if (item is null) return false;

        if (IsTreeMode)
        {
            if (FindTreeAncestors(item) is not { } ancestors) return false;

            var expanded = false;
            foreach (var ancestor in ancestors)
            {
                if (IsTreeRowExpanded(ancestor)) continue;
                // A pruned tree renders from the per-criteria collapse set, an unpruned one from the expand state.
                if (TreeFilteringActive) _treeFilterCollapsed.Remove(GetKey(ancestor));
                else _expandedTree.Add(GetKey(ancestor));
                expanded = true;
            }
            if (expanded) await RefreshAsync(viewRowsKept: true);
        }
        else if (_viewGroups is not null)
        {
            if (FindGroupPath(_viewGroups, item) is not { } groups) return false;

            var opened = false;
            foreach (var group in groups)
            {
                if (!IsGroupCollapsed(group)) continue;
                if (!_groupStateOverrides.Add(group.Path)) _groupStateOverrides.Remove(group.Path);
                opened = true;
            }
            if (opened)
            {
                _groupExpansionVersion++;
                MarkStateChanged();
            }
        }
        else if (PagingActive && !IsServerMode)
        {
            // The view across every page: the rows OnViewChange was last raised with while no refresh has changed them
            // since - which spares a queryable source a query of the whole view - or else the local view, or the
            // queryable source's whole result.
            var rows = !_viewMayHaveChanged && _lastViewItems is { } viewItems ? viewItems : GetSyncExportRows();
            var index = IndexOfRow(rows, item);
            if (index < 0) return false;

            var page = index / _effectivePageSize + 1;
            if (page != _currentPage) await GoToPageAsync(page);
        }
        else if (RowDataIndex(item) is null)
        {
            // Every row of the view is in the row index map here, and in server and infinite-scrolling modes every
            // row loaded: one it does not know is not in the view, or not where the grid can tell.
            return false;
        }

        _revealItem = item;
        _revealPending = true;
        StateHasChanged();
        return true;
    }

    // The nodes the first place of a row in the tree's view sits under, outermost first, or null when the row is not in
    // the view. A lazy tree is walked only as far as its children are loaded.
    private List<TItem>? FindTreeAncestors(TItem item)
    {
        List<TItem>? found = null;
        WalkTree(Items ?? Enumerable.Empty<TItem>(), (node, ancestors, _) =>
        {
            if (!KeyEquals(node, item)) return BitDataGridTreeStep.Into;
            found = ancestors.ToList();
            return BitDataGridTreeStep.Stop;
        });
        return found;
    }

    // The groups a row of the grouped view sits in, outermost first, or null when it is in none.
    private List<BitDataGridGroup<TItem>>? FindGroupPath(IReadOnlyList<BitDataGridGroup<TItem>> groups, TItem item)
    {
        foreach (var group in groups)
        {
            if (group.HasSubGroups)
            {
                if (FindGroupPath(group.SubGroups, item) is { } path)
                {
                    path.Insert(0, group);
                    return path;
                }
            }
            else if (group.Items.Any(row => row is not null && KeyEquals(row, item)))
            {
                return [group];
            }
        }
        return null;
    }

    // ------------------------------------------------------ Public state API
    // These return snapshot lists (not the live backing collections) so a caller holding the result
    // can't observe or induce mid-lifecycle mutations of the grid's internal descriptor state.

    /// <summary>The active sort descriptors, in priority order (a snapshot).</summary>
    public IReadOnlyList<BitDataGridSortDescriptor> ActiveSorts => _sorts.ToList();

    /// <summary>The active filter descriptors (a snapshot).</summary>
    public IReadOnlyList<BitDataGridFilterDescriptor> ActiveFilters => _filters.ToList();

    /// <summary>The active group descriptors, in nesting order (a snapshot).</summary>
    public IReadOnlyList<BitDataGridGroupDescriptor> ActiveGroups => _groups.ToList();

    /// <summary>
    /// Programmatically sorts by the given column. <paramref name="direction"/> of
    /// <see cref="BitDataGridSortDirection.None"/> removes the column's sort. When
    /// <paramref name="additive"/> is false (default) all other sorts are cleared first. A column the grid's
    /// source cannot order (see <see cref="BitDataGridColumn{TItem}.Sortable"/>) is left as it is.
    /// </summary>
    public async Task SortByAsync(string columnId, BitDataGridSortDirection direction, bool additive = false)
    {
        if (columnId is null || !_columnsById.TryGetValue(columnId, out var column)) return;
        if (direction != BitDataGridSortDirection.None && !HasSortKey(column)) return;
        if (!additive) _sorts.Clear();
        else _sorts.RemoveAll(s => s.ColumnId == columnId);

        if (direction != BitDataGridSortDirection.None)
            _sorts.Add(new BitDataGridSortDescriptor { ColumnId = columnId, Direction = direction, Priority = _sorts.Count + 1 });

        Reprioritize();
        await NotifySortChangeAsync();
        await RefreshAsync();
    }

    /// <summary>Removes all active sorts.</summary>
    public async Task ClearSortsAsync()
    {
        if (_sorts.Count == 0) return;
        _sorts.Clear();
        Announce(Strings.AnnouncementSortsCleared);
        await NotifySortChangeAsync();
        await RefreshAsync();
    }

    /// <summary>Programmatically applies a filter to the given column, replacing any existing filter on it.</summary>
    public Task ApplyFilterAsync(string columnId, BitDataGridFilterOperator op, object? value)
        => columnId is not null && _columnsById.TryGetValue(columnId, out var column)
            ? SetFilterAsync(column, op, value)
            : Task.CompletedTask;

    /// <summary>
    /// Applies a half-open range filter (<c>&gt;= from</c> AND <c>&lt; toExclusive</c>) to a column,
    /// replacing any filter it already has. A single <see cref="ApplyFilterAsync"/> call can only
    /// express one comparison, so this is what a "between" criterion - a day, a month, a price band -
    /// goes through. Both bounds must be given; passing <c>null</c> for either clears the column's
    /// filter instead. The pair is emitted as two ordinary comparison descriptors, so remote
    /// <see cref="OnRead"/> consumers and <see cref="IQueryable{T}"/> providers apply it with no
    /// special handling.
    /// </summary>
    public Task ApplyRangeFilterAsync(string columnId, object? from, object? toExclusive)
    {
        if (columnId is null || !_columnsById.TryGetValue(columnId, out var column)) return Task.CompletedTask;
        // The column's filter box shows the range's lower bound rather than whatever was typed into it.
        CancelFilterDebounce(columnId);
        _filterRaw.Remove(columnId);
        return SetRangeFilterAsync(column, from, toExclusive);
    }

    /// <summary>Removes the filter(s) applied to the given column.</summary>
    public async Task ClearFilterAsync(string columnId)
    {
        // Checked before anything is touched: a null id would otherwise cancel every column's pending filter.
        if (columnId is null) return;
        CancelFilterDebounce(columnId);
        _filterRaw.Remove(columnId);
        _filterOps.Remove(columnId);
        if (_filters.RemoveAll(f => f.ColumnId == columnId) == 0) return;
        _currentPage = 1;
        await NotifyFilterChangeAsync();
        await RefreshAndAnnounceResultsAsync(string.Format(Strings.AnnouncementFilterCleared,
            _columnsById.TryGetValue(columnId, out var column) ? column.DisplayTitle : columnId));
    }

    /// <summary>Adds the given column as the next (nested) grouping level. No-op when already grouped
    /// or when the grid's data mode doesn't support grouping (server/infinite/tree/queryable).</summary>
    public async Task GroupByAsync(string columnId)
    {
        if (!GroupingAllowed) return;
        if (columnId is null || !_columnsById.ContainsKey(columnId)) return;
        if (_groups.Any(g => g.ColumnId == columnId)) return;
        _groups.Add(new BitDataGridGroupDescriptor { ColumnId = columnId });
        ResetGroupExpansionState();
        await NotifyGroupChangeAsync();
        await RefreshAsync();
    }

    /// <summary>Removes the given column's grouping level.</summary>
    public async Task UngroupAsync(string columnId)
    {
        if (columnId is null || _groups.RemoveAll(g => g.ColumnId == columnId) == 0) return;
        ResetGroupExpansionState();
        await NotifyGroupChangeAsync();
        await RefreshAsync();
    }

    /// <summary>
    /// Captures the grid's user-adjustable state (page, page size, sorts, filters, filter tree, groups and column
    /// layout) as a serializable snapshot. Restore it later with <see cref="ApplyStateAsync"/>.
    /// </summary>
    public BitDataGridState GetState()
    {
        var state = new BitDataGridState
        {
            CurrentPage = _currentPage,
            PageSize = _pageSizeOverride,
            Search = _search,
            Sorts = _sorts.Select(s => new BitDataGridSortDescriptor { ColumnId = s.ColumnId, Direction = s.Direction, Priority = s.Priority }).ToList(),
            Filters = _filters.Select(f => new BitDataGridFilterDescriptor { ColumnId = f.ColumnId, Operator = f.Operator, Value = f.Value }).ToList(),
            AdvancedFilter = AdvancedFilterForRequest(),
            Groups = _groups.Select(g => new BitDataGridGroupDescriptor { ColumnId = g.ColumnId, Direction = g.Direction }).ToList(),
            GroupsCollapsed = _groupsCollapsedByDefault,
            // The overrides are group paths, which are strings by construction.
            GroupExpansionOverrides = _groupStateOverrides.Select(p => p.ToString()!).ToList(),
        };
        for (int i = 0; i < _columns.Count; i++)
        {
            var c = _columns[i];
            state.Columns.Add(new BitDataGridColumnState { ColumnId = c.Id, Visible = c.Visible, Width = c.ResizedWidth, Order = i });
        }
        return state;
    }

    /// <summary>
    /// Restores a state snapshot captured by <see cref="GetState"/>. Descriptors and column entries
    /// referencing ids that no longer exist are ignored, as are sorts of columns the grid's source cannot
    /// order; columns missing from the snapshot keep their relative order after the restored ones.
    /// <para>
    /// Restoring is deliberately silent: <see cref="OnSortChange"/>, <see cref="OnFilterChange"/>, <c>AdvancedFilterChanged</c>,
    /// <see cref="OnGroupChange"/> and <see cref="OnPageChange"/> report changes the view undergoes,
    /// and echoing a restore back through them would feed a persistence handler the state it just
    /// supplied.
    /// </para>
    /// </summary>
    public async Task ApplyStateAsync(BitDataGridState state)
    {
        // A null snapshot has nothing to restore: a no-op, as a public method of a component is on input it cannot use.
        if (state is null) return;

        // A snapshot deserialized from JSON can carry a null list or a null entry: a null list restores nothing,
        // and a null entry is skipped, like one naming a column that is not there.
        var columnStates = state.Columns?.Where(c => c is not null).ToList() ?? [];
        var sorts = state.Sorts?.Where(s => s is not null) ?? [];
        var filters = state.Filters?.Where(f => f is not null) ?? [];
        var groups = state.Groups?.Where(g => g is not null) ?? [];
        var groupExpansionOverrides = state.GroupExpansionOverrides ?? [];

        if (columnStates.Count > 0)
        {
            foreach (var cs in columnStates)
            {
                if (string.IsNullOrEmpty(cs.ColumnId) || !_columnsById.TryGetValue(cs.ColumnId, out var col)) continue;
                col.Visible = cs.Visible;
                col.ResizedWidth = cs.Width;
            }

            var order = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var cs in columnStates.OrderBy(c => c.Order))
            {
                if (!string.IsNullOrEmpty(cs.ColumnId)) order.TryAdd(cs.ColumnId, order.Count);
            }
            // Stable sort: restored columns take their snapshot order, unknown ones keep their
            // current relative order at the end.
            var reordered = _columns.OrderBy(c => order.TryGetValue(c.Id, out var i) ? i : int.MaxValue).ToList();
            _columns.Clear();
            _columns.AddRange(reordered);
            InvalidateVisibleColumns();
        }

        _sorts.Clear();
        foreach (var s in sorts.OrderBy(s => s.Priority))
        {
            if (s.ColumnId is not null && _columnsById.TryGetValue(s.ColumnId, out var sortColumn) && HasSortKey(sortColumn)
                && s.Direction != BitDataGridSortDirection.None)
                _sorts.Add(new BitDataGridSortDescriptor { ColumnId = s.ColumnId, Direction = s.Direction, Priority = _sorts.Count + 1 });
        }

        CancelFilterDebounce();
        _filters.Clear();
        _filterOps.Clear();
        _filterRaw.Clear();
        foreach (var f in filters)
        {
            if (f.ColumnId is null || !_columnsById.TryGetValue(f.ColumnId, out var filterColumn)) continue;
            // Unspecified is the omitted/invalid operator; such a descriptor carries no criteria, so
            // don't restore it (matching SetFilterAsync, which never creates one).
            if (f.Operator == BitDataGridFilterOperator.Unspecified) continue;
            // A snapshot round-tripped through JSON carries JsonElement values that never equal the
            // CLR values the filter pipeline compares against; re-coerce them to the column's type.
            var value = NormalizeFilterValue(f.Value, filterColumn);
            _filters.Add(new BitDataGridFilterDescriptor { ColumnId = f.ColumnId, Operator = f.Operator, Value = value });
        }
        // Re-sync the filter editors' UI state (operator dropdown + raw text) with the restored
        // descriptors so they show what is actually applied. A column holding several descriptors is
        // a date-Equals half-open range pair, whose dropdown default (Equals) is already correct, so
        // only single-descriptor columns adopt the restored operator.
        foreach (var byColumn in _filters.GroupBy(f => f.ColumnId))
        {
            var first = byColumn.First();
            if (byColumn.Count() == 1) _filterOps[first.ColumnId] = first.Operator;
            _filterRaw[first.ColumnId] = FormatFilterRaw(first.Value);
        }

        // Values read from JSON become the fields' own types, as those of the column filters do, so the filter builder shows
        // them and a request carries them as such.
        _advancedFilter = BitDataGridFilter.CloneTyped(state.AdvancedFilter, BuildFilterFields());

        _groups.Clear();
        // The expand/collapse state belongs to the restored grouping, so it is replaced wholesale -
        // including when the snapshot carries no grouping at all, which must not leave the previous
        // view's per-group exceptions behind.
        _groupsCollapsedByDefault = state.GroupsCollapsed;
        // Re-baseline against the *parameter*, not against what was restored: OnParametersSetAsync
        // re-establishes the parameter's default whenever it differs from the last one it saw, so
        // recording the restored value here would make the very next parameter set look like a change
        // and wipe the state that was just restored.
        _lastGroupsInitiallyCollapsed = GroupsInitiallyCollapsed;
        _groupStateOverrides.Clear();
        foreach (var path in groupExpansionOverrides)
        {
            if (!string.IsNullOrEmpty(path)) _groupStateOverrides.Add(path);
        }
        _groupExpansionVersion++;
        if (GroupingAllowed)
        {
            // Skipped entirely in modes that don't support grouping, so a snapshot captured in a
            // groupable configuration can't reintroduce groups after e.g. OnRead was wired up.
            foreach (var g in groups)
            {
                if (g.ColumnId is not null && _columnsById.ContainsKey(g.ColumnId))
                    _groups.Add(new BitDataGridGroupDescriptor { ColumnId = g.ColumnId, Direction = g.Direction });
            }
        }

        _search = string.IsNullOrWhiteSpace(state.Search) ? null : state.Search;
        // Keep the search box showing what is actually applied, rather than whatever was typed into it
        // before the restore.
        _searchBoxText = _search;

        _pageSizeOverride = state.PageSize is { } ps ? Math.Max(1, ps) : null;
        _effectivePageSize = Pageable ? Math.Max(1, _pageSizeOverride ?? PageSize) : int.MaxValue;
        _currentPage = Math.Max(1, state.CurrentPage);

        // RefreshAsync clamps the page against the restored view's TotalPages.
        await RefreshAsync();
    }

    // ------------------------------------------------------- Toolbar buttons
    // The built-in glyphs are full literals, never put together from a name: the Add one is the core font's, the others
    // the package's own subset (Styles/fabric.mdl2.bit.blazoui.extras.datagrid.scss), so they draw without Bit.BlazorUI.Icons.
    private void UpdateToolbarButtons()
    {
        (_addRowButton ??= NewToolbarButton(static s => s.AddRowText, "bit-dtg-btn bit-dtg-btn-primary", "bit-dtg-btn-ico bit-icon bit-icon--Add", AddNewRowAsync))
            .Update(AddRowIcon, AddRowIconName, ToolbarIconOnly);

        (_clearFiltersButton ??= NewToolbarButton(static s => s.ClearFiltersText, "bit-dtg-btn", "bit-dtg-btn-ico bit-icon-ex bit-icon-ex--ClearFilter", ClearFiltersFromToolbarAsync))
            .Update(ClearFiltersIcon, ClearFiltersIconName, ToolbarIconOnly);

        (_filterBuilderButton ??= NewToolbarButton(static s => s.FilterBuilderText, "bit-dtg-btn", "bit-dtg-btn-ico bit-icon-ex bit-icon-ex--Filter", OpenFilterBuilderAsync, count: () => AppliedConditionCount))
            .Update(FilterBuilderIcon, FilterBuilderIconName, ToolbarIconOnly);

        (_csvExportButton ??= NewToolbarButton(static s => s.ExportCsvText, "bit-dtg-btn", "bit-dtg-btn-ico bit-icon-ex bit-icon-ex--TextDocument", () => ExportCsvAsync()))
            .Update(CsvExportIcon, CsvExportIconName, ToolbarIconOnly);

        (_excelExportButton ??= NewToolbarButton(static s => s.ExportExcelText, "bit-dtg-btn", "bit-dtg-btn-ico bit-icon-ex bit-icon-ex--ExcelDocument", () => ExportExcelAsync()))
            .Update(ExcelExportIcon, ExcelExportIconName, ToolbarIconOnly);

        (_columnChooserButton ??= NewToolbarButton(static s => s.ColumnsText, "bit-dtg-btn", "bit-dtg-btn-ico bit-icon-ex bit-icon-ex--ColumnOptions", () => { ToggleColumnChooser(); return Task.CompletedTask; }, disclosure: true))
            .Update(ColumnChooserIcon, ColumnChooserIconName, ToolbarIconOnly);
    }

    private ToolbarButton NewToolbarButton(Func<BitDataGridStrings, string> text, string cssClass, string glyph, Func<Task> onClick, bool disclosure = false, Func<int>? count = null)
    {
        var button = new ToolbarButton(text, cssClass, glyph, onClick, disclosure, count);
        button.Anchor = builder => RenderToolbarButton(builder, button);
        return button;
    }

    /// <summary>A button of the toolbar: what it says and what a press of it does, fixed when it is built, and the classes
    /// and icon it renders with, resolved from the grid's parameters whenever they are set.</summary>
    private sealed class ToolbarButton(Func<BitDataGridStrings, string> text, string cssClass, string glyph, Func<Task> onClick, bool disclosure, Func<int>? count)
    {
        private readonly string _compactCssClass = $"{cssClass} bit-dtg-btn-compact";

        public Func<BitDataGridStrings, string> Text { get; } = text;

        public Func<Task> OnClick { get; } = onClick;

        /// <summary>The Columns button, which shows and hides the column chooser below the toolbar.</summary>
        public bool Disclosure { get; } = disclosure;

        /// <summary>The Filter builder button, which opens a dialog and shows how many conditions are applied.</summary>
        public bool Counts { get; } = count is not null;

        /// <summary>The number shown beside the text, or 0 for none.</summary>
        public int Count => count?.Invoke() ?? 0;

        /// <summary>What the button is called: its text, and its number when it shows one.</summary>
        public string Name(BitDataGridStrings strings, int number)
            => number > 0 ? string.Format(CultureInfo.CurrentCulture, strings.FilterBuilderCountFormat, Text(strings), number) : Text(strings);

        /// <summary>The button itself, as the anchor of its tooltip while the toolbar is icon-only.</summary>
        public RenderFragment? Anchor { get; set; }

        public ElementReference Element { get; set; }

        public string CssClass { get; private set; } = cssClass;

        /// <summary>The classes of its icon, or null for none: a text button shows only an icon it is given.</summary>
        public string? IconClass { get; private set; }

        /// <summary>The ligature of an icon set that names its glyphs with one (Material Icons), written inside it.</summary>
        public string? IconContent { get; private set; }

        public void Update(BitIconInfo? icon, string? iconName, bool iconOnly)
        {
            CssClass = iconOnly ? _compactCssClass : cssClass;

            // An instance naming no glyph is no icon (BitIconInfo.From already passes it over for a name beside it), so a
            // button given one still draws the built-in glyph rather than an empty square.
            if (BitIconInfo.From(icon, iconName) is { IsEmpty: false } resolved)
            {
                var classes = resolved.GetCssClasses();
                IconClass = classes.HasValue() ? $"bit-dtg-btn-ico {classes}" : "bit-dtg-btn-ico";
                IconContent = resolved.Content;
            }
            else
            {
                IconClass = iconOnly ? glyph : null;
                IconContent = null;
            }
        }
    }

    // ------------------------------------------------------- Column chooser
    internal void ToggleColumnChooser() { _showColumnChooserPanel = !_showColumnChooserPanel; StateHasChanged(); }

    /// <summary>Closes the column chooser panel (the Escape key, or a chooser action that ends the
    /// interaction). No-op when it is already closed.</summary>
    internal void CloseColumnChooser()
    {
        if (!_showColumnChooserPanel) return;
        _showColumnChooserPanel = false;
        StateHasChanged();
    }

    /// <summary>
    /// Whether the column chooser may hide this column: the last visible one must stay, since a grid
    /// with no columns renders as an empty shell the chooser itself can no longer be used to escape
    /// from (the checkbox for that column is disabled rather than silently doing nothing).
    /// </summary>
    internal bool CanHideColumn(BitDataGridColumn<TItem> column) => !column.Visible || VisibleColumns.Count > 1;

    internal void SetColumnVisibility(BitDataGridColumn<TItem> column, bool visible)
    {
        if (!visible && !CanHideColumn(column)) return;
        // Column visibility is a layout-only change, so just re-render. Calling RefreshAsync here would
        // needlessly re-run OnRead/ResetInfiniteAsync (requerying or clearing loaded data) for what is
        // purely a column-chooser toggle.
        column.Visible = visible;
        InvalidateVisibleColumns();
        MarkStateChanged();
        StateHasChanged();
    }

    /// <summary>
    /// Called by a column when its <c>Visible</c> parameter changes from the parent after registration,
    /// so the cached visible-column list doesn't go stale.
    /// </summary>
    internal void NotifyColumnVisibilityChanged()
    {
        InvalidateVisibleColumns();
        InvokeAsync(StateHasChanged);
    }

    /// <summary>
    /// Called by a column when its <c>SortBy</c> comes or goes, or its <c>ServerSortable</c> flips, from the parent
    /// after registration: the header renders again as a sort button or as plain text, and a sort the column can no
    /// longer carry is dropped.
    /// </summary>
    internal void NotifyColumnSortKeyChanged(BitDataGridColumn<TItem> column)
    {
        if (DropSortWithoutKey(column)) InvokeAsync(RefreshWithoutDroppedSortAsync);
        else InvokeAsync(StateHasChanged);
    }

    // ----------------------------------------------------------- Identity
    // A null entry of a source (Items, a page of OnRead or OnLoadMore) is no row and has no key: it is never handed to the
    // app's KeyField, which would throw on it - in a prune of the row state, a drop, an @key.
    private object GetKey(TItem item) => item is null ? null! : KeyField?.Invoke(item) ?? item;
    private bool KeyEquals(TItem a, TItem b)
    {
        if (a is null || b is null) return a is null && b is null;

        return KeyField is not null ? Equals(KeyField(a), KeyField(b)) : EqualityComparer<TItem>.Default.Equals(a, b);
    }

    /// <summary>Finds the index of <paramref name="item"/> in <paramref name="list"/> using the grid's
    /// key-based identity (<see cref="KeyEquals"/>) so re-materialized rows still resolve when KeyField is set.</summary>
    private int IndexOfByKey(IList<TItem> list, TItem item)
    {
        for (int i = 0; i < list.Count; i++)
        {
            if (KeyEquals(list[i], item)) return i;
        }
        return -1;
    }

    // ------------------------------------------------------------- ARIA
    /// <summary>Rebuilds the key → absolute-row-position map backing <see cref="AriaRowIndex"/>.
    /// <paramref name="offset"/> is the 0-based dataset position of the first row in <paramref name="rows"/>
    /// (the page/window start in paged, server and virtualized modes).</summary>
    private void RebuildRowIndexMap(IReadOnlyList<TItem> rows, int offset)
    {
        // A sort or a parent's render brings the same rows again, whose map is filled anew rather than allocated anew: that
        // of 100,000 rows takes megabytes. One made for far more rows than these is let go of, as clearing costs its size.
        if (_rowIndexByKey is { } map && map.Capacity / 2 <= rows.Count)
        {
            map.Clear();
            map.EnsureCapacity(rows.Count);
        }
        else
        {
            _rowIndexByKey = new Dictionary<object, int>(rows.Count);
        }

        AddToRowIndexMap(rows, 0, offset);
    }

    // The rows from one on, for a batch appended to rows that are in the map already.
    private void AddToRowIndexMap(IReadOnlyList<TItem> rows, int from, int offset)
    {
        var map = _rowIndexByKey ??= new Dictionary<object, int>(rows.Count);
        for (int i = from; i < rows.Count; i++)
        {
            // A null row (or a KeyField returning null) has no usable dictionary key; skip it rather
            // than throwing out of the render path - such a row simply reports no aria-rowindex.
            if (rows[i] is null) continue;
            if (GetKey(rows[i]) is { } key) map.TryAdd(key, offset + i);
        }
    }

    /// <summary>Whether the filter editor row renders below the header row. Keyed on a column actually
    /// being filterable rather than on the grid-level flag alone, so a grid whose every column opts out
    /// (<c>Filterable="false"</c>) doesn't reserve an empty header row that can never be used.</summary>
    internal bool HasFilterRow
    {
        get
        {
            // Read per row (AriaRowIndex), so without the delegate of an Any.
            foreach (var column in VisibleColumns)
            {
                if (ColumnFilterable(column)) return true;
            }

            return false;
        }
    }

    /// <summary>The number of rows the header rowgroup renders (group-header, header and filter rows),
    /// so aria-rowindex forms one consistent sequence across header and data rows.</summary>
    internal int HeaderRowCount => ShowHeader ? (HasColumnGroups ? 1 : 0) + 1 + (HasFilterRow ? 1 : 0) : 0;

    /// <summary>The 1-based aria-rowindex for a data row (accounting for all header rows), or null when
    /// unknown - a null renders no attribute.</summary>
    internal int? AriaRowIndex(TItem item)
    {
        // The row being added renders first in the body, ahead of the view, and the rows after it count on from it.
        if (_pendingNew is not null && ReferenceEquals(item, _pendingNew)) return HeaderRowCount + 1;
        if (CurrentGroupedLayout() is { } layout)
        {
            return item is not null && layout.RowIndex.TryGetValue(GetKey(item), out var position) ? position : null;
        }
        if (RowDataIndex(item) is not { } index) return null;
        return index + 1 + HeaderRowCount + PendingRowCount;
    }

    // The row being added (see AddNewRowAsync), which renders above the view.
    private int PendingRowCount => _pendingNew is not null ? 1 : 0;

    /// <summary>The 1-based aria-rowindex of a group's header row, or null outside the grouped view.</summary>
    internal int? GroupAriaRowIndex(BitDataGridGroup<TItem> group)
        => CurrentGroupedLayout() is { } layout && layout.GroupIndex.TryGetValue(group.Path, out var position) ? position : null;

    /// <summary>Whether the footer row of aggregates renders.</summary>
    internal bool HasFooterRow => ShowFooter && _footerAggregates.Count > 0;

    // While grouped, every row is in the DOM but in group order, with a header row for each group in between and the
    // rows of a collapsed group left out, so neither a row's data position nor the view's count says where it is. One
    // walk numbers them in render order and lists the rows the keyboard can reach, in the order they are shown. It is
    // read on demand rather than refreshed by a render, so the keyboard handlers that run right after a refresh (a row
    // deleted, an edit committed into another group) see the new view, and it is only walked again when what it is
    // built from changes: the view, which groups are open, or the rows above the body. The same walk lists the body's
    // rows as a virtualized grouped view renders them (Entries): a group's header row, then its open rows or subgroups.
    private sealed record GroupedLayout(Dictionary<object, int> RowIndex, Dictionary<string, int> GroupIndex, List<TItem> NavigableRows, int BodyRowCount, List<GroupedEntry> Entries);

    /// <summary>
    /// One row of the body of a grouped view, as a virtualized one lists them: a group's header row, or a data row.
    /// <see cref="Key"/> is the @key the row renders with - the row's own key, or the group's path in a type of its own,
    /// so a group never shares a key with a row.
    /// </summary>
    internal readonly record struct GroupedEntry(BitDataGridGroup<TItem>? Group, TItem? Item, object Key);

    // The key of a group's header row in a virtualized grouped view.
    private sealed record GroupRowKey(string Path);
    private GroupedLayout? _groupedLayout;
    private (IReadOnlyList<BitDataGridGroup<TItem>>? View, int Expansion, int Start) _groupedLayoutSource;

    // Bumped whenever which groups are collapsed changes, so the cached layout knows to walk again.
    private int _groupExpansionVersion;

    private GroupedLayout? CurrentGroupedLayout()
    {
        if (_viewGroups is null) return null;

        var start = HeaderRowCount + PendingRowCount + 1;
        var source = (_viewGroups, _groupExpansionVersion, start);
        if (_groupedLayout is not null && ReferenceEquals(_groupedLayoutSource.View, _viewGroups)
            && _groupedLayoutSource.Expansion == _groupExpansionVersion && _groupedLayoutSource.Start == start)
        {
            return _groupedLayout;
        }

        var rows = new Dictionary<object, int>();
        var groups = new Dictionary<string, int>();
        var navigable = new List<TItem>();
        var entries = new List<GroupedEntry>();
        var next = start;
        Walk(_viewGroups);
        _groupedLayoutSource = source;
        return _groupedLayout = new(rows, groups, navigable, next - start, entries);

        void Walk(IReadOnlyList<BitDataGridGroup<TItem>> list)
        {
            foreach (var group in list)
            {
                groups[group.Path] = next++;
                entries.Add(new(group, default, new GroupRowKey(group.Path)));
                if (IsGroupCollapsed(group)) continue;
                if (group.HasSubGroups)
                {
                    Walk(group.SubGroups);
                    continue;
                }
                foreach (var item in group.Items)
                {
                    if (item is null) continue;
                    var key = GetKey(item);
                    if (!rows.TryAdd(key, next)) continue;
                    next++;
                    navigable.Add(item);
                    entries.Add(new(null, item, key));
                }
            }
        }
    }

    private int _ariaRowCount;

    /// <summary>
    /// Counts the grid's rows for its aria-rowcount - the header rows, the data rows (with the group rows while grouped),
    /// the message row of a body with no data row and the footer. -1 when the total is unknown (infinite scrolling).
    /// </summary>
    internal int ComputeAriaRowCount()
    {
        if (IsInfiniteMode) return _ariaRowCount = -1;

        var body = CurrentGroupedLayout()?.BodyRowCount ?? TotalCount;
        // A body with no data row still renders a row: the loading message, the error one, or the empty one unless a new
        // row is being added. Loading over rows that exist keeps their count, since they come back once it is done, and
        // so does a failed read of them.
        if (body == 0 && (Loading || ReadErrorShown || (_pendingNew is null && (UseServerVirtualization is false || _serverVirtualizeEmpty)))) body = 1;
        return _ariaRowCount = HeaderRowCount + PendingRowCount + body + (HasFooterRow ? 1 : 0);
    }

    /// <summary>The footer row's aria-rowindex: the last row of the grid, or null when the total is unknown.</summary>
    internal int? FooterAriaRowIndex => _ariaRowCount > 0 ? _ariaRowCount : null;

    // Every row of a grouped view in group order, collapsed groups included: the order the rows are shown in, which is
    // what the row numbers count by.
    private static List<TItem> FlattenGroups(IReadOnlyList<BitDataGridGroup<TItem>> groups)
    {
        var rows = new List<TItem>();
        Add(groups);
        return rows;

        void Add(IReadOnlyList<BitDataGridGroup<TItem>> list)
        {
            foreach (var group in list)
            {
                if (group.HasSubGroups) Add(group.SubGroups);
                else rows.AddRange(group.Items);
            }
        }
    }

    /// <summary>The row's absolute 0-based dataset position (its data-ri attribute), or null when
    /// unknown. Used by the pointer-based (touch) reorder to identify rows across JS interop.</summary>
    /// <remarks>A null row has no usable dictionary key (and was skipped when the map was built), so it
    /// reports no position rather than throwing out of the render path on a null lookup.</remarks>
    internal int? RowDataIndex(TItem item)
        => _rowIndexByKey is not null && item is not null && _rowIndexByKey.TryGetValue(GetKey(item), out var index)
            ? index
            : null;

    /// <summary>The 1-based aria-colindex of a data column's cells (after any special leading columns).</summary>
    internal int AriaColIndex(int colIndex) => colIndex + 1 + SpecialColumnCount;

    internal int SpecialColumnCount => (HasRowNumberColumn ? 1 : 0) + (HasReorderColumn ? 1 : 0) + (HasDetailColumn ? 1 : 0) + (HasSelectColumn ? 1 : 0);

    /// <summary>The 1-based aria-colindex of the trailing command (Actions) column.</summary>
    internal int AriaCommandColIndex => TotalColumnSpan;

    private bool _announceFlip;
    private const char ZeroWidthSpace = '​';

    private void Announce(string message)
    {
        // A live region whose new text is byte-identical to its old text is not re-announced by most
        // screen readers, which would silence a repeated action (filtering the same column twice,
        // paging back to a page just visited). Alternating a zero-width space makes every update a
        // real text change while leaving what is read out untouched.
        _announceFlip = !_announceFlip;
        _srAnnouncement = _announceFlip ? message + ZeroWidthSpace : message;
    }

    /// <summary>Compares rows by their key (via <see cref="GetKey"/>) so selection tracks key identity
    /// rather than object reference, surviving refreshes that yield new instances with the same key.</summary>
    private sealed class KeySelectionComparer : IEqualityComparer<TItem>
    {
        private readonly Func<TItem, object> _keyOf;
        public KeySelectionComparer(Func<TItem, object> keyOf) => _keyOf = keyOf;
        public bool Equals(TItem? x, TItem? y)
            => (x is null || y is null) ? ReferenceEquals(x, y) : object.Equals(_keyOf(x), _keyOf(y));
        public int GetHashCode(TItem obj) => _keyOf(obj)?.GetHashCode() ?? 0;
    }

    // ----------------------------------------------------------- CSV export
    /// <summary>
    /// Generates the current (filtered/sorted) data as CSV and triggers a client-side download.
    /// In server mode this fetches <b>all</b> matching rows through <see cref="OnRead"/> (not just the
    /// current page). Invoked on demand from the toolbar button so the CSV is built only when the user
    /// asks for it, rather than being regenerated into a DOM attribute on every render.
    /// <para><paramref name="selectedOnly"/> narrows the file to the selected rows - the "export what I
    /// picked" every professional grid offers (AG Grid's <c>onlySelected</c>).</para>
    /// </summary>
    public async Task ExportCsvAsync(bool selectedOnly = false)
    {
        var csv = await ToCsvAsync(selectedOnly);
        try
        {
            // Prefix the UTF-8 byte-order mark: Excel ignores the charset in the MIME type and decodes a
            // BOM-less CSV with the system code page, mangling every non-ASCII character. The BOM is
            // added at download time only, so ToCsvAsync stays a clean string for programmatic callers.
            await JS.InvokeScriptVoidAsync("BitBlazorUI.DataGrid.download",
                $"{ExportBaseName}.csv", "﻿" + csv, "text/csv;charset=utf-8");
        }
        catch (JSDisconnectedException) { }
        catch (JSException) { }
    }

    /// <summary>
    /// Builds a CSV string of the full (filtered/sorted) dataset in every data mode. Server and
    /// infinite-scrolling modes issue an <see cref="OnRead"/>/<see cref="OnLoadMore"/> request with
    /// no paging (<c>Take = null</c>, meaning "all rows") and the active sorts/filters, and tree
    /// mode includes collapsed branches, so the export contains every matching row rather than the
    /// currently rendered ones.
    /// </summary>
    /// <param name="selectedOnly">Export only the selected rows (in view order) instead of the whole
    /// matching set. With nothing selected the file carries just the header line.</param>
    public async Task<string> ToCsvAsync(bool selectedOnly = false) => BuildCsv(await GetExportRowsAsync(selectedOnly));

    /// <summary>Generates the full (filtered/sorted) dataset as an Excel workbook (.xlsx). Like
    /// <see cref="ToCsvAsync"/>, this covers all matching rows in every data mode - server and
    /// infinite-scrolling modes fetch them through <see cref="OnRead"/>/<see cref="OnLoadMore"/>.
    /// The workbook mirrors the grid's layout: a bold frozen header row carrying Excel's own
    /// AutoFilter, the leading <see cref="BitDataGridColumn{TItem}.Frozen"/> columns as a freeze pane,
    /// ColSpan cells as merged regions, and the grid's column widths. Numbers, booleans and dates land
    /// as native cell types, so the sheet can sort, filter and compute on them. With
    /// <see cref="ExcelExportStyled"/> it also carries the grid's rendered theme (colors, striping,
    /// borders, fonts).</summary>
    /// <param name="selectedOnly">Export only the selected rows (in view order) instead of the whole
    /// matching set.</param>
    public async Task<byte[]> ToExcelAsync(bool selectedOnly = false)
    {
        var rows = await GetExportRowsAsync(selectedOnly);
        var cols = ExportColumns;

        // Excel freeze panes can only pin a leading run of columns, so count consecutive Frozen
        // exported columns from the start; a Frozen column further in (or FrozenEnd) has no
        // workbook equivalent and exports unpinned.
        var frozen = 0;
        while (frozen < cols.Count && cols[frozen].Frozen) frozen++;

        BitDataGridExcelStyle? style = null;
        if (ExcelExportStyled)
        {
            try
            {
                style = await JS.InvokeScriptAsync<BitDataGridExcelStyle?>("BitBlazorUI.DataGrid.getExportStyles", RootElement);
                // Vertical borders come from the grid's own Bordered mode rather than a sampled edge:
                // cell borders are only rendered when Bordered is set, and the sampled row-separator
                // color already covers the shared border color.
                if (style is not null) style.VerticalBorders = Bordered;
            }
            catch (JSException) { }
            catch (JSDisconnectedException) { }
            catch (InvalidOperationException) { } // prerendering: JS interop not available yet
        }

        var widths = cols.Select(ColumnPixelWidth).ToList();
        return BitDataGridExcelWriter.Write(rows, cols, frozen, widths, style);
    }

    /// <summary>Generates the current dataset as an .xlsx workbook and triggers a client-side download.</summary>
    /// <param name="selectedOnly">Download only the selected rows instead of the whole matching set.</param>
    public async Task ExportExcelAsync(bool selectedOnly = false)
    {
        var bytes = await ToExcelAsync(selectedOnly);
        try
        {
            await JS.InvokeScriptVoidAsync("BitBlazorUI.DataGrid.downloadBase64", $"{ExportBaseName}.xlsx",
                Convert.ToBase64String(bytes),
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
        }
        catch (JSDisconnectedException) { }
        catch (JSException) { }
    }

    /// <summary>The rows an export should cover: everything matching the active sorts/filters,
    /// never just what happens to be rendered. Server and infinite-scrolling modes fetch the full
    /// matching set through their provider (<see cref="OnRead"/>/<see cref="OnLoadMore"/> with
    /// <c>Take = null</c>), queryable mode re-runs the translated pipeline without the page window,
    /// and tree mode walks the whole tree including collapsed branches (lazy trees are limited to
    /// the children already loaded - fetching the rest could be unbounded).
    /// <para>A selected-rows export is resolved locally in every mode: the selection can only ever
    /// contain rows the grid already holds, so there is nothing a provider round-trip could add.</para></summary>
    private async Task<IReadOnlyList<TItem>> GetExportRowsAsync(bool selectedOnly = false, CancellationToken cancellationToken = default)
    {
        if (selectedOnly) return SelectedExportRows();

        if (IsServerMode)
        {
            var result = await OnRead!(BuildExportReadRequest(cancellationToken));
            return result.Items;
        }

        if (IsInfiniteMode)
        {
            var result = await OnLoadMore!(BuildExportReadRequest(cancellationToken));
            return result.Items;
        }

        return GetSyncExportRows();
    }

    /// <summary>The export rows resolvable without a provider round-trip. Tree mode flattens the
    /// entire tree in display order (per-sibling sorting applied) regardless of expand/collapse
    /// state - the rendered view only contains expanded rows. Queryable mode re-runs the translated
    /// filter/sort pipeline without the page window so the provider (e.g. a database) streams the
    /// full matching set. Server/infinite modes fall back to the rows already loaded - only their
    /// async providers can supply more (see <see cref="GetExportRowsAsync"/>).</summary>
    private IReadOnlyList<TItem> GetSyncExportRows(bool selectedOnly = false)
    {
        if (selectedOnly) return SelectedExportRows();

        if (IsServerMode || IsInfiniteMode) return _pageItems;

        if (IsTreeMode)
        {
            // Collapsed branches are included (the export is not "what is on screen"), but the active
            // search/filters still apply: an export must carry the matching rows, not the whole tree.
            var all = new List<TItem>();
            WalkTree(Items ?? Enumerable.Empty<TItem>(), (item, _, _) =>
            {
                all.Add(item);
                return BitDataGridTreeStep.Into;
            });
            return all;
        }

        // The rows loaded hold the whole view when there are as many as it counts: paging is off, or one page holds it.
        // IsQueryableMode already holds IsDynamicCodeSupported, but the AOT analyzer only takes the check written at the
        // call it guards as the guard of BitDataGridQueryableProcessor's RequiresDynamicCode, never one inside a property.
        if (RuntimeFeature.IsDynamicCodeSupported && IsQueryableMode && Items is IQueryable<TItem> queryable)
            return _view.Count >= _queryableTotal
                ? _view
                : BitDataGridQueryableProcessor.Apply(ApplyAdvancedFilter(queryable), _search, _filters, _sorts, _columnsById).ToList();

        return ViewInDisplayOrder;
    }

    /// <summary>The rows of the view in the order the grid shows them: group order while grouped (collapsed groups
    /// included), so an export or a copy reads the way the grid does.</summary>
    private IReadOnlyList<TItem> ViewInDisplayOrder
    {
        get
        {
            if (_viewGroups is null)
            {
                _groupedRows = default;
                return _view;
            }
            if (!ReferenceEquals(_groupedRows.View, _viewGroups)) _groupedRows = (_viewGroups, FlattenGroups(_viewGroups));
            return _groupedRows.Rows;
        }
    }

    // The grouped view's rows in group order, flattened once per grouping they come from: the row numbers, the exports
    // and OnViewChange all read them, and a refresh of a list source runs on every render of the parent.
    private (IReadOnlyList<BitDataGridGroup<TItem>>? View, IReadOnlyList<TItem> Rows) _groupedRows;

    /// <summary>The selected rows in the order they appear in the current view (rather than in
    /// selection order), so a selected-rows export reads exactly like the grid does. Empty when
    /// nothing is selected - the export is then just its header line.</summary>
    private IReadOnlyList<TItem> SelectedExportRows()
        => _selectedSet is not { Count: > 0 } ? Array.Empty<TItem>() : ViewInDisplayOrder.Where(_selected.Contains).ToList();

    /// <summary>The provider request an export issues: no page window (<c>Take = null</c> means
    /// "all rows") with the active sorts/filters, so the provider streams every matching row.
    /// Deliberately not using ResetLoadCancellation: an export must not cancel (or be treated as
    /// superseding) the grid's own in-flight data load.</summary>
    private BitDataGridReadRequest BuildExportReadRequest(CancellationToken cancellationToken = default) => new()
    {
        Skip = 0,
        Take = null,
        Sorts = _sorts.Where(s => s.Direction != BitDataGridSortDirection.None).OrderBy(s => s.Priority).ToList(),
        Filters = _filters.ToList(),
        Groups = _groups.ToList(),
        Search = _search,
        AdvancedFilter = AdvancedFilterForRequest(),
        CancellationToken = cancellationToken
    };

    /// <summary>Builds a CSV string of the full (filtered/sorted) dataset without going async:
    /// tree mode includes collapsed branches and queryable mode covers all pages. Server and
    /// infinite-scrolling modes are the exception - fetching beyond the loaded rows requires their
    /// async provider, so they cover only the current page/loaded batches; use
    /// <see cref="ToCsvAsync"/> there for all rows.</summary>
    /// <param name="selectedOnly">Export only the selected rows (in view order).</param>
    public string ToCsv(bool selectedOnly = false) => BuildCsv(GetSyncExportRows(selectedOnly));

    private string BuildCsv(IReadOnlyList<TItem> rows) => BuildDelimited(rows, ',');

    /// <summary>
    /// Renders the exported columns of the given rows as delimiter-separated text with a header line:
    /// <c>','</c> produces RFC 4180 CSV, <c>'\t'</c> the tab-separated flavour spreadsheets accept from
    /// the clipboard. Rows always end with CRLF, which both the CSV spec and every spreadsheet expect
    /// regardless of the server's own line ending.
    /// </summary>
    private string BuildDelimited(IReadOnlyList<TItem> rows, char delimiter)
    {
        var cols = ExportColumns;
        var sb = new System.Text.StringBuilder();
        sb.Append(string.Join(delimiter, cols.Select(c => Escape(c.DisplayTitle, delimiter)))).Append("\r\n");
        foreach (var item in rows)
            sb.Append(string.Join(delimiter, cols.Select(c => Escape(c.GetFormattedExportValue(item), delimiter)))).Append("\r\n");
        return sb.ToString();

        static string Escape(string v, char delimiter)
        {
            // Neutralise CSV formula injection: spreadsheet apps may execute a cell whose text begins
            // with =, +, - or @ as a formula. Leading whitespace can be used to bypass a naive first-char
            // check (the app trims it before evaluating), so test the trimmed value but keep the original
            // (whitespace included) when prefixing with a single quote to force it to be read as text.
            // Plain numbers are exempt: "-5" or "+3.2" is data, not a formula, and prefixing it would
            // corrupt every negative value in numeric columns (spreadsheets parse it as a number anyway).
            var trimmed = v.TrimStart(' ', '\t', '\n', '\r');
            if (trimmed.Length > 0 && (trimmed[0] is '=' or '+' or '-' or '@')
                && !double.TryParse(trimmed, NumberStyles.Any, CultureInfo.InvariantCulture, out _)
                && !double.TryParse(trimmed, NumberStyles.Any, CultureInfo.CurrentCulture, out _))
            {
                v = "'" + v;
            }

            return v.Contains(delimiter) || v.Contains('"') || v.Contains('\n') || v.Contains('\r')
                ? "\"" + v.Replace("\"", "\"\"") + "\""
                : v;
        }
    }

    /// <summary>The columns an export (or a clipboard copy) writes: the visible ones that actually have
    /// a value to write - a bound field or an <c>ExportValue</c> selector - unless a column opts out
    /// through its <c>Exportable</c> parameter.</summary>
    private List<BitDataGridColumn<TItem>> ExportColumns => VisibleColumns.Where(c => c.IsExportable).ToList();

    /// <summary>The base name (no extension) of a downloaded export file.</summary>
    private string ExportBaseName => string.IsNullOrWhiteSpace(ExportFileName) ? "export" : ExportFileName!.Trim();

    // ------------------------------------------------------------ Clipboard
    /// <summary>
    /// Copies the grid's data to the system clipboard as tab-separated text with a header line, so it
    /// pastes into a spreadsheet as real columns. Only the selected rows are copied; nothing is copied
    /// when there is no selection. Returns the number of data rows copied; <c>0</c> when there was
    /// nothing to copy or the clipboard was unavailable (an insecure origin, a denied permission,
    /// prerendering).
    /// </summary>
    public Task<int> CopyToClipboardAsync() => CopyToClipboardAsync(default, false);

    /// <summary>
    /// Copies the grid's data to the system clipboard as tab-separated text with a header line, so it
    /// pastes into a spreadsheet as real columns. The selected rows are copied when a selection
    /// exists, otherwise the row given by <paramref name="fallbackRow"/> (the keyboard-focused row).
    /// Returns the number of data rows copied; <c>0</c> when there was nothing to copy or the
    /// clipboard was unavailable (an insecure origin, a denied permission, prerendering).
    /// </summary>
    public Task<int> CopyToClipboardAsync(TItem? fallbackRow) => CopyToClipboardAsync(fallbackRow, true);

    // The two public entry points differ only in whether a fallback row was supplied, which the value
    // itself cannot report: default(TItem) is a legitimate row for a value-type TItem, so a null test
    // would both miss it and let an omitted argument match a zeroed row that happens to be in view.
    private async Task<int> CopyToClipboardAsync(TItem? fallbackRow, bool hasFallbackRow)
    {
        // The fallback row also has to be one the grid is actually showing.
        var rows = _selected.Count > 0
            ? ViewInDisplayOrder.Where(_selected.Contains).ToList()
            : hasFallbackRow && fallbackRow is not null && _view.Any(r => KeyEquals(r, fallbackRow))
                ? new List<TItem> { fallbackRow }
                : new List<TItem>();
        if (rows.Count == 0) return 0;

        var text = BuildDelimited(rows, '\t');
        try
        {
            var copied = await JS.InvokeScriptAsync<bool>("BitBlazorUI.DataGrid.copyToClipboard", text);
            if (!copied) return 0;
        }
        catch (JSDisconnectedException) { return 0; }
        catch (JSException) { return 0; }
        catch (InvalidOperationException) { return 0; } // prerendering: JS interop not available yet

        Announce(string.Format(Strings.AnnouncementRowsCopied, rows.Count));
        StateHasChanged();
        return rows.Count;
    }

    // --------------------------------------------------------- Column auto-fit
    /// <summary>
    /// Sizes a column to its widest rendered content (its header included), the double-click-the-resizer
    /// gesture AG Grid and Syncfusion call auto-fit. Measured from the live DOM, so it reflects the
    /// actual fonts and templates; a no-op when JS is unavailable or the column isn't rendered.
    /// </summary>
    public Task AutoFitColumnAsync(string columnId)
        => columnId is not null && _columnsById.TryGetValue(columnId, out var column) ? AutoFitAsync(column) : Task.CompletedTask;

    /// <summary>Auto-fits every visible column to its widest rendered content.</summary>
    public async Task AutoFitAllColumnsAsync()
    {
        foreach (var column in VisibleColumns.ToList()) await AutoFitAsync(column);
        StateHasChanged();
    }

    internal async Task AutoFitAsync(BitDataGridColumn<TItem> column)
    {
        var index = VisibleColumns.ToList().FindIndex(c => c == column);
        if (index < 0) return;

        double width;
        try
        {
            width = await JS.InvokeScriptAsync<double>(
                "BitBlazorUI.DataGrid.measureColumnContentWidth", RootElement, AriaColIndex(index));
        }
        catch (JSDisconnectedException) { return; }
        catch (JSException) { return; }
        catch (InvalidOperationException) { return; } // prerendering: JS interop not available yet

        if (width <= 0) return;
        SetColumnWidth(column, width);
    }

    // ----------------------------------------------------- Layout helpers
    internal bool HasSelectColumn => SelectionMode == BitSelectionMode.Multiple;

    /// <summary>True when rows can render expandable detail content.</summary>
    internal bool HasDetailTemplate => DetailTemplate is not null;

    /// <summary>True when the detail rows also get the built-in toggle column. Detail content can be
    /// expanded without it (row clicks or code), so this only governs the extra leading column.</summary>
    internal bool HasDetailColumn => HasDetailTemplate && ShowDetailToggle;
    internal bool HasCommandColumn => Editable;
    internal bool HasReorderColumn => RowReorderEnabled;

    /// <summary>True when the leading row-number gutter is rendered.</summary>
    internal bool HasRowNumberColumn => ShowRowNumbers;

    private const double RowNumberColWidth = 56;
    private const double ReorderColWidth = 36;
    private const double DetailColWidth = 44;
    private const double SelectColWidth = 44;

    // The special columns stack from the inline-start edge in render order: row number, reorder
    // handle, detail toggle, selection checkbox. Each offset is the total width of the ones before it.
    private double ReorderOffset => HasRowNumberColumn ? RowNumberColWidth : 0;
    private double DetailOffset => ReorderOffset + (HasReorderColumn ? ReorderColWidth : 0);
    private double SelectOffset => DetailOffset + (HasDetailColumn ? DetailColWidth : 0);

    // The sticky offsets are logical, so they follow whichever direction the grid ends up in - its own
    // Dir, a cascaded one, or the one it inherits from the page - without the grid having to know it.
    internal string RowNumberStickyStyle => "inset-inline-start:0;";
    internal string ReorderStickyStyle => $"inset-inline-start:{ReorderOffset.ToString(CultureInfo.InvariantCulture)}px;";
    internal string DetailStickyStyle => $"inset-inline-start:{DetailOffset.ToString(CultureInfo.InvariantCulture)}px;";
    internal string SelectStickyStyle => $"inset-inline-start:{SelectOffset.ToString(CultureInfo.InvariantCulture)}px;";

    private string ColumnWidthToken(BitDataGridColumn<TItem> column)
    {
        if (column.ResizedWidth is { } w) return $"{w.ToString(CultureInfo.InvariantCulture)}px";
        // A declared width is the column's size, held between its bounds: a minmax() would let the track fall to
        // MinWidth whenever the grid has no free space to grow it into, which is most of the time. A flexible (fr)
        // width cannot sit inside a math function, so only that one keeps the minmax.
        if (!string.IsNullOrEmpty(column.Width))
            return column.MaxWidth is { } mx
                ? column.Width!.EndsWith("fr", StringComparison.OrdinalIgnoreCase)
                    ? $"minmax({column.MinWidth}px, {mx}px)"
                    : $"clamp({column.MinWidth}px, {column.Width}, {mx}px)"
                : column.Width!;
        // fr is not a length either, so min(1fr, max) would be an invalid value that drops the whole template.
        return column.MaxWidth is { } max
            ? $"minmax({column.MinWidth}px, {max}px)"
            : $"minmax({Math.Max(120, column.MinWidth)}px, 1fr)";
    }

    /// <summary>
    /// Resolves the height (in px) for a given row, honouring <see cref="RowHeightSelector"/>.
    /// While <see cref="Virtualize"/> is enabled the selector is ignored and the uniform
    /// <see cref="RowHeight"/> is always returned, because virtualization requires a constant row height.
    /// </summary>
    internal float ResolveRowHeight(TItem item) => Virtualize ? RowHeight : (RowHeightSelector?.Invoke(item) ?? RowHeight);

    /// <summary>
    /// The inline height declaration of a row. While <see cref="Virtualize"/> is enabled every row is exactly
    /// that tall - the size Virtualize, the grid's own spacers and <c>revealRow</c> count each one at - and content
    /// taller than it is clipped by the cells rather than pushing the rows after it out of place; otherwise it is
    /// only a minimum the row grows past.
    /// </summary>
    internal string RowHeightStyle(float height)
    {
        if (_rowHeightStyle.Style is null || _rowHeightStyle.Height != height || _rowHeightStyle.Virtualize != Virtualize)
        {
            _rowHeightStyle = (height, Virtualize, FormattableString.Invariant($"{(Virtualize ? "height" : "min-height")}:{height}px;"));
        }

        return _rowHeightStyle.Style;
    }

    // The last one made: the rows are of one height unless a RowHeightSelector says otherwise.
    private (float Height, bool Virtualize, string? Style) _rowHeightStyle;

    /// <summary>Builds the CSS grid template-columns value for the whole row layout.</summary>
    private string BuildGridTemplate()
    {
        var parts = new List<string>();
        if (HasRowNumberColumn) parts.Add($"{RowNumberColWidth.ToString(CultureInfo.InvariantCulture)}px");
        if (HasReorderColumn) parts.Add($"{ReorderColWidth.ToString(CultureInfo.InvariantCulture)}px");
        if (HasDetailColumn) parts.Add($"{DetailColWidth.ToString(CultureInfo.InvariantCulture)}px");
        if (HasSelectColumn) parts.Add($"{SelectColWidth.ToString(CultureInfo.InvariantCulture)}px");

        var virtualized = ColumnVirtualizationActive;
        foreach (var slot in ColumnSlots)
        {
            if (slot.Column is null)
            {
                parts.Add($"{slot.SpacerWidth.ToString(CultureInfo.InvariantCulture)}px");
            }
            else if (virtualized)
            {
                // While virtualizing, the layout must use the same px widths the slot math used,
                // otherwise the spacers and the real columns would drift apart.
                parts.Add($"{ColumnPixelWidth(slot.Column).ToString(CultureInfo.InvariantCulture)}px");
            }
            else
            {
                parts.Add(ColumnWidthToken(slot.Column));
            }
        }

        if (HasCommandColumn) parts.Add("minmax(150px, max-content)");
        return string.Join(" ", parts);
    }

    internal int TotalColumnSpan => VisibleColumns.Count + SpecialColumnCount + (HasCommandColumn ? 1 : 0);

    private string HeaderCellClass(BitDataGridColumn<TItem> column)
    {
        var c = "bit-dtg-hcell " + AlignClass(column.Align) + FrozenClass(column);
        if (HeaderSortable(column)) c += column.SortDescendingFirst ? " bit-dtg-sortable bit-dtg-sort-desc-first" : " bit-dtg-sortable";
        if (ColumnWrapsText(column)) c += " bit-dtg-hcell-wrap";
        if (Classes?.HeaderCell is { Length: > 0 } custom) c += " " + custom;
        if (!string.IsNullOrEmpty(column.HeaderClass)) c += " " + column.HeaderClass;
        return c;
    }

    private string HeaderCellStyle(BitDataGridColumn<TItem> column) => FrozenStyle(column) + Styles?.HeaderCell;

    protected override string RootElementClass => "bit-dtg";

    protected override void RegisterCssClasses() => ClassBuilder.Register(BuildCssClasses);

    private void BuildCssClasses(BitCssParts parts)
    {
        parts.Add(Classes?.Root);

        parts.Add(Bordered, "bit-dtg-bordered");
        parts.Add(Striped, "bit-dtg-striped");
        parts.Add(Hoverable, "bit-dtg-hoverable");
        // The grid's own hook for the named direction, kept beside the base class's bit-rtl. Its layout follows
        // whatever direction it ends up in through logical properties, not through either class.
        parts.Add(Dir == BitDir.Rtl, "bit-dtg-rtl");
    }

    protected override void RegisterCssStyles() => StyleBuilder.Register(BuildCssStyle);

    private void BuildCssStyle(BitCssParts parts)
    {
        parts.Add(Styles?.Root);
    }

    // Start needs no class: a cell is laid out from its leading edge already. Everything the column cannot
    // express - the justification and cascade keywords of BitTextAlign - falls through to that same default.
    internal static string AlignClass(BitTextAlign a) => a switch
    {
        BitTextAlign.Center => "bit-dtg-center",
        BitTextAlign.End => "bit-dtg-end",
        BitTextAlign.Left => "bit-dtg-left",
        BitTextAlign.Right => "bit-dtg-right",
        _ => ""
    };

    /// <summary>The widths the frozen columns cover at each edge, which the viewport keeps clear as scroll padding so
    /// a focused cell or control is never scrolled in under them (WCAG 2.4.11).</summary>
    internal string FrozenBandsStyle
    {
        get
        {
            var start = SpecialStickyWidth;
            var end = 0d;
            foreach (var column in VisibleColumns)
            {
                if (column.Frozen) start += ColumnPixelWidth(column);
                else if (column.FrozenEnd) end += ColumnPixelWidth(column);
            }
            return $"--bit-dtg-frozen-start:{start.ToString(CultureInfo.InvariantCulture)}px;--bit-dtg-frozen-end:{end.ToString(CultureInfo.InvariantCulture)}px;";
        }
    }

    private double SpecialStickyWidth => (HasRowNumberColumn ? RowNumberColWidth : 0) + (HasReorderColumn ? ReorderColWidth : 0) + (HasDetailColumn ? DetailColWidth : 0) + (HasSelectColumn ? SelectColWidth : 0);

    private double ColumnPixelWidth(BitDataGridColumn<TItem> column)
    {
        if (column.ResizedWidth is { } w) return w;
        return ParseInitialWidth(column);
    }

    /// <summary>Sticky left offset (in px) for a frozen data column.</summary>
    internal double FrozenOffset(BitDataGridColumn<TItem> column)
    {
        double offset = SpecialStickyWidth;
        foreach (var c in VisibleColumns)
        {
            if (c == column) break;
            if (c.Frozen) offset += ColumnPixelWidth(c);
        }
        return offset;
    }

    /// <summary>Sticky end-edge offset (in px) for an end-frozen column: the total width of the
    /// end-frozen columns that render after it (they stack from the end edge inward).</summary>
    internal double FrozenEndOffset(BitDataGridColumn<TItem> column)
    {
        double offset = 0;
        var cols = VisibleColumns;
        for (int i = cols.Count - 1; i >= 0; i--)
        {
            if (cols[i] == column) break;
            if (cols[i].FrozenEnd && !cols[i].Frozen) offset += ColumnPixelWidth(cols[i]);
        }
        return offset;
    }

    internal string FrozenStyle(BitDataGridColumn<TItem> column)
    {
        if (column.Frozen)
        {
            return $"inset-inline-start:{FrozenOffset(column).ToString(CultureInfo.InvariantCulture)}px;";
        }
        if (column.FrozenEnd)
        {
            return $"inset-inline-end:{FrozenEndOffset(column).ToString(CultureInfo.InvariantCulture)}px;";
        }
        return string.Empty;
    }

    /// <summary>True when the column is pinned to either edge (renders with the sticky class).</summary>
    internal static bool IsSticky(BitDataGridColumn<TItem> column) => column.Frozen || column.FrozenEnd;

    /// <summary>The classes that pin a column's cells: none, the sticky class, or - for a column pinned to the end edge -
    /// the sticky class and the end marker the stylesheet draws the band's inline-start edge from.</summary>
    internal static string FrozenClass(BitDataGridColumn<TItem> column)
        => column.Frozen ? " bit-dtg-sticky" : column.FrozenEnd ? " bit-dtg-sticky bit-dtg-frozen-end" : string.Empty;

    private string AggregateLabel(BitDataGridAggregateResult agg) => agg.Type switch
    {
        BitDataGridAggregateType.Sum => string.Format(Strings.AggregateSumFormat, agg.FormattedValue),
        BitDataGridAggregateType.Average => string.Format(Strings.AggregateAverageFormat, agg.FormattedValue),
        BitDataGridAggregateType.Count => string.Format(Strings.AggregateCountFormat, agg.FormattedValue),
        BitDataGridAggregateType.Min => string.Format(Strings.AggregateMinFormat, agg.FormattedValue),
        BitDataGridAggregateType.Max => string.Format(Strings.AggregateMaxFormat, agg.FormattedValue),
        _ => agg.FormattedValue
    };
}

// The class or style parts a row or a cell renders with, by value: the parts object can be changed in place.
// Outside the generic component, for its AOT build (BitGenericRecordsAotContractTests).
internal readonly record struct BitDataGridRowParts(string? Row, string? SelectedRow, string? Cell, string? DetailRow)
{
    public static BitDataGridRowParts From(BitDataGridClassStyles? parts) => parts is null ? default : new(parts.Row, parts.SelectedRow, parts.Cell, parts.DetailRow);
}

// The texts the rows and their cells draw, by value: the strings object can be changed in place.
// Outside the generic component, for its AOT build (BitGenericRecordsAotContractTests).
internal readonly record struct BitDataGridRowTexts(string? Edit, string? Delete, string? Save, string? Cancel, string? SelectRow, string? SelectRowFormat,
                                                    string? BooleanTrue, string? BooleanFalse, string? ToggleDetails, string? ToggleChildren,
                                                    string? ReorderRowTitle, string? ReorderRow)
{
    public static BitDataGridRowTexts From(BitDataGridStrings? strings) => strings is null
        ? default
        : new(strings.EditText, strings.DeleteText, strings.SaveText, strings.CancelText, strings.SelectRowLabel, strings.SelectRowFormat,
              strings.BooleanTrueText, strings.BooleanFalseText, strings.ToggleDetailsLabel, strings.ToggleChildrenLabel,
              strings.ReorderRowTitle, strings.ReorderRowLabel);
}
