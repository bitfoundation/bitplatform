namespace Bit.BlazorUI.Demo.Client.Core.Pages.Components.Extras.Dashboard;

public partial class BitDashboardDemo
{
    private const string Registry = @"
private static readonly BitDashboardWidgetKind[] kinds =
[
    new() { Key = ""revenue"", Title = ""Revenue"", Description = ""The money taken this month."", IconName = BitIconName.Money, Columns = 2, Template = w => b => b.AddContent(0, ""$48,200 this month"") },
    new() { Key = ""orders"", Title = ""Orders"", Description = ""How many orders came in."", IconName = BitIconName.ShoppingCart, Template = w => b => b.AddContent(0, ""1,284 orders"") },
    new() { Key = ""visitors"", Title = ""Visitors"", Description = ""Who visited the store."", IconName = BitIconName.People, Rows = 2, Template = w => b => b.AddContent(0, ""32,904 visitors"") },
    new() { Key = ""tasks"", Title = ""Tasks"", Description = ""The tasks still open."", IconName = BitIconName.TaskList, Limits = new() { MaxColumns = 2, MaxRows = 1 }, Template = w => b => b.AddContent(0, ""7 open tasks"") },
];

// Two widgets of one kind are two instances: Orders and Returns.
private static List<BitDashboardWidget> Widgets() =>
[
    new() { Id = ""w1"", Kind = ""revenue"" },
    new() { Id = ""w2"", Kind = ""orders"" },
    new() { Id = ""w3"", Kind = ""visitors"" },
    new() { Id = ""w4"", Kind = ""tasks"" },
    new() { Id = ""w5"", Kind = ""orders"", Title = ""Returns"" },
];";

    private readonly string example1RazorCode = @"
<BitDashboard @bind-Widgets=""basicWidgets"" Kinds=""kinds"" EditToggle />";
    private readonly string example1CsharpCode = Registry + @"

private IList<BitDashboardWidget> basicWidgets = Widgets();";

    private readonly string example2RazorCode = @"
<BitDashboard @bind-Widgets=""templateWidgets"" Kinds=""kinds"" EditToggle HeadingLevel=""4"">
    <WidgetActionsTemplate Context=""widget"">
        <BitButton Variant=""BitVariant.Text"" Size=""BitSize.Small"" OnClick=""() => Refresh(widget)"">Refresh</BitButton>
    </WidgetActionsTemplate>
</BitDashboard>
<div>Last refreshed: @lastRefreshed</div>";
    private readonly string example2CsharpCode = Registry + @"

private IList<BitDashboardWidget> templateWidgets = Widgets();
private string lastRefreshed = ""none yet"";

private void Refresh(BitDashboardWidget widget) => lastRefreshed = $""{widget.Title ?? widget.Kind} ({widget.Id})"";";

    private readonly string example3RazorCode = @"
<BitToggle @bind-Value=""editing"" Label=""Customize the dashboard"" />
<BitDashboard @bind-Widgets=""eventWidgets""
              @bind-Editing=""editing""
              Kinds=""kinds""
              OnWidgetMove=""HandleWidgetMove""
              OnWidgetResize=""HandleWidgetResize"" />
<div>Last change: @lastChange</div>";
    private readonly string example3CsharpCode = Registry + @"

private IList<BitDashboardWidget> eventWidgets = Widgets();
private bool editing;
private string lastChange = ""none yet"";

private void HandleWidgetMove(BitTileLayoutMoveEventArgs<BitDashboardWidget> e) => lastChange = $""{e.Item.Id} moved to #{e.NewIndex + 1}"";

private void HandleWidgetResize(BitTileLayoutResizeEventArgs<BitDashboardWidget> e) => lastChange = $""{e.Item.Id} is {e.NewColumnSpan}x{e.NewRowSpan}"";";

    private readonly string example4RazorCode = @"
<BitDashboard @bind-Widgets=""unknownWidgets"" Kinds=""kinds"" EditToggle>
    <UnknownTemplate Context=""widget"">This widget (@widget.Kind) is no longer available.</UnknownTemplate>
</BitDashboard>";
    private readonly string example4CsharpCode = Registry + @"

private IList<BitDashboardWidget> unknownWidgets = [.. Widgets().Take(3), new() { Id = ""w9"", Kind = ""weather"", Title = ""Weather"" }];";

    private readonly string example5RazorCode = @"
<BitDashboard @bind-Widgets=""columnWidgets"" Kinds=""kinds"" EditToggle Columns=""6"" Dense />";
    private readonly string example5CsharpCode = Registry + @"

private IList<BitDashboardWidget> columnWidgets = Widgets();";

    private readonly string example6RazorCode = @"
<BitDashboard Widgets=""emptyWidgets"" Kinds=""kinds"" EmptyText=""No widgets yet"" />";
    private readonly string example6CsharpCode = Registry + @"

private readonly IList<BitDashboardWidget> emptyWidgets = [];";

    private readonly string example7RazorCode = @"
<BitDashboard Widgets=""disabledWidgets"" Kinds=""kinds"" EditToggle Disabled />";
    private readonly string example7CsharpCode = Registry + @"

private readonly IList<BitDashboardWidget> disabledWidgets = Widgets();";

    private readonly string example8RazorCode = @"
<BitToggle @bind-Value=""catalogEditing"" Label=""Customize"" />
<BitButton Disabled=""@(catalogEditing is false)"" OnClick=""() => catalogOpen = true"">Open the catalog</BitButton>
<BitDashboard @bind-Widgets=""catalogWidgets""
              @bind-Editing=""catalogEditing""
              @bind-CatalogOpen=""catalogOpen""
              Kinds=""kinds""
              NewWidgetId=""NewCatalogWidgetId""
              OnWidgetAdd=""HandleWidgetAdd""
              OnWidgetRemove=""HandleWidgetRemove"" />
<div>Last change: @lastCatalogChange</div>";
    private readonly string example8CsharpCode = Registry + @"

// Visitors starts hidden: the catalog shows it again.
private IList<BitDashboardWidget> catalogWidgets = [.. Widgets().Select(w => { w.Hidden = w.Id == ""w3""; return w; })];
private bool catalogEditing = true;
private bool catalogOpen;
private int addedCount;
private string lastCatalogChange = ""none yet"";

private string NewCatalogWidgetId(BitDashboardWidgetKind kind) => $""{kind.Key}-{++addedCount}"";

private void HandleWidgetAdd(BitDashboardWidgetAddEventArgs e) => lastCatalogChange = $""{e.Widget.Id} added"";

// Revenue stays: its remove is canceled.
private void HandleWidgetRemove(BitDashboardWidgetRemoveEventArgs e)
{
    e.Cancel = e.Widget.Kind == ""revenue"";
    lastCatalogChange = e.Cancel ? $""{e.Widget.Id} cannot be removed"" : $""{e.Widget.Id} removed"";
}";

    private readonly string example9RazorCode = @"
<style>
    .custom-widget {
        border: 1px dashed var(--bit-clr-brd-pri);
    }

    .custom-title {
        text-transform: uppercase;
    }
</style>

<BitDashboard @bind-Widgets=""styleWidgets""
              Kinds=""kinds""
              Style=""--bit-Dashboard-title-color: var(--bit-clr-pri); --bit-TileLayout-row-height: 6rem; --bit-TileLayout-tile-background: var(--bit-clr-pri-light);"" />

<BitDashboard @bind-Widgets=""classWidgets""
              Kinds=""kinds""
              Classes=""@(new() { Widget = ""custom-widget"", Title = ""custom-title"" })"" />";
    private readonly string example9CsharpCode = Registry + @"

private IList<BitDashboardWidget> styleWidgets = Widgets();
private IList<BitDashboardWidget> classWidgets = Widgets();";

    private readonly string example10RazorCode = @"
<div dir=""rtl"">
    <BitDashboard @bind-Widgets=""rtlWidgets"" Kinds=""rtlKinds"" EditToggle Dir=""BitDir.Rtl"" />
</div>";
    private readonly string example10CsharpCode = @"
private static readonly BitDashboardWidgetKind[] rtlKinds =
[
    new() { Key = ""revenue"", Title = ""درآمد"", Columns = 2, Template = w => b => b.AddContent(0, ""۴۸٬۲۰۰ دلار در این ماه"") },
    new() { Key = ""orders"", Title = ""سفارش‌ها"", Template = w => b => b.AddContent(0, ""۱٬۲۸۴ سفارش"") },
    new() { Key = ""visitors"", Title = ""بازدیدکنندگان"", Rows = 2, Template = w => b => b.AddContent(0, ""۳۲٬۹۰۴ بازدیدکننده"") },
];

private IList<BitDashboardWidget> rtlWidgets =
[
    new() { Id = ""w1"", Kind = ""revenue"" },
    new() { Id = ""w2"", Kind = ""orders"" },
    new() { Id = ""w3"", Kind = ""visitors"" },
];";
}