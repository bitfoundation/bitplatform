namespace Bit.BlazorUI.Demo.Client.Core.Pages.Components.Inputs.ChoiceGroup;

public partial class BitChoiceGroupDemo
{
    [CascadingParameter(Name = nameof(RenderForMcpClient))] public bool RenderForMcpClient { get; set; }

    private readonly List<ComponentParameter> componentParameters =
    [
        new()
        {
            Name = "AriaLabelledBy",
            Type = "string?",
            DefaultValue = "null",
            Description = "Id of an element to use as the aria label for the ChoiceGroup."
        },
        new()
        {
            Name = "AutoFocus",
            Type = "bool",
            DefaultValue = "false",
            Description = "Determines if the ChoiceGroup is auto focused on first render, focusing its checked item, or its first enabled item when nothing is checked. Nothing is focused when the ChoiceGroup is read-only or the target item is disabled."
        },
        new()
        {
            Name = "AutoReorderOptions",
            Type = "bool",
            DefaultValue = "false",
            Description = "Keeps the assigned Index of each option in sync with the markup order of the options, even when an option is added, removed, or reordered conditionally after the first render."
        },
        new()
        {
            Name = "ChildContent",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "The content of the ChoiceGroup, a list of BitChoiceGroupOption components."
        },
        new()
        {
            Name = "Classes",
            Type = "BitChoiceGroupClassStyles?",
            DefaultValue = "null",
            Description = "Custom CSS classes for different parts of the BitChoiceGroup.",
            Href = "#class-styles",
            LinkType = LinkType.Link,
        },
        new()
        {
            Name = "Color",
            Type = "BitColor?",
            DefaultValue = "null",
            Description = "The general color of the ChoiceGroup. An explicit value wins over the --bit-ChoiceGroup-* color variables (accent, hover, focus and disabled colors, the checked card's border and tint, the tile background); left unset, the group is primary unless they say otherwise.",
            LinkType = LinkType.Link,
            Href = "#color-enum",
        },
        new()
        {
            Name = "Columns",
            Type = "int?",
            DefaultValue = "null",
            Description = "Lays the items out in a grid of this many equal columns, filled row by row in the order of the items, instead of the column (or the row of Horizontal) they flow in otherwise. Values below 1 are treated as 1. The columns share the width of the group, and with FullWidth the width of its container. MinItemWidth wins over it when both are set. Horizontal still sets the default gap, and Gap spaces the rows and the columns alike. The arrow keys move between the items in their order, not along the rows and columns, so the group renders no aria-orientation in a grid.",
        },
        new()
        {
            Name = "Comparer",
            Type = "IEqualityComparer<TValue>?",
            DefaultValue = "null",
            Description = "The comparer that decides which item carries the current value, and which item the DefaultValue seeds the selection with. Defaults to EqualityComparer<TValue>.Default; supply one when TValue is a class whose instances are equal by their content rather than by reference.",
        },
        new()
        {
            Name = "Description",
            Type = "string?",
            DefaultValue = "null",
            Description = "The description (helper text) of the ChoiceGroup, rendered under its label. The group references it through its aria-describedby, so screen readers announce it along with the name of the group."
        },
        new()
        {
            Name = "DescriptionTemplate",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "Custom RenderFragment for the description (helper text) of the ChoiceGroup. Takes precedence over Description when both are set."
        },
        new()
        {
            Name = "ErrorMessage",
            Type = "string?",
            DefaultValue = "null",
            Description = "A line under the items saying why the choice was rejected - by a server, a rule spanning two fields - which marks the group invalid in the same way Invalid does. The group is described by it, and a live region announces it the moment it shows up. A ChoiceGroup inside an EditForm already gets its messages from the cascading EditContext, which ShowValidationMessage shows in this same place or ValidationMessage wherever the page puts it."
        },
        new()
        {
            Name = "ErrorMessageAriaLabel",
            Type = "string?",
            DefaultValue = "null",
            Description = "The text a screen reader is given for a rejection with no text of its own: an ErrorMessageTemplate, in place of the default \"Invalid input\", or the forced Invalid state, which is only announced when this is set. The group references it through its aria-describedby as well. A plain ErrorMessage is its own text and never uses it."
        },
        new()
        {
            Name = "ErrorMessageTemplate",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "Custom content of the error message, replacing the plain ErrorMessage text and marking the group invalid in the same way. It is announced through ErrorMessageAriaLabel, or as \"Invalid input\" when that is not set."
        },
        new()
        {
            Name = "FullWidth",
            Type = "bool",
            DefaultValue = "false",
            Description = "Expands the ChoiceGroup to the full width of its container instead of hugging its widest item. In the horizontal layout the items also share that width equally."
        },
        new()
        {
            Name = "Gap",
            Type = "string?",
            DefaultValue = "null",
            Description = "The gap between the items of the ChoiceGroup. An explicit value wins over --bit-ChoiceGroup-gap and over the gap of the Size."
        },
        new()
        {
            Name = "Horizontal",
            Type = "bool",
            DefaultValue = "false",
            Description = "Renders the items in the ChoiceGroup horizontally."
        },
        new()
        {
            Name = "Inline",
            Type = "bool",
            DefaultValue = "false",
            Description = "Renders the icons and images in a single line with the items in the ChoiceGroup."
        },
        new()
        {
            Name = "Invalid",
            Type = "bool",
            DefaultValue = "false",
            Description = "Marks the choice as invalid, giving a choice rejected by something other than the cascading EditContext the same look and the same aria-invalid, on the group and on each of its radios, that a failing data annotation gives it. Pair it with ErrorMessage to say what is wrong; a message on its own already implies this state."
        },
        new()
        {
            Name = "ItemLabelTemplate",
            Type = "RenderFragment<TItem>?",
            Description = "Used to customize the label for the Item Label content."
        },
        new()
        {
            Name = "ItemPrefixTemplate",
            Type = "RenderFragment<TItem>?",
            Description = "Used to add a prefix to each item."
        },
        new()
        {
            Name = "Items",
            Type = "IEnumerable<TItem>",
            DefaultValue = "new List<TItem>()",
            Description = "Sets the data source that populates the items of the list. The values of built-in items of another T than TValue are read as TValue when they are one or convert to one, like those of BitChoiceGroupItem<Guid> items in a ChoiceGroup of Guid?, unless NameSelectors say how the items are read.",
            LinkType = LinkType.Link,
            Href = "#choice-group-item"
        },
        new()
        {
            Name = "ItemSuffixTemplate",
            Type = "RenderFragment<TItem>?",
            DefaultValue = "null",
            Description = "Used to add a suffix to each item, rendered after the content of the item."
        },
        new()
        {
            Name = "ItemTemplate",
            Type = "RenderFragment<TItem>?",
            DefaultValue = "null",
            Description = "Used to customize the label for the Item content."
        },
        new()
        {
            Name = "Label",
            Type = "string?",
            DefaultValue = "null",
            Description = "The label for the ChoiceGroup."
        },
        new()
        {
            Name = "LabelPlacement",
            Type = "BitPlacement?",
            DefaultValue = "null",
            Description = "The position of the content of each item relative to its radio circle. Defaults to End, which renders the circle first and the content after it; Start also aligns the items to the end of the group. Items rendered as image or icon tiles lay their own content out and ignore this parameter. Only Top, Bottom, Start and End are honoured; any other value leaves the layout as it is with this unset.",
            LinkType = LinkType.Link,
            Href = "#placement-enum",
        },
        new()
        {
            Name = "LabelTemplate",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "Custom RenderFragment for the label of the ChoiceGroup."
        },
        new()
        {
            Name = "MinItemWidth",
            Type = "string?",
            DefaultValue = "null",
            Description = "Lays the items out in a grid of equal columns no narrower than this width (any CSS length; a bare number is read as pixels), fitting as many columns on a row as the width allows - the repeat(auto-fill, minmax(MinItemWidth, 1fr)) layout. A width larger than the group is capped at the width of the group. The group takes the full width of its container while it is set, and every column keeps the same width, a last row that is not full included. Wins over Columns when both are set. A number with or without a unit is checked: a zero or negative width, an unknown unit or a malformed number (such as 14 rem) is ignored as if it were not set, so Columns still applies. A CSS function (calc(), clamp(), var(), ...) is passed through as written, unchecked, so it still wins over Columns even when it does not resolve to a positive length the browser can read."
        },
        new()
        {
            Name = "Name",
            Type = "string?",
            DefaultValue = "null",
            Description = "The name shared by the radio inputs of the items, which is what groups them into a single logical radio group. When not set, a unique name is generated for the ChoiceGroup."
        },
        new()
        {
            Name = "NameSelectors",
            Type = "BitChoiceGroupNameSelectors<TItem, TValue>?",
            DefaultValue = "null",
            Description = "Names and selectors of the custom input type properties.",
            Href = "#name-selectors",
            LinkType = LinkType.Link,
        },
        new()
        {
            Name = "NoCircle",
            Type = "bool",
            DefaultValue = "false",
            Description = "Removes the circle from the start of each item."
        },
        new()
        {
            Name = "OnBlur",
            Type = "EventCallback<TItem>",
            Description = "Callback for when an item of the ChoiceGroup loses focus.",
        },
        new()
        {
            Name = "OnChange",
            Type = "EventCallback<TValue?>",
            Description = "Callback for when the selected value changes.",
        },
        new()
        {
            Name = "OnClick",
            Type = "EventCallback<TItem>",
            Description = "Callback for when an enabled item is clicked, even the already selected one.",
        },
        new()
        {
            Name = "OnFocus",
            Type = "EventCallback<TItem>",
            Description = "Callback for when an item of the ChoiceGroup receives focus.",
        },
        new()
        {
            Name = "Options",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "Alias of ChildContent."
        },
        new()
        {
            Name = "ReadOnly",
            Type = "bool",
            DefaultValue = "false",
            Description = "Prevents changing the value of the ChoiceGroup while keeping its normal (non-disabled) appearance."
        },
        new()
        {
            Name = "Required",
            Type = "bool",
            DefaultValue = "false",
            Description = "Makes the ChoiceGroup required and adds the required asterisk to its label."
        },
        new()
        {
            Name = "ShowValidationMessage",
            Type = "bool",
            DefaultValue = "false",
            Description = "Shows the messages the cascading EditContext holds for the bound field under the items, where ErrorMessage goes, so an EditForm needs no ValidationMessage component beside the group. The group references them through aria-describedby, so they are read out whenever it is entered; they are not announced as they appear, since a submit validates every field at once. An ErrorMessage or ErrorMessageTemplate of the app's own wins the place while it is set."
        },
        new()
        {
            Name = "Size",
            Type = "BitSize?",
            DefaultValue = "null",
            Description = "The size of the BitChoiceGroup. An explicit value wins over the --bit-ChoiceGroup-* size variables (gap, font sizes, circle, dot and icon sizes, card padding); left unset, the group is medium unless they say otherwise.",
            LinkType = LinkType.Link,
            Href = "#size-enum",
        },
        new()
        {
            Name = "StretchItemLabel",
            Type = "bool",
            DefaultValue = "false",
            Description = "Stretches the label of each item over the full width of its row and spreads its content, which puts the circle at the far edge of the row instead of right beside the item text. Combined with FullWidth and LabelPlacement.Start it produces the text-at-the-start, circle-at-the-end list found in settings pages."
        },
        new()
        {
            Name = "Styles",
            Type = "BitChoiceGroupClassStyles?",
            DefaultValue = "null",
            Description = "Custom CSS styles for different parts of the BitChoiceGroup.",
            Href = "#class-styles",
            LinkType = LinkType.Link,
        },
        new()
        {
            Name = "Variant",
            Type = "BitVariant?",
            DefaultValue = "null",
            Description = "The visual style of the items: Text (the default) renders a bare radio row, Outline and Fill render each item as a selectable card.",
            Href = "#variant-enum",
            LinkType = LinkType.Link,
        },
    ];

    private readonly List<ComponentCssVariable> componentCssVariables =
    [
        new()
        {
            Name = "--bit-ChoiceGroup-color",
            DefaultValue = "--bit-clr-pri",
            Description = "Accent of the checked state: the ring and the dot of the checked circle, and the border of a checked card. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-ChoiceGroup-hover-color",
            DefaultValue = "--bit-clr-pri-hover",
            Description = "Accent while an item is hovered (pointer devices only). The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-ChoiceGroup-disabled-color",
            DefaultValue = "--bit-clr-pri-dis",
            Description = "Ring and dot of the circle of a disabled item. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-ChoiceGroup-disabled-text-color",
            DefaultValue = "--bit-clr-pri-dis-text",
            Description = "Text, description and icon of a disabled item. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-ChoiceGroup-focus-color",
            DefaultValue = "--bit-clr-pri-focus",
            Description = "Color of the focus ring drawn around the focused item. The Color parameter wins over it. While it is unset, the focus ring is the library's own --bit-shd-focus-ring, so replacing that token re-shapes it too.",
        },
        new()
        {
            Name = "--bit-ChoiceGroup-invalid-color",
            DefaultValue = "--bit-clr-err / --bit-clr-err-fg",
            Description = "Circle, card border and error message while the group is invalid. The focus ring keeps its own error color.",
        },
        new()
        {
            Name = "--bit-ChoiceGroup-padding",
            DefaultValue = "spacing(1)",
            Description = "Padding of the group, around the label, the description and the items.",
        },
        new()
        {
            Name = "--bit-ChoiceGroup-gap",
            DefaultValue = "spacing(1), spacing(2) when Horizontal",
            Description = "Space between the items. The Gap and Size parameters win over it.",
        },
        new()
        {
            Name = "--bit-ChoiceGroup-font-size",
            DefaultValue = "--bit-tpg-fs-sm",
            Description = "Text size of the items. The Size parameter wins over it.",
        },
        new()
        {
            Name = "--bit-ChoiceGroup-label-color",
            DefaultValue = "Inherited",
            Description = "Color of the group label.",
        },
        new()
        {
            Name = "--bit-ChoiceGroup-label-font-size",
            DefaultValue = "Inherited",
            Description = "Text size of the group label.",
        },
        new()
        {
            Name = "--bit-ChoiceGroup-label-font-weight",
            DefaultValue = "--bit-tpg-field-label-font-weight",
            Description = "Weight of the group label.",
        },
        new()
        {
            Name = "--bit-ChoiceGroup-required-color",
            DefaultValue = "--bit-clr-req",
            Description = "Color of the asterisk Required adds to the label.",
        },
        new()
        {
            Name = "--bit-ChoiceGroup-description-color",
            DefaultValue = "--bit-clr-fg-sec",
            Description = "Color of the helper text of the group.",
        },
        new()
        {
            Name = "--bit-ChoiceGroup-description-font-size",
            DefaultValue = "--bit-tpg-fs-xs",
            Description = "Text size of the helper text and of the error message of the group. The Size parameter wins over it.",
        },
        new()
        {
            Name = "--bit-ChoiceGroup-circle-size",
            DefaultValue = "--bit-siz-sel-md",
            Description = "Diameter of the radio circle. The Size parameter wins over it.",
        },
        new()
        {
            Name = "--bit-ChoiceGroup-circle-color",
            DefaultValue = "--bit-clr-brd-pri",
            Description = "Ring color of an unchecked circle.",
        },
        new()
        {
            Name = "--bit-ChoiceGroup-circle-hover-color",
            DefaultValue = "--bit-clr-brd-pri-hover",
            Description = "Ring color of the circle of a hovered unchecked item.",
        },
        new()
        {
            Name = "--bit-ChoiceGroup-circle-border-width",
            DefaultValue = "--bit-shp-brd-width",
            Description = "Stroke of the ring of the circle.",
        },
        new()
        {
            Name = "--bit-ChoiceGroup-dot-size",
            DefaultValue = "spacing(1.25)",
            Description = "Diameter of the dot inside a checked circle. The Size parameter wins over it.",
        },
        new()
        {
            Name = "--bit-ChoiceGroup-dot-hover-color",
            DefaultValue = "--bit-clr-fg-sec-hover",
            Description = "The dot a hovered unchecked item previews before it is picked.",
        },
        new()
        {
            Name = "--bit-ChoiceGroup-icon-size",
            DefaultValue = "spacing(4), --bit-siz-icon-md inline",
            Description = "Size of the icon of an item, both as a tile and inline. The Size parameter wins over it.",
        },
        new()
        {
            Name = "--bit-ChoiceGroup-item-content-gap",
            DefaultValue = "spacing(0.75)",
            Description = "Room between the circle and the content of an item.",
        },
        new()
        {
            Name = "--bit-ChoiceGroup-item-min-height",
            DefaultValue = "The circle size plus its air",
            Description = "Smallest height of the row of an item, which is its pointer target. Set it to 44px for a comfortable touch target, which is what an item with no circle and a single line of text needs most.",
        },
        new()
        {
            Name = "--bit-ChoiceGroup-item-min-width",
            DefaultValue = "24px",
            Description = "Smallest width of an item, the other half of its pointer target. The default is the 24px WCAG 2.2 SC 2.5.8 floor, which only a NoCircle item with a very short text ever reaches.",
        },
        new()
        {
            Name = "--bit-ChoiceGroup-item-padding",
            DefaultValue = "0, and spacing(1.5) in the card variants",
            Description = "Padding inside an item. The Size parameter wins over it in the card variants.",
        },
        new()
        {
            Name = "--bit-ChoiceGroup-item-radius",
            DefaultValue = "--bit-shp-radius-control, --bit-shp-radius-surface for a card",
            Description = "Corner radius of an item; the focus ring follows it.",
        },
        new()
        {
            Name = "--bit-ChoiceGroup-item-color",
            DefaultValue = "Inherited",
            Description = "Text color of an item.",
        },
        new()
        {
            Name = "--bit-ChoiceGroup-item-checked-color",
            DefaultValue = "Inherited",
            Description = "Text color of the checked item.",
        },
        new()
        {
            Name = "--bit-ChoiceGroup-item-background",
            DefaultValue = "--bit-clr-bg-sec for an icon or image tile, and per variant for a card",
            Description = "Background of the surface an item draws at rest: the icon or image tile, and the card of the Outline and Fill variants. A plain text item draws no surface of its own, and the Inline mode drops the tile. The Color parameter wins over it for a tile; the card is its alone. Shared by the variants: --bit-ChoiceGroup-fill-item-background, --bit-ChoiceGroup-outline-item-background and --bit-ChoiceGroup-text-item-background are read ahead of it.",
        },
        new()
        {
            Name = "--bit-ChoiceGroup-item-hover-background",
            DefaultValue = "Per variant",
            Description = "Background of a hovered card. Shared by the variants: --bit-ChoiceGroup-fill-item-hover-background and --bit-ChoiceGroup-outline-item-hover-background are read ahead of it.",
        },
        new()
        {
            Name = "--bit-ChoiceGroup-item-checked-background",
            DefaultValue = "Per variant, a tint of --bit-ChoiceGroup-color",
            Description = "Background of the checked card. The Color parameter wins over it. Shared by the variants: --bit-ChoiceGroup-fill-item-checked-background and --bit-ChoiceGroup-outline-item-checked-background are read ahead of it.",
        },
        new()
        {
            Name = "--bit-ChoiceGroup-item-border-color",
            DefaultValue = "Per variant",
            Description = "Border of a card at rest. Shared by the variants: --bit-ChoiceGroup-fill-item-border-color and --bit-ChoiceGroup-outline-item-border-color are read ahead of it.",
        },
        new()
        {
            Name = "--bit-ChoiceGroup-fill-item-background",
            DefaultValue = "--bit-ChoiceGroup-item-background",
            Description = "Background of the card at rest of a Fill choice group alone, read ahead of --bit-ChoiceGroup-item-background so a theme can set this variant apart from the others. The Color parameter leaves it alone.",
        },
        new()
        {
            Name = "--bit-ChoiceGroup-fill-item-hover-background",
            DefaultValue = "--bit-ChoiceGroup-item-hover-background",
            Description = "Background of a hovered card of a Fill choice group alone, read ahead of --bit-ChoiceGroup-item-hover-background so a theme can set this variant apart from the others. The Color parameter leaves it alone.",
        },
        new()
        {
            Name = "--bit-ChoiceGroup-fill-item-checked-background",
            DefaultValue = "--bit-ChoiceGroup-item-checked-background",
            Description = "Background of the checked card of a Fill choice group alone, read ahead of --bit-ChoiceGroup-item-checked-background so a theme can set this variant apart from the others. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-ChoiceGroup-fill-item-border-color",
            DefaultValue = "--bit-ChoiceGroup-item-border-color",
            Description = "Border of a card at rest of a Fill choice group alone, read ahead of --bit-ChoiceGroup-item-border-color so a theme can set this variant apart from the others. The Color parameter leaves it alone.",
        },
        new()
        {
            Name = "--bit-ChoiceGroup-outline-item-background",
            DefaultValue = "--bit-ChoiceGroup-item-background",
            Description = "Background of the card at rest of an Outline choice group alone, read ahead of --bit-ChoiceGroup-item-background so a theme can set this variant apart from the others. The Color parameter leaves it alone.",
        },
        new()
        {
            Name = "--bit-ChoiceGroup-outline-item-hover-background",
            DefaultValue = "--bit-ChoiceGroup-item-hover-background",
            Description = "Background of a hovered card of an Outline choice group alone, read ahead of --bit-ChoiceGroup-item-hover-background so a theme can set this variant apart from the others. The Color parameter leaves it alone.",
        },
        new()
        {
            Name = "--bit-ChoiceGroup-outline-item-checked-background",
            DefaultValue = "--bit-ChoiceGroup-item-checked-background",
            Description = "Background of the checked card of an Outline choice group alone, read ahead of --bit-ChoiceGroup-item-checked-background so a theme can set this variant apart from the others. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-ChoiceGroup-outline-item-border-color",
            DefaultValue = "--bit-ChoiceGroup-item-border-color",
            Description = "Border of a card at rest of an Outline choice group alone, read ahead of --bit-ChoiceGroup-item-border-color so a theme can set this variant apart from the others. The Color parameter leaves it alone.",
        },
        new()
        {
            Name = "--bit-ChoiceGroup-text-item-background",
            DefaultValue = "--bit-ChoiceGroup-item-background",
            Description = "Background of the icon or image tile of a Text choice group alone, read ahead of --bit-ChoiceGroup-item-background so a theme can set this variant apart from the others. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-ChoiceGroup-item-hover-border-color",
            DefaultValue = "--bit-ChoiceGroup-hover-color",
            Description = "Border of a hovered card. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-ChoiceGroup-item-checked-border-color",
            DefaultValue = "--bit-ChoiceGroup-color",
            Description = "Border of the checked card. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-ChoiceGroup-item-border-width",
            DefaultValue = "--bit-shp-brd-width",
            Description = "Border stroke of a card and of an icon or image tile.",
        },
        new()
        {
            Name = "--bit-ChoiceGroup-item-checked-font-weight",
            DefaultValue = "--bit-tpg-fw-bold",
            Description = "Weight of the text of the checked item.",
        },
        new()
        {
            Name = "--bit-ChoiceGroup-item-description-color",
            DefaultValue = "--bit-clr-fg-sec",
            Description = "Color of the description of an item.",
        },
        new()
        {
            Name = "--bit-ChoiceGroup-item-description-font-size",
            DefaultValue = "--bit-tpg-fs-xs",
            Description = "Text size of the description of an item. The Size parameter wins over it.",
        },
    ];

    private readonly List<ComponentSubEnum> componentSubEnums =
    [
        DemoSharedEnums.BitColor(),
        DemoSharedEnums.BitPlacement(),
        DemoSharedEnums.BitSize(),
        new()
        {
            Id = "variant-enum",
            Name = "BitVariant",
            Description = "Determines how each item of the ChoiceGroup is drawn: as a bare radio row or as a selectable card.",
            Items =
            [
                new()
                {
                    Name= "Fill",
                    Description="Each item is a selectable card drawn as a filled surface.",
                    Value="0",
                },
                new()
                {
                    Name= "Outline",
                    Description="Each item is a selectable card drawn as a border.",
                    Value="1",
                },
                new()
                {
                    Name= "Text",
                    Description="Each item is a bare radio row with no surface of its own.",
                    Value="2",
                }
            ]
        }
    ];

    private readonly List<ComponentSubClass> componentSubClasses =
    [
        new()
        {
            Id = "choice-group-item",
            Title = "BitChoiceGroupItem",
            Parameters =
            [
               new()
               {
                   Name = "AriaLabel",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "AriaLabel attribute for the BitChoiceGroup item.",
               },
               new()
               {
                   Name = "Class",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "CSS class attribute for the BitChoiceGroup item.",
               },
               new()
               {
                   Name = "Description",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "The secondary text to show under the text of the BitChoiceGroup item.",
               },
               new()
               {
                   Name = "Id",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Id attribute of the BitChoiceGroup item.",
               },
               new()
               {
                   Name = "IsDisabled",
                   Type = "bool",
                   DefaultValue = "false",
                   Description = "Whether the BitChoiceGroup item is disabled.",
               },
               new()
               {
                   Name = "Icon",
                   Type = "BitIconInfo?",
                   DefaultValue = "null",
                   Description = "The icon to show as content of the BitChoiceGroup item. Takes precedence over IconName when both are set.",
                   LinkType = LinkType.Link,
                   Href = "#bit-icon-info",
               },
               new()
               {
                   Name = "IconName",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "The icon name (built-in Fluent UI) to show as content of the BitChoiceGroup item.",
               },
               new()
               {
                   Name = "ImageSrc",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "The image address to show as the content of the BitChoiceGroup item.",
               },
               new()
               {
                   Name = "ImageAlt",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "The alt attribute for the image of the BitChoiceGroup item.",
               },
               new()
               {
                   Name = "ImageSize",
                   Type = "BitImageSize?",
                   DefaultValue = "null",
                   Description = "Provides Width and Height for the image of the BitChoiceGroup item.",
               },
               new()
               {
                   Name = "Prefix",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "The text to show as a prefix for the BitChoiceGroup item.",
               },
               new()
               {
                   Name = "SelectedImageSrc",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Provides a new image for the selected state of the image of the BitChoiceGroup item.",
               },
               new()
               {
                   Name = "Style",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "CSS style attribute for the BitChoiceGroup item.",
               },
               new()
               {
                   Name = "Suffix",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "The text to show as a suffix for the BitChoiceGroup item, rendered after its content.",
               },
               new()
               {
                   Name = "Template",
                   Type = "RenderFragment<BitChoiceGroupItem<TValue>>?",
                   DefaultValue = "null",
                   Description = "The custom template for the BitChoiceGroup item.",
               },
               new()
               {
                   Name = "Text",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Text to show as the content of BitChoiceGroup item.",
               },
               new()
               {
                   Name = "Title",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "The title attribute (the native tooltip) of the BitChoiceGroup item. Supplementary text only: content that has to reach every user belongs in Text (or a template) or in Description, both of which are visible and exposed to assistive technology. AriaLabel is not an alternative: it only replaces the accessible name for assistive technology and is never visible.",
               },
               new()
               {
                   Name = "Value",
                   Type = "TValue?",
                   DefaultValue = "null",
                   Description = "The value returned when BitChoiceGroup item is checked.",
               },
               new()
               {
                   Name = "Index",
                   Type = "int",
                   DefaultValue = "0",
                   Description = "Index of the BitChoiceGroup item. This property's value is set by the component at render.",
               },
               new()
               {
                   Name = "IsSelected",
                   Type = "bool",
                   DefaultValue = "false",
                   Description = "Determines if the item is selected. This property's value is assigned by the component.",
               }
            ]
        },
        new()
        {
            Id = "choice-group-option",
            Title = "BitChoiceGroupOption",
            Parameters =
            [
               new()
               {
                   Name = "AriaLabel",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "AriaLabel attribute for the BitChoiceGroup option.",
               },
               new()
               {
                   Name = "Class",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "CSS class attribute for the BitChoiceGroup option.",
               },
               new()
               {
                   Name = "Description",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "The secondary text to show under the text of the BitChoiceGroup option.",
               },
               new()
               {
                   Name = "Id",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Id attribute of the BitChoiceGroup option.",
               },
               new()
               {
                   Name = "IsDisabled",
                   Type = "bool",
                   DefaultValue = "false",
                   Description = "Whether the BitChoiceGroup option is disabled.",
               },
               new()
               {
                   Name = "Icon",
                   Type = "BitIconInfo?",
                   DefaultValue = "null",
                   Description = "The icon to show as content of the BitChoiceGroup option. Takes precedence over IconName when both are set.",
                   LinkType = LinkType.Link,
                   Href = "#bit-icon-info",
               },
               new()
               {
                   Name = "IconName",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "The icon name (built-in Fluent UI) to show as content of the BitChoiceGroup option.",
               },
               new()
               {
                   Name = "ImageSrc",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "The image address to show as the content of the BitChoiceGroup option.",
               },
               new()
               {
                   Name = "ImageAlt",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "The alt attribute for the image of the BitChoiceGroup option.",
               },
               new()
               {
                   Name = "ImageSize",
                   Type = "BitImageSize?",
                   DefaultValue = "null",
                   Description = "Provides Width and Height for the image of the BitChoiceGroup option.",
               },
               new()
               {
                   Name = "Prefix",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "The text to show as a prefix for the BitChoiceGroup option.",
               },
               new()
               {
                   Name = "SelectedImageSrc",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Provides a new image for the selected state of the image of the BitChoiceGroup option.",
               },
               new()
               {
                   Name = "Style",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "CSS style attribute for the BitChoiceGroup option.",
               },
               new()
               {
                   Name = "Suffix",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "The text to show as a suffix for the BitChoiceGroup option, rendered after its content.",
               },
               new()
               {
                   Name = "Template",
                   Type = "RenderFragment<BitChoiceGroupOption<TValue>>?",
                   DefaultValue = "null",
                   Description = "The custom template for the BitChoiceGroup option.",
               },
               new()
               {
                   Name = "Text",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Text to show as the content of BitChoiceGroup option.",
               },
               new()
               {
                   Name = "Title",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "The title attribute (the native tooltip) of the BitChoiceGroup option. Supplementary text only: content that has to reach every user belongs in Text (or a template) or in Description, both of which are visible and exposed to assistive technology. AriaLabel is not an alternative: it only replaces the accessible name for assistive technology and is never visible.",
               },
               new()
               {
                   Name = "Value",
                   Type = "TValue?",
                   DefaultValue = "null",
                   Description = "The value returned when BitChoiceGroup option is checked.",
               },
               new()
               {
                   Name = "Index",
                   Type = "int",
                   DefaultValue = "0",
                   Description = "Index of the BitChoiceGroup option. This property's value is set by the component at render.",
               },
               new()
               {
                   Name = "IsSelected",
                   Type = "bool",
                   DefaultValue = "false",
                   Description = "Determines if the option is selected. This property's value is assigned by the component.",
               }
            ]
        },
        new()
        {
            Id = "name-selectors",
            Title = "BitChoiceGroupNameSelectors<TItem, TValue>",
            Parameters =
            [
               new()
               {
                   Name = "AriaLabel",
                   Type = "BitNameSelectorPair<TItem, string?>",
                   DefaultValue = "new(nameof(BitChoiceGroupItem<TValue>.AriaLabel))",
                   Description = "AriaLabel attribute for the BitChoiceGroup option.",
               },
               new()
               {
                   Name = "Class",
                   Type = "BitNameSelectorPair<TItem, string?>",
                   DefaultValue = "new(nameof(BitChoiceGroupItem<TValue>.Class))",
                   Description = "CSS class attribute for the BitChoiceGroup option.",
               },
               new()
               {
                   Name = "Description",
                   Type = "BitNameSelectorPair<TItem, string?>",
                   DefaultValue = "new(nameof(BitChoiceGroupItem<TValue>.Description))",
                   Description = "The secondary text to show under the text of the BitChoiceGroup option.",
               },
               new()
               {
                   Name = "Id",
                   Type = "BitNameSelectorPair<TItem, string?>",
                   DefaultValue = "new(nameof(BitChoiceGroupItem<TValue>.Id))",
                   Description = "Id attribute of the BitChoiceGroup option.",
               },
               new()
               {
                   Name = "IsDisabled",
                   Type = "BitNameSelectorPair<TItem, bool>",
                   DefaultValue = "new(nameof(BitChoiceGroupItem<TValue>.IsDisabled))",
                   Description = "The IsDisabled field name and selector of the custom input class.",
               },
               new()
               {
                   Name = "Icon",
                   Type = "BitNameSelectorPair<TItem, BitIconInfo?>",
                   DefaultValue = "new(nameof(BitChoiceGroupItem<TValue>.Icon))",
                   Description = "Icon field name and selector of the custom input class.",
                   LinkType = LinkType.Link,
                   Href = "#bit-icon-info",
               },
               new()
               {
                   Name = "IconName",
                   Type = "BitNameSelectorPair<TItem, string?>",
                   DefaultValue = "new(nameof(BitChoiceGroupItem<TValue>.IconName))",
                   Description = "IconName field name and selector of the custom input class.",
               },
               new()
               {
                   Name = "ImageSrc",
                   Type = "BitNameSelectorPair<TItem, string?>",
                   DefaultValue = "new(nameof(BitChoiceGroupItem<TValue>.ImageSrc))",
                   Description = "The image address to show as the content of the BitChoiceGroup option.",
               },
               new()
               {
                   Name = "ImageAlt",
                   Type = "BitNameSelectorPair<TItem, string?>",
                   DefaultValue = "new(nameof(BitChoiceGroupItem<TValue>.ImageAlt))",
                   Description = "The alt attribute for the image of the BitChoiceGroup option.",
               },
               new()
               {
                   Name = "ImageSize",
                   Type = "BitNameSelectorPair<TItem, BitImageSize?>",
                   DefaultValue = "new(nameof(BitChoiceGroupItem<TValue>.ImageSize))",
                   Description = "Provides Width and Height for the image of the BitChoiceGroup option.",
               },
               new()
               {
                   Name = "Prefix",
                   Type = "BitNameSelectorPair<TItem, string?>",
                   DefaultValue = "new(nameof(BitChoiceGroupItem<TValue>.Prefix))",
                   Description = "The text to show as a prefix for the BitChoiceGroup option.",
               },
               new()
               {
                   Name = "SelectedImageSrc",
                   Type = "BitNameSelectorPair<TItem, string?>",
                   DefaultValue = "new(nameof(BitChoiceGroupItem<TValue>.SelectedImageSrc))",
                   Description = "Provides a new image for the selected state of the image of the BitChoiceGroup option.",
               },
               new()
               {
                   Name = "Style",
                   Type = "BitNameSelectorPair<TItem, string?>",
                   DefaultValue = "new(nameof(BitChoiceGroupItem<TValue>.Style))",
                   Description = "CSS style attribute for the BitChoiceGroup option.",
               },
               new()
               {
                   Name = "Suffix",
                   Type = "BitNameSelectorPair<TItem, string?>",
                   DefaultValue = "new(nameof(BitChoiceGroupItem<TValue>.Suffix))",
                   Description = "The text to show as a suffix for the BitChoiceGroup option, rendered after its content.",
               },
               new()
               {
                   Name = "Template",
                   Type = "BitNameSelectorPair<TItem, RenderFragment<TItem>?>",
                   DefaultValue = "new(nameof(BitChoiceGroupItem<TValue>.Template))",
                   Description = "Template field name and selector of the custom input class.",
               },
               new()
               {
                   Name = "Text",
                   Type = "BitNameSelectorPair<TItem, string?>",
                   DefaultValue = "new(nameof(BitChoiceGroupItem<TValue>.Text))",
                   Description = "Text to show as the content of BitChoiceGroup option.",
               },
               new()
               {
                   Name = "Title",
                   Type = "BitNameSelectorPair<TItem, string?>",
                   DefaultValue = "new(nameof(BitChoiceGroupItem<TValue>.Title))",
                   Description = "The title attribute (the native tooltip) of the BitChoiceGroup option.",
               },
               new()
               {
                   Name = "Value",
                   Type = "BitNameSelectorPair<TItem, TValue?>",
                   DefaultValue = "new(nameof(BitChoiceGroupItem<TValue>.Value))",
                   Description = "The value returned when BitChoiceGroup option is checked.",
               },
               new()
               {
                   Name = "Index",
                   Type = "string",
                   DefaultValue = "nameof(BitChoiceGroupItem<TValue>.Index)",
                   Description = "The Index field name of the custom input class. This property's value is set by the component at render.",
               },
               new()
               {
                   Name = "IsSelected",
                   Type = "string",
                   DefaultValue = "nameof(BitChoiceGroupItem<TValue>.IsSelected)",
                   Description = "The IsSelected field name of the custom input class. This property's value is assigned by the component.",
               }
            ]
        },
        new()
        {
            Id = "class-styles",
            Title = "BitChoiceGroupClassStyles",
            Parameters =
            [
               new()
               {
                   Name = "Root",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the root element of the BitChoiceGroup.",
               },
               new()
               {
                   Name = "LabelContainer",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the label container of the BitChoiceGroup.",
               },
               new()
               {
                   Name = "Label",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the label of the BitChoiceGroup.",
               },
               new()
               {
                   Name = "Description",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the description (helper text) of the BitChoiceGroup.",
               },
               new()
               {
                   Name = "ErrorMessageContainer",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the error message container of the BitChoiceGroup.",
               },
               new()
               {
                   Name = "ErrorMessage",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the error message text of the BitChoiceGroup.",
               },
               new()
               {
                   Name = "Container",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the container of the BitChoiceGroup.",
               },
               new()
               {
                   Name = "ItemChecked",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the checked item of the BitChoiceGroup, applied on top of ItemContainer.",
               },
               new()
               {
                   Name = "ItemDisabled",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for a disabled item of the BitChoiceGroup, whether the item itself or the whole group is disabled, applied on top of ItemContainer.",
               },
               new()
               {
                   Name = "ItemContainer",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the container of each item of the BitChoiceGroup.",
               },
               new()
               {
                   Name = "ItemLabel",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the label of each item of the BitChoiceGroup.",
               },
               new()
               {
                   Name = "ItemImageContainer",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the image container of each item of the BitChoiceGroup.",
               },
               new()
               {
                   Name = "ItemImageWrapper",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the image wrapper of each item of the BitChoiceGroup.",
               },
               new()
               {
                   Name = "ItemRadioButton",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the radio button of each item of the BitChoiceGroup.",
               },
               new()
               {
                   Name = "ItemImage",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the image of each item of the BitChoiceGroup.",
               },
               new()
               {
                   Name = "ItemIconWrapper",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the icon wrapper of each item of the BitChoiceGroup.",
               },
               new()
               {
                   Name = "ItemIcon",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the icon of each item of the BitChoiceGroup.",
               },
               new()
               {
                   Name = "ItemPrefix",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the prefix of each item of the BitChoiceGroup.",
               },
               new()
               {
                   Name = "ItemSuffix",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the suffix of each item of the BitChoiceGroup.",
               },
               new()
               {
                   Name = "ItemTextWrapper",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the text wrapper of each item of the BitChoiceGroup.",
               },
               new()
               {
                   Name = "ItemText",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the text of each item of the BitChoiceGroup.",
               },
               new()
               {
                   Name = "ItemDescription",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the description of each item of the BitChoiceGroup.",
               },
            ]
        },
        new()
        {
            Id = "bit-icon-info",
            Title = "BitIconInfo",
            Parameters =
            [
               new()
               {
                   Name = "Name",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Gets or sets the name of the icon."
               },
               new()
               {
                   Name = "BaseClass",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Gets or sets the base CSS class for the icon. For built-in Fluent UI icons, this defaults to \"bit-icon\". For external icon libraries like FontAwesome, you might set this to \"fa\" or leave empty."
               },
               new()
               {
                   Name = "Prefix",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Gets or sets the CSS class prefix used before the icon name. For built-in Fluent UI icons, this defaults to \"bit-icon--\". For external icon libraries, you might set this to \"fa-\" or leave empty."
               },
            ]
        }
    ];
}
