using System.Linq.Expressions;
using System.Reflection;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Components;
using System.Diagnostics.CodeAnalysis;

namespace Bit.BlazorUI;

/// <summary>
/// Defines a column inside a <see cref="BitDataGrid{TItem}"/>. Place these as child
/// content of the grid. A column can be bound to a property via <see cref="Field"/>
/// or be a purely template-driven column.
/// </summary>
/// <typeparam name="TItem">The row item type.</typeparam>
public class BitDataGridColumn<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TItem> : ComponentBase, IDisposable
{
    [CascadingParameter] internal BitDataGrid<TItem>? Grid { get; set; }

    [Inject] private IServiceProvider _serviceProvider { get; set; } = default!;

    /// <summary>The built-in aggregate shown for the column in the footer and in each group header.</summary>
    [Parameter] public BitDataGridAggregateType Aggregate { get; set; } = BitDataGridAggregateType.None;

    /// <summary>
    /// Optional custom aggregate function, for computations beyond the built-in
    /// Sum/Average/Count/Min/Max - e.g. a distinct count or a weighted average. Receives the rows of
    /// the footer's view (or of each group) and returns the aggregate value; <see cref="AggregateFormat"/>
    /// (or <see cref="Format"/>) is applied to it for display. Takes precedence over <see cref="Aggregate"/>.
    /// </summary>
    [Parameter] public Func<IReadOnlyList<TItem>, object?>? AggregateBy { get; set; }

    /// <summary>Format string for the aggregate value. Falls back to <see cref="Format"/>.</summary>
    [Parameter] public string? AggregateFormat { get; set; }

    /// <summary>
    /// How the content of the column's header and cells is aligned across their width (default is the leading edge).
    /// </summary>
    /// <remarks>
    /// Only <see cref="BitTextAlign.Start"/>, <see cref="BitTextAlign.Center"/>,
    /// <see cref="BitTextAlign.End"/>, <see cref="BitTextAlign.Left"/> and <see cref="BitTextAlign.Right"/>
    /// mean anything here; a cell is a flex box rather than a run of prose, so the justification and cascade
    /// keywords have nothing to do and leave the column aligned to its leading edge.
    /// <br />
    /// Start and End follow the reading direction, so a numeric column set to End sits against the trailing
    /// edge of an LTR and of an RTL grid alike. Left and Right name a side of the screen and stay there in
    /// both.
    /// <br />
    /// Migrating from <c>BitDataGridColumnAlign</c>: its Left and Right were the leading and the trailing edge,
    /// so they become <see cref="BitTextAlign.Start"/> and <see cref="BitTextAlign.End"/>. Renamed to Left and
    /// Right instead, a column keeps rendering the same in an LTR grid but moves to the other side in an RTL one.
    /// </remarks>
    [Parameter] public BitTextAlign Align { get; set; } = BitTextAlign.Start;

    /// <summary>
    /// Overrides the grid-level <c>AllowUnsorted</c>: whether a third header click returns this column
    /// to its unsorted state, or the cycle stays between ascending and descending.
    /// </summary>
    [Parameter] public bool? AllowUnsorted { get; set; }

    /// <summary>A CSS class added to each of the column's data cells.</summary>
    [Parameter] public string? CellClass { get; set; }

    /// <summary>
    /// Per-row CSS class for this column's cells, from the row's data - e.g. a negative amount in red.
    /// Added after <see cref="CellClass"/>. The cell counterpart of the grid's <c>RowClass</c>.
    /// </summary>
    [Parameter] public Func<TItem, string?>? CellClassSelector { get; set; }

    /// <summary>
    /// Per-row inline style for this column's cells, from the row's data. Applied last, so it wins over
    /// the grid's own cell styles; prefer <c>color</c>/<c>font-*</c> over <c>background</c>, which would
    /// hide the selection and hover states the cell paints. A value reads in the direction of its own letters
    /// whatever the <c>direction</c> of its cell: set <c>--bit-DataGrid-value-direction</c> to name another.
    /// </summary>
    [Parameter] public Func<TItem, string?>? CellStyleSelector { get; set; }

    /// <summary>
    /// Optional per-row column span. Returns how many columns the cell should occupy
    /// (>= 1), or null/1 for no spanning. Mirrors react-data-grid's <c>colSpan</c>.
    /// </summary>
    [Parameter] public Func<TItem, int?>? ColSpan { get; set; }

    /// <summary>Stable identifier for the column. Defaults to <see cref="Field"/>.</summary>
    [Parameter] public string? ColumnId { get; set; }

    /// <summary>
    /// Optional custom comparer applied to this column's sort keys, for orderings the default
    /// null-safe value comparer cannot express (e.g. a domain-specific ranking, or a culture-aware
    /// string collation). Client-side only: server mode forwards descriptors rather than delegates,
    /// and a queryable source has no expression tree to translate a comparer into.
    /// </summary>
    [Parameter] public IComparer<object?>? Comparer { get; set; }

    /// <summary>The kind of value the column holds, which picks its filter editor, operators and inline editor. Auto
    /// reads it off the bound property's type.</summary>
    [Parameter] public BitDataGridColumnDataType DataType { get; set; } = BitDataGridColumnDataType.Auto;

    /// <summary>Overrides the grid-level <c>Editable</c> for this column.</summary>
    [Parameter] public bool? Editable { get; set; }

    /// <summary>Custom editor rendered when the row/cell is in edit mode.</summary>
    [Parameter] public RenderFragment<TItem>? EditTemplate { get; set; }

    /// <summary>
    /// Whether the column is included in CSV/Excel exports. Defaults to every column that has a value
    /// to write (a bound field, or an <see cref="ExportValue"/> selector), so setting <c>false</c>
    /// keeps a purely presentational column out of the file.
    /// </summary>
    [Parameter] public bool? Exportable { get; set; }

    /// <summary>
    /// Optional value selector used by exports (and the clipboard) instead of the bound field - the
    /// export counterpart of <see cref="Template"/>. It gives a template-only column a real exported
    /// value (e.g. a computed total that has no backing property), and lets a bound column export
    /// something other than what it stores. The value is formatted with <see cref="Format"/> like any
    /// other, and numeric/boolean values still land in Excel as native cell types.
    /// </summary>
    [Parameter] public Func<TItem, object?>? ExportValue { get; set; }

    /// <summary>Name of the property this column is bound to. Supports nested paths ("Address.City").
    /// Prefer <see cref="Property"/> for a strongly typed, refactor-safe alternative.</summary>
    /// <remarks>
    /// In a trimmed app the public properties of <typeparamref name="TItem"/> are kept for this lookup, but the
    /// properties a nested path reaches on other types are kept only when the app reads them somewhere itself;
    /// <see cref="Property"/> names every member of the chain, so it keeps them all.
    /// </remarks>
    [Parameter] public string? Field { get; set; }

    /// <summary>Overrides the grid-level <c>Filterable</c> for this column.</summary>
    [Parameter] public bool? Filterable { get; set; }

    /// <summary>Overrides the grid-level <c>FilterOperators</c> toggle (the operator dropdown next to
    /// this column's filter editor).</summary>
    [Parameter] public bool? FilterOperators { get; set; }

    /// <summary>
    /// Replaces this column's built-in filter editor in the filter row with custom markup - a
    /// multi-select applying <see cref="BitDataGridFilterOperator.In"/>, a range slider, a preset list.
    /// The context carries the column's current filter and the calls that apply or clear it.
    /// Rendered only while the column is filterable.
    /// </summary>
    [Parameter] public RenderFragment<BitDataGridFilterContext>? FilterTemplate { get; set; }

    /// <summary>Custom rendering for the footer/aggregate cell.</summary>
    [Parameter] public RenderFragment<BitDataGridAggregateResult>? FooterTemplate { get; set; }

    /// <summary>A .NET format string applied to the value (e.g. "C2", "yyyy-MM-dd").</summary>
    [Parameter] public string? Format { get; set; }

    /// <summary>Pin the column to the start edge so it stays visible while scrolling horizontally.</summary>
    [Parameter] public bool Frozen { get; set; }

    /// <summary>Pin the column to the end edge (right in LTR, left in RTL) so it stays visible while
    /// scrolling horizontally. Typical for action/status columns. Ignored when <see cref="Frozen"/> is set.</summary>
    [Parameter] public bool FrozenEnd { get; set; }

    /// <summary>
    /// Optional header group name. Consecutive columns sharing the same value are rendered
    /// under a single spanning header cell. Mirrors react-data-grid's column groups.
    /// </summary>
    [Parameter] public string? Group { get; set; }

    /// <summary>Overrides the grid-level <c>Groupable</c> for this column.</summary>
    [Parameter] public bool? Groupable { get; set; }

    /// <summary>A CSS class added to the column's header cell.</summary>
    [Parameter] public string? HeaderClass { get; set; }

    /// <summary>Custom rendering for the header cell content.</summary>
    [Parameter] public RenderFragment? HeaderTemplate { get; set; }

    /// <summary>Maximum width in pixels the column can be resized to. When null the column is unbounded.</summary>
    [Parameter] public int? MaxWidth { get; set; }

    /// <summary>The narrowest the column can be resized to, in pixels. Default: 60.</summary>
    [Parameter] public int MinWidth { get; set; } = 60;

    /// <summary>
    /// Typed selector of the property this column is bound to, e.g. <c>Property="p => p.Name"</c>.
    /// A strongly typed, refactor-safe alternative to <see cref="Field"/> that supports nested member
    /// chains (<c>p => p.Address.City</c>). Takes precedence over <see cref="Field"/> when both are set.
    /// </summary>
    [Parameter] public Expression<Func<TItem, object?>>? Property { get; set; }

    /// <summary>Overrides the grid-level <c>Reorderable</c> for this column.</summary>
    [Parameter] public bool? Reorderable { get; set; }

    /// <summary>Overrides the grid-level <c>Resizable</c> for this column.</summary>
    [Parameter] public bool? Resizable { get; set; }

    /// <summary>
    /// Makes this column's cells the headers of their rows (role <c>rowheader</c>) - the column that names a row, such
    /// as a name or an id. A screen reader then announces it as the focus moves from row to row in another column, and
    /// the row's selection checkbox is named after it.
    /// </summary>
    [Parameter] public bool RowHeader { get; set; }

    /// <summary>
    /// Whether the grid's quick-search box searches this column. Defaults to every field-bound column,
    /// so opting a column out (<c>false</c>) narrows the search, and opting a template-only column in
    /// (<c>true</c>) is only meaningful together with an <see cref="ExportValue"/>-style bound value -
    /// a column with no value to read matches nothing.
    /// </summary>
    [Parameter] public bool? Searchable { get; set; }

    /// <summary>
    /// Lets a template-only column (no <see cref="Property"/> / <see cref="Field"/>) sort in server (<c>OnRead</c>)
    /// and infinite (<c>OnLoadMore</c>) mode, where the source does the sorting: the read request carries the
    /// column's <see cref="ColumnId"/> for the server to order by. Requires a <see cref="ColumnId"/>, since a
    /// generated id means nothing to a server, and still follows <see cref="Sortable"/>. Has no effect on a
    /// field-backed column, which sorts there anyway, or with any other source.
    /// </summary>
    [Parameter] public bool ServerSortable { get; set; }

    /// <summary>
    /// Renders each of this column's cells with a native tooltip carrying its full text, so a value
    /// clipped by the column width stays readable on hover. Overrides the grid-level
    /// <c>ShowCellTooltips</c>.
    /// </summary>
    [Parameter] public bool? ShowTooltip { get; set; }

    /// <summary>Overrides the grid-level <c>Sortable</c> for this column.</summary>
    /// <remarks>
    /// Either value only decides whether a column that has something to sort by sorts; it never gives a column a
    /// sort key. A column with a <see cref="Property"/> / <see cref="Field"/> has one under every source. A
    /// template-only column has one only where the grid can use it: a <see cref="SortBy"/> key with an in-memory
    /// source, <see cref="ServerSortable"/> with a <see cref="ColumnId"/> in server (<c>OnRead</c>) and infinite
    /// (<c>OnLoadMore</c>) mode, and none with a queryable (<see cref="IQueryable{T}"/>) source.
    /// </remarks>
    [Parameter] public bool? Sortable { get; set; }

    /// <summary>
    /// Optional custom sort key selector. Enables sorting for template-only columns (no
    /// <see cref="Field"/>) and overrides the field value as the sort key when both are set -
    /// e.g. sort a display-name column by last name. In-memory sources only.
    /// </summary>
    /// <remarks>
    /// The key is read on the client only, so every other source ignores it. A queryable
    /// (<see cref="IQueryable{T}"/>) source cannot translate a delegate: a column with a <see cref="Property"/> /
    /// <see cref="Field"/> sorts by that field there, and a template-only column does not sort. In server
    /// (<c>OnRead</c>) and infinite (<c>OnLoadMore</c>) mode the read request carries the column's id for the server
    /// to order by: a field-backed column sorts by it as usual, and a template-only column needs
    /// <see cref="ServerSortable"/> to sort.
    /// </remarks>
    [Parameter] public Func<TItem, object?>? SortBy { get; set; }

    /// <summary>
    /// When true, the first click on the header sorts descending instead of ascending.
    /// Mirrors react-data-grid's <c>sortDescendingFirst</c>.
    /// </summary>
    [Parameter] public bool SortDescendingFirst { get; set; }

    /// <summary>Custom rendering for a data cell.</summary>
    [Parameter] public RenderFragment<TItem>? Template { get; set; }

    /// <summary>Header text. Defaults to a humanized <see cref="Field"/>.</summary>
    [Parameter] public string? Title { get; set; }

    /// <summary>
    /// Optional validator for inline edits. Receives the row being edited and the proposed (already
    /// type-converted) value; returns an error message to reject it, or <c>null</c> to accept.
    /// While any column of the row in edit mode has an error, saving is blocked and the message is
    /// shown under the editor.
    /// </summary>
    [Parameter] public Func<TItem, object?, string?>? Validate { get; set; }

    /// <summary>
    /// The text a value of the column is shown as, in place of what <see cref="Format"/> or the value itself would
    /// write - e.g. a translated name for each member of an enum: <c>ValueText="@(v => Localizer[$"Status{v}"])"</c>.
    /// It is handed a non-null value of the bound field; returning <c>null</c> leaves the value to the default text.
    /// </summary>
    /// <remarks>
    /// It is the text the grid shows the value by: the cells (unless a <see cref="Template"/> draws them) and their
    /// tooltips, the group headers, a Min or Max aggregate, the options of an enum column's filter and inline editor,
    /// the true and false options of a boolean column's filter and editor, and the text an in-memory source's quick
    /// search and the text operators of its filters (Contains, StartsWith, ...) match. It is display only: the CSV,
    /// the clipboard and an Excel export keep writing the value itself, formatted by <see cref="Format"/> - an
    /// <see cref="ExportValue"/> gives an export any other text. A queryable (<see cref="IQueryable{T}"/>) or server
    /// (<c>OnRead</c>) source searches and filters the stored value, since a delegate cannot be translated for it -
    /// except that the quick search of a queryable source matches the members of an enum column by their text.
    /// <br />
    /// Without it, an enum member is shown by the name of its <c>[Display]</c> attribute
    /// (<see cref="DisplayAttribute.GetName"/>, translated when it names a <c>ResourceType</c>), or by its own name when
    /// it has none or its <c>ResourceType</c> cannot give one; a combination of flags names each of its members that way.
    /// A <see cref="Format"/> writes the value itself instead (e.g. "D" for an enum's number).
    /// <br />
    /// A change to what it returns for a value - another mapping, or a new UI culture for a translated name - reaches
    /// the cells, the group headers and the options on the grid's next render. The quick search and the aggregates are
    /// worked out when the grid refreshes its view: handing over another method refreshes it, the same method returning
    /// other text does not until the grid's <c>RefreshAsync</c> is called.
    /// </remarks>
    [Parameter] public Func<object, string?>? ValueText { get; set; }

    /// <summary>Whether the column is shown. The column chooser flips it at runtime. Default: true.</summary>
    [Parameter] public bool Visible { get; set; } = true;

    /// <summary>CSS width, e.g. "120px" or "20%". When null the column shares remaining space.</summary>
    [Parameter] public string? Width { get; set; }

    /// <summary>
    /// Lets this column's header and cells wrap onto several lines instead of clipping to one, with
    /// each row growing to fit. Overrides the grid-level <c>WrapCellText</c>. Ignored while the grid
    /// virtualizes rows, which requires a uniform row height.
    /// </summary>
    [Parameter] public bool? WrapText { get; set; }

    // ---- Runtime state (managed by the grid) ----

    /// <summary>Current resolved width applied via inline style (set by resizing).</summary>
    internal double? ResizedWidth { get; set; }

    /// <summary>The column's header cell element, captured so a starting resize can measure the real
    /// rendered width (needed when <see cref="Width"/> is expressed in non-px units like % or fr).</summary>
    internal ElementReference HeaderCellRef { get; set; }

    internal BitDataGridPropertyAccessor<TItem>? Accessor { get; private set; }

    // The property path extracted from the Property expression. Razor recreates the expression instance
    // every render, so the extracted string (not the expression reference) is what the rest of the column
    // compares and registers with - it stays stable across renders for the same selector.
    private string? _propertyPath;

    /// <summary>The resolved property path this column binds to: <see cref="Property"/>'s member chain
    /// when set, otherwise <see cref="Field"/>.</summary>
    internal string? EffectiveField => _propertyPath ?? Field;

    // Treat empty/whitespace ColumnId and the resolved field as "unset" (matching HasField's emptiness
    // check) so an accidental blank value can't become a column id. Blank ids would collide across columns
    // instead of each falling back to a unique generated id, so only use the generated fallback when both
    // are unset.
    internal string Id => HasExplicitId ? ColumnId!
                        : !string.IsNullOrWhiteSpace(EffectiveField) ? EffectiveField
                        : $"col-{GetHashCode():x}";

    /// <summary>Whether <see cref="Id"/> is the <see cref="ColumnId"/> the app gave the column.</summary>
    internal bool HasExplicitId => !string.IsNullOrWhiteSpace(ColumnId);

    // The id this column last gave the grid (null until it registers). Tracked separately from Id so a
    // later change to ColumnId/Field tells the grid to re-key the column rather than leave a stale
    // registry key behind.
    private string? _registeredId;

    // Snapshot of the parameters that affect the grid's computed view/aggregates. When any of these
    // change after registration the grid must recompute even if the resolved Id is unchanged (e.g. a
    // fixed ColumnId with a mutated Field, or a changed Aggregate/Format).
    private string? _lastField;
    private BitDataGridAggregateType _lastAggregate;
    private string? _lastFormat;
    private string? _lastAggregateFormat;

    // Whether the column is kept from filtering: the grid's filter tree has no such field (BuildFilterFields).
    private bool _lastUnfilterable;

    // What ValueText writes reaches the quick search and the aggregates the grid works out once per view, so another
    // ValueText refreshes the view. Only its method counts: Razor hands a lambda over as a new delegate on every render
    // (with a new closure when it captures a local), while the method of one lambda stays the same.
    private MethodInfo? _lastValueTextMethod;

    // Tracked separately from the semantic snapshot: a Visible change only affects layout (the grid's
    // cached visible-column list), not the computed view, so it must not trigger a data refresh.
    private bool _lastVisible = true;

    // Frozen/FrozenEnd are layout-only too: sticky positioning and the cached column slots depend on
    // them, so a change must invalidate the grid's layout caches without refreshing data.
    private bool _lastFrozen;
    private bool _lastFrozenEnd;

    // The parameters that only change how the grid presents the column. The grid renders its header and cells ahead
    // of the columns that describe them, so a change to one of these from the parent reached the screen only on some
    // later render of the grid: a renamed title or a new width stayed stale until then. The delegates are compared as
    // Equals does - their method and target - so a lambda Razor makes anew over the same page is the same one.
    private ColumnPresentation _lastPresentation;

    private readonly record struct ColumnPresentation(
        string? Title, string? Width, int MinWidth, int? MaxWidth, BitTextAlign Align, string? Group,
        string? HeaderClass, string? CellClass, bool? Sortable, bool SortDescendingFirst, bool? Filterable,
        bool? FilterOperators, bool? Resizable, bool? Reorderable, bool? Editable, bool? Groupable,
        bool? ShowTooltip, bool? WrapText, bool RowHeader, BitDataGridColumnDataType DataType,
        Delegate? Template, Delegate? EditTemplate, Delegate? CellClassSelector, Delegate? CellStyleSelector, Delegate? ColSpan);

    private ColumnPresentation CurrentPresentation()
        => new(Title, Width, MinWidth, MaxWidth, Align, Group, HeaderClass, CellClass, Sortable, SortDescendingFirst,
               Filterable, FilterOperators, Resizable, Reorderable, Editable, Groupable, ShowTooltip, WrapText,
               RowHeader, DataType, Template, EditTemplate, CellClassSelector, CellStyleSelector, ColSpan);

    // Whether a template-only column has a sort key at all hangs on these two, so a change to one from the parent
    // turns its header into a sort button or out of one, and can leave a sort behind that the column no longer
    // carries. Only the presence of SortBy counts: Razor hands a lambda over as a new delegate on every render.
    private (bool HasSortBy, bool ServerSortable) _lastSortKey;

    private (bool HasSortBy, bool ServerSortable) CurrentSortKey() => (SortBy is not null, ServerSortable);

    internal string DisplayTitle => Title ?? Humanize(EffectiveField) ?? Id;

    internal bool HasField => !string.IsNullOrWhiteSpace(EffectiveField) && _fieldUnresolved is false;

    // Whether EffectiveField names no property of TItem: the column then has no field (its cells render empty)
    // rather than throwing, and the selector or path is reported once (_reportedProperty, _reportedField).
    private bool _fieldUnresolved;
    private string? _reportedProperty;
    private string? _reportedField;

    /// <summary>The effective sort key selector: <see cref="SortBy"/> when provided, otherwise the
    /// field accessor's value. Null when the column has neither (such a column cannot sort).</summary>
    internal Func<TItem, object?>? SortKey => SortBy ?? (Accessor is { } a ? a.GetValue : null);

    internal BitDataGridColumnDataType EffectiveDataType
    {
        get
        {
            if (DataType != BitDataGridColumnDataType.Auto) return DataType;
            // A filter tree's field works its data type out the same way, so a column and its field agree.
            return BitDataGridFilterField.InferDataType(Accessor?.UnderlyingType);
        }
    }

    protected override void OnInitialized()
    {
        // A column is a declaration the grid it sits in reads; outside of one there is nothing to declare it to, so it
        // does nothing (it renders no markup of its own either way) and says so once.
        if (Grid is null)
        {
            BitDiagnostics.ReportMisuse(_serviceProvider, GetType(),
                $"{nameof(BitDataGridColumn<TItem>)} must be used inside a {nameof(BitDataGrid<TItem>)}; outside of one it does nothing.");
            return;
        }

        // Resolve the accessor before registering with the grid. AddColumn recomputes footer/aggregate
        // values immediately, so a field-bound aggregate column whose Accessor was still null at that
        // point would be skipped on first registration.
        ResolveField();

        // A column whose id another column holds waits in the grid until the id is its own (see BitDataGrid.AddColumn).
        Grid.AddColumn(this);
        _registeredId = Id;
        SnapshotSemanticParameters();
        _lastVisible = Visible;
        _lastFrozen = Frozen;
        _lastFrozenEnd = FrozenEnd;
        _lastPresentation = CurrentPresentation();
        _lastSortKey = CurrentSortKey();
    }

    protected override void OnParametersSet()
    {
        if (Grid is null) return;

        ResolveField();

        // The grid caches its visible-column list, so a Visible change arriving as a parameter (not via
        // the grid's own column chooser) must invalidate that cache or the layout goes stale.
        if (_lastVisible != Visible)
        {
            _lastVisible = Visible;
            if (_registeredId is not null) Grid?.NotifyColumnVisibilityChanged();
        }

        // Frozen/FrozenEnd changes go through the same layout invalidation: sticky offsets and the
        // cached column slots (which always render sticky columns) are computed from them.
        if (_lastFrozen != Frozen || _lastFrozenEnd != FrozenEnd)
        {
            _lastFrozen = Frozen;
            _lastFrozenEnd = FrozenEnd;
            if (_registeredId is not null) Grid?.NotifyColumnVisibilityChanged();
        }

        // So do the parameters that change how the column is presented: the grid renders again with them.
        var presentation = CurrentPresentation();
        if (presentation != _lastPresentation)
        {
            _lastPresentation = presentation;
            if (_registeredId is not null) Grid?.NotifyColumnVisibilityChanged();
        }

        var sortKey = CurrentSortKey();
        if (sortKey != _lastSortKey)
        {
            _lastSortKey = sortKey;
            if (_registeredId is not null) Grid?.NotifyColumnSortKeyChanged(this);
        }

        // ColumnId/Field are mutable parameters, so the resolved Id may have changed since the column
        // was registered. The grid re-keys the column once the render is over - a column of a @foreach
        // without @key may be taking the id of another one that changes or leaves in the same render -
        // and keeps it out while another column holds the id.
        if (_registeredId is not null && _registeredId != Id)
        {
            _registeredId = Id;
            Grid?.UpdateColumnRegistration(this);
            // The grid refreshes once the columns settle; resync the snapshot so the change detection
            // below doesn't trigger a second redundant refresh in the same parameter set.
            SnapshotSemanticParameters();
        }
        else if (_registeredId is not null && SemanticParametersChanged())
        {
            // Field/Aggregate/Format/AggregateFormat/Filterable/ValueText changed while the Id stayed the same (typically a
            // fixed ColumnId with a mutated Field). The grid resolves accessors/aggregates by column,
            // so ask it to recompute its view so the active state doesn't go stale.
            Grid?.NotifyColumnChanged();
            SnapshotSemanticParameters();
        }
    }

    // Resolves Property/Field into the accessor the cells are read with. A selector that is not a property-access chain,
    // or a path that names no property of TItem, leaves the column without a field - its cells render empty, it does not
    // sort, filter or edit - and is reported once, never thrown.
    private void ResolveField()
    {
        _propertyPath = null;
        if (Property is not null)
        {
            if (BitDataGridPropertyAccessor<TItem>.TryResolvePath(Property, out var path)) _propertyPath = path;
            else if (_reportedProperty != (_reportedProperty = Property.ToString()))
            {
                BitDiagnostics.ReportMisuse(_serviceProvider, GetType(),
                    $"The {nameof(Property)} selector '{Property}' is not a property-access chain like 'x => x.Property' or 'x => x.Nested.Property'; it is ignored.");
            }
        }

        _fieldUnresolved = false;
        Accessor = null;

        var field = EffectiveField;
        if (string.IsNullOrWhiteSpace(field)) return;

        if (BitDataGridPropertyAccessor<TItem>.TryFor(field, out var accessor))
        {
            Accessor = accessor;
            return;
        }

        _fieldUnresolved = true;
        if (_reportedField != (_reportedField = field))
        {
            BitDiagnostics.ReportMisuse(_serviceProvider, GetType(),
                $"'{field}' names no property of {typeof(TItem).Name}; the column renders without a field.");
        }
    }

    private bool SemanticParametersChanged()
        => _lastField != EffectiveField
        || _lastAggregate != Aggregate
        || _lastFormat != Format
        || _lastAggregateFormat != AggregateFormat
        || _lastUnfilterable != (Filterable is false)
        || _lastValueTextMethod != ValueText?.Method;

    private void SnapshotSemanticParameters()
    {
        _lastField = EffectiveField;
        _lastAggregate = Aggregate;
        _lastFormat = Format;
        _lastAggregateFormat = AggregateFormat;
        _lastUnfilterable = Filterable is false;
        _lastValueTextMethod = ValueText?.Method;
    }

    public void Dispose()
    {
        // Only a column that registered with a grid (a waiting one included) has one to leave.
        if (_registeredId is not null)
            Grid?.RemoveColumn(this);
    }

    internal object? GetValue(TItem item) => Accessor?.GetValue(item);

    internal string GetFormattedValue(TItem item)
    {
        var value = GetValue(item);
        return FormatValue(value);
    }

    /// <summary>Whether the grid's quick search reads this column: a bound (or
    /// <see cref="ExportValue"/>-backed) column unless <see cref="Searchable"/> says otherwise.</summary>
    internal bool IsSearchable => Searchable ?? (HasField || ExportValue is not null);

    /// <summary>Whether exports include this column: one that actually has a value to write, unless
    /// <see cref="Exportable"/> says otherwise.</summary>
    internal bool IsExportable => Exportable ?? (HasField || ExportValue is not null);

    /// <summary>The raw value an export (or a clipboard copy) writes for a row:
    /// <see cref="ExportValue"/> when supplied, otherwise the bound field's value.</summary>
    internal object? GetExportValue(TItem item) => ExportValue is not null ? ExportValue(item) : GetValue(item);

    /// <summary>The text an export (and a clipboard copy) writes for a row: the export value formatted by
    /// <see cref="Format"/>. It is the value itself rather than the text the cell shows it by - <see cref="ValueText"/>
    /// and an enum member's <c>[Display]</c> name stay out of it - so a file keeps the values an app reads back.</summary>
    internal string GetFormattedExportValue(TItem item) => FormatData(GetExportValue(item), Format);

    /// <summary>The text the quick search matches for a row: the <see cref="ExportValue"/> when one is supplied (which
    /// is what makes a template-only column searchable), otherwise the text the cell shows the field's value by.</summary>
    internal string GetSearchText(TItem item)
        => ExportValue is not null ? FormatData(ExportValue(item), Format) : FormatValue(GetValue(item));

    /// <summary>The text the column shows a value of its own by: the cells, their tooltips, the group headers.</summary>
    internal string FormatValue(object? value) => FormatValue(value, Format);

    /// <summary>The text the column shows a value of its own by, written with <paramref name="format"/>:
    /// <see cref="ValueText"/>, then the format, then an enum member's <c>[Display]</c> name, then the value itself.</summary>
    internal string FormatValue(object? value, string? format)
    {
        if (value is null) return string.Empty;

        if (ValueText?.Invoke(value) is { } text) return text;

        if (string.IsNullOrEmpty(format) && value is Enum member && member.FindDisplayName() is { } name) return name;

        return FormatData(value, format);
    }

    /// <summary>The text of a Min or Max aggregate, a value of the column's own, is written the way its cells are
    /// (with <see cref="AggregateFormat"/> in place of <see cref="Format"/> when set). A sum, an average, a count or an
    /// <see cref="AggregateBy"/> value is a number of its own, which only the format applies to.</summary>
    internal string FormatAggregateValue(BitDataGridAggregateType type, object? value)
    {
        var format = AggregateFormat ?? Format;

        if (type is BitDataGridAggregateType.Min or BitDataGridAggregateType.Max) return FormatValue(value, format);

        return value is IFormattable f && !string.IsNullOrEmpty(format)
            ? f.ToString(format, System.Globalization.CultureInfo.CurrentCulture)
            : value?.ToString() ?? string.Empty;
    }

    /// <summary>A value written as data, in the culture the app runs under: by <paramref name="format"/> when it takes
    /// one, otherwise by its own text.</summary>
    private static string FormatData(object? value, string? format)
    {
        if (value is null) return string.Empty;

        var culture = System.Globalization.CultureInfo.CurrentCulture;

        try
        {
            return Write(value, format, culture);
        }
        catch (ArgumentOutOfRangeException) when (value is DateTime or DateTimeOffset or DateOnly)
        {
            // A culture whose calendar covers a range of years only (ar-SA's Um Al Qura: 1900 to 2077) throws on a date
            // outside it rather than write anything, which would fail the cell and every export of the grid. Such a
            // date is written in the Gregorian calendar of the same culture instead, or the invariant one's.
            var gregorian = culture.OptionalCalendars.OfType<System.Globalization.GregorianCalendar>().FirstOrDefault();
            if (gregorian is null) return Write(value, format, System.Globalization.CultureInfo.InvariantCulture);

            var fallback = (System.Globalization.CultureInfo)culture.Clone();
            fallback.DateTimeFormat.Calendar = gregorian;
            return Write(value, format, fallback);
        }

        static string Write(object value, string? format, IFormatProvider culture)
            => !string.IsNullOrEmpty(format) && value is IFormattable f
                ? f.ToString(format, culture)
                : Convert.ToString(value, culture) ?? string.Empty;
    }

    /// <summary>The members of the column's enum, each with the text the column shows it by: the options of its filter
    /// and of its inline editor. Each option's value stays the member's name, which is what the two parse back, and a
    /// member that shares its value with another (an alias) keeps its own <c>[Display]</c> name or own name, so the two
    /// options stay apart.</summary>
    internal IEnumerable<(string Name, string Text)> EnumOptions()
    {
        var type = Accessor?.UnderlyingType;
        if (type is not { IsEnum: true }) yield break;

        foreach (var member in EnumExtensions.GetEnumMembers(type))
            yield return (member.Name, EnumMemberText(member));
    }

    private string EnumMemberText(EnumExtensions.EnumMember member)
        => ValueText?.Invoke(member.Value)
        ?? (string.IsNullOrEmpty(Format) ? member.DisplayName ?? member.Name : FormatData(member.Value, Format));

    /// <summary>The column as a field of the grid's filter tree (its <c>AdvancedFilter</c>): its values shown by the texts
    /// its cells show them by, and its text matched by them.</summary>
    internal BitDataGridFilterField ToFilterField(BitDataGridStrings strings) => new()
    {
        Id = Id,
        Path = EffectiveField,
        Title = DisplayTitle,
        DataType = DataType,
        ValueType = Accessor?.PropertyType,
        Options = FilterOptions(strings),
        ShownText = FilterText,
    };

    // The members of the column's enum, or the two values of a boolean the app gives texts for. A member that shares its
    // value with another is the same value to filter by, so it is listed once.
    private List<BitDataGridFilterOption>? FilterOptions(BitDataGridStrings strings)
    {
        var type = Accessor?.UnderlyingType;
        if (type is { IsEnum: true })
        {
            return EnumExtensions.GetEnumMembers(type).DistinctBy(m => m.Value).Select(m => new BitDataGridFilterOption { Value = m.Value, Text = EnumMemberText(m) }).ToList();
        }

        if (type != typeof(bool)) return null;

        var (yes, no) = (BooleanText(true), BooleanText(false));
        if (yes is null && no is null) return null;
        return [new() { Value = true, Text = yes ?? strings.BooleanTrueText }, new() { Value = false, Text = no ?? strings.BooleanFalseText }];
    }

    /// <summary>The text the column shows the true or the false value by, when <see cref="ValueText"/> gives one: the
    /// options of a boolean column's filter and of its tri-state editor.</summary>
    internal string? BooleanText(bool value) => ValueText?.Invoke(value);

    /// <summary>The text the text operators of an in-memory filter (Contains, StartsWith, ...) match a value of the
    /// column by: the text the cells show when <see cref="ValueText"/> writes it, otherwise <c>null</c> for the value's
    /// own text.</summary>
    internal Func<object?, string>? FilterText => ValueText is null ? null : _formatValue ??= FormatValue;

    private Func<object?, string>? _formatValue;

    /// <summary>The values of the column's enum whose text, as the cells show it, contains <paramref name="term"/>
    /// (ignoring case): what the quick search of a queryable source matches an enum column by. <c>null</c> for a
    /// column that is not bound to an enum, or to a flags enum, whose combinations cannot be listed.</summary>
    internal List<Enum>? EnumValuesMatching(string term)
    {
        var type = Accessor?.UnderlyingType;
        if (type is not { IsEnum: true } || type.IsDefined(typeof(FlagsAttribute), inherit: false)) return null;

        var matches = new List<Enum>();
        foreach (var member in EnumExtensions.GetEnumMembers(type))
        {
            if (matches.Contains(member.Value)) continue; // an alias of a value already in

            if (FormatValue(member.Value).Contains(term, StringComparison.OrdinalIgnoreCase))
            {
                matches.Add(member.Value);
            }
        }
        return matches;
    }

    private static string? Humanize(string? field)
    {
        if (string.IsNullOrWhiteSpace(field)) return null;
        var name = field.Contains('.') ? field[(field.LastIndexOf('.') + 1)..] : field;
        var sb = new System.Text.StringBuilder(name.Length + 4);
        for (int i = 0; i < name.Length; i++)
        {
            var c = name[i];
            if (i > 0 && char.IsUpper(c) && (!char.IsUpper(name[i - 1]) || (i + 1 < name.Length && char.IsLower(name[i + 1]))))
                sb.Append(' ');
            sb.Append(i == 0 ? char.ToUpperInvariant(c) : c);
        }
        return sb.ToString();
    }
}
