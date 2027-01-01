using Microsoft.AspNetCore.Components;

namespace Bit.BlazorUI.Tests.ComponentAllocations;

/// <summary>
/// A reference for Bit.BlazorUI.Extras: a BitDataGrid of <see cref="GridRows"/> rows by 6 columns and a line BitChart
/// of <see cref="ChartPoints"/> points. The rebuild pass hands every instance the same Items / Data again with a new
/// Class and Style: a parent re-render with the same items, which neither the grid's view nor the chart's scene is computed again for.
/// The other components of the package follow, each with the little it is usually given: the ones showing a collection
/// with <see cref="Instances"/> instances like the first two, the rest with <see cref="SingleInstances"/>.
/// They run only when named (<c>extras</c>, or one of them), and <c>--instances</c> sets another count.
/// </summary>
internal static class ExtrasScenarios
{
    public const int GridRows = 200;

    public const int ChartPoints = 3000;

    public const int Instances = 10;

    /// <summary>The instances of the components that show no collection.</summary>
    public const int SingleInstances = 100;

    public const string Group = "extras";

    private static readonly List<GridRow> Rows = [.. Enumerable.Range(0, GridRows).Select(GridRow.Of)];

    private static readonly RenderFragment Columns = builder =>
    {
        foreach (var field in GridRow.Fields)
        {
            builder.OpenComponent<BitDataGridColumn<GridRow>>(0);
            builder.AddComponentParameter(1, "Field", field);
            builder.CloseComponent();
        }
    };

    private static readonly BitChartData ChartData = new()
    {
        Labels = [.. Enumerable.Range(0, ChartPoints).Select(i => $"P{i}")],
        Datasets =
        [
            new BitChartDataset
            {
                Label = "Bench",
                Data = [.. Enumerable.Range(0, ChartPoints).Select(i => (double?)(Math.Sin(i / 50.0) * 100 + i % 7))],
            },
        ],
    };

    private const string Markdown = """
        ## Bench

        A paragraph with **bold**, *italic*, `code` and [a link](https://example.com).

        - the first item
        - the second one

        | Name | Value |
        |---|---|
        | one | 1 |
        """;

    private static readonly string Code = string.Join('\n', Enumerable.Range(0, 200).Select(i => $"var i{i} = {i}; // a line of code"));

    private static readonly RenderFragment Text = builder => builder.AddContent(0, "Bench");

    private static readonly DateTime Day = new(2026, 1, 15);

    private static readonly List<BitFullCalendarEvent> CalendarEvents =
    [
        .. Enumerable.Range(0, 200).Select(i => new BitFullCalendarEvent
        {
            Id = $"e{i}",
            Title = $"Event {i}",
            StartDate = new DateTime(2026, 1, 1 + i % 28, 8 + i % 9, 0, 0),
            EndDate = new DateTime(2026, 1, 1 + i % 28, 9 + i % 9, 0, 0),
        }),
    ];

    private static readonly BitResourceTimelineConfig TimelineConfig = new()
    {
        StartDate = new DateTimeOffset(Day, TimeSpan.Zero),
        EndDate = new DateTimeOffset(Day.AddDays(14), TimeSpan.Zero),
        Resources = [.. Enumerable.Range(0, 20).Select(i => new BitResourceTimelineResource { Id = $"r{i}", Name = $"Resource {i}" })],
        Allocations =
        [
            .. Enumerable.Range(0, 200).Select(i => new BitResourceTimelineAllocation
            {
                Id = $"a{i}",
                ResourceId = $"r{i % 20}",
                StartTime = new DateTimeOffset(Day.AddDays(i / 20), TimeSpan.Zero),
                EndTime = new DateTimeOffset(Day.AddDays(i / 20).AddHours(12), TimeSpan.Zero),
            }),
        ],
    };

    private static readonly List<Card> Cards =
        [.. Enumerable.Range(0, 200).Select(i => new Card { Id = i, Title = $"Card {i}", Column = $"c{i % 4}" })];

    private static readonly RenderFragment<Card> CardTemplate = card => builder => builder.AddContent(0, card.Title);

    private static readonly BitInfiniteScrollingItemsProvider<Card> CardsProvider = _ => ValueTask.FromResult<IEnumerable<Card>>(Cards);

    // A folder of a thousand files, in memory and with no latency: every instance lists it as it is first rendered, and the
    // list draws the rows in view of it.
    private static readonly BitFileManagerMemoryProvider Files = CreateFiles();

    private static readonly List<BitListBoxItem<string>> TransferItems =
        [.. Enumerable.Range(0, 200).Select(i => new BitListBoxItem<string> { Text = $"Item {i}", Value = $"v{i}" })];

    private static readonly List<string> TransferValue = ["v5", "v3", "v150"];

    // Ten conditions in three groups, which keep every row of the grid, so a grid with the filter draws what one without does.
    private static readonly List<BitDataGridFilterField> FilterFields = BitDataGridFilterField.From<GridRow>();

    private static readonly BitDataGridFilterGroup Filter = new()
    {
        Children =
        [
            Where("Name", BitDataGridFilterOperator.StartsWith, "product"),
            Where("Price", BitDataGridFilterOperator.GreaterThanOrEqual, 10m),
            Where("Quantity", BitDataGridFilterOperator.Between, new List<object?> { 0, 250 }),
            Where("Id", BitDataGridFilterOperator.LessThan, GridRows),
            new BitDataGridFilterGroup
            {
                Logic = BitDataGridFilterLogic.Or,
                Children =
                [
                    Where("Category", BitDataGridFilterOperator.Contains, "nothing"),
                    Where("Available", BitDataGridFilterOperator.Equals, true),
                    Where("Available", BitDataGridFilterOperator.Equals, false),
                ],
            },
            new BitDataGridFilterGroup
            {
                Logic = BitDataGridFilterLogic.Or,
                Children =
                [
                    Where("Id", BitDataGridFilterOperator.In, new List<object?> { 1, 2, 3 }),
                    Where("Name", BitDataGridFilterOperator.IsEmpty),
                    Where("Category", BitDataGridFilterOperator.IsNotEmpty),
                ],
            },
        ],
    };

    private static readonly List<BitKanbanColumn> KanbanColumns =
        [.. Enumerable.Range(0, 4).Select(i => new BitKanbanColumn { Key = $"c{i}", Title = $"Column {i}" })];

    private static readonly List<BitDashboardWidget> Widgets =
        [.. Enumerable.Range(0, 20).Select(i => new BitDashboardWidget { Id = $"w{i}", Kind = "bench", Title = $"Widget {i}" })];

    private static readonly List<BitDashboardWidgetKind> WidgetKinds = [new BitDashboardWidgetKind { Key = "bench", Title = "Bench" }];

    private static readonly List<BitAccordionListItem> AccordionItems =
        [.. Enumerable.Range(0, 20).Select(i => new BitAccordionListItem { Key = $"k{i}", Title = $"Item {i}" })];

    private static readonly List<BitNavItem> NavItems =
        [.. Enumerable.Range(0, 200).Select(i => new BitNavItem { Text = $"Item {i}", Url = $"/item/{i}" })];

    private static readonly List<BitAvatarGroupItem> Avatars =
        [.. Enumerable.Range(0, 10).Select(i => new BitAvatarGroupItem { Key = $"k{i}", Text = $"Person {i}" })];

    private static readonly List<BitMenuButtonItem> MenuItems =
        [.. Enumerable.Range(0, 10).Select(i => new BitMenuButtonItem { Key = $"k{i}", Text = $"Item {i}" })];

    private static readonly List<BitCommandPaletteCommand> Commands =
        [.. Enumerable.Range(0, 50).Select(i => new BitCommandPaletteCommand { Id = $"cmd{i}", Title = $"Command {i}" })];

    private static readonly List<BitMapMarker> Markers =
        [.. Enumerable.Range(0, 50).Select(i => new BitMapMarker { Id = $"m{i}", Position = new BitMapLatLng(52 + i / 100d, 4 + i / 100d) })];

    private static readonly BitBlockDocument Blocks =
        new([.. Enumerable.Range(0, 50).Select(i => new BitBlock { Id = $"b{i}", Type = "paragraph", Text = $"Block {i}" })]);

    public static IReadOnlyList<Scenario> All { get; } =
    [
        new(typeof(BitDataGrid<GridRow>), [("Items", Rows), ("ChildContent", Columns)])
        {
            Label = $"BitDataGrid[{GridRows}x{GridRow.Fields.Length}]", Group = Group, Instances = Instances, Extras = true,
        },
        new(typeof(BitDataGrid<GridRow>), [("Items", Rows), ("ChildContent", Columns), ("AdvancedFilter", Filter)])
        {
            Label = $"BitDataGrid[{GridRows}x{GridRow.Fields.Length}, advanced filter]", Group = Group, Instances = Instances, Extras = true,
        },
        new(typeof(BitChart), [("Type", BitChartType.Line), ("Data", ChartData)])
        {
            Label = $"BitChart[line {ChartPoints}]", Group = Group, Instances = Instances, Extras = true,
        },

        // collections
        Many<BitFullCalendar>("BitFullCalendar[200 events]", ("Events", CalendarEvents), ("Date", Day)),
        Many<BitResourceTimeline>("BitResourceTimeline[20x200]", ("Config", TimelineConfig)),
        Many<BitKanban<Card>>("BitKanban[4x50]", ("Items", Cards), ("Columns", KanbanColumns), ("ColumnKey", (Func<Card, string>)(c => c.Column)), ("ItemKey", (Func<Card, object>)(c => c.Id)), ("ItemTemplate", CardTemplate)),
        Many<BitSortable<Card>>("BitSortable[200]", ("Items", Cards), ("ItemTemplate", CardTemplate)),
        Many<BitTileLayout<Card>>("BitTileLayout[200]", ("Items", Cards), ("ItemKey", (Func<Card, object>)(c => c.Id)), ("ItemTemplate", CardTemplate)),
        Many<BitDashboard>("BitDashboard[20]", ("Widgets", Widgets), ("Kinds", WidgetKinds)),
        Many<BitVirtualize<Card>>("BitVirtualize[200]", ("Items", Cards), ("ItemTemplate", CardTemplate)),
        Many<BitFileManager>("BitFileManager[1000 items]", ("Provider", Files)),
        Many<BitFileManager>("BitFileManager[1000 items, tiles]", ("Provider", Files), ("View", BitFileManagerView.Tiles)),
        Many<BitFilterBuilder>("BitFilterBuilder[10 conditions]", ("Fields", FilterFields), ("DefaultValue", Filter)),
        Many<BitTransferList<BitListBoxItem<string>, string>>("BitTransferList[200]", ("Items", TransferItems), ("DefaultValue", TransferValue)),
        Many<BitInfiniteScrolling<Card>>("BitInfiniteScrolling[200]", ("ItemsProvider", CardsProvider), ("Preload", true), ("ItemTemplate", CardTemplate)),
        Many<BitAccordionList<BitAccordionListItem>>("BitAccordionList[20]", ("Items", AccordionItems)),
        Many<BitNavPanel<BitNavItem>>("BitNavPanel[200]", ("Items", NavItems)),
        Many<BitAvatarGroup>("BitAvatarGroup[10]", ("Items", Avatars)),
        Many<BitContextMenu<BitMenuButtonItem>>("BitContextMenu[10]", ("ChildContent", Text), ("Items", MenuItems)),
        Many<BitCommandPalette>("BitCommandPalette[50]", ("Commands", Commands)),
        Many<BitMap<BitLeafletMapProvider>>("BitMap[50 markers]", ("Markers", Markers)),

        // editors and viewers
        Many<BitBlockEditor>("BitBlockEditor[50 blocks]", ("DefaultValue", Blocks)),
        Many<BitCodeEditor>("BitCodeEditor[200 lines]", ("Value", Code), ("Language", "csharp")),
        Many<BitDiffViewer>("BitDiffViewer[200 lines]", ("Original", Code), ("Modified", Code.Replace("i5 ", "j5 ", StringComparison.Ordinal))),
        Many<BitMarkdownEditor>("BitMarkdownEditor", ("Value", Markdown)),
        Many<BitMarkdownViewer>("BitMarkdownViewer", ("Markdown", Markdown)),
        Many<BitRichTextEditor>("BitRichTextEditor", ("Value", "<p>Bench</p>")),
        Many<BitPdfViewer>("BitPdfViewer[no file]"),
        Many<BitImageViewer>("BitImageViewer", ("Src", "bench.png")),
        Many<BitVirtualKeyboard>("BitVirtualKeyboard"),

        // the rest
        One<BitCountryPicker>(("Label", "Bench")),
        One<BitPhoneInput>(("Label", "Bench")),
        One<BitTimeZonePicker<string>>(("Label", "Bench")) with { Label = "BitTimeZonePicker" },
        One<BitAccentColorSwitcher>(),
        One<BitThemeSwitcher>(),
        One<BitAppShell>(("ChildContent", Text)),
        One<BitCopyButton>(("Value", "Bench")),
        One<BitCommandPaletteTrigger>(),
        One<BitErrorBoundary>(("ChildContent", Text)),
        One<BitFlag>(("Iso2", "NL")),
        One<BitMessageBox>(("Title", "Bench"), ("Body", "Bench")),
        One<BitNotificationCenter>(),
        One<BitPopConfirm>(("ChildContent", Text), ("Message", "Bench")),
        One<BitTextRotator>(("Items", new[] { "one", "two", "three" })),
        One<BitTextShimmer>(("ChildContent", Text)),
    ];

    private static BitFileManagerMemoryProvider CreateFiles()
    {
        var files = new BitFileManagerMemoryProvider();
        for (var i = 0; i < 1000; i++) files.AddFile($"file{i}.txt", i * 100L);
        return files;
    }

    private static BitDataGridFilterDescriptor Where(string field, BitDataGridFilterOperator op, object? value = null)
        => new() { ColumnId = field, Operator = op, Value = value };

    private static Scenario Many<T>(string label, params (string Name, object? Value)[] parameters) where T : IComponent
        => new(typeof(T), parameters) { Label = label, Group = Group, Instances = Instances, Extras = true };

    private static Scenario One<T>(params (string Name, object? Value)[] parameters) where T : IComponent
        => new(typeof(T), parameters) { Group = Group, Instances = SingleInstances, Extras = true };

    public sealed class Card
    {
        public int Id { get; set; }
        public string Title { get; set; } = "";
        public string Column { get; set; } = "";
    }

    public sealed class GridRow
    {
        public static readonly string[] Fields = ["Id", "Name", "Category", "Price", "Quantity", "Available"];

        public int Id { get; set; }
        public string Name { get; set; } = "";
        public string Category { get; set; } = "";
        public decimal Price { get; set; }
        public int Quantity { get; set; }
        public bool Available { get; set; }

        public static GridRow Of(int i) => new()
        {
            Id = i,
            Name = $"Product {i}",
            Category = $"Category {i % 12}",
            Price = 10m + (i % 97),
            Quantity = i * 3 % 250,
            Available = i % 3 != 0,
        };
    }
}
