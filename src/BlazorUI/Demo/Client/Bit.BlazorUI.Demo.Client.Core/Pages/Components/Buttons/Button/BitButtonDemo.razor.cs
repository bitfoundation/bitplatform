namespace Bit.BlazorUI.Demo.Client.Core.Pages.Components.Buttons.Button;

public partial class BitButtonDemo
{
    private readonly List<ComponentParameter> componentParameters =
    [
        new()
        {
            Name = "AllowDisabledFocus",
            Type = "bool",
            DefaultValue = "true",
            Description = "Keeps the disabled button focusable and discoverable by screen readers, rendering aria-disabled instead of the native disabled attribute when Disabled is true, preserving a consistent tab order. Set it to false to render the native disabled attribute and remove the button from the tab order.",
        },
        new()
        {
            Name = "AriaDescription",
            Type = "string?",
            DefaultValue = "null",
            Description = "Detailed description of the button for the benefit of screen readers, rendered as visually hidden text beside the button and read after its name, not as part of it. An aria-describedby written on the component by hand is kept and this description is added to it, since the attribute is a list of ids.",
        },
        new()
        {
            Name = "AriaHidden",
            Type = "bool",
            DefaultValue = "false",
            Description = "If true, adds an aria-hidden attribute instructing screen readers to ignore the button.",
        },
        new()
        {
            Name = "AutoFocus",
            Type = "bool",
            DefaultValue = "false",
            Description = "If true, the button automatically receives focus when the page renders (rendered as the autofocus attribute).",
        },
        new()
        {
            Name = "AutoLoading",
            Type = "bool",
            DefaultValue = "false",
            Description = "If true, enters the loading state automatically while awaiting the OnClick event and prevents subsequent clicks by default. The state is left even when the handler throws.",
        },
        new()
        {
            Name = "ButtonType",
            Type = "BitButtonType?",
            DefaultValue = "null",
            Description = "The type of the button element; defaults to submit inside an EditForm otherwise button.",
            LinkType = LinkType.Link,
            Href = "#button-type-enum",
        },
        new()
        {
            Name = "ChildContent",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "The content of primary section of the button.",
        },
        new()
        {
            Name = "Classes",
            Type = "BitButtonClassStyles?",
            DefaultValue = "null",
            Description = "Custom CSS classes for different parts of the button.",
            LinkType = LinkType.Link,
            Href = "#button-class-styles",
        },
        new()
        {
            Name = "Color",
            Type = "BitColor?",
            DefaultValue = "null",
            Description = "The general color of the button. An explicit value wins over the --bit-Button-* color variables (the disabled and focus colors included); left unset, the button is primary unless they say otherwise.",
            LinkType = LinkType.Link,
            Href = "#color-enum",
        },
        new()
        {
            Name = "Download",
            Type = "string?",
            DefaultValue = "null",
            Description = "The value of the download attribute of the link rendered by the button when Href is provided. Instructs the browser to download the linked resource instead of navigating to it, using the provided value as the file name.",
        },
        new()
        {
            Name = "Draggable",
            Type = "bool",
            DefaultValue = "false",
            Description = "Makes the Float/FloatAbsolute button draggable on the page, by pointer or with the arrow keys while it has the focus; ignored when neither is set.",
        },
        new()
        {
            Name = "FixedColor",
            Type = "bool",
            DefaultValue = "false",
            Description = "Preserves the foreground color of the button through hover and focus.",
        },
        new()
        {
            Name = "Float",
            Type = "bool",
            DefaultValue = "false",
            Description = "Enables floating behavior for the button, allowing it to be positioned relative to the viewport.",
        },
        new()
        {
            Name = "FloatAbsolute",
            Type = "bool",
            DefaultValue = "false",
            Description = "Enables floating behavior for the button, allowing it to be positioned relative to its container.",
        },
        new()
        {
            Name = "FloatOffset",
            Type = "string?",
            DefaultValue = "null",
            Description = "Specifies the offset of the floating button: any CSS length (1rem, 5%, a calc()), or a bare number, which is read as pixels.",
        },
        new()
        {
            Name = "FloatPosition",
            Type = "BitPosition?",
            DefaultValue = "null",
            Description = "Specifies the position of the floating button.",
            LinkType = LinkType.Link,
            Href = "#position-enum"
        },
        new()
        {
            Name = "FormId",
            Type = "string?",
            DefaultValue = "null",
            Description = "The id of the form element that the button is associated with (rendered as the form attribute). Allows a submit/reset button to be placed outside of its form element.",
        },
        new()
        {
            Name = "FullWidth",
            Type = "bool",
            DefaultValue = "false",
            Description = "Expand the button width to 100% of the available width.",
        },
        new()
        {
            Name = "Gradient",
            Type = "string?",
            DefaultValue = "null",
            Description = "Fills the button with a gradient instead of a flat color: any CSS background-image value (a linear-gradient, a radial-gradient, a conic-gradient, or several layered). It covers the whole box, border included, over the background color, and wins over the background and border color variables. Under the pointer and while pressed it is washed with the button's foreground. Only the Fill variant has a fill, so the Outline and Text variants ignore it; a disabled button and a forced-colors palette drop it.",
        },
        new()
        {
            Name = "Href",
            Type = "string?",
            DefaultValue = "null",
            Description = "The value of the href attribute of the link rendered by the button. If provided, the component will be rendered as an anchor tag instead of button.",
        },
        new()
        {
            Name = "Icon",
            Type = "BitIconInfo?",
            DefaultValue = "null",
            Description = "Gets or sets the icon to display using custom CSS classes for external icon libraries. Takes precedence over IconName when both are set.",
            LinkType = LinkType.Link,
            Href = "#bit-icon-info",
        },
        new()
        {
            Name = "IconName",
            Type = "string?",
            DefaultValue = "null",
            Description = "Gets or sets the name of the icon to display from the built-in Fluent UI icons.",
            LinkType = LinkType.Link,
            Href = "https://blazorui.bitplatform.dev/iconography",
        },
        new()
        {
            Name = "IconOnly",
            Type = "bool",
            DefaultValue = "false",
            Description = "Determines that only the icon should be rendered; the text is kept as screen-reader-only content, so the button keeps its accessible name unless an AriaLabel replaces it."
        },
        new()
        {
            Name = "IconPlacement",
            Type = "BitPlacement?",
            DefaultValue = "null",
            Description = "Gets or sets the position of the icon relative to the component's content. The default value is Start. Only Start and End are honoured, and they follow the reading direction; any other value leaves the icon where Start would put it.",
            LinkType = LinkType.Link,
            Href = "#placement-enum",
        },
        new()
        {
            Name = "IconTemplate",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "The custom template to render in place of the icon of the button (an inline SVG, for example), which takes precedence over Icon, IconName and IconUrl. It renders in the icon's slot, so it keeps the icon's place, IconPlacement and the square shape of an icon-only button, gets the Icon class/style, and is hidden from assistive technologies just as the icon is while the button has a name of its own (its text, AriaLabel, aria-label or aria-labelledby) - with none, it is left exposed so an SVG with role=\"img\" and an aria-label names the button. Its font size is the icon size, so an SVG sized 1em (or one with no size of its own) is as big as the icon.",
        },
        new()
        {
            Name = "IconUrl",
            Type = "string?",
            DefaultValue = "null",
            Description = "The url of the custom icon to render inside the button."
        },
        new()
        {
            Name = "Loading",
            Type = "bool",
            DefaultValue = "false",
            Description = "Determines whether the button is in loading mode or not. The spinner is stacked over the content rather than replacing it, so the box keeps its size and its accessible name, and the button reports aria-busy - plus aria-disabled unless Reclickable is set, since the click is refused."
        },
        new()
        {
            Name = "LoadingDelay",
            Type = "int",
            DefaultValue = "0",
            Description = "The delay in milliseconds before the spinner appears after the button enters the loading state, so an operation that finishes inside the delay never flashes one. Only the visuals wait: the click is blocked and aria-busy is rendered as soon as the loading starts.",
        },
        new()
        {
            Name = "LoadingLabel",
            Type = "string?",
            DefaultValue = "null",
            Description = "The loading label text to show next to the spinner icon. It is also announced by assistive technologies from a live region beside the button, so that it is heard as a change of state instead of changing the name of the button itself."
        },
        new()
        {
            Name = "LoadingLabelPlacement",
            Type = "BitPlacement",
            DefaultValue = "BitPlacement.End",
            Description = "The position of the loading Label in regards to the spinner icon. Only Top, Bottom, Start and End are honoured; any other value falls back to the default.",
            LinkType = LinkType.Link,
            Href = "#placement-enum"
        },
        new()
        {
            Name = "LoadingTemplate",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "The custom template used to replace the default spinner and loading label inside the button in the loading state. Like the spinner it replaces, it is hidden from assistive technologies; use LoadingLabel for what should be announced.",
        },
        new()
        {
            Name = "NoWrap",
            Type = "bool",
            DefaultValue = "false",
            Description = "Keeps each line of the button's text on a single line and ends it with an ellipsis where it does not fit.",
        },
        new()
        {
            Name = "OnClick",
            Type = "EventCallback<bool>",
            DefaultValue = "",
            Description = "Raised when the button is clicked; receives a bool indicating the current loading state.",
        },
        new()
        {
            Name = "PrimaryTemplate",
            Type = "RenderFragment?",
            DefaultValue = "",
            Description = "The content of the primary section of the button (alias of the ChildContent).",
        },
        new()
        {
            Name = "Reclickable",
            Type = "bool",
            DefaultValue = "false",
            Description = "Enables re-clicking while the button is in the loading state, which also keeps it reported and drawn as an available control instead of a busy and disabled one.",
        },
        new()
        {
            Name = "Rel",
            Type = "BitLinkRels?",
            DefaultValue = "null",
            Description = "Sets the rel attribute for link-rendered buttons when Href is a non-anchor URL; ignored for empty or hash-only hrefs.",
            LinkType = LinkType.Link,
            Href = "#link-rels-enum",
        },
        new()
        {
            Name = "Rounded",
            Type = "bool",
            DefaultValue = "false",
            Description = "Renders the button with fully rounded (pill shaped) corners, and an icon-only one as a circle. It wins over --bit-Button-radius, which restyles the default corner and not a rounded one.",
        },
        new()
        {
            Name = "SecondaryTemplate",
            Type = "RenderFragment?",
            DefaultValue = "",
            Description = "The custom template for the secondary section of the button.",
        },
        new()
        {
            Name = "SecondaryText",
            Type = "string?",
            DefaultValue = "null",
            Description = "The text of the secondary section of the button.",
        },
        new()
        {
            Name = "Size",
            Type = "BitSize?",
            DefaultValue = "null",
            Description = "Sets the preset size for typography and padding of the button. An explicit value wins over the --bit-Button-* size variables (padding, min-height, gap, font, icon and spinner sizes); left unset, the button is medium unless they say otherwise.",
            LinkType = LinkType.Link,
            Href = "#size-enum",
        },
        new()
        {
            Name = "StopPropagation",
            Type = "bool",
            DefaultValue = "false",
            Description = "If true, stops the click event from bubbling up to the parent elements.",
        },
        new()
        {
            Name = "Styles",
            Type = "BitButtonClassStyles?",
            DefaultValue = "null",
            Description = "Custom inline styles for different parts of the button.",
            LinkType = LinkType.Link,
            Href = "#button-class-styles",
        },
        new()
        {
            Name = "Target",
            Type = "string?",
            DefaultValue = "null",
            Description = "Specifies target attribute of the link when the button renders as an anchor (by providing the Href parameter). When set to _blank and no opener-related Rel is provided, noopener is added to the rel automatically for security.",
        },
        new()
        {
            Name = "Title",
            Type = "string?",
            DefaultValue = "null",
            Description = "The tooltip to show when the mouse is placed on the button.",
        },
        new()
        {
            Name = "Variant",
            Type = "BitVariant?",
            DefaultValue = "null",
            Description = "The visual variant of the button.",
            LinkType = LinkType.Link,
            Href = "#variant-enum",
        },
    ];

    private readonly List<ComponentSubClass> componentSubClasses =
    [
        new()
        {
            Id = "button-class-styles",
            Title = "BitButtonClassStyles",
            Description = "Defines per-part CSS class/style values for BitButton.",
            Parameters =
            [
               new()
               {
                   Name = "Root",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom class or style applied to the root element."
               },
               new()
               {
                   Name = "Icon",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom class or style applied to the icon element (the glyph, the image rendered for IconUrl, or the element IconTemplate is rendered in)."
               },
               new()
               {
                   Name = "Container",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom class or style applied to the column that holds the primary and secondary lines of text."
               },
               new()
               {
                   Name = "Primary",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom class or style applied to the primary line of text."
               },
               new()
               {
                   Name = "Secondary",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom class or style applied to the secondary line of text."
               },
               new()
               {
                   Name = "HiddenContent",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom class or style applied to the wrapper of the content that keeps the button size while it is hidden in the loading state."
               },
               new()
               {
                   Name = "LoadingContainer",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom class or style applied to the container of the spinner and its label in the loading state."
               },
               new()
               {
                   Name = "Spinner",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom class or style applied to the loading spinner element."
               },
               new()
               {
                   Name = "LoadingLabel",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom class or style applied to the loading label element."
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
        },
    ];

    private readonly List<ComponentSubEnum> componentSubEnums =
    [
        DemoSharedEnums.BitVariant(),
        DemoSharedEnums.BitColor(),
        DemoSharedEnums.BitSize(),
        DemoSharedEnums.BitButtonType(),
        DemoSharedEnums.BitPlacement(),
        DemoSharedEnums.BitLinkRels(),
        DemoSharedEnums.BitPosition(),
    ];

    private readonly List<ComponentParameter> componentPublicMembers =
    [
        new()
        {
            Name = "FocusAsync",
            Type = "ValueTask",
            Description = "Gives focus to the root element of the button.",
        },
    ];

    private readonly List<ComponentCssVariable> componentCssVariables =
    [
        new()
        {
            Name = "--bit-Button-color",
            DefaultValue = "Per variant: --bit-clr-pri-text when filled, --bit-clr-pri otherwise",
            Description = "Foreground (text and icon) in the rest state. FixedColor holds this color of a Fill button through hover and press as well; an Outline or Text button with FixedColor wears its hover color instead, and --bit-Button-fixed-color is read ahead of both. The Color parameter wins over it. Shared by the three variants: --bit-Button-fill-color, --bit-Button-outline-color and --bit-Button-text-color are read ahead of it.",
        },
        new()
        {
            Name = "--bit-Button-background",
            DefaultValue = "--bit-clr-pri when filled, transparent otherwise",
            Description = "Background in the rest state. The Color parameter wins over it in Fill; the transparent background of Outline and Text is its alone. Shared by the three variants: --bit-Button-fill-background, --bit-Button-outline-background and --bit-Button-text-background are read ahead of it.",
        },
        new()
        {
            Name = "--bit-Button-border-color",
            DefaultValue = "--bit-clr-pri when filled or outlined, transparent otherwise",
            Description = "Border color in the rest state. The border is drawn on every variant, so a Text button can take one without changing its size. The Color parameter wins over it, except over the transparent border of Text. Shared by the three variants: --bit-Button-fill-border-color, --bit-Button-outline-border-color and --bit-Button-text-border-color are read ahead of it.",
        },
        new()
        {
            Name = "--bit-Button-hover-color",
            DefaultValue = "--bit-clr-pri-text, and the rest color for the Fill variant",
            Description = "Foreground while hovered (pointer devices only), and the one an Outline or Text button with FixedColor wears in every state while --bit-Button-fixed-color is unset. The Color parameter wins over it. Shared by the three variants: --bit-Button-fill-hover-color, --bit-Button-outline-hover-color and --bit-Button-text-hover-color are read ahead of it.",
        },
        new()
        {
            Name = "--bit-Button-hover-background",
            DefaultValue = "--bit-clr-pri-hover",
            Description = "Background while hovered (pointer devices only). The Color parameter wins over it. Shared by the three variants: --bit-Button-fill-hover-background, --bit-Button-outline-hover-background and --bit-Button-text-hover-background are read ahead of it.",
        },
        new()
        {
            Name = "--bit-Button-hover-border-color",
            DefaultValue = "The rest border color, and the hover background for the Fill variant",
            Description = "Border color while hovered (pointer devices only). The Color parameter wins over it, except over the transparent border of Text. Shared by the three variants: --bit-Button-fill-hover-border-color, --bit-Button-outline-hover-border-color and --bit-Button-text-hover-border-color are read ahead of it.",
        },
        new()
        {
            Name = "--bit-Button-active-color",
            DefaultValue = "As the hover foreground",
            Description = "Foreground while pressed. The Color parameter wins over it. Shared by the three variants: --bit-Button-fill-active-color, --bit-Button-outline-active-color and --bit-Button-text-active-color are read ahead of it.",
        },
        new()
        {
            Name = "--bit-Button-active-background",
            DefaultValue = "--bit-clr-pri-active",
            Description = "Background while pressed. The Color parameter wins over it. Shared by the three variants: --bit-Button-fill-active-background, --bit-Button-outline-active-background and --bit-Button-text-active-background are read ahead of it.",
        },
        new()
        {
            Name = "--bit-Button-active-border-color",
            DefaultValue = "As the hover border color",
            Description = "Border color while pressed. The Color parameter wins over it, except over the transparent border of Text. Shared by the three variants: --bit-Button-fill-active-border-color, --bit-Button-outline-active-border-color and --bit-Button-text-active-border-color are read ahead of it.",
        },
        new()
        {
            Name = "--bit-Button-disabled-color",
            DefaultValue = "--bit-clr-pri-dis-text",
            Description = "Foreground when disabled. It also draws the focus ring of a disabled button that AllowDisabledFocus keeps in the tab order. The Color parameter wins over it. Shared by the three variants: --bit-Button-fill-disabled-color, --bit-Button-outline-disabled-color and --bit-Button-text-disabled-color are read ahead of it.",
        },
        new()
        {
            Name = "--bit-Button-disabled-background",
            DefaultValue = "--bit-clr-pri-dis when filled, transparent otherwise",
            Description = "Background when disabled. The Color parameter wins over it in Fill; the transparent background of Outline and Text is its alone. Shared by the three variants: --bit-Button-fill-disabled-background, --bit-Button-outline-disabled-background and --bit-Button-text-disabled-background are read ahead of it.",
        },
        new()
        {
            Name = "--bit-Button-disabled-border-color",
            DefaultValue = "As the disabled background",
            Description = "Border color when disabled. The Color parameter wins over it, except over the transparent border of Text. Shared by the three variants: --bit-Button-fill-disabled-border-color, --bit-Button-outline-disabled-border-color and --bit-Button-text-disabled-border-color are read ahead of it.",
        },
        new()
        {
            Name = "--bit-Button-fixed-color",
            DefaultValue = "The rest color for the Fill variant, the hover color otherwise",
            Description = "Foreground of a button with FixedColor, in every state but the disabled one, so a theme can set the hover color of its ordinary buttons without recoloring the fixed ones. The Color parameter wins over it. Shared by the three variants: --bit-Button-fill-fixed-color, --bit-Button-outline-fixed-color and --bit-Button-text-fixed-color are read ahead of it.",
        },
        new()
        {
            Name = "--bit-Button-fill-color",
            DefaultValue = "--bit-Button-color",
            Description = "Foreground (text and icon) in the rest state of a Fill button alone, read ahead of --bit-Button-color so a theme can set this variant apart from the other two. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-Button-fill-background",
            DefaultValue = "--bit-Button-background",
            Description = "Background in the rest state of a Fill button alone, read ahead of --bit-Button-background so a theme can set this variant apart from the other two. The Color parameter wins over it, and a Gradient is painted over it.",
        },
        new()
        {
            Name = "--bit-Button-fill-border-color",
            DefaultValue = "--bit-Button-border-color",
            Description = "Border color in the rest state of a Fill button alone, read ahead of --bit-Button-border-color so a theme can set this variant apart from the other two. The Color parameter wins over it, and a Gradient takes its place with a transparent border it shows through.",
        },
        new()
        {
            Name = "--bit-Button-fill-hover-color",
            DefaultValue = "--bit-Button-hover-color",
            Description = "Foreground while hovered (pointer devices only) of a Fill button alone, read ahead of --bit-Button-hover-color so a theme can set this variant apart from the other two. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-Button-fill-hover-background",
            DefaultValue = "--bit-Button-hover-background",
            Description = "Background while hovered (pointer devices only) of a Fill button alone, read ahead of --bit-Button-hover-background so a theme can set this variant apart from the other two. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-Button-fill-hover-border-color",
            DefaultValue = "--bit-Button-hover-border-color",
            Description = "Border color while hovered (pointer devices only) of a Fill button alone, read ahead of --bit-Button-hover-border-color so a theme can set this variant apart from the other two. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-Button-fill-active-color",
            DefaultValue = "--bit-Button-active-color",
            Description = "Foreground while pressed of a Fill button alone, read ahead of --bit-Button-active-color so a theme can set this variant apart from the other two. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-Button-fill-active-background",
            DefaultValue = "--bit-Button-active-background",
            Description = "Background while pressed of a Fill button alone, read ahead of --bit-Button-active-background so a theme can set this variant apart from the other two. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-Button-fill-active-border-color",
            DefaultValue = "--bit-Button-active-border-color",
            Description = "Border color while pressed of a Fill button alone, read ahead of --bit-Button-active-border-color so a theme can set this variant apart from the other two. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-Button-fill-disabled-color",
            DefaultValue = "--bit-Button-disabled-color",
            Description = "Foreground when disabled of a Fill button alone, read ahead of --bit-Button-disabled-color so a theme can set this variant apart from the other two. It also draws the focus ring of such a button while AllowDisabledFocus keeps it in the tab order. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-Button-fill-disabled-background",
            DefaultValue = "--bit-Button-disabled-background",
            Description = "Background when disabled of a Fill button alone, read ahead of --bit-Button-disabled-background so a theme can set this variant apart from the other two. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-Button-fill-disabled-border-color",
            DefaultValue = "--bit-Button-disabled-border-color",
            Description = "Border color when disabled of a Fill button alone, read ahead of --bit-Button-disabled-border-color so a theme can set this variant apart from the other two. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-Button-fill-fixed-color",
            DefaultValue = "--bit-Button-fixed-color",
            Description = "Foreground of a Fill button with FixedColor alone, read ahead of --bit-Button-fixed-color so a theme can set this variant apart from the other two. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-Button-outline-color",
            DefaultValue = "--bit-Button-color",
            Description = "Foreground (text and icon) in the rest state of an Outline button alone, read ahead of --bit-Button-color so a theme can set this variant apart from the other two. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-Button-outline-background",
            DefaultValue = "--bit-Button-background",
            Description = "Background in the rest state of an Outline button alone, read ahead of --bit-Button-background so a theme can set this variant apart from the other two. The Color parameter leaves it alone.",
        },
        new()
        {
            Name = "--bit-Button-outline-border-color",
            DefaultValue = "--bit-Button-border-color",
            Description = "Border color in the rest state of an Outline button alone, read ahead of --bit-Button-border-color so a theme can set this variant apart from the other two. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-Button-outline-hover-color",
            DefaultValue = "--bit-Button-hover-color",
            Description = "Foreground while hovered (pointer devices only) of an Outline button alone, and the one it wears in every state with FixedColor while the fixed color variables are unset, read ahead of --bit-Button-hover-color so a theme can set this variant apart from the other two. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-Button-outline-hover-background",
            DefaultValue = "--bit-Button-hover-background",
            Description = "Background while hovered (pointer devices only) of an Outline button alone, read ahead of --bit-Button-hover-background so a theme can set this variant apart from the other two. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-Button-outline-hover-border-color",
            DefaultValue = "--bit-Button-hover-border-color",
            Description = "Border color while hovered (pointer devices only) of an Outline button alone, read ahead of --bit-Button-hover-border-color so a theme can set this variant apart from the other two. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-Button-outline-active-color",
            DefaultValue = "--bit-Button-active-color",
            Description = "Foreground while pressed of an Outline button alone, read ahead of --bit-Button-active-color so a theme can set this variant apart from the other two. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-Button-outline-active-background",
            DefaultValue = "--bit-Button-active-background",
            Description = "Background while pressed of an Outline button alone, read ahead of --bit-Button-active-background so a theme can set this variant apart from the other two. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-Button-outline-active-border-color",
            DefaultValue = "--bit-Button-active-border-color",
            Description = "Border color while pressed of an Outline button alone, read ahead of --bit-Button-active-border-color so a theme can set this variant apart from the other two. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-Button-outline-disabled-color",
            DefaultValue = "--bit-Button-disabled-color",
            Description = "Foreground when disabled of an Outline button alone, read ahead of --bit-Button-disabled-color so a theme can set this variant apart from the other two. It also draws the focus ring of such a button while AllowDisabledFocus keeps it in the tab order. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-Button-outline-disabled-background",
            DefaultValue = "--bit-Button-disabled-background",
            Description = "Background when disabled of an Outline button alone, read ahead of --bit-Button-disabled-background so a theme can set this variant apart from the other two. The Color parameter leaves it alone.",
        },
        new()
        {
            Name = "--bit-Button-outline-disabled-border-color",
            DefaultValue = "--bit-Button-disabled-border-color",
            Description = "Border color when disabled of an Outline button alone, read ahead of --bit-Button-disabled-border-color so a theme can set this variant apart from the other two. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-Button-outline-fixed-color",
            DefaultValue = "--bit-Button-fixed-color",
            Description = "Foreground of an Outline button with FixedColor alone, read ahead of --bit-Button-fixed-color so a theme can set this variant apart from the other two. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-Button-text-color",
            DefaultValue = "--bit-Button-color",
            Description = "Foreground (text and icon) in the rest state of a Text button alone, read ahead of --bit-Button-color so a theme can set this variant apart from the other two. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-Button-text-background",
            DefaultValue = "--bit-Button-background",
            Description = "Background in the rest state of a Text button alone, read ahead of --bit-Button-background so a theme can set this variant apart from the other two. The Color parameter leaves it alone.",
        },
        new()
        {
            Name = "--bit-Button-text-border-color",
            DefaultValue = "--bit-Button-border-color",
            Description = "Border color in the rest state of a Text button alone, read ahead of --bit-Button-border-color so a theme can set this variant apart from the other two. The Color parameter leaves it alone.",
        },
        new()
        {
            Name = "--bit-Button-text-hover-color",
            DefaultValue = "--bit-Button-hover-color",
            Description = "Foreground while hovered (pointer devices only) of a Text button alone, and the one it wears in every state with FixedColor while the fixed color variables are unset, read ahead of --bit-Button-hover-color so a theme can set this variant apart from the other two. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-Button-text-hover-background",
            DefaultValue = "--bit-Button-hover-background",
            Description = "Background while hovered (pointer devices only) of a Text button alone, read ahead of --bit-Button-hover-background so a theme can set this variant apart from the other two. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-Button-text-hover-border-color",
            DefaultValue = "--bit-Button-hover-border-color",
            Description = "Border color while hovered (pointer devices only) of a Text button alone, read ahead of --bit-Button-hover-border-color so a theme can set this variant apart from the other two. The Color parameter leaves it alone.",
        },
        new()
        {
            Name = "--bit-Button-text-active-color",
            DefaultValue = "--bit-Button-active-color",
            Description = "Foreground while pressed of a Text button alone, read ahead of --bit-Button-active-color so a theme can set this variant apart from the other two. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-Button-text-active-background",
            DefaultValue = "--bit-Button-active-background",
            Description = "Background while pressed of a Text button alone, read ahead of --bit-Button-active-background so a theme can set this variant apart from the other two. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-Button-text-active-border-color",
            DefaultValue = "--bit-Button-active-border-color",
            Description = "Border color while pressed of a Text button alone, read ahead of --bit-Button-active-border-color so a theme can set this variant apart from the other two. The Color parameter leaves it alone.",
        },
        new()
        {
            Name = "--bit-Button-text-disabled-color",
            DefaultValue = "--bit-Button-disabled-color",
            Description = "Foreground when disabled of a Text button alone, read ahead of --bit-Button-disabled-color so a theme can set this variant apart from the other two. It also draws the focus ring of such a button while AllowDisabledFocus keeps it in the tab order. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-Button-text-disabled-background",
            DefaultValue = "--bit-Button-disabled-background",
            Description = "Background when disabled of a Text button alone, read ahead of --bit-Button-disabled-background so a theme can set this variant apart from the other two. The Color parameter leaves it alone.",
        },
        new()
        {
            Name = "--bit-Button-text-disabled-border-color",
            DefaultValue = "--bit-Button-disabled-border-color",
            Description = "Border color when disabled of a Text button alone, read ahead of --bit-Button-disabled-border-color so a theme can set this variant apart from the other two. The Color parameter leaves it alone.",
        },
        new()
        {
            Name = "--bit-Button-text-fixed-color",
            DefaultValue = "--bit-Button-fixed-color",
            Description = "Foreground of a Text button with FixedColor alone, read ahead of --bit-Button-fixed-color so a theme can set this variant apart from the other two. The Color parameter wins over it.",
        },
        new()
        {
            Name = "--bit-Button-focus-color",
            DefaultValue = "--bit-clr-pri-focus",
            Description = "Color of the focus ring drawn around the button on keyboard focus. The Color parameter wins over it. While it is unset, the focus ring is the library's own --bit-shd-focus-ring, so replacing that token re-shapes it too.",
        },
        new()
        {
            Name = "--bit-Button-radius",
            DefaultValue = "--bit-shp-radius-button",
            Description = "Corner radius of the box, which the focus ring follows. The Rounded parameter wins over it.",
        },
        new()
        {
            Name = "--bit-Button-border-width",
            DefaultValue = "--bit-shp-brd-width",
            Description = "Thickness of the border on every variant.",
        },
        new()
        {
            Name = "--bit-Button-shadow",
            DefaultValue = "none",
            Description = "Elevation of the box, for a design system whose buttons are raised rather than flat. A Float or FloatAbsolute button is lifted by --bit-Button-float-shadow instead.",
        },
        new()
        {
            Name = "--bit-Button-hover-shadow",
            DefaultValue = "The resting shadow",
            Description = "Elevation of the box under the pointer, on every variant - a glow under a call to action. It falls back to --bit-Button-shadow, or to --bit-Button-float-shadow for a Float or FloatAbsolute button, and a press settles the button back to that resting shadow. The focus ring is a shadow too and replaces it while the button is focused.",
        },
        new()
        {
            Name = "--bit-Button-hover-lift",
            DefaultValue = "none",
            Description = "How far the box rises under the pointer, on every variant, as a length: 2px lifts it by 2px, and a value below 0 lifts nothing. A press keeps the lift, so the button never slides out from under the pointer pressing it, and the room the lift leaves under the button stays part of it. It moves the box by the translate property rather than a transform, so it composes with a transform of the button's own, and under reduced motion it steps there instead of gliding.",
        },
        new()
        {
            Name = "--bit-Button-padding",
            DefaultValue = "--bit-siz-ctrl-pad-y-md --bit-siz-ctrl-pad-x-md",
            Description = "Padding of the box. An icon-only button takes its vertical padding on all four sides instead. The Size parameter wins over it.",
        },
        new()
        {
            Name = "--bit-Button-min-width",
            DefaultValue = "--bit-siz-ctrl-min-width",
            Description = "Smallest width of a labeled button, for lining up a row of buttons whose labels differ in length. FullWidth and NoWrap drop it to zero unless it is set, since both size the button by its container.",
        },
        new()
        {
            Name = "--bit-Button-min-height",
            DefaultValue = "--bit-siz-ctrl-md",
            Description = "Smallest height of the box, and the smallest width of an icon-only one. It is a floor, not a height: the box still grows with a wrapped label or a secondary line. The Size parameter wins over it.",
        },
        new()
        {
            Name = "--bit-Button-gap",
            DefaultValue = "spacing(1)",
            Description = "Room between the icon and the text, and between the loading spinner and its label. The Size parameter wins over it.",
        },
        new()
        {
            Name = "--bit-Button-font-size",
            DefaultValue = "--bit-tpg-fs-sm",
            Description = "Size of the primary text. The Size parameter wins over it.",
        },
        new()
        {
            Name = "--bit-Button-secondary-font-size",
            DefaultValue = "--bit-tpg-fs-xs",
            Description = "Size of the secondary text, one ramp step below the primary text by default. The Size parameter wins over it.",
        },
        new()
        {
            Name = "--bit-Button-secondary-color",
            DefaultValue = "The button's own foreground",
            Description = "Color of the secondary line of text. It is not muted by default, since on a filled button the contrast of the smaller of the two lines is what a muted color spends first.",
        },
        new()
        {
            Name = "--bit-Button-font-weight",
            DefaultValue = "--bit-tpg-font-weight",
            Description = "Weight of both lines of text.",
        },
        new()
        {
            Name = "--bit-Button-text-transform",
            DefaultValue = "--bit-tpg-ctrl-text-transform",
            Description = "Casing of both lines of text. Set it to none to drop the uppercasing of the buttons alone, without touching the other controls that share the global token.",
        },
        new()
        {
            Name = "--bit-Button-letter-spacing",
            DefaultValue = "--bit-tpg-ctrl-letter-spacing",
            Description = "Tracking of both lines of text, which usually moves with the casing above.",
        },
        new()
        {
            Name = "--bit-Button-icon-size",
            DefaultValue = "--bit-siz-icon-md",
            Description = "Size of the icon, for a glyph, an IconUrl image and an IconTemplate alike. The Size parameter wins over it.",
        },
        new()
        {
            Name = "--bit-Button-spinner-size",
            DefaultValue = "--bit-siz-icon-md",
            Description = "Diameter of the loading spinner, the icon's size by default. The Size parameter wins over it.",
        },
        new()
        {
            Name = "--bit-Button-spinner-color",
            DefaultValue = "The button's own foreground",
            Description = "The spinner's moving arc. Reading the foreground by default is what keeps it legible over the filled background of one variant and the transparent one of the others.",
        },
        new()
        {
            Name = "--bit-Button-spinner-track-color",
            DefaultValue = "The button's own foreground at 25%",
            Description = "The ring the arc travels on.",
        },
        new()
        {
            Name = "--bit-Button-float-offset",
            DefaultValue = "1rem",
            Description = "Inset of a Float or FloatAbsolute button from the edge it is pinned to. The FloatOffset parameter writes this variable on the instance.",
        },
        new()
        {
            Name = "--bit-Button-float-shadow",
            DefaultValue = "--bit-shd-card",
            Description = "Elevation of a Float or FloatAbsolute button, which is what lifts it off the content it sits over. The focus ring is a shadow too and replaces it while the button is focused.",
        },
    ];

    private readonly BitButtonParams[] buttonParams =
    [
        new()
        {
            Size = BitSize.Small,
            Rounded = true,
            Variant = BitVariant.Outline,
            Color = BitColor.Secondary,
        }
    ];

    private bool noWrap = true;

    private bool fillLoading;
    private bool outlineLoading;
    private bool textLoading;

    private bool stylesLoading;
    private bool classesLoading;

    private bool templateLoading;

    private string? floatOffset = "63px";
    private BitPosition floatPosition = BitPosition.BottomRight;
    private readonly List<BitDropdownItem<BitPosition>> floatPositionList = Enum.GetValues<BitPosition>()
                                                                                .Cast<BitPosition>()
                                                                                .Select(enumValue => new BitDropdownItem<BitPosition>
                                                                                {
                                                                                    Value = enumValue,
                                                                                    Text = enumValue.ToString()
                                                                                })
                                                                                .ToList();

    private async Task LoadingFillClick()
    {
        fillLoading = true;
        await Task.Delay(3000);
        fillLoading = false;
    }

    private async Task LoadingOutlineClick()
    {
        outlineLoading = true;
        await Task.Delay(3000);
        outlineLoading = false;
    }

    private async Task LoadingTextClick()
    {
        textLoading = true;
        await Task.Delay(3000);
        textLoading = false;
    }

    // Finishes inside the 500ms delay of the second button, so that one never shows a spinner.
    private async Task FastOperation() => await Task.Delay(250);

    // Outlasts the same delay, so the third button shows its spinner once the 500ms are up.
    private async Task SlowOperation() => await Task.Delay(2000);

    private int autoLoadCount;
    private async Task AutoLoadingClick()
    {
        autoLoadCount++;
        await Task.Delay(3000);
    }

    private int reclickableAutoLoadCount;
    private TaskCompletionSource clickTsc = new();
    private CancellationTokenSource delayCts = new();
    private Task AutoLoadingReclick(bool isLoading)
    {
        if (isLoading)
        {
            clickTsc.TrySetException(new TaskCanceledException());
            delayCts.Cancel();
        }

        delayCts = new();
        clickTsc = new();

        reclickableAutoLoadCount++;

        _ = Task.Delay(3000, delayCts.Token).ContinueWith(async delayTask =>
        {
            await delayTask;
            clickTsc.TrySetResult();
        });

        return clickTsc.Task;
    }


    private async Task LoadingStylesClick()
    {
        stylesLoading = true;
        await Task.Delay(3000);
        stylesLoading = false;
    }

    private async Task LoadingClassesClick()
    {
        classesLoading = true;
        await Task.Delay(3000);
        classesLoading = false;
    }

    private async Task LoadingTemplateClick()
    {
        templateLoading = true;
        await Task.Delay(3000);
        templateLoading = false;
    }

    private int clickCounter;

    private int parentClickCounter;
    private int buttonClickCounter;

    private BitButton focusButtonRef = default!;

    private bool formIsValidSubmit;
    private ButtonValidationModel buttonValidationModel = new();

    private async Task HandleValidSubmit()
    {
        formIsValidSubmit = true;

        await Task.Delay(2000);

        buttonValidationModel = new();

        formIsValidSubmit = false;

        StateHasChanged();
    }

    private void HandleInvalidSubmit()
    {
        formIsValidSubmit = false;
    }

    // The native reset empties the inputs and stops there, so the bound model - and the validation state
    // built from it - would otherwise survive a reset and be submitted by the next click.
    private void ResetValidationForm()
    {
        buttonValidationModel = new();
    }

    private bool externalFormSubmitted;
    private ButtonValidationModel externalFormModel = new();

    private async Task HandleExternalFormValidSubmit()
    {
        externalFormSubmitted = true;

        await Task.Delay(2000);

        externalFormModel = new();

        externalFormSubmitted = false;

        StateHasChanged();
    }

    [Inject] private IJSRuntime _js { get; set; } = default!;
    private async Task ScrollToFloat() => await _js.ScrollToElement("example11");
}
