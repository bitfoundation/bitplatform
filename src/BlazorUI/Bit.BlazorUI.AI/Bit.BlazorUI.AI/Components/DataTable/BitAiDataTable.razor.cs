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
/// JSON is what it was the frame before keeps its cells and is not drawn again, so a frame costs the rows it changed or
/// added rather than the whole table.
/// </remarks>
public partial class BitAiDataTable : BitAiComponentBase
{
    private List<string> _columns = [];
    private List<string> _nextColumns = [];
    private readonly HashSet<string> _columnNames = new(StringComparer.Ordinal);
    private string[] _headers = [];
    private List<Row> _rows = [];
    private List<Row> _nextRows = [];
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
    private int DrawnRows => IsCut && _showAll is false ? MaxRows!.Value : _rows.Count;

    // Whether the table has more rows than MaxRows lets it draw at once, which is when it has the button.
    private bool IsCut => MaxRows is > 0 and var max && _rows.Count > max;

    private void ToggleShowAll() => _showAll = _showAll is false;

    private void RenderRows(RenderTreeBuilder builder)
    {
        for (var i = 0; i < DrawnRows; i++)
        {
            var row = _rows[i];

            builder.OpenComponent<BitAiKeyedRegion>(0);
            builder.AddComponentParameter(1, nameof(BitAiKeyedRegion.ChildContent), row.Content);
            builder.AddComponentParameter(2, nameof(BitAiKeyedRegion.Epoch), _epoch);
            builder.AddComponentParameter(3, nameof(BitAiKeyedRegion.Item), row);
            builder.CloseComponent();
        }
    }

    private void Build()
    {
        _builtFrom.Remember(Rows);

        // A row is kept, cells and all, when its JSON is byte for byte what the row at its place was built from: the same
        // row, as it is on every frame of a stream but the one it is being written in. Its element is swapped for the one
        // of the new document, the old one may be disposed of.
        var previous = _rows;
        var rows = _nextRows;
        rows.Clear();

        if (Rows.ValueKind is JsonValueKind.Array)
        {
            foreach (var element in Rows.EnumerateArray())
            {
                var index = rows.Count;
                var raw = JsonMarshal.GetRawUtf8Value(element);

                if (index < previous.Count && previous[index].Raw.AsSpan().SequenceEqual(raw))
                {
                    var kept = previous[index];
                    kept.Element = element;
                    rows.Add(kept);
                }
                else
                {
                    rows.Add(new Row(this, raw.ToArray(), KeysOf(element), element));
                }
            }
        }

        _nextRows = previous;
        _rows = rows;

        var columns = _nextColumns;
        columns.Clear();
        _columnNames.Clear();
        foreach (var row in rows)
        {
            foreach (var key in row.Keys)
            {
                if (_columnNames.Add(key)) columns.Add(key);
            }
        }

        if (columns.SequenceEqual(_columns)) return;

        _nextColumns = _columns;
        _columns = columns;
        _headers = [.. columns.Select(BitAiStructuredDataView.Humanize)];
        _epoch++;

        // The cells of a kept row are one per column it was built for.
        foreach (var row in rows) row.Cells = null;
    }

    // An empty table, built from nothing.
    private void Clear()
    {
        _builtFrom = default;
        _rows.Clear();
        _nextRows.Clear();
        _columns.Clear();
        _nextColumns.Clear();
        _columnNames.Clear();
        _headers = [];
    }

    private static string[] KeysOf(JsonElement row)
    {
        if (row.ValueKind is not JsonValueKind.Object) return [];

        var keys = new List<string>();
        foreach (var property in row.EnumerateObject()) keys.Add(property.Name);

        return [.. keys];
    }

    // The cells of a row, one per column, read once per row and set of columns rather than on every render.
    private string[] CellsOf(Row row)
    {
        if (row.Cells is { } cells) return cells;

        cells = new string[_columns.Count];
        for (var i = 0; i < cells.Length; i++) cells[i] = Cell(row.Element, _columns[i]);

        return row.Cells = cells;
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



    // A row as it was built: the JSON it was read from (a copy, which outlives the document), its keys, its element in
    // the document the table was built from last, and its cells once drawn. The region it is drawn in compares it by
    // reference, so a row kept from the frame before is not drawn again.
    private sealed class Row(BitAiDataTable table, byte[] raw, string[] keys, JsonElement element)
    {
        public byte[] Raw { get; } = raw;

        public string[] Keys { get; } = keys;

        public JsonElement Element { get; set; } = element;

        public string[]? Cells { get; set; }

        // The content of the row's region, made once: it reads the cells and the classes when it is drawn.
        public RenderFragment Content => field ??= table.RowContent(this);
    }
}
