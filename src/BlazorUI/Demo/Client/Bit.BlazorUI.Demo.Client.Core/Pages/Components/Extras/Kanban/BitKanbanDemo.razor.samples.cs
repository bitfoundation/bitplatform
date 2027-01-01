namespace Bit.BlazorUI.Demo.Client.Core.Pages.Components.Extras.Kanban;

public partial class BitKanbanDemo
{
    private const string TaskModel = @"
public class KanbanTask
{
    public int Id { get; set; }
    public string Title { get; set; } = """";
    public string Status { get; set; } = """";
    public string Tag { get; set; } = """";
}

private static readonly BitKanbanColumn[] columns =
[
    new() { Key = ""todo"", Title = ""To do"" },
    new() { Key = ""doing"", Title = ""In progress"" },
    new() { Key = ""done"", Title = ""Done"" },
];

private static List<KanbanTask> Tasks() =>
[
    new() { Id = 1, Title = ""Write the spec"", Status = ""done"", Tag = ""Docs"" },
    new() { Id = 2, Title = ""Design the columns"", Status = ""doing"", Tag = ""Design"" },
    new() { Id = 3, Title = ""Build the board"", Status = ""doing"", Tag = ""Code"" },
    new() { Id = 4, Title = ""Test every engine"", Status = ""todo"", Tag = ""Test"" },
    new() { Id = 5, Title = ""Write the demo page"", Status = ""todo"", Tag = ""Docs"" },
];";

    private readonly string example1RazorCode = @"
<BitKanban @bind-Items=""basicTasks""
           Columns=""columns""
           ColumnKey=""t => t.Status""
           SetColumnKey=""(t, status) => t.Status = status""
           ItemLabel=""t => t.Title"" />";
    private readonly string example1CsharpCode = TaskModel + @"

private IList<KanbanTask> basicTasks = Tasks();";

    private readonly string example2RazorCode = @"
<style>
    .card {
        gap: 0.5rem;
        display: flex;
        align-items: center;
        justify-content: space-between;
    }

    .header {
        gap: 0.5rem;
        display: flex;
        align-items: center;
    }
</style>

<BitKanban @bind-Items=""templateTasks""
           Columns=""columns""
           ColumnKey=""t => t.Status""
           SetColumnKey=""(t, status) => t.Status = status""
           ItemLabel=""t => t.Title"">
    <ItemTemplate Context=""task"">
        <div class=""card"">
            <span>@task.Title</span>
            <BitTag Text=""@task.Tag"" Variant=""BitVariant.Outline"" Size=""BitSize.Small"" />
        </div>
    </ItemTemplate>
    <ColumnHeaderTemplate Context=""column"">
        <div class=""header"">
            <b>@column.Title</b>
            <BitBadge Content=""@templateTasks.Count(t => t.Status == column.Key)"" Size=""BitSize.Small"" />
        </div>
    </ColumnHeaderTemplate>
    <ColumnFooterTemplate Context=""column"">
        <BitButton Variant=""BitVariant.Text"" IconName=""@BitIconName.Add"" OnClick=""() => AddTask(column.Key)"">Add a card</BitButton>
    </ColumnFooterTemplate>
</BitKanban>";
    private readonly string example2CsharpCode = TaskModel + @"

private IList<KanbanTask> templateTasks = Tasks();

private void AddTask(string status)
{
    var id = templateTasks.Count == 0 ? 1 : templateTasks.Max(t => t.Id) + 1;
    templateTasks.Add(new() { Id = id, Title = $""New card {id}"", Status = status, Tag = ""New"" });
}";

    private readonly string example3RazorCode = @"
<BitKanban TItem=""KanbanTask""
           @bind-Items=""eventTasks""
           Columns=""columns""
           ColumnKey=""t => t.Status""
           ItemLabel=""t => t.Title""
           OnMove=""HandleMove"" />
<div>Last move: @lastMove</div>";
    private readonly string example3CsharpCode = TaskModel + @"

private IList<KanbanTask> eventTasks = Tasks();
private string lastMove = ""none yet"";

private void HandleMove(BitKanbanMoveEventArgs<KanbanTask> e)
{
    e.Item.Status = e.ToColumn;
    lastMove = $""{e.Item.Title}: {e.FromColumn} #{e.OldIndex + 1} to {e.ToColumn} #{e.NewIndex + 1} ({e.Input})"";
}";

    private readonly string example4RazorCode = @"
<BitKanban @bind-Items=""selectionTasks""
           @bind-SelectedItems=""selectedTasks""
           Columns=""columns""
           ColumnKey=""t => t.Status""
           SetColumnKey=""(t, status) => t.Status = status""
           ItemLabel=""t => t.Title""
           MultiDrag />
<div>Selected: @string.Join("", "", selectedTasks.Select(t => t.Title))</div>";
    private readonly string example4CsharpCode = TaskModel + @"

private IList<KanbanTask> selectionTasks = Tasks();
private IReadOnlyCollection<KanbanTask> selectedTasks = [];";

    private readonly string example5RazorCode = @"
<BitKanban @bind-Items=""wipTasks""
           Columns=""wipColumns""
           ColumnKey=""t => t.Status""
           SetColumnKey=""(t, status) => t.Status = status""
           ItemLabel=""t => t.Title"" />

<BitKanban @bind-Items=""strictTasks""
           Columns=""wipColumns""
           ColumnKey=""t => t.Status""
           SetColumnKey=""(t, status) => t.Status = status""
           ItemLabel=""t => t.Title""
           StrictWipLimits />";
    private readonly string example5CsharpCode = TaskModel + @"

private static readonly BitKanbanColumn[] wipColumns =
[
    new() { Key = ""todo"", Title = ""To do"" },
    new() { Key = ""doing"", Title = ""In progress"", WipLimit = 2 },
    new() { Key = ""done"", Title = ""Done"" },
];

private IList<KanbanTask> wipTasks = Tasks();
private IList<KanbanTask> strictTasks = Tasks();";

    private readonly string example6RazorCode = @"
<BitKanban @bind-Items=""columnTasks""
           @bind-Columns=""movableColumns""
           ColumnKey=""t => t.Status""
           SetColumnKey=""(t, status) => t.Status = status""
           ItemLabel=""t => t.Title""
           ReorderColumns
           Collapsible />
<div>Order: @string.Join("", "", movableColumns.Select(c => c.Title))</div>";
    private readonly string example6CsharpCode = TaskModel + @"

private IList<KanbanTask> columnTasks = Tasks();
private IEnumerable<BitKanbanColumn> movableColumns =
[
    new() { Key = ""todo"", Title = ""To do"" },
    new() { Key = ""doing"", Title = ""In progress"" },
    new() { Key = ""done"", Title = ""Done"", Collapsed = true },
];";

    private readonly string example7RazorCode = @"
<BitKanban @bind-Items=""laneTasks""
           Columns=""laneColumns""
           ColumnKey=""t => t.Status""
           SetColumnKey=""(t, status) => t.Status = status""
           Swimlanes=""swimlanes""
           SwimlaneKey=""t => t.Tag""
           SetSwimlaneKey=""(t, tag) => t.Tag = tag""
           ItemLabel=""t => t.Title""
           Collapsible />";
    private readonly string example7CsharpCode = TaskModel + @"

private IList<KanbanTask> laneTasks = Tasks();
private readonly BitKanbanColumn[] laneColumns =
[
    new() { Key = ""todo"", Title = ""To do"" },
    new() { Key = ""doing"", Title = ""In progress"" },
    new() { Key = ""done"", Title = ""Done"" },
];
private readonly BitKanbanSwimlane[] swimlanes =
[
    new() { Key = ""Docs"" },
    new() { Key = ""Design"" },
    new() { Key = ""Code"" },
    new() { Key = ""Test"", Collapsed = true },
];";

    private readonly string example8RazorCode = @"
<BitKanban @ref=""stateBoard""
           @bind-Items=""filterTasks""
           Columns=""filterColumns""
           ColumnKey=""t => t.Status""
           SetColumnKey=""(t, status) => t.Status = status""
           ItemLabel=""t => t.Title""
           Filter=""ShowsCard""
           ShowSearchBox
           ReorderColumns
           Collapsible />

<BitCheckbox @bind-Value=""onlyDocs"" Label=""Only the Docs cards"" />

<BitButton OnClick=""() => savedState = stateBoard.GetState()"">Save the state</BitButton>
<BitButton Disabled=""savedState is null"" OnClick=""() => stateBoard.ApplyStateAsync(savedState!)"">Restore it</BitButton>
<div>Saved: @(savedState is null ? ""nothing yet"" : $""{string.Join("", "", savedState.ColumnOrder)}; search \""{savedState.SearchText}\"""")</div>";
    private readonly string example8CsharpCode = TaskModel + @"

private BitKanban<KanbanTask> stateBoard = default!;
private IList<KanbanTask> filterTasks = Tasks();
private readonly BitKanbanColumn[] filterColumns =
[
    new() { Key = ""todo"", Title = ""To do"" },
    new() { Key = ""doing"", Title = ""In progress"" },
    new() { Key = ""done"", Title = ""Done"" },
];
private bool onlyDocs;
private BitKanbanState? savedState;

private bool ShowsCard(KanbanTask task) => onlyDocs is false || task.Tag == ""Docs"";";

    private readonly string example9RazorCode = @"
<BitKanban @bind-Items=""largeTasks""
           Columns=""columns""
           ColumnKey=""t => t.Status""
           SetColumnKey=""(t, status) => t.Status = status""
           ItemLabel=""t => t.Title""
           ItemsPerColumn=""5"" />";
    private readonly string example9CsharpCode = TaskModel + @"

private static readonly string[] statuses = [""todo"", ""doing"", ""done""];

// Sixty cards, dealt to the columns in turn.
private IList<KanbanTask> largeTasks = [.. Enumerable.Range(1, 60).Select(i => new KanbanTask { Id = i, Title = $""Task {i}"", Status = statuses[i % 3] })];";
    private readonly string example10RazorCode = @"
<BitKanban @bind-Items=""emptyTasks""
           Columns=""columns""
           ColumnKey=""t => t.Status""
           SetColumnKey=""(t, status) => t.Status = status""
           ItemLabel=""t => t.Title""
           EmptyText=""Drop a card here"" />";
    private readonly string example10CsharpCode = TaskModel + @"

private IList<KanbanTask> emptyTasks = [.. Tasks().Where(t => t.Status != ""doing"")];";

    private readonly string example11RazorCode = @"
<BitKanban Items=""disabledTasks""
           Columns=""columns""
           ColumnKey=""t => t.Status""
           ItemLabel=""t => t.Title""
           Disabled />";
    private readonly string example11CsharpCode = TaskModel + @"

private readonly IList<KanbanTask> disabledTasks = Tasks();";

    private readonly string example12RazorCode = @"
<BitParams Parameters=""boardParams"">
    <BitKanban @bind-Items=""paramsFirst""
               Columns=""paramsFirstColumns""
               ColumnKey=""t => t.Status""
               SetColumnKey=""(t, status) => t.Status = status""
               ItemLabel=""t => t.Title"" />
    <br />
    <BitKanban @bind-Items=""paramsSecond""
               Columns=""paramsSecondColumns""
               ColumnKey=""t => t.Status""
               SetColumnKey=""(t, status) => t.Status = status""
               ItemLabel=""t => t.Title""
               ShowSearchBox=""false"" />
</BitParams>";
    private readonly string example12CsharpCode = TaskModel + @"

private readonly BitKanbanParams[] boardParams =
[
    new() { Collapsible = true, EmptyText = ""Drop a task here"", ShowSearchBox = true }
];

private IList<KanbanTask> paramsFirst = Tasks();
private IList<KanbanTask> paramsSecond = Tasks();

// Collapsing a column changes the column itself, so each board has columns of its own.
private static BitKanbanColumn[] BoardColumns() =>
[
    new() { Key = ""todo"", Title = ""To do"" },
    new() { Key = ""doing"", Title = ""In progress"" },
    new() { Key = ""done"", Title = ""Done"" },
];
private readonly BitKanbanColumn[] paramsFirstColumns = BoardColumns();
private readonly BitKanbanColumn[] paramsSecondColumns = BoardColumns();";

    private readonly string example13RazorCode = @"
<style>
    .custom-column {
        border: 1px dashed var(--bit-clr-brd-pri);
    }

    .custom-card {
        border-inline-start: 4px solid var(--bit-clr-pri);
    }
</style>

<BitKanban @bind-Items=""styleTasks""
           Columns=""columns""
           ColumnKey=""t => t.Status""
           SetColumnKey=""(t, status) => t.Status = status""
           ItemLabel=""t => t.Title""
           Style=""--bit-Kanban-column-width: 14rem; --bit-Kanban-column-background: var(--bit-clr-pri-light); --bit-Kanban-item-border-radius: 1rem;""
           Styles=""@(new() { Title = ""color: var(--bit-clr-pri-fg); text-transform: uppercase;"" })"" />

<BitKanban @bind-Items=""classTasks""
           Columns=""columns""
           ColumnKey=""t => t.Status""
           SetColumnKey=""(t, status) => t.Status = status""
           ItemLabel=""t => t.Title""
           Classes=""@(new() { Column = ""custom-column"", Item = ""custom-card"" })"" />";
    private readonly string example13CsharpCode = TaskModel + @"

private IList<KanbanTask> styleTasks = Tasks();
private IList<KanbanTask> classTasks = Tasks();";

    private readonly string example14RazorCode = @"
<div dir=""rtl"">
    <BitKanban @bind-Items=""rtlTasks""
               Columns=""rtlColumns""
               ColumnKey=""t => t.Status""
               SetColumnKey=""(t, status) => t.Status = status""
               ItemLabel=""t => t.Title""
               Dir=""BitDir.Rtl"" />
</div>";
    private readonly string example14CsharpCode = @"
public class KanbanTask
{
    public int Id { get; set; }
    public string Title { get; set; } = """";
    public string Status { get; set; } = """";
}

private static readonly BitKanbanColumn[] rtlColumns =
[
    new() { Key = ""todo"", Title = ""برای انجام"" },
    new() { Key = ""doing"", Title = ""در حال انجام"" },
    new() { Key = ""done"", Title = ""انجام شده"" },
];

private IList<KanbanTask> rtlTasks =
[
    new() { Id = 1, Title = ""نوشتن مشخصات"", Status = ""done"" },
    new() { Id = 2, Title = ""طراحی ستون‌ها"", Status = ""doing"" },
    new() { Id = 3, Title = ""آزمودن"", Status = ""todo"" },
];";
}
