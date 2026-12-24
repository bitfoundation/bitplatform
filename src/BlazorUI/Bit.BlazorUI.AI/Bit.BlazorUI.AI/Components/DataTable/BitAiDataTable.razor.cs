using System.Runtime.InteropServices;

namespace Bit.BlazorUI;

/// <summary>
/// BitAiDataTable renders a JSON array of objects as a table, one row per object and one column per key.
/// </summary>
/// <remarks>
/// The column set is the union of the keys seen, in the order they first appear. The union matters while streaming:
/// early rows often have fewer fields than later ones, and a table built from the first row alone would drop columns
/// as they appear. A nested object or array is shown as its JSON text, and a missing or null field as an empty cell.
/// <br />
/// While a table streams in, every frame hands it a new element holding everything that has arrived so far. A row whose
/// JSON is what it was the frame before keeps its cells, and is drawn again only along with a row close to it, so a
/// frame costs the rows around the ones it changed or added rather than the whole table.
/// </remarks>
public partial class BitAiDataTable : BitAiComponentBase
{
    private string[] _columns = [];
    private string[] _headers = [];
    private JsonElement[] _rows = [];
    private int _rowCount;
    // What was read of each row, kept from the second build on: most tables are built once, and keep nothing but their
    // elements.
    private Row[]? _kept;
    private BitAiRowRegions? _regions;
    // Moves whenever every row is to be drawn again: the columns, or the classes and styles of the rows, changed.
    private int _epoch;
    private (string?, string?, string?, string?) _rowLook;
    private bool _showAll;
    // The value the table was last built from: it is built again only when Rows is another element.
    private BitAiBuiltFrom _builtFrom;
    private bool _unreadableReported;



    // Whether the scrolling box this view draws has been reported to the page's watch (BitAiScrollStops).
    private BitAiScrollBoxReport _scrollBox;

    [Inject] private IJSRuntime _js { get; set; } = default!;
    [Inject] private IServiceProvider _services { get; set; } = default!;



    /// <summary>
    /// Gets or sets the cascading parameters for the data table component.
    /// </summary>
    /// <remarks>
    /// This property receives its value from an ancestor component via Blazor's cascading parameter mechanism.
    /// <br />
    /// The intended use is to allow shared configuration or settings to be applied to multiple data table components
    /// through the <see cref="BitParams"/> component.
    /// </remarks>
    [CascadingParameter(Name = BitAiDataTableParams.ParamName)]
    public BitAiDataTableParams? CascadingParameters { get; set; }



    /// <summary>
    /// Custom CSS classes for different parts of the data table.
    /// </summary>
    [Parameter, ResetClassBuilder] public BitAiDataTableClassStyles? Classes { get; set; }

    /// <summary>
    /// The most rows the table draws until the user asks for all of them. A table with more rows draws its first
    /// <see cref="MaxRows"/> and a button under them that shows the rest, and cuts the table again. Null (the default), or
    /// a value below 1, draws every row.
    /// </summary>
    [Parameter] public int? MaxRows { get; set; }

    /// <summary>
    /// The JSON array of objects to render. Anything but an array renders an empty table, and an item of the array that
    /// is not an object renders an empty row.
    /// </summary>
    [Parameter] public JsonElement Rows { get; set; }

    /// <summary>
    /// Custom CSS styles for different parts of the data table.
    /// </summary>
    [Parameter, ResetStyleBuilder] public BitAiDataTableClassStyles? Styles { get; set; }



    protected override string RootElementClass => "bit-aidtb";

    protected override void RegisterCssClasses() => ClassBuilder.Register(BuildCssClasses);

    private void BuildCssClasses(BitCssParts parts)
    {
        parts.Add(Classes?.Root);
    }

    protected override void RegisterCssStyles() => StyleBuilder.Register(BuildCssStyle);

    private void BuildCssStyle(BitCssParts parts)
    {
        parts.Add(Styles?.Root);
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);

        // The table is a box its rows scroll in (data-bit-ai-scroll), which takes a tab stop while it has something to scroll.
        await _scrollBox.ReportAsync(_js);
    }

    protected override void OnParametersSet()
    {
        CascadingParameters?.UpdateParameters(this);

        try
        {
            if (_builtFrom.Matches(Rows) is false) Build();
        }
        catch (ObjectDisposedException)
        {
            // Rows of a document disposed of already cannot be read: the table is an empty one rather than an exception
            // out of the render of the page, and the developer is told once.
            Clear();

            if (_unreadableReported is false)
            {
                _unreadableReported = true;
                BitDiagnostics.ReportMisuse(_services, GetType(),
                    "The Rows element belongs to a JsonDocument that has been disposed of. Pass an element that outlives " +
                    "the render, such as one cloned with JsonElement.Clone().");
            }
        }

        var rowLook = (Styles?.Row, Classes?.Row, Styles?.Cell, Classes?.Cell);
        if (rowLook != _rowLook)
        {
            _rowLook = rowLook;
            _epoch++;
        }

        base.OnParametersSet();
    }



    private string _BodyId => $"{_Id}-bdy";

    // How many rows are drawn: all of them, unless MaxRows cuts the table and the user has not asked for the rest.
    private int DrawnRows => IsCut && _showAll is false ? MaxRows!.Value : _rowCount;

    // Whether the table has more rows than MaxRows lets it draw at once, which is when it has the button.
    private bool IsCut => MaxRows is > 0 and var max && _rowCount > max;

    private void ToggleShowAll() => _showAll = _showAll is false;

    private void RenderRows(RenderTreeBuilder builder) => (_regions ??= new(RenderRow)).Render(builder, DrawnRows, _epoch);

    private void Build()
    {
        _builtFrom.Remember(Rows);

        var count = Rows.ValueKind is JsonValueKind.Array ? Rows.GetArrayLength() : 0;
        var columns = _rowCount == 0 && _kept is null ? BuildOnce(count) : BuildAgain(count);
        _rowCount = count;

        if (columns.AsSpan().SequenceEqual(_columns)) return;

        _columns = columns;
        _headers = [.. columns.Select(BitAiStructuredDataView.Humanize)];
        _epoch++;

        // The cells of a kept row are one per column it was built for.
        for (var i = 0; _kept is not null && i < count; i++) _kept[i].Cells = null;
    }

    // The first rows of the table: their elements, and the columns.
    private string[] BuildOnce(int count)
    {
        if (count == 0) return [];

        _rows = new JsonElement[count];

        var columns = new Columns();
        var index = 0;
        foreach (var element in Rows.EnumerateArray())
        {
            _rows[index++] = element;
            columns.Add(KeysOf(element, columns.Last));
        }

        return columns.ToArray();
    }

    // Rows that replace others, as those of a streaming table do on every frame. A row is kept, cells and all, when its
    // JSON is byte for byte that of the row it replaces: the same row, as it is on every frame of a stream but the one it
    // is being written in. The JSON of the row replaced is read from its own document, which its element holds on to.
    private string[] BuildAgain(int count)
    {
        var readable = AreRowsReadable();
        if (_rows.Length < count) Array.Resize(ref _rows, Room(count));
        if (_kept is null || _kept.Length < count) Array.Resize(ref _kept, Room(count));

        var columns = new Columns();
        if (count > 0)
        {
            var index = 0;
            foreach (var element in Rows.EnumerateArray())
            {
                if (readable is false || index >= _rowCount ||
                    JsonMarshal.GetRawUtf8Value(_rows[index]).SequenceEqual(JsonMarshal.GetRawUtf8Value(element)) is false)
                {
                    _kept[index] = default;
                    _regions?.Changed(index);
                }

                _rows[index] = element;
                columns.Add(_kept[index].Keys ??= KeysOf(element, columns.Last));
                index++;
            }
        }

        // The elements past the last row would hold on to the document of a table that was longer.
        if (count < _rowCount)
        {
            Array.Clear(_rows, count, _rowCount - count);
            Array.Clear(_kept, count, _rowCount - count);
        }

        return columns.ToArray();
    }

    // Whether the rows the table was last built from can still be compared with: their document may have been disposed of
    // since, and every row is taken for changed then.
    private bool AreRowsReadable()
    {
        if (_rowCount == 0) return false;

        try
        {
            return _rows[0].ValueKind is not JsonValueKind.Undefined;
        }
        catch (ObjectDisposedException)
        {
            return false;
        }
    }

    // The length of an array for so many, with some to grow into: the next frame most often brings more.
    private static int Room(int count) => count + count / 2;

    // An empty table, built from nothing.
    private void Clear()
    {
        _builtFrom = default;
        _rows = [];
        _rowCount = 0;
        _kept = null;
        _columns = [];
        _headers = [];
    }

    // The keys of a row, each once: the very array of the row before it when they are the same, as they are for most rows
    // of most tables.
    private static string[] KeysOf(JsonElement row, string[] before)
    {
        if (row.ValueKind is not JsonValueKind.Object) return [];

        var same = 0;
        foreach (var property in row.EnumerateObject())
        {
            if (same == before.Length || property.NameEquals(before[same]) is false)
            {
                same = -1;
                break;
            }

            same++;
        }

        if (same == before.Length) return before;

        var names = new HashSet<string>(StringComparer.Ordinal);
        var keys = new List<string>();
        foreach (var property in row.EnumerateObject())
        {
            if (names.Add(property.Name)) keys.Add(property.Name);
        }

        return [.. keys];
    }

    // A cell of a row. The rows of a streaming table are drawn again along with a row close to them, so their cells are
    // read once per row and set of columns; a table built once keeps none, as its rows are drawn once.
    private string CellOf(int index, int column)
    {
        if (_kept is null) return Cell(_rows[index], _columns[column]);

        var cells = _kept[index].Cells ??= new string?[_columns.Length];

        return cells[column] ??= Cell(_rows[index], _columns[column]);
    }

    private static string Cell(JsonElement row, string column)
    {
        try
        {
            if (row.ValueKind is not JsonValueKind.Object) return string.Empty;
            if (row.TryGetProperty(column, out var value) is false) return string.Empty;

            return value.ValueKind switch
            {
                JsonValueKind.String => value.GetString() ?? string.Empty,
                JsonValueKind.Null or JsonValueKind.Undefined => string.Empty,
                JsonValueKind.Object or JsonValueKind.Array => value.GetRawText(),
                // A number or a boolean as the JSON it was written as: JsonElement.ToString() spells true as "True".
                _ => value.GetRawText(),
            };
        }
        catch (ObjectDisposedException)
        {
            // The document of the rows was disposed of after the table was built from it: its cells are empty.
            return string.Empty;
        }
    }



    // What was read of a row so far: its keys and its cells.
    private struct Row
    {
        public string[]? Keys;
        public string?[]? Cells;
    }

    // The union of the keys of the rows, in the order they first appear: the keys of the first row that has any, when no
    // other row brings one of its own.
    private struct Columns()
    {
        private string[] _first = [];
        private List<string>? _all;
        private HashSet<string>? _names;

        /// <summary>The keys added last.</summary>
        public string[] Last { get; private set; } = [];

        public void Add(string[] keys)
        {
            if (keys.Length == 0 || ReferenceEquals(keys, Last)) return;

            Last = keys;
            if (_first.Length == 0)
            {
                _first = keys;
                return;
            }

            _names ??= new(_first, StringComparer.Ordinal);
            foreach (var key in keys)
            {
                if (_names.Add(key)) (_all ??= [.. _first]).Add(key);
            }
        }

        public readonly string[] ToArray() => _all is null ? _first : [.. _all];
    }
}
