namespace Bit.BlazorUI.Demo.Client.Core.Pages.Components.Extras.Dashboard;

public partial class BitDashboardDemo
{
    private readonly List<ComponentParameter> componentParameters =
    [
        new()
        {
            Name = "CatalogOpen",
            Type = "bool",
            DefaultValue = "false",
            Description = "Whether the catalog is open: a panel of the hidden widgets to show again and the kinds of the registry to add a widget of. It is open only while the dashboard is customized, and closes when that ends. The edit toggle's toolbar has a button that opens it; bind it with @bind-CatalogOpen to open it from a button of the app's own.",
        },
        new()
        {
            Name = "CatalogOpenChanged",
            Type = "EventCallback<bool>",
            DefaultValue = "",
            Description = "The callback for when the catalog was opened or closed.",
        },
        new()
        {
            Name = "Classes",
            Type = "BitDashboardClassStyles?",
            DefaultValue = "null",
            Description = "Custom CSS classes for different parts of the dashboard.",
            LinkType = LinkType.Link,
            Href = "#class-styles",
        },
        new()
        {
            Name = "ColumnBreakpoints",
            Type = "IEnumerable<BitDashboardBreakpoint>?",
            DefaultValue = "null",
            Description = "The widths of the dashboard below which its grid has fewer columns than Columns: the dashboard's own width, watched as it changes, not the viewport's. A widget wider than the grid spans every column of it, and keeps its own width for a wider grid. Without them, 1 column below 600px and 2 below 900px; empty, the grid always has Columns.",
            LinkType = LinkType.Link,
            Href = "#breakpoint",
        },
        new()
        {
            Name = "Columns",
            Type = "int",
            DefaultValue = "4",
            Description = "How many columns the grid has at most (fewer below the ColumnBreakpoints); a widget spans some of them.",
        },
        new()
        {
            Name = "Dense",
            Type = "bool",
            DefaultValue = "false",
            Description = "Whether a widget fills the first hole it fits in, even one before the widget ahead of it in the order: fewer holes, but the widgets are no longer shown in their order.",
        },
        new()
        {
            Name = "Editing",
            Type = "bool",
            DefaultValue = "false",
            Description = "Whether the dashboard is being customized: its widgets move by their headers and resize by their handles, by the mouse, a finger, a pen or the keyboard. Still while it is not. Bind it with @bind-Editing, or let EditToggle switch it.",
        },
        new()
        {
            Name = "EditingChanged",
            Type = "EventCallback<bool>",
            DefaultValue = "",
            Description = "The callback for when Editing was switched by the edit toggle.",
        },
        new()
        {
            Name = "EditToggle",
            Type = "bool",
            DefaultValue = "false",
            Description = "Whether the dashboard has a button above its widgets that switches Editing on and off.",
        },
        new()
        {
            Name = "EmptyTemplate",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "What an empty dashboard shows, in place of EmptyText.",
        },
        new()
        {
            Name = "EmptyText",
            Type = "string?",
            DefaultValue = "null",
            Description = "What an empty dashboard says. Defaults to BitStrings' NoItemsFound.",
        },
        new()
        {
            Name = "HeaderTemplate",
            Type = "RenderFragment<BitDashboardWidget>?",
            DefaultValue = "null",
            Description = "What the header of every widget shows, in place of its title. The widget is moved by its header.",
            LinkType = LinkType.Link,
            Href = "#widget",
        },
        new()
        {
            Name = "HeadingLevel",
            Type = "int",
            DefaultValue = "3",
            Description = "The level of the heading that is a widget's title (h1 to h6), so screen readers move between widgets by their headings.",
        },
        new()
        {
            Name = "Kinds",
            Type = "IEnumerable<BitDashboardWidgetKind>?",
            DefaultValue = "null",
            Description = "The registry: the kinds of widget the dashboard offers, each drawing its widgets with its template.",
            LinkType = LinkType.Link,
            Href = "#widget-kind",
        },
        new()
        {
            Name = "NewWidgetId",
            Type = "Func<BitDashboardWidgetKind, string>?",
            DefaultValue = "null",
            Description = "The id of a widget added from the catalog, from its kind. Without it, or when the id it gives is one a widget has already, a new Guid.",
            LinkType = LinkType.Link,
            Href = "#widget-kind",
        },
        new()
        {
            Name = "OnWidgetAdd",
            Type = "EventCallback<BitDashboardWidgetAddEventArgs>",
            DefaultValue = "",
            Description = "The callback for when a widget is about to be added from the catalog, at the end of the widgets: change it before it is added, or cancel it. Raised before WidgetsChanged.",
            LinkType = LinkType.Link,
            Href = "#add-event-args",
        },
        new()
        {
            Name = "OnWidgetMove",
            Type = "EventCallback<BitTileLayoutMoveEventArgs<BitDashboardWidget>>",
            DefaultValue = "",
            Description = "The callback for when a widget was moved to another place in the order, raised before WidgetsChanged.",
        },
        new()
        {
            Name = "OnWidgetRemove",
            Type = "EventCallback<BitDashboardWidgetRemoveEventArgs>",
            DefaultValue = "",
            Description = "The callback for when a widget is about to be removed by its remove button: cancel it to keep the widget. Raised before WidgetsChanged.",
            LinkType = LinkType.Link,
            Href = "#remove-event-args",
        },
        new()
        {
            Name = "OnWidgetResize",
            Type = "EventCallback<BitTileLayoutResizeEventArgs<BitDashboardWidget>>",
            DefaultValue = "",
            Description = "The callback for when a widget was resized (its Columns and Rows are set already), raised before WidgetsChanged.",
        },
        new()
        {
            Name = "Strings",
            Type = "BitDashboardStrings?",
            DefaultValue = "null",
            Description = "The dashboard's own words, to translate or reword them. To change them on a dashboard already shown, give it another instance: the widgets' hide and remove buttons are drawn again for a new one, not for one changed in place.",
            LinkType = LinkType.Link,
            Href = "#strings",
        },
        new()
        {
            Name = "Styles",
            Type = "BitDashboardClassStyles?",
            DefaultValue = "null",
            Description = "Custom CSS styles for different parts of the dashboard.",
            LinkType = LinkType.Link,
            Href = "#class-styles",
        },
        new()
        {
            Name = "UnknownTemplate",
            Type = "RenderFragment<BitDashboardWidget>?",
            DefaultValue = "null",
            Description = "What a widget whose kind the registry does not have shows under its header. Without it, such a widget is not shown, and is kept in Widgets where it is.",
            LinkType = LinkType.Link,
            Href = "#widget",
        },
        new()
        {
            Name = "WidgetActionsTemplate",
            Type = "RenderFragment<BitDashboardWidget>?",
            DefaultValue = "null",
            Description = "The app's own actions of every widget, shown in its header after its title (a menu, a refresh button).",
            LinkType = LinkType.Link,
            Href = "#widget",
        },
        new()
        {
            Name = "Widgets",
            Type = "IList<BitDashboardWidget>?",
            DefaultValue = "null",
            Description = "The widgets of the dashboard, in their order, the hidden ones among them. Customizing the dashboard changes them (a move, a resize, a widget hidden, shown, added or removed), so the list is not a read-only one; bind it with @bind-Widgets to hear about the change.",
            LinkType = LinkType.Link,
            Href = "#widget",
        },
        new()
        {
            Name = "WidgetsChanged",
            Type = "EventCallback<IList<BitDashboardWidget>>",
            DefaultValue = "",
            Description = "The callback for when customizing the dashboard changed Widgets: a move, a resize, a widget hidden, shown, added or removed.",
        },
    ];

    private readonly List<ComponentParameter> componentPublicMembers =
    [
        new() { Name = "GetLayout", Type = "BitDashboardLayout", DefaultValue = "", Description = "Takes the layout of the dashboard - its widgets, in their order, with their kinds, titles, sizes and whether they are hidden - as a snapshot to store, and restore later with ApplyLayoutAsync. The widgets in it are copies; their own data is not in it.", LinkType = LinkType.Link, Href = "#layout" },
        new() { Name = "ApplyLayoutAsync", Type = "Task<bool>", DefaultValue = "", Description = "ApplyLayoutAsync(layout) - restores a GetLayout snapshot: Widgets becomes its widgets, in its order. A widget the dashboard has already (by its id) is kept and changed; a widget of a kind the registry no longer has is skipped unless UnknownTemplate draws it. Restoring raises none of the dashboard's events. A layout of a newer version, no layout, or a read-only Widgets changes nothing, is reported as a warning in the log, and answers false; a restored one answers true.", LinkType = LinkType.Link, Href = "#layout" },
        new() { Name = "ExportLayout", Type = "string", DefaultValue = "", Description = "Writes the layout as JSON, to store or to hand a person to keep, and read back with ImportLayoutAsync.", LinkType = LinkType.Link, Href = "#layout" },
        new() { Name = "ImportLayoutAsync", Type = "Task<bool>", DefaultValue = "", Description = "ImportLayoutAsync(json) - restores a layout ExportLayout wrote, as ApplyLayoutAsync does. A string that is not such JSON, or a layout it cannot restore, changes nothing, is reported as a warning in the log, and answers false; a restored one answers true.", LinkType = LinkType.Link, Href = "#layout" },
    ];

    private readonly List<ComponentSubClass> componentSubClasses =
    [
        new()
        {
            Id = "widget",
            Title = "BitDashboardWidget",
            Description = "A widget on the dashboard: one instance of a kind of the registry, its title and its size. Two widgets of one kind are two instances.",
            Parameters =
            [
                new() { Name = "Id", Type = "string", DefaultValue = "\"\"", Description = "What tells the widget apart from every other one on the dashboard." },
                new() { Name = "Kind", Type = "string", DefaultValue = "\"\"", Description = "The key of the widget's kind, whose template draws it." },
                new() { Name = "Title", Type = "string?", DefaultValue = "null", Description = "What the widget is called: its header's title. Defaults to its kind's title." },
                new() { Name = "Columns", Type = "int?", DefaultValue = "null", Description = "How many columns the widget spans. Unset, its kind's." },
                new() { Name = "Rows", Type = "int?", DefaultValue = "null", Description = "How many rows the widget spans. Unset, its kind's." },
                new() { Name = "Hidden", Type = "bool", DefaultValue = "false", Description = "Whether the widget is hidden: not shown, and kept among the widgets with its size and its place, so the catalog shows it again where it was." },
            ]
        },
        new()
        {
            Id = "widget-kind",
            Title = "BitDashboardWidgetKind",
            Description = "A kind of widget the dashboard offers: what it is called, the size a new one has and the sizes it may be given, and the template that draws one.",
            Parameters =
            [
                new() { Name = "Key", Type = "string", DefaultValue = "\"\"", Description = "The key the widgets of the kind have." },
                new() { Name = "Title", Type = "string?", DefaultValue = "null", Description = "What the kind is called: the title of its widgets that have none of their own. Defaults to its key." },
                new() { Name = "Description", Type = "string?", DefaultValue = "null", Description = "What the kind shows, told where a widget of it is offered." },
                new() { Name = "IconName", Type = "string?", DefaultValue = "null", Description = "The name of the icon of the kind, shown where a widget of it is offered." },
                new() { Name = "Columns", Type = "int", DefaultValue = "1", Description = "How many columns a widget of the kind spans unless it says otherwise." },
                new() { Name = "Rows", Type = "int", DefaultValue = "1", Description = "How many rows a widget of the kind spans unless it says otherwise." },
                new() { Name = "Limits", Type = "BitTileLayoutSpanLimits?", DefaultValue = "null", Description = "The fewest and most columns and rows a widget of the kind may be resized to (MinColumns, MaxColumns, MinRows, MaxRows)." },
                new() { Name = "Template", Type = "RenderFragment<BitDashboardWidget>?", DefaultValue = "null", Description = "What a widget of the kind shows under its header." },
            ]
        },
        new()
        {
            Id = "layout",
            Title = "BitDashboardLayout",
            Description = "The layout of a dashboard as a small, versioned snapshot to store (GetLayout) and restore (ApplyLayoutAsync), and to write and read as JSON: { \"v\": 1, \"widgets\": [ { \"id\", \"kind\", \"title\", \"columns\", \"rows\", \"hidden\" } ] }. The widgets' own data is the app's and is not in it.",
            Parameters =
            [
                new() { Name = "CurrentVersion", Type = "const int", DefaultValue = "1", Description = "The version of the layout this release writes, and the newest it reads." },
                new() { Name = "Version", Type = "int", DefaultValue = "CurrentVersion", Description = "The version of the layout." },
                new() { Name = "Widgets", Type = "List<BitDashboardWidget>", DefaultValue = "[]", Description = "The widgets of the dashboard, in their order, the hidden ones among them.", LinkType = LinkType.Link, Href = "#widget" },
                new() { Name = "ToJson", Type = "string", DefaultValue = "", Description = "ToJson() - writes the layout as JSON, leaving out what is unset." },
                new() { Name = "FromJson", Type = "BitDashboardLayout", DefaultValue = "", Description = "static FromJson(json) - reads a layout ToJson wrote, skipping the members it does not know. Throws JsonException for a string that is not such JSON, and NotSupportedException for a version newer than CurrentVersion." },
            ]
        },
        new()
        {
            Id = "breakpoint",
            Title = "BitDashboardBreakpoint",
            Description = "A width of the dashboard below which its grid has fewer columns.",
            Parameters =
            [
                new() { Name = "Width", Type = "int", DefaultValue = "0", Description = "The width of the dashboard, in CSS pixels, below which its grid has Columns." },
                new() { Name = "Columns", Type = "int", DefaultValue = "0", Description = "How many columns the grid has below Width: at most the dashboard's own Columns." },
            ]
        },
        new()
        {
            Id = "strings",
            Title = "BitDashboardStrings",
            Description = "The words of the dashboard, its own and its tile layout's.",
            Parameters =
            [
                new() { Name = "TileLayout", Type = "BitTileLayoutStrings?", DefaultValue = "null", Description = "The words of the dashboard's tile layout (a resize handle's name, its instructions, the size and the place of a widget a screen reader is told). Without it, the layout's own English ones." },
                new() { Name = "Widgets", Type = "string", DefaultValue = "\"Widgets\"", Description = "What the list of the widgets is called for screen readers, when the dashboard has no AriaLabel of its own." },
                new() { Name = "Edit", Type = "string", DefaultValue = "\"Customize\"", Description = "What the edit toggle says while the dashboard is still." },
                new() { Name = "Done", Type = "string", DefaultValue = "\"Done\"", Description = "What the edit toggle says while the dashboard is being customized." },
                new() { Name = "Hide", Type = "string", DefaultValue = "\"Hide {0}\"", Description = "The name of a widget's hide button, with the widget's title ({0})." },
                new() { Name = "Remove", Type = "string", DefaultValue = "\"Remove {0}\"", Description = "The name of a widget's remove button, with the widget's title ({0})." },
                new() { Name = "WidgetHidden", Type = "string", DefaultValue = "\"{0} hidden.\"", Description = "What screen readers hear when a widget was hidden, with its title ({0})." },
                new() { Name = "WidgetRemoved", Type = "string", DefaultValue = "\"{0} removed.\"", Description = "What screen readers hear when a widget was removed, with its title ({0})." },
                new() { Name = "Catalog", Type = "string", DefaultValue = "\"Add widgets\"", Description = "What the button that opens the catalog says (beside the edit toggle, while the dashboard is customized), and the catalog's title." },
                new() { Name = "HiddenWidgets", Type = "string", DefaultValue = "\"Hidden widgets\"", Description = "The heading of the hidden widgets in the catalog." },
                new() { Name = "WidgetKinds", Type = "string", DefaultValue = "\"Widgets to add\"", Description = "The heading of the kinds of widget in the catalog." },
                new() { Name = "Show", Type = "string", DefaultValue = "\"Show\"", Description = "What a hidden widget's button in the catalog says." },
                new() { Name = "ShowWidget", Type = "string", DefaultValue = "\"Show {0}\"", Description = "The name of a hidden widget's button in the catalog, with the widget's title ({0})." },
                new() { Name = "Add", Type = "string", DefaultValue = "\"Add\"", Description = "What a kind's button in the catalog says." },
                new() { Name = "AddWidget", Type = "string", DefaultValue = "\"Add {0}\"", Description = "The name of a kind's button in the catalog, with the kind's title ({0})." },
                new() { Name = "WidgetShown", Type = "string", DefaultValue = "\"{0} shown.\"", Description = "What screen readers hear when a hidden widget was shown again, with its title ({0})." },
                new() { Name = "WidgetAdded", Type = "string", DefaultValue = "\"{0} added.\"", Description = "What screen readers hear when a widget was added, with its title ({0})." },
                new() { Name = "NothingToAdd", Type = "string", DefaultValue = "\"There are no widgets to add.\"", Description = "What the catalog says when the registry has no kinds and no widget is hidden." },
            ]
        },
        new()
        {
            Id = "class-styles",
            Title = "BitDashboardClassStyles",
            Parameters =
            [
                new() { Name = "Root", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the root element of the BitDashboard." },
                new() { Name = "Toolbar", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the bar above the widgets that holds the edit toggle of the BitDashboard." },
                new() { Name = "Widget", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for every widget of the BitDashboard." },
                new() { Name = "Header", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the header of every widget of the BitDashboard." },
                new() { Name = "Title", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the title of every widget of the BitDashboard." },
                new() { Name = "Actions", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the actions in the header of every widget of the BitDashboard." },
                new() { Name = "ActionButton", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the hide and remove buttons of every widget of the BitDashboard, while it is customized. The buttons are drawn again when the dashboard is given another Classes or Styles object, not when this one is changed in place." },
                new() { Name = "Content", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the content of every widget of the BitDashboard." },
                new() { Name = "Empty", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for what an empty BitDashboard shows." },
                new() { Name = "Catalog", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the content of the catalog panel of the BitDashboard (its hidden widgets and the kinds to add)." },
                new() { Name = "CatalogItem", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for every entry of the catalog of the BitDashboard: a hidden widget, or a kind to add." },
            ]
        },
        new()
        {
            Id = "add-event-args",
            Title = "BitDashboardWidgetAddEventArgs",
            Description = "A widget is about to be added from the catalog: change it (its title, its size) before it is added, or cancel it.",
            Parameters =
            [
                new() { Name = "Widget", Type = "BitDashboardWidget", DefaultValue = "", Description = "The widget about to be added, at the end of the widgets.", LinkType = LinkType.Link, Href = "#widget" },
                new() { Name = "Kind", Type = "BitDashboardWidgetKind", DefaultValue = "", Description = "The kind of the registry the widget is one of.", LinkType = LinkType.Link, Href = "#widget-kind" },
                new() { Name = "Cancel", Type = "bool", DefaultValue = "false", Description = "Set to true to add nothing." },
            ]
        },
        new()
        {
            Id = "remove-event-args",
            Title = "BitDashboardWidgetRemoveEventArgs",
            Description = "A widget is about to be taken off the dashboard: cancel it to keep the widget.",
            Parameters =
            [
                new() { Name = "Widget", Type = "BitDashboardWidget", DefaultValue = "", Description = "The widget about to be removed.", LinkType = LinkType.Link, Href = "#widget" },
                new() { Name = "Cancel", Type = "bool", DefaultValue = "false", Description = "Set to true to keep the widget." },
            ]
        },
    ];

    private readonly List<ComponentCssVariable> componentCssVariables =
    [
        new() { Name = "--bit-Dashboard-gap", DefaultValue = "spacing(1)", Description = "Space between the toolbar and the widgets." },
        new() { Name = "--bit-Dashboard-title-color", DefaultValue = "--bit-clr-fg-pri", Description = "A widget's title." },
    ];



    // The registry of the demo's dashboards: each kind draws its widgets with a template of its own.
    private static readonly BitDashboardWidgetKind[] kinds =
    [
        new() { Key = "revenue", Title = "Revenue", Description = "The money taken this month.", IconName = BitIconName.Money, Columns = 2, Template = w => b => b.AddContent(0, "$48,200 this month") },
        new() { Key = "orders", Title = "Orders", Description = "How many orders came in.", IconName = BitIconName.ShoppingCart, Template = w => b => b.AddContent(0, "1,284 orders") },
        new() { Key = "visitors", Title = "Visitors", Description = "Who visited the store.", IconName = BitIconName.People, Rows = 2, Template = w => b => b.AddContent(0, "32,904 visitors") },
        new() { Key = "tasks", Title = "Tasks", Description = "The tasks still open.", IconName = BitIconName.TaskList, Limits = new() { MaxColumns = 2, MaxRows = 1 }, Template = w => b => b.AddContent(0, "7 open tasks") },
    ];

    // Two widgets of one kind are two instances: Orders and Returns.
    private static List<BitDashboardWidget> Widgets() =>
    [
        new() { Id = "w1", Kind = "revenue" },
        new() { Id = "w2", Kind = "orders" },
        new() { Id = "w3", Kind = "visitors" },
        new() { Id = "w4", Kind = "tasks" },
        new() { Id = "w5", Kind = "orders", Title = "Returns" },
    ];

    private static readonly BitDashboardWidgetKind[] rtlKinds =
    [
        new() { Key = "revenue", Title = "درآمد", Columns = 2, Template = w => b => b.AddContent(0, "۴۸٬۲۰۰ دلار در این ماه") },
        new() { Key = "orders", Title = "سفارش‌ها", Template = w => b => b.AddContent(0, "۱٬۲۸۴ سفارش") },
        new() { Key = "visitors", Title = "بازدیدکنندگان", Rows = 2, Template = w => b => b.AddContent(0, "۳۲٬۹۰۴ بازدیدکننده") },
    ];

    private IList<BitDashboardWidget> basicWidgets = Widgets();
    private IList<BitDashboardWidget> templateWidgets = Widgets();
    private string lastRefreshed = "none yet";
    private IList<BitDashboardWidget> eventWidgets = Widgets();
    private bool editing;
    private string lastChange = "none yet";
    private IList<BitDashboardWidget> unknownWidgets = [.. Widgets().Take(3), new() { Id = "w9", Kind = "weather", Title = "Weather" }];
    private IList<BitDashboardWidget> columnWidgets = Widgets();
    private readonly IList<BitDashboardWidget> emptyWidgets = [];
    private readonly IList<BitDashboardWidget> disabledWidgets = Widgets();
    private IList<BitDashboardWidget> catalogWidgets = [.. Widgets().Select(w => { w.Hidden = w.Id == "w3"; return w; })];
    private bool catalogEditing = true;
    private bool catalogOpen;
    private int addedCount;
    private string lastCatalogChange = "none yet";
    private BitDashboard layoutDashboard = default!;
    private IList<BitDashboardWidget> layoutWidgets = Widgets();
    private BitDashboardLayout? savedLayout;
    private string? layoutJson;
    private string? layoutMessage;
    private IList<BitDashboardWidget> responsiveWidgets = Widgets();
    private readonly BitDashboardBreakpoint[] breakpoints = [new() { Width = 480, Columns = 1 }, new() { Width = 720, Columns = 3 }];
    private readonly BitDashboardParams[] dashboardParams =
    [
        new() { Kinds = kinds, EditToggle = true }
    ];

    private IList<BitDashboardWidget> paramsFirst = Widgets();
    private IList<BitDashboardWidget> paramsSecond = Widgets();

    private IList<BitDashboardWidget> styleWidgets = Widgets();
    private IList<BitDashboardWidget> classWidgets = Widgets();
    private IList<BitDashboardWidget> rtlWidgets = [new() { Id = "w1", Kind = "revenue" }, new() { Id = "w2", Kind = "orders" }, new() { Id = "w3", Kind = "visitors" }];

    private void Refresh(BitDashboardWidget widget) => lastRefreshed = $"{widget.Title ?? widget.Kind} ({widget.Id})";

    private void HandleWidgetMove(BitTileLayoutMoveEventArgs<BitDashboardWidget> e) => lastChange = $"{e.Item.Id} moved to #{e.NewIndex + 1}";

    private void HandleWidgetResize(BitTileLayoutResizeEventArgs<BitDashboardWidget> e) => lastChange = $"{e.Item.Id} is {e.NewColumnSpan}x{e.NewRowSpan}";

    private string NewCatalogWidgetId(BitDashboardWidgetKind kind) => $"{kind.Key}-{++addedCount}";

    private void HandleWidgetAdd(BitDashboardWidgetAddEventArgs e) => lastCatalogChange = $"{e.Widget.Id} added";

    private void SaveLayout()
    {
        savedLayout = layoutDashboard.GetLayout();
        layoutMessage = "Saved.";
    }

    private async Task RestoreLayout()
    {
        layoutMessage = await layoutDashboard.ApplyLayoutAsync(savedLayout) ? "Restored." : "Not restored: see the log.";
    }

    private void ExportLayout() => layoutJson = layoutDashboard.ExportLayout();

    private async Task ImportLayout()
    {
        // A string that is not a layout it can restore leaves the widgets as they are, answers false, and says why in the log.
        layoutMessage = await layoutDashboard.ImportLayoutAsync(layoutJson ?? "") ? "Imported." : "Not imported: see the log.";
    }

    // Revenue stays: its remove is canceled.
    private void HandleWidgetRemove(BitDashboardWidgetRemoveEventArgs e)
    {
        e.Cancel = e.Widget.Kind == "revenue";
        lastCatalogChange = e.Cancel ? $"{e.Widget.Id} cannot be removed" : $"{e.Widget.Id} removed";
    }
}