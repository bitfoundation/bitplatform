namespace Bit.BlazorUI.Demo.Client.Core.Pages.Components.Buttons.MenuButton;

public partial class _BitMenuButtonItemDemo
{
    private string? eventsChangedItem;
    private string? eventsClickedItem;

    private bool itemToggled;
    private bool itemToggledValue;

    private BitMenuButtonItem twoWaySelectedItem = default!;

    private bool oneWayIsOpen;
    private bool twoWayIsOpen;

    private bool itemLoading;

    private string? submenuClickedItem;

    private string? contextClickedItem;
    private BitMenuButton<BitMenuButtonItem> contextMenuButton = default!;

    private readonly BitMenuButtonParams[] menuButtonParams =
    [
        new()
        {
            Variant = BitVariant.Outline,
            IconName = BitIconName.Filter
        }
    ];

    private static List<BitMenuButtonItem> basicItems =
    [
        new() { Text = "Item A", Key = "A" },
        new() { Text = "Item B", Key = "B", IsDisabled = true },
        new() { Text = "Item C", Key = "C" }
    ];

    private static List<BitMenuButtonItem> basicItemsIcon =
    [
        new() { Text = "Item A", Key = "A", IconName = BitIconName.Emoji },
        new() { Text = "Item B", Key = "B", IconName = BitIconName.Emoji, IsDisabled = true },
        new() { Text = "Item C", Key = "C", IconName = BitIconName.Emoji2 }
    ];

    private static List<BitMenuButtonItem> itemStyleClassItems =
    [
        new() { Text = "Item A (Default)", Key = "A", IconName = BitIconName.Emoji, Style = "color: brown"  },
        new() { Text = "Item C (Styled)", Key = "B", IconName = BitIconName.Emoji, Style = "color: #b31b00; border-color: brown; background-color: peachpuff;" },
        new() { Text = "Item B (Classed)", Key = "C", IconName = BitIconName.Emoji2, Class = "custom-item" }
    ];

    private static List<BitMenuButtonItem> destructiveItems =
    [
        new() { Text = "Edit", Key = "edit", IconName = BitIconName.Edit },
        new() { Text = "Duplicate", Key = "duplicate", IconName = BitIconName.Copy },
        new() { IsSeparator = true },
        new()
        {
            Text = "Delete",
            Key = "delete",
            IconName = BitIconName.Delete,
            Style = "--bit-MenuButton-item-color: var(--bit-clr-err);"
        }
    ];

    private static List<BitMenuButtonItem> basicItemsOnClick =
    [
        new() { Text = "Item A", Key = "A", IconName = BitIconName.Emoji },
        new() { Text = "Item B", Key = "B", IconName = BitIconName.Emoji, IsDisabled = true },
        new() { Text = "Item C", Key = "C", IconName = BitIconName.Emoji2 }
    ];

    private static List<BitMenuButtonItem> itemTemplateItems =
    [
        new() { Text = "Add", Key = "add-key", IconName = BitIconName.Add },
        new() { Text = "Edit", Key = "edit-key", IconName = BitIconName.Edit },
        new() { Text = "Delete", Key = "delete-key", IconName = BitIconName.Delete }
    ];

    private static List<BitMenuButtonItem> isSelectedItems =
    [
        new() { Text = "Item A", Key = "A", IconName = BitIconName.Emoji },
        new() { Text = "Item B", Key = "B", IconName = BitIconName.Emoji },
        new() { Text = "Item C", Key = "C", IconName = BitIconName.Emoji2, IsSelected = true }
    ];

    private static List<BitMenuButtonItem> externalIconItems =
    [
        new() { Text = "Add", Icon = "fa-solid fa-plus" },
        new() { Text = "Edit", Icon = BitIconInfo.Css("fa-solid fa-pen") },
        new() { Text = "Delete", Icon = BitIconInfo.Fa("solid trash") }
    ];

    private static List<BitMenuButtonItem> groupedItems =
    [
        new() { Text = "Document", IsHeader = true },
        new() { Text = "New", Key = "new", IconName = BitIconName.Add, SecondaryText = "Ctrl+N" },
        new() { Text = "Open", Key = "open", IconName = BitIconName.OpenFile, SecondaryText = "Ctrl+O" },
        new() { IsSeparator = true },
        new() { Text = "Save", Key = "save", IconName = BitIconName.Save, SecondaryText = "Ctrl+S" },
        new() { Text = "Save as", Key = "save-as", IconName = BitIconName.SaveAs },
        new() { IsSeparator = true },
        new() { Text = "Danger zone", IsHeader = true },
        new() { Text = "Delete", Key = "delete", IconName = BitIconName.Delete, SecondaryText = "Del" }
    ];

    private static List<BitMenuButtonItem> checkableItems =
    [
        new() { Text = "Name", Key = "name", Checkable = true, IsChecked = true },
        new() { Text = "Status", Key = "status", Checkable = true, IsChecked = true },
        new() { Text = "Owner", Key = "owner", Checkable = true },
        new() { Text = "Reset to defaults", Key = "reset", IconName = BitIconName.Refresh }
    ];

    private static List<BitMenuButtonItem> checkableItems2 =
    [
        new() { Text = "Wrap lines", Key = "wrap", Checkable = true, IsChecked = true },
        new() { Text = "Show whitespace", Key = "whitespace", Checkable = true }
    ];

    private static List<BitMenuButtonItem> submenuItems =
    [
        new() { Text = "Text box", Key = "text", IconName = BitIconName.TextBox },
        new()
        {
            Text = "Chart", Key = "chart", IconName = BitIconName.BarChart4,
            ChildItems =
            [
                new() { Text = "Common", IsHeader = true },
                new() { Text = "Bar", Key = "bar", IconName = BitIconName.BarChartHorizontal },
                new() { Text = "Line", Key = "line", IconName = BitIconName.LineChart },
                new() { IsSeparator = true },
                new()
                {
                    Text = "More", Key = "more", IconName = BitIconName.More,
                    ChildItems =
                    [
                        new() { Text = "Scatter", Key = "scatter" },
                        new() { Text = "Bubble", Key = "bubble", IsDisabled = true }
                    ]
                }
            ]
        },
        new() { Text = "Table", Key = "table", IconName = BitIconName.Table }
    ];

    private static List<BitMenuButtonItem> shareItems =
    [
        new() { Text = "Copy link", Key = "copy", IconName = BitIconName.Link, SecondaryText = "Ctrl+C" },
        new()
        {
            Text = "Send to", Key = "send", IconName = BitIconName.Send,
            ChildItems =
            [
                new() { Text = "Email", Key = "email", IconName = BitIconName.Mail, SecondaryText = "Ctrl+E" },
                new() { Text = "Teams", Key = "teams", IconName = BitIconName.TeamsLogo },
                new() { Text = "Printer", Key = "printer", IconName = BitIconName.Print, IsDisabled = true }
            ]
        }
    ];

    private static List<BitMenuButtonItem> sortItems =
    [
        new() { Text = "Name", Key = "name", RadioGroup = "sort", IsChecked = true },
        new() { Text = "Date modified", Key = "date", RadioGroup = "sort" },
        new() { Text = "Size", Key = "size", RadioGroup = "sort" }
    ];

    private static List<BitMenuButtonItem> ariaLabelItems =
    [
        new() { Key = "share", IconName = BitIconName.Share, AriaLabel = "Share this page" },
        new() { Key = "print", IconName = BitIconName.Print, AriaLabel = "Print this page" }
    ];

    private static List<BitMenuButtonItem> longItems =
        Enumerable.Range(1, 20).Select(i => new BitMenuButtonItem { Text = $"Item {i}", Key = i.ToString() }).ToList();

    private static List<BitMenuButtonItem> linkItems =
    [
        new() { Text = "bit platform", Key = "bit", IconName = BitIconName.Globe, Href = "https://bitplatform.dev", Target = "_blank", Title = "The bit platform website" },
        new() { Text = "GitHub repo", Key = "github", IconName = BitIconName.Link, Href = "https://github.com/bitfoundation/bitplatform", Target = "_blank", Title = "The bit platform GitHub repository" },
        new() { IsSeparator = true },
        new() { Text = "Item C", Key = "C", IconName = BitIconName.Emoji2, Title = "A regular item" }
    ];

    private static List<BitMenuButtonItem> dropDirectionItems =
        Enumerable.Range(1, 8).Select(i => new BitMenuButtonItem { Text = $"Item {i}", Key = i.ToString() }).ToList();

    private static List<BitMenuButtonItem> responsiveItems =
    [
        new() { Text = "Copy link", Key = "copy", IconName = BitIconName.Link },
        new() { Text = "Email", Key = "email", IconName = BitIconName.Mail },
        new() { Text = "Download", Key = "download", IconName = BitIconName.Download },
        new() { IsSeparator = true },
        new() { Text = "Report", Key = "report", IconName = BitIconName.Flag }
    ];

    private static List<BitMenuButtonItem> contextItems =
    [
        new() { Text = "Cut", Key = "cut", IconName = BitIconName.Cut },
        new() { Text = "Copy", Key = "copy", IconName = BitIconName.Copy },
        new() { Text = "Paste", Key = "paste", IconName = BitIconName.Paste },
        new() { IsSeparator = true },
        new() { Text = "Delete", Key = "delete", IconName = BitIconName.Delete }
    ];

    private static List<BitMenuButtonItem> navigationItems =
    [
        new()
        {
            Text = "MenuButton", Key = "menubutton", IconName = BitIconName.ContextMenu,
            Description = "A button that opens a menu of actions or links",
            Href = "/components/menubutton", Match = BitNavMatch.Exact
        },
        new()
        {
            Text = "DropMenu", Key = "dropmenu", IconName = BitIconName.Dropdown,
            Description = "A button that opens any content",
            Href = "/components/dropmenu", Match = BitNavMatch.Exact
        },
        new()
        {
            Text = "Navs", Key = "navs", IconName = BitIconName.Nav2DMapView,
            Description = "The ways around an app",
            ChildItems =
            [
                new() { Text = "Nav", Key = "nav", Description = "A tree of links", Href = "/components/nav", Match = BitNavMatch.Exact },
                new() { Text = "NavBar", Key = "navbar", Description = "A bar of links", Href = "/components/navbar", Match = BitNavMatch.Exact },
                new() { Text = "Breadcrumb", Key = "breadcrumb", Description = "The path to the current page", Href = "/components/breadcrumb", Match = BitNavMatch.Exact }
            ]
        }
    ];

    private static List<BitMenuButtonItem> rtlItemsIcon =
    [
        new() { Text = "گزینه الف", Key = "A", IconName = BitIconName.Emoji },
        new() { Text = "گزینه ب", Key = "B", IconName = BitIconName.Emoji },
        new() { Text = "گزینه ج", Key = "C", IconName = BitIconName.Emoji2 }
    ];

    private static IEnumerable<BitChoiceGroupItem<BitMenuButtonItem>> choiceGroupItems =
        basicItems.Select(i => new BitChoiceGroupItem<BitMenuButtonItem>() { Id = i.Key, Text = i.Text, IsDisabled = i.IsDisabled, Value = i });

    protected override void OnInitialized()
    {
        twoWaySelectedItem = basicItems[2];

        // The item's own OnClick is a plain Action the component invokes directly, so it can run off
        // the renderer's dispatcher - StateHasChanged called raw from here throws under Blazor Server.
        Action<BitMenuButtonItem> onClick = item =>
        {
            eventsClickedItem = $"{item.Text}";
            _ = InvokeAsync(StateHasChanged);
        };

        basicItemsOnClick.ForEach(i => i.OnClick = onClick);

        checkableItems[^1].OnClick = _ =>
        {
            checkableItems[0].IsChecked = true;
            checkableItems[1].IsChecked = true;
            checkableItems[2].IsChecked = false;
        };
    }

    private async Task HandleOnSaveClick() => await Task.Delay(2000);

    private async Task HandleOnRefreshClick() => await Task.Delay(2000);
}
