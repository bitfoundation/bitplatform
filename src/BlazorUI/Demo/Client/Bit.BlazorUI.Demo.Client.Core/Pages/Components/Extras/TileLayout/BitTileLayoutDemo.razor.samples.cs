namespace Bit.BlazorUI.Demo.Client.Core.Pages.Components.Extras.TileLayout;

public partial class BitTileLayoutDemo
{
    private const string TileModel = @"
public class DashboardTile
{
    public int Id { get; set; }
    public string Title { get; set; } = """";
    public string Text { get; set; } = """";
    public string Icon { get; set; } = BitIconName.Tiles;
    public int Columns { get; set; } = 1;
    public int Rows { get; set; } = 1;
    public int Clicks { get; set; }
}

private static List<DashboardTile> Tiles() =>
[
    new() { Id = 1, Title = ""Revenue"", Text = ""$48,200 this month"", Icon = BitIconName.Money, Columns = 2 },
    new() { Id = 2, Title = ""Orders"", Text = ""1,284 orders"", Icon = BitIconName.ShoppingCart },
    new() { Id = 3, Title = ""Visitors"", Text = ""32,904 visitors"", Icon = BitIconName.People, Rows = 2 },
    new() { Id = 4, Title = ""Tasks"", Text = ""7 open tasks"", Icon = BitIconName.TaskManager },
    new() { Id = 5, Title = ""Messages"", Text = ""3 unread"", Icon = BitIconName.Mail },
    new() { Id = 6, Title = ""Activity"", Text = ""The last week, day by day"", Icon = BitIconName.Chart, Columns = 3 },
];";

    private readonly string example1RazorCode = @"
<BitTileLayout @bind-Items=""basicTiles""
               ItemLabel=""t => t.Title""
               ColumnSpan=""t => t.Columns""
               RowSpan=""t => t.Rows"">
    <ItemTemplate Context=""tile"">@tile.Text</ItemTemplate>
</BitTileLayout>";
    private readonly string example1CsharpCode = TileModel + @"

private IList<DashboardTile> basicTiles = Tiles();";

    private readonly string example2RazorCode = @"
<style>
    .header {
        gap: 0.5rem;
        display: flex;
        align-items: center;
    }

    .content {
        gap: 0.5rem;
        display: flex;
        align-items: flex-start;
        flex-direction: column;
    }
</style>

<BitTileLayout @bind-Items=""templateTiles""
               ItemLabel=""t => t.Title""
               ColumnSpan=""t => t.Columns""
               RowSpan=""t => t.Rows"">
    <HeaderTemplate Context=""tile"">
        <div class=""header"">
            <BitIcon IconName=""@tile.Icon"" Size=""BitSize.Small"" />
            <b>@tile.Title</b>
        </div>
    </HeaderTemplate>
    <ItemTemplate Context=""tile"">
        <div class=""content"">
            <span>@tile.Text</span>
            <BitButton Variant=""BitVariant.Outline"" Size=""BitSize.Small"" OnClick=""() => tile.Clicks++"">Clicked @tile.Clicks times</BitButton>
        </div>
    </ItemTemplate>
</BitTileLayout>";
    private readonly string example2CsharpCode = TileModel + @"

private IList<DashboardTile> templateTiles = Tiles();";

    private readonly string example3RazorCode = @"
<BitTileLayout TItem=""DashboardTile""
               @bind-Items=""eventTiles""
               ItemLabel=""t => t.Title""
               ColumnSpan=""t => t.Columns""
               RowSpan=""t => t.Rows""
               OnMove=""HandleMove"">
    <ItemTemplate Context=""tile"">@tile.Text</ItemTemplate>
</BitTileLayout>
<div>Last move: @lastMove</div>";
    private readonly string example3CsharpCode = TileModel + @"

private IList<DashboardTile> eventTiles = Tiles();
private string lastMove = ""none yet"";

private void HandleMove(BitTileLayoutMoveEventArgs<DashboardTile> e)
{
    lastMove = $""{e.Item.Title}: #{e.OldIndex + 1} to #{e.NewIndex + 1} ({e.Input})"";
}";

    private readonly string example4RazorCode = @"
<BitTileLayout TItem=""DashboardTile""
               @bind-Items=""resizeTiles""
               ItemLabel=""t => t.Title""
               ColumnSpan=""t => t.Columns""
               RowSpan=""t => t.Rows""
               Resizable
               SetSpans=""(t, columns, rows) => { t.Columns = columns; t.Rows = rows; }""
               SpanLimits=""t => spanLimits""
               OnResize=""HandleResize"">
    <ItemTemplate Context=""tile"">@tile.Text</ItemTemplate>
</BitTileLayout>
<div>Last resize: @lastResize</div>";
    private readonly string example4CsharpCode = TileModel + @"

private IList<DashboardTile> resizeTiles = Tiles();
private static readonly BitTileLayoutSpanLimits spanLimits = new() { MaxColumns = 3, MaxRows = 2 };
private string lastResize = ""none yet"";

private void HandleResize(BitTileLayoutResizeEventArgs<DashboardTile> e)
{
    lastResize = $""{e.Item.Title}: {e.OldColumnSpan}x{e.OldRowSpan} to {e.NewColumnSpan}x{e.NewRowSpan} ({e.Input})"";
}";
    private readonly string example5RazorCode = @"
<BitTileLayout @bind-Items=""columnTiles""
               ItemLabel=""t => t.Title""
               ColumnSpan=""t => t.Columns""
               RowSpan=""t => t.Rows""
               Columns=""2"">
    <ItemTemplate Context=""tile"">@tile.Text</ItemTemplate>
</BitTileLayout>";
    private readonly string example5CsharpCode = TileModel + @"

private IList<DashboardTile> columnTiles = Tiles();";

    private readonly string example6RazorCode = @"
<BitTileLayout @bind-Items=""denseTiles""
               ItemLabel=""t => t.Title""
               ColumnSpan=""t => t.Columns""
               RowSpan=""t => t.Rows""
               Dense>
    <ItemTemplate Context=""tile"">@tile.Text</ItemTemplate>
</BitTileLayout>";
    private readonly string example6CsharpCode = TileModel + @"

private IList<DashboardTile> denseTiles = Tiles();";

    private readonly string example7RazorCode = @"
<BitTileLayout Items=""fixedTiles""
               ItemLabel=""t => t.Title""
               ColumnSpan=""t => t.Columns""
               RowSpan=""t => t.Rows""
               Reorderable=""false"">
    <ItemTemplate Context=""tile"">@tile.Text</ItemTemplate>
</BitTileLayout>";
    private readonly string example7CsharpCode = TileModel + @"

private readonly IList<DashboardTile> fixedTiles = Tiles();";

    private readonly string example8RazorCode = @"
<BitTileLayout Items=""emptyTiles""
               ItemLabel=""t => t.Title""
               EmptyText=""No tiles yet"" />";
    private readonly string example8CsharpCode = TileModel + @"

private readonly IList<DashboardTile> emptyTiles = [];";

    private readonly string example9RazorCode = @"
<BitTileLayout Items=""disabledTiles""
               ItemLabel=""t => t.Title""
               ColumnSpan=""t => t.Columns""
               RowSpan=""t => t.Rows""
               Disabled>
    <ItemTemplate Context=""tile"">@tile.Text</ItemTemplate>
</BitTileLayout>";
    private readonly string example9CsharpCode = TileModel + @"

private readonly IList<DashboardTile> disabledTiles = Tiles();";

    private readonly string example10RazorCode = @"
<BitParams Parameters=""layoutParams"">
    <BitTileLayout @bind-Items=""paramsFirst""
                   ItemLabel=""t => t.Title""
                   ColumnSpan=""t => t.Columns""
                   RowSpan=""t => t.Rows""
                   SetSpans=""(t, columns, rows) => { t.Columns = columns; t.Rows = rows; }"">
        <ItemTemplate Context=""tile"">@tile.Text</ItemTemplate>
    </BitTileLayout>
    <br />
    <BitTileLayout @bind-Items=""paramsSecond""
                   ItemLabel=""t => t.Title""
                   ColumnSpan=""t => t.Columns""
                   RowSpan=""t => t.Rows""
                   SetSpans=""(t, columns, rows) => { t.Columns = columns; t.Rows = rows; }""
                   Columns=""6"">
        <ItemTemplate Context=""tile"">@tile.Text</ItemTemplate>
    </BitTileLayout>
</BitParams>";
    private readonly string example10CsharpCode = TileModel + @"

private readonly BitTileLayoutParams[] layoutParams =
[
    new() { Columns = 3, Resizable = true }
];

private IList<DashboardTile> paramsFirst = Tiles();
private IList<DashboardTile> paramsSecond = Tiles();";

    private readonly string example11RazorCode = @"
<style>
    .custom-tile {
        border: 1px dashed var(--bit-clr-brd-pri);
    }

    .custom-header {
        background-color: var(--bit-clr-bg-sec);
    }
</style>

<BitTileLayout @bind-Items=""styleTiles""
               ItemLabel=""t => t.Title""
               ColumnSpan=""t => t.Columns""
               RowSpan=""t => t.Rows""
               Style=""--bit-TileLayout-row-height: 8rem; --bit-TileLayout-gap: 0.5rem; --bit-TileLayout-tile-background: var(--bit-clr-pri-light);""
               Styles=""@(new() { Title = ""color: var(--bit-clr-pri-fg); text-transform: uppercase;"" })"">
    <ItemTemplate Context=""tile"">@tile.Text</ItemTemplate>
</BitTileLayout>

<BitTileLayout @bind-Items=""classTiles""
               ItemLabel=""t => t.Title""
               ColumnSpan=""t => t.Columns""
               RowSpan=""t => t.Rows""
               Classes=""@(new() { Tile = ""custom-tile"", Header = ""custom-header"" })"">
    <ItemTemplate Context=""tile"">@tile.Text</ItemTemplate>
</BitTileLayout>";
    private readonly string example11CsharpCode = TileModel + @"

private IList<DashboardTile> styleTiles = Tiles();
private IList<DashboardTile> classTiles = Tiles();";

    private readonly string example12RazorCode = @"
<div dir=""rtl"">
    <BitTileLayout @bind-Items=""rtlTiles""
                   ItemLabel=""t => t.Title""
                   ColumnSpan=""t => t.Columns""
                   RowSpan=""t => t.Rows""
                   Dir=""BitDir.Rtl"">
        <ItemTemplate Context=""tile"">@tile.Text</ItemTemplate>
    </BitTileLayout>
</div>";
    private readonly string example12CsharpCode = @"
public class DashboardTile
{
    public int Id { get; set; }
    public string Title { get; set; } = """";
    public string Text { get; set; } = """";
    public int Columns { get; set; } = 1;
    public int Rows { get; set; } = 1;
}

private IList<DashboardTile> rtlTiles =
[
    new() { Id = 1, Title = ""درآمد"", Text = ""۴۸٬۲۰۰ دلار در این ماه"", Columns = 2 },
    new() { Id = 2, Title = ""سفارش‌ها"", Text = ""۱٬۲۸۴ سفارش"" },
    new() { Id = 3, Title = ""بازدیدکنندگان"", Text = ""۳۲٬۹۰۴ بازدید"", Rows = 2 },
    new() { Id = 4, Title = ""کارها"", Text = ""۷ کار باز"" },
];";
}