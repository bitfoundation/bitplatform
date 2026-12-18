namespace Bit.BlazorUI.Demo.Client.Core.Pages.Components.Inputs.ChoiceGroup;

public partial class _BitChoiceGroupItemDemo
{
    private readonly string example1RazorCode = @"
<BitChoiceGroup Label=""Basic Items""
                Items=""basicItems""
                DefaultValue=""basicItems[1].Value"" />

<BitChoiceGroup Label=""NoCircle""
                NoCircle
                Items=""basicItems""
                DefaultValue=""basicItems[1].Value"" />";
    private readonly string example1CsharpCode = @"
private readonly List<BitChoiceGroupItem<string>> basicItems =
[
    new() { Text = ""Item A"", Value = ""A"" },
    new() { Text = ""Item B"", Value = ""B"" },
    new() { Text = ""Item C"", Value = ""C"" },
    new() { Text = ""Item D"", Value = ""D"" }
];";

    private readonly string example2RazorCode = @"
<BitChoiceGroup Label=""Disabled ChoiceGroup""
                Disabled
                Items=""basicItems""
                DefaultValue=""@(""A"")"" />

<BitChoiceGroup Label=""ChoiceGroup with a disabled item""
                Items=""disabledItems""
                DefaultValue=""@(""A"")"" />

<BitChoiceGroup Label=""ReadOnly""
                ReadOnly
                Items=""basicItems""
                @bind-Value=""readOnlyValue"" />";
    private readonly string example2CsharpCode = @"
private string readOnlyValue = ""A"";

private readonly List<BitChoiceGroupItem<string>> basicItems =
[
    new() { Text = ""Item A"", Value = ""A"" },
    new() { Text = ""Item B"", Value = ""B"" },
    new() { Text = ""Item C"", Value = ""C"" },
    new() { Text = ""Item D"", Value = ""D"" }
];

private readonly List<BitChoiceGroupItem<string>> disabledItems =
[
    new() { Text = ""Item A"", Value = ""A"" },
    new() { Text = ""Item B"", Value = ""B"" },
    new() { Text = ""Item C"", Value = ""C"", IsDisabled = true },
    new() { Text = ""Item D"", Value = ""D"" }
];";

    private readonly string example3RazorCode = @"
<BitChoiceGroup Label=""Image Items"" Items=""imageItems"" DefaultValue=""@(""Bar"")"" />
<BitChoiceGroup Label=""Icon Items"" Items=""iconItems"" DefaultValue=""@(""Day"")"" />

<BitChoiceGroup Label=""Image Items"" Items=""inlineImageItems"" DefaultValue=""@(""Bar"")"" Inline />
<BitChoiceGroup Label=""Icon Items"" Items=""iconItems"" DefaultValue=""@(""Day"")"" Inline />";
    private readonly string example3CsharpCode = @"
private readonly List<BitChoiceGroupItem<string>> imageItems =
[
    new()
    {
        Text = ""Bar"",
        Value = ""Bar"",
        ImageAlt = ""alt for Bar image"",
        ImageSize = new BitImageSize(32, 32),
        ImageSrc= ""https://static2.sharepointonline.com/files/fabric/office-ui-fabric-react-assets/choicegroup-bar-unselected.png"",
        SelectedImageSrc = ""https://static2.sharepointonline.com/files/fabric/office-ui-fabric-react-assets/choicegroup-bar-selected.png"",
    },
    new()
    {
        Text = ""Pie"",
        Value = ""Pie"",
        ImageAlt = ""alt for Pie image"",
        ImageSize = new BitImageSize(32, 32),
        ImageSrc= ""https://static2.sharepointonline.com/files/fabric/office-ui-fabric-react-assets/choicegroup-pie-unselected.png"",
        SelectedImageSrc = ""https://static2.sharepointonline.com/files/fabric/office-ui-fabric-react-assets/choicegroup-pie-selected.png"",
    }
];

private readonly List<BitChoiceGroupItem<string>> inlineImageItems =
[
    new()
    {
        Text = ""Bar"",
        Value = ""Bar"",
        ImageAlt = ""alt for Bar image"",
        ImageSize = new BitImageSize(20, 20),
        ImageSrc= ""https://static2.sharepointonline.com/files/fabric/office-ui-fabric-react-assets/choicegroup-bar-unselected.png"",
        SelectedImageSrc = ""https://static2.sharepointonline.com/files/fabric/office-ui-fabric-react-assets/choicegroup-bar-selected.png"",
    },
    new()
    {
        Text = ""Pie"",
        Value = ""Pie"",
        ImageAlt = ""alt for Pie image"",
        ImageSize = new BitImageSize(20, 20),
        ImageSrc= ""https://static2.sharepointonline.com/files/fabric/office-ui-fabric-react-assets/choicegroup-pie-unselected.png"",
        SelectedImageSrc = ""https://static2.sharepointonline.com/files/fabric/office-ui-fabric-react-assets/choicegroup-pie-selected.png"",
    }
];

private readonly List<BitChoiceGroupItem<string>> iconItems =
[
    new() { Text = ""Day"", Value = ""Day"", IconName = BitIconName.CalendarDay },
    new() { Text = ""Week"", Value = ""Week"", IconName = BitIconName.CalendarWeek },
    new() { Text = ""Month"", Value = ""Month"", IconName = BitIconName.Calendar, IsDisabled = true }
];";

    private readonly string example4RazorCode = @"
<BitChoiceGroup Label=""Basic"" Items=""basicItems"" DefaultValue=""@(""A"")"" Horizontal />
<BitChoiceGroup Label=""Disabled"" Items=""basicItems"" Disabled DefaultValue=""@(""A"")"" Horizontal />
<BitChoiceGroup Label=""Image"" Items=""imageItems"" DefaultValue=""@(""Bar"")"" Horizontal />
<BitChoiceGroup Label=""Icon"" Items=""iconItems"" DefaultValue=""@(""Day"")"" Horizontal />";
    private readonly string example4CsharpCode = @"
private readonly List<BitChoiceGroupItem<string>> basicItems =
[
    new() { Text = ""Item A"", Value = ""A"" },
    new() { Text = ""Item B"", Value = ""B"" },
    new() { Text = ""Item C"", Value = ""C"" },
    new() { Text = ""Item D"", Value = ""D"" }
];

private readonly List<BitChoiceGroupItem<string>> imageItems =
[
    new()
    {
        Text = ""Bar"",
        Value = ""Bar"",
        ImageAlt = ""alt for Bar image"",
        ImageSize = new BitImageSize(32, 32),
        ImageSrc= ""https://static2.sharepointonline.com/files/fabric/office-ui-fabric-react-assets/choicegroup-bar-unselected.png"",
        SelectedImageSrc = ""https://static2.sharepointonline.com/files/fabric/office-ui-fabric-react-assets/choicegroup-bar-selected.png"",
    },
    new()
    {
        Text = ""Pie"",
        Value = ""Pie"",
        ImageAlt = ""alt for Pie image"",
        ImageSize = new BitImageSize(32, 32),
        ImageSrc= ""https://static2.sharepointonline.com/files/fabric/office-ui-fabric-react-assets/choicegroup-pie-unselected.png"",
        SelectedImageSrc = ""https://static2.sharepointonline.com/files/fabric/office-ui-fabric-react-assets/choicegroup-pie-selected.png"",
    }
];

private readonly List<BitChoiceGroupItem<string>> iconItems =
[
    new() { Text = ""Day"", Value = ""Day"", IconName = BitIconName.CalendarDay },
    new() { Text = ""Week"", Value = ""Week"", IconName = BitIconName.CalendarWeek },
    new() { Text = ""Month"", Value = ""Month"", IconName = BitIconName.Calendar, IsDisabled = true }
];";

    private readonly string example5RazorCode = @"
<BitChoiceGroup Label=""End (default)"" Items=""basicItems"" DefaultValue=""@(""A"")"" LabelPlacement=""BitPlacement.End"" Horizontal />

<BitChoiceGroup Label=""Start"" Items=""basicItems"" DefaultValue=""@(""A"")"" LabelPlacement=""BitPlacement.Start"" Horizontal />

<BitChoiceGroup Label=""Top"" Items=""basicItems"" DefaultValue=""@(""A"")"" LabelPlacement=""BitPlacement.Top"" Horizontal />

<BitChoiceGroup Label=""Bottom"" Items=""basicItems"" DefaultValue=""@(""A"")"" LabelPlacement=""BitPlacement.Bottom"" Horizontal />";
    private readonly string example5CsharpCode = @"
private readonly List<BitChoiceGroupItem<string>> basicItems =
[
    new() { Text = ""Item A"", Value = ""A"" },
    new() { Text = ""Item B"", Value = ""B"" },
    new() { Text = ""Item C"", Value = ""C"" },
    new() { Text = ""Item D"", Value = ""D"" }
];

private readonly List<BitChoiceGroupItem<string>> imageItems =
[
    new()
    {
        Text = ""Bar"",
        Value = ""Bar"",
        ImageAlt = ""alt for Bar image"",
        ImageSize = new BitImageSize(32, 32),
        ImageSrc= ""https://static2.sharepointonline.com/files/fabric/office-ui-fabric-react-assets/choicegroup-bar-unselected.png"",
        SelectedImageSrc = ""https://static2.sharepointonline.com/files/fabric/office-ui-fabric-react-assets/choicegroup-bar-selected.png"",
    },
    new()
    {
        Text = ""Pie"",
        Value = ""Pie"",
        ImageAlt = ""alt for Pie image"",
        ImageSize = new BitImageSize(32, 32),
        ImageSrc= ""https://static2.sharepointonline.com/files/fabric/office-ui-fabric-react-assets/choicegroup-pie-unselected.png"",
        SelectedImageSrc = ""https://static2.sharepointonline.com/files/fabric/office-ui-fabric-react-assets/choicegroup-pie-selected.png"",
    }
];

private readonly List<BitChoiceGroupItem<string>> iconItems =
[
    new() { Text = ""Day"", Value = ""Day"", IconName = BitIconName.CalendarDay },
    new() { Text = ""Week"", Value = ""Week"", IconName = BitIconName.CalendarWeek },
    new() { Text = ""Month"", Value = ""Month"", IconName = BitIconName.Calendar, IsDisabled = true }
];";

    private readonly string example6RazorCode = @"
<style>
    .custom-label {
        color: #c00000;
        font-size: 18px;
        font-weight: bold;
    }
</style>

<BitChoiceGroup Items=""basicItems"" DefaultValue=""@(""A"")"">
    <LabelTemplate>
        <div class=""custom-label"">
            Custom label <BitIcon IconName=""@BitIconName.Filter"" />
        </div>
    </LabelTemplate>
</BitChoiceGroup>";
    private readonly string example6CsharpCode = @"
private readonly List<BitChoiceGroupItem<string>> basicItems =
[
    new() { Text = ""Item A"", Value = ""A"" },
    new() { Text = ""Item B"", Value = ""B"" },
    new() { Text = ""Item C"", Value = ""C"" },
    new() { Text = ""Item D"", Value = ""D"" }
];";

    private readonly string example7RazorCode = @"
<style>
    .custom-container {
        display: flex;
        align-items: center;
        gap: 10px;
        cursor: pointer;
    }

    .custom-circle {
        width: 20px;
        height: 20px;
        border: 1px solid;
        border-radius: 10px;
    }

    .custom-container:hover .custom-circle {
        border-top: 5px solid #C66;
        border-bottom: 5px solid #6C6;
        border-left: 5px solid #66C;
        border-right: 5px solid #CC6;
    }

    .custom-container.selected {
        color: #B33;
    }

    .custom-container.selected .custom-circle {
        border-top: 10px solid #C66;
        border-bottom: 10px solid #6C6;
        border-left: 10px solid #66C;
        border-right: 10px solid #CC6;
    }
</style>

<BitChoiceGroup Label=""ItemPrefixTemplate & ItemSuffixTemplate"" Items=""basicItems"" DefaultValue=""@string.Empty"">
    <ItemPrefixTemplate Context=""item"">
        @(item.Index + 1).&nbsp;
    </ItemPrefixTemplate>
    <ItemSuffixTemplate Context=""item"">
        &nbsp;<b>(@item.Value)</b>
    </ItemSuffixTemplate>
</BitChoiceGroup>

<BitChoiceGroup Label=""ItemLabelTemplate"" Items=""itemLabelTemplates"" @bind-Value=""itemLabelTemplateValue"">
    <ItemLabelTemplate Context=""item"">
        <div class=""custom-container @(itemLabelTemplateValue == item.Value ? ""selected"" : string.Empty)"">
            <BitIcon IconName=""@item.IconName"" />
            <span>@item.Text</span>
        </div>
    </ItemLabelTemplate>
</BitChoiceGroup>


<BitChoiceGroup Label=""ItemTemplate"" Items=""itemTemplateItems"" @bind-Value=""itemTemplateValue"">
    <ItemTemplate Context=""item"">
        <div class=""custom-container @(itemTemplateValue == item.Value ? ""selected"" : string.Empty)"">
            <div class=""custom-circle""></div>
            <span>@item.Text</span>
        </div>
    </ItemTemplate>
</BitChoiceGroup>

<BitChoiceGroup Label=""Item's Template"" Items=""itemTemplateItems2"" @bind-Value=""itemTemplateValue2"" />";
    private readonly string example7CsharpCode = @"
private string itemTemplateValue = ""Day"";
private string itemTemplateValue2 = ""Day"";
private string itemLabelTemplateValue = ""Day"";

private readonly List<BitChoiceGroupItem<string>> basicItems =
[
    new() { Text = ""Item A"", Value = ""A"" },
    new() { Text = ""Item B"", Value = ""B"" },
    new() { Text = ""Item C"", Value = ""C"" },
    new() { Text = ""Item D"", Value = ""D"" }
];

private readonly List<BitChoiceGroupItem<string>> itemLabelTemplates =
[
    new() { Text = ""Day"", Value = ""Day"", IconName = BitIconName.CalendarDay },
    new() { Text = ""Week"", Value = ""Week"", IconName = BitIconName.CalendarWeek },
    new() { Text = ""Month"", Value = ""Month"", IconName = BitIconName.Calendar }
];

private readonly List<BitChoiceGroupItem<string>> itemTemplateItems =
[
    new() { Text = ""Day"", Value = ""Day"" },
    new() { Text = ""Week"", Value = ""Week"" },
    new() { Text = ""Month"", Value = ""Month"" }
];

private List<BitChoiceGroupItem<string>> itemTemplateItems2 = default!;
protected override void OnInitialized()
{
    itemTemplateItems2 = new()
    {
        new()
        {
            Text = ""Day"",
            Value = ""Day"",
            Template = (item => @<div class=""custom-container @(itemTemplateValue2 == item.Value ? ""selected"" : """")"">
                                     <div class=""custom-circle"" />
                                     <span style=""color:#c00000"">@item.Text</span>
                                 </div>)
        },
        new()
        {
            Text = ""Week"",
            Value = ""Week"",
            Template = (item => @<div class=""custom-container @(itemTemplateValue2 == item.Value ? ""selected"" : """")"">
                                     <div class=""custom-circle"" />
                                     <span style=""color:green"">@item.Text</span>
                                 </div>)
        },
        new()
        {
            Text = ""Month"",
            Value = ""Month"",
            Template = (item => @<div class=""custom-container @(itemTemplateValue2 == item.Value ? ""selected"" : """")"">
                                     <div class=""custom-circle"" />
                                     <span style=""color:blue"">@item.Text</span>
                                 </div>)
        }
    };
}";

    private readonly string example8RazorCode = @"
<BitChoiceGroup Label=""Uncontrolled (DefaultValue)"" Items=""basicItems"" DefaultValue=""@(""A"")""
                OnChange=""(string? value) => uncontrolledValue = value"" />
<div>Selected: <b>@uncontrolledValue</b></div>

<BitChoiceGroup Label=""One-way"" Items=""basicItems"" Value=""@oneWayValue"" />
<BitTextField AriaLabel=""One-way value"" @bind-Value=""oneWayValue"" />

<BitChoiceGroup Label=""Two-way"" Items=""basicItems"" @bind-Value=""twoWayValue"" />
<BitTextField AriaLabel=""Two-way value"" @bind-Value=""twoWayValue"" />";
    private readonly string example8CsharpCode = @"
private string oneWayValue = ""A"";
private string twoWayValue = ""A"";
private string? uncontrolledValue = ""A"";

private readonly List<BitChoiceGroupItem<string>> basicItems =
[
    new() { Text = ""Item A"", Value = ""A"" },
    new() { Text = ""Item B"", Value = ""B"" },
    new() { Text = ""Item C"", Value = ""C"" },
    new() { Text = ""Item D"", Value = ""D"" }
];";

    private readonly string example9RazorCode = @"
<EditForm Model=""@validationModel"" OnValidSubmit=""@HandleValidSubmit"" OnInvalidSubmit=""@HandleInvalidSubmit"" novalidate>
    <DataAnnotationsValidator />
    
    <BitChoiceGroup Label=""Pick one"" Required Items=""basicItems"" @bind-Value=""validationModel.Value""
                    ShowValidationMessage />
    
    <BitButton ButtonType=""BitButtonType.Submit"">Submit</BitButton>
</EditForm>


<BitChoiceGroup Label=""Shipping""
                Items=""shippingItems""
                @bind-Value=""shippingValue""
                ErrorMessage=""@(shippingValue == ""Express"" ? ""Express shipping is not available to your address."" : null)"" />

<BitChoiceGroup Label=""Marked invalid, explained elsewhere"" Items=""basicItems"" DefaultValue=""basicItems[0].Value"" Invalid />

<BitChoiceGroup Label=""Plan""
                Items=""basicItems""
                DefaultValue=""basicItems[2].Value""
                ErrorMessageAriaLabel=""This plan is not available in your region."">
    <ErrorMessageTemplate>
        This plan is not available in your
        <BitLink Underlined Href=""https://bitplatform.dev"" Target=""_blank"">region</BitLink>.
    </ErrorMessageTemplate>
</BitChoiceGroup>";
    private readonly string example9CsharpCode = @"
public class ChoiceGroupValidationModel
{
    [Required(ErrorMessage = ""Pick one"")]
    public string Value { get; set; }
}

public ChoiceGroupValidationModel validationModel = new();

private void HandleValidSubmit() { }
private void HandleInvalidSubmit() { }

private readonly List<BitChoiceGroupItem<string>> basicItems =
[
    new() { Text = ""Item A"", Value = ""A"" },
    new() { Text = ""Item B"", Value = ""B"" },
    new() { Text = ""Item C"", Value = ""C"" },
    new() { Text = ""Item D"", Value = ""D"" }
];


private string? shippingValue = ""Express"";

private readonly List<BitChoiceGroupItem<string>> shippingItems =
[
    new() { Text = ""Standard"", Value = ""Standard"" },
    new() { Text = ""Express"", Value = ""Express"" },
    new() { Text = ""Pickup"", Value = ""Pickup"" }
];";

    private readonly string example10RazorCode = @"
<BitChoiceGroup Label=""Backup frequency"" Items=""descriptionItems"" DefaultValue=""@(""Daily"")"" />";
    private readonly string example10CsharpCode = @"
private readonly List<BitChoiceGroupItem<string>> descriptionItems =
[
    new() { Text = ""Daily"", Value = ""Daily"", Description = ""Backs up every night at 2 AM."" },
    new() { Text = ""Weekly"", Value = ""Weekly"", Description = ""Backs up every Sunday at 2 AM."" },
    new() { Text = ""Monthly"", Value = ""Monthly"", Description = ""Backs up on the first day of each month."" }
];";

    private readonly string example11RazorCode = @"
<BitChoiceGroup Label=""1rem gap"" Gap=""1rem"" Items=""basicItems"" DefaultValue=""@(""A"")"" />

<BitChoiceGroup Label=""3rem gap (Horizontal)"" Gap=""3rem"" Items=""basicItems"" DefaultValue=""@(""A"")"" Horizontal />";
    private readonly string example11CsharpCode = @"
private readonly List<BitChoiceGroupItem<string>> basicItems =
[
    new() { Text = ""Item A"", Value = ""A"" },
    new() { Text = ""Item B"", Value = ""B"" },
    new() { Text = ""Item C"", Value = ""C"" },
    new() { Text = ""Item D"", Value = ""D"" }
];";

    private readonly string example12RazorCode = @"
<BitChoiceGroup Label=""Shipping method (Prefix)"" Items=""prefixItems"" DefaultValue=""@(""Standard"")"" />

<BitChoiceGroup Label=""Shipping method (Suffix)""
                Items=""suffixItems""
                DefaultValue=""@(""Standard"")""
                FullWidth
                Styles=""@(new() { ItemSuffix = ""margin-inline-start: auto;"" })"" />";
    private readonly string example12CsharpCode = @"
private readonly List<BitChoiceGroupItem<string>> prefixItems =
[
    new() { Text = ""Standard"", Value = ""Standard"", Prefix = ""$0 - "" },
    new() { Text = ""Express"", Value = ""Express"", Prefix = ""$10 - "" },
    new() { Text = ""Overnight"", Value = ""Overnight"", Prefix = ""$25 - "" }
];

private readonly List<BitChoiceGroupItem<string>> suffixItems =
[
    new() { Text = ""Standard"", Value = ""Standard"", Suffix = ""Free"" },
    new() { Text = ""Express"", Value = ""Express"", Suffix = ""$10"" },
    new() { Text = ""Overnight"", Value = ""Overnight"", Suffix = ""$25"" }
];";

    private readonly string example13RazorCode = @"
<BitChoiceGroup Label=""Events"" Items=""basicItems"" DefaultValue=""@(""A"")""
                OnChange=""(string? value) => changedValue = value""
                OnClick=""(BitChoiceGroupItem<string> item) => clickedItem = item.Text""
                OnFocus=""(BitChoiceGroupItem<string> item) => focusedItem = item.Text""
                OnBlur=""(BitChoiceGroupItem<string> item) => blurredItem = item.Text"" />
<div>Changed value: <b>@changedValue</b></div>
<div>Clicked item: <b>@clickedItem</b></div>
<div>Focused item: <b>@focusedItem</b></div>
<div>Blurred item: <b>@blurredItem</b></div>";
    private readonly string example13CsharpCode = @"
private string? changedValue;
private string? clickedItem;
private string? focusedItem;
private string? blurredItem;

private readonly List<BitChoiceGroupItem<string>> basicItems =
[
    new() { Text = ""Item A"", Value = ""A"" },
    new() { Text = ""Item B"", Value = ""B"" },
    new() { Text = ""Item C"", Value = ""C"" },
    new() { Text = ""Item D"", Value = ""D"" }
];";

    private readonly string example14RazorCode = @"
<BitButton OnClick=""AddDynamicItem"">Add item</BitButton>
<BitButton OnClick=""RemoveDynamicItem"">Remove item</BitButton>
<BitButton OnClick=""ReverseDynamicItems"">Reverse items</BitButton>

<BitChoiceGroup Label=""Dynamic items"" Items=""dynamicItems"" @bind-Value=""dynamicValue"">
    <ItemPrefixTemplate Context=""item"">
        @(item.Index + 1).&nbsp;
    </ItemPrefixTemplate>
</BitChoiceGroup>";
    private readonly string example14CsharpCode = @"
private int dynamicCounter = 3;
private string? dynamicValue = ""1"";
private List<BitChoiceGroupItem<string>> dynamicItems =
[
    new() { Text = ""Item 1"", Value = ""1"" },
    new() { Text = ""Item 2"", Value = ""2"" },
    new() { Text = ""Item 3"", Value = ""3"" }
];

private void AddDynamicItem()
{
    dynamicCounter++;
    dynamicItems = [.. dynamicItems, new BitChoiceGroupItem<string> { Text = $""Item {dynamicCounter}"", Value = $""{dynamicCounter}"" }];
}

private void RemoveDynamicItem()
{
    if (dynamicItems.Count <= 1) return;

    dynamicItems = [.. dynamicItems.Take(dynamicItems.Count - 1)];
}

private void ReverseDynamicItems()
{
    dynamicItems = [.. Enumerable.Reverse(dynamicItems)];
}";

    private readonly string example15RazorCode = @"
<style>
    .custom-description {
        gap: 0.25rem;
        display: flex;
        align-items: center;
    }
</style>

<BitChoiceGroup Label=""Deployment target""
                Description=""Only the selected environment receives the new build.""
                Items=""deploymentItems""
                DefaultValue=""@(""Staging"")"" />

<BitChoiceGroup Label=""Deployment target"" Items=""deploymentItems"" DefaultValue=""@(""Staging"")"">
    <DescriptionTemplate>
        <div class=""custom-description"">
            <BitIcon IconName=""@BitIconName.Info"" />
            <span>Only the selected environment receives the new build.</span>
        </div>
    </DescriptionTemplate>
</BitChoiceGroup>";
    private readonly string example15CsharpCode = @"
private readonly List<BitChoiceGroupItem<string>> deploymentItems =
[
    new() { Text = ""Development"", Value = ""Development"" },
    new() { Text = ""Staging"", Value = ""Staging"" },
    new() { Text = ""Production"", Value = ""Production"" }
];";

    private readonly string example16RazorCode = @"
<BitChoiceGroup Label=""Default (hugs the widest item)"" Items=""basicItems"" DefaultValue=""@(""A"")"" Horizontal />

<BitChoiceGroup Label=""FullWidth (horizontal, equal columns)"" Items=""basicItems"" DefaultValue=""@(""A"")"" Horizontal FullWidth />

<BitChoiceGroup Label=""FullWidth + LabelPlacement.Start (items at the far edge)"" Items=""basicItems"" DefaultValue=""@(""A"")"" LabelPlacement=""BitPlacement.Start"" FullWidth />

<BitChoiceGroup Label=""FullWidth + LabelPlacement.Start + StretchItemLabel (settings list)"" Items=""basicItems"" DefaultValue=""@(""A"")"" LabelPlacement=""BitPlacement.Start"" FullWidth StretchItemLabel />";
    private readonly string example16CsharpCode = @"
private readonly List<BitChoiceGroupItem<string>> basicItems =
[
    new() { Text = ""Item A"", Value = ""A"" },
    new() { Text = ""Item B"", Value = ""B"" },
    new() { Text = ""Item C"", Value = ""C"" },
    new() { Text = ""Item D"", Value = ""D"" }
];";

    private readonly string example17RazorCode = @"
<BitChoiceGroup Label=""Delivery window (hover an item)"" Items=""titleItems"" DefaultValue=""@(""24h"")"" />";
    private readonly string example17CsharpCode = @"
private readonly List<BitChoiceGroupItem<string>> titleItems =
[
    new() { Text = ""1 h"", Value = ""1h"", Title = ""Delivered within one hour of dispatch"" },
    new() { Text = ""24 h"", Value = ""24h"", Title = ""Delivered within one business day"" },
    new() { Text = ""72 h"", Value = ""72h"", Title = ""Delivered within three business days"" }
];";

    private readonly string example18RazorCode = @"
<BitButton OnClick=""() => showAutoFocus = !showAutoFocus"">@(showAutoFocus ? ""Unmount"" : ""Mount"") the auto focused ChoiceGroup</BitButton>

@if (showAutoFocus)
{
    <BitChoiceGroup AutoFocus Label=""Auto focused"" Items=""basicItems"" DefaultValue=""@(""B"")"" />
}";
    private readonly string example18CsharpCode = @"
private bool showAutoFocus;

private readonly List<BitChoiceGroupItem<string>> basicItems =
[
    new() { Text = ""Item A"", Value = ""A"" },
    new() { Text = ""Item B"", Value = ""B"" },
    new() { Text = ""Item C"", Value = ""C"" },
    new() { Text = ""Item D"", Value = ""D"" }
];";

    private readonly string example19RazorCode = @"
<BitChoiceGroup Label=""Outline""
                Variant=""BitVariant.Outline""
                Items=""descriptionItems""
                DefaultValue=""@(""Daily"")""
                FullWidth />

<BitChoiceGroup Label=""Fill, with the circle at the far edge""
                Variant=""BitVariant.Fill""
                Items=""descriptionItems""
                DefaultValue=""@(""Daily"")""
                LabelPlacement=""BitPlacement.Start""
                FullWidth />

<BitChoiceGroup Label=""Outline, horizontal icon cards""
                Variant=""BitVariant.Outline""
                Items=""iconItems""
                DefaultValue=""@(""Day"")""
                Horizontal
                FullWidth />";
    private readonly string example19CsharpCode = @"
private readonly List<BitChoiceGroupItem<string>> descriptionItems =
[
    new() { Text = ""Daily"", Value = ""Daily"", Description = ""Backs up every night at 2 AM."" },
    new() { Text = ""Weekly"", Value = ""Weekly"", Description = ""Backs up every Sunday at 2 AM."" },
    new() { Text = ""Monthly"", Value = ""Monthly"", Description = ""Backs up on the first day of each month."" }
];

private readonly List<BitChoiceGroupItem<string>> iconItems =
[
    new() { Text = ""Day"", Value = ""Day"", IconName = BitIconName.CalendarDay },
    new() { Text = ""Week"", Value = ""Week"", IconName = BitIconName.CalendarWeek },
    new() { Text = ""Month"", Value = ""Month"", IconName = BitIconName.Calendar, IsDisabled = true }
];";

    private readonly string example20RazorCode = @"
<BitChoiceGroup AriaLabel=""Sort order"" Items=""sortItems"" DefaultValue=""@(""Asc"")"" Horizontal />

<div id=""density-question"">How dense should the rows be?</div>
<BitChoiceGroup AriaLabelledBy=""density-question"" Items=""densityItems"" DefaultValue=""@(""Cozy"")"" Horizontal />

<BitChoiceGroup Label=""Rating (each item is named in full)"" Items=""ratingItems"" DefaultValue=""@(""3"")"" Horizontal />

<BitButton OnClick=""() => focusRef?.FocusAsync()"">Focus the ChoiceGroup below</BitButton>
<BitChoiceGroup @ref=""focusRef"" Label=""Focus target"" Items=""basicItems"" DefaultValue=""@(""C"")"" />";
    private readonly string example20CsharpCode = @"
private BitChoiceGroup<BitChoiceGroupItem<string>, string>? focusRef;

private readonly List<BitChoiceGroupItem<string>> sortItems =
[
    new() { Text = ""Ascending"", Value = ""Asc"" },
    new() { Text = ""Descending"", Value = ""Desc"" }
];

private readonly List<BitChoiceGroupItem<string>> densityItems =
[
    new() { Text = ""Compact"", Value = ""Compact"" },
    new() { Text = ""Cozy"", Value = ""Cozy"" },
    new() { Text = ""Comfortable"", Value = ""Comfortable"" }
];

private readonly List<BitChoiceGroupItem<string>> ratingItems =
[
    new() { Text = ""1"", Value = ""1"", AriaLabel = ""1 star"" },
    new() { Text = ""2"", Value = ""2"", AriaLabel = ""2 stars"" },
    new() { Text = ""3"", Value = ""3"", AriaLabel = ""3 stars"" },
    new() { Text = ""4"", Value = ""4"", AriaLabel = ""4 stars"" },
    new() { Text = ""5"", Value = ""5"", AriaLabel = ""5 stars"" }
];

private readonly List<BitChoiceGroupItem<string>> basicItems =
[
    new() { Text = ""Item A"", Value = ""A"" },
    new() { Text = ""Item B"", Value = ""B"" },
    new() { Text = ""Item C"", Value = ""C"" },
    new() { Text = ""Item D"", Value = ""D"" }
];";

    private readonly string example21RazorCode = @"
<BitParams Parameters=""@choiceGroupParams"">
    <BitChoiceGroup Label=""Takes the variant, the gap and the full width from the cascade""
                    Items=""basicItems""
                    DefaultValue=""@(""A"")"" />

    <BitChoiceGroup Label=""So does this one, without repeating any of it""
                    Items=""basicItems""
                    DefaultValue=""@(""B"")"" />

    <BitChoiceGroup Label=""Its own Variant, the cascaded rest""
                    Variant=""BitVariant.Fill""
                    Items=""basicItems""
                    DefaultValue=""@(""C"")"" />
</BitParams>";

    private readonly string example21CsharpCode = @"
private readonly BitChoiceGroupParams[] choiceGroupParams =
[
    new()
    {
        Gap = ""0.5rem"",
        FullWidth = true,
        Variant = BitVariant.Outline,
    }
];";

    private readonly string example22RazorCode = @"
<BitChoiceGroup Label=""Two columns"" Items=""basicItems"" DefaultValue=""@(""A"")"" Columns=""2"" />

<BitChoiceGroup Label=""Three columns of Outline cards, full width""
                Variant=""BitVariant.Outline""
                Items=""descriptionItems""
                DefaultValue=""@(""Daily"")""
                Columns=""3""
                FullWidth />

<BitChoiceGroup Label=""As many columns of at least 14rem as fit""
                Variant=""BitVariant.Outline""
                Items=""descriptionItems""
                DefaultValue=""@(""Daily"")""
                MinItemWidth=""14rem"" />";
    private readonly string example22CsharpCode = @"
private readonly List<BitChoiceGroupItem<string>> basicItems =
[
    new() { Text = ""Item A"", Value = ""A"" },
    new() { Text = ""Item B"", Value = ""B"" },
    new() { Text = ""Item C"", Value = ""C"" },
    new() { Text = ""Item D"", Value = ""D"" }
];

private readonly List<BitChoiceGroupItem<string>> descriptionItems =
[
    new() { Text = ""Daily"", Value = ""Daily"", Description = ""Backs up every night at 2 AM."" },
    new() { Text = ""Weekly"", Value = ""Weekly"", Description = ""Backs up every Sunday at 2 AM."" },
    new() { Text = ""Monthly"", Value = ""Monthly"", Description = ""Backs up on the first day of each month."" }
];";

    private readonly string example23RazorCode = @"
<BitChoiceGroup Color=""BitColor.Primary""
                Label=""Primary"" 
                Horizontal
                Items=""basicItems""
                DefaultValue=""basicItems[1].Value"" />

<BitChoiceGroup Color=""BitColor.Secondary"" 
                Label=""Secondary"" 
                Horizontal
                Items=""basicItems""
                DefaultValue=""basicItems[1].Value"" />

<BitChoiceGroup Color=""BitColor.Tertiary"" 
                Label=""Tertiary"" 
                Horizontal
                Items=""basicItems""
                DefaultValue=""basicItems[1].Value"" />

<BitChoiceGroup Color=""BitColor.Info"" 
                Label=""Info"" 
                Horizontal
                Items=""basicItems""
                DefaultValue=""basicItems[1].Value"" />

<BitChoiceGroup Color=""BitColor.Success"" 
                Label=""Success"" 
                Horizontal
                Items=""basicItems""
                DefaultValue=""basicItems[1].Value"" />

<BitChoiceGroup Color=""BitColor.Warning"" 
                Label=""Warning"" 
                Horizontal
                Items=""basicItems""
                DefaultValue=""basicItems[1].Value"" />

<BitChoiceGroup Color=""BitColor.SevereWarning"" 
                Label=""SevereWarning"" 
                Horizontal
                Items=""basicItems""
                DefaultValue=""basicItems[1].Value"" />

<BitChoiceGroup Color=""BitColor.Error"" 
                Label=""Error"" 
                Horizontal
                Items=""basicItems""
                DefaultValue=""basicItems[1].Value"" />

<div style=""background:var(--bit-clr-fg-sec);color:var(--bit-clr-bg-sec);padding:1rem"">
    <BitChoiceGroup Color=""BitColor.PrimaryBackground""
                    Label=""PrimaryBackground""
                    Horizontal
                    Items=""basicItems""
                    DefaultValue=""basicItems[1].Value"" />

    <BitChoiceGroup Color=""BitColor.SecondaryBackground""
                    Label=""SecondaryBackground""
                    Horizontal
                    Items=""basicItems""
                    DefaultValue=""basicItems[1].Value"" />

    <BitChoiceGroup Color=""BitColor.TertiaryBackground""
                    Label=""TertiaryBackground""
                    Horizontal
                    Items=""basicItems""
                    DefaultValue=""basicItems[1].Value"" />
</div>

<BitChoiceGroup Color=""BitColor.PrimaryForeground"" 
                Label=""PrimaryForeground"" 
                Horizontal
                Items=""basicItems""
                DefaultValue=""basicItems[1].Value"" />

<BitChoiceGroup Color=""BitColor.SecondaryForeground"" 
                Label=""SecondaryForeground"" 
                Horizontal
                Items=""basicItems""
                DefaultValue=""basicItems[1].Value"" />

<BitChoiceGroup Color=""BitColor.TertiaryForeground"" 
                Label=""TertiaryForeground"" 
                Horizontal
                Items=""basicItems""
                DefaultValue=""basicItems[1].Value"" />

<BitChoiceGroup Color=""BitColor.PrimaryBorder"" 
                Label=""PrimaryBorder"" 
                Horizontal
                Items=""basicItems""
                DefaultValue=""basicItems[1].Value"" />

<BitChoiceGroup Color=""BitColor.SecondaryBorder"" 
                Label=""SecondaryBorder"" 
                Horizontal
                Items=""basicItems""
                DefaultValue=""basicItems[1].Value"" />

<BitChoiceGroup Color=""BitColor.TertiaryBorder"" 
                Label=""TertiaryBorder"" 
                Horizontal
                Items=""basicItems""
                DefaultValue=""basicItems[1].Value"" />

<BitChoiceGroup Disabled
                Color=""BitColor.Primary""
                Label=""Primary""
                Horizontal
                Items=""basicItems""
                DefaultValue=""basicItems[0].Value"" />

<BitChoiceGroup Disabled
                Color=""BitColor.Secondary""
                Label=""Secondary""
                Horizontal
                Items=""basicItems""
                DefaultValue=""basicItems[0].Value"" />

<BitChoiceGroup Disabled
                Color=""BitColor.Tertiary""
                Label=""Tertiary""
                Horizontal
                Items=""basicItems""
                DefaultValue=""basicItems[0].Value"" />

<BitChoiceGroup Disabled
                Color=""BitColor.Info""
                Label=""Info""
                Horizontal
                Items=""basicItems""
                DefaultValue=""basicItems[0].Value"" />

<BitChoiceGroup Disabled
                Color=""BitColor.Success""
                Label=""Success""
                Horizontal
                Items=""basicItems""
                DefaultValue=""basicItems[0].Value"" />

<BitChoiceGroup Disabled
                Color=""BitColor.Warning""
                Label=""Warning""
                Horizontal
                Items=""basicItems""
                DefaultValue=""basicItems[0].Value"" />

<BitChoiceGroup Disabled
                Color=""BitColor.SevereWarning""
                Label=""SevereWarning""
                Horizontal
                Items=""basicItems""
                DefaultValue=""basicItems[0].Value"" />

<BitChoiceGroup Disabled
                Color=""BitColor.Error""
                Label=""Error""
                Horizontal
                Items=""basicItems""
                DefaultValue=""basicItems[0].Value"" />

<div style=""background:var(--bit-clr-fg-sec);color:var(--bit-clr-bg-sec);padding:1rem"">
    <BitChoiceGroup Disabled
                    Color=""BitColor.PrimaryBackground""
                    Label=""PrimaryBackground""
                    Horizontal
                    Items=""basicItems""
                    DefaultValue=""basicItems[0].Value"" />

    <BitChoiceGroup Disabled
                    Color=""BitColor.SecondaryBackground""
                    Label=""SecondaryBackground""
                    Horizontal
                    Items=""basicItems""
                    DefaultValue=""basicItems[0].Value"" />

    <BitChoiceGroup Disabled
                    Color=""BitColor.TertiaryBackground""
                    Label=""TertiaryBackground""
                    Horizontal
                    Items=""basicItems""
                    DefaultValue=""basicItems[0].Value"" />
</div>

<BitChoiceGroup Disabled
                Color=""BitColor.PrimaryForeground""
                Label=""PrimaryForeground""
                Horizontal
                Items=""basicItems""
                DefaultValue=""basicItems[0].Value"" />

<BitChoiceGroup Disabled
                Color=""BitColor.SecondaryForeground""
                Label=""SecondaryForeground""
                Horizontal
                Items=""basicItems""
                DefaultValue=""basicItems[0].Value"" />

<BitChoiceGroup Disabled
                Color=""BitColor.TertiaryForeground""
                Label=""TertiaryForeground""
                Horizontal
                Items=""basicItems""
                DefaultValue=""basicItems[0].Value"" />

<BitChoiceGroup Disabled
                Color=""BitColor.PrimaryBorder""
                Label=""PrimaryBorder""
                Horizontal
                Items=""basicItems""
                DefaultValue=""basicItems[0].Value"" />

<BitChoiceGroup Disabled
                Color=""BitColor.SecondaryBorder""
                Label=""SecondaryBorder""
                Horizontal
                Items=""basicItems""
                DefaultValue=""basicItems[0].Value"" />

<BitChoiceGroup Disabled
                Color=""BitColor.TertiaryBorder""
                Label=""TertiaryBorder""
                Horizontal
                Items=""basicItems""
                DefaultValue=""basicItems[0].Value"" />";
    private readonly string example23CsharpCode = @"
private readonly List<BitChoiceGroupItem<string>> basicItems =
[
    new() { Text = ""Item A"", Value = ""A"" },
    new() { Text = ""Item B"", Value = ""B"" },
    new() { Text = ""Item C"", Value = ""C"" },
    new() { Text = ""Item D"", Value = ""D"" }
];";

    private readonly string example24RazorCode = @"
<link rel=""stylesheet"" href=""https://cdnjs.cloudflare.com/ajax/libs/font-awesome/7.0.1/css/all.min.css"" />
<link rel=""stylesheet"" href=""https://cdn.jsdelivr.net/npm/bootstrap-icons@1.11.3/font/bootstrap-icons.min.css"" />

<BitChoiceGroup Label=""External Icons"" Items=""externalIconItems"" DefaultValue=""@(""Day"")"" />

<BitChoiceGroup Label=""External Icons (Inline)"" Items=""externalIconItems"" DefaultValue=""@(""Day"")"" Inline />

<BitChoiceGroup Label=""External Icons (Horizontal)"" Items=""externalIconItems"" DefaultValue=""@(""Day"")"" Horizontal />";
    private readonly string example24CsharpCode = @"
private readonly List<BitChoiceGroupItem<string>> externalIconItems =
[
    new() { Text = ""Day"", Value = ""Day"", Icon = BitIconInfo.Fa(""solid sun"") },
    new() { Text = ""Week"", Value = ""Week"", Icon = BitIconInfo.Css(""fa-solid fa-calendar-week"") },
    new() { Text = ""Month"", Value = ""Month"", Icon = BitIconInfo.Bi(""calendar-month"") }
];";

    private readonly string example25RazorCode = @"
<BitChoiceGroup Size=""BitSize.Small""
                Label=""Small""
                Items=""basicItems""
                DefaultValue=""basicItems[1].Value"" Horizontal />

<BitChoiceGroup Size=""BitSize.Medium""
                Label=""Medium""
                Items=""basicItems""
                DefaultValue=""basicItems[1].Value"" Horizontal />

<BitChoiceGroup Size=""BitSize.Large""
                Label=""Large""
                Items=""basicItems""
                DefaultValue=""basicItems[1].Value"" Horizontal />

<BitChoiceGroup Size=""BitSize.Small""
                Label=""Small""
                Items=""iconItems"" 
                DefaultValue=""@(""Day"")""
                Horizontal Inline />

<BitChoiceGroup Size=""BitSize.Medium""
                Label=""Medium""
                Items=""iconItems"" 
                DefaultValue=""@(""Day"")""
                Horizontal Inline />

<BitChoiceGroup Size=""BitSize.Large""
                Label=""Large""
                Items=""iconItems"" 
                DefaultValue=""@(""Day"")""
                Horizontal Inline />

<BitChoiceGroup Size=""BitSize.Small""
                Label=""Small""
                Items=""iconItems"" 
                DefaultValue=""@(""Day"")""
                Horizontal />

<BitChoiceGroup Size=""BitSize.Medium""
                Label=""Medium""
                Items=""iconItems"" 
                DefaultValue=""@(""Day"")""
                Horizontal />

<BitChoiceGroup Size=""BitSize.Large""
                Label=""Large""
                Items=""iconItems"" 
                DefaultValue=""@(""Day"")""
                Horizontal />";
    private readonly string example25CsharpCode = @"
private readonly List<BitChoiceGroupItem<string>> basicItems =
[
    new() { Text = ""Item A"", Value = ""A"" },
    new() { Text = ""Item B"", Value = ""B"" },
    new() { Text = ""Item C"", Value = ""C"" },
    new() { Text = ""Item D"", Value = ""D"" }
];

private readonly List<BitChoiceGroupItem<string>> iconItems =
[
    new() { Text = ""Day"", Value = ""Day"", IconName = BitIconName.CalendarDay },
    new() { Text = ""Week"", Value = ""Week"", IconName = BitIconName.CalendarWeek },
    new() { Text = ""Month"", Value = ""Month"", IconName = BitIconName.Calendar, IsDisabled = true }
];";

    private readonly string example26RazorCode = @"
<style>
    .custom-class {
        color: #0d5aa7;
        margin-inline: 16px;
        text-shadow: dodgerblue 0 0 8px;
    }


    .custom-item {
        padding: 8px;
        border-radius: 20px;
        border: 1px solid gray;
    }


    .custom-root {
        margin-inline: 16px;
    }

    .custom-text {
        font-weight: bold;
    }

    .custom-radio-btn::after {
        width: 8px;
        height: 8px;
        background-color: whitesmoke;
    }

    .custom-checked .custom-radio-btn::after {
        background-color: whitesmoke;
    }

    .custom-radio-btn::before {
        background-color: whitesmoke;
    }

    .custom-checked .custom-radio-btn::before {
        background-color: dodgerblue;
    }
</style>


<BitChoiceGroup Label=""Styled ChoiceGroup""
                Items=""basicItems""
                DefaultValue=""basicItems[1].Value""
                Style=""margin-inline: 16px; color:#006b65; text-shadow: lightseagreen 0 0 8px;"" />

<BitChoiceGroup Label=""Classed ChoiceGroup""
                Items=""basicItems""
                DefaultValue=""basicItems[1].Value""
                Class=""custom-class"" />


<BitChoiceGroup Items=""itemStyleClassItems"" DefaultValue=""itemStyleClassItems[1].Value"" />


<BitChoiceGroup Label=""Styles""
                Items=""basicItems""
                DefaultValue=""basicItems[1].Value""
                Styles=""@(new() { Root = ""margin-inline: 16px; --item-background: #d3d3d347; --item-border: 1px solid gray;"",
                                  ItemLabel = ""width: 100%; cursor: pointer;"",
                                  ItemChecked = ""--item-background: #87cefa24; --item-border: 1px solid dodgerblue;"",
                                  ItemContainer = ""padding: 8px; border-radius: 2px; background-color: var(--item-background); border: var(--item-border);"" })"" />

<BitChoiceGroup Label=""Classes""
                Items=""basicItems""
                DefaultValue=""basicItems[1].Value""
                Classes=""@(new() { Root = ""custom-root"",
                                   ItemText = ""custom-text"",
                                   ItemChecked = ""custom-checked"",
                                   ItemRadioButton = ""custom-radio-btn"" })"" />

<BitChoiceGroup Label=""Bigger circle, square focus ring, wider gap""
                Items=""basicItems""
                DefaultValue=""@(""A"")""
                Style=""--bit-ChoiceGroup-circle-size: 1.5rem; --bit-ChoiceGroup-dot-size: 0.75rem; --bit-ChoiceGroup-gap: 1rem; --bit-ChoiceGroup-item-radius: 0;"" />

<BitChoiceGroup Label=""Recolored, and without the bold checked text""
                Items=""basicItems""
                DefaultValue=""@(""B"")""
                Style=""--bit-ChoiceGroup-color: rebeccapurple; --bit-ChoiceGroup-hover-color: mediumpurple; --bit-ChoiceGroup-circle-color: mediumpurple; --bit-ChoiceGroup-circle-hover-color: rebeccapurple; --bit-ChoiceGroup-item-checked-font-weight: 400;"" />


<div style=""--bit-ChoiceGroup-color: seagreen; --bit-ChoiceGroup-item-checked-background: #2e8b5724; --bit-ChoiceGroup-item-border-color: #2e8b5766;"">
    <BitChoiceGroup Label=""Outline"" Variant=""BitVariant.Outline"" Items=""basicItems"" DefaultValue=""@(""A"")"" />
    <BitChoiceGroup Label=""Fill"" Variant=""BitVariant.Fill"" Items=""basicItems"" DefaultValue=""@(""B"")"" />
</div>";
    private readonly string example26CsharpCode = @"
private readonly List<BitChoiceGroupItem<string>> basicItems =
[
    new() { Text = ""Item A"", Value = ""A"" },
    new() { Text = ""Item B"", Value = ""B"" },
    new() { Text = ""Item C"", Value = ""C"" },
    new() { Text = ""Item D"", Value = ""D"" }
];

private readonly List<BitChoiceGroupItem<string>> itemStyleClassItems =
[
    new() { Text = ""Item A"", Value = ""A"", Class = ""custom-item"" },
    new() { Text = ""Item B"", Value = ""B"", Style = ""padding: 8px; border-radius: 20px; border: 1px solid gray;"" },
    new() { Text = ""Item C"", Value = ""C"", Class = ""custom-item"" },
    new() { Text = ""Item D"", Value = ""D"", Class = ""custom-item"" }
];";

    private readonly string example27RazorCode = @"
<BitChoiceGroup Label=""ساده"" Items=""rtlItems"" DefaultValue=""@(""A"")"" Dir=""BitDir.Rtl"" />
<BitChoiceGroup Label=""غیرفعال"" Items=""rtlItems"" Disabled DefaultValue=""@(""A"")"" Dir=""BitDir.Rtl"" />";
    private readonly string example27CsharpCode = @"
private readonly List<BitChoiceGroupItem<string>> rtlItems =
[
    new() { Text = ""بخش آ"", Value = ""A"" },
    new() { Text = ""بخش ب"", Value = ""B"" },
    new() { Text = ""بخش پ"", Value = ""C"" },
    new() { Text = ""بخش ت"", Value = ""D"" }
];";
}
