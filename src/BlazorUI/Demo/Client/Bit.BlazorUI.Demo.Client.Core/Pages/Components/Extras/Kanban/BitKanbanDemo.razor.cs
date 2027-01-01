namespace Bit.BlazorUI.Demo.Client.Core.Pages.Components.Extras.Kanban;

public partial class BitKanbanDemo
{
    private readonly List<ComponentParameter> componentParameters =
    [
        new()
        {
            Name = "Classes",
            Type = "BitKanbanClassStyles?",
            DefaultValue = "null",
            Description = "Custom CSS classes for different parts of the board.",
            LinkType = LinkType.Link,
            Href = "#class-styles",
        },
        new()
        {
            Name = "Collapsible",
            Type = "bool",
            DefaultValue = "false",
            Description = "Whether each column's header has a button that collapses the column to a narrow strip of its title and count, and expands it again (see BitKanbanColumn.Collapsed); and each swimlane's header one that collapses the swimlane to its header (see BitKanbanSwimlane.Collapsed).",
        },
        new()
        {
            Name = "ColumnFooterTemplate",
            Type = "RenderFragment<BitKanbanColumn>?",
            DefaultValue = "null",
            Description = "What is shown under the cards of every column, such as a button that adds a card to it.",
            LinkType = LinkType.Link,
            Href = "#column",
        },
        new()
        {
            Name = "ColumnHeaderTemplate",
            Type = "RenderFragment<BitKanbanColumn>?",
            DefaultValue = "null",
            Description = "What the header of every column shows, in place of its title and its number of cards.",
            LinkType = LinkType.Link,
            Href = "#column",
        },
        new()
        {
            Name = "ColumnKey",
            Type = "Func<TItem, string>?",
            DefaultValue = "null",
            Description = "The key of the column a card is in, such as its status: the card is shown in the column of Columns with that key, and in none when no column has it.",
        },
        new()
        {
            Name = "Columns",
            Type = "IEnumerable<BitKanbanColumn>?",
            DefaultValue = "null",
            Description = "The columns of the board, in their order.",
            LinkType = LinkType.Link,
            Href = "#column",
        },
        new()
        {
            Name = "ColumnsChanged",
            Type = "EventCallback<IEnumerable<BitKanbanColumn>>",
            DefaultValue = "",
            Description = "The callback for when the columns were reordered (see ReorderColumns), with the columns in their new order: bind Columns with @bind-Columns to keep it. The board keeps the order itself until it is handed other columns.",
        },
        new()
        {
            Name = "EmptyTemplate",
            Type = "RenderFragment<BitKanbanColumn>?",
            DefaultValue = "null",
            Description = "What an empty column shows, in place of EmptyText.",
            LinkType = LinkType.Link,
            Href = "#column",
        },
        new()
        {
            Name = "EmptyText",
            Type = "string?",
            DefaultValue = "null",
            Description = "What an empty column says. Defaults to BitStrings' NoItemsFound.",
        },
        new()
        {
            Name = "Filter",
            Type = "Func<TItem, bool>?",
            DefaultValue = "null",
            Description = "Which cards are shown: a card it returns false for is hidden, and stays where it is in Items - a card moved among the cards shown goes before the one shown after it. The columns' counts and WIP limits still count it.",
        },
        new()
        {
            Name = "ItemKey",
            Type = "Func<TItem, object>?",
            DefaultValue = "null",
            Description = "How the board tells its cards apart, for cards that are not compared by reference (records, or cards made again from data): a value unique to each card, such as its id.",
        },
        new()
        {
            Name = "ItemLabel",
            Type = "Func<TItem, string>?",
            DefaultValue = "null",
            Description = "What a card is called when screen readers hear it picked up, moved and dropped, and what the default card shows. Defaults to the card's ToString().",
        },
        new()
        {
            Name = "Items",
            Type = "IList<TItem>?",
            DefaultValue = "null",
            Description = "The cards of the board. A move changes the list, so it is not a read-only one; bind it with @bind-Items to hear about the change.",
        },
        new()
        {
            Name = "ItemsChanged",
            Type = "EventCallback<IList<TItem>>",
            DefaultValue = "",
            Description = "The callback for when a move changed Items.",
        },
        new()
        {
            Name = "ItemsPerColumn",
            Type = "int?",
            DefaultValue = "null",
            Description = "How many cards a column (with swimlanes, a column in a swimlane) shows at first, for a board too large to draw whole: a button under them shows as many more each time, and a card dropped past them lands after the last one shown. The column's count, and its WIP limit, count every card it holds. Unset, every card is shown.",
        },
        new()
        {
            Name = "ItemTemplate",
            Type = "RenderFragment<TItem>?",
            DefaultValue = "null",
            Description = "What a card shows. Defaults to its ItemLabel.",
        },
        new()
        {
            Name = "MultiDrag",
            Type = "bool",
            DefaultValue = "false",
            Description = "Whether cards can be selected - a click, Shift+click for a run, Shift+Space from the keyboard - and dragged together: a card dragged takes the cards selected in its column with it.",
        },
        new()
        {
            Name = "NoResultsTemplate",
            Type = "RenderFragment<BitKanbanColumn>?",
            DefaultValue = "null",
            Description = "What a column shows when the filter or the search hides every card it holds, in place of NoResultsText.",
            LinkType = LinkType.Link,
            Href = "#column",
        },
        new()
        {
            Name = "NoResultsText",
            Type = "string?",
            DefaultValue = "null",
            Description = "What a column says when the filter or the search hides every card it holds. Defaults to BitStrings' NoResultsFound.",
        },
        new()
        {
            Name = "OnColumnMove",
            Type = "EventCallback<BitKanbanColumnMoveEventArgs>",
            DefaultValue = "",
            Description = "The callback for when a column was moved to another place among the columns (see ReorderColumns).",
            LinkType = LinkType.Link,
            Href = "#column-move-event-args",
        },
        new()
        {
            Name = "OnColumnToggle",
            Type = "EventCallback<BitKanbanColumn>",
            DefaultValue = "",
            Description = "The callback for when a column was collapsed or expanded (see Collapsible): the place to save it.",
            LinkType = LinkType.Link,
            Href = "#column",
        },
        new()
        {
            Name = "OnMove",
            Type = "EventCallback<BitKanbanMoveEventArgs<TItem>>",
            DefaultValue = "",
            Description = "The callback for when a card was moved, within its column or into another one: the place to change its column, and to save the move.",
            LinkType = LinkType.Link,
            Href = "#move-event-args",
        },
        new()
        {
            Name = "OnSwimlaneToggle",
            Type = "EventCallback<BitKanbanSwimlane>",
            DefaultValue = "",
            Description = "The callback for when a swimlane was collapsed or expanded (see Collapsible): the place to save it.",
            LinkType = LinkType.Link,
            Href = "#swimlane",
        },
        new()
        {
            Name = "ReorderColumns",
            Type = "bool",
            DefaultValue = "false",
            Description = "Whether the columns can be reordered: a column is dragged by its header, by the mouse, a finger or a pen, and moved from the keyboard as a card is (Space on the column, the arrows, Space).",
        },
        new()
        {
            Name = "SearchText",
            Type = "string?",
            DefaultValue = "null",
            Description = "The text searched for: only the cards whose ItemLabel holds it are shown, case ignored. The board's search box (see ShowSearchBox) changes it; bind it with @bind-SearchText, or set it from a search field of the page's own.",
        },
        new()
        {
            Name = "SearchTextChanged",
            Type = "EventCallback<string?>",
            DefaultValue = "",
            Description = "The callback for when the text searched for changed in the board's search box.",
        },
        new()
        {
            Name = "SelectedItems",
            Type = "IReadOnlyCollection<TItem>?",
            DefaultValue = "null",
            Description = "The cards selected (see MultiDrag), in every column, to read or set from the page: bind it with @bind-SelectedItems.",
        },
        new()
        {
            Name = "SelectedItemsChanged",
            Type = "EventCallback<IReadOnlyCollection<TItem>>",
            DefaultValue = "",
            Description = "The callback for when the selection changed: a click, Shift+Space, or a drag that took the selected cards.",
        },
        new()
        {
            Name = "SetColumnKey",
            Type = "Action<TItem, string>?",
            DefaultValue = "null",
            Description = "Changes the column of a card moved into another column, with the new column's key - the counterpart of ColumnKey, which the board calls itself before OnMove.",
        },
        new()
        {
            Name = "SetSwimlaneKey",
            Type = "Action<TItem, string>?",
            DefaultValue = "null",
            Description = "Changes the swimlane of a card moved into another swimlane, with the new swimlane's key - the counterpart of SwimlaneKey, which the board calls itself before OnMove.",
        },
        new()
        {
            Name = "ShowSearchBox",
            Type = "bool",
            DefaultValue = "false",
            Description = "Whether the board has a search box above its columns, which shows only the cards whose label holds what is typed into it (see SearchText).",
        },
        new()
        {
            Name = "StrictWipLimits",
            Type = "bool",
            DefaultValue = "false",
            Description = "Whether a column at its WipLimit takes no more cards, rather than taking them and showing that it is over its limit. With swimlanes the limit counts the column's cards in every swimlane.",
        },
        new()
        {
            Name = "Strings",
            Type = "BitKanbanStrings?",
            DefaultValue = "null",
            Description = "The board's own words, to translate or reword them.",
            LinkType = LinkType.Link,
            Href = "#strings",
        },
        new()
        {
            Name = "Styles",
            Type = "BitKanbanClassStyles?",
            DefaultValue = "null",
            Description = "Custom CSS styles for different parts of the board.",
            LinkType = LinkType.Link,
            Href = "#class-styles",
        },
        new()
        {
            Name = "SwimlaneHeaderTemplate",
            Type = "RenderFragment<BitKanbanSwimlane>?",
            DefaultValue = "null",
            Description = "What the header of every swimlane shows, in place of its title and its number of cards.",
            LinkType = LinkType.Link,
            Href = "#swimlane",
        },
        new()
        {
            Name = "SwimlaneKey",
            Type = "Func<TItem, string>?",
            DefaultValue = "null",
            Description = "The key of the swimlane a card is in, such as its team: with Swimlanes, the card is shown in the swimlane with that key, and in none when no swimlane has it.",
        },
        new()
        {
            Name = "Swimlanes",
            Type = "IEnumerable<BitKanbanSwimlane>?",
            DefaultValue = "null",
            Description = "The swimlanes of the board, in their order: rows across every column, a card in the one its SwimlaneKey names. A board given no swimlanes (or no SwimlaneKey) has none.",
            LinkType = LinkType.Link,
            Href = "#swimlane",
        },
    ];

    private readonly List<ComponentParameter> componentPublicMembers =
    [
        new() { Name = "GetState", Type = "BitKanbanState", DefaultValue = "", Description = "Takes what a person changed of the board - its column order, its collapsed columns and swimlanes, and its search text - as a snapshot to store, and restore later with ApplyStateAsync. The cards are not in it.", LinkType = LinkType.Link, Href = "#state" },
        new() { Name = "ApplyStateAsync", Type = "Task", DefaultValue = "", Description = "ApplyStateAsync(state) - restores a GetState snapshot: the columns it names take its order, the others keep theirs after them; the columns and swimlanes it names collapsed are, the others expanded; its search text is searched for. Keys the board no longer has are skipped, and restoring raises none of the board's events.", LinkType = LinkType.Link, Href = "#state" },
    ];

    private readonly List<ComponentSubClass> componentSubClasses =
    [
        new()
        {
            Id = "column",
            Title = "BitKanbanColumn",
            Description = "A column of the board: the cards whose ColumnKey is its Key are shown in it, in the order of the board's items.",
            Parameters =
            [
                new() { Name = "Key", Type = "string", DefaultValue = "\"\"", Description = "The key the cards of the column have (see ColumnKey), such as a status." },
                new() { Name = "Title", Type = "string?", DefaultValue = "null", Description = "What the column is called: shown in its header and naming its list for screen readers. Defaults to its key." },
                new() { Name = "Collapsed", Type = "bool", DefaultValue = "false", Description = "Whether the column is collapsed to a narrow strip of its title and count, its cards hidden; it takes no card while it is. The board's collapse button (see Collapsible) changes it." },
                new() { Name = "WipLimit", Type = "int?", DefaultValue = "null", Description = "The most cards the column should hold: one over it is marked, its count shows the limit, and a card dropped into it says so; with StrictWipLimits a column at its limit takes no more." },
            ]
        },
        new()
        {
            Id = "swimlane",
            Title = "BitKanbanSwimlane",
            Description = "A swimlane of the board: a row across every column holding the cards whose SwimlaneKey is its Key, such as a team's or a priority's.",
            Parameters =
            [
                new() { Name = "Key", Type = "string", DefaultValue = "\"\"", Description = "The key the cards of the swimlane have (see SwimlaneKey), such as a team." },
                new() { Name = "Title", Type = "string?", DefaultValue = "null", Description = "What the swimlane is called: shown in its header, and in the name of each of its cells for screen readers. Defaults to its key." },
                new() { Name = "Collapsed", Type = "bool", DefaultValue = "false", Description = "Whether the swimlane is collapsed to its header, its cards hidden; it takes no card while it is. The board's collapse button (see Collapsible) changes it." },
            ]
        },
        new()
        {
            Id = "state",
            Title = "BitKanbanState",
            Description = "What a person changed of the board, as a snapshot to store where the app keeps such things (GetState) and restore (ApplyStateAsync). The cards are the app's own data and are not in it.",
            Parameters =
            [
                new() { Name = "ColumnOrder", Type = "List<string>", DefaultValue = "[]", Description = "The keys of the columns, in their order." },
                new() { Name = "CollapsedColumns", Type = "List<string>", DefaultValue = "[]", Description = "The keys of the collapsed columns." },
                new() { Name = "CollapsedSwimlanes", Type = "List<string>", DefaultValue = "[]", Description = "The keys of the collapsed swimlanes." },
                new() { Name = "SearchText", Type = "string?", DefaultValue = "null", Description = "The text searched for in the board's search box; null when nothing is." },
            ]
        },
        new()
        {
            Id = "column-move-event-args",
            Title = "BitKanbanColumnMoveEventArgs",
            Description = "A column was moved to another place among the columns (see ReorderColumns).",
            Parameters =
            [
                new() { Name = "Column", Type = "BitKanbanColumn", DefaultValue = "", Description = "The column that was moved.", LinkType = LinkType.Link, Href = "#column" },
                new() { Name = "OldIndex", Type = "int", DefaultValue = "0", Description = "Where the column was among the columns, from 0." },
                new() { Name = "NewIndex", Type = "int", DefaultValue = "0", Description = "Where the column is now among the columns, from 0." },
                new() { Name = "Input", Type = "BitSortableInput", DefaultValue = "BitSortableInput.Mouse", Description = "What moved it: the mouse, a finger, a pen or the keyboard." },
            ]
        },
        new()
        {
            Id = "move-event-args",
            Title = "BitKanbanMoveEventArgs<TItem>",
            Description = "A card was moved, within its column or into another one.",
            Parameters =
            [
                new() { Name = "Item", Type = "TItem", DefaultValue = "", Description = "The card that was moved." },
                new() { Name = "FromColumn", Type = "string", DefaultValue = "\"\"", Description = "The key of the column the card was in." },
                new() { Name = "ToColumn", Type = "string", DefaultValue = "\"\"", Description = "The key of the column the card is in now." },
                new() { Name = "FromSwimlane", Type = "string?", DefaultValue = "null", Description = "The key of the swimlane the card was in; null on a board without swimlanes." },
                new() { Name = "ToSwimlane", Type = "string?", DefaultValue = "null", Description = "The key of the swimlane the card is in now; null on a board without swimlanes." },
                new() { Name = "OldIndex", Type = "int", DefaultValue = "0", Description = "Where the card was among the cards of its column (in its swimlane, with swimlanes), from 0." },
                new() { Name = "NewIndex", Type = "int", DefaultValue = "0", Description = "Where the card is now among the cards of its new column (in its new swimlane, with swimlanes), from 0." },
                new() { Name = "Items", Type = "IReadOnlyList<TItem>", DefaultValue = "[]", Description = "Every card the move took, in their new order: a selection dragged together (see MultiDrag), or just Item." },
                new() { Name = "Input", Type = "BitSortableInput", DefaultValue = "BitSortableInput.Mouse", Description = "What moved it: the mouse, a finger, a pen or the keyboard." },
            ]
        },
        new()
        {
            Id = "strings",
            Title = "BitKanbanStrings",
            Description = "The words of the board of its own, beside what each column's sortable says (picked up, moved, dropped).",
            Parameters =
            [
                new() { Name = "CountWithLimit", Type = "string", DefaultValue = "\"{0} / {1}\"", Description = "The count of a column with a WIP limit, with how many cards it holds ({0}) and its limit ({1})." },
                new() { Name = "Columns", Type = "string", DefaultValue = "\"Columns\"", Description = "What the list of the columns is called, when they can be reordered: screen readers hear a column moved in it." },
                new() { Name = "CollapseColumn", Type = "string", DefaultValue = "\"Collapse {0}\"", Description = "The name of the button that collapses a column, with the column's title ({0})." },
                new() { Name = "ExpandColumn", Type = "string", DefaultValue = "\"Expand {0}\"", Description = "The name of the button that expands a collapsed column, with the column's title ({0})." },
                new() { Name = "Cell", Type = "string", DefaultValue = "\"{0}, {1}\"", Description = "What the cards of a column in a swimlane are called - screen readers hear a card dropped in it - with the column's title ({0}) and the swimlane's ({1})." },
                new() { Name = "CollapseSwimlane", Type = "string", DefaultValue = "\"Collapse {0}\"", Description = "The name of the button that collapses a swimlane, with the swimlane's title ({0})." },
                new() { Name = "ExpandSwimlane", Type = "string", DefaultValue = "\"Expand {0}\"", Description = "The name of the button that expands a collapsed swimlane, with the swimlane's title ({0})." },
                new() { Name = "FilteredCount", Type = "string", DefaultValue = "\"{0} of {1}\"", Description = "The count of a column (or a swimlane) some of whose cards the filter or the search hides, with how many it shows ({0}) and how many it holds ({1})." },
                new() { Name = "SearchLabel", Type = "string", DefaultValue = "\"Search cards\"", Description = "What the board's search box is called, and what it says while it is empty." },
                new() { Name = "ShowMore", Type = "string", DefaultValue = "\"Show {0} more\"", Description = "What the button under a column's cards says while some are not shown yet (see ItemsPerColumn), with how many it shows next ({0})." },
                new() { Name = "ShowMoreLabel", Type = "string", DefaultValue = "\"Show {0} more in {1}\"", Description = "What that button is called for screen readers, beginning with what it says: with how many it shows next ({0}) and the name of the column - or the column and the swimlane - it is in ({1})." },
                new() { Name = "OverLimit", Type = "string", DefaultValue = "\"{0} is over its limit of {1} cards.\"", Description = "What screen readers hear of a column over its WIP limit - in its name, and when a card is dropped into it - with the column's title ({0}) and its limit ({1})." },
            ]
        },
        new()
        {
            Id = "class-styles",
            Title = "BitKanbanClassStyles",
            Parameters =
            [
                new() { Name = "Root", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the root element of the BitKanban." },
                new() { Name = "Column", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for every column of the BitKanban." },
                new() { Name = "OverLimit", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for a column of the BitKanban over its WIP limit." },
                new() { Name = "Collapsed", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for a collapsed column of the BitKanban." },
                new() { Name = "Toggle", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the button that collapses and expands a column of the BitKanban." },
                new() { Name = "Header", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the header of every column of the BitKanban." },
                new() { Name = "Title", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the title of every column of the BitKanban." },
                new() { Name = "Count", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the count of cards in every column's header, and every swimlane's, of the BitKanban." },
                new() { Name = "Swimlane", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for every swimlane of the BitKanban." },
                new() { Name = "SwimlaneHeader", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the header of every swimlane of the BitKanban." },
                new() { Name = "SwimlaneTitle", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the title of every swimlane of the BitKanban." },
                new() { Name = "SwimlaneCollapsed", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for a collapsed swimlane of the BitKanban." },
                new() { Name = "Cell", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for every cell of the BitKanban with swimlanes: the cards of a column in a swimlane." },
                new() { Name = "List", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the list of cards of every column of the BitKanban." },
                new() { Name = "Item", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for every card of the BitKanban." },
                new() { Name = "Empty", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for what an empty column of the BitKanban shows." },
                new() { Name = "NoResults", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for what a column of the BitKanban shows when the filter or the search hides all its cards." },
                new() { Name = "ShowMore", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the button under a column's cards that shows the next of them, of the BitKanban." },
                new() { Name = "Footer", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the footer of every column of the BitKanban." },
                new() { Name = "Toolbar", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the bar above the columns that holds the search box of the BitKanban." },
            ]
        },
    ];

    private readonly List<ComponentCssVariable> componentCssVariables =
    [
        new() { Name = "--bit-Kanban-gap", DefaultValue = "spacing(1)", Description = "Space between the columns, and between the cards." },
        new() { Name = "--bit-Kanban-column-width", DefaultValue = "18rem", Description = "Width of a column." },
        new() { Name = "--bit-Kanban-column-background", DefaultValue = "--bit-clr-bg-sec", Description = "Background of a column." },
        new() { Name = "--bit-Kanban-column-border-radius", DefaultValue = "--bit-shp-radius-surface", Description = "Corner radius of a column." },
        new() { Name = "--bit-Kanban-column-padding", DefaultValue = "spacing(1)", Description = "Space inside a column." },
        new() { Name = "--bit-Kanban-title-color", DefaultValue = "--bit-clr-fg-pri", Description = "A column's title." },
        new() { Name = "--bit-Kanban-count-color", DefaultValue = "--bit-clr-fg-sec", Description = "The number of cards beside a column's title." },
        new() { Name = "--bit-Kanban-over-limit-color", DefaultValue = "--bit-clr-err", Description = "The outline of a column over its WIP limit." },
        new() { Name = "--bit-Kanban-over-limit-text-color", DefaultValue = "--bit-clr-err-fg", Description = "The count of a column over its WIP limit, a text color." },
        new() { Name = "--bit-Kanban-item-background", DefaultValue = "--bit-clr-bg-pri", Description = "Background of a card." },
        new() { Name = "--bit-Kanban-item-border-color", DefaultValue = "--bit-clr-brd-sec", Description = "Border of a card." },
        new() { Name = "--bit-Kanban-item-border-radius", DefaultValue = "--bit-shp-radius-control", Description = "Corner radius of a card." },
        new() { Name = "--bit-Kanban-collapsed-width", DefaultValue = "2.75rem", Description = "Width of a collapsed column." },
        new() { Name = "--bit-Kanban-toggle-color", DefaultValue = "--bit-clr-fg-sec", Description = "The button that collapses and expands a column." },
        new() { Name = "--bit-Kanban-item-padding", DefaultValue = "spacing(1)", Description = "Space inside a card." },
        new() { Name = "--bit-Kanban-swimlane-header-background", DefaultValue = "transparent", Description = "Background of a swimlane's header." },
        new() { Name = "--bit-Kanban-swimlane-title-color", DefaultValue = "--bit-clr-fg-pri", Description = "A swimlane's title." },
        new() { Name = "--bit-Kanban-search-width", DefaultValue = "18rem", Description = "Width of the board's search box." },
        new() { Name = "--bit-Kanban-show-more-color", DefaultValue = "--bit-clr-pri-fg", Description = "The button that shows a column's next cards." },
    ];



    // A card of the demo's boards.
    public class KanbanTask
    {
        public int Id { get; set; }
        public string Title { get; set; } = "";
        public string Status { get; set; } = "";
        public string Tag { get; set; } = "";
    }

    private static readonly BitKanbanColumn[] columns =
    [
        new() { Key = "todo", Title = "To do" },
        new() { Key = "doing", Title = "In progress" },
        new() { Key = "done", Title = "Done" },
    ];

    private static readonly BitKanbanColumn[] rtlColumns =
    [
        new() { Key = "todo", Title = "برای انجام" },
        new() { Key = "doing", Title = "در حال انجام" },
        new() { Key = "done", Title = "انجام شده" },
    ];

    private static List<KanbanTask> Tasks() =>
    [
        new() { Id = 1, Title = "Write the spec", Status = "done", Tag = "Docs" },
        new() { Id = 2, Title = "Design the columns", Status = "doing", Tag = "Design" },
        new() { Id = 3, Title = "Build the board", Status = "doing", Tag = "Code" },
        new() { Id = 4, Title = "Test every engine", Status = "todo", Tag = "Test" },
        new() { Id = 5, Title = "Write the demo page", Status = "todo", Tag = "Docs" },
    ];

    private IList<KanbanTask> basicTasks = Tasks();
    private IList<KanbanTask> templateTasks = Tasks();
    private IList<KanbanTask> eventTasks = Tasks();
    private IList<KanbanTask> selectionTasks = Tasks();
    private IReadOnlyCollection<KanbanTask> selectedTasks = [];

    private static readonly BitKanbanColumn[] wipColumns =
    [
        new() { Key = "todo", Title = "To do" },
        new() { Key = "doing", Title = "In progress", WipLimit = 2 },
        new() { Key = "done", Title = "Done" },
    ];

    private IList<KanbanTask> wipTasks = Tasks();
    private IList<KanbanTask> strictTasks = Tasks();

    private IList<KanbanTask> columnTasks = Tasks();
    private IEnumerable<BitKanbanColumn> movableColumns =
    [
        new() { Key = "todo", Title = "To do" },
        new() { Key = "doing", Title = "In progress" },
        new() { Key = "done", Title = "Done", Collapsed = true },
    ];
    private IList<KanbanTask> laneTasks = Tasks();
    private readonly BitKanbanColumn[] laneColumns =
    [
        new() { Key = "todo", Title = "To do" },
        new() { Key = "doing", Title = "In progress" },
        new() { Key = "done", Title = "Done" },
    ];
    private readonly BitKanbanSwimlane[] swimlanes =
    [
        new() { Key = "Docs" },
        new() { Key = "Design" },
        new() { Key = "Code" },
        new() { Key = "Test", Collapsed = true },
    ];
    private BitKanban<KanbanTask> stateBoard = default!;
    private IList<KanbanTask> filterTasks = Tasks();
    private readonly BitKanbanColumn[] filterColumns =
    [
        new() { Key = "todo", Title = "To do" },
        new() { Key = "doing", Title = "In progress" },
        new() { Key = "done", Title = "Done" },
    ];
    private bool onlyDocs;
    private BitKanbanState? savedState;

    private bool ShowsCard(KanbanTask task) => onlyDocs is false || task.Tag == "Docs";
    private static readonly string[] statuses = ["todo", "doing", "done"];

    // Sixty cards, dealt to the columns in turn.
    private IList<KanbanTask> largeTasks = [.. Enumerable.Range(1, 60).Select(i => new KanbanTask { Id = i, Title = $"Task {i}", Status = statuses[i % 3] })];
    private IList<KanbanTask> emptyTasks = [.. Tasks().Where(t => t.Status != "doing")];
    private readonly IList<KanbanTask> disabledTasks = Tasks();
    private readonly BitKanbanParams[] boardParams =
    [
        new() { Collapsible = true, EmptyText = "Drop a task here", ShowSearchBox = true }
    ];

    private IList<KanbanTask> paramsFirst = Tasks();
    private IList<KanbanTask> paramsSecond = Tasks();

    // Collapsing a column changes the column itself, so each board has columns of its own.
    private static BitKanbanColumn[] BoardColumns() =>
    [
        new() { Key = "todo", Title = "To do" },
        new() { Key = "doing", Title = "In progress" },
        new() { Key = "done", Title = "Done" },
    ];
    private readonly BitKanbanColumn[] paramsFirstColumns = BoardColumns();
    private readonly BitKanbanColumn[] paramsSecondColumns = BoardColumns();

    private IList<KanbanTask> styleTasks = Tasks();
    private IList<KanbanTask> classTasks = Tasks();
    private IList<KanbanTask> rtlTasks =
    [
        new() { Id = 1, Title = "نوشتن مشخصات", Status = "done" },
        new() { Id = 2, Title = "طراحی ستون‌ها", Status = "doing" },
        new() { Id = 3, Title = "آزمودن", Status = "todo" },
    ];

    private string lastMove = "none yet";

    private void AddTask(string status)
    {
        var id = templateTasks.Count == 0 ? 1 : templateTasks.Max(t => t.Id) + 1;
        templateTasks.Add(new() { Id = id, Title = $"New card {id}", Status = status, Tag = "New" });
    }

    private void HandleMove(BitKanbanMoveEventArgs<KanbanTask> e)
    {
        e.Item.Status = e.ToColumn;
        lastMove = $"{e.Item.Title}: {e.FromColumn} #{e.OldIndex + 1} to {e.ToColumn} #{e.NewIndex + 1} ({e.Input})";
    }
}
