namespace Bit.BlazorUI;

// The columns of the details view (BitFileManagerColumn) and the switch between the details and the tiles (BL-56 §5).
public partial class BitFileManager
{
    private static readonly BitFileManagerColumn[] BuiltInColumns =
    [
        BitFileManagerColumn.Name, BitFileManagerColumn.Modified, BitFileManagerColumn.Type, BitFileManagerColumn.Size
    ];

    // The default track of a column of the app's own.
    private const string DefaultColumnWidth = "minmax(6rem, 10rem)";

    // The columns as drawn: the app's, or the four built-in ones - with the location after the names in a search, and never
    // outside one - each with the class of its cells and the gate of a template that puts components in. The list the app
    // gave last, by its columns, and the version the gated cells are drawn for.
    private List<ColumnState> _columns = BuildColumnStates(BuiltInColumns);
    private BitFileManagerColumn[]? _columnsGiven;
    private int _columnsVersion;

    // The column a name is typed in (RenameColumn), once it was looked for.
    private ColumnState? _renameColumn;

    // The tracks of the app's columns, wide and narrow (a narrow file manager leaves the date and the type out); null for
    // the built-in ones, which are the stylesheet's.
    private string? _gridColumns;
    private string? _gridNarrowColumns;

    // The view the list was last drawn in.
    private BitFileManagerView _shownView;



    // Takes the columns given, when they are not the ones drawn already. Returns whether they changed.
    private bool UpdateColumns()
    {
        var given = Columns?.Where(c => c is not null).ToArray();
        // No column at all draws nothing to read a row by: the built-in ones stand in.
        if (given is { Length: 0 }) given = null;

        if (given is null ? _columnsGiven is null : _columnsGiven is not null && given.AsSpan().SequenceEqual(_columnsGiven)) return false;

        _columnsGiven = given;
        ComposeColumns();

        return true;
    }

    // The columns drawn, of the ones given (the built-in ones, without any): the location after the names in a search, where
    // the app did not place it, and taken out otherwise. The tracks are the stylesheet's for the four built-in ones alone.
    private void ComposeColumns()
    {
        var columns = new List<BitFileManagerColumn>(_columnsGiven ?? BuiltInColumns);

        if (_searchShown is false)
        {
            columns.RemoveAll(c => c.BuiltIn == BitFileManagerSortColumn.Location);

            // No column but the location: the built-in ones stand in, as for none at all.
            if (columns.Count == 0) columns.AddRange(BuiltInColumns);
        }
        else if (columns.Exists(c => c.BuiltIn == BitFileManagerSortColumn.Location) is false)
        {
            var name = columns.FindIndex(c => c.BuiltIn == BitFileManagerSortColumn.Name);
            columns.Insert(name < 0 ? columns.Count : name + 1, BitFileManagerColumn.Location);
        }

        _columns = BuildColumnStates(columns);
        _renameColumn = null;

        if (columns.SequenceEqual(BuiltInColumns))
        {
            _gridColumns = null;
            _gridNarrowColumns = null;
        }
        else
        {
            _gridColumns = string.Join(' ', columns.Select(TrackOf));
            var narrow = columns.Where(c => c.BuiltIn is not (BitFileManagerSortColumn.Modified or BitFileManagerSortColumn.Type)).Select(TrackOf).ToArray();
            _gridNarrowColumns = narrow.Length > 0 ? string.Join(' ', narrow) : "0";
        }

        // A list the app changed in place is the same parameter, which resets nothing by itself.
        StyleBuilder.Reset();
    }

    private static List<ColumnState> BuildColumnStates(IEnumerable<BitFileManagerColumn> columns) =>
        [.. columns.Select(c => new ColumnState(c, CellClassOf(c)))];

    private static string CellClassOf(BitFileManagerColumn column)
    {
        var own = column.BuiltIn switch
        {
            BitFileManagerSortColumn.Name => "bit-flm-cel bit-flm-cnm",
            BitFileManagerSortColumn.Modified => "bit-flm-cel bit-flm-cmd",
            BitFileManagerSortColumn.Type => "bit-flm-cel bit-flm-cty",
            BitFileManagerSortColumn.Size => "bit-flm-cel bit-flm-csz",
            BitFileManagerSortColumn.Location => "bit-flm-cel bit-flm-clc",
            _ => "bit-flm-cel bit-flm-ccu"
        };

        return column.Class is { Length: > 0 } extra ? $"{own} {extra}" : own;
    }

    // A column's track. A width that would end the declaration it is written into, or open a rule, is not one: the default
    // stands in for it.
    private static string TrackOf(BitFileManagerColumn column)
    {
        var width = column.Width?.Trim();
        if (width is not { Length: > 0 } || width.AsSpan().IndexOfAny(";{}\"'<>\\") >= 0) return DefaultColumnWidth;

        return width;
    }

    // The column a name is typed in: the names' own, else the first of the app's own (which draws the name, where one does),
    // else the first that a narrow file manager shows too.
    private ColumnState RenameColumn => _renameColumn ??=
        _columns.Find(c => c.Column.BuiltIn == BitFileManagerSortColumn.Name) ??
        _columns.Find(c => c.Column.BuiltIn is null) ??
        _columns.Find(c => c.Column.BuiltIn == BitFileManagerSortColumn.Size) ??
        _columns[0];

    // The column a sort's key names, if one has it.
    private BitFileManagerColumn? FindColumn(string key)
    {
        foreach (var state in _columns)
        {
            if (state.Column.SortKey == key) return state.Column;
        }

        return null;
    }

    private string ColumnTitle(BitFileManagerColumn column) => column.BuiltIn switch
    {
        BitFileManagerSortColumn.Name => Words.Name,
        BitFileManagerSortColumn.Modified => Words.Modified,
        BitFileManagerSortColumn.Type => Words.Type,
        BitFileManagerSortColumn.Size => Words.Size,
        BitFileManagerSortColumn.Location => Words.Location,
        _ => column.Title ?? column.Key ?? string.Empty
    };

    // The classes and styles of the list's items for the view, and the current item kept current in the view switched to.
    private void UpdateView()
    {
        var tiles = View == BitFileManagerView.Tiles;
        var (own, itemClass, itemStyle) = tiles ? ("bit-flm-til", Classes?.Tile, Styles?.Tile) : ("bit-flm-row", Classes?.Row, Styles?.Row);

        _listClasses = new() { Header = "bit-flm-hdg", Item = itemClass is { Length: > 0 } ? $"{own} {itemClass}" : own };
        _listStyles = itemStyle is { Length: > 0 } ? new() { Item = itemStyle } : null;

        if (View == _shownView) return;

        _shownView = View;
        _attributesVersion++;

        // The list the view switched to starts with the item that was current.
        if (_focusId is not null)
        {
            _pendingFocusId = _focusId;
            _pendingFocus = false;
        }
    }

    // The toolbar's view buttons. A View the app sets without binding it stays as the app set it.
    private async Task SetViewAsync(BitFileManagerView view)
    {
        if (IsDisposing || Disabled || view == View) return;

        if (await AssignView(view) is false) return;

        UpdateView();
        StateHasChanged();
    }



    // A column as drawn: the class of its cells, and whether its template puts components in (decided once, by the first
    // item drawn), whose cells are then drawn behind a gate.
    private sealed class ColumnState(BitFileManagerColumn column, string cellClass)
    {
        private bool? _gates;

        public BitFileManagerColumn Column { get; } = column;

        public string CellClass { get; } = cellClass;

        public RenderFragment<BitItemState<BitFileManagerItem>> Gated { get; private set; } = static _ => static _ => { };

        public bool Gates(BitFileManagerItem item)
        {
            if (_gates is { } gates) return gates;

            var template = Column.Template!;
            gates = BitRenderFragments.RendersComponent(template(item));
            if (gates) Gated = state => template(state.Item);
            _gates = gates;

            return gates;
        }
    }
}
