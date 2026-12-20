namespace Bit.BlazorUI.Demo.Client.Core.Pages.Components.Buttons.MenuButton;

public partial class _BitMenuButtonCustomDemo
{
    private readonly string example1RazorCode = @"
<BitMenuButton Text=""MenuButton"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" />";

    private readonly string example1CsharpCode = @"
public class Operation
{
    public string? Id { get; set; }
    public string? Name { get; set; }
    public string? Image { get; set; }
    public bool Disabled { get; set; }
}

private List<Operation> basicCustoms =
[
    new() { Name = ""Custom A"", Id = ""A"" },
    new() { Name = ""Custom B"", Id = ""B"", Disabled = true },
    new() { Name = ""Custom C"", Id = ""C"" }
];

private BitMenuButtonNameSelectors<Operation> nameSelectors = new()
{
    Text = { Name = nameof(Operation.Name) },
    Key = { Name = nameof(Operation.Id) },
    IconName = { Name = nameof(Operation.Image) },
    IsDisabled = { Selector = m => m.Disabled }
};";

    private readonly string example2RazorCode = @"
<BitMenuButton Text=""Split"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Split />";

    private readonly string example2CsharpCode = @"
public class Operation
{
    public string? Id { get; set; }
    public string? Name { get; set; }
    public string? Image { get; set; }
    public bool Disabled { get; set; }
}

private List<Operation> basicCustoms =
[
    new() { Name = ""Custom A"", Id = ""A"" },
    new() { Name = ""Custom B"", Id = ""B"", Disabled = true },
    new() { Name = ""Custom C"", Id = ""C"" }
];

private BitMenuButtonNameSelectors<Operation> nameSelectors = new()
{
    Text = { Name = nameof(Operation.Name) },
    Key = { Name = nameof(Operation.Id) },
    IconName = { Name = nameof(Operation.Image) },
    IsDisabled = { Selector = m => m.Disabled }
};";

    private readonly string example3RazorCode = @"
<BitMenuButton Text=""Fill"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" />
<BitMenuButton Text=""Outline"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" />
<BitMenuButton Text=""Text"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" />

<BitMenuButton Text=""Fill"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" Disabled />
<BitMenuButton Text=""Outline"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" Disabled />
<BitMenuButton Text=""Text"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" Disabled />

<BitMenuButton Text=""Fill"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" Split />
<BitMenuButton Text=""Outline"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" Split />
<BitMenuButton Text=""Text"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" Split />

<BitMenuButton Text=""Fill"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" Disabled Split />
<BitMenuButton Text=""Outline"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" Disabled Split />
<BitMenuButton Text=""Text"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" Disabled Split />";

    private readonly string example3CsharpCode = @"
public class Operation
{
    public string? Id { get; set; }
    public string? Name { get; set; }
    public string? Image { get; set; }
    public bool Disabled { get; set; }
}

private List<Operation> basicCustoms =
[
    new() { Name = ""Custom A"", Id = ""A"" },
    new() { Name = ""Custom B"", Id = ""B"", Disabled = true },
    new() { Name = ""Custom C"", Id = ""C"" }
];

private BitMenuButtonNameSelectors<Operation> nameSelectors = new()
{
    Text = { Name = nameof(Operation.Name) },
    Key = { Name = nameof(Operation.Id) },
    IconName = { Name = nameof(Operation.Image) },
    IsDisabled = { Selector = m => m.Disabled }
};";

    private readonly string example4RazorCode = @"
<BitMenuButton Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" Sticky />
<BitMenuButton Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" Split Sticky />

<BitMenuButton Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" Sticky />
<BitMenuButton Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" Split Sticky />

<BitMenuButton Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" Sticky />
<BitMenuButton Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" Split Sticky />";

    private readonly string example4CsharpCode = @"
public class Operation
{
    public string? Id { get; set; }
    public string? Name { get; set; }
    public string? Image { get; set; }
    public bool Disabled { get; set; }
}

private List<Operation> basicCustoms =
[
    new() { Name = ""Custom A"", Id = ""A"" },
    new() { Name = ""Custom B"", Id = ""B"", Disabled = true },
    new() { Name = ""Custom C"", Id = ""C"" }
];

private BitMenuButtonNameSelectors<Operation> nameSelectors = new()
{
    Text = { Name = nameof(Operation.Name) },
    Key = { Name = nameof(Operation.Id) },
    IconName = { Name = nameof(Operation.Image) },
    IsDisabled = { Selector = m => m.Disabled }
};";

    private readonly string example5RazorCode = @"
<BitMenuButton Text=""IconName"" Items=""basicIconCustoms"" NameSelectors=""nameSelectors"" IconName=""@BitIconName.Edit"" />
<BitMenuButton Text=""ChevronDownIconName"" Items=""basicIconCustoms"" NameSelectors=""nameSelectors"" ChevronDownIconName=""@BitIconName.DoubleChevronDown"" Split />

<BitMenuButton Text=""No icon"" Items=""basicIconCustoms"" NameSelectors=""nameSelectors"" IconName=""@BitIconName.Edit"" NoIcon />
<BitMenuButton Sticky Items=""basicIconCustoms"" NameSelectors=""nameSelectors"" NoIcon />

<BitMenuButton IconOnly AriaLabel=""More actions"" IconName=""@BitIconName.More"" Items=""basicIconCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" />
<BitMenuButton IconOnly AriaLabel=""More actions"" IconName=""@BitIconName.More"" Items=""basicIconCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" />
<BitMenuButton IconOnly Split AriaLabel=""Save"" IconName=""@BitIconName.Save"" Items=""basicIconCustoms"" NameSelectors=""nameSelectors"" />";

    private readonly string example5CsharpCode = @"
public class Operation
{
    public string? Id { get; set; }
    public string? Name { get; set; }
    public string? Image { get; set; }
    public bool Disabled { get; set; }
}

private static List<Operation> basicIconCustoms =
[
    new() { Name = ""Custom A"", Id = ""A"", Image = BitIconName.Emoji },
    new() { Name = ""Custom B"", Id = ""B"", Image = BitIconName.Emoji, Disabled = true },
    new() { Name = ""Custom C"", Id = ""C"", Image = BitIconName.Emoji2 }
];

private BitMenuButtonNameSelectors<Operation> nameSelectors = new()
{
    Text = { Name = nameof(Operation.Name) },
    Key = { Name = nameof(Operation.Id) },
    IconName = { Name = nameof(Operation.Image) },
    IsDisabled = { Selector = m => m.Disabled }
};";

    private readonly string example6RazorCode = @"
<BitMenuButton Text=""Primary"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Background=""BitColorKind.Primary"" />
<BitMenuButton Text=""Secondary"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Background=""BitColorKind.Secondary"" />
<BitMenuButton Text=""Tertiary"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Background=""BitColorKind.Tertiary"" />
<BitMenuButton Text=""Transparent"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Background=""BitColorKind.Transparent"" />

<BitMenuButton Text=""Scrolling menu"" Items=""longCustoms"" NameSelectors=""nameSelectors"" MaxHeight=""10rem"" />";

    private readonly string example6CsharpCode = @"
private List<Operation> basicCustoms =
[
    new() { Name = ""Custom A"", Id = ""A"" },
    new() { Name = ""Custom B"", Id = ""B"", Disabled = true },
    new() { Name = ""Custom C"", Id = ""C"" }
];

private List<Operation> longCustoms =
    Enumerable.Range(1, 20).Select(i => new Operation { Name = $""Custom {i}"", Id = i.ToString() }).ToList();

private BitMenuButtonNameSelectors<Operation> nameSelectors = new()
{
    Text = { Name = nameof(Operation.Name) },
    Key = { Name = nameof(Operation.Id) },
    IconName = { Name = nameof(Operation.Image) },
    IsDisabled = { Selector = m => m.Disabled }
};";

    private readonly string example7RazorCode = @"
<BitMenuButton Text=""Toggle"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Split Toggle />

<BitMenuButton Text=""DefaultToggled"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Split Toggle DefaultToggled=""true"" />

<BitMenuButton Text=""Fill"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Split Toggle Variant=""BitVariant.Fill"" DefaultToggled=""true"" />
<BitMenuButton Text=""Outline"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Split Toggle Variant=""BitVariant.Outline"" DefaultToggled=""true"" />
<BitMenuButton Text=""Text"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Split Toggle Variant=""BitVariant.Text"" DefaultToggled=""true"" />

<BitMenuButton Text=""Fill"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Split Toggle Variant=""BitVariant.Fill"" />
<BitMenuButton Text=""Outline"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Split Toggle Variant=""BitVariant.Outline"" />
<BitMenuButton Text=""Text"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Split Toggle Variant=""BitVariant.Text"" />

<BitMenuButton Text=""Two-way"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Split Toggle @bind-Toggled=""customToggled"" />
<BitCheckbox Label=""Toggled"" @bind-Value=""customToggled"" />

<div>OnToggleChange: @customToggledValue</div>
<BitMenuButton Text=""OnToggleChange"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Split Toggle OnToggleChange=""v => customToggledValue = v"" />";

    private readonly string example7CsharpCode = @"
private bool customToggled;
private bool customToggledValue;

private List<Operation> basicCustoms =
[
    new() { Name = ""Custom A"", Id = ""A"" },
    new() { Name = ""Custom B"", Id = ""B"", Disabled = true },
    new() { Name = ""Custom C"", Id = ""C"" }
];

private BitMenuButtonNameSelectors<Operation> nameSelectors = new()
{
    Text = { Name = nameof(Operation.Name) },
    Key = { Name = nameof(Operation.Id) },
    IconName = { Name = nameof(Operation.Image) },
    IsDisabled = { Selector = m => m.Disabled }
};";

    private readonly string example8RazorCode = @"
<BitMenuButton Text=""Columns"" Items=""checkableCustoms"" NameSelectors=""nameSelectors""
               IconName=""@BitIconName.ColumnVerticalSection"" CloseOnItemClick=""false""
               OnClick=""(Operation _) => StateHasChanged()"" />

<BitMenuButton Text=""Closes on click"" Items=""checkableCustoms2"" NameSelectors=""nameSelectors""
               Variant=""BitVariant.Outline"" CheckIconName=""@BitIconName.CheckboxCompositeReversed"" />

<BitMenuButton Text=""Sort by"" Items=""sortCustoms"" NameSelectors=""nameSelectors""
               Variant=""BitVariant.Text"" IconName=""@BitIconName.Sort""
               OnClick=""(Operation _) => StateHasChanged()"" />

<div>
    Visible columns: @string.Join("", "", checkableCustoms.Where(i => i.Checked).Select(i => i.Name)),
    sorted by @(sortCustoms.FirstOrDefault(i => i.Checked)?.Name)
</div>";

    private readonly string example8CsharpCode = @"
public class Operation
{
    public string? Id { get; set; }
    public string? Name { get; set; }
    public string? Image { get; set; }
    public bool Disabled { get; set; }
    public bool IsDivider { get; set; }
    public bool Checkable { get; set; }
    public bool Checked { get; set; }
    public string? SortGroup { get; set; }
}

private BitMenuButtonNameSelectors<Operation> nameSelectors = new()
{
    Text = { Name = nameof(Operation.Name) },
    Key = { Name = nameof(Operation.Id) },
    IconName = { Name = nameof(Operation.Image) },
    Checkable = { Name = nameof(Operation.Checkable) },
    IsChecked = { Name = nameof(Operation.Checked) },
    RadioGroup = { Name = nameof(Operation.SortGroup) },
    OnClick = { Name = nameof(Operation.Clicked) }
};

private List<Operation> checkableCustoms =
[
    new() { Name = ""Name"", Id = ""name"", Checkable = true, Checked = true },
    new() { Name = ""Status"", Id = ""status"", Checkable = true, Checked = true },
    new() { Name = ""Owner"", Id = ""owner"", Checkable = true },
    new() { Name = ""Reset to defaults"", Id = ""reset"", Image = BitIconName.Refresh }
];

private List<Operation> checkableCustoms2 =
[
    new() { Name = ""Wrap lines"", Id = ""wrap"", Checkable = true, Checked = true },
    new() { Name = ""Show whitespace"", Id = ""whitespace"", Checkable = true }
];

private List<Operation> sortCustoms =
[
    new() { Name = ""Name"", Id = ""name"", SortGroup = ""sort"", Checked = true },
    new() { Name = ""Date modified"", Id = ""date"", SortGroup = ""sort"" },
    new() { Name = ""Size"", Id = ""size"", SortGroup = ""sort"" }
];

protected override void OnInitialized()
{
    checkableCustoms[^1].Clicked = _ =>
    {
        checkableCustoms[0].Checked = true;
        checkableCustoms[1].Checked = true;
        checkableCustoms[2].Checked = false;
    };
}";

    private readonly string example9RazorCode = @"
<style>
    .item-template-box {
        display: flex;
        width: 100%;
    }
</style>


<BitMenuButton Items=""basicCustoms"" NameSelectors=""nameSelectors"">
    <HeaderTemplate>
        <div style=""font-weight: bold; color: var(--bit-clr-pri-text);"">
            Custom Header!
        </div>
    </HeaderTemplate>
</BitMenuButton>

<BitMenuButton Text=""Customs"" Items=""itemTemplateCustoms"" NameSelectors=""nameSelectors"" Split>
    <ItemTemplate Context=""item"">
        <div class=""item-template-box"">
            <span style=""color:brown"">@item.Name (@item.Id)</span>
        </div>
    </ItemTemplate>
</BitMenuButton>

<BitMenuButton Text=""Customs"" Items=""itemTemplateCustoms2"" NameSelectors=""nameSelectors"" />";

    private readonly string example9CsharpCode = @"
public class Operation
{
    public string? Id { get; set; }
    public string? Name { get; set; }
    public string? Image { get; set; }
    public bool Disabled { get; set; }
    public RenderFragment<Operation>? Fragment { get; set; }
}

private List<Operation> basicCustoms =
[
    new() { Name = ""Custom A"", Id = ""A"" },
    new() { Name = ""Custom B"", Id = ""B"", Disabled = true },
    new() { Name = ""Custom C"", Id = ""C"" }
];

private List<Operation> itemTemplateCustoms =
[
    new() { Name = ""Add"", Id = ""add-key"", Image = BitIconName.Add },
    new() { Name = ""Edit"", Id = ""edit-key"", Image = BitIconName.Edit },
    new() { Name = ""Delete"", Id = ""delete-key"", Image = BitIconName.Delete }
];

private List<Operation> itemTemplateCustoms2 = 
[
    new()
    {
        Name = ""Add"", Id = ""add-key"", Image = BitIconName.Add,
        Fragment = (item => @<div class=""item-template-box"" style=""color:green"">@item.Name (@item.Id)</div>)
    },
    new()
    {
        Name = ""Edit"", Id = ""edit-key"", Image = BitIconName.Edit,
        Fragment = (item => @<div class=""item-template-box"" style=""color:yellow"">@item.Name (@item.Id)</div>)
    },
    new()
    {
        Name = ""Delete"", Id = ""delete-key"", Image = BitIconName.Delete,
        Fragment = (item => @<div class=""item-template-box"" style=""color:red"">@item.Name (@item.Id)</div>)
    }
];

private BitMenuButtonNameSelectors<Operation> nameSelectors = new()
{
    Text = { Name = nameof(Operation.Name) },
    Key = { Name = nameof(Operation.Id) },
    IconName = { Name = nameof(Operation.Image) },
    IsDisabled = { Selector = m => m.Disabled },
    Template = { Name = nameof(Operation.Fragment) }
};";

    private readonly string example10RazorCode = @"
<BitMenuButton Text=""Customs"" Items=""basicCustoms"" NameSelectors=""nameSelectors""
               OnChange=""(Operation item) => eventsChangedCustom = item?.Id""
               OnClick=""(Operation item) => eventsClickedCustom = item?.Id"" />

<BitMenuButton Split Text=""Customs"" Items=""basicCustomsOnClick"" NameSelectors=""nameSelectors""
               OnChange=""(Operation item) => eventsChangedCustom = item?.Id""
               OnClick=""@((Operation item) => eventsClickedCustom = ""Main button clicked"")"" />

<BitMenuButton Sticky Items=""basicCustoms"" NameSelectors=""nameSelectors""
               OnChange=""(Operation item) => eventsChangedCustom = item?.Id""
               OnClick=""(Operation item) => eventsClickedCustom = item?.Id"" />

<BitMenuButton Sticky Split Items=""basicCustomsOnClick"" NameSelectors=""nameSelectors""
               OnChange=""(Operation item) => eventsChangedCustom = item?.Id""
               OnClick=""(Operation item) => eventsClickedCustom = item?.Id"" />

<div>Changed custom item: @eventsChangedCustom</div>
<div>Clicked custom item: @eventsClickedCustom</div>";

    private readonly string example10CsharpCode = @"
public class Operation
{
    public string? Id { get; set; }
    public string? Name { get; set; }
    public string? Image { get; set; }
    public bool Disabled { get; set; }
    public Action<Operation>? Clicked { get; set; }
}

private List<Operation> basicCustoms =
[
    new() { Name = ""Custom A"", Id = ""A"" },
    new() { Name = ""Custom B"", Id = ""B"", Disabled = true },
    new() { Name = ""Custom C"", Id = ""C"" }
];

private List<Operation> basicCustomsOnClick =
[
    new() { Name = ""Custom A"", Id = ""A"", Image = BitIconName.Emoji },
    new() { Name = ""Custom B"", Id = ""B"", Image = BitIconName.Emoji },
    new() { Name = ""Custom C"", Id = ""C"", Image = BitIconName.Emoji2 }
];

private BitMenuButtonNameSelectors<Operation> nameSelectors = new()
{
    Text = { Name = nameof(Operation.Name) },
    Key = { Name = nameof(Operation.Id) },
    IconName = { Name = nameof(Operation.Image) },
    IsDisabled = { Selector = m => m.Disabled },
    OnClick = { Name = nameof(Operation.Clicked) }
};

protected override void OnInitialized()
{
    // The item's own handler is a plain Action the component invokes directly, so it can run off
    // the renderer's dispatcher - StateHasChanged called raw from here throws under Blazor Server.
    Action<Operation> onClick = item =>
    {
        eventsClickedCustom = $""{item.Name}"";
        _ = InvokeAsync(StateHasChanged);
    };

    basicCustomsOnClick.ForEach(i => i.Clicked = onClick);
}";

    private readonly string example11RazorCode = @"
<BitMenuButton Split Sticky Items=""basicCustoms"" DefaultSelectedItem=""basicCustoms[1]"" NameSelectors=""nameSelectors"" />

<BitMenuButton Sticky Items=""basicCustoms"" NameSelectors=""nameSelectors"" @bind-SelectedItem=""twoWaySelectedCustom"" />
<BitChoiceGroup Horizontal Items=""@choiceGroupCustoms"" @bind-Value=""@twoWaySelectedCustom"" />

<BitMenuButton Sticky Items=""isSelectedCustoms"" NameSelectors=""nameSelectors"" />

<BitMenuButton Sticky Items=""basicCustoms"" NameSelectors=""nameSelectors"" IsOpen=""oneWayIsOpen"" />
<BitCheckbox Label=""One-way IsOpen"" @bind-Value=""oneWayIsOpen"" OnChange=""async _ => { await Task.Delay(2000); oneWayIsOpen = false; }"" />

<BitMenuButton Sticky Items=""basicCustoms"" NameSelectors=""nameSelectors"" @bind-IsOpen=""twoWayIsOpen"" />
<BitCheckbox Label=""Two-way IsOpen"" @bind-Value=""twoWayIsOpen"" />";

    private readonly string example11CsharpCode = @"
private Operation twoWaySelectedCustom = default!;
private bool oneWayIsOpen;
private bool twoWayIsOpen;

public class Operation
{
    public string? Id { get; set; }
    public string? Name { get; set; }
    public string? Image { get; set; }
    public bool Disabled { get; set; }
}

private List<Operation> basicCustoms =
[
    new() { Name = ""Custom A"", Id = ""A"" },
    new() { Name = ""Custom B"", Id = ""B"", Disabled = true },
    new() { Name = ""Custom C"", Id = ""C"" }
];

private static List<Operation> isSelectedCustoms =
[
    new() { Name = ""Custom A"", Id = ""A"", Image = BitIconName.Emoji },
    new() { Name = ""Custom B"", Id = ""B"", Image = BitIconName.Emoji },
    new() { Name = ""Custom C"", Id = ""C"", Image = BitIconName.Emoji2, IsSelected = true }
];

private BitMenuButtonNameSelectors<Operation> nameSelectors = new()
{
    Text = { Name = nameof(Operation.Name) },
    Key = { Name = nameof(Operation.Id) },
    IconName = { Name = nameof(Operation.Image) },
    IsDisabled = { Selector = m => m.Disabled }
};";

    private readonly string example12RazorCode = @"
<BitMenuButton Text=""File"" Items=""groupedCustoms"" IconName=""@BitIconName.OpenFile"" NameSelectors=""nameSelectors"" />
<BitMenuButton Split Sticky Items=""groupedCustoms"" NameSelectors=""nameSelectors"" />";

    private readonly string example12CsharpCode = @"
public class Operation
{
    public string? Id { get; set; }
    public string? Name { get; set; }
    public string? Image { get; set; }
    public bool Disabled { get; set; }
    public bool IsDivider { get; set; }
    public bool IsGroupLabel { get; set; }
    public string? Shortcut { get; set; }
}

private List<Operation> groupedCustoms =
[
    new() { Name = ""Document"", IsGroupLabel = true },
    new() { Name = ""New"", Id = ""new"", Image = BitIconName.Add, Shortcut = ""Ctrl+N"" },
    new() { Name = ""Open"", Id = ""open"", Image = BitIconName.OpenFile, Shortcut = ""Ctrl+O"" },
    new() { IsDivider = true },
    new() { Name = ""Save"", Id = ""save"", Image = BitIconName.Save, Shortcut = ""Ctrl+S"" },
    new() { Name = ""Save as"", Id = ""save-as"", Image = BitIconName.SaveAs },
    new() { IsDivider = true },
    new() { Name = ""Danger zone"", IsGroupLabel = true },
    new() { Name = ""Delete"", Id = ""delete"", Image = BitIconName.Delete, Shortcut = ""Del"" }
];

private BitMenuButtonNameSelectors<Operation> nameSelectors = new()
{
    Text = { Name = nameof(Operation.Name) },
    Key = { Name = nameof(Operation.Id) },
    IconName = { Name = nameof(Operation.Image) },
    IsDisabled = { Selector = m => m.Disabled },
    IsSeparator = { Name = nameof(Operation.IsDivider) },
    IsHeader = { Name = nameof(Operation.IsGroupLabel) },
    SecondaryText = { Name = nameof(Operation.Shortcut) }
};";

    private readonly string example13RazorCode = @"
<BitMenuButton Text=""Links"" Items=""linkCustoms"" IconName=""@BitIconName.Globe"" NameSelectors=""nameSelectors"" />";

    private readonly string example13CsharpCode = @"
public class Operation
{
    public string? Id { get; set; }
    public string? Name { get; set; }
    public string? Image { get; set; }
    public bool Disabled { get; set; }
    public bool IsDivider { get; set; }
    public string? Url { get; set; }
    public string? UrlTarget { get; set; }
    public string? Tooltip { get; set; }
}

private static List<Operation> linkCustoms =
[
    new() { Name = ""bit platform"", Id = ""bit"", Image = BitIconName.Globe, Url = ""https://bitplatform.dev"", UrlTarget = ""_blank"", Tooltip = ""The bit platform website"" },
    new() { Name = ""GitHub repo"", Id = ""github"", Image = BitIconName.Link, Url = ""https://github.com/bitfoundation/bitplatform"", UrlTarget = ""_blank"", Tooltip = ""The bit platform GitHub repository"" },
    new() { IsDivider = true },
    new() { Name = ""Custom C"", Id = ""C"", Image = BitIconName.Emoji2, Tooltip = ""A regular item"" }
];

private BitMenuButtonNameSelectors<Operation> nameSelectors = new()
{
    Text = { Name = nameof(Operation.Name) },
    Key = { Name = nameof(Operation.Id) },
    IconName = { Name = nameof(Operation.Image) },
    IsDisabled = { Selector = m => m.Disabled },
    IsSeparator = { Name = nameof(Operation.IsDivider) },
    Href = { Name = nameof(Operation.Url) },
    Target = { Name = nameof(Operation.UrlTarget) },
    Title = { Name = nameof(Operation.Tooltip) }
};";

    private readonly string example14RazorCode = @"
<BitMenuButton Text=""Full width"" Items=""basicIconCustoms"" NameSelectors=""nameSelectors"" FullWidth />
<BitMenuButton Text=""Full width split"" Items=""basicIconCustoms"" NameSelectors=""nameSelectors"" FullWidth Split />";

    private readonly string example14CsharpCode = @"
public class Operation
{
    public string? Id { get; set; }
    public string? Name { get; set; }
    public string? Image { get; set; }
    public bool Disabled { get; set; }
}

private static List<Operation> basicIconCustoms =
[
    new() { Name = ""Custom A"", Id = ""A"", Image = BitIconName.Emoji },
    new() { Name = ""Custom B"", Id = ""B"", Image = BitIconName.Emoji, Disabled = true },
    new() { Name = ""Custom C"", Id = ""C"", Image = BitIconName.Emoji2 }
];

private BitMenuButtonNameSelectors<Operation> nameSelectors = new()
{
    Text = { Name = nameof(Operation.Name) },
    Key = { Name = nameof(Operation.Id) },
    IconName = { Name = nameof(Operation.Image) },
    IsDisabled = { Selector = m => m.Disabled }
};";

    private readonly string example15RazorCode = @"
<BitMenuButton Split Text=""Save"" Items=""basicIconCustoms"" IconName=""@BitIconName.Save"" NameSelectors=""nameSelectors""
               AutoLoading LoadingLabel=""Saving..."" OnClick=""(Operation _) => HandleOnSaveClick()"" />

<BitMenuButton Split Text=""Refresh"" Items=""basicIconCustoms"" IconName=""@BitIconName.Refresh"" NameSelectors=""nameSelectors""
               AutoLoading LoadingDelay=""500"" OnClick=""(Operation _) => HandleOnRefreshClick()"" />

<BitMenuButton Text=""Loading"" Items=""basicIconCustoms"" NameSelectors=""nameSelectors"" Loading=""customLoading"" />
<BitCheckbox Label=""Loading"" @bind-Value=""customLoading"" />

<BitMenuButton Split Text=""Upload"" Items=""basicIconCustoms"" IconName=""@BitIconName.Upload"" NameSelectors=""nameSelectors""
               AutoLoading OnClick=""(Operation _) => HandleOnSaveClick()"">
    <LoadingTemplate>
        <BitEllipsisLoading CustomSize=""24"" CustomColor=""currentColor"" />
    </LoadingTemplate>
</BitMenuButton>";

    private readonly string example15CsharpCode = @"
private bool customLoading;

public class Operation
{
    public string? Id { get; set; }
    public string? Name { get; set; }
    public string? Image { get; set; }
    public bool Disabled { get; set; }
}

private static List<Operation> basicIconCustoms =
[
    new() { Name = ""Custom A"", Id = ""A"", Image = BitIconName.Emoji },
    new() { Name = ""Custom B"", Id = ""B"", Image = BitIconName.Emoji, Disabled = true },
    new() { Name = ""Custom C"", Id = ""C"", Image = BitIconName.Emoji2 }
];

private BitMenuButtonNameSelectors<Operation> nameSelectors = new()
{
    Text = { Name = nameof(Operation.Name) },
    Key = { Name = nameof(Operation.Id) },
    IconName = { Name = nameof(Operation.Image) },
    IsDisabled = { Selector = m => m.Disabled }
};

private async Task HandleOnSaveClick() => await Task.Delay(2000);

private async Task HandleOnRefreshClick() => await Task.Delay(2000);";

    private readonly string example16RazorCode = @"
<BitMenuButton Text=""Hover over me"" Title=""The menu button tooltip"" Items=""basicIconCustoms""
               NameSelectors=""nameSelectors"" AriaDescription=""Opens a menu of three commands."" />

<BitMenuButton Split Text=""Save"" Title=""Save the document"" ChevronDownTitle=""More save options""
               ChevronDownAriaLabel=""More save options"" Items=""basicIconCustoms"" NameSelectors=""nameSelectors"" />

<BitMenuButton IconOnly AriaLabel=""More actions"" IconName=""@BitIconName.More"" Items=""ariaLabelCustoms""
               NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" />

<BitMenuButton Text=""Disabled items"" Items=""basicIconCustoms"" NameSelectors=""nameSelectors""
               DisabledInteractive Variant=""BitVariant.Outline"" />";

    private readonly string example16CsharpCode = @"
public class Operation
{
    public string? Id { get; set; }
    public string? Name { get; set; }
    public string? Image { get; set; }
    public string? Label { get; set; }
    public bool Disabled { get; set; }
}

private List<Operation> basicIconCustoms =
[
    new() { Name = ""Custom A"", Id = ""A"", Image = BitIconName.Emoji },
    new() { Name = ""Custom B"", Id = ""B"", Image = BitIconName.Emoji, Disabled = true },
    new() { Name = ""Custom C"", Id = ""C"", Image = BitIconName.Emoji2 }
];

private List<Operation> ariaLabelCustoms =
[
    new() { Id = ""share"", Image = BitIconName.Share, Label = ""Share this page"" },
    new() { Id = ""print"", Image = BitIconName.Print, Label = ""Print this page"" }
];

private BitMenuButtonNameSelectors<Operation> nameSelectors = new()
{
    Text = { Name = nameof(Operation.Name) },
    Key = { Name = nameof(Operation.Id) },
    IconName = { Name = nameof(Operation.Image) },
    IsDisabled = { Selector = m => m.Disabled },
    AriaLabel = { Name = nameof(Operation.Label) }
};";

    private readonly string example17RazorCode = @"
<BitMenuButton Text=""TopAndBottom"" Items=""dropDirectionCustoms"" NameSelectors=""nameSelectors"" DropDirection=""BitDropDirection.TopAndBottom"" />
<BitMenuButton Text=""All"" Items=""dropDirectionCustoms"" NameSelectors=""nameSelectors"" DropDirection=""BitDropDirection.All"" />";

    private readonly string example17CsharpCode = @"
public class Operation
{
    public string? Id { get; set; }
    public string? Name { get; set; }
}

private static List<Operation> dropDirectionCustoms =
    Enumerable.Range(1, 8).Select(i => new Operation { Name = $""Custom {i}"", Id = i.ToString() }).ToList();

private BitMenuButtonNameSelectors<Operation> nameSelectors = new()
{
    Text = { Name = nameof(Operation.Name) },
    Key = { Name = nameof(Operation.Id) }
};";

    private readonly string example18RazorCode = @"
<BitMenuButton Text=""Insert"" Items=""submenuCustoms"" NameSelectors=""nameSelectors""
               IconName=""@BitIconName.Add""
               OnClick=""(Operation? item) => submenuClickedCustom = item?.Name"" />

<BitMenuButton Split Text=""Share"" Items=""shareCustoms"" NameSelectors=""nameSelectors""
               Variant=""BitVariant.Outline"" SubmenuIconName=""@BitIconName.ChevronRightMed""
               OnClick=""(Operation? item) => submenuClickedCustom = item?.Name"" />

<div>Clicked item: @submenuClickedCustom</div>";

    private readonly string example18CsharpCode = @"
public class Operation
{
    public string? Id { get; set; }
    public string? Name { get; set; }
    public string? Image { get; set; }
    public bool Disabled { get; set; }
    public bool IsDivider { get; set; }
    public bool IsGroupLabel { get; set; }
    public string? Shortcut { get; set; }
    public List<Operation> Children { get; set; } = [];
}

private BitMenuButtonNameSelectors<Operation> nameSelectors = new()
{
    Text = { Name = nameof(Operation.Name) },
    Key = { Name = nameof(Operation.Id) },
    IconName = { Name = nameof(Operation.Image) },
    IsDisabled = { Selector = m => m.Disabled },
    IsSeparator = { Name = nameof(Operation.IsDivider) },
    IsHeader = { Name = nameof(Operation.IsGroupLabel) },
    SecondaryText = { Name = nameof(Operation.Shortcut) },
    ChildItems = { Name = nameof(Operation.Children) }
};

private string? submenuClickedCustom;

private List<Operation> submenuCustoms =
[
    new() { Name = ""Text box"", Id = ""text"", Image = BitIconName.TextBox },
    new()
    {
        Name = ""Chart"", Id = ""chart"", Image = BitIconName.BarChart4,
        Children =
        [
            new() { Name = ""Common"", IsGroupLabel = true },
            new() { Name = ""Bar"", Id = ""bar"", Image = BitIconName.BarChartHorizontal },
            new() { Name = ""Line"", Id = ""line"", Image = BitIconName.LineChart },
            new() { IsDivider = true },
            new()
            {
                Name = ""More"", Id = ""more"", Image = BitIconName.More,
                Children =
                [
                    new() { Name = ""Scatter"", Id = ""scatter"" },
                    new() { Name = ""Bubble"", Id = ""bubble"", Disabled = true }
                ]
            }
        ]
    },
    new() { Name = ""Table"", Id = ""table"", Image = BitIconName.Table }
];

private List<Operation> shareCustoms =
[
    new() { Name = ""Copy link"", Id = ""copy"", Image = BitIconName.Link, Shortcut = ""Ctrl+C"" },
    new()
    {
        Name = ""Send to"", Id = ""send"", Image = BitIconName.Send,
        Children =
        [
            new() { Name = ""Email"", Id = ""email"", Image = BitIconName.Mail, Shortcut = ""Ctrl+E"" },
            new() { Name = ""Teams"", Id = ""teams"", Image = BitIconName.TeamsLogo },
            new() { Name = ""Printer"", Id = ""printer"", Image = BitIconName.Print, Disabled = true }
        ]
    }
];";

    private readonly string example19RazorCode = @"
@* The params object carries a default down to every menu button under it, and never overwrites what one set itself. *@
<BitParams Parameters=""menuButtonParams"">
    <BitMenuButton Text=""Sort"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" />
    <BitMenuButton Text=""Group"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" />
    <BitMenuButton Text=""Export"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" />
</BitParams>

<BitMenuButton Text=""Outside the cascade"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" />";

    private readonly string example19CsharpCode = @"
public class Operation
{
    public string? Id { get; set; }
    public string? Name { get; set; }
    public string? Image { get; set; }
    public bool Disabled { get; set; }
}

private readonly BitMenuButtonParams[] menuButtonParams =
[
    new()
    {
        Variant = BitVariant.Outline,
        IconName = BitIconName.Filter
    }
];

private List<Operation> basicCustoms =
[
    new() { Name = ""Custom A"", Id = ""A"" },
    new() { Name = ""Custom B"", Id = ""B"", Disabled = true },
    new() { Name = ""Custom C"", Id = ""C"" }
];

private BitMenuButtonNameSelectors<Operation> nameSelectors = new()
{
    Text = { Name = nameof(Operation.Name) },
    Key = { Name = nameof(Operation.Id) },
    IconName = { Name = nameof(Operation.Image) },
    IsDisabled = { Selector = m => m.Disabled }
};";

    private readonly string example20RazorCode = @"
<BitMenuButton Text=""Share"" IconName=""@BitIconName.Share"" Items=""responsiveCustoms"" NameSelectors=""nameSelectors"" Responsive />
<BitMenuButton Text=""Share"" Items=""responsiveCustoms"" NameSelectors=""nameSelectors"" Responsive Split />";

    private readonly string example20CsharpCode = @"
public class Operation
{
    public string? Id { get; set; }
    public string? Name { get; set; }
    public string? Image { get; set; }
    public bool IsDivider { get; set; }
}

private static List<Operation> responsiveCustoms =
[
    new() { Name = ""Copy link"", Id = ""copy"", Image = BitIconName.Link },
    new() { Name = ""Email"", Id = ""email"", Image = BitIconName.Mail },
    new() { Name = ""Download"", Id = ""download"", Image = BitIconName.Download },
    new() { IsDivider = true },
    new() { Name = ""Report"", Id = ""report"", Image = BitIconName.Flag }
];

private BitMenuButtonNameSelectors<Operation> nameSelectors = new()
{
    Text = { Name = nameof(Operation.Name) },
    Key = { Name = nameof(Operation.Id) },
    IconName = { Name = nameof(Operation.Image) },
    IsSeparator = { Name = nameof(Operation.IsDivider) }
};";

    private readonly string example21RazorCode = @"
<div class=""context-area"" tabindex=""0""
     @oncontextmenu=""e => contextMenuButton.OpenAt(e)"" @oncontextmenu:preventDefault>
    Right-click here
</div>
<BitMenuButton @ref=""contextMenuButton"" NoOverlay Text=""Edit"" Items=""contextCustoms"" NameSelectors=""nameSelectors""
               OnClick=""(Operation? item) => contextClickedCustom = item?.Name ?? contextClickedCustom"" />

<div>Clicked item: <b>@contextClickedCustom</b></div>";

    private readonly string example21CsharpCode = @"
public class Operation
{
    public string? Id { get; set; }
    public string? Name { get; set; }
    public string? Image { get; set; }
    public bool IsDivider { get; set; }
}

private string? contextClickedCustom;
private BitMenuButton<Operation> contextMenuButton = default!;

private static List<Operation> contextCustoms =
[
    new() { Name = ""Cut"", Id = ""cut"", Image = BitIconName.Cut },
    new() { Name = ""Copy"", Id = ""copy"", Image = BitIconName.Copy },
    new() { Name = ""Paste"", Id = ""paste"", Image = BitIconName.Paste },
    new() { IsDivider = true },
    new() { Name = ""Delete"", Id = ""delete"", Image = BitIconName.Delete }
];

private BitMenuButtonNameSelectors<Operation> nameSelectors = new()
{
    Text = { Name = nameof(Operation.Name) },
    Key = { Name = nameof(Operation.Id) },
    IconName = { Name = nameof(Operation.Image) },
    IsSeparator = { Name = nameof(Operation.IsDivider) }
};";

    private readonly string example22RazorCode = @"
<BitMenuButton Text=""Components"" Items=""navigationCustoms"" NameSelectors=""nameSelectors""
               Variant=""BitVariant.Text"" OpenOnHover />
<BitMenuButton Text=""With delays"" Items=""navigationCustoms"" NameSelectors=""nameSelectors""
               Variant=""BitVariant.Text"" OpenOnHover HoverOpenDelay=""400"" HoverCloseDelay=""600"" />";

    private readonly string example22CsharpCode = @"
public class Operation
{
    public string? Id { get; set; }
    public string? Name { get; set; }
    public string? Image { get; set; }
    public string? Url { get; set; }
    public string? Summary { get; set; }
    public BitNavMatch? UrlMatch { get; set; }
    public List<Operation> Children { get; set; } = [];
}

private BitMenuButtonNameSelectors<Operation> nameSelectors = new()
{
    Text = { Name = nameof(Operation.Name) },
    Key = { Name = nameof(Operation.Id) },
    IconName = { Name = nameof(Operation.Image) },
    Href = { Name = nameof(Operation.Url) },
    Description = { Name = nameof(Operation.Summary) },
    Match = { Name = nameof(Operation.UrlMatch) },
    ChildItems = { Name = nameof(Operation.Children) }
};

private static List<Operation> navigationCustoms =
[
    new()
    {
        Name = ""MenuButton"", Id = ""menubutton"", Image = BitIconName.ContextMenu,
        Summary = ""A button that opens a menu of actions or links"",
        Url = ""/components/menubutton"", UrlMatch = BitNavMatch.Exact
    },
    new()
    {
        Name = ""DropMenu"", Id = ""dropmenu"", Image = BitIconName.Dropdown,
        Summary = ""A button that opens any content"",
        Url = ""/components/dropmenu"", UrlMatch = BitNavMatch.Exact
    },
    new()
    {
        Name = ""Navs"", Id = ""navs"", Image = BitIconName.Nav2DMapView,
        Summary = ""The ways around an app"",
        Children =
        [
            new() { Name = ""Nav"", Id = ""nav"", Summary = ""A tree of links"", Url = ""/components/nav"", UrlMatch = BitNavMatch.Exact },
            new() { Name = ""NavBar"", Id = ""navbar"", Summary = ""A bar of links"", Url = ""/components/navbar"", UrlMatch = BitNavMatch.Exact },
            new() { Name = ""Breadcrumb"", Id = ""breadcrumb"", Summary = ""The path to the current page"", Url = ""/components/breadcrumb"", UrlMatch = BitNavMatch.Exact }
        ]
    }
];";

    private readonly string example23RazorCode = @"
<BitMenuButton Text=""Primary"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" Color=""BitColor.Primary"" />
<BitMenuButton Text=""Primary"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" Color=""BitColor.Primary"" />
<BitMenuButton Text=""Primary"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" Color=""BitColor.Primary"" />

<BitMenuButton Text=""Primary"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" Color=""BitColor.Primary"" Split />
<BitMenuButton Text=""Primary"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" Color=""BitColor.Primary"" Split />
<BitMenuButton Text=""Primary"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" Color=""BitColor.Primary"" Split />


<BitMenuButton Text=""Secondary"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" Color=""BitColor.Secondary"" />
<BitMenuButton Text=""Secondary"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" Color=""BitColor.Secondary"" />
<BitMenuButton Text=""Secondary"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" Color=""BitColor.Secondary"" />

<BitMenuButton Text=""Secondary"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" Color=""BitColor.Secondary"" Split />
<BitMenuButton Text=""Secondary"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" Color=""BitColor.Secondary"" Split />
<BitMenuButton Text=""Secondary"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" Color=""BitColor.Secondary"" Split />


<BitMenuButton Text=""Tertiary"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" Color=""BitColor.Tertiary"" />
<BitMenuButton Text=""Tertiary"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" Color=""BitColor.Tertiary"" />
<BitMenuButton Text=""Tertiary"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" Color=""BitColor.Tertiary"" />

<BitMenuButton Text=""Tertiary"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" Color=""BitColor.Tertiary"" Split />
<BitMenuButton Text=""Tertiary"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" Color=""BitColor.Tertiary"" Split />
<BitMenuButton Text=""Tertiary"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" Color=""BitColor.Tertiary"" Split />


<BitMenuButton Text=""Info"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" Color=""BitColor.Info"" />
<BitMenuButton Text=""Info"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" Color=""BitColor.Info"" />
<BitMenuButton Text=""Info"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" Color=""BitColor.Info"" />

<BitMenuButton Text=""Info"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" Color=""BitColor.Info"" Split />
<BitMenuButton Text=""Info"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" Color=""BitColor.Info"" Split />
<BitMenuButton Text=""Info"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" Color=""BitColor.Info"" Split />


<BitMenuButton Text=""Success"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" Color=""BitColor.Success"" />
<BitMenuButton Text=""Success"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" Color=""BitColor.Success"" />
<BitMenuButton Text=""Success"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" Color=""BitColor.Success"" />

<BitMenuButton Text=""Success"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" Color=""BitColor.Success"" Split />
<BitMenuButton Text=""Success"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" Color=""BitColor.Success"" Split />
<BitMenuButton Text=""Success"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" Color=""BitColor.Success"" Split />


<BitMenuButton Text=""Warning"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" Color=""BitColor.Warning"" />
<BitMenuButton Text=""Warning"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" Color=""BitColor.Warning"" />
<BitMenuButton Text=""Warning"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" Color=""BitColor.Warning"" />

<BitMenuButton Text=""Warning"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" Color=""BitColor.Warning"" Split />
<BitMenuButton Text=""Warning"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" Color=""BitColor.Warning"" Split />
<BitMenuButton Text=""Warning"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" Color=""BitColor.Warning"" Split />


<BitMenuButton Text=""SevereWarning"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" Color=""BitColor.SevereWarning"" />
<BitMenuButton Text=""SevereWarning"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" Color=""BitColor.SevereWarning"" />
<BitMenuButton Text=""SevereWarning"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" Color=""BitColor.SevereWarning"" />

<BitMenuButton Text=""SevereWarning"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" Color=""BitColor.SevereWarning"" Split />
<BitMenuButton Text=""SevereWarning"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" Color=""BitColor.SevereWarning"" Split />
<BitMenuButton Text=""SevereWarning"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" Color=""BitColor.SevereWarning"" Split />


<BitMenuButton Text=""Error"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" Color=""BitColor.Error"" />
<BitMenuButton Text=""Error"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" Color=""BitColor.Error"" />
<BitMenuButton Text=""Error"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" Color=""BitColor.Error"" />

<BitMenuButton Text=""Error"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" Color=""BitColor.Error"" Split />
<BitMenuButton Text=""Error"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" Color=""BitColor.Error"" Split />
<BitMenuButton Text=""Error"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" Color=""BitColor.Error"" Split />


<BitMenuButton Text=""PrimaryBackground"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" Color=""BitColor.PrimaryBackground"" />
<BitMenuButton Text=""PrimaryBackground"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" Color=""BitColor.PrimaryBackground"" />
<BitMenuButton Text=""PrimaryBackground"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" Color=""BitColor.PrimaryBackground"" />

<BitMenuButton Text=""PrimaryBackground"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" Color=""BitColor.PrimaryBackground"" Split />
<BitMenuButton Text=""PrimaryBackground"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" Color=""BitColor.PrimaryBackground"" Split />
<BitMenuButton Text=""PrimaryBackground"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" Color=""BitColor.PrimaryBackground"" Split />


<BitMenuButton Text=""SecondaryBackground"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" Color=""BitColor.SecondaryBackground"" />
<BitMenuButton Text=""SecondaryBackground"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" Color=""BitColor.SecondaryBackground"" />
<BitMenuButton Text=""SecondaryBackground"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" Color=""BitColor.SecondaryBackground"" />

<BitMenuButton Text=""SecondaryBackground"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" Color=""BitColor.SecondaryBackground"" Split />
<BitMenuButton Text=""SecondaryBackground"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" Color=""BitColor.SecondaryBackground"" Split />
<BitMenuButton Text=""SecondaryBackground"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" Color=""BitColor.SecondaryBackground"" Split />


<BitMenuButton Text=""TertiaryBackground"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" Color=""BitColor.TertiaryBackground"" />
<BitMenuButton Text=""TertiaryBackground"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" Color=""BitColor.TertiaryBackground"" />
<BitMenuButton Text=""TertiaryBackground"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" Color=""BitColor.TertiaryBackground"" />

<BitMenuButton Text=""TertiaryBackground"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" Color=""BitColor.TertiaryBackground"" Split />
<BitMenuButton Text=""TertiaryBackground"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" Color=""BitColor.TertiaryBackground"" Split />
<BitMenuButton Text=""TertiaryBackground"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" Color=""BitColor.TertiaryBackground"" Split />


<BitMenuButton Text=""PrimaryForeground"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" Color=""BitColor.PrimaryForeground"" />
<BitMenuButton Text=""PrimaryForeground"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" Color=""BitColor.PrimaryForeground"" />
<BitMenuButton Text=""PrimaryForeground"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" Color=""BitColor.PrimaryForeground"" />

<BitMenuButton Text=""PrimaryForeground"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" Color=""BitColor.PrimaryForeground"" Split />
<BitMenuButton Text=""PrimaryForeground"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" Color=""BitColor.PrimaryForeground"" Split />
<BitMenuButton Text=""PrimaryForeground"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" Color=""BitColor.PrimaryForeground"" Split />


<BitMenuButton Text=""SecondaryForeground"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" Color=""BitColor.SecondaryForeground"" />
<BitMenuButton Text=""SecondaryForeground"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" Color=""BitColor.SecondaryForeground"" />
<BitMenuButton Text=""SecondaryForeground"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" Color=""BitColor.SecondaryForeground"" />

<BitMenuButton Text=""SecondaryForeground"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" Color=""BitColor.SecondaryForeground"" Split />
<BitMenuButton Text=""SecondaryForeground"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" Color=""BitColor.SecondaryForeground"" Split />
<BitMenuButton Text=""SecondaryForeground"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" Color=""BitColor.SecondaryForeground"" Split />


<BitMenuButton Text=""TertiaryForeground"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" Color=""BitColor.TertiaryForeground"" />
<BitMenuButton Text=""TertiaryForeground"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" Color=""BitColor.TertiaryForeground"" />
<BitMenuButton Text=""TertiaryForeground"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" Color=""BitColor.TertiaryForeground"" />

<BitMenuButton Text=""TertiaryForeground"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" Color=""BitColor.TertiaryForeground"" Split />
<BitMenuButton Text=""TertiaryForeground"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" Color=""BitColor.TertiaryForeground"" Split />
<BitMenuButton Text=""TertiaryForeground"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" Color=""BitColor.TertiaryForeground"" Split />


<BitMenuButton Text=""PrimaryBorder"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" Color=""BitColor.PrimaryBorder"" />
<BitMenuButton Text=""PrimaryBorder"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" Color=""BitColor.PrimaryBorder"" />
<BitMenuButton Text=""PrimaryBorder"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" Color=""BitColor.PrimaryBorder"" />

<BitMenuButton Text=""PrimaryBorder"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" Color=""BitColor.PrimaryBorder"" Split />
<BitMenuButton Text=""PrimaryBorder"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" Color=""BitColor.PrimaryBorder"" Split />
<BitMenuButton Text=""PrimaryBorder"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" Color=""BitColor.PrimaryBorder"" Split />


<BitMenuButton Text=""SecondaryBorder"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" Color=""BitColor.SecondaryBorder"" />
<BitMenuButton Text=""SecondaryBorder"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" Color=""BitColor.SecondaryBorder"" />
<BitMenuButton Text=""SecondaryBorder"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" Color=""BitColor.SecondaryBorder"" />

<BitMenuButton Text=""SecondaryBorder"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" Color=""BitColor.SecondaryBorder"" Split />
<BitMenuButton Text=""SecondaryBorder"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" Color=""BitColor.SecondaryBorder"" Split />
<BitMenuButton Text=""SecondaryBorder"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" Color=""BitColor.SecondaryBorder"" Split />


<BitMenuButton Text=""TertiaryBorder"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" Color=""BitColor.TertiaryBorder"" />
<BitMenuButton Text=""TertiaryBorder"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" Color=""BitColor.TertiaryBorder"" />
<BitMenuButton Text=""TertiaryBorder"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" Color=""BitColor.TertiaryBorder"" />

<BitMenuButton Text=""TertiaryBorder"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" Color=""BitColor.TertiaryBorder"" Split />
<BitMenuButton Text=""TertiaryBorder"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" Color=""BitColor.TertiaryBorder"" Split />
<BitMenuButton Text=""TertiaryBorder"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" Color=""BitColor.TertiaryBorder"" Split />


<div><b>Disabled</b>:</div>

<BitMenuButton Text=""Primary"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" Color=""BitColor.Primary"" Disabled />
<BitMenuButton Text=""Primary"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" Color=""BitColor.Primary"" Disabled />
<BitMenuButton Text=""Primary"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" Color=""BitColor.Primary"" Disabled />

<BitMenuButton Text=""Primary"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" Color=""BitColor.Primary"" Disabled Split />
<BitMenuButton Text=""Primary"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" Color=""BitColor.Primary"" Disabled Split />
<BitMenuButton Text=""Primary"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" Color=""BitColor.Primary"" Disabled Split />


<BitMenuButton Text=""Secondary"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" Color=""BitColor.Secondary"" Disabled />
<BitMenuButton Text=""Secondary"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" Color=""BitColor.Secondary"" Disabled />
<BitMenuButton Text=""Secondary"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" Color=""BitColor.Secondary"" Disabled />

<BitMenuButton Text=""Secondary"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" Color=""BitColor.Secondary"" Disabled Split />
<BitMenuButton Text=""Secondary"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" Color=""BitColor.Secondary"" Disabled Split />
<BitMenuButton Text=""Secondary"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" Color=""BitColor.Secondary"" Disabled Split />


<BitMenuButton Text=""Tertiary"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" Color=""BitColor.Tertiary"" Disabled />
<BitMenuButton Text=""Tertiary"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" Color=""BitColor.Tertiary"" Disabled />
<BitMenuButton Text=""Tertiary"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" Color=""BitColor.Tertiary"" Disabled />

<BitMenuButton Text=""Tertiary"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" Color=""BitColor.Tertiary"" Disabled Split />
<BitMenuButton Text=""Tertiary"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" Color=""BitColor.Tertiary"" Disabled Split />
<BitMenuButton Text=""Tertiary"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" Color=""BitColor.Tertiary"" Disabled Split />


<BitMenuButton Text=""Info"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" Color=""BitColor.Info"" Disabled />
<BitMenuButton Text=""Info"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" Color=""BitColor.Info"" Disabled />
<BitMenuButton Text=""Info"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" Color=""BitColor.Info"" Disabled />

<BitMenuButton Text=""Info"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" Color=""BitColor.Info"" Disabled Split />
<BitMenuButton Text=""Info"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" Color=""BitColor.Info"" Disabled Split />
<BitMenuButton Text=""Info"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" Color=""BitColor.Info"" Disabled Split />


<BitMenuButton Text=""Success"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" Color=""BitColor.Success"" Disabled />
<BitMenuButton Text=""Success"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" Color=""BitColor.Success"" Disabled />
<BitMenuButton Text=""Success"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" Color=""BitColor.Success"" Disabled />

<BitMenuButton Text=""Success"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" Color=""BitColor.Success"" Disabled Split />
<BitMenuButton Text=""Success"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" Color=""BitColor.Success"" Disabled Split />
<BitMenuButton Text=""Success"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" Color=""BitColor.Success"" Disabled Split />


<BitMenuButton Text=""Warning"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" Color=""BitColor.Warning"" Disabled />
<BitMenuButton Text=""Warning"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" Color=""BitColor.Warning"" Disabled />
<BitMenuButton Text=""Warning"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" Color=""BitColor.Warning"" Disabled />

<BitMenuButton Text=""Warning"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" Color=""BitColor.Warning"" Disabled Split />
<BitMenuButton Text=""Warning"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" Color=""BitColor.Warning"" Disabled Split />
<BitMenuButton Text=""Warning"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" Color=""BitColor.Warning"" Disabled Split />


<BitMenuButton Text=""SevereWarning"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" Color=""BitColor.SevereWarning"" Disabled />
<BitMenuButton Text=""SevereWarning"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" Color=""BitColor.SevereWarning"" Disabled />
<BitMenuButton Text=""SevereWarning"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" Color=""BitColor.SevereWarning"" Disabled />

<BitMenuButton Text=""SevereWarning"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" Color=""BitColor.SevereWarning"" Disabled Split />
<BitMenuButton Text=""SevereWarning"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" Color=""BitColor.SevereWarning"" Disabled Split />
<BitMenuButton Text=""SevereWarning"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" Color=""BitColor.SevereWarning"" Disabled Split />


<BitMenuButton Text=""Error"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" Color=""BitColor.Error"" Disabled />
<BitMenuButton Text=""Error"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" Color=""BitColor.Error"" Disabled />
<BitMenuButton Text=""Error"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" Color=""BitColor.Error"" Disabled />

<BitMenuButton Text=""Error"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" Color=""BitColor.Error"" Disabled Split />
<BitMenuButton Text=""Error"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" Color=""BitColor.Error"" Disabled Split />
<BitMenuButton Text=""Error"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" Color=""BitColor.Error"" Disabled Split />


<div style=""background:var(--bit-clr-bg-sec);padding:1rem"">
    <BitMenuButton Text=""PrimaryBackground"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" Color=""BitColor.PrimaryBackground"" Disabled />
    <BitMenuButton Text=""PrimaryBackground"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" Color=""BitColor.PrimaryBackground"" Disabled />
    <BitMenuButton Text=""PrimaryBackground"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" Color=""BitColor.PrimaryBackground"" Disabled />

    <BitMenuButton Text=""PrimaryBackground"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" Color=""BitColor.PrimaryBackground"" Disabled Split />
    <BitMenuButton Text=""PrimaryBackground"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" Color=""BitColor.PrimaryBackground"" Disabled Split />
    <BitMenuButton Text=""PrimaryBackground"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" Color=""BitColor.PrimaryBackground"" Disabled Split />


    <BitMenuButton Text=""SecondaryBackground"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" Color=""BitColor.SecondaryBackground"" Disabled />
    <BitMenuButton Text=""SecondaryBackground"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" Color=""BitColor.SecondaryBackground"" Disabled />
    <BitMenuButton Text=""SecondaryBackground"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" Color=""BitColor.SecondaryBackground"" Disabled />

    <BitMenuButton Text=""SecondaryBackground"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" Color=""BitColor.SecondaryBackground"" Disabled Split />
    <BitMenuButton Text=""SecondaryBackground"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" Color=""BitColor.SecondaryBackground"" Disabled Split />
    <BitMenuButton Text=""SecondaryBackground"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" Color=""BitColor.SecondaryBackground"" Disabled Split />


    <BitMenuButton Text=""TertiaryBackground"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" Color=""BitColor.TertiaryBackground"" Disabled />
    <BitMenuButton Text=""TertiaryBackground"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" Color=""BitColor.TertiaryBackground"" Disabled />
    <BitMenuButton Text=""TertiaryBackground"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" Color=""BitColor.TertiaryBackground"" Disabled />

    <BitMenuButton Text=""TertiaryBackground"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" Color=""BitColor.TertiaryBackground"" Disabled Split />
    <BitMenuButton Text=""TertiaryBackground"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" Color=""BitColor.TertiaryBackground"" Disabled Split />
    <BitMenuButton Text=""TertiaryBackground"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" Color=""BitColor.TertiaryBackground"" Disabled Split />
</div>


<BitMenuButton Text=""PrimaryForeground"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" Color=""BitColor.PrimaryForeground"" Disabled />
<BitMenuButton Text=""PrimaryForeground"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" Color=""BitColor.PrimaryForeground"" Disabled />
<BitMenuButton Text=""PrimaryForeground"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" Color=""BitColor.PrimaryForeground"" Disabled />

<BitMenuButton Text=""PrimaryForeground"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" Color=""BitColor.PrimaryForeground"" Disabled Split />
<BitMenuButton Text=""PrimaryForeground"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" Color=""BitColor.PrimaryForeground"" Disabled Split />
<BitMenuButton Text=""PrimaryForeground"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" Color=""BitColor.PrimaryForeground"" Disabled Split />


<BitMenuButton Text=""SecondaryForeground"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" Color=""BitColor.SecondaryForeground"" Disabled />
<BitMenuButton Text=""SecondaryForeground"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" Color=""BitColor.SecondaryForeground"" Disabled />
<BitMenuButton Text=""SecondaryForeground"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" Color=""BitColor.SecondaryForeground"" Disabled />

<BitMenuButton Text=""SecondaryForeground"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" Color=""BitColor.SecondaryForeground"" Disabled Split />
<BitMenuButton Text=""SecondaryForeground"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" Color=""BitColor.SecondaryForeground"" Disabled Split />
<BitMenuButton Text=""SecondaryForeground"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" Color=""BitColor.SecondaryForeground"" Disabled Split />


<BitMenuButton Text=""TertiaryForeground"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" Color=""BitColor.TertiaryForeground"" Disabled />
<BitMenuButton Text=""TertiaryForeground"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" Color=""BitColor.TertiaryForeground"" Disabled />
<BitMenuButton Text=""TertiaryForeground"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" Color=""BitColor.TertiaryForeground"" Disabled />

<BitMenuButton Text=""TertiaryForeground"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" Color=""BitColor.TertiaryForeground"" Disabled Split />
<BitMenuButton Text=""TertiaryForeground"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" Color=""BitColor.TertiaryForeground"" Disabled Split />
<BitMenuButton Text=""TertiaryForeground"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" Color=""BitColor.TertiaryForeground"" Disabled Split />


<BitMenuButton Text=""PrimaryBorder"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" Color=""BitColor.PrimaryBorder"" Disabled />
<BitMenuButton Text=""PrimaryBorder"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" Color=""BitColor.PrimaryBorder"" Disabled />
<BitMenuButton Text=""PrimaryBorder"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" Color=""BitColor.PrimaryBorder"" Disabled />

<BitMenuButton Text=""PrimaryBorder"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" Color=""BitColor.PrimaryBorder"" Disabled Split />
<BitMenuButton Text=""PrimaryBorder"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" Color=""BitColor.PrimaryBorder"" Disabled Split />
<BitMenuButton Text=""PrimaryBorder"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" Color=""BitColor.PrimaryBorder"" Disabled Split />


<BitMenuButton Text=""SecondaryBorder"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" Color=""BitColor.SecondaryBorder"" Disabled />
<BitMenuButton Text=""SecondaryBorder"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" Color=""BitColor.SecondaryBorder"" Disabled />
<BitMenuButton Text=""SecondaryBorder"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" Color=""BitColor.SecondaryBorder"" Disabled />

<BitMenuButton Text=""SecondaryBorder"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" Color=""BitColor.SecondaryBorder"" Disabled Split />
<BitMenuButton Text=""SecondaryBorder"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" Color=""BitColor.SecondaryBorder"" Disabled Split />
<BitMenuButton Text=""SecondaryBorder"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" Color=""BitColor.SecondaryBorder"" Disabled Split />


<BitMenuButton Text=""TertiaryBorder"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" Color=""BitColor.TertiaryBorder"" Disabled />
<BitMenuButton Text=""TertiaryBorder"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" Color=""BitColor.TertiaryBorder"" Disabled />
<BitMenuButton Text=""TertiaryBorder"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" Color=""BitColor.TertiaryBorder"" Disabled />

<BitMenuButton Text=""TertiaryBorder"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" Color=""BitColor.TertiaryBorder"" Disabled Split />
<BitMenuButton Text=""TertiaryBorder"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" Color=""BitColor.TertiaryBorder"" Disabled Split />
<BitMenuButton Text=""TertiaryBorder"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" Color=""BitColor.TertiaryBorder"" Disabled Split />";

    private readonly string example23CsharpCode = @"
public class Operation
{
    public string? Id { get; set; }
    public string? Name { get; set; }
    public string? Image { get; set; }
    public bool Disabled { get; set; }
}

private List<Operation> basicCustoms =
[
    new() { Name = ""Custom A"", Id = ""A"" },
    new() { Name = ""Custom B"", Id = ""B"", Disabled = true },
    new() { Name = ""Custom C"", Id = ""C"" }
];

private BitMenuButtonNameSelectors<Operation> nameSelectors = new()
{
    Text = { Name = nameof(Operation.Name) },
    Key = { Name = nameof(Operation.Id) },
    IconName = { Name = nameof(Operation.Image) },
    IsDisabled = { Selector = m => m.Disabled }
};";

    private readonly string example24RazorCode = @"
<link rel=""stylesheet"" href=""https://cdnjs.cloudflare.com/ajax/libs/font-awesome/7.0.1/css/all.min.css"" />

<BitMenuButton Text=""Actions""
               Items=""externalIconCustoms""
               Icon=""@(""fa-solid fa-house"")""
               NameSelectors=""nameSelectors2"" />

<BitMenuButton Split 
               Text=""Actions""
               Items=""externalIconCustoms""
               Icon=""@(""fa-brands fa-github"")""
               NameSelectors=""nameSelectors2"" />



<BitMenuButton Text=""Actions""
               Color=""BitColor.Secondary""
               Items=""externalIconCustoms""
               Variant=""BitVariant.Outline""
               NameSelectors=""nameSelectors2""
               Icon=""@BitIconInfo.Css(""fa-solid fa-house"")"" />

<BitMenuButton Split 
               Text=""Actions""
               Color=""BitColor.Secondary""
               Items=""externalIconCustoms""
               Variant=""BitVariant.Outline""
               NameSelectors=""nameSelectors2""
               Icon=""@BitIconInfo.Css(""fa-brands fa-github"")"" />



<BitMenuButton Text=""Actions"" 
               Color=""BitColor.Tertiary""
               Variant=""BitVariant.Text"" 
               Items=""externalIconCustoms"" 
               NameSelectors=""nameSelectors2"" 
               Icon=""@BitIconInfo.Fa(""solid house"")"" />

<BitMenuButton Split
               Text=""Actions""
               Color=""BitColor.Tertiary""
               Variant=""BitVariant.Text""
               Items=""externalIconCustoms""
               NameSelectors=""nameSelectors2""
               Icon=""@BitIconInfo.Fa(""brands github"")""
               ChevronDownIcon=""@BitIconInfo.Fa(""solid angles-down"")"" />";

    private readonly string example24CsharpCode = @"
public class Operation
{
    public string? Id { get; set; }
    public string? Name { get; set; }
    public string? Image { get; set; }
    public BitIconInfo? IconInfo { get; set; }
    public bool Disabled { get; set; }
}

private static List<Operation> externalIconCustoms =
[
    new() { Name = ""Add"", IconInfo = ""fa-solid fa-plus"" },
    new() { Name = ""Edit"", IconInfo = BitIconInfo.Css(""fa-solid fa-pen"") },
    new() { Name = ""Delete"", IconInfo = BitIconInfo.Fa(""solid trash"") }
];

private BitMenuButtonNameSelectors<Operation> nameSelectors2 = new()
{
    Text = { Name = nameof(Operation.Name) },
    Key = { Name = nameof(Operation.Id) },
    Icon = { Selector = i => i.IconInfo },
    IsDisabled = { Selector = m => m.Disabled }
};";

    private readonly string example25RazorCode = @"
<BitMenuButton Text=""Small"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" Size=""BitSize.Small"" />
<BitMenuButton Text=""Small"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" Size=""BitSize.Small"" />
<BitMenuButton Text=""Small"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" Size=""BitSize.Small"" />

<BitMenuButton Text=""Medium"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" Size=""BitSize.Medium"" />
<BitMenuButton Text=""Medium"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" Size=""BitSize.Medium"" />
<BitMenuButton Text=""Medium"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" Size=""BitSize.Medium"" />

<BitMenuButton Text=""Large"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Fill"" Size=""BitSize.Large"" />
<BitMenuButton Text=""Large"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" Size=""BitSize.Large"" />
<BitMenuButton Text=""Large"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" Size=""BitSize.Large"" />";

    private readonly string example25CsharpCode = @"
public class Operation
{
    public string? Id { get; set; }
    public string? Name { get; set; }
    public string? Image { get; set; }
    public bool Disabled { get; set; }
}

private List<Operation> basicCustoms =
[
    new() { Name = ""Custom A"", Id = ""A"" },
    new() { Name = ""Custom B"", Id = ""B"", Disabled = true },
    new() { Name = ""Custom C"", Id = ""C"" }
];

private BitMenuButtonNameSelectors<Operation> nameSelectors = new()
{
    Text = { Name = nameof(Operation.Name) },
    Key = { Name = nameof(Operation.Id) },
    IconName = { Name = nameof(Operation.Image) },
    IsDisabled = { Selector = m => m.Disabled }
};";

    private readonly string example26RazorCode = @"
<style>
    .custom-class {
        margin-inline: 1rem;
        border-radius: 1rem;
        border-color: tomato;
        border-width: 0.25rem;
    }

    .custom-class > button {
        color: #b31b00;
        border-color: tomato;
        background: transparent;
    }

    .custom-class > button:hover {
        background-color: #ff63473b;
    }


    .custom-item {
        color: peachpuff;
        background-color: #b31b00;
    }


    .custom-button {
        color: #007196;
        background: transparent;
    }

    .custom-opened .custom-button {
        color: #2f5fc4;
    }

    .custom-callout {
        border-radius: 1rem;
        border-color: lightgray;
        backdrop-filter: blur(20px);
        background-color: transparent;
        box-shadow: darkgray 0 0 0.5rem;
    }

    .custom-item-button {
        border-bottom: 1px solid gray;
    }

    .custom-item-button:hover {
        background-color: rgba(255, 255, 255, 0.2);
    }

    .custom-callout li:last-child .custom-item-button {
        border-bottom: none;
    }
</style>


<BitMenuButton Text=""Styled Button"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Style=""border-radius: 1rem; margin: 1rem; box-shadow: aqua 0 0 1rem; overflow: hidden;"" />
<BitMenuButton Text=""Classed Button"" Items=""basicCustoms"" NameSelectors=""nameSelectors"" Class=""custom-class"" Variant=""BitVariant.Outline"" />


<BitMenuButton Text=""Non-Sticky"" Items=""itemStyleClassCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" />
<BitMenuButton Text=""Sticky"" Sticky Items=""itemStyleClassCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text"" />


<BitMenuButton Text=""Classes"" Items=""basicCustoms"" IconName=""@BitIconName.FormatPainter"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Text""
               Classes=""@(new() { OperatorButton = ""custom-button"",
                                  Opened = ""custom-opened"",
                                  Callout = ""custom-callout"",
                                  ItemButton = ""custom-item-button"" })"" />

<BitMenuButton Text=""Styles"" Items=""basicCustoms"" IconName=""@BitIconName.Brush"" NameSelectors=""nameSelectors""
               Styles=""@(new() { Root = ""--button-background: #ce1f00; background: var(--button-background); border-color: var(--button-background); border-radius: 0.25rem;"",
                                 Opened = ""--button-background: #b33000;"",
                                 OperatorButton = ""background: var(--button-background);"",
                                 ItemButton = ""background: lightcoral;"",
                                 Callout = ""border-radius: 0.25rem; box-shadow: lightgray 0 0 0.5rem;"" })"" />

<BitMenuButton Text=""Branded"" IconName=""@BitIconName.Brush"" Items=""basicIconCustoms"" NameSelectors=""nameSelectors""
               Style=""--bit-MenuButton-background: #6d28d9;
                      --bit-MenuButton-hover-background: #5b21b6;
                      --bit-MenuButton-active-background: #4c1d95;
                      --bit-MenuButton-radius: 2rem;
                      --bit-MenuButton-padding: 0.5rem 1.25rem;""
               Styles=""@(new() { Callout = ""--bit-MenuButton-callout-radius: 0.75rem;"" +
                                           ""--bit-MenuButton-item-min-height: 2.5rem;"" +
                                           ""--bit-MenuButton-item-hover-background: #ede9fe;"" +
                                           ""--bit-MenuButton-item-focus-color: #6d28d9;"" })"" />

<BitMenuButton Text=""Actions"" IconName=""@BitIconName.Settings"" Items=""destructiveCustoms"" NameSelectors=""nameSelectors"" Variant=""BitVariant.Outline"" />";

    private readonly string example26CsharpCode = @"
public class Operation
{
    public string? Id { get; set; }
    public string? Name { get; set; }
    public string? Image { get; set; }
    public bool Disabled { get; set; }
}

private static List<Operation> itemStyleClassCustoms =
[
    new() { Name = ""Custom A (Default)"", Id = ""A"", Image = BitIconName.Emoji, Style = ""color: brown"" },
    new() { Name = ""Custom B (Styled)"", Id = ""B"", Image = BitIconName.Emoji, Style = ""color: #b31b00; border-color: brown; background-color: peachpuff;"" },
    new() { Name = ""Custom C (Classed)"", Id = ""C"", Image = BitIconName.Emoji2, Class = ""custom-item"" },
];

private static List<Operation> destructiveCustoms =
[
    new() { Name = ""Edit"", Id = ""edit"", Image = BitIconName.Edit },
    new() { Name = ""Duplicate"", Id = ""duplicate"", Image = BitIconName.Copy },
    new() { IsDivider = true },
    new() { Name = ""Delete"", Id = ""delete"", Image = BitIconName.Delete, Style = ""--bit-MenuButton-item-color: var(--bit-clr-err);"" }
];

private BitMenuButtonNameSelectors<Operation> nameSelectors = new()
{
    Text = { Name = nameof(Operation.Name) },
    Key = { Name = nameof(Operation.Id) },
    IconName = { Name = nameof(Operation.Image) },
    IsDisabled = { Selector = m => m.Disabled }
};";

    private readonly string example27RazorCode = @"
<BitMenuButton Text=""گزینه ها"" Dir=""BitDir.Rtl"" Items=""rtlCustoms"" IconName=""@BitIconName.Edit"" NameSelectors=""nameSelectors"" />
<BitMenuButton Text=""گزینه ها"" Dir=""BitDir.Rtl"" Items=""rtlCustoms"" ChevronDownIconName=""@BitIconName.DoubleChevronDown"" NameSelectors=""nameSelectors"" Split />";

    private readonly string example27CsharpCode = @"
public class Operation
{
    public string? Id { get; set; }
    public string? Name { get; set; }
    public string? Image { get; set; }
    public bool Disabled { get; set; }
}

private static List<Operation> rtlCustoms =
[
    new() { Name = ""گزینه الف"", Id = ""A"", Image = BitIconName.Emoji },
    new() { Name = ""گزینه ب"", Id = ""B"", Image = BitIconName.Emoji },
    new() { Name = ""گزینه ج"", Id = ""C"", Image = BitIconName.Emoji2 }
];

private BitMenuButtonNameSelectors<Operation> nameSelectors = new()
{
    Text = { Name = nameof(Operation.Name) },
    Key = { Name = nameof(Operation.Id) },
    IconName = { Name = nameof(Operation.Image) },
    IsDisabled = { Selector = m => m.Disabled }
};";
}
