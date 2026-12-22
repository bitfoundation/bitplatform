namespace Bit.BlazorUI.Demo.Client.Core.Pages.Components.Buttons.MenuButton;

public partial class _BitMenuButtonOptionDemo
{
    private readonly string example1RazorCode = @"
<BitMenuButton Text=""MenuButton"" TItem=""BitMenuButtonOption"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>";

    private readonly string example2RazorCode = @"
<BitMenuButton Text=""Split"" TItem=""BitMenuButtonOption"" Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>";

    private readonly string example3RazorCode = @"
<BitMenuButton Text=""Fill"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""Outline"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""Text"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""Fill"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"" Disabled>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""Outline"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"" Disabled>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""Text"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" Disabled>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>


<BitMenuButton Text=""Fill"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"" Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""Outline"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"" Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""Text"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""Fill"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"" Disabled Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""Outline"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"" Disabled Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""Text"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" Disabled Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>";

    private readonly string example4RazorCode = @"
<BitMenuButton TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"" Sticky>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"" Split Sticky>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"" Sticky>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"" Split Sticky>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" Sticky>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" Split Sticky>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>";

    private readonly string example5RazorCode = @"
<BitMenuButton Text=""IconName"" IconName=""@BitIconName.Edit"" TItem=""BitMenuButtonOption"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" IconName=""@BitIconName.Emoji"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IconName=""@BitIconName.Emoji"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" IconName=""@BitIconName.Emoji2"" />
</BitMenuButton>

<BitMenuButton Text=""ChevronDownIconName"" TItem=""BitMenuButtonOption"" ChevronDownIconName=""@BitIconName.DoubleChevronDown"" Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" IconName=""@BitIconName.Emoji"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IconName=""@BitIconName.Emoji"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" IconName=""@BitIconName.Emoji2"" />
</BitMenuButton>

<BitMenuButton Text=""No icon"" TItem=""BitMenuButtonOption"" IconName=""@BitIconName.Edit"" NoIcon>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" IconName=""@BitIconName.Emoji"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IconName=""@BitIconName.Emoji"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" IconName=""@BitIconName.Emoji2"" />
</BitMenuButton>

<BitMenuButton Sticky TItem=""BitMenuButtonOption"" NoIcon>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" IconName=""@BitIconName.Emoji"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IconName=""@BitIconName.Emoji"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" IconName=""@BitIconName.Emoji2"" />
</BitMenuButton>

<BitMenuButton IconOnly AriaLabel=""More actions"" IconName=""@BitIconName.More"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" IconName=""@BitIconName.Emoji"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IconName=""@BitIconName.Emoji"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" IconName=""@BitIconName.Emoji2"" />
</BitMenuButton>

<BitMenuButton IconOnly AriaLabel=""More actions"" IconName=""@BitIconName.More"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" IconName=""@BitIconName.Emoji"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IconName=""@BitIconName.Emoji"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" IconName=""@BitIconName.Emoji2"" />
</BitMenuButton>

<BitMenuButton IconOnly Split AriaLabel=""Save"" IconName=""@BitIconName.Save"" TItem=""BitMenuButtonOption"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" IconName=""@BitIconName.Emoji"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IconName=""@BitIconName.Emoji"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" IconName=""@BitIconName.Emoji2"" />
</BitMenuButton>";

    private readonly string example6RazorCode = @"
<BitMenuButton Text=""Primary"" TItem=""BitMenuButtonOption"" Background=""BitColorKind.Primary"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""Secondary"" TItem=""BitMenuButtonOption"" Background=""BitColorKind.Secondary"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""Tertiary"" TItem=""BitMenuButtonOption"" Background=""BitColorKind.Tertiary"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""Transparent"" TItem=""BitMenuButtonOption"" Background=""BitColorKind.Transparent"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""Scrolling menu"" TItem=""BitMenuButtonOption"" MaxHeight=""10rem"">
    @for (var i = 1; i <= 20; i++)
    {
        var index = i;
        <BitMenuButtonOption Text=""@($""Option {index}"")"" Key=""@index.ToString()"" />
    }
</BitMenuButton>";

    private readonly string example7RazorCode = @"
<BitMenuButton Text=""Toggle"" TItem=""BitMenuButtonOption"" Split Toggle>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>


<BitMenuButton Text=""DefaultToggled"" TItem=""BitMenuButtonOption"" Split Toggle DefaultToggled=""true"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>


<BitMenuButton Text=""Fill"" TItem=""BitMenuButtonOption"" Split Toggle Variant=""BitVariant.Fill"" DefaultToggled=""true"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""Outline"" TItem=""BitMenuButtonOption"" Split Toggle Variant=""BitVariant.Outline"" DefaultToggled=""true"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""Text"" TItem=""BitMenuButtonOption"" Split Toggle Variant=""BitVariant.Text"" DefaultToggled=""true"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""Fill"" TItem=""BitMenuButtonOption"" Split Toggle Variant=""BitVariant.Fill"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""Outline"" TItem=""BitMenuButtonOption"" Split Toggle Variant=""BitVariant.Outline"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""Text"" TItem=""BitMenuButtonOption"" Split Toggle Variant=""BitVariant.Text"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>


<BitMenuButton Text=""Two-way"" TItem=""BitMenuButtonOption"" Split Toggle @bind-Toggled=""optionToggled"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitCheckbox Label=""Toggled"" @bind-Value=""optionToggled"" />


<BitMenuButton Text=""OnToggleChange"" TItem=""BitMenuButtonOption"" Split Toggle OnToggleChange=""v => optionToggledValue = v"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<div>OnToggleChange: @optionToggledValue</div>";

    private readonly string example8RazorCode = @"
<BitMenuButton Text=""Columns"" TItem=""BitMenuButtonOption"" CloseOnItemClick=""false"" IconName=""@BitIconName.ColumnVerticalSection"">
    <BitMenuButtonOption Text=""Name"" Key=""name"" Checkable @bind-IsChecked=""optionShowName"" />
    <BitMenuButtonOption Text=""Status"" Key=""status"" Checkable @bind-IsChecked=""optionShowStatus"" />
    <BitMenuButtonOption Text=""Owner"" Key=""owner"" Checkable @bind-IsChecked=""optionShowOwner"" />
    <BitMenuButtonOption Text=""Reset to defaults"" Key=""reset"" IconName=""@BitIconName.Refresh"" OnClick=""_ => ResetColumns()"" />
</BitMenuButton>

<BitMenuButton Text=""Closes on click"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"" CheckIconName=""@BitIconName.CheckboxCompositeReversed"">
    <BitMenuButtonOption Text=""Wrap lines"" Key=""wrap"" Checkable @bind-IsChecked=""optionWrapLines"" />
    <BitMenuButtonOption Text=""Show whitespace"" Key=""whitespace"" Checkable />
</BitMenuButton>

<BitMenuButton Text=""Sort by"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" IconName=""@BitIconName.Sort"">
    <BitMenuButtonOption Text=""Name"" Key=""name"" RadioGroup=""sort"" @bind-IsChecked=""optionSortByName"" />
    <BitMenuButtonOption Text=""Date modified"" Key=""date"" RadioGroup=""sort"" @bind-IsChecked=""optionSortByDate"" />
    <BitMenuButtonOption Text=""Size"" Key=""size"" RadioGroup=""sort"" @bind-IsChecked=""optionSortBySize"" />
</BitMenuButton>

<div>Visible columns: @VisibleColumns, sorted by @SortedBy</div>";

    private readonly string example8CsharpCode = @"
private bool optionShowName = true;
private bool optionShowStatus = true;
private bool optionShowOwner;

private bool optionWrapLines = true;

private string VisibleColumns => string.Join("", "", new[]
{
    optionShowName ? ""Name"" : null,
    optionShowStatus ? ""Status"" : null,
    optionShowOwner ? ""Owner"" : null
}.Where(c => c is not null));

private bool optionSortByName = true;
private bool optionSortByDate;
private bool optionSortBySize;

private string SortedBy => optionSortByName ? ""Name"" : optionSortByDate ? ""Date modified"" : ""Size"";

private void ResetColumns()
{
    optionShowName = true;
    optionShowStatus = true;
    optionShowOwner = false;
}";

    private readonly string example9RazorCode = @"
<style>
    .item-template-box {
        display: flex;
        width: 100%;
    }
</style>


<BitMenuButton TItem=""BitMenuButtonOption"">
    <HeaderTemplate>
        <div style=""font-weight: bold; color: var(--bit-clr-pri-text);"">
            Custom Header!
        </div>
    </HeaderTemplate>
    <Options>
        <BitMenuButtonOption Text=""Option A"" Key=""A"" />
        <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
        <BitMenuButtonOption Text=""Option C"" Key=""C"" />
    </Options>
</BitMenuButton>


<BitMenuButton Text=""Options"" TItem=""BitMenuButtonOption"" Split>
    <ItemTemplate Context=""item"">
        <div class=""item-template-box"">
            <span style=""color:brown"">@item.Text (@item.Key)</span>
        </div>
    </ItemTemplate>
    <Options>
        <BitMenuButtonOption Text=""Add"" Key=""add-key"" IconName=""@BitIconName.Add"" />
        <BitMenuButtonOption Text=""Edit"" Key=""edit-key"" IconName=""@BitIconName.Edit"" />
        <BitMenuButtonOption Text=""Delete"" Key=""delete-key"" IconName=""@BitIconName.Delete"" />
    </Options>
</BitMenuButton>


<BitMenuButton Text=""Options"" TItem=""BitMenuButtonOption"">
    <BitMenuButtonOption Text=""Add"" Key=""add-key"" IconName=""@BitIconName.Add"">
        <Template Context=""item""><div class=""item-template-box"" style=""color:green"">@item.Text (@item.Key)</div></Template>
    </BitMenuButtonOption>
    <BitMenuButtonOption Text=""Edit"" Key=""edit-key"" IconName=""@BitIconName.Edit"">
        <Template Context=""item""><div class=""item-template-box"" style=""color:yellow"">@item.Text (@item.Key)</div></Template>
    </BitMenuButtonOption>
    <BitMenuButtonOption Text=""Delete"" Key=""delete-key"" IconName=""@BitIconName.Delete"">
        <Template Context=""item""><div class=""item-template-box"" style=""color:red"">@item.Text (@item.Key)</div></Template>
    </BitMenuButtonOption>
</BitMenuButton>";

    private readonly string example10RazorCode = @"
<BitMenuButton Text=""Options""
               OnChange=""(BitMenuButtonOption item) => exampleChangedOption = item?.Key""
               OnClick=""(BitMenuButtonOption item) => exampleClickedOption = item?.Key"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" IconName=""@BitIconName.Emoji"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IconName=""@BitIconName.Emoji"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" IconName=""@BitIconName.Emoji2"" />
</BitMenuButton>

<BitMenuButton Split Text=""Options"" TItem=""BitMenuButtonOption""
               OnChange=""(BitMenuButtonOption item) => exampleChangedOption = item?.Key""
               OnClick=""@((BitMenuButtonOption item) => exampleClickedOption = ""Main button clicked"")"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" IconName=""@BitIconName.Emoji"" OnClick=""@(_ => exampleClickedOption = $""Option A"")"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IconName=""@BitIconName.Emoji"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" IconName=""@BitIconName.Emoji2"" OnClick=""@(_ => exampleClickedOption = $""Option C"")"" />
</BitMenuButton>

<BitMenuButton Sticky
               OnChange=""(BitMenuButtonOption item) => exampleChangedOption = item?.Key""
               OnClick=""(BitMenuButtonOption item) => exampleClickedOption = item?.Key"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" IconName=""@BitIconName.Emoji"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IconName=""@BitIconName.Emoji"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" IconName=""@BitIconName.Emoji2"" />
</BitMenuButton>

<BitMenuButton Split Sticky TItem=""BitMenuButtonOption""
               OnChange=""(BitMenuButtonOption item) => exampleChangedOption = item?.Key""
               OnClick=""(BitMenuButtonOption item) => exampleClickedOption = item?.Key"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" IconName=""@BitIconName.Emoji"" OnClick=""@(_ => exampleClickedOption = $""Option A"")"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IconName=""@BitIconName.Emoji"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" IconName=""@BitIconName.Emoji2"" OnClick=""@(_ => exampleClickedOption = $""Option C"")"" />
</BitMenuButton>


<div>Changed option: @exampleChangedOption</div>
<div>Clicked option: @exampleClickedOption</div>";

    private readonly string example10CsharpCode = @"
private string? exampleChangedOption;
private string? exampleClickedOption;";

    private readonly string example11RazorCode = @"
<BitMenuButton Text=""Coming soon..."" TItem=""BitMenuButtonOption"" Disabled />


<BitMenuButton Sticky @bind-SelectedItem=""twoWaySelectedOption"" TItem=""BitMenuButtonOption"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" @ref=""optionA"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" @ref=""optionB"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" @ref=""optionC"" />
</BitMenuButton>
<BitChoiceGroup Horizontal TItem=""BitChoiceGroupOption<BitMenuButtonOption>"" TValue=""BitMenuButtonOption"" @bind-Value=""@twoWaySelectedOption"">
    <BitChoiceGroupOption Text=""Option A"" Id=""A"" Value=""optionA"" />
    <BitChoiceGroupOption Text=""Option B"" Id=""B"" Value=""optionB"" IsDisabled />
    <BitChoiceGroupOption Text=""Option C"" Id=""C"" Value=""optionC"" />
</BitChoiceGroup>


<BitMenuButton Sticky TItem=""BitMenuButtonOption"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" IconName=""@BitIconName.Emoji"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IconName=""@BitIconName.Emoji"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" IconName=""@BitIconName.Emoji2"" IsSelected=""true"" />
</BitMenuButton>


<BitMenuButton Sticky IsOpen=""oneWayIsOpen"" TItem=""BitMenuButtonOption"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitCheckbox Label=""One-way IsOpen"" @bind-Value=""oneWayIsOpen"" OnChange=""async _ => { await Task.Delay(2000); oneWayIsOpen = false; }"" />


<BitMenuButton Sticky @bind-IsOpen=""twoWayIsOpen"" TItem=""BitMenuButtonOption"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitCheckbox Label=""Two-way IsOpen"" @bind-Value=""twoWayIsOpen"" />";

    private readonly string example11CsharpCode = @"
private BitMenuButtonOption twoWaySelectedOption = default!;
private BitMenuButtonOption optionA = default!;
private BitMenuButtonOption optionB = default!;
private BitMenuButtonOption optionC = default!;
private bool oneWayIsOpen;
private bool twoWayIsOpen;

private bool _optionsCaptured;

// An option captured with @ref is assigned only AFTER the render that created it, so that render
// hands the choice group three null Values and it can match none of them. One more render once
// they are captured is what lets it show, and follow, the menu button's selection.
protected override void OnAfterRender(bool firstRender)
{
    if (_optionsCaptured || optionA is null) return;

    _optionsCaptured = true;

    StateHasChanged();
}";

    private readonly string example12RazorCode = @"
<BitMenuButton Text=""File"" TItem=""BitMenuButtonOption"" IconName=""@BitIconName.OpenFile"">
    <BitMenuButtonOption Text=""Document"" IsHeader />
    <BitMenuButtonOption Text=""New"" Key=""new"" IconName=""@BitIconName.Add"" SecondaryText=""Ctrl+N"" />
    <BitMenuButtonOption Text=""Open"" Key=""open"" IconName=""@BitIconName.OpenFile"" SecondaryText=""Ctrl+O"" />
    <BitMenuButtonOption IsSeparator />
    <BitMenuButtonOption Text=""Save"" Key=""save"" IconName=""@BitIconName.Save"" SecondaryText=""Ctrl+S"" />
    <BitMenuButtonOption Text=""Save as"" Key=""save-as"" IconName=""@BitIconName.SaveAs"" />
    <BitMenuButtonOption IsSeparator />
    <BitMenuButtonOption Text=""Danger zone"" IsHeader />
    <BitMenuButtonOption Text=""Delete"" Key=""delete"" IconName=""@BitIconName.Delete"" SecondaryText=""Del"" />
</BitMenuButton>

<BitMenuButton Split Sticky TItem=""BitMenuButtonOption"">
    <BitMenuButtonOption Text=""Document"" IsHeader />
    <BitMenuButtonOption Text=""New"" Key=""new"" IconName=""@BitIconName.Add"" SecondaryText=""Ctrl+N"" />
    <BitMenuButtonOption Text=""Open"" Key=""open"" IconName=""@BitIconName.OpenFile"" SecondaryText=""Ctrl+O"" />
    <BitMenuButtonOption IsSeparator />
    <BitMenuButtonOption Text=""Save"" Key=""save"" IconName=""@BitIconName.Save"" SecondaryText=""Ctrl+S"" />
    <BitMenuButtonOption Text=""Save as"" Key=""save-as"" IconName=""@BitIconName.SaveAs"" />
    <BitMenuButtonOption IsSeparator />
    <BitMenuButtonOption Text=""Danger zone"" IsHeader />
    <BitMenuButtonOption Text=""Delete"" Key=""delete"" IconName=""@BitIconName.Delete"" SecondaryText=""Del"" />
</BitMenuButton>";

    private readonly string example13RazorCode = @"
<BitMenuButton Text=""Links"" TItem=""BitMenuButtonOption"" IconName=""@BitIconName.Globe"">
    <BitMenuButtonOption Text=""bit platform"" Key=""bit"" IconName=""@BitIconName.Globe"" Href=""https://bitplatform.dev"" Target=""_blank"" Title=""The bit platform website"" />
    <BitMenuButtonOption Text=""GitHub repo"" Key=""github"" IconName=""@BitIconName.Link"" Href=""https://github.com/bitfoundation/bitplatform"" Target=""_blank"" Title=""The bit platform GitHub repository"" />
    <BitMenuButtonOption IsSeparator />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" IconName=""@BitIconName.Emoji2"" Title=""A regular option"" />
</BitMenuButton>";

    private readonly string example14RazorCode = @"
<BitMenuButton Text=""Full width"" TItem=""BitMenuButtonOption"" FullWidth>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" IconName=""@BitIconName.Emoji"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IconName=""@BitIconName.Emoji"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" IconName=""@BitIconName.Emoji2"" />
</BitMenuButton>

<BitMenuButton Text=""Full width split"" TItem=""BitMenuButtonOption"" FullWidth Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" IconName=""@BitIconName.Emoji"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IconName=""@BitIconName.Emoji"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" IconName=""@BitIconName.Emoji2"" />
</BitMenuButton>";

    private readonly string example15RazorCode = @"
<BitMenuButton Split Text=""Save"" IconName=""@BitIconName.Save"" AutoLoading LoadingLabel=""Saving...""
               OnClick=""(BitMenuButtonOption _) => HandleOnSaveClick()"" TItem=""BitMenuButtonOption"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" IconName=""@BitIconName.Emoji"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IconName=""@BitIconName.Emoji"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" IconName=""@BitIconName.Emoji2"" />
</BitMenuButton>

<BitMenuButton Split Text=""Refresh"" IconName=""@BitIconName.Refresh"" AutoLoading LoadingDelay=""500""
               OnClick=""(BitMenuButtonOption _) => HandleOnRefreshClick()"" TItem=""BitMenuButtonOption"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" IconName=""@BitIconName.Emoji"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IconName=""@BitIconName.Emoji"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" IconName=""@BitIconName.Emoji2"" />
</BitMenuButton>

<BitMenuButton Text=""Loading"" Loading=""optionLoading"" TItem=""BitMenuButtonOption"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" IconName=""@BitIconName.Emoji"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IconName=""@BitIconName.Emoji"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" IconName=""@BitIconName.Emoji2"" />
</BitMenuButton>
<BitCheckbox Label=""Loading"" @bind-Value=""optionLoading"" />

<BitMenuButton Split Text=""Upload"" IconName=""@BitIconName.Upload"" AutoLoading
               OnClick=""(BitMenuButtonOption _) => HandleOnSaveClick()"" TItem=""BitMenuButtonOption"">
    <LoadingTemplate>
        <BitEllipsisLoading CustomSize=""24"" CustomColor=""currentColor"" />
    </LoadingTemplate>
    <Options>
        <BitMenuButtonOption Text=""Option A"" Key=""A"" IconName=""@BitIconName.Emoji"" />
        <BitMenuButtonOption Text=""Option B"" Key=""B"" IconName=""@BitIconName.Emoji"" IsDisabled />
        <BitMenuButtonOption Text=""Option C"" Key=""C"" IconName=""@BitIconName.Emoji2"" />
    </Options>
</BitMenuButton>";

    private readonly string example15CsharpCode = @"
private bool optionLoading;

private async Task HandleOnSaveClick() => await Task.Delay(2000);

private async Task HandleOnRefreshClick() => await Task.Delay(2000);";

    private readonly string example16RazorCode = @"
<BitMenuButton Text=""Hover over me"" Title=""The menu button tooltip"" TItem=""BitMenuButtonOption""
               AriaDescription=""Opens a menu of three commands."">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" IconName=""@BitIconName.Emoji"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IconName=""@BitIconName.Emoji"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" IconName=""@BitIconName.Emoji2"" />
</BitMenuButton>

<BitMenuButton Split Text=""Save"" Title=""Save the document"" ChevronDownTitle=""More save options""
               ChevronDownAriaLabel=""More save options"" TItem=""BitMenuButtonOption"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" IconName=""@BitIconName.Emoji"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IconName=""@BitIconName.Emoji"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" IconName=""@BitIconName.Emoji2"" />
</BitMenuButton>

<BitMenuButton IconOnly AriaLabel=""More actions"" IconName=""@BitIconName.More"" Variant=""BitVariant.Text"" TItem=""BitMenuButtonOption"">
    <BitMenuButtonOption Key=""share"" IconName=""@BitIconName.Share"" AriaLabel=""Share this page"" />
    <BitMenuButtonOption Key=""print"" IconName=""@BitIconName.Print"" AriaLabel=""Print this page"" />
</BitMenuButton>

<BitMenuButton Text=""Disabled options"" TItem=""BitMenuButtonOption"" DisabledInteractive Variant=""BitVariant.Outline"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" IconName=""@BitIconName.Emoji"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IconName=""@BitIconName.Emoji"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" IconName=""@BitIconName.Emoji2"" />
</BitMenuButton>";

    private readonly string example17RazorCode = @"
<BitMenuButton Text=""TopAndBottom"" DropDirection=""BitDropDirection.TopAndBottom"" TItem=""BitMenuButtonOption"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
    <BitMenuButtonOption Text=""Option D"" Key=""D"" />
    <BitMenuButtonOption Text=""Option E"" Key=""E"" />
    <BitMenuButtonOption Text=""Option F"" Key=""F"" />
</BitMenuButton>

<BitMenuButton Text=""All"" DropDirection=""BitDropDirection.All"" TItem=""BitMenuButtonOption"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
    <BitMenuButtonOption Text=""Option D"" Key=""D"" />
    <BitMenuButtonOption Text=""Option E"" Key=""E"" />
    <BitMenuButtonOption Text=""Option F"" Key=""F"" />
</BitMenuButton>";

    private readonly string example18RazorCode = @"
<BitMenuButton Text=""Insert"" TItem=""BitMenuButtonOption"" IconName=""@BitIconName.Add""
               OnClick=""(BitMenuButtonOption? o) => submenuClickedOption = o?.Text"">
    <BitMenuButtonOption Text=""Text box"" Key=""text"" IconName=""@BitIconName.TextBox"" />
    <BitMenuButtonOption Text=""Chart"" Key=""chart"" IconName=""@BitIconName.BarChart4"">
        <BitMenuButtonOption Text=""Common"" IsHeader />
        <BitMenuButtonOption Text=""Bar"" Key=""bar"" IconName=""@BitIconName.BarChartHorizontal"" />
        <BitMenuButtonOption Text=""Line"" Key=""line"" IconName=""@BitIconName.LineChart"" />
        <BitMenuButtonOption IsSeparator />
        <BitMenuButtonOption Text=""More"" Key=""more"" IconName=""@BitIconName.More"">
            <BitMenuButtonOption Text=""Scatter"" Key=""scatter"" />
            <BitMenuButtonOption Text=""Bubble"" Key=""bubble"" IsDisabled />
        </BitMenuButtonOption>
    </BitMenuButtonOption>
    <BitMenuButtonOption Text=""Table"" Key=""table"" IconName=""@BitIconName.Table"" />
</BitMenuButton>

<BitMenuButton Split Text=""Share"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline""
               SubmenuIconName=""@BitIconName.ChevronRightMed""
               OnClick=""(BitMenuButtonOption? o) => submenuClickedOption = o?.Text"">
    <BitMenuButtonOption Text=""Copy link"" Key=""copy"" IconName=""@BitIconName.Link"" SecondaryText=""Ctrl+C"" />
    <BitMenuButtonOption Text=""Send to"" Key=""send"" IconName=""@BitIconName.Send"">
        <BitMenuButtonOption Text=""Email"" Key=""email"" IconName=""@BitIconName.Mail"" SecondaryText=""Ctrl+E"" />
        <BitMenuButtonOption Text=""Teams"" Key=""teams"" IconName=""@BitIconName.TeamsLogo"" />
        <BitMenuButtonOption Text=""Printer"" Key=""printer"" IconName=""@BitIconName.Print"" IsDisabled />
    </BitMenuButtonOption>
</BitMenuButton>

<div>Clicked item: @submenuClickedOption</div>";

    private readonly string example19RazorCode = @"
@* The params object carries a default down to every menu button under it, and never overwrites what one set itself. *@
<BitParams Parameters=""menuButtonParams"">
    <BitMenuButton Text=""Sort"" TItem=""BitMenuButtonOption"">
        <BitMenuButtonOption Text=""Option A"" Key=""A"" />
        <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
        <BitMenuButtonOption Text=""Option C"" Key=""C"" />
    </BitMenuButton>
    <BitMenuButton Text=""Group"" TItem=""BitMenuButtonOption"">
        <BitMenuButtonOption Text=""Option A"" Key=""A"" />
        <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
        <BitMenuButtonOption Text=""Option C"" Key=""C"" />
    </BitMenuButton>
    <BitMenuButton Text=""Export"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"">
        <BitMenuButtonOption Text=""Option A"" Key=""A"" />
        <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
        <BitMenuButtonOption Text=""Option C"" Key=""C"" />
    </BitMenuButton>
</BitParams>

<BitMenuButton Text=""Outside the cascade"" TItem=""BitMenuButtonOption"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>";

    private readonly string example19CsharpCode = @"
private readonly BitMenuButtonParams[] menuButtonParams =
[
    new()
    {
        Variant = BitVariant.Outline,
        IconName = BitIconName.Filter
    }
];";

    private readonly string example20RazorCode = @"
<BitMenuButton Text=""Share"" IconName=""@BitIconName.Share"" Responsive TItem=""BitMenuButtonOption"">
    <BitMenuButtonOption Text=""Copy link"" Key=""copy"" IconName=""@BitIconName.Link"" />
    <BitMenuButtonOption Text=""Email"" Key=""email"" IconName=""@BitIconName.Mail"" />
    <BitMenuButtonOption Text=""Download"" Key=""download"" IconName=""@BitIconName.Download"" />
    <BitMenuButtonOption IsSeparator />
    <BitMenuButtonOption Text=""Report"" Key=""report"" IconName=""@BitIconName.Flag"" />
</BitMenuButton>

<BitMenuButton Text=""Share"" Responsive Split TItem=""BitMenuButtonOption"">
    <BitMenuButtonOption Text=""Copy link"" Key=""copy"" IconName=""@BitIconName.Link"" />
    <BitMenuButtonOption Text=""Email"" Key=""email"" IconName=""@BitIconName.Mail"" />
    <BitMenuButtonOption Text=""Download"" Key=""download"" IconName=""@BitIconName.Download"" />
    <BitMenuButtonOption IsSeparator />
    <BitMenuButtonOption Text=""Report"" Key=""report"" IconName=""@BitIconName.Flag"" />
</BitMenuButton>";

    private readonly string example21RazorCode = @"
<div class=""context-area"" tabindex=""0""
     @oncontextmenu=""e => contextMenuButton.OpenAt(e)"" @oncontextmenu:preventDefault>
    Right-click here
</div>
<BitMenuButton @ref=""contextMenuButton"" NoOverlay Text=""Edit"" TItem=""BitMenuButtonOption""
               OnClick=""(BitMenuButtonOption? item) => contextClickedOption = item?.Text ?? contextClickedOption"">
    <BitMenuButtonOption Text=""Cut"" Key=""cut"" IconName=""@BitIconName.Cut"" />
    <BitMenuButtonOption Text=""Copy"" Key=""copy"" IconName=""@BitIconName.Copy"" />
    <BitMenuButtonOption Text=""Paste"" Key=""paste"" IconName=""@BitIconName.Paste"" />
    <BitMenuButtonOption IsSeparator />
    <BitMenuButtonOption Text=""Delete"" Key=""delete"" IconName=""@BitIconName.Delete"" />
</BitMenuButton>

<div>Clicked item: <b>@contextClickedOption</b></div>";

    private readonly string example21CsharpCode = @"
private string? contextClickedOption;
private BitMenuButton<BitMenuButtonOption> contextMenuButton = default!;";

    private readonly string example22RazorCode = @"
<BitMenuButton Text=""Components"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" OpenOnHover>
    <BitMenuButtonOption Text=""MenuButton"" Key=""menubutton"" IconName=""@BitIconName.ContextMenu""
                         Description=""A button that opens a menu of actions or links""
                         Href=""/components/menubutton"" Match=""BitNavMatch.Exact"" />
    <BitMenuButtonOption Text=""DropMenu"" Key=""dropmenu"" IconName=""@BitIconName.Dropdown""
                         Description=""A button that opens any content""
                         Href=""/components/dropmenu"" Match=""BitNavMatch.Exact"" />
    <BitMenuButtonOption Text=""Navs"" Key=""navs"" IconName=""@BitIconName.Nav2DMapView"" Description=""The ways around an app"">
        <BitMenuButtonOption Text=""Nav"" Key=""nav"" Description=""A tree of links"" Href=""/components/nav"" Match=""BitNavMatch.Exact"" />
        <BitMenuButtonOption Text=""NavBar"" Key=""navbar"" Description=""A bar of links"" Href=""/components/navbar"" Match=""BitNavMatch.Exact"" />
        <BitMenuButtonOption Text=""Breadcrumb"" Key=""breadcrumb"" Description=""The path to the current page"" Href=""/components/breadcrumb"" Match=""BitNavMatch.Exact"" />
    </BitMenuButtonOption>
</BitMenuButton>
<BitMenuButton Text=""With delays"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" OpenOnHover
               HoverOpenDelay=""400"" HoverCloseDelay=""600"">
    <BitMenuButtonOption Text=""MenuButton"" Key=""menubutton"" IconName=""@BitIconName.ContextMenu""
                         Description=""A button that opens a menu of actions or links""
                         Href=""/components/menubutton"" Match=""BitNavMatch.Exact"" />
    <BitMenuButtonOption Text=""DropMenu"" Key=""dropmenu"" IconName=""@BitIconName.Dropdown""
                         Description=""A button that opens any content""
                         Href=""/components/dropmenu"" Match=""BitNavMatch.Exact"" />
    <BitMenuButtonOption Text=""Navs"" Key=""navs"" IconName=""@BitIconName.Nav2DMapView"" Description=""The ways around an app"">
        <BitMenuButtonOption Text=""Nav"" Key=""nav"" Description=""A tree of links"" Href=""/components/nav"" Match=""BitNavMatch.Exact"" />
        <BitMenuButtonOption Text=""NavBar"" Key=""navbar"" Description=""A bar of links"" Href=""/components/navbar"" Match=""BitNavMatch.Exact"" />
        <BitMenuButtonOption Text=""Breadcrumb"" Key=""breadcrumb"" Description=""The path to the current page"" Href=""/components/breadcrumb"" Match=""BitNavMatch.Exact"" />
    </BitMenuButtonOption>
</BitMenuButton>";

    private readonly string example23RazorCode = @"
<BitMenuButton Text=""Primary"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"" Color=""BitColor.Primary"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""Primary"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"" Color=""BitColor.Primary"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""Primary"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" Color=""BitColor.Primary"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""Primary"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"" Color=""BitColor.Primary"" Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""Primary"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"" Color=""BitColor.Primary"" Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""Primary"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" Color=""BitColor.Primary"" Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>


<BitMenuButton Text=""Secondary"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"" Color=""BitColor.Secondary"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""Secondary"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"" Color=""BitColor.Secondary"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""Secondary"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" Color=""BitColor.Secondary"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""Secondary"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"" Color=""BitColor.Secondary"" Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""Secondary"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"" Color=""BitColor.Secondary"" Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""Secondary"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" Color=""BitColor.Secondary"" Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>


<BitMenuButton Text=""Tertiary"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"" Color=""BitColor.Tertiary"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""Tertiary"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"" Color=""BitColor.Tertiary"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""Tertiary"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" Color=""BitColor.Tertiary"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""Tertiary"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"" Color=""BitColor.Tertiary"" Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""Tertiary"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"" Color=""BitColor.Tertiary"" Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""Tertiary"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" Color=""BitColor.Tertiary"" Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>


<BitMenuButton Text=""Info"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"" Color=""BitColor.Info"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""Info"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"" Color=""BitColor.Info"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""Info"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" Color=""BitColor.Info"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""Info"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"" Color=""BitColor.Info"" Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""Info"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"" Color=""BitColor.Info"" Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""Info"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" Color=""BitColor.Info"" Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>


<BitMenuButton Text=""Success"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"" Color=""BitColor.Success"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""Success"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"" Color=""BitColor.Success"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""Success"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" Color=""BitColor.Success"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""Success"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"" Color=""BitColor.Success"" Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""Success"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"" Color=""BitColor.Success"" Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""Success"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" Color=""BitColor.Success"" Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>


<BitMenuButton Text=""Warning"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"" Color=""BitColor.Warning"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""Warning"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"" Color=""BitColor.Warning"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""Warning"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" Color=""BitColor.Warning"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""Warning"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"" Color=""BitColor.Warning"" Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""Warning"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"" Color=""BitColor.Warning"" Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""Warning"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" Color=""BitColor.Warning"" Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>


<BitMenuButton Text=""SevereWarning"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"" Color=""BitColor.SevereWarning"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""SevereWarning"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"" Color=""BitColor.SevereWarning"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""SevereWarning"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" Color=""BitColor.SevereWarning"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""SevereWarning"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"" Color=""BitColor.SevereWarning"" Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""SevereWarning"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"" Color=""BitColor.SevereWarning"" Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""SevereWarning"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" Color=""BitColor.SevereWarning"" Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>


<BitMenuButton Text=""Error"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"" Color=""BitColor.Error"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""Error"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"" Color=""BitColor.Error"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""Error"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" Color=""BitColor.Error"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""Error"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"" Color=""BitColor.Error"" Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""Error"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"" Color=""BitColor.Error"" Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""Error"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" Color=""BitColor.Error"" Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>


<BitMenuButton Text=""PrimaryBackground"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"" Color=""BitColor.PrimaryBackground"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""PrimaryBackground"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"" Color=""BitColor.PrimaryBackground"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""PrimaryBackground"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" Color=""BitColor.PrimaryBackground"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""PrimaryBackground"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"" Color=""BitColor.PrimaryBackground"" Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""PrimaryBackground"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"" Color=""BitColor.PrimaryBackground"" Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""PrimaryBackground"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" Color=""BitColor.PrimaryBackground"" Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>


<BitMenuButton Text=""SecondaryBackground"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"" Color=""BitColor.SecondaryBackground"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""SecondaryBackground"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"" Color=""BitColor.SecondaryBackground"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""SecondaryBackground"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" Color=""BitColor.SecondaryBackground"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""SecondaryBackground"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"" Color=""BitColor.SecondaryBackground"" Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""SecondaryBackground"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"" Color=""BitColor.SecondaryBackground"" Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""SecondaryBackground"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" Color=""BitColor.SecondaryBackground"" Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>


<BitMenuButton Text=""TertiaryBackground"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"" Color=""BitColor.TertiaryBackground"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""TertiaryBackground"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"" Color=""BitColor.TertiaryBackground"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""TertiaryBackground"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" Color=""BitColor.TertiaryBackground"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""TertiaryBackground"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"" Color=""BitColor.TertiaryBackground"" Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""TertiaryBackground"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"" Color=""BitColor.TertiaryBackground"" Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""TertiaryBackground"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" Color=""BitColor.TertiaryBackground"" Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>


<BitMenuButton Text=""PrimaryForeground"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"" Color=""BitColor.PrimaryForeground"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""PrimaryForeground"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"" Color=""BitColor.PrimaryForeground"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""PrimaryForeground"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" Color=""BitColor.PrimaryForeground"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""PrimaryForeground"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"" Color=""BitColor.PrimaryForeground"" Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""PrimaryForeground"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"" Color=""BitColor.PrimaryForeground"" Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""PrimaryForeground"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" Color=""BitColor.PrimaryForeground"" Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>


<BitMenuButton Text=""SecondaryForeground"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"" Color=""BitColor.SecondaryForeground"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""SecondaryForeground"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"" Color=""BitColor.SecondaryForeground"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""SecondaryForeground"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" Color=""BitColor.SecondaryForeground"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""SecondaryForeground"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"" Color=""BitColor.SecondaryForeground"" Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""SecondaryForeground"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"" Color=""BitColor.SecondaryForeground"" Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""SecondaryForeground"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" Color=""BitColor.SecondaryForeground"" Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>


<BitMenuButton Text=""TertiaryForeground"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"" Color=""BitColor.TertiaryForeground"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""TertiaryForeground"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"" Color=""BitColor.TertiaryForeground"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""TertiaryForeground"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" Color=""BitColor.TertiaryForeground"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""TertiaryForeground"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"" Color=""BitColor.TertiaryForeground"" Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""TertiaryForeground"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"" Color=""BitColor.TertiaryForeground"" Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""TertiaryForeground"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" Color=""BitColor.TertiaryForeground"" Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>


<BitMenuButton Text=""PrimaryBorder"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"" Color=""BitColor.PrimaryBorder"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""PrimaryBorder"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"" Color=""BitColor.PrimaryBorder"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""PrimaryBorder"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" Color=""BitColor.PrimaryBorder"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""PrimaryBorder"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"" Color=""BitColor.PrimaryBorder"" Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""PrimaryBorder"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"" Color=""BitColor.PrimaryBorder"" Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""PrimaryBorder"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" Color=""BitColor.PrimaryBorder"" Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>


<BitMenuButton Text=""SecondaryBorder"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"" Color=""BitColor.SecondaryBorder"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""SecondaryBorder"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"" Color=""BitColor.SecondaryBorder"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""SecondaryBorder"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" Color=""BitColor.SecondaryBorder"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""SecondaryBorder"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"" Color=""BitColor.SecondaryBorder"" Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""SecondaryBorder"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"" Color=""BitColor.SecondaryBorder"" Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""SecondaryBorder"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" Color=""BitColor.SecondaryBorder"" Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>


<BitMenuButton Text=""TertiaryBorder"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"" Color=""BitColor.TertiaryBorder"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""TertiaryBorder"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"" Color=""BitColor.TertiaryBorder"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""TertiaryBorder"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" Color=""BitColor.TertiaryBorder"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""TertiaryBorder"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"" Color=""BitColor.TertiaryBorder"" Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""TertiaryBorder"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"" Color=""BitColor.TertiaryBorder"" Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""TertiaryBorder"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" Color=""BitColor.TertiaryBorder"" Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>


<!-- Disabled: -->

<BitMenuButton Text=""Primary"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"" Color=""BitColor.Primary"" Disabled>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""Primary"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"" Color=""BitColor.Primary"" Disabled>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""Primary"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" Color=""BitColor.Primary"" Disabled>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""Primary"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"" Color=""BitColor.Primary"" Disabled Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""Primary"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"" Color=""BitColor.Primary"" Disabled Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""Primary"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" Color=""BitColor.Primary"" Disabled Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>


<BitMenuButton Text=""Secondary"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"" Color=""BitColor.Secondary"" Disabled>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""Secondary"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"" Color=""BitColor.Secondary"" Disabled>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""Secondary"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" Color=""BitColor.Secondary"" Disabled>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""Secondary"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"" Color=""BitColor.Secondary"" Disabled Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""Secondary"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"" Color=""BitColor.Secondary"" Disabled Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""Secondary"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" Color=""BitColor.Secondary"" Disabled Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>


<BitMenuButton Text=""Tertiary"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"" Color=""BitColor.Tertiary"" Disabled>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""Tertiary"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"" Color=""BitColor.Tertiary"" Disabled>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""Tertiary"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" Color=""BitColor.Tertiary"" Disabled>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""Tertiary"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"" Color=""BitColor.Tertiary"" Disabled Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""Tertiary"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"" Color=""BitColor.Tertiary"" Disabled Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""Tertiary"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" Color=""BitColor.Tertiary"" Disabled Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>


<BitMenuButton Text=""Info"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"" Color=""BitColor.Info"" Disabled>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""Info"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"" Color=""BitColor.Info"" Disabled>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""Info"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" Color=""BitColor.Info"" Disabled>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""Info"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"" Color=""BitColor.Info"" Disabled Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""Info"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"" Color=""BitColor.Info"" Disabled Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""Info"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" Color=""BitColor.Info"" Disabled Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>


<BitMenuButton Text=""Success"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"" Color=""BitColor.Success"" Disabled>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""Success"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"" Color=""BitColor.Success"" Disabled>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""Success"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" Color=""BitColor.Success"" Disabled>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""Success"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"" Color=""BitColor.Success"" Disabled Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""Success"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"" Color=""BitColor.Success"" Disabled Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""Success"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" Color=""BitColor.Success"" Disabled Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>


<BitMenuButton Text=""Warning"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"" Color=""BitColor.Warning"" Disabled>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""Warning"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"" Color=""BitColor.Warning"" Disabled>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""Warning"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" Color=""BitColor.Warning"" Disabled>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""Warning"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"" Color=""BitColor.Warning"" Disabled Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""Warning"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"" Color=""BitColor.Warning"" Disabled Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""Warning"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" Color=""BitColor.Warning"" Disabled Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>


<BitMenuButton Text=""SevereWarning"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"" Color=""BitColor.SevereWarning"" Disabled>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""SevereWarning"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"" Color=""BitColor.SevereWarning"" Disabled>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""SevereWarning"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" Color=""BitColor.SevereWarning"" Disabled>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""SevereWarning"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"" Color=""BitColor.SevereWarning"" Disabled Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""SevereWarning"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"" Color=""BitColor.SevereWarning"" Disabled Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""SevereWarning"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" Color=""BitColor.SevereWarning"" Disabled Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>


<BitMenuButton Text=""Error"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"" Color=""BitColor.Error"" Disabled>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""Error"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"" Color=""BitColor.Error"" Disabled>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""Error"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" Color=""BitColor.Error"" Disabled>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""Error"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"" Color=""BitColor.Error"" Disabled Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""Error"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"" Color=""BitColor.Error"" Disabled Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""Error"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" Color=""BitColor.Error"" Disabled Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>


<BitMenuButton Text=""PrimaryBackground"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"" Color=""BitColor.PrimaryBackground"" Disabled>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""PrimaryBackground"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"" Color=""BitColor.PrimaryBackground"" Disabled>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""PrimaryBackground"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" Color=""BitColor.PrimaryBackground"" Disabled>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""PrimaryBackground"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"" Color=""BitColor.PrimaryBackground"" Disabled Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""PrimaryBackground"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"" Color=""BitColor.PrimaryBackground"" Disabled Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""PrimaryBackground"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" Color=""BitColor.PrimaryBackground"" Disabled Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>


<BitMenuButton Text=""SecondaryBackground"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"" Color=""BitColor.SecondaryBackground"" Disabled>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""SecondaryBackground"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"" Color=""BitColor.SecondaryBackground"" Disabled>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""SecondaryBackground"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" Color=""BitColor.SecondaryBackground"" Disabled>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""SecondaryBackground"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"" Color=""BitColor.SecondaryBackground"" Disabled Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""SecondaryBackground"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"" Color=""BitColor.SecondaryBackground"" Disabled Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""SecondaryBackground"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" Color=""BitColor.SecondaryBackground"" Disabled Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>


<BitMenuButton Text=""TertiaryBackground"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"" Color=""BitColor.TertiaryBackground"" Disabled>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""TertiaryBackground"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"" Color=""BitColor.TertiaryBackground"" Disabled>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""TertiaryBackground"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" Color=""BitColor.TertiaryBackground"" Disabled>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""TertiaryBackground"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"" Color=""BitColor.TertiaryBackground"" Disabled Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""TertiaryBackground"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"" Color=""BitColor.TertiaryBackground"" Disabled Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""TertiaryBackground"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" Color=""BitColor.TertiaryBackground"" Disabled Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>


<BitMenuButton Text=""PrimaryForeground"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"" Color=""BitColor.PrimaryForeground"" Disabled>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""PrimaryForeground"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"" Color=""BitColor.PrimaryForeground"" Disabled>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""PrimaryForeground"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" Color=""BitColor.PrimaryForeground"" Disabled>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""PrimaryForeground"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"" Color=""BitColor.PrimaryForeground"" Disabled Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""PrimaryForeground"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"" Color=""BitColor.PrimaryForeground"" Disabled Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""PrimaryForeground"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" Color=""BitColor.PrimaryForeground"" Disabled Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>


<BitMenuButton Text=""SecondaryForeground"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"" Color=""BitColor.SecondaryForeground"" Disabled>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""SecondaryForeground"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"" Color=""BitColor.SecondaryForeground"" Disabled>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""SecondaryForeground"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" Color=""BitColor.SecondaryForeground"" Disabled>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""SecondaryForeground"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"" Color=""BitColor.SecondaryForeground"" Disabled Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""SecondaryForeground"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"" Color=""BitColor.SecondaryForeground"" Disabled Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""SecondaryForeground"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" Color=""BitColor.SecondaryForeground"" Disabled Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>


<BitMenuButton Text=""TertiaryForeground"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"" Color=""BitColor.TertiaryForeground"" Disabled>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""TertiaryForeground"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"" Color=""BitColor.TertiaryForeground"" Disabled>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""TertiaryForeground"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" Color=""BitColor.TertiaryForeground"" Disabled>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""TertiaryForeground"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"" Color=""BitColor.TertiaryForeground"" Disabled Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""TertiaryForeground"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"" Color=""BitColor.TertiaryForeground"" Disabled Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""TertiaryForeground"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" Color=""BitColor.TertiaryForeground"" Disabled Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>


<BitMenuButton Text=""PrimaryBorder"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"" Color=""BitColor.PrimaryBorder"" Disabled>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""PrimaryBorder"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"" Color=""BitColor.PrimaryBorder"" Disabled>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""PrimaryBorder"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" Color=""BitColor.PrimaryBorder"" Disabled>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""PrimaryBorder"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"" Color=""BitColor.PrimaryBorder"" Disabled Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""PrimaryBorder"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"" Color=""BitColor.PrimaryBorder"" Disabled Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""PrimaryBorder"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" Color=""BitColor.PrimaryBorder"" Disabled Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>


<BitMenuButton Text=""SecondaryBorder"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"" Color=""BitColor.SecondaryBorder"" Disabled>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""SecondaryBorder"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"" Color=""BitColor.SecondaryBorder"" Disabled>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""SecondaryBorder"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" Color=""BitColor.SecondaryBorder"" Disabled>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""SecondaryBorder"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"" Color=""BitColor.SecondaryBorder"" Disabled Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""SecondaryBorder"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"" Color=""BitColor.SecondaryBorder"" Disabled Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""SecondaryBorder"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" Color=""BitColor.SecondaryBorder"" Disabled Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>


<BitMenuButton Text=""TertiaryBorder"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"" Color=""BitColor.TertiaryBorder"" Disabled>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""TertiaryBorder"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"" Color=""BitColor.TertiaryBorder"" Disabled>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""TertiaryBorder"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" Color=""BitColor.TertiaryBorder"" Disabled>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""TertiaryBorder"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"" Color=""BitColor.TertiaryBorder"" Disabled Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""TertiaryBorder"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"" Color=""BitColor.TertiaryBorder"" Disabled Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""TertiaryBorder"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" Color=""BitColor.TertiaryBorder"" Disabled Split>
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>";

    private readonly string example24RazorCode = @"
<link rel=""stylesheet"" href=""https://cdnjs.cloudflare.com/ajax/libs/font-awesome/7.0.1/css/all.min.css"" />

<BitMenuButton Text=""Actions"" 
               TItem=""BitMenuButtonOption""
               Icon=""@(""fa-solid fa-house"")"">
    <BitMenuButtonOption Text=""Add"" Icon=""@(""fa-solid fa-plus"")"" />
    <BitMenuButtonOption Text=""Edit"" Icon=""@(""fa-solid fa-pen"")"" />
    <BitMenuButtonOption Text=""Delete"" Icon=""@(""fa-solid fa-trash"")"" />
</BitMenuButton>

<BitMenuButton Split 
               Text=""Actions"" 
               TItem=""BitMenuButtonOption""
               Icon=""@(""fa-brands fa-github"")"">
    <BitMenuButtonOption Text=""Add"" Icon=""@(""fa-solid fa-plus"")"" />
    <BitMenuButtonOption Text=""Edit"" Icon=""@(""fa-solid fa-pen"")"" />
    <BitMenuButtonOption Text=""Delete"" Icon=""@(""fa-solid fa-trash"")"" />
</BitMenuButton>



<BitMenuButton Text=""Actions"" 
               Color=""BitColor.Secondary""
               TItem=""BitMenuButtonOption"" 
               Variant=""BitVariant.Outline""
               Icon=""@BitIconInfo.Css(""fa-solid fa-house"")"">
    <BitMenuButtonOption Text=""Add"" Icon=""@BitIconInfo.Css(""fa-solid fa-plus"")"" />
    <BitMenuButtonOption Text=""Edit"" Icon=""@BitIconInfo.Css(""fa-solid fa-pen"")"" />
    <BitMenuButtonOption Text=""Delete"" Icon=""@BitIconInfo.Css(""fa-solid fa-trash"")"" />
</BitMenuButton>

<BitMenuButton Split 
               Text=""Actions"" 
               Color=""BitColor.Secondary""
               TItem=""BitMenuButtonOption"" 
               Variant=""BitVariant.Outline""
               Icon=""@BitIconInfo.Css(""fa-brands fa-github"")"">
    <BitMenuButtonOption Text=""Add"" Icon=""@BitIconInfo.Css(""fa-solid fa-plus"")"" />
    <BitMenuButtonOption Text=""Edit"" Icon=""@BitIconInfo.Css(""fa-solid fa-pen"")"" />
    <BitMenuButtonOption Text=""Delete"" Icon=""@BitIconInfo.Css(""fa-solid fa-trash"")"" />
</BitMenuButton>



<BitMenuButton Text=""Actions"" 
               Variant=""BitVariant.Text""
               Color=""BitColor.Tertiary""
               TItem=""BitMenuButtonOption"" 
               Icon=""@BitIconInfo.Fa(""solid house"")"">
    <BitMenuButtonOption Text=""Add"" Icon=""@BitIconInfo.Fa(""solid plus"")"" />
    <BitMenuButtonOption Text=""Edit"" Icon=""@BitIconInfo.Fa(""solid pen"")"" />
    <BitMenuButtonOption Text=""Delete"" Icon=""@BitIconInfo.Fa(""solid trash"")"" />
</BitMenuButton>

<BitMenuButton Split
               Text=""Actions""
               Color=""BitColor.Tertiary""
               Variant=""BitVariant.Text""
               TItem=""BitMenuButtonOption""
               Icon=""@BitIconInfo.Fa(""brands github"")""
               ChevronDownIcon=""@BitIconInfo.Fa(""solid angles-down"")"">
    <BitMenuButtonOption Text=""Add"" Icon=""@BitIconInfo.Fa(""solid plus"")"" />
    <BitMenuButtonOption Text=""Edit"" Icon=""@BitIconInfo.Fa(""solid pen"")"" />
    <BitMenuButtonOption Text=""Delete"" Icon=""@BitIconInfo.Fa(""solid trash"")"" />
</BitMenuButton>";

    private readonly string example25RazorCode = @"
<BitMenuButton Text=""Small"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"" Size=""BitSize.Small"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""Small"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"" Size=""BitSize.Small"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""Small"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" Size=""BitSize.Small"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""Medium"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"" Size=""BitSize.Medium"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""Medium"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"" Size=""BitSize.Medium"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""Medium"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" Size=""BitSize.Medium"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""Large"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Fill"" Size=""BitSize.Large"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""Large"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"" Size=""BitSize.Large"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>
<BitMenuButton Text=""Large"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"" Size=""BitSize.Large"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>";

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


<BitMenuButton Text=""Styled Button"" TItem=""BitMenuButtonOption"" Style=""border-radius: 1rem; margin: 1rem; box-shadow: aqua 0 0 1rem; overflow: hidden;"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""Classed Button"" TItem=""BitMenuButtonOption"" Class=""custom-class"" Variant=""BitVariant.Outline"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>


<BitMenuButton Text=""Non-Sticky"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"">
    <BitMenuButtonOption Text=""Option A (Default)"" Key=""A"" IconName=""@BitIconName.Emoji"" Style=""color: brown"" />
    <BitMenuButtonOption Text=""Option B (Styled)"" Key=""B"" IconName=""@BitIconName.Emoji"" Style=""color: #b31b00; border-color: brown; background-color: peachpuff;"" />
    <BitMenuButtonOption Text=""Option C (Classed)"" Key=""C"" IconName=""@BitIconName.Emoji2"" Class=""custom-item"" />
</BitMenuButton>
<BitMenuButton Text=""Sticky"" Sticky TItem=""BitMenuButtonOption"" Variant=""BitVariant.Text"">
    <BitMenuButtonOption Text=""Option A (Default)"" Key=""A"" IconName=""@BitIconName.Emoji"" Style=""color: brown"" />
    <BitMenuButtonOption Text=""Option B (Styled)"" Key=""B"" IconName=""@BitIconName.Emoji"" Style=""color: #b31b00; border-color: brown; background-color: peachpuff;"" />
    <BitMenuButtonOption Text=""Option C (Classed)"" Key=""C"" IconName=""@BitIconName.Emoji2"" Class=""custom-item"" />
</BitMenuButton>


<BitMenuButton Text=""Classes"" TItem=""BitMenuButtonOption"" IconName=""@BitIconName.FormatPainter"" Variant=""BitVariant.Text""
               Classes=""@(new() { OperatorButton = ""custom-button"",
                                  Opened = ""custom-opened"",
                                  Callout = ""custom-callout"",
                                  ItemButton = ""custom-item-button"" })"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>

<BitMenuButton Text=""Styles"" TItem=""BitMenuButtonOption"" IconName=""@BitIconName.Brush""
               Styles=""@(new() { Root = ""--button-background: #ce1f00; background: var(--button-background); border-color: var(--button-background); border-radius: 0.25rem;"",
                                 Opened = ""--button-background: #b33000;"",
                                 OperatorButton = ""background: var(--button-background);"",
                                 ItemButton = ""background: lightcoral;"",
                                 Callout = ""border-radius: 0.25rem; box-shadow: lightgray 0 0 0.5rem;"" })"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IsDisabled />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" />
</BitMenuButton>


<BitMenuButton Text=""Branded"" IconName=""@BitIconName.Brush"" TItem=""BitMenuButtonOption""
               Style=""--bit-MenuButton-background: #6d28d9;
                      --bit-MenuButton-hover-background: #5b21b6;
                      --bit-MenuButton-active-background: #4c1d95;
                      --bit-MenuButton-radius: 2rem;
                      --bit-MenuButton-padding: 0.5rem 1.25rem;""
               Styles=""@(new() { Callout = ""--bit-MenuButton-callout-radius: 0.75rem;"" +
                                           ""--bit-MenuButton-item-min-height: 2.5rem;"" +
                                           ""--bit-MenuButton-item-hover-background: #ede9fe;"" +
                                           ""--bit-MenuButton-item-focus-color: #6d28d9;"" })"">
    <BitMenuButtonOption Text=""Option A"" Key=""A"" IconName=""@BitIconName.Emoji"" />
    <BitMenuButtonOption Text=""Option B"" Key=""B"" IconName=""@BitIconName.Emoji"" />
    <BitMenuButtonOption Text=""Option C"" Key=""C"" IconName=""@BitIconName.Emoji2"" />
</BitMenuButton>

<BitMenuButton Text=""Actions"" IconName=""@BitIconName.Settings"" TItem=""BitMenuButtonOption"" Variant=""BitVariant.Outline"">
    <BitMenuButtonOption Text=""Edit"" Key=""edit"" IconName=""@BitIconName.Edit"" />
    <BitMenuButtonOption Text=""Duplicate"" Key=""duplicate"" IconName=""@BitIconName.Copy"" />
    <BitMenuButtonOption IsSeparator />
    <BitMenuButtonOption Text=""Delete"" Key=""delete"" IconName=""@BitIconName.Delete"" Style=""--bit-MenuButton-item-color: var(--bit-clr-err);"" />
</BitMenuButton>";

    private readonly string example27RazorCode = @"
<BitMenuButton Text=""گزینه ها"" Dir=""BitDir.Rtl"" TItem=""BitMenuButtonOption"" IconName=""@BitIconName.Edit"">
    <BitMenuButtonOption Text=""گزینه الف"" Key=""A"" IconName=""@BitIconName.Emoji"" />
    <BitMenuButtonOption Text=""گزینه ب"" Key=""B"" IconName=""@BitIconName.Emoji"" />
    <BitMenuButtonOption Text=""گزینه ج"" Key=""C"" IconName=""@BitIconName.Emoji2"" />
</BitMenuButton>

<BitMenuButton Text=""گزینه ها"" Dir=""BitDir.Rtl"" TItem=""BitMenuButtonOption"" ChevronDownIconName=""@BitIconName.DoubleChevronDown"" Split>
    <BitMenuButtonOption Text=""گزینه الف"" Key=""A"" IconName=""@BitIconName.Emoji"" />
    <BitMenuButtonOption Text=""گزینه ب"" Key=""B"" IconName=""@BitIconName.Emoji"" />
    <BitMenuButtonOption Text=""گزینه ج"" Key=""C"" IconName=""@BitIconName.Emoji2"" />
</BitMenuButton>";
}
