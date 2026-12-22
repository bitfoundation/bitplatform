using Microsoft.AspNetCore.Components;

namespace Bit.BlazorUI.Tests.ComponentAllocations;

/// <summary>
/// A reference for Bit.BlazorUI.Extras (docs/plans/Performance, phase 0): a BitDataGrid of <see cref="GridRows"/> rows
/// by 6 columns and a line BitChart of <see cref="ChartPoints"/> points. The rebuild pass hands every instance the same
/// Items / Data again with a new Class and Style: for the grid a parent re-render with the same items (X1.1, X1.4), for
/// the chart a recompute of the whole scene (X2.1). They run only when named (<c>extras</c>, or one of them), with
/// <see cref="Instances"/> instances unless <c>--instances</c> says otherwise.
/// </summary>
internal static class ExtrasScenarios
{
    public const int GridRows = 200;

    public const int ChartPoints = 3000;

    public const int Instances = 10;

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

    public static IReadOnlyList<Scenario> All { get; } =
    [
        new(typeof(BitDataGrid<GridRow>), [("Items", Rows), ("ChildContent", Columns)])
        {
            Label = $"BitDataGrid[{GridRows}x{GridRow.Fields.Length}]", Group = Group, Instances = Instances, Extras = true,
        },
        new(typeof(BitChart), [("Type", BitChartType.Line), ("Data", ChartData)])
        {
            Label = $"BitChart[line {ChartPoints}]", Group = Group, Instances = Instances, Extras = true,
        },
    ];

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
