namespace Bit.BlazorUI.Demo.Client.Core.Pages.Components.Buttons.ButtonGroup;

public partial class BitButtonGroupDemo
{
    [CascadingParameter(Name = nameof(RenderForMcpClient))] public bool RenderForMcpClient { get; set; }

    private readonly List<ComponentParameter> componentParameters =
    [
        new()
        {
            Name = "AutoFocus",
            Type = "bool",
            DefaultValue = "false",
            Description = "Gives the keyboard focus to the ButtonGroup when the page first renders. The focus lands on the button that owns the group's single tab stop, which is the same button a Tab into the group reaches.",
        },
        new()
        {
            Name = "ChildContent",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "The content of the BitButtonGroup, that are BitButtonGroupOption components.",
        },
        new()
        {
            Name = "Classes",
            Type = "BitButtonGroupClassStyles?",
            DefaultValue = "null",
            Description = "Custom CSS classes for different parts of the ButtonGroup.",
            LinkType = LinkType.Link,
            Href = "#class-styles",
        },
        new()
        {
            Name = "Color",
            Type = "BitColor?",
            DefaultValue = "null",
            Description = "The general color of the button group. An explicit value wins over the --bit-ButtonGroup-* color variables (the toggled, disabled and focus colors included); left unset, the group is primary unless they say otherwise.",
            LinkType = LinkType.Link,
            Href = "#color-enum",
        },
        new()
        {
            Name = "DefaultToggleKey",
            Type = "string?",
            DefaultValue = "null",
            Description = "The default key that will be initially used to set toggled item in toggle mode if the ToggleKey parameter is not set.",
        },
        new()
        {
            Name = "DefaultToggleKeys",
            Type = "IEnumerable<string>?",
            DefaultValue = "null",
            Description = "The default keys that will be initially used to set the toggled items in the Multiple selection mode if the ToggleKeys parameter is not set.",
        },
        new()
        {
            Name = "Detached",
            Type = "bool",
            DefaultValue = "false",
            Description = "Detaches the buttons from each other, so each button is rendered as a separate rounded button.",
        },
        new()
        {
            Name = "DisabledInteractive",
            Type = "bool",
            DefaultValue = "false",
            Description = "Keeps the disabled buttons focusable by rendering them with the aria-disabled attribute instead of the disabled attribute, so that assistive technologies can still discover them.",
        },
        new()
        {
            Name = "FixedToggle",
            Type = "bool",
            DefaultValue = "false",
            Description = "Enables the fixed-toggle mode that ensures one item to be always toggled. In the Multiple selection mode it prevents un-toggling the last toggled item. It is what makes a Single-mode group a mandatory choice: without it, activating the toggled item takes the selection back and leaves the radiogroup with nothing checked.",
        },
        new()
        {
            Name = "FullWidth",
            Type = "bool",
            DefaultValue = "false",
            Description = "Expand the ButtonGroup width to 100% of the available width, which its buttons share equally. A button whose text needs more than its share takes the room it needs, unless the group is Justified.",
        },
        new()
        {
            Name = "Gap",
            Type = "string?",
            DefaultValue = "null",
            Description = "The gap between the buttons of the ButtonGroup in the detached mode, as any CSS length. It sets the public --bit-ButtonGroup-gap custom property on this group, which can also be set on :root to space every detached group out at once.",
        },
        new()
        {
            Name = "IconOnly",
            Type = "bool",
            DefaultValue = "false",
            Description = "Determines that only the icon should be rendered, which also squares the buttons the way every icon button in the library is shaped. The hidden text stays the accessible name of the button, so an icon-only group is still readable without an AriaLabel being set on every item.",
        },
        new()
        {
            Name = "Items",
            Type = "IEnumerable<TItem>",
            DefaultValue = "new List<TItem>()",
            Description = "List of Item, each of which can be a Button with different action in the ButtonGroup.",
            LinkType = LinkType.Link,
            Href = "#button-group-item",
        },
        new()
        {
            Name = "ItemTemplate",
            Type = "RenderFragment<TItem>?",
            DefaultValue = "null",
            Description = "The content inside the item can be customized.",
        },
        new()
        {
            Name = "Justified",
            Type = "bool",
            DefaultValue = "false",
            Description = "Gives every button an equal width so that the buttons evenly fill the width of the ButtonGroup, cutting a text that does not fit short with an ellipsis.",
        },
        new()
        {
            Name = "MaxToggles",
            Type = "int?",
            DefaultValue = "null",
            Description = "The maximum number of items that can be toggled at the same time in the Multiple selection mode. While the cap is reached, the items that are not toggled are rendered with the aria-disabled attribute and stop responding, so that the cap is visible rather than a click that silently does nothing; they stay focusable and come back as soon as one of the toggled items is un-toggled.",
        },
        new()
        {
            Name = "NameSelectors",
            Type = "BitButtonGroupNameSelectors<TItem>?",
            DefaultValue = "null",
            Description = "Names and selectors of the custom input type properties.",
            LinkType = LinkType.Link,
            Href = "#name-selectors",
        },
        new()
        {
            Name = "Navigable",
            Type = "bool",
            DefaultValue = "true",
            Description = "Enables the roving tabindex behavior, which turns the whole ButtonGroup into a single tab stop that is navigable using the arrow, Home, and End keys.",
        },
        new()
        {
            Name = "OnItemClick",
            Type = "EventCallback<TItem>",
            Description = "The callback that is called when a button is clicked."
        },
        new()
        {
            Name = "OnToggleChange",
            Type = "EventCallback<TItem>",
            Description = "The callback that is called when the user toggles or un-toggles an item, with that item. Only a change the user makes raises it, in both selection modes: the toggled items the group starts with (DefaultToggleKey, DefaultToggleKeys, a bound key) and the keys the page writes itself are applied without raising it."
        },
        new()
        {
            Name = "Options",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "Alias of ChildContent.",
        },
        new()
        {
            Name = "Overflow",
            Type = "BitButtonGroupOverflow?",
            DefaultValue = "null",
            Description = "Determines how the ButtonGroup behaves when its buttons do not fit in the available space.",
            LinkType = LinkType.Link,
            Href = "#overflow-enum",
        },
        new()
        {
            Name = "Rounded",
            Type = "bool",
            DefaultValue = "false",
            Description = "Renders the ButtonGroup with fully rounded (pill shaped) corners. It wins over --bit-ButtonGroup-radius, which restyles the default corner and not a rounded one; a vertical group is not rounded as a whole, though the buttons of a Detached one still are.",
        },
        new()
        {
            Name = "SelectionMode",
            Type = "BitSelectionMode?",
            DefaultValue = "null",
            Description = "Determines how many items can be toggled at the same time. When not set, it falls back to Single if the Toggle parameter is enabled, otherwise None.",
            LinkType = LinkType.Link,
            Href = "#selection-mode-enum",
        },
        new()
        {
            Name = "SelectOnFocus",
            Type = "bool?",
            DefaultValue = "null",
            Description = "Toggles the focused item while navigating the ButtonGroup using the keyboard, so that the selection follows the focus. Unset, it follows the SelectionMode: on in the Single mode, whose arrow keys the WAI-ARIA radiogroup pattern expects to check the radio they land on, and off in the Multiple and None modes. Set it to false on a Single-mode group whose selection does work - a filter, a fetch - so that arrowing across it does not fire that work on every keystroke. The navigation only ever selects: a key landing on an item that is already toggled leaves it toggled, and un-toggling stays with Space, Enter and a click.",
        },
        new()
        {
            Name = "ShowSelectionIndicator",
            Type = "bool",
            DefaultValue = "false",
            Description = "Renders a check mark at the start of the toggled buttons.",
        },
        new()
        {
            Name = "Size",
            Type = "BitSize?",
            DefaultValue = "null",
            Description = "The size of ButtonGroup, Possible values: Small | Medium | Large. An explicit value wins over the --bit-ButtonGroup-* size variables (min-height, padding, font size, icon size, badge font size); left unset, the group is medium unless they say otherwise.",
            LinkType = LinkType.Link,
            Href = "#size-enum",
        },
        new()
        {
            Name = "Styles",
            Type = "BitButtonGroupClassStyles?",
            DefaultValue = "null",
            Description = "Custom CSS styles for different parts of the ButtonGroup.",
            LinkType = LinkType.Link,
            Href = "#class-styles",
        },
        new()
        {
            Name = "Toggle",
            Type = "bool",
            DefaultValue = "false",
            Description = "Display ButtonGroup with toggle mode enabled for each button. It is a shorthand of setting the SelectionMode parameter to Single.",
        },
        new()
        {
            Name = "ToggleKey",
            Type = "string?",
            DefaultValue = "null",
            Description = "The key of the toggled item in the Single selection mode. (two-way bound)",
        },
        new()
        {
            Name = "ToggleKeys",
            Type = "IEnumerable<string>?",
            DefaultValue = "null",
            Description = "The keys of the toggled items in the Multiple selection mode. (two-way bound)",
        },
        new()
        {
            Name = "Variant",
            Type = "BitVariant?",
            DefaultValue = "null",
            Description = "The visual variant of the button group.",
            LinkType = LinkType.Link,
            Href = "#variant-enum",
        },
        new()
        {
            Name = "Vertical",
            Type = "bool",
            DefaultValue = "false",
            Description = "Defines whether to render ButtonGroup children vertically."
        },
    ];

    private readonly List<ComponentParameter> componentPublicMembers =
    [
        new()
        {
            Name = "FocusAsync",
            Type = "ValueTask",
            Description = "Gives the keyboard focus to the button that owns the ButtonGroup's tab stop - the toggled one, otherwise the first focusable one - which is the same button a Tab into the group reaches. It does nothing while the group holds no focusable button at all.",
        },
    ];

    private readonly List<ComponentCssVariable> componentCssVariables =
    [
        new()
        {
            Name = "--bit-ButtonGroup-color",
            DefaultValue = "Per Variant: --bit-clr-pri-text (Fill), --bit-clr-pri (Outline, Text)",
            Description = "Text and icon color of a button at rest. The Color parameter wins over it. Shared by the three variants: --bit-ButtonGroup-fill-color, --bit-ButtonGroup-outline-color and --bit-ButtonGroup-text-color are read ahead of it.",
        },
        new()
        {
            Name = "--bit-ButtonGroup-background",
            DefaultValue = "Per Variant: --bit-clr-pri (Fill), transparent (Outline, Text)",
            Description = "Background of a button at rest. The Color parameter wins over it in Fill; the transparent background of Outline and Text is its alone. Shared by the three variants: --bit-ButtonGroup-fill-background, --bit-ButtonGroup-outline-background and --bit-ButtonGroup-text-background are read ahead of it.",
        },
        new()
        {
            Name = "--bit-ButtonGroup-border-color",
            DefaultValue = "--bit-clr-pri (the group; transparent in Text) and --bit-clr-pri-dark (the separators)",
            Description = "Color of the group's outer border and of the separators between its buttons. While the Color is unset it wins over the hover and pressed states, which otherwise repaint the border along with the buttons. The Color parameter wins over it, except over the transparent outer border of Text. Shared by the three variants: --bit-ButtonGroup-fill-border-color, --bit-ButtonGroup-outline-border-color and --bit-ButtonGroup-text-border-color are read ahead of it.",
        },
        new()
        {
            Name = "--bit-ButtonGroup-separator-color",
            DefaultValue = "--bit-ButtonGroup-border-color",
            Description = "Color of the separators between the buttons alone, leaving the group's outer border to the variable above - which is what a segmented control whose dividers are lighter than its outline needs. In the Detached and Wrap layouts every button draws the whole outline itself, so there are no separators of their own there and the border color paints all of it. The Color parameter wins over it. Shared by the three variants: --bit-ButtonGroup-fill-separator-color, --bit-ButtonGroup-outline-separator-color and --bit-ButtonGroup-text-separator-color are read ahead of it.",
        },
        new()
        {
            Name = "--bit-ButtonGroup-hover-color",
            DefaultValue = "--bit-clr-pri-text",
            Description = "Text and icon color while hovered (pointer devices only). The Color parameter wins over it. Shared by the three variants: --bit-ButtonGroup-fill-hover-color, --bit-ButtonGroup-outline-hover-color and --bit-ButtonGroup-text-hover-color are read ahead of it.",
        },
        new()
        {
            Name = "--bit-ButtonGroup-hover-background",
            DefaultValue = "--bit-clr-pri-hover",
            Description = "Background while hovered, and the fallback of the pressed background below. The Color parameter wins over it. Shared by the three variants: --bit-ButtonGroup-fill-hover-background, --bit-ButtonGroup-outline-hover-background and --bit-ButtonGroup-text-hover-background are read ahead of it.",
        },
        new()
        {
            Name = "--bit-ButtonGroup-active-background",
            DefaultValue = "--bit-ButtonGroup-hover-background, then --bit-clr-pri-active",
            Description = "Background while pressed. The Color parameter wins over it. Shared by the three variants: --bit-ButtonGroup-fill-active-background, --bit-ButtonGroup-outline-active-background and --bit-ButtonGroup-text-active-background are read ahead of it.",
        },
        new()
        {
            Name = "--bit-ButtonGroup-fill-color",
            DefaultValue = "--bit-ButtonGroup-color",
            Description = "Text and icon color at rest of the buttons of a Fill button group alone, read ahead of --bit-ButtonGroup-color so a theme can set this variant apart from the other two. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-ButtonGroup-fill-background",
            DefaultValue = "--bit-ButtonGroup-background",
            Description = "Background at rest of the buttons of a Fill button group alone, read ahead of --bit-ButtonGroup-background so a theme can set this variant apart from the other two. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-ButtonGroup-fill-border-color",
            DefaultValue = "--bit-ButtonGroup-border-color",
            Description = "Color of the outer border and of the separators of a Fill button group alone, read ahead of --bit-ButtonGroup-border-color so a theme can set this variant apart from the other two. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-ButtonGroup-fill-separator-color",
            DefaultValue = "--bit-ButtonGroup-separator-color",
            Description = "Color of the separators alone of a Fill button group alone, read ahead of --bit-ButtonGroup-separator-color so a theme can set this variant apart from the other two. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-ButtonGroup-fill-hover-color",
            DefaultValue = "--bit-ButtonGroup-hover-color",
            Description = "Text and icon color while hovered (pointer devices only) of a Fill button group alone, read ahead of --bit-ButtonGroup-hover-color so a theme can set this variant apart from the other two. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-ButtonGroup-fill-hover-background",
            DefaultValue = "--bit-ButtonGroup-hover-background",
            Description = "Background while hovered, and the fallback of the pressed one, of a Fill button group alone, read ahead of --bit-ButtonGroup-hover-background so a theme can set this variant apart from the other two. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-ButtonGroup-fill-active-background",
            DefaultValue = "--bit-ButtonGroup-active-background",
            Description = "Background while pressed of a Fill button group alone, read ahead of --bit-ButtonGroup-active-background so a theme can set this variant apart from the other two. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-ButtonGroup-outline-color",
            DefaultValue = "--bit-ButtonGroup-color",
            Description = "Text and icon color at rest of the buttons of an Outline button group alone, read ahead of --bit-ButtonGroup-color so a theme can set this variant apart from the other two. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-ButtonGroup-outline-background",
            DefaultValue = "--bit-ButtonGroup-background",
            Description = "Background at rest of the buttons of an Outline button group alone, read ahead of --bit-ButtonGroup-background so a theme can set this variant apart from the other two. The Color parameter leaves it alone.",
        },
        new()
        {
            Name = "--bit-ButtonGroup-outline-border-color",
            DefaultValue = "--bit-ButtonGroup-border-color",
            Description = "Color of the outer border and of the separators of an Outline button group alone, read ahead of --bit-ButtonGroup-border-color so a theme can set this variant apart from the other two. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-ButtonGroup-outline-separator-color",
            DefaultValue = "--bit-ButtonGroup-separator-color",
            Description = "Color of the separators alone of an Outline button group alone, read ahead of --bit-ButtonGroup-separator-color so a theme can set this variant apart from the other two. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-ButtonGroup-outline-hover-color",
            DefaultValue = "--bit-ButtonGroup-hover-color",
            Description = "Text and icon color while hovered (pointer devices only) of an Outline button group alone, read ahead of --bit-ButtonGroup-hover-color so a theme can set this variant apart from the other two. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-ButtonGroup-outline-hover-background",
            DefaultValue = "--bit-ButtonGroup-hover-background",
            Description = "Background while hovered, and the fallback of the pressed one, of an Outline button group alone, read ahead of --bit-ButtonGroup-hover-background so a theme can set this variant apart from the other two. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-ButtonGroup-outline-active-background",
            DefaultValue = "--bit-ButtonGroup-active-background",
            Description = "Background while pressed of an Outline button group alone, read ahead of --bit-ButtonGroup-active-background so a theme can set this variant apart from the other two. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-ButtonGroup-text-color",
            DefaultValue = "--bit-ButtonGroup-color",
            Description = "Text and icon color at rest of the buttons of a Text button group alone, read ahead of --bit-ButtonGroup-color so a theme can set this variant apart from the other two. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-ButtonGroup-text-background",
            DefaultValue = "--bit-ButtonGroup-background",
            Description = "Background at rest of the buttons of a Text button group alone, read ahead of --bit-ButtonGroup-background so a theme can set this variant apart from the other two. The Color parameter leaves it alone.",
        },
        new()
        {
            Name = "--bit-ButtonGroup-text-border-color",
            DefaultValue = "--bit-ButtonGroup-border-color",
            Description = "Color of the outer border and of the separators of a Text button group alone, read ahead of --bit-ButtonGroup-border-color so a theme can set this variant apart from the other two. The Color parameter wins over it on the separators; the transparent outer border is its alone.",
        },
        new()
        {
            Name = "--bit-ButtonGroup-text-separator-color",
            DefaultValue = "--bit-ButtonGroup-separator-color",
            Description = "Color of the separators alone of a Text button group alone, read ahead of --bit-ButtonGroup-separator-color so a theme can set this variant apart from the other two. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-ButtonGroup-text-hover-color",
            DefaultValue = "--bit-ButtonGroup-hover-color",
            Description = "Text and icon color while hovered (pointer devices only) of a Text button group alone, read ahead of --bit-ButtonGroup-hover-color so a theme can set this variant apart from the other two. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-ButtonGroup-text-hover-background",
            DefaultValue = "--bit-ButtonGroup-hover-background",
            Description = "Background while hovered, and the fallback of the pressed one, of a Text button group alone, read ahead of --bit-ButtonGroup-hover-background so a theme can set this variant apart from the other two. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-ButtonGroup-text-active-background",
            DefaultValue = "--bit-ButtonGroup-active-background",
            Description = "Background while pressed of a Text button group alone, read ahead of --bit-ButtonGroup-active-background so a theme can set this variant apart from the other two. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-ButtonGroup-selected-color",
            DefaultValue = "--bit-clr-pri-text",
            Description = "Text and icon color of a toggled button, which the check mark of ShowSelectionIndicator follows. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-ButtonGroup-selected-background",
            DefaultValue = "--bit-clr-pri-dark",
            Description = "Background and border of a toggled button - the whole of what marks a button as selected, so a group that has to read differently when selected is re-skinned here. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-ButtonGroup-selected-hover-background",
            DefaultValue = "--bit-clr-pri-dark-hover",
            Description = "Background and border of a toggled button while hovered or pressed. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-ButtonGroup-selected-border-color",
            DefaultValue = "--bit-ButtonGroup-selected-background",
            Description = "Border of a toggled button, for a selection whose outline is not its background: the two are one declaration otherwise, so tinting the background takes the outline down with it. A color set here is kept while the button is hovered and pressed. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-ButtonGroup-disabled-color",
            DefaultValue = "--bit-clr-pri-dis-text",
            Description = "Text and icon color of a disabled button, and of a group disabled as a whole. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-ButtonGroup-disabled-background",
            DefaultValue = "Per Variant: --bit-clr-pri-dis (Fill), transparent (Outline, Text)",
            Description = "Background of a disabled button. The Color parameter wins over it in Fill; the transparent background of Outline and Text is its alone. Shared by the three variants: --bit-ButtonGroup-fill-disabled-background, --bit-ButtonGroup-outline-disabled-background and --bit-ButtonGroup-text-disabled-background are read ahead of it.",
        },
        new()
        {
            Name = "--bit-ButtonGroup-disabled-border-color",
            DefaultValue = "--bit-clr-pri-dis",
            Description = "Border and separators of a disabled group. The Color parameter wins over it, except over the transparent outer border of Text. Shared by the three variants: --bit-ButtonGroup-fill-disabled-border-color, --bit-ButtonGroup-outline-disabled-border-color and --bit-ButtonGroup-text-disabled-border-color are read ahead of it.",
        },
        new()
        {
            Name = "--bit-ButtonGroup-fill-disabled-background",
            DefaultValue = "--bit-ButtonGroup-disabled-background",
            Description = "Background of a disabled button of a Fill button group alone, read ahead of --bit-ButtonGroup-disabled-background so a theme can set this variant apart from the other two. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-ButtonGroup-fill-disabled-border-color",
            DefaultValue = "--bit-ButtonGroup-disabled-border-color",
            Description = "Border and separators when disabled of a Fill button group alone, read ahead of --bit-ButtonGroup-disabled-border-color so a theme can set this variant apart from the other two. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-ButtonGroup-outline-disabled-background",
            DefaultValue = "--bit-ButtonGroup-disabled-background",
            Description = "Background of a disabled button of an Outline button group alone, read ahead of --bit-ButtonGroup-disabled-background so a theme can set this variant apart from the other two. The Color parameter leaves it alone.",
        },
        new()
        {
            Name = "--bit-ButtonGroup-outline-disabled-border-color",
            DefaultValue = "--bit-ButtonGroup-disabled-border-color",
            Description = "Border and separators when disabled of an Outline button group alone, read ahead of --bit-ButtonGroup-disabled-border-color so a theme can set this variant apart from the other two. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-ButtonGroup-text-disabled-background",
            DefaultValue = "--bit-ButtonGroup-disabled-background",
            Description = "Background of a disabled button of a Text button group alone, read ahead of --bit-ButtonGroup-disabled-background so a theme can set this variant apart from the other two. The Color parameter leaves it alone.",
        },
        new()
        {
            Name = "--bit-ButtonGroup-text-disabled-border-color",
            DefaultValue = "--bit-ButtonGroup-disabled-border-color",
            Description = "Border and separators when disabled of a Text button group alone, read ahead of --bit-ButtonGroup-disabled-border-color so a theme can set this variant apart from the other two. The Color parameter wins over it on a disabled button; the transparent outer border of a disabled group is its alone.",
        },
        new()
        {
            Name = "--bit-ButtonGroup-focus-color",
            DefaultValue = "Per Variant: --bit-clr-pri-text (Fill, and a toggled button), --bit-clr-pri (Outline, Text)",
            Description = "Color of the keyboard focus indicator, which is drawn inside the focused button so the group's rounded corners never clip it - or as the library's outset focus ring when Detached, where nothing is clipped. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-ButtonGroup-radius",
            DefaultValue = "--bit-shp-radius-button",
            Description = "Outer corner radius of the group, or of every button when Detached. The Rounded parameter wins over it.",
        },
        new()
        {
            Name = "--bit-ButtonGroup-border-width",
            DefaultValue = "--bit-shp-brd-width",
            Description = "Width of the group's outer border and of the separators between its buttons. Set it to 0 for a group whose buttons are told apart by their background alone.",
        },
        new()
        {
            Name = "--bit-ButtonGroup-min-height",
            DefaultValue = "--bit-siz-ctrl-md",
            Description = "Smallest height of a row of buttons, the group's own border included, which is what lines a group up with the other controls of its size, and of each button of a Vertical group. It is a floor, not a height: a wrapped label still grows the button. The Size parameter wins over it.",
        },
        new()
        {
            Name = "--bit-ButtonGroup-padding",
            DefaultValue = "--bit-siz-ctrl-pad-y-md --bit-siz-ctrl-pad-x-md",
            Description = "Padding of a button. The Size parameter wins over it.",
        },
        new()
        {
            Name = "--bit-ButtonGroup-font-size",
            DefaultValue = "--bit-tpg-fs-sm",
            Description = "Text size of a button. The Size parameter wins over it.",
        },
        new()
        {
            Name = "--bit-ButtonGroup-font-weight",
            DefaultValue = "--bit-tpg-font-weight",
            Description = "Text weight of a button.",
        },
        new()
        {
            Name = "--bit-ButtonGroup-icon-size",
            DefaultValue = "--bit-siz-icon-md",
            Description = "Size of the icon, the loading spinner and the selection indicator, which share one slot so a spinner replacing an icon moves nothing around it. The Size parameter wins over it.",
        },
        new()
        {
            Name = "--bit-ButtonGroup-content-gap",
            DefaultValue = "spacing(1)",
            Description = "Room between the icon, the text and the badge inside a button.",
        },
        new()
        {
            Name = "--bit-ButtonGroup-gap",
            DefaultValue = "spacing(1)",
            Description = "Room between the buttons in the Detached mode. The Gap parameter sets this same variable on one instance.",
        },
        new()
        {
            Name = "--bit-ButtonGroup-badge-color",
            DefaultValue = "The button's own text color",
            Description = "Text color of a button's badge.",
        },
        new()
        {
            Name = "--bit-ButtonGroup-badge-font-size",
            DefaultValue = "--bit-tpg-fs-xs",
            Description = "Text size of a button's badge, one ramp step below the button's own text. The Size parameter wins over it.",
        },
        new()
        {
            Name = "--bit-ButtonGroup-badge-background",
            DefaultValue = "transparent",
            Description = "Background of a button's badge. By default the badge is a ring of its text color on the button's own background, so it stays as legible as the label on every variant.",
        },
    ];

    private readonly List<ComponentSubClass> componentSubClasses =
    [
        new()
        {
            Id = "button-group-item",
            Title = "BitButtonGroupItem",
            Parameters =
            [
               new()
               {
                   Name = "AriaLabel",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "The accessible label of the item, rendered as the aria-label attribute. Required for icon-only items, and strongly recommended in toggle mode when OnText/OffText are used, so that the accessible name of the item stays the same while its toggle state changes.",
               },
               new()
               {
                   Name = "Badge",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "The content of the badge rendered at the end of the item, usually a short count.",
               },
               new()
               {
                   Name = "Class",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "The custom CSS classes of the item.",
               },
               new()
               {
                   Name = "Href",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "The url of the link rendered by the item. If provided, the item renders as an anchor tag instead of a button.",
               },
               new()
               {
                   Name = "Icon",
                   Type = "BitIconInfo?",
                   DefaultValue = "null",
                   Description = "The icon to render next to the item text. Takes precedence over IconName.",
                   LinkType = LinkType.Link,
                   Href = "#bit-icon-info",
               },
               new()
               {
                   Name = "IconName",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Name of an icon to render next to the item text.",
               },
               new()
               {
                   Name = "IsDisabled",
                   Type = "bool",
                   DefaultValue = "false",
                   Description = "Whether or not the item is disabled.",
               },
               new()
               {
                   Name = "IsLoading",
                   Type = "bool",
                   DefaultValue = "false",
                   Description = "Whether or not the item is in the loading state, which replaces its icon with a spinner and blocks its click.",
               },
               new()
               {
                   Name = "Key",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "A unique value to use as a Key of the item.",
               },
               new()
               {
                   Name = "OffIcon",
                   Type = "BitIconInfo?",
                   DefaultValue = "null",
                   Description = "The icon of the item when it is not checked in toggle mode. Takes precedence over OffIconName.",
                   LinkType = LinkType.Link,
                   Href = "#bit-icon-info",
               },
               new()
               {
                   Name = "OffIconName",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "The icon of the item when it is not checked in toggle mode.",
               },
               new()
               {
                   Name = "OffText",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "The text of the item when it is not checked in toggle mode.",
               },
               new()
               {
                   Name = "OffTitle",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "The title of the item when it is not checked in toggle mode.",
               },
               new()
               {
                   Name = "OnIcon",
                   Type = "BitIconInfo?",
                   DefaultValue = "null",
                   Description = "The icon of the item when it is checked in toggle mode. Takes precedence over OnIconName.",
                   LinkType = LinkType.Link,
                   Href = "#bit-icon-info",
               },
               new()
               {
                   Name = "OnIconName",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "The icon of the item when it is checked in toggle mode.",
               },
               new()
               {
                   Name = "OnText",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "The text of the item when it is checked in toggle mode.",
               },
               new()
               {
                   Name = "OnTitle",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "The title of the item when it is checked in toggle mode.",
               },
               new()
               {
                   Name = "OnClick",
                   Type = "EventCallback",
                   DefaultValue = "",
                   Description = "Click event handler of the item.",
               },
               new()
               {
                   Name = "ReversedIcon",
                   Type = "bool",
                   DefaultValue = "false",
                   Description = "Reverses the positions of the icon and the main content of the item.",
               },
               new()
               {
                   Name = "Rel",
                   Type = "BitLinkRels?",
                   DefaultValue = "null",
                   Description = "The rel attribute of the link when the item renders as an anchor (by providing the Href property). When Target is _blank and no opener-related rel is given, noopener is added automatically.",
                   LinkType = LinkType.Link,
                   Href = "#link-rels-enum",
               },
               new()
               {
                   Name = "Style",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "The custom value for the style attribute of the item.",
               },
               new()
               {
                   Name = "Target",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "The target attribute of the link when the item renders as an anchor (by providing the Href property).",
               },
               new()
               {
                   Name = "Template",
                   Type = "RenderFragment<BitButtonGroupItem>?",
                   DefaultValue = "null",
                   Description = "The custom template for the item.",
               },
               new()
               {
                   Name = "Text",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Text to render in the item.",
               },
               new()
               {
                   Name = "Title",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Title to render in the item.",
               },
               new()
               {
                   Name = "IsToggled",
                   Type = "bool",
                   DefaultValue = "false",
                   Description = "Determines if the item is toggled. This property's value is assigned by the component.",
               }
            ]
        },
        new()
        {
            Id = "button-group-option",
            Title = "BitButtonGroupOption",
            Parameters =
            [
               new()
               {
                   Name = "AriaLabel",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "The accessible label of the option, rendered as the aria-label attribute. Required for icon-only options, and strongly recommended in toggle mode when OnText/OffText are used, so that the accessible name of the option stays the same while its toggle state changes.",
               },
               new()
               {
                   Name = "Badge",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "The content of the badge rendered at the end of the option, usually a short count.",
               },
               new()
               {
                   Name = "Class",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "The custom CSS classes of the option.",
               },
               new()
               {
                   Name = "Href",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "The url of the link rendered by the option. If provided, the option renders as an anchor tag instead of a button.",
               },
               new()
               {
                   Name = "Icon",
                   Type = "BitIconInfo?",
                   DefaultValue = "null",
                   Description = "The icon to render next to the option text. Takes precedence over IconName.",
                   LinkType = LinkType.Link,
                   Href = "#bit-icon-info",
               },
               new()
               {
                   Name = "IconName",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Name of an icon to render next to the option text.",
               },
               new()
               {
                   Name = "IsDisabled",
                   Type = "bool",
                   DefaultValue = "false",
                   Description = "Whether or not the option is disabled.",
               },
               new()
               {
                   Name = "IsLoading",
                   Type = "bool",
                   DefaultValue = "false",
                   Description = "Whether or not the option is in the loading state, which replaces its icon with a spinner and blocks its click.",
               },
               new()
               {
                   Name = "Key",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "A unique value to use as a key of the option.",
               },
               new()
               {
                   Name = "OffIcon",
                   Type = "BitIconInfo?",
                   DefaultValue = "null",
                   Description = "The icon of the option when it is not checked in toggle mode. Takes precedence over OffIconName.",
                   LinkType = LinkType.Link,
                   Href = "#bit-icon-info",
               },
               new()
               {
                   Name = "OffIconName",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "The icon of the option when it is not checked in toggle mode.",
               },
               new()
               {
                   Name = "OffText",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "The text of the option when it is not checked in toggle mode.",
               },
               new()
               {
                   Name = "OffTitle",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "The title of the option when it is not checked in toggle mode.",
               },
               new()
               {
                   Name = "OnIcon",
                   Type = "BitIconInfo?",
                   DefaultValue = "null",
                   Description = "The icon of the option when it is checked in toggle mode. Takes precedence over OnIconName.",
                   LinkType = LinkType.Link,
                   Href = "#bit-icon-info",
               },
               new()
               {
                   Name = "OnIconName",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "The icon of the option when it is checked in toggle mode.",
               },
               new()
               {
                   Name = "OnText",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "The text of the option when it is checked in toggle mode.",
               },
               new()
               {
                   Name = "OnTitle",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "The title of the option when it is checked in toggle mode.",
               },
               new()
               {
                   Name = "OnClick",
                   Type = "EventCallback",
                   DefaultValue = "",
                   Description = "Click event handler of the option.",
               },
               new()
               {
                   Name = "ReversedIcon",
                   Type = "bool",
                   DefaultValue = "false",
                   Description = "Reverses the positions of the icon and the main content of the option.",
               },
               new()
               {
                   Name = "Rel",
                   Type = "BitLinkRels?",
                   DefaultValue = "null",
                   Description = "The rel attribute of the link when the option renders as an anchor (by providing the Href parameter). When Target is _blank and no opener-related rel is given, noopener is added automatically.",
                   LinkType = LinkType.Link,
                   Href = "#link-rels-enum",
               },
               new()
               {
                   Name = "Style",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "The custom value for the style attribute of the option.",
               },
               new()
               {
                   Name = "Target",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "The target attribute of the link when the option renders as an anchor (by providing the Href parameter).",
               },
               new()
               {
                   Name = "Template",
                   Type = "RenderFragment<BitButtonGroupOption>?",
                   DefaultValue = "null",
                   Description = "The custom template for the option.",
               },
               new()
               {
                   Name = "Text",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Text to render in the option.",
               },
               new()
               {
                   Name = "Title",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Title to render in the option.",
               },
               new()
               {
                   Name = "IsToggled",
                   Type = "bool",
                   DefaultValue = "false",
                   Description = "Determines if the option is toggled. This property's value is assigned by the component.",
               }
            ]
        },
        new()
        {
            Id = "class-styles",
            Title = "BitButtonGroupClassStyles",
            Parameters =
            [
               new()
               {
                   Name = "Root",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the root element of the BitButtonGroup.",
               },
               new()
               {
                   Name = "Button",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the internal button of the BitButtonGroup.",
               },
               new()
               {
                   Name = "Badge",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the badge of the buttons of the BitButtonGroup.",
               },
               new()
               {
                   Name = "Icon",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the icon of the BitButtonGroup."
               },
               new()
               {
                   Name = "SelectionIndicator",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the selection indicator (check mark) of the toggled buttons of the BitButtonGroup.",
               },
               new()
               {
                   Name = "Spinner",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the loading spinner of the buttons of the BitButtonGroup.",
               },
               new()
               {
                   Name = "Text",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the text of the BitButtonGroup."
               },
               new()
               {
                   Name = "ToggledButton",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the button when in toggle mode of the BitButtonGroup.",
               },
            ],
        },
        new()
        {
            Id = "name-selectors",
            Title = "BitButtonGroupNameSelectors",
            Parameters =
            [
                new()
                {
                    Name = "AriaLabel",
                    Type = "BitNameSelectorPair<TItem, string?>",
                    DefaultValue = "new(nameof(BitButtonGroupItem.AriaLabel))",
                    Description = "AriaLabel field name and selector of the custom input class.",
                    LinkType = LinkType.Link,
                    Href = "#name-selector-pair",
                },
                new()
                {
                    Name = "Badge",
                    Type = "BitNameSelectorPair<TItem, string?>",
                    DefaultValue = "new(nameof(BitButtonGroupItem.Badge))",
                    Description = "Badge field name and selector of the custom input class.",
                    LinkType = LinkType.Link,
                    Href = "#name-selector-pair",
                },
                new()
                {
                    Name = "Class",
                    Type = "BitNameSelectorPair<TItem, string?>",
                    DefaultValue = "new(nameof(BitButtonGroupItem.Class))",
                    Description = "The CSS Class field name and selector of the custom input class.",
                    LinkType = LinkType.Link,
                    Href = "#name-selector-pair",
                },
                new()
                {
                    Name = "Href",
                    Type = "BitNameSelectorPair<TItem, string?>",
                    DefaultValue = "new(nameof(BitButtonGroupItem.Href))",
                    Description = "Href field name and selector of the custom input class.",
                    LinkType = LinkType.Link,
                    Href = "#name-selector-pair",
                },
                new()
                {
                    Name = "Icon",
                    Type = "BitNameSelectorPair<TItem, BitIconInfo?>",
                    DefaultValue = "new(nameof(BitButtonGroupItem.Icon))",
                    Description = "Icon field name and selector of the custom input class.",
                    LinkType = LinkType.Link,
                    Href = "#name-selector-pair",
                },
                new()
                {
                    Name = "IconName",
                    Type = "BitNameSelectorPair<TItem, string?>",
                    DefaultValue = "new(nameof(BitButtonGroupItem.IconName))",
                    Description = "IconName field name and selector of the custom input class.",
                    LinkType = LinkType.Link,
                    Href = "#name-selector-pair",
                },
                new()
                {
                    Name = "IsDisabled",
                    Type = "BitNameSelectorPair<TItem, bool>",
                    DefaultValue = "new(nameof(BitButtonGroupItem.IsDisabled))",
                    Description = "IsDisabled field name and selector of the custom input class.",
                    LinkType = LinkType.Link,
                    Href = "#name-selector-pair",
                },
                new()
                {
                    Name = "IsLoading",
                    Type = "BitNameSelectorPair<TItem, bool>",
                    DefaultValue = "new(nameof(BitButtonGroupItem.IsLoading))",
                    Description = "IsLoading field name and selector of the custom input class.",
                    LinkType = LinkType.Link,
                    Href = "#name-selector-pair",
                },
                new()
                {
                    Name = "Key",
                    Type = "BitNameSelectorPair<TItem, string?>",
                    DefaultValue = "new(nameof(BitButtonGroupItem.Key))",
                    Description = "Key field name and selector of the custom input class.",
                    LinkType = LinkType.Link,
                    Href = "#name-selector-pair",
                },
                new()
                {
                    Name = "OffIcon",
                    Type = "BitNameSelectorPair<TItem, BitIconInfo?>",
                    DefaultValue = "new(nameof(BitButtonGroupItem.OffIcon))",
                    Description = "OffIcon field name and selector of the custom input class.",
                    LinkType = LinkType.Link,
                    Href = "#name-selector-pair",
                },
                new()
                {
                    Name = "OffIconName",
                    Type = "BitNameSelectorPair<TItem, string?>",
                    DefaultValue = "new(nameof(BitButtonGroupItem.OffIconName))",
                    Description = "OffIconName field name and selector of the custom input class.",
                    LinkType = LinkType.Link,
                    Href = "#name-selector-pair",
                },
                new()
                {
                    Name = "OffText",
                    Type = "BitNameSelectorPair<TItem, string?>",
                    DefaultValue = "new(nameof(BitButtonGroupItem.OffText))",
                    Description = "OffText field name and selector of the custom input class.",
                    LinkType = LinkType.Link,
                    Href = "#name-selector-pair",
                },
                new()
                {
                    Name = "OffTitle",
                    Type = "BitNameSelectorPair<TItem, string?>",
                    DefaultValue = "new(nameof(BitButtonGroupItem.OffTitle))",
                    Description = "OffTitle field name and selector of the custom input class.",
                    LinkType = LinkType.Link,
                    Href = "#name-selector-pair",
                },
                new()
                {
                    Name = "OnIcon",
                    Type = "BitNameSelectorPair<TItem, BitIconInfo?>",
                    DefaultValue = "new(nameof(BitButtonGroupItem.OnIcon))",
                    Description = "OnIcon field name and selector of the custom input class.",
                    LinkType = LinkType.Link,
                    Href = "#name-selector-pair",
                },
                new()
                {
                    Name = "OnIconName",
                    Type = "BitNameSelectorPair<TItem, string?>",
                    DefaultValue = "new(nameof(BitButtonGroupItem.OnIconName))",
                    Description = "OnIconName field name and selector of the custom input class.",
                    LinkType = LinkType.Link,
                    Href = "#name-selector-pair",
                },
                new()
                {
                    Name = "OnText",
                    Type = "BitNameSelectorPair<TItem, string?>",
                    DefaultValue = "new(nameof(BitButtonGroupItem.OnText))",
                    Description = "OnText field name and selector of the custom input class.",
                    LinkType = LinkType.Link,
                    Href = "#name-selector-pair",
                },
                new()
                {
                    Name = "OnTitle",
                    Type = "BitNameSelectorPair<TItem, string?>",
                    DefaultValue = "new(nameof(BitButtonGroupItem.OnTitle))",
                    Description = "OnTitle field name and selector of the custom input class.",
                    LinkType = LinkType.Link,
                    Href = "#name-selector-pair",
                },
                new()
                {
                    Name = "OnClick",
                    Type = "BitNameSelectorPair<TItem, Action<TItem>?>",
                    DefaultValue = "new(nameof(BitButtonGroupItem.OnClick))",
                    Description = "OnClick field name and selector of the custom input class.",
                    LinkType = LinkType.Link,
                    Href = "#name-selector-pair",
                },
                new()
                {
                    Name = "ReversedIcon",
                    Type = "BitNameSelectorPair<TItem, bool>",
                    DefaultValue = "new(nameof(BitButtonGroupItem.ReversedIcon))",
                    Description = "ReversedIcon field name and selector of the custom input class.",
                    LinkType = LinkType.Link,
                    Href = "#name-selector-pair",
                },
                new()
                {
                    Name = "Rel",
                    Type = "BitNameSelectorPair<TItem, BitLinkRels?>",
                    DefaultValue = "new(nameof(BitButtonGroupItem.Rel))",
                    Description = "Rel field name and selector of the custom input class.",
                    LinkType = LinkType.Link,
                    Href = "#name-selector-pair",
                },
                new()
                {
                    Name = "Style",
                    Type = "BitNameSelectorPair<TItem, string?>",
                    DefaultValue = "new(nameof(BitButtonGroupItem.Style))",
                    Description = "Style field name and selector of the custom input class.",
                    LinkType = LinkType.Link,
                    Href = "#name-selector-pair",
                },
                new()
                {
                    Name = "Target",
                    Type = "BitNameSelectorPair<TItem, string?>",
                    DefaultValue = "new(nameof(BitButtonGroupItem.Target))",
                    Description = "Target field name and selector of the custom input class.",
                    LinkType = LinkType.Link,
                    Href = "#name-selector-pair",
                },
                new()
                {
                    Name = "Template",
                    Type = "BitNameSelectorPair<TItem, RenderFragment?>",
                    DefaultValue = "new(nameof(BitButtonGroupItem.Template))",
                    Description = "Template field name and selector of the custom input class.",
                    LinkType = LinkType.Link,
                    Href = "#name-selector-pair",
                },
                new()
                {
                    Name = "Text",
                    Type = "BitNameSelectorPair<TItem, string?>",
                    DefaultValue = "new(nameof(BitButtonGroupItem.Text))",
                    Description = "Text field name and selector of the custom input class.",
                    LinkType = LinkType.Link,
                    Href = "#name-selector-pair",
                },
                new()
                {
                    Name = "Title",
                    Type = "BitNameSelectorPair<TItem, string?>",
                    DefaultValue = "new(nameof(BitButtonGroupItem.Title))",
                    Description = "Title field name and selector of the custom input class.",
                    LinkType = LinkType.Link,
                    Href = "#name-selector-pair",
                },
                new()
                {
                    Name = "IsToggled",
                    Type = "BitNameSelectorPair<TItem, bool>",
                    DefaultValue = "new(nameof(BitButtonGroupItem.IsToggled))",
                    Description = "IsToggled field name and selector of the custom input class. This property's value is assigned by the component.",
                    LinkType = LinkType.Link,
                    Href = "#name-selector-pair",
                }
            ]
        },
        new()
        {
            Id = "name-selector-pair",
            Title = "BitNameSelectorPair",
            Parameters =
            [
               new()
               {
                   Name = "Name",
                   Type = "string",
                   Description = "Custom class property name."
               },
               new()
               {
                   Name = "Selector",
                   Type = "Func<TItem, TProp?>?",
                   Description = "Custom class property selector."
               }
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
        },
    ];

    private readonly List<ComponentSubEnum> componentSubEnums =
    [
        DemoSharedEnums.BitVariant(),
        DemoSharedEnums.BitSelectionMode(),
        new()
        {
            Id = "overflow-enum",
            Name = "BitButtonGroupOverflow",
            Description = "Determines how a BitButtonGroup behaves when its items do not fit in the available space.",
            Items =
            [
                new()
                {
                    Name= "Clip",
                    Description="The items are kept on a single line and the overflowing part is clipped. A detached group lets it spill out instead, since it clips nothing at all - which is what keeps the focus ring of its buttons whole.",
                    Value="0",
                },
                new()
                {
                    Name= "Wrap",
                    Description="The items wrap onto multiple lines.",
                    Value="1",
                },
                new()
                {
                    Name= "Scroll",
                    Description="The items are kept on a single line and the group becomes scrollable along the axis it is laid out on - sideways, or down a vertical group - without rendering a scrollbar. It can still be scrolled by swiping, by the wheel - ordinary wheel input down a vertical group, shift+wheel across a horizontal one - and through the arrow keys, which bring the button they focus into view.",
                    Value="2",
                },
                new()
                {
                    Name= "Scrollbar",
                    Description="The same, with a visible scrollbar. The scrollbar is laid out inside the border of the group, so the group grows by the room it takes on the edge it sits on.",
                    Value="3",
                }
            ]
        },
        DemoSharedEnums.BitColor(),
        DemoSharedEnums.BitLinkRels(),
        DemoSharedEnums.BitSize()
    ];
}
