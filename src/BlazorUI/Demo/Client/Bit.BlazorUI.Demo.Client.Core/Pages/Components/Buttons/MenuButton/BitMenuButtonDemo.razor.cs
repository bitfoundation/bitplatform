namespace Bit.BlazorUI.Demo.Client.Core.Pages.Components.Buttons.MenuButton;

public partial class BitMenuButtonDemo
{
    [CascadingParameter(Name = nameof(RenderForMcpClient))] public bool RenderForMcpClient { get; set; }

    private readonly List<ComponentParameter> componentParameters =
    [
        new()
        {
            Name = "AriaDescription",
            Type = "string?",
            DefaultValue = "null",
            Description = "Detailed description of the menu button for the benefit of screen readers."
        },
        new()
        {
            Name = "AriaHidden",
            Type = "bool",
            DefaultValue = "false",
            Description = "If true, add an aria-hidden attribute instructing screen readers to ignore the menu button."
        },
        new()
        {
            Name = "AutoFocus",
            Type = "bool",
            DefaultValue = "false",
            Description = "If true, the header button automatically receives focus when the page renders. It is dropped on a menu button hidden from assistive technologies, and on a disabled one that is not kept focusable.",
        },
        new()
        {
            Name = "AutoLoading",
            Type = "bool",
            DefaultValue = "false",
            Description = "Enters the loading state automatically while awaiting OnClick and ignores further clicks of the header button until it returns. Meant for the main half of a split menu button, whose chevron keeps opening the menu while the command runs.",
        },
        new()
        {
            Name = "Background",
            Type = "BitColorKind?",
            DefaultValue = "null",
            Description = "The background color kind of the callout. An explicit value wins over --bit-MenuButton-callout-background; left unset, the callout takes the primary background unless it says otherwise.",
            LinkType = LinkType.Link,
            Href = "#color-kind-enum",
        },
        new()
        {
            Name = "ButtonType",
            Type = "BitButtonType?",
            DefaultValue = "null",
            Description = "The value of the type attribute of the items, and of the main half of a split menu button when it is set. Left unset, the items are submit buttons inside an EditForm and plain buttons elsewhere; a submit or reset item acts on the form the menu button sits in, although its open menu is moved out of it to the body.",
            LinkType = LinkType.Link,
            Href = "#button-type-enum"
        },
        new()
        {
            Name = "CheckIcon",
            Type = "BitIconInfo?",
            DefaultValue = "null",
            Description = "The icon of the check mark shown on a checked item, from an external icon library. Takes precedence over CheckIconName.",
            LinkType = LinkType.Link,
            Href = "#bit-icon-info",
        },
        new()
        {
            Name = "CheckIconName",
            Type = "string?",
            DefaultValue = "null",
            Description = "The name of the icon of the check mark shown on a checked item. Defaults to the Accept icon.",
        },
        new()
        {
            Name = "ChevronDownAriaLabel",
            Type = "string?",
            DefaultValue = "\"More options\"",
            Description = "The aria-label of the chevron down button of the split menu button. The chevron carries no text of its own, so without a name it reaches a screen reader as an unlabelled button.",
        },
        new()
        {
            Name = "ChevronDownIcon",
            Type = "BitIconInfo?",
            DefaultValue = "null",
            Description = "The icon for the chevron down part of the menu button.",
            LinkType = LinkType.Link,
            Href = "#bit-icon-info",
        },
        new()
        {
            Name = "ChevronDownIconName",
            Type = "string?",
            DefaultValue = "null",
            Description = "The icon name of the chevron down part of the menu button.",
        },
        new()
        {
            Name = "ChevronDownTitle",
            Type = "string?",
            DefaultValue = "null",
            Description = "The tooltip to show when the mouse is placed on the chevron down button of the split menu button.",
        },
        new()
        {
            Name = "ChildContent",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "The content of the menu button, that are BitMenuButtonOption components.",
        },
        new()
        {
            Name = "Classes",
            Type = "BitMenuButtonClassStyles?",
            DefaultValue = "null",
            Description = "Custom CSS classes for different parts of the menu button.",
            LinkType = LinkType.Link,
            Href = "#class-styles",
        },
        new()
        {
            Name = "CloseOnItemClick",
            Type = "bool",
            DefaultValue = "true",
            Description = "Closes the callout when an item is clicked. Turn it off for a menu of checkable items, so several can be toggled without reopening it.",
        },
        new()
        {
            Name = "Color",
            Type = "BitColor?",
            DefaultValue = "null",
            Description = "The general color of the menu button. An explicit value wins over the --bit-MenuButton-* color variables, the toggled ones and the item focus and check mark colors included; left unset, the menu button is primary unless they say otherwise.",
            LinkType = LinkType.Link,
            Href = "#color-enum",
        },
        new()
        {
            Name = "DefaultSelectedItem",
            Type = "TItem?",
            DefaultValue = "null",
            Description = "Default value of the SelectedItem."
        },
        new()
        {
            Name = "DefaultToggled",
            Type = "bool?",
            DefaultValue = "null",
            Description = "Default value of the Toggled parameter in toggle mode.",
        },
        new()
        {
            Name = "DisabledInteractive",
            Type = "bool",
            DefaultValue = "false",
            Description = "Keeps a disabled menu button, and the disabled items of any menu button, focusable: the state is conveyed with the aria-disabled attribute instead of the native disabled one, so they stay reachable and are announced as unavailable rather than silently skipped. Their actions stay suppressed either way.",
        },
        new()
        {
            Name = "DropDirection",
            Type = "BitDropDirection",
            DefaultValue = "BitDropDirection.TopAndBottom",
            Description = "Determines the allowed drop directions of the callout.",
            LinkType = LinkType.Link,
            Href = "#drop-direction-enum",
        },
        new()
        {
            Name = "FormId",
            Type = "string?",
            DefaultValue = "null",
            Description = "The id of the form element the menu button is associated with, rendered as the form attribute of the header button and of the items. It lets a submit or reset command sit outside of its form.",
        },
        new()
        {
            Name = "FullWidth",
            Type = "bool",
            DefaultValue = "false",
            Description = "Expands the menu button width to 100% of the available width.",
        },
        new()
        {
            Name = "HeaderTemplate",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "The content inside the header of menu button can be customized.",
        },
        new()
        {
            Name = "HoverCloseDelay",
            Type = "int",
            DefaultValue = "150",
            Description = "The delay in milliseconds before the menu closes once the pointer leaves the menu button and its menus in the OpenOnHover mode. It bridges the gap between the button and the menu, and between the menu and a submenu, so moving the pointer from one to the other does not close what the pointer is on its way to.",
        },
        new()
        {
            Name = "HoverOpenDelay",
            Type = "int",
            DefaultValue = "0",
            Description = "The delay in milliseconds before the menu opens once the pointer enters the menu button in the OpenOnHover mode, so that passing over the button on the way somewhere else does not open it.",
        },
        new()
        {
            Name = "Icon",
            Type = "BitIconInfo?",
            DefaultValue = "null",
            Description = "The icon to display using custom CSS classes for external icon libraries. Takes precedence over IconName when both are set.",
            LinkType = LinkType.Link,
            Href = "#bit-icon-info",
        },
        new()
        {
            Name = "IconName",
            Type = "string?",
            DefaultValue = "null",
            Description = "The icon from built-in Fluent UI icons to show inside the header of menu button.",
        },
        new()
        {
            Name = "IconOnly",
            Type = "bool",
            DefaultValue = "false",
            Description = "Renders the header button as its icon alone: the text and the chevron beside it are dropped and the button becomes a square of the control's own height - the overflow trigger of a toolbar or a row. It then has no text to be named by, so give it an AriaLabel. In split mode only the main half is squared up, since the chevron half is the only way into the menu.",
        },
        new()
        {
            Name = "IsOpen",
            Type = "bool",
            DefaultValue = "false",
            Description = "Determines the opening state of the callout.",
        },
        new()
        {
            Name = "Items",
            Type = "IEnumerable<TItem>",
            DefaultValue = "new List<TItem>()",
            Description = "List of items to show in the menu button.",
            LinkType = LinkType.Link,
            Href = "#menu-button-item"
        },
        new()
        {
            Name = "ItemTemplate",
            Type = "RenderFragment<TItem?>?",
            DefaultValue = "null",
            Description = "The custom template content to render each item.",
        },
        new()
        {
            Name = "Loading",
            Type = "bool",
            DefaultValue = "false",
            Description = "Determines whether the menu button is in the loading state. It replaces the default icon of the header button with a spinner and ignores its click; in split mode the chevron still opens the menu.",
        },
        new()
        {
            Name = "LoadingDelay",
            Type = "int",
            DefaultValue = "0",
            Description = "The delay in milliseconds before the spinner appears after the menu button enters the loading state, which keeps a fast operation from flashing one. The click guard applies immediately regardless.",
        },
        new()
        {
            Name = "LoadingLabel",
            Type = "string?",
            DefaultValue = "null",
            Description = "The text to show beside the spinner in the loading state, replacing the text of the header button. It is also announced by screen readers through a status live region.",
        },
        new()
        {
            Name = "LoadingTemplate",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "The custom template that replaces the spinner and the label of the header button while the menu button is in the loading state.",
        },
        new()
        {
            Name = "MaxHeight",
            Type = "string?",
            DefaultValue = "null",
            Description = "The tallest the callout grows before its items start to scroll, as a CSS length. Without one the callout is capped to the room the viewport leaves.",
        },
        new()
        {
            Name = "NameSelectors",
            Type = "BitMenuButtonNameSelectors<TItem>?",
            DefaultValue = "null",
            Description = "Names and selectors of the custom input type properties.",
            LinkType = LinkType.Link,
            Href = "#name-selectors",
        },
        new()
        {
            Name = "NewTabHint",
            Type = "string?",
            DefaultValue = "null",
            Description = "Replaces the visually hidden \"(opens in a new tab)\" an item whose Target is _blank is announced with, e.g. to translate it. An empty value removes it.",
        },
        new()
        {
            Name = "NoIcon",
            Type = "bool",
            DefaultValue = "false",
            Description = "If true, the icon of the header button is hidden.",
        },
        new()
        {
            Name = "NoNewTabHint",
            Type = "bool",
            DefaultValue = "false",
            Description = "Stops the items whose Target is _blank from announcing that they open a new tab - only for where a visible label or heading already says so.",
        },
        new()
        {
            Name = "NoOverlay",
            Type = "bool",
            DefaultValue = "false",
            Description = "Leaves the page its own clicks while the menu is open, by not rendering the overlay that otherwise covers it. A click or a right-click outside of the menu and its button dismisses it; a right-click the page takes for itself (preventDefault) can move a menu opened with OpenAt instead.",
        },
        new()
        {
            Name = "OnChange",
            Type = "EventCallback<TItem>",
            Description = "The callback that is called when the selected item has changed."
        },
        new()
        {
            Name = "OnClick",
            Type = "EventCallback<TItem?>",
            Description = "The callback that is called when the header button is clicked, with the selected item in Sticky mode and null otherwise, and when an item of the menu is activated outside of Sticky mode, with that item."
        },
        new()
        {
            Name = "OnToggleChange",
            Type = "EventCallback<bool>",
            Description = "The callback that is called when the Toggled value changes in toggle mode.",
        },
        new()
        {
            Name = "OpenOnHover",
            Type = "bool",
            DefaultValue = "false",
            Description = "Opens the menu when the pointer enters the menu button and closes it when the pointer leaves both the button and the menu - and any submenu opened from it - which is what a navigation menu is usually expected to do. The button keeps toggling the menu on a click, so the keyboard and the touch screens - where hovering does not exist and this mode turns itself off - are left with a way to reach it. A menu opened by hovering leaves the focus where it is, and Escape closes it wherever the focus is, until an arrow key, Enter or Space on the button, or the keyboard moving the focus into it, hands it to the keyboard. A menu the keyboard holds is left open when the pointer leaves it. No overlay is rendered in this mode, as with NoOverlay.",
        },
        new()
        {
            Name = "Options",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "Alias of the ChildContent.",
        },
        new()
        {
            Name = "RadioIcon",
            Type = "BitIconInfo?",
            DefaultValue = "null",
            Description = "The icon of the bullet shown on a checked single-choice item, using custom CSS classes for external icon libraries. Takes precedence over RadioIconName when both are set.",
        },
        new()
        {
            Name = "RadioIconName",
            Type = "string?",
            DefaultValue = "null",
            Description = "The name of the icon of the bullet shown on a checked single-choice item (one whose RadioGroup is set).",
        },
        new()
        {
            Name = "Reclickable",
            Type = "bool",
            DefaultValue = "false",
            Description = "Enables re-clicking the header button while the menu button is in the loading state. By default its click is ignored, which is what protects against a double submission.",
        },
        new()
        {
            Name = "Responsive",
            Type = "bool",
            DefaultValue = "false",
            Description = "Shows the menu as a sheet that slides up from the bottom edge of the screen on screens narrower than 600px (an action sheet), instead of the callout under the button. The sheet runs the full width of the screen, grows with its items up to the height of the screen, where the items that do not fit scroll (MaxHeight does not cap it), and closes the ways the callout does. A submenu still opens beside its item.",
        },
        new()
        {
            Name = "SelectedItem",
            Type = "TItem?",
            DefaultValue = "null",
            Description = "Determines the current selected item that acts as the header item."
        },
        new()
        {
            Name = "Size",
            Type = "BitSize?",
            DefaultValue = "null",
            Description = "The size of the menu button. An explicit value wins over the --bit-MenuButton-* size variables, the item ones included; left unset, the menu button is medium unless they say otherwise.",
            LinkType = LinkType.Link,
            Href = "#size-enum",
        },
        new()
        {
            Name = "Split",
            Type = "bool",
            DefaultValue = "false",
            Description = "If true, the menu button renders as a split button."
        },
        new()
        {
            Name = "Sticky",
            Type = "bool",
            DefaultValue = "false",
            Description = "If true, the selected item is going to change the header item."
        },
        new()
        {
            Name = "StopPropagation",
            Type = "bool",
            DefaultValue = "false",
            Description = "If true, stops the propagation of the click event of the menu button to the parent elements. Useful when the menu button is placed inside clickable containers like rows or cards.",
        },
        new()
        {
            Name = "Styles",
            Type = "BitMenuButtonClassStyles?",
            DefaultValue = "null",
            Description = "Custom CSS styles for different parts of the menu button.",
            LinkType = LinkType.Link,
            Href = "#class-styles",
        },
        new()
        {
            Name = "SubmenuIcon",
            Type = "BitIconInfo?",
            DefaultValue = "null",
            Description = "The icon of the chevron an item that opens a submenu carries, using custom CSS classes for external icon libraries. Takes precedence over SubmenuIconName when both are set.",
        },
        new()
        {
            Name = "SubmenuIconName",
            Type = "string?",
            DefaultValue = "null",
            Description = "The name of the icon of the chevron an item that opens a submenu carries. It is mirrored in a right-to-left menu, so one icon serves both directions.",
        },
        new()
        {
            Name = "Text",
            Type = "string?",
            DefaultValue = "null",
            Description = "The text to show inside the header of menu button."
        },
        new()
        {
            Name = "Title",
            Type = "string?",
            DefaultValue = "null",
            Description = "The tooltip to show when the mouse is placed on the header button.",
        },
        new()
        {
            Name = "Toggle",
            Type = "bool",
            DefaultValue = "false",
            Description = "If true, enables toggle behavior on the header button in Split mode.",
        },
        new()
        {
            Name = "Toggled",
            Type = "bool",
            DefaultValue = "false",
            Description = "Determines whether the header button is in the toggled state when Toggle is enabled.",
        },
        new()
        {
            Name = "Variant",
            Type = "BitVariant?",
            DefaultValue = "null",
            Description = "The visual variant of the menu button.",
            LinkType = LinkType.Link,
            Href = "#variant-enum"
        },
    ];

    private readonly List<ComponentParameter> componentPublicMembers =
    [
        new()
        {
            Name = "FocusAsync",
            Type = "ValueTask",
            Description = "Gives focus to the header button of the menu button.",
        },
        new()
        {
            Name = "OpenAt",
            Type = "Task",
            Description = "Opens the menu at a point on the screen rather than against the menu button, which is what a context menu needs, and moves the focus to its first item. It takes the coordinates (double x, double y) or the MouseEventArgs they came from, and moves a menu already open at a point to the new one. Closing the menu hands the focus back to where it was when the menu was opened.",
        },
    ];

    private readonly List<ComponentCssVariable> componentCssVariables =
    [
        new()
        {
            Name = "--bit-MenuButton-color",
            DefaultValue = "--bit-clr-pri-text (Fill) or --bit-clr-pri (Outline, Text)",
            Description = "Text and icon color of both halves of the button at rest. The Color parameter wins over it. Shared by the three variants: --bit-MenuButton-fill-color, --bit-MenuButton-outline-color and --bit-MenuButton-text-color are read ahead of it.",
        },
        new()
        {
            Name = "--bit-MenuButton-background",
            DefaultValue = "--bit-clr-pri (Fill), transparent (Outline, Text)",
            Description = "Background of the button at rest. The Color parameter wins over it in Fill; the transparent background of Outline and Text is its alone. Shared by the three variants: --bit-MenuButton-fill-background, --bit-MenuButton-outline-background and --bit-MenuButton-text-background are read ahead of it.",
        },
        new()
        {
            Name = "--bit-MenuButton-border-color",
            DefaultValue = "The background (Fill), --bit-clr-pri (Outline), transparent (Text)",
            Description = "Border color of the button. The Color parameter wins over it, except over the transparent border of Text. Shared by the three variants: --bit-MenuButton-fill-border-color, --bit-MenuButton-outline-border-color and --bit-MenuButton-text-border-color are read ahead of it.",
        },
        new()
        {
            Name = "--bit-MenuButton-border-width",
            DefaultValue = "--bit-shp-brd-width",
            Description = "Border thickness of the button.",
        },
        new()
        {
            Name = "--bit-MenuButton-radius",
            DefaultValue = "--bit-shp-radius-button",
            Description = "Corner radius of the button, followed by its focus ring.",
        },
        new()
        {
            Name = "--bit-MenuButton-hover-color",
            DefaultValue = "--bit-clr-pri-text",
            Description = "Text and icon color of the hovered half (pointer devices only). The Color parameter wins over it. Shared by the three variants: --bit-MenuButton-fill-hover-color, --bit-MenuButton-outline-hover-color and --bit-MenuButton-text-hover-color are read ahead of it.",
        },
        new()
        {
            Name = "--bit-MenuButton-hover-background",
            DefaultValue = "--bit-clr-pri-hover",
            Description = "Background of the hovered half (pointer devices only). The Color parameter wins over it. Shared by the three variants: --bit-MenuButton-fill-hover-background, --bit-MenuButton-outline-hover-background and --bit-MenuButton-text-hover-background are read ahead of it.",
        },
        new()
        {
            Name = "--bit-MenuButton-active-color",
            DefaultValue = "--bit-clr-pri-text",
            Description = "Text and icon color of the pressed half, and while the menu is open, of the chevron half of a split button or the whole of a plain one. The Color parameter wins over it. Shared by the three variants: --bit-MenuButton-fill-active-color, --bit-MenuButton-outline-active-color and --bit-MenuButton-text-active-color are read ahead of it.",
        },
        new()
        {
            Name = "--bit-MenuButton-active-background",
            DefaultValue = "--bit-clr-pri-active",
            Description = "Background of the pressed half, and while the menu is open, of the chevron half of a split button or the whole of a plain one. The Color parameter wins over it. Shared by the three variants: --bit-MenuButton-fill-active-background, --bit-MenuButton-outline-active-background and --bit-MenuButton-text-active-background are read ahead of it.",
        },
        new()
        {
            Name = "--bit-MenuButton-toggled-color",
            DefaultValue = "--bit-clr-pri-text",
            Description = "Text and icon color of the header button while it is toggled. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-MenuButton-toggled-background",
            DefaultValue = "--bit-clr-pri-dark",
            Description = "Background of the header button while it is toggled. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-MenuButton-toggled-hover-background",
            DefaultValue = "--bit-clr-pri-dark-hover",
            Description = "Background of the toggled header button on hover (pointer devices only). The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-MenuButton-toggled-active-background",
            DefaultValue = "--bit-clr-pri-dark-active",
            Description = "Background of the toggled header button while it is pressed. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-MenuButton-disabled-color",
            DefaultValue = "--bit-clr-pri-dis-text",
            Description = "Text and icon color when the menu button is disabled, and of the divider between the two halves then. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-MenuButton-disabled-background",
            DefaultValue = "--bit-clr-pri-dis (Fill), transparent (Outline, Text)",
            Description = "Background when the menu button is disabled. The Color parameter wins over it in Fill; the transparent background of Outline and Text is its alone. Shared by the three variants: --bit-MenuButton-fill-disabled-background, --bit-MenuButton-outline-disabled-background and --bit-MenuButton-text-disabled-background are read ahead of it.",
        },
        new()
        {
            Name = "--bit-MenuButton-disabled-border-color",
            DefaultValue = "The disabled background (Fill), --bit-clr-pri-dis (Outline), transparent (Text)",
            Description = "Border color when the menu button is disabled. The Color parameter wins over it, except over the transparent border of Text. Shared by the three variants: --bit-MenuButton-fill-disabled-border-color, --bit-MenuButton-outline-disabled-border-color and --bit-MenuButton-text-disabled-border-color are read ahead of it.",
        },
        new()
        {
            Name = "--bit-MenuButton-fill-color",
            DefaultValue = "--bit-MenuButton-color",
            Description = "Text and icon color of both halves at rest of a Fill menu button alone, read ahead of --bit-MenuButton-color so a theme can set this variant apart from the other two. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-MenuButton-fill-background",
            DefaultValue = "--bit-MenuButton-background",
            Description = "Background at rest of a Fill menu button alone, read ahead of --bit-MenuButton-background so a theme can set this variant apart from the other two. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-MenuButton-fill-border-color",
            DefaultValue = "--bit-MenuButton-border-color",
            Description = "Border color of a Fill menu button alone, read ahead of --bit-MenuButton-border-color so a theme can set this variant apart from the other two. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-MenuButton-fill-hover-color",
            DefaultValue = "--bit-MenuButton-hover-color",
            Description = "Text and icon color of the hovered half (pointer devices only) of a Fill menu button alone, read ahead of --bit-MenuButton-hover-color so a theme can set this variant apart from the other two. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-MenuButton-fill-hover-background",
            DefaultValue = "--bit-MenuButton-hover-background",
            Description = "Background of the hovered half (pointer devices only) of a Fill menu button alone, read ahead of --bit-MenuButton-hover-background so a theme can set this variant apart from the other two. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-MenuButton-fill-active-color",
            DefaultValue = "--bit-MenuButton-active-color",
            Description = "Text and icon color of the pressed half, and while the menu is open, of the chevron half of a split button or the whole of a plain one, of a Fill menu button alone, read ahead of --bit-MenuButton-active-color so a theme can set this variant apart from the other two. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-MenuButton-fill-active-background",
            DefaultValue = "--bit-MenuButton-active-background",
            Description = "Background of the pressed half, and while the menu is open, of the chevron half of a split button or the whole of a plain one, of a Fill menu button alone, read ahead of --bit-MenuButton-active-background so a theme can set this variant apart from the other two. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-MenuButton-fill-disabled-background",
            DefaultValue = "--bit-MenuButton-disabled-background",
            Description = "Background when disabled of a Fill menu button alone, read ahead of --bit-MenuButton-disabled-background so a theme can set this variant apart from the other two. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-MenuButton-fill-disabled-border-color",
            DefaultValue = "--bit-MenuButton-disabled-border-color",
            Description = "Border color when disabled of a Fill menu button alone, read ahead of --bit-MenuButton-disabled-border-color so a theme can set this variant apart from the other two. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-MenuButton-outline-color",
            DefaultValue = "--bit-MenuButton-color",
            Description = "Text and icon color of both halves at rest of an Outline menu button alone, read ahead of --bit-MenuButton-color so a theme can set this variant apart from the other two. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-MenuButton-outline-background",
            DefaultValue = "--bit-MenuButton-background",
            Description = "Background at rest of an Outline menu button alone, read ahead of --bit-MenuButton-background so a theme can set this variant apart from the other two. The Color parameter leaves it alone.",
        },
        new()
        {
            Name = "--bit-MenuButton-outline-border-color",
            DefaultValue = "--bit-MenuButton-border-color",
            Description = "Border color of an Outline menu button alone, read ahead of --bit-MenuButton-border-color so a theme can set this variant apart from the other two. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-MenuButton-outline-hover-color",
            DefaultValue = "--bit-MenuButton-hover-color",
            Description = "Text and icon color of the hovered half (pointer devices only) of an Outline menu button alone, read ahead of --bit-MenuButton-hover-color so a theme can set this variant apart from the other two. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-MenuButton-outline-hover-background",
            DefaultValue = "--bit-MenuButton-hover-background",
            Description = "Background of the hovered half (pointer devices only) of an Outline menu button alone, read ahead of --bit-MenuButton-hover-background so a theme can set this variant apart from the other two. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-MenuButton-outline-active-color",
            DefaultValue = "--bit-MenuButton-active-color",
            Description = "Text and icon color of the pressed half, and while the menu is open, of the chevron half of a split button or the whole of a plain one, of an Outline menu button alone, read ahead of --bit-MenuButton-active-color so a theme can set this variant apart from the other two. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-MenuButton-outline-active-background",
            DefaultValue = "--bit-MenuButton-active-background",
            Description = "Background of the pressed half, and while the menu is open, of the chevron half of a split button or the whole of a plain one, of an Outline menu button alone, read ahead of --bit-MenuButton-active-background so a theme can set this variant apart from the other two. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-MenuButton-outline-disabled-background",
            DefaultValue = "--bit-MenuButton-disabled-background",
            Description = "Background when disabled of an Outline menu button alone, read ahead of --bit-MenuButton-disabled-background so a theme can set this variant apart from the other two. The Color parameter leaves it alone.",
        },
        new()
        {
            Name = "--bit-MenuButton-outline-disabled-border-color",
            DefaultValue = "--bit-MenuButton-disabled-border-color",
            Description = "Border color when disabled of an Outline menu button alone, read ahead of --bit-MenuButton-disabled-border-color so a theme can set this variant apart from the other two. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-MenuButton-text-color",
            DefaultValue = "--bit-MenuButton-color",
            Description = "Text and icon color of both halves at rest of a Text menu button alone, read ahead of --bit-MenuButton-color so a theme can set this variant apart from the other two. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-MenuButton-text-background",
            DefaultValue = "--bit-MenuButton-background",
            Description = "Background at rest of a Text menu button alone, read ahead of --bit-MenuButton-background so a theme can set this variant apart from the other two. The Color parameter leaves it alone.",
        },
        new()
        {
            Name = "--bit-MenuButton-text-border-color",
            DefaultValue = "--bit-MenuButton-border-color",
            Description = "Border color of a Text menu button alone, read ahead of --bit-MenuButton-border-color so a theme can set this variant apart from the other two. The Color parameter leaves it alone.",
        },
        new()
        {
            Name = "--bit-MenuButton-text-hover-color",
            DefaultValue = "--bit-MenuButton-hover-color",
            Description = "Text and icon color of the hovered half (pointer devices only) of a Text menu button alone, read ahead of --bit-MenuButton-hover-color so a theme can set this variant apart from the other two. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-MenuButton-text-hover-background",
            DefaultValue = "--bit-MenuButton-hover-background",
            Description = "Background of the hovered half (pointer devices only) of a Text menu button alone, read ahead of --bit-MenuButton-hover-background so a theme can set this variant apart from the other two. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-MenuButton-text-active-color",
            DefaultValue = "--bit-MenuButton-active-color",
            Description = "Text and icon color of the pressed half, and while the menu is open, of the chevron half of a split button or the whole of a plain one, of a Text menu button alone, read ahead of --bit-MenuButton-active-color so a theme can set this variant apart from the other two. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-MenuButton-text-active-background",
            DefaultValue = "--bit-MenuButton-active-background",
            Description = "Background of the pressed half, and while the menu is open, of the chevron half of a split button or the whole of a plain one, of a Text menu button alone, read ahead of --bit-MenuButton-active-background so a theme can set this variant apart from the other two. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-MenuButton-text-disabled-background",
            DefaultValue = "--bit-MenuButton-disabled-background",
            Description = "Background when disabled of a Text menu button alone, read ahead of --bit-MenuButton-disabled-background so a theme can set this variant apart from the other two. The Color parameter leaves it alone.",
        },
        new()
        {
            Name = "--bit-MenuButton-text-disabled-border-color",
            DefaultValue = "--bit-MenuButton-disabled-border-color",
            Description = "Border color when disabled of a Text menu button alone, read ahead of --bit-MenuButton-disabled-border-color so a theme can set this variant apart from the other two. The Color parameter leaves it alone.",
        },
        new()
        {
            Name = "--bit-MenuButton-focus-color",
            DefaultValue = "--bit-clr-pri-focus",
            Description = "Focus ring color of the button. The Color parameter wins over it. While it is unset, the focus ring is the library's own --bit-shd-focus-ring, so replacing that token re-shapes it too.",
        },
        new()
        {
            Name = "--bit-MenuButton-min-height",
            DefaultValue = "--bit-siz-ctrl-md",
            Description = "Smallest height of the button, the width of the chevron half unless that is set on its own, and the width of an IconOnly header. It is a floor, so the button still grows with a taller icon or a wrapped label. The Size parameter wins over it.",
        },
        new()
        {
            Name = "--bit-MenuButton-min-width",
            DefaultValue = "min-content",
            Description = "Smallest width of the button. By default it is the parts that never give up room - the icon, the chevron, the chevron half and the padding and gaps around them - while the label is ellipsized all the way down, so a row too narrow for the button never clips them away. Set it to 0 to let a row shrink the button past them, or to a length to keep more of the label.",
        },
        new()
        {
            Name = "--bit-MenuButton-padding",
            DefaultValue = "--bit-siz-ctrl-pad-y-md --bit-siz-ctrl-pad-x-sm",
            Description = "Padding of each half of the button. The chevron half and an IconOnly header are squares, which default to the vertical padding on all sides; a value set here is taken as given by them too. The Size parameter wins over it.",
        },
        new()
        {
            Name = "--bit-MenuButton-gap",
            DefaultValue = "0.5rem",
            Description = "Room between the icon, the text and the chevron.",
        },
        new()
        {
            Name = "--bit-MenuButton-font-size",
            DefaultValue = "--bit-tpg-fs-sm",
            Description = "Text size of the button and of the items, which inherit it from the callout. The Size parameter wins over it.",
        },
        new()
        {
            Name = "--bit-MenuButton-font-weight",
            DefaultValue = "--bit-tpg-font-weight",
            Description = "Text weight of the button. The items of the menu have a weight of their own, --bit-MenuButton-item-font-weight.",
        },
        new()
        {
            Name = "--bit-MenuButton-icon-size",
            DefaultValue = "--bit-siz-icon-md",
            Description = "Size of every glyph the component draws: the header icon, the chevron, the spinner, an item icon and a check mark. The Size parameter wins over it.",
        },
        new()
        {
            Name = "--bit-MenuButton-chevron-width",
            DefaultValue = "The min-height of the button",
            Description = "Width of the chevron half of a split button. The Size parameter wins over it.",
        },
        new()
        {
            Name = "--bit-MenuButton-divider-color",
            DefaultValue = "--bit-MenuButton-color, then --bit-clr-pri-text (Fill); --bit-MenuButton-border-color, then --bit-clr-pri (Outline); --bit-clr-pri (Text)",
            Description = "The hairline between the two halves of a split button. The Color parameter wins over it, and a disabled menu button draws it in the disabled color. Shared by the three variants: --bit-MenuButton-fill-divider-color, --bit-MenuButton-outline-divider-color and --bit-MenuButton-text-divider-color are read ahead of it.",
        },
        new()
        {
            Name = "--bit-MenuButton-fill-divider-color",
            DefaultValue = "--bit-MenuButton-divider-color",
            Description = "The hairline between the two halves of a Fill menu button alone, read ahead of --bit-MenuButton-divider-color so a theme can set this variant apart from the other two. The Color parameter wins over it, and a disabled menu button draws it in the disabled color.",
        },
        new()
        {
            Name = "--bit-MenuButton-outline-divider-color",
            DefaultValue = "--bit-MenuButton-divider-color",
            Description = "The hairline between the two halves of an Outline menu button alone, read ahead of --bit-MenuButton-divider-color so a theme can set this variant apart from the other two. The Color parameter wins over it, and a disabled menu button draws it in the disabled color.",
        },
        new()
        {
            Name = "--bit-MenuButton-text-divider-color",
            DefaultValue = "--bit-MenuButton-divider-color",
            Description = "The hairline between the two halves of a Text menu button alone, read ahead of --bit-MenuButton-divider-color so a theme can set this variant apart from the other two. The Color parameter wins over it, and a disabled menu button draws it in the disabled color.",
        },
        new()
        {
            Name = "--bit-MenuButton-callout-background",
            DefaultValue = "--bit-clr-bg-pri",
            Description = "Background of the callout, and of every submenu opened from inside it. The Background parameter wins over it.",
        },
        new()
        {
            Name = "--bit-MenuButton-callout-radius",
            DefaultValue = "--bit-shp-radius-popup",
            Description = "Corner radius of the callout, applied to the corners away from the button.",
        },
        new()
        {
            Name = "--bit-MenuButton-callout-shadow",
            DefaultValue = "--bit-shd-popup",
            Description = "Elevation of the callout.",
        },
        new()
        {
            Name = "--bit-MenuButton-callout-max-height",
            DefaultValue = "The room the viewport leaves",
            Description = "The tallest the callout grows before its items scroll. Only read when the MaxHeight parameter is set, which is what the parameter writes it as.",
        },
        new()
        {
            Name = "--bit-MenuButton-callout-min-width",
            DefaultValue = "The width of the button",
            Description = "Narrowest the callout gets. The positioning code already stretches the callout to the width of the button, so this is a floor beyond that.",
        },
        new()
        {
            Name = "--bit-MenuButton-callout-max-width",
            DefaultValue = "The width of the viewport",
            Description = "The widest the callout gets before the labels of its items are ellipsized. Without a cap, one long label would widen the callout past the side of the screen.",
        },
        new()
        {
            Name = "--bit-MenuButton-callout-padding",
            DefaultValue = "0",
            Description = "Padding around the list of items inside the callout. Flush by default, so a menu is the list of its rows and nothing else.",
        },
        new()
        {
            Name = "--bit-MenuButton-item-color",
            DefaultValue = "--bit-clr-fg-pri",
            Description = "Text and icon color of an item.",
        },
        new()
        {
            Name = "--bit-MenuButton-item-font-weight",
            DefaultValue = "--bit-tpg-fw-regular",
            Description = "Text weight of an item. A group header keeps the semibold weight of its own.",
        },
        new()
        {
            Name = "--bit-MenuButton-item-min-height",
            DefaultValue = "--bit-siz-item-md",
            Description = "Smallest height of an item. The Size parameter wins over it.",
        },
        new()
        {
            Name = "--bit-MenuButton-item-padding",
            DefaultValue = "--bit-siz-ctrl-pad-y-md --bit-siz-ctrl-pad-x-sm",
            Description = "Padding of an item, and of a group header. The Size parameter wins over it.",
        },
        new()
        {
            Name = "--bit-MenuButton-item-gap",
            DefaultValue = "0.5rem",
            Description = "Room between the check column, the icon, the label and the secondary text of an item.",
        },
        new()
        {
            Name = "--bit-MenuButton-item-hover-background",
            DefaultValue = "--bit-clr-bg-pri-hover",
            Description = "Background of a hovered item, and of the row whose submenu is open. The items are neutral surfaces, so the label keeps its own color. The Background parameter wins over it, except the transparent one.",
        },
        new()
        {
            Name = "--bit-MenuButton-item-active-background",
            DefaultValue = "--bit-clr-bg-pri-active",
            Description = "Background of a pressed item. The Background parameter wins over it, except the transparent one.",
        },
        new()
        {
            Name = "--bit-MenuButton-item-checked-background",
            DefaultValue = "--bit-clr-bg-sec",
            Description = "Background of a checked item, kept while the pointer is elsewhere. The Background parameter wins over it, except the transparent one.",
        },
        new()
        {
            Name = "--bit-MenuButton-item-checked-color",
            DefaultValue = "--bit-clr-pri",
            Description = "The mark of a checked item: the check mark of a check item, the bullet of a single-choice one. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-MenuButton-item-disabled-color",
            DefaultValue = "--bit-clr-fg-dis",
            Description = "Text and icon color of a disabled item, its secondary text, description and check mark included.",
        },
        new()
        {
            Name = "--bit-MenuButton-item-focus-color",
            DefaultValue = "--bit-clr-pri-focus",
            Description = "Focus ring of the item the keyboard navigation is on. It is drawn inside the item, since the callout clips what overflows it. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-MenuButton-item-separator-color",
            DefaultValue = "--bit-clr-brd-sec",
            Description = "The hairline of a separator item.",
        },
        new()
        {
            Name = "--bit-MenuButton-item-secondary-color",
            DefaultValue = "--bit-clr-fg-sec",
            Description = "The secondary text of an item - a keyboard shortcut, a count.",
        },
        new()
        {
            Name = "--bit-MenuButton-item-description-color",
            DefaultValue = "--bit-clr-fg-sec",
            Description = "The description under the text of an item.",
        },
        new()
        {
            Name = "--bit-MenuButton-item-current-color",
            DefaultValue = "--bit-clr-pri",
            Description = "Text and icon color of the item pointing at the current page (see Match), and of the row of the submenu that holds it. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-MenuButton-item-header-color",
            DefaultValue = "--bit-clr-fg-sec",
            Description = "The label of a group header item.",
        },
    ];

    private readonly List<ComponentSubClass> componentSubClasses =
    [
        new()
        {
            Id = "menu-button-item",
            Title = "BitMenuButtonItem",
            Parameters =
            [
               new()
               {
                   Name = "AriaLabel",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "The accessible name of the item, for the benefit of screen readers. Set it on an item whose visible label is an icon alone.",
               },
               new()
               {
                   Name = "Checkable",
                   Type = "bool",
                   DefaultValue = "false",
                   Description = "Turns the item into a check item: it is announced as a checkbox inside the menu, carries its IsChecked state as a check mark, and flips that state when it is clicked.",
               },
               new()
               {
                   Name = "ChildItems",
                   Type = "List<BitMenuButtonItem>",
                   DefaultValue = "[]",
                   Description = "The items of the submenu that opens from this item. An item that has children opens its submenu instead of raising a click: it is announced with aria-haspopup, it carries a trailing chevron, and the arrow keys walk into and out of it.",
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
                   Name = "Description",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "The description of the item: a second line under its text - what an entry of a navigation (mega) menu says about where it leads. It is announced as a description (aria-describedby) rather than as part of the name, and a template renders the item without it.",
               },
               new()
               {
                   Name = "Href",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "The value of the href attribute of the item. If provided, the item renders as an anchor tag instead of button.",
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
                   Name = "IsChecked",
                   Type = "bool",
                   DefaultValue = "false",
                   Description = "The checked state of a Checkable item. The menu button writes it back as the item is clicked.",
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
                   Name = "IsHeader",
                   Type = "bool",
                   DefaultValue = "false",
                   Description = "If true, the item renders as the label of the group of items that follow it. It is presentational: the keyboard navigation steps over it.",
               },
               new()
               {
                   Name = "IsSelected",
                   Type = "bool",
                   DefaultValue = "false",
                   Description = "Determines the selection state of the item.",
               },
               new()
               {
                   Name = "IsSeparator",
                   Type = "bool",
                   DefaultValue = "false",
                   Description = "If true, the item renders as a separator line instead of a clickable item.",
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
                   Name = "Match",
                   Type = "BitNavMatch?",
                   DefaultValue = "null",
                   Description = "Marks the item as the one pointing at the current page by matching its Href against the current URL in the given mode: it carries aria-current=\"page\" and the Current class-style part, while the row of the submenu it sits in carries the Current class-style part alone. Left unset, the item is never marked.",
                   LinkType = LinkType.Link,
                   Href = "#nav-match-enum",
               },
               new()
               {
                   Name = "OnClick",
                   Type = "Action<BitMenuButtonItem>?",
                   DefaultValue = "null",
                   Description = "Click event handler of the item.",
               },
               new()
               {
                   Name = "RadioGroup",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Turns the item into a single-choice item: it is announced as a radio button inside the menu, carries its IsChecked state as a bullet, and checking it clears every other item of the menu button that names the same group. It outranks Checkable where both are set.",
               },
               new()
               {
                   Name = "Rel",
                   Type = "BitLinkRels?",
                   DefaultValue = "null",
                   Description = "The rel attribute of the link of the item. A Target of _blank adds noopener to it, unless it already says NoOpener, NoReferrer or Opener; noreferrer is never added on its own.",
                   LinkType = LinkType.Link,
                   Href = "#link-rels-enum",
               },
               new()
               {
                   Name = "SecondaryText",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "The trailing text of the item, shown at its far end and read after its label - a keyboard shortcut, a count, a short hint.",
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
                   Description = "The value of the target attribute of the item when the item renders as an anchor tag (by providing the Href value).",
               },
               new()
               {
                   Name = "Template",
                   Type = "RenderFragment<BitMenuButtonItem>?",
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
                   Description = "The tooltip to show when the mouse is placed on the item.",
               }
            ]
        },
        new()
        {
            Id = "menu-button-option",
            Title = "BitMenuButtonOption",
            Parameters =
            [
               new()
               {
                   Name = "AriaLabel",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "The accessible name of the option, for the benefit of screen readers. Set it on an option whose visible label is an icon alone.",
               },
               new()
               {
                   Name = "Checkable",
                   Type = "bool",
                   DefaultValue = "false",
                   Description = "Turns the option into a check item: it is announced as a checkbox inside the menu, carries its IsChecked state as a check mark, and flips that state when it is clicked.",
               },
               new()
               {
                   Name = "ChildContent",
                   Type = "RenderFragment?",
                   DefaultValue = "null",
                   Description = "The nested BitMenuButtonOption components of the submenu that opens from this option. An option that has children opens its submenu instead of raising a click: it is announced with aria-haspopup, it carries a trailing chevron, and the arrow keys walk into and out of it.",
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
                   Name = "Description",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "The description of the option: a second line under its text - what an entry of a navigation (mega) menu says about where it leads. It is announced as a description (aria-describedby) rather than as part of the name, and a template renders the option without it.",
               },
               new()
               {
                   Name = "Href",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "The value of the href attribute of the option. If provided, the option renders as an anchor tag instead of button.",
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
                   Name = "IsChecked",
                   Type = "bool",
                   DefaultValue = "false",
                   Description = "The checked state of a Checkable option, which supports two-way binding (@bind-IsChecked).",
               },
               new()
               {
                   Name = "IsCheckedChanged",
                   Type = "EventCallback<bool>",
                   DefaultValue = "",
                   Description = "The callback that is called when the IsChecked value changes, which is what makes @bind-IsChecked work.",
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
                   Name = "IsHeader",
                   Type = "bool",
                   DefaultValue = "false",
                   Description = "If true, the option renders as the label of the group of options that follow it. It is presentational: the keyboard navigation steps over it.",
               },
               new()
               {
                   Name = "IsSelected",
                   Type = "bool",
                   DefaultValue = "false",
                   Description = "Determines the selection state of the item.",
               },
               new()
               {
                   Name = "IsSeparator",
                   Type = "bool",
                   DefaultValue = "false",
                   Description = "If true, the option renders as a separator line instead of a clickable item.",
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
                   Name = "Match",
                   Type = "BitNavMatch?",
                   DefaultValue = "null",
                   Description = "Marks the option as the one pointing at the current page by matching its Href against the current URL in the given mode: it carries aria-current=\"page\" and the Current class-style part, while the row of the submenu it sits in carries the Current class-style part alone. Left unset, the option is never marked.",
                   LinkType = LinkType.Link,
                   Href = "#nav-match-enum",
               },
               new()
               {
                   Name = "OnClick",
                   Type = "EventCallback<BitMenuButtonOption>",
                   DefaultValue = "",
                   Description = "Click event handler of the option.",
               },
               new()
               {
                   Name = "RadioGroup",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Turns the option into a single-choice option: it is announced as a radio button inside the menu, carries its IsChecked state as a bullet, and checking it clears every other option of the menu button that names the same group. It outranks Checkable where both are set.",
               },
               new()
               {
                   Name = "Rel",
                   Type = "BitLinkRels?",
                   DefaultValue = "null",
                   Description = "The rel attribute of the link of the option. A Target of _blank adds noopener to it, unless it already says NoOpener, NoReferrer or Opener; noreferrer is never added on its own.",
                   LinkType = LinkType.Link,
                   Href = "#link-rels-enum",
               },
               new()
               {
                   Name = "SecondaryText",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "The trailing text of the option, shown at its far end and read after its label - a keyboard shortcut, a count, a short hint.",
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
                   Description = "The value of the target attribute of the option when the option renders as an anchor tag (by providing the Href value).",
               },
               new()
               {
                   Name = "Template",
                   Type = "RenderFragment<BitMenuButtonOption>?",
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
                   Description = "The tooltip to show when the mouse is placed on the option.",
               }
            ]
        },
        new()
        {
            Id = "class-styles",
            Title = "BitMenuButtonClassStyles",
            Parameters =
            [
               new()
               {
                   Name = "Root",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the root element of the BitMenuButton.",
               },
               new()
               {
                   Name = "Opened",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the opened callout state of the BitMenuButton.",
               },
               new()
               {
                   Name = "OperatorButton",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for operator button of the BitMenuButton."
               },
               new()
               {
                   Name = "OperatorButtonIcon",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for operator button icon of the BitMenuButton."
               },
               new()
               {
                   Name = "OperatorButtonText",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for operator button text of the BitMenuButton."
               },
               new()
               {
                   Name = "Callout",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the callout of the BitMenuButton."
               },
               new()
               {
                   Name = "CalloutContainer",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the callout container of the BitMenuButton."
               },
               new()
               {
                   Name = "Current",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the item that points at the current page (see Match), and for the row of the submenu that holds it."
               },
               new()
               {
                   Name = "ChevronDownButton",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the chevron down button of the BitMenuButton."
               },
               new()
               {
                   Name = "ChevronDown",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the chevron down of the BitMenuButton."
               },
               new()
               {
                   Name = "Separator",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the separator of the BitMenuButton."
               },
               new()
               {
                   Name = "Submenu",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the submenu callout of each item of the BitMenuButton that opens one."
               },
               new()
               {
                   Name = "Icon",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the icon of the BitMenuButton."
               },
               new()
               {
                   Name = "ItemWrapper",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for each item wrapper of the BitMenuButton."
               },
               new()
               {
                   Name = "ItemButton",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for each item of the BitMenuButton."
               },
               new()
               {
                   Name = "ItemIcon",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for each item icon of the BitMenuButton."
               },
               new()
               {
                   Name = "ItemCheckIcon",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the mark of each check or single-choice item of the BitMenuButton."
               },
               new()
               {
                   Name = "ItemChevron",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the chevron of each item of the BitMenuButton that opens a submenu."
               },
               new()
               {
                   Name = "ItemDescription",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the description of each item of the BitMenuButton."
               },
               new()
               {
                   Name = "ItemHeader",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for each group header item of the BitMenuButton."
               },
               new()
               {
                   Name = "ItemSecondaryText",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the secondary text of each item of the BitMenuButton."
               },
               new()
               {
                   Name = "ItemSeparator",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for each item separator of the BitMenuButton."
               },
               new()
               {
                   Name = "ItemText",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for each item text of the BitMenuButton."
               },
               new()
               {
                   Name = "Overlay",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for each overlay of the BitMenuButton."
               },
               new()
               {
                   Name = "Spinner",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the spinner of the BitMenuButton in the loading state."
               },
               new()
               {
                   Name = "Text",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the text of the BitMenuButton."
               },
               new()
               {
                   Name = "Toggled",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the toggled state of the BitMenuButton."
               },
            ],
        },
        new()
        {
            Id = "name-selectors",
            Title = "BitMenuButtonNameSelectors",
            Parameters =
            [
                new()
                {
                    Name = "AriaLabel",
                    Type = "BitNameSelectorPair<TItem, string?>",
                    DefaultValue = "new(nameof(BitMenuButtonItem.AriaLabel))",
                    Description = "AriaLabel field name and selector of the custom input class.",
                    Href = "#name-selector-pair",
                    LinkType = LinkType.Link,
                },
                new()
                {
                    Name = "Checkable",
                    Type = "BitNameSelectorPair<TItem, bool>",
                    DefaultValue = "new(nameof(BitMenuButtonItem.Checkable))",
                    Description = "Checkable field name and selector of the custom input class.",
                    Href = "#name-selector-pair",
                    LinkType = LinkType.Link,
                },
                new()
                {
                    Name = "ChildItems",
                    Type = "BitNameSelectorPair<TItem, List<TItem>?>",
                    DefaultValue = "new(nameof(BitMenuButtonItem.ChildItems))",
                    Description = "ChildItems field name and selector of the custom input class.",
                    Href = "#name-selector-pair",
                    LinkType = LinkType.Link,
                },
                new()
                {
                    Name = "Class",
                    Type = "BitNameSelectorPair<TItem, string?>",
                    DefaultValue = "new(nameof(BitMenuButtonItem.Class))",
                    Description = "The CSS Class field name and selector of the custom input class.",
                    Href = "#name-selector-pair",
                    LinkType = LinkType.Link,
                },
                new()
                {
                    Name = "Description",
                    Type = "BitNameSelectorPair<TItem, string?>",
                    DefaultValue = "new(nameof(BitMenuButtonItem.Description))",
                    Description = "Description field name and selector of the custom input class.",
                    Href = "#name-selector-pair",
                    LinkType = LinkType.Link,
                },
                new()
                {
                    Name = "Href",
                    Type = "BitNameSelectorPair<TItem, string?>",
                    DefaultValue = "new(nameof(BitMenuButtonItem.Href))",
                    Description = "Href field name and selector of the custom input class.",
                    Href = "#name-selector-pair",
                    LinkType = LinkType.Link,
                },
                new()
                {
                    Name = "Icon",
                    Type = "BitNameSelectorPair<TItem, BitIconInfo?>",
                    DefaultValue = "new(nameof(BitMenuButtonItem.Icon))",
                    Description = "Icon field name and selector of the custom input class.",
                    Href = "#name-selector-pair",
                    LinkType = LinkType.Link,
                },
                new()
                {
                    Name = "IconName",
                    Type = "BitNameSelectorPair<TItem, string?>",
                    DefaultValue = "new(nameof(BitMenuButtonItem.IconName))",
                    Description = "IconName field name and selector of the custom input class.",
                    Href = "#name-selector-pair",
                    LinkType = LinkType.Link,
                },
                new()
                {
                    Name = "IsChecked",
                    Type = "BitNameSelectorPair<TItem, bool>",
                    DefaultValue = "new(nameof(BitMenuButtonItem.IsChecked))",
                    Description = "IsChecked field name and selector of the custom input class. The menu button writes the new state back to the named property as a check item is clicked, so a selector alone leaves the toggling to the page.",
                    Href = "#name-selector-pair",
                    LinkType = LinkType.Link,
                },
                new()
                {
                    Name = "IsDisabled",
                    Type = "BitNameSelectorPair<TItem, bool>",
                    DefaultValue = "new(nameof(BitMenuButtonItem.IsDisabled))",
                    Description = "IsDisabled field name and selector of the custom input class.",
                    Href = "#name-selector-pair",
                    LinkType = LinkType.Link,
                },
                new()
                {
                    Name = "IsHeader",
                    Type = "BitNameSelectorPair<TItem, bool>",
                    DefaultValue = "new(nameof(BitMenuButtonItem.IsHeader))",
                    Description = "IsHeader field name and selector of the custom input class.",
                    Href = "#name-selector-pair",
                    LinkType = LinkType.Link,
                },
                new()
                {
                    Name = "IsSelected",
                    Type = "BitNameSelectorPair<TItem, bool>",
                    DefaultValue = "new(nameof(BitMenuButtonItem.IsSelected))",
                    Description = "IsSelected field name and selector of the custom input class.",
                    Href = "#name-selector-pair",
                    LinkType = LinkType.Link,
                },
                new()
                {
                    Name = "IsSeparator",
                    Type = "BitNameSelectorPair<TItem, bool>",
                    DefaultValue = "new(nameof(BitMenuButtonItem.IsSeparator))",
                    Description = "IsSeparator field name and selector of the custom input class.",
                    Href = "#name-selector-pair",
                    LinkType = LinkType.Link,
                },
                new()
                {
                    Name = "Key",
                    Type = "BitNameSelectorPair<TItem, string?>",
                    DefaultValue = "new(nameof(BitMenuButtonItem.Key))",
                    Description = "Key field name and selector of the custom input class.",
                    Href = "#name-selector-pair",
                    LinkType = LinkType.Link,
                },
                new()
                {
                    Name = "Match",
                    Type = "BitNameSelectorPair<TItem, BitNavMatch?>",
                    DefaultValue = "new(nameof(BitMenuButtonItem.Match))",
                    Description = "Match field name and selector of the custom input class.",
                    Href = "#name-selector-pair",
                    LinkType = LinkType.Link,
                },
                new()
                {
                    Name = "OnClick",
                    Type = "BitNameSelectorPair<TItem, Action<TItem>?>",
                    DefaultValue = "new(nameof(BitMenuButtonItem.OnClick))",
                    Description = "OnClick field name and selector of the custom input class.",
                    Href = "#name-selector-pair",
                    LinkType = LinkType.Link,
                },
                new()
                {
                    Name = "RadioGroup",
                    Type = "BitNameSelectorPair<TItem, string?>",
                    DefaultValue = "new(nameof(BitMenuButtonItem.RadioGroup))",
                    Description = "RadioGroup field name and selector of the custom input class.",
                    Href = "#name-selector-pair",
                    LinkType = LinkType.Link,
                },
                new()
                {
                    Name = "Rel",
                    Type = "BitNameSelectorPair<TItem, BitLinkRels?>",
                    DefaultValue = "new(nameof(BitMenuButtonItem.Rel))",
                    Description = "The Rel field name and selector of the custom input class.",
                    LinkType = LinkType.Link,
                    Href = "#name-selector-pair",
                },
                new()
                {
                    Name = "SecondaryText",
                    Type = "BitNameSelectorPair<TItem, string?>",
                    DefaultValue = "new(nameof(BitMenuButtonItem.SecondaryText))",
                    Description = "SecondaryText field name and selector of the custom input class.",
                    Href = "#name-selector-pair",
                    LinkType = LinkType.Link,
                },
                new()
                {
                    Name = "Style",
                    Type = "BitNameSelectorPair<TItem, string?>",
                    DefaultValue = "new(nameof(BitMenuButtonItem.Style))",
                    Description = "Style field name and selector of the custom input class.",
                    Href = "#name-selector-pair",
                    LinkType = LinkType.Link,
                },
                new()
                {
                    Name = "Target",
                    Type = "BitNameSelectorPair<TItem, string?>",
                    DefaultValue = "new(nameof(BitMenuButtonItem.Target))",
                    Description = "Target field name and selector of the custom input class.",
                    Href = "#name-selector-pair",
                    LinkType = LinkType.Link,
                },
                new()
                {
                    Name = "Template",
                    Type = "BitNameSelectorPair<TItem, RenderFragment<TItem>?>",
                    DefaultValue = "new(nameof(BitMenuButtonItem.Template))",
                    Description = "Template field name and selector of the custom input class.",
                    Href = "#name-selector-pair",
                    LinkType = LinkType.Link,
                },
                new()
                {
                    Name = "Text",
                    Type = "BitNameSelectorPair<TItem, string?>",
                    DefaultValue = "new(nameof(BitMenuButtonItem.Text))",
                    Description = "Text field name and selector of the custom input class.",
                    Href = "#name-selector-pair",
                    LinkType = LinkType.Link,
                },
                new()
                {
                    Name = "Title",
                    Type = "BitNameSelectorPair<TItem, string?>",
                    DefaultValue = "new(nameof(BitMenuButtonItem.Title))",
                    Description = "Title field name and selector of the custom input class.",
                    Href = "#name-selector-pair",
                    LinkType = LinkType.Link,
                },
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
        DemoSharedEnums.BitColorKind(),
        DemoSharedEnums.BitButtonType(),
        DemoSharedEnums.BitColor(),
        DemoSharedEnums.BitDropDirection(),
        DemoSharedEnums.BitLinkRels(),
        DemoSharedEnums.BitNavMatch(),
        DemoSharedEnums.BitSize(),
        DemoSharedEnums.BitVariant(),
    ];
}
