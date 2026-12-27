namespace Bit.BlazorUI.Demo.Client.Core.Pages.Components.Buttons.ToggleButton;

public partial class BitToggleButtonDemo
{
    private readonly List<ComponentParameter> componentParameters =
    [
        new()
        {
            Name = "AllowDisabledFocus",
            Type = "bool",
            DefaultValue = "true",
            Description = "Keeps the disabled toggle button focusable and discoverable by screen readers, rendering aria-disabled instead of the native disabled attribute. Set it to false to render the native disabled attribute and remove the toggle button from the tab order.",
        },
        new()
        {
            Name = "AriaControls",
            Type = "string?",
            DefaultValue = "null",
            Description = "The id of the element that the toggle button controls (rendered into aria-controls). Where the controlled element is a part of the page the checked state reveals, pair it with the Expanded AriaMode.",
        },
        new()
        {
            Name = "AriaDescription",
            Type = "string?",
            DefaultValue = "null",
            Description = "Detailed description of the toggle button for the benefit of screen readers (rendered into aria-describedby).",
        },
        new()
        {
            Name = "AriaHidden",
            Type = "bool",
            DefaultValue = "false",
            Description = "If true, adds an aria-hidden attribute instructing screen readers to ignore the toggle button.",
        },
        new()
        {
            Name = "AriaLabelledBy",
            Type = "string?",
            DefaultValue = "null",
            Description = "The id of the element that labels the toggle button (rendered into aria-labelledby).",
        },
        new()
        {
            Name = "AriaMode",
            Type = "BitToggleButtonAriaMode?",
            DefaultValue = "null",
            Description = "Determines which ARIA state attribute the toggle button exposes to assistive technologies. The default Auto mode drops aria-pressed when the accessible name of the toggle button changes between the two states.",
            LinkType = LinkType.Link,
            Href = "#aria-mode-enum",
        },
        new()
        {
            Name = "AutoFocus",
            Type = "bool",
            DefaultValue = "false",
            Description = "If true, the toggle button automatically receives focus when the page renders.",
        },
        new()
        {
            Name = "AutoLoading",
            Type = "bool",
            DefaultValue = "false",
            Description = "If true, enters the loading state automatically for as long as the OnClick, OnChanging and OnChange callbacks take, preventing subsequent clicks by default. ToggleAsync takes the same path.",
        },
        new()
        {
            Name = "Checked",
            Type = "bool",
            DefaultValue = "false",
            Description = "Determines if the toggle button is in the checked state.",
        },
        new()
        {
            Name = "CheckMarkIcon",
            Type = "BitIconInfo?",
            DefaultValue = "null",
            Description = "The check mark icon to display using custom CSS classes for external icon libraries. Takes precedence over CheckMarkIconName when both are set.",
        },
        new()
        {
            Name = "CheckMarkIconName",
            Type = "string?",
            DefaultValue = "null",
            Description = "The name of the check mark icon that renders in the checked state when ShowCheckMark is enabled.",
        },
        new()
        {
            Name = "ChildContent",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "The content of the toggle button.",
        },
        new()
        {
            Name = "Classes",
            Type = "BitToggleButtonClassStyles?",
            DefaultValue = "null",
            Description = "Custom CSS classes for different parts of the toggle button.",
            LinkType = LinkType.Link,
            Href = "#class-styles",
        },
        new()
        {
            Name = "Color",
            Type = "BitColor?",
            DefaultValue = "null",
            Description = "The general color of the toggle button. An explicit value wins over the --bit-ToggleButton-* color variables, the checked ones included; left unset, the toggle button is primary unless they say otherwise.",
            LinkType = LinkType.Link,
            Href = "#color-enum",
        },
        new()
        {
            Name = "DefaultChecked",
            Type = "bool?",
            DefaultValue = "null",
            Description = "Default value of the Checked parameter.",
        },
        new()
        {
            Name = "FixedCheckMark",
            Type = "bool",
            DefaultValue = "false",
            Description = "Keeps the space of the check mark reserved in the unchecked state so the content does not shift while toggling.",
        },
        new()
        {
            Name = "FixedColor",
            Type = "bool",
            DefaultValue = "false",
            Description = "Preserves the foreground color of the toggle button through hover and press. The color it holds is the one that reads against the Color role, which the Outline and Text variants otherwise only swap in once a fill appears behind the content.",
        },
        new()
        {
            Name = "FullWidth",
            Type = "bool",
            DefaultValue = "false",
            Description = "Expands the toggle button width to 100% of the available width. The minimum width of the size class goes with it, so the toggle button is never pushed out of a container narrower than the minimum.",
        },
        new()
        {
            Name = "Icon",
            Type = "BitIconInfo?",
            DefaultValue = "null",
            Description = "The icon to display using custom CSS classes for external icon libraries. Takes precedence over IconName when both are set.",
        },
        new()
        {
            Name = "IconName",
            Type = "string?",
            DefaultValue = "null",
            Description = "The icon name from built-in Fluent UI icons that renders inside the toggle button.",
        },
        new()
        {
            Name = "IconOnly",
            Type = "bool",
            DefaultValue = "false",
            Description = "Determines that only the icon should be rendered and changes the styles accordingly. The wording is not thrown away with the text: where no AriaLabel is given, the Text of the state becomes the accessible name, and a LoadingLabel is announced rather than shown beside the spinner.",
        },
        new()
        {
            Name = "IconPlacement",
            Type = "BitPlacement?",
            DefaultValue = "null",
            Description = "The position of the icon relative to the content of the toggle button. The default value is Start. Only Start and End are honoured, and they follow the reading direction; any other value leaves the icon where Start would put it.",
            LinkType = LinkType.Link,
            Href = "#placement-enum",
        },
        new()
        {
            Name = "Loading",
            Type = "bool",
            DefaultValue = "false",
            Description = "Determines whether the toggle button is in the loading state, which covers its content with a spinner and prevents subsequent clicks unless Reclickable is enabled. While the clicks are refused the toggle button renders aria-disabled beside aria-busy, and the content stays in place behind the spinner, so the accessible name does not disappear while it is busy.",
        },
        new()
        {
            Name = "LoadingDelay",
            Type = "int",
            DefaultValue = "0",
            Description = "The delay in milliseconds before the spinner appears after the toggle button enters the loading state, which keeps a fast toggle from flashing one. The click guard of the loading state applies immediately regardless of the delay.",
        },
        new()
        {
            Name = "LoadingLabel",
            Type = "string?",
            DefaultValue = "null",
            Description = "The loading label text to show next to the spinner icon. It is also announced by a live region beside the toggle button when the loading state begins. On an IconOnly toggle button the announcement is all of it: the label is not shown, since it would stretch the square while it lasts.",
        },
        new()
        {
            Name = "LoadingLabelPlacement",
            Type = "BitPlacement",
            DefaultValue = "BitPlacement.End",
            Description = "The position of the loading label in regards to the spinner icon. Only Top, Bottom, Start and End are honoured; any other value falls back to the default.",
            LinkType = LinkType.Link,
            Href = "#placement-enum",
        },
        new()
        {
            Name = "LoadingTemplate",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "The custom template used to replace the default content of the toggle button in the loading state.",
        },
        new()
        {
            Name = "NoWrap",
            Type = "bool",
            DefaultValue = "false",
            Description = "Keeps the text of the toggle button on a single line and ends it with an ellipsis where it does not fit.",
        },
        new()
        {
            Name = "OffAriaLabel",
            Type = "string?",
            DefaultValue = "null",
            Description = "The aria-label of the toggle button when it is not checked.",
        },
        new()
        {
            Name = "OffColor",
            Type = "BitColor?",
            DefaultValue = "null",
            Description = "The color of the toggle button when it is not checked. Falls back to the Color parameter when not provided. An explicit value wins over the --bit-ToggleButton-* color variables while unchecked.",
            LinkType = LinkType.Link,
            Href = "#color-enum",
        },
        new()
        {
            Name = "OffIcon",
            Type = "BitIconInfo?",
            DefaultValue = "null",
            Description = "The icon to display when the toggle button is not checked, using custom CSS classes for external icon libraries. Takes precedence over OffIconName.",
        },
        new()
        {
            Name = "OffIconName",
            Type = "string?",
            DefaultValue = "null",
            Description = "The icon from built-in Fluent UI icons when the toggle button is not checked.",
        },
        new()
        {
            Name = "OffTemplate",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "The custom content of the toggle button when it is not checked. A template that differs from the one of the other state usually changes the accessible name with it, which the automatic AriaMode cannot detect the way it detects a changing text; set AriaLabel or AriaMode to settle it.",
        },
        new()
        {
            Name = "OffText",
            Type = "string?",
            DefaultValue = "null",
            Description = "The text of the toggle button when it is not checked.",
        },
        new()
        {
            Name = "OffTitle",
            Type = "string?",
            DefaultValue = "null",
            Description = "The title of the toggle button when it is not checked. With no other wording to name the toggle button, the tooltip becomes its accessible name, so a title that differs per state suppresses aria-pressed just as a per-state text does.",
        },
        new()
        {
            Name = "OffVariant",
            Type = "BitVariant?",
            DefaultValue = "null",
            Description = "The visual variant of the toggle button when it is not checked. Falls back to the Variant parameter when not provided.",
            LinkType = LinkType.Link,
            Href = "#variant-enum",
        },
        new()
        {
            Name = "OnAriaLabel",
            Type = "string?",
            DefaultValue = "null",
            Description = "The aria-label of the toggle button when it is checked.",
        },
        new()
        {
            Name = "OnChange",
            Type = "EventCallback<bool>",
            Description = "Callback for when the Checked value has changed.",
        },
        new()
        {
            Name = "OnChanging",
            Type = "EventCallback<BitToggleButtonChangeArgs>",
            Description = "Callback invoked before the checked state changes, letting the change be cancelled by setting Cancel on its arguments.",
            LinkType = LinkType.Link,
            Href = "#change-args",
        },
        new()
        {
            Name = "OnClick",
            Type = "EventCallback<MouseEventArgs>",
            Description = "Callback for when the toggle button is clicked.",
        },
        new()
        {
            Name = "OnColor",
            Type = "BitColor?",
            DefaultValue = "null",
            Description = "The color of the toggle button when it is checked. Falls back to the Color parameter when not provided. An explicit value wins over the --bit-ToggleButton-checked-* color variables while checked.",
            LinkType = LinkType.Link,
            Href = "#color-enum",
        },
        new()
        {
            Name = "OnIcon",
            Type = "BitIconInfo?",
            DefaultValue = "null",
            Description = "The icon to display when the toggle button is checked, using custom CSS classes for external icon libraries. Takes precedence over OnIconName.",
        },
        new()
        {
            Name = "OnIconName",
            Type = "string?",
            DefaultValue = "null",
            Description = "The icon from built-in Fluent UI icons when the toggle button is checked.",
        },
        new()
        {
            Name = "OnTemplate",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "The custom content of the toggle button when it is checked. A template that differs from the one of the other state usually changes the accessible name with it, which the automatic AriaMode cannot detect the way it detects a changing text; set AriaLabel or AriaMode to settle it.",
        },
        new()
        {
            Name = "OnText",
            Type = "string?",
            DefaultValue = "null",
            Description = "The text of the toggle button when it is checked.",
        },
        new()
        {
            Name = "OnTitle",
            Type = "string?",
            DefaultValue = "null",
            Description = "The title of the toggle button when it is checked. With no other wording to name the toggle button, the tooltip becomes its accessible name, so a title that differs per state suppresses aria-pressed just as a per-state text does.",
        },
        new()
        {
            Name = "OnVariant",
            Type = "BitVariant?",
            DefaultValue = "null",
            Description = "The visual variant of the toggle button when it is checked. Falls back to the Variant parameter when not provided.",
            LinkType = LinkType.Link,
            Href = "#variant-enum",
        },
        new()
        {
            Name = "Reclickable",
            Type = "bool",
            DefaultValue = "false",
            Description = "Enables re-clicking while the toggle button is in the loading state. A loading toggle button otherwise stops responding to the pointer altogether, keeping neither the hover shade nor the pointer cursor of a control that takes clicks.",
        },
        new()
        {
            Name = "ShowCheckMark",
            Type = "bool",
            DefaultValue = "false",
            Description = "Renders a check mark in the checked state so the state is not conveyed by color alone, which is also what keeps the state readable in Windows High Contrast. It is part of the default body, so a toggle button given a template renders none.",
        },
        new()
        {
            Name = "Size",
            Type = "BitSize?",
            DefaultValue = "null",
            Description = "The size of the toggle button. An explicit value wins over the --bit-ToggleButton-* size variables; left unset, the toggle button is medium unless they say otherwise.",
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
            Type = "BitToggleButtonClassStyles?",
            DefaultValue = "null",
            Description = "Custom CSS styles for different parts of the toggle button.",
            Href = "#class-styles",
            LinkType = LinkType.Link,
        },
        new()
        {
            Name = "Text",
            Type = "string?",
            DefaultValue = "null",
            Description = "The text of the toggle button.",
        },
        new()
        {
            Name = "Title",
            Type = "string?",
            DefaultValue = "null",
            Description = "The title to show when the mouse is placed on the toggle button.",
        },
        new()
        {
            Name = "Variant",
            Type = "BitVariant?",
            DefaultValue = "null",
            Description = "The visual variant of the toggle button.",
            LinkType = LinkType.Link,
            Href = "#variant-enum",
        },
    ];

    private readonly List<ComponentParameter> componentPublicMembers =
    [
        new()
        {
            Name = "FocusAsync",
            Type = "ValueTask",
            Description = "Gives focus to the root element of the toggle button.",
        },
        new()
        {
            Name = "ToggleAsync",
            Type = "Task",
            Description = "Toggles the checked state of the toggle button, going through the same cancellation and change notification path a click does.",
        },
    ];

    private readonly List<ComponentCssVariable> componentCssVariables =
    [
        new()
        {
            Name = "--bit-ToggleButton-color",
            DefaultValue = "Per Variant: --bit-clr-pri-text (Fill), --bit-clr-pri (Outline, Text)",
            Description = "Foreground of the unchecked toggle button at rest. The checked state paints its own, so setting this one alone never changes how the state reads. The Color parameter (or OffColor) wins over it. Shared by the three variants: --bit-ToggleButton-fill-color, --bit-ToggleButton-outline-color and --bit-ToggleButton-text-color are read ahead of it.",
        },
        new()
        {
            Name = "--bit-ToggleButton-background",
            DefaultValue = "Per Variant: --bit-clr-pri (Fill), transparent (Outline, Text)",
            Description = "Background of the unchecked toggle button at rest, and the fallback of its resting border color. The Color parameter (or OffColor) wins over it in Fill; the transparent background of Outline and Text is its alone. Shared by the three variants: --bit-ToggleButton-fill-background, --bit-ToggleButton-outline-background and --bit-ToggleButton-text-background are read ahead of it.",
        },
        new()
        {
            Name = "--bit-ToggleButton-border-color",
            DefaultValue = "--bit-ToggleButton-background, then per Variant",
            Description = "Border color of the unchecked toggle button at rest. The Outline variant is the one that draws it in the role color while the background stays transparent. The Color parameter (or OffColor) wins over it, except over the transparent border of Text. Shared by the three variants: --bit-ToggleButton-fill-border-color, --bit-ToggleButton-outline-border-color and --bit-ToggleButton-text-border-color are read ahead of it.",
        },
        new()
        {
            Name = "--bit-ToggleButton-hover-color",
            DefaultValue = "Per Variant: the resting foreground (Fill), --bit-clr-pri-text (Outline, Text)",
            Description = "Foreground while hovered, on pointer devices only, and the one an unchecked Outline or Text toggle button with FixedColor wears in every state while --bit-ToggleButton-fixed-color is unset. The Color parameter (or OffColor) wins over it. Shared by the three variants: --bit-ToggleButton-fill-hover-color, --bit-ToggleButton-outline-hover-color and --bit-ToggleButton-text-hover-color are read ahead of it.",
        },
        new()
        {
            Name = "--bit-ToggleButton-hover-background",
            DefaultValue = "--bit-clr-pri-hover",
            Description = "Background while hovered, and the fallback of the hovered border color. The Color parameter (or OffColor) wins over it. Shared by the three variants: --bit-ToggleButton-fill-hover-background, --bit-ToggleButton-outline-hover-background and --bit-ToggleButton-text-hover-background are read ahead of it.",
        },
        new()
        {
            Name = "--bit-ToggleButton-hover-border-color",
            DefaultValue = "--bit-ToggleButton-hover-background",
            Description = "Border color while hovered. Set it on its own to keep an outline steady under a changing background. The Color parameter (or OffColor) wins over it. Shared by the three variants: --bit-ToggleButton-fill-hover-border-color, --bit-ToggleButton-outline-hover-border-color and --bit-ToggleButton-text-hover-border-color are read ahead of it.",
        },
        new()
        {
            Name = "--bit-ToggleButton-active-color",
            DefaultValue = "--bit-ToggleButton-hover-color",
            Description = "Foreground while pressed. The Color parameter (or OffColor) wins over it. Shared by the three variants: --bit-ToggleButton-fill-active-color, --bit-ToggleButton-outline-active-color and --bit-ToggleButton-text-active-color are read ahead of it.",
        },
        new()
        {
            Name = "--bit-ToggleButton-active-background",
            DefaultValue = "--bit-clr-pri-active",
            Description = "Background while pressed, and the fallback of the pressed border color. The Color parameter (or OffColor) wins over it. Shared by the three variants: --bit-ToggleButton-fill-active-background, --bit-ToggleButton-outline-active-background and --bit-ToggleButton-text-active-background are read ahead of it.",
        },
        new()
        {
            Name = "--bit-ToggleButton-active-border-color",
            DefaultValue = "--bit-ToggleButton-active-background",
            Description = "Border color while pressed. The Color parameter (or OffColor) wins over it. Shared by the three variants: --bit-ToggleButton-fill-active-border-color, --bit-ToggleButton-outline-active-border-color and --bit-ToggleButton-text-active-border-color are read ahead of it.",
        },
        new()
        {
            Name = "--bit-ToggleButton-checked-color",
            DefaultValue = "--bit-clr-pri-text",
            Description = "Foreground while checked, in every variant. The Color parameter (or OnColor) wins over it.",
        },
        new()
        {
            Name = "--bit-ToggleButton-checked-hover-color",
            DefaultValue = "--bit-ToggleButton-checked-color",
            Description = "Foreground while checked and hovered, on pointer devices only. The Color parameter (or OnColor) wins over it.",
        },
        new()
        {
            Name = "--bit-ToggleButton-checked-active-color",
            DefaultValue = "--bit-ToggleButton-checked-hover-color",
            Description = "Foreground while checked and pressed. The Color parameter (or OnColor) wins over it.",
        },
        new()
        {
            Name = "--bit-ToggleButton-checked-background",
            DefaultValue = "--bit-clr-pri-dark",
            Description = "Background while checked, and the fallback of the checked border color. It is what separates the two states visually, so it stays worth keeping distinct from the resting background. The Color parameter (or OnColor) wins over it.",
        },
        new()
        {
            Name = "--bit-ToggleButton-checked-border-color",
            DefaultValue = "--bit-ToggleButton-checked-background",
            Description = "Border color while checked. The Color parameter (or OnColor) wins over it.",
        },
        new()
        {
            Name = "--bit-ToggleButton-checked-hover-background",
            DefaultValue = "--bit-clr-pri-dark-hover",
            Description = "Background while checked and hovered. The Color parameter (or OnColor) wins over it.",
        },
        new()
        {
            Name = "--bit-ToggleButton-checked-hover-border-color",
            DefaultValue = "--bit-ToggleButton-checked-hover-background",
            Description = "Border color while checked and hovered. The Color parameter (or OnColor) wins over it.",
        },
        new()
        {
            Name = "--bit-ToggleButton-checked-active-background",
            DefaultValue = "--bit-clr-pri-dark-active",
            Description = "Background while checked and pressed. The Color parameter (or OnColor) wins over it.",
        },
        new()
        {
            Name = "--bit-ToggleButton-checked-active-border-color",
            DefaultValue = "--bit-ToggleButton-checked-active-background",
            Description = "Border color while checked and pressed. The Color parameter (or OnColor) wins over it.",
        },
        new()
        {
            Name = "--bit-ToggleButton-disabled-color",
            DefaultValue = "--bit-clr-pri-dis-text",
            Description = "Foreground when Disabled is true; also the focus ring color of a disabled toggle button kept focusable with AllowDisabledFocus. The Color parameter (or OnColor / OffColor) wins over it. Shared by the three variants: --bit-ToggleButton-fill-disabled-color, --bit-ToggleButton-outline-disabled-color and --bit-ToggleButton-text-disabled-color are read ahead of it.",
        },
        new()
        {
            Name = "--bit-ToggleButton-disabled-background",
            DefaultValue = "Per Variant: --bit-clr-pri-dis (Fill), transparent (Outline, Text)",
            Description = "Background when Disabled is true. The Color parameter (or OnColor / OffColor) wins over it in Fill; the transparent background of Outline and Text is its alone. Shared by the three variants: --bit-ToggleButton-fill-disabled-background, --bit-ToggleButton-outline-disabled-background and --bit-ToggleButton-text-disabled-background are read ahead of it.",
        },
        new()
        {
            Name = "--bit-ToggleButton-disabled-border-color",
            DefaultValue = "--bit-ToggleButton-disabled-background, then per Variant",
            Description = "Border color when Disabled is true. The Color parameter (or OnColor / OffColor) wins over it, except over the transparent border of Text. Shared by the three variants: --bit-ToggleButton-fill-disabled-border-color, --bit-ToggleButton-outline-disabled-border-color and --bit-ToggleButton-text-disabled-border-color are read ahead of it.",
        },
        new()
        {
            Name = "--bit-ToggleButton-fixed-color",
            DefaultValue = "Per Variant: the resting foreground (Fill), the hover foreground (Outline, Text)",
            Description = "Foreground of an unchecked toggle button with FixedColor, in every state but the disabled one, so a theme can set the hover color of its ordinary toggle buttons without recoloring the fixed ones. A checked one holds --bit-ToggleButton-checked-color instead. The Color parameter (or OffColor) wins over it. Shared by the three variants: --bit-ToggleButton-fill-fixed-color, --bit-ToggleButton-outline-fixed-color and --bit-ToggleButton-text-fixed-color are read ahead of it.",
        },
        new()
        {
            Name = "--bit-ToggleButton-fill-color",
            DefaultValue = "--bit-ToggleButton-color",
            Description = "Foreground at rest of an unchecked Fill toggle button alone, read ahead of --bit-ToggleButton-color so a theme can set this variant apart from the other two. The Color parameter (or OffColor) wins over it.",
        },
        new()
        {
            Name = "--bit-ToggleButton-fill-background",
            DefaultValue = "--bit-ToggleButton-background",
            Description = "Background at rest of an unchecked Fill toggle button alone, read ahead of --bit-ToggleButton-background so a theme can set this variant apart from the other two. The Color parameter (or OffColor) wins over it.",
        },
        new()
        {
            Name = "--bit-ToggleButton-fill-border-color",
            DefaultValue = "--bit-ToggleButton-border-color",
            Description = "Border color at rest of an unchecked Fill toggle button alone, read ahead of --bit-ToggleButton-border-color so a theme can set this variant apart from the other two. The Color parameter (or OffColor) wins over it.",
        },
        new()
        {
            Name = "--bit-ToggleButton-fill-hover-color",
            DefaultValue = "--bit-ToggleButton-hover-color",
            Description = "Foreground while hovered (pointer devices only) of an unchecked Fill toggle button alone, read ahead of --bit-ToggleButton-hover-color so a theme can set this variant apart from the other two. The Color parameter (or OffColor) wins over it.",
        },
        new()
        {
            Name = "--bit-ToggleButton-fill-hover-background",
            DefaultValue = "--bit-ToggleButton-hover-background",
            Description = "Background while hovered (pointer devices only) of an unchecked Fill toggle button alone, read ahead of --bit-ToggleButton-hover-background so a theme can set this variant apart from the other two. The Color parameter (or OffColor) wins over it.",
        },
        new()
        {
            Name = "--bit-ToggleButton-fill-hover-border-color",
            DefaultValue = "--bit-ToggleButton-hover-border-color",
            Description = "Border color while hovered (pointer devices only) of an unchecked Fill toggle button alone, read ahead of --bit-ToggleButton-hover-border-color so a theme can set this variant apart from the other two. The Color parameter (or OffColor) wins over it.",
        },
        new()
        {
            Name = "--bit-ToggleButton-fill-active-color",
            DefaultValue = "--bit-ToggleButton-active-color",
            Description = "Foreground while pressed of an unchecked Fill toggle button alone, read ahead of --bit-ToggleButton-active-color so a theme can set this variant apart from the other two. The Color parameter (or OffColor) wins over it.",
        },
        new()
        {
            Name = "--bit-ToggleButton-fill-active-background",
            DefaultValue = "--bit-ToggleButton-active-background",
            Description = "Background while pressed of an unchecked Fill toggle button alone, read ahead of --bit-ToggleButton-active-background so a theme can set this variant apart from the other two. The Color parameter (or OffColor) wins over it.",
        },
        new()
        {
            Name = "--bit-ToggleButton-fill-active-border-color",
            DefaultValue = "--bit-ToggleButton-active-border-color",
            Description = "Border color while pressed of an unchecked Fill toggle button alone, read ahead of --bit-ToggleButton-active-border-color so a theme can set this variant apart from the other two. The Color parameter (or OffColor) wins over it.",
        },
        new()
        {
            Name = "--bit-ToggleButton-fill-disabled-color",
            DefaultValue = "--bit-ToggleButton-disabled-color",
            Description = "Foreground when disabled of an unchecked Fill toggle button alone, read ahead of --bit-ToggleButton-disabled-color so a theme can set this variant apart from the other two. It also draws the focus ring of a disabled toggle button of this variant, checked or not, while AllowDisabledFocus keeps it in the tab order. The Color parameter (or OnColor / OffColor) wins over it.",
        },
        new()
        {
            Name = "--bit-ToggleButton-fill-disabled-background",
            DefaultValue = "--bit-ToggleButton-disabled-background",
            Description = "Background when disabled of an unchecked Fill toggle button alone, read ahead of --bit-ToggleButton-disabled-background so a theme can set this variant apart from the other two. The Color parameter (or OnColor / OffColor) wins over it.",
        },
        new()
        {
            Name = "--bit-ToggleButton-fill-disabled-border-color",
            DefaultValue = "--bit-ToggleButton-disabled-border-color",
            Description = "Border color when disabled of an unchecked Fill toggle button alone, read ahead of --bit-ToggleButton-disabled-border-color so a theme can set this variant apart from the other two. The Color parameter (or OnColor / OffColor) wins over it.",
        },
        new()
        {
            Name = "--bit-ToggleButton-fill-fixed-color",
            DefaultValue = "--bit-ToggleButton-fixed-color",
            Description = "Foreground of an unchecked Fill toggle button with FixedColor alone, read ahead of --bit-ToggleButton-fixed-color so a theme can set this variant apart from the other two. The Color parameter (or OffColor) wins over it.",
        },
        new()
        {
            Name = "--bit-ToggleButton-outline-color",
            DefaultValue = "--bit-ToggleButton-color",
            Description = "Foreground at rest of an unchecked Outline toggle button alone, read ahead of --bit-ToggleButton-color so a theme can set this variant apart from the other two. The Color parameter (or OffColor) wins over it.",
        },
        new()
        {
            Name = "--bit-ToggleButton-outline-background",
            DefaultValue = "--bit-ToggleButton-background",
            Description = "Background at rest of an unchecked Outline toggle button alone, read ahead of --bit-ToggleButton-background so a theme can set this variant apart from the other two. The Color parameter (or OffColor) leaves it alone.",
        },
        new()
        {
            Name = "--bit-ToggleButton-outline-border-color",
            DefaultValue = "--bit-ToggleButton-border-color",
            Description = "Border color at rest of an unchecked Outline toggle button alone, read ahead of --bit-ToggleButton-border-color so a theme can set this variant apart from the other two. The Color parameter (or OffColor) wins over it.",
        },
        new()
        {
            Name = "--bit-ToggleButton-outline-hover-color",
            DefaultValue = "--bit-ToggleButton-hover-color",
            Description = "Foreground while hovered (pointer devices only) of an unchecked Outline toggle button alone, and the one it wears in every state with FixedColor while the fixed color variables are unset, read ahead of --bit-ToggleButton-hover-color so a theme can set this variant apart from the other two. The Color parameter (or OffColor) wins over it.",
        },
        new()
        {
            Name = "--bit-ToggleButton-outline-hover-background",
            DefaultValue = "--bit-ToggleButton-hover-background",
            Description = "Background while hovered (pointer devices only) of an unchecked Outline toggle button alone, read ahead of --bit-ToggleButton-hover-background so a theme can set this variant apart from the other two. The Color parameter (or OffColor) wins over it.",
        },
        new()
        {
            Name = "--bit-ToggleButton-outline-hover-border-color",
            DefaultValue = "--bit-ToggleButton-hover-border-color",
            Description = "Border color while hovered (pointer devices only) of an unchecked Outline toggle button alone, read ahead of --bit-ToggleButton-hover-border-color so a theme can set this variant apart from the other two. The Color parameter (or OffColor) wins over it.",
        },
        new()
        {
            Name = "--bit-ToggleButton-outline-active-color",
            DefaultValue = "--bit-ToggleButton-active-color",
            Description = "Foreground while pressed of an unchecked Outline toggle button alone, read ahead of --bit-ToggleButton-active-color so a theme can set this variant apart from the other two. The Color parameter (or OffColor) wins over it.",
        },
        new()
        {
            Name = "--bit-ToggleButton-outline-active-background",
            DefaultValue = "--bit-ToggleButton-active-background",
            Description = "Background while pressed of an unchecked Outline toggle button alone, read ahead of --bit-ToggleButton-active-background so a theme can set this variant apart from the other two. The Color parameter (or OffColor) wins over it.",
        },
        new()
        {
            Name = "--bit-ToggleButton-outline-active-border-color",
            DefaultValue = "--bit-ToggleButton-active-border-color",
            Description = "Border color while pressed of an unchecked Outline toggle button alone, read ahead of --bit-ToggleButton-active-border-color so a theme can set this variant apart from the other two. The Color parameter (or OffColor) wins over it.",
        },
        new()
        {
            Name = "--bit-ToggleButton-outline-disabled-color",
            DefaultValue = "--bit-ToggleButton-disabled-color",
            Description = "Foreground when disabled of an unchecked Outline toggle button alone, read ahead of --bit-ToggleButton-disabled-color so a theme can set this variant apart from the other two. It also draws the focus ring of a disabled toggle button of this variant, checked or not, while AllowDisabledFocus keeps it in the tab order. The Color parameter (or OnColor / OffColor) wins over it.",
        },
        new()
        {
            Name = "--bit-ToggleButton-outline-disabled-background",
            DefaultValue = "--bit-ToggleButton-disabled-background",
            Description = "Background when disabled of an unchecked Outline toggle button alone, read ahead of --bit-ToggleButton-disabled-background so a theme can set this variant apart from the other two. The Color parameter (or OnColor / OffColor) leaves it alone.",
        },
        new()
        {
            Name = "--bit-ToggleButton-outline-disabled-border-color",
            DefaultValue = "--bit-ToggleButton-disabled-border-color",
            Description = "Border color when disabled of an unchecked Outline toggle button alone, read ahead of --bit-ToggleButton-disabled-border-color so a theme can set this variant apart from the other two. The Color parameter (or OnColor / OffColor) wins over it.",
        },
        new()
        {
            Name = "--bit-ToggleButton-outline-fixed-color",
            DefaultValue = "--bit-ToggleButton-fixed-color",
            Description = "Foreground of an unchecked Outline toggle button with FixedColor alone, read ahead of --bit-ToggleButton-fixed-color so a theme can set this variant apart from the other two. The Color parameter (or OffColor) wins over it.",
        },
        new()
        {
            Name = "--bit-ToggleButton-text-color",
            DefaultValue = "--bit-ToggleButton-color",
            Description = "Foreground at rest of an unchecked Text toggle button alone, read ahead of --bit-ToggleButton-color so a theme can set this variant apart from the other two. The Color parameter (or OffColor) wins over it.",
        },
        new()
        {
            Name = "--bit-ToggleButton-text-background",
            DefaultValue = "--bit-ToggleButton-background",
            Description = "Background at rest of an unchecked Text toggle button alone, read ahead of --bit-ToggleButton-background so a theme can set this variant apart from the other two. The Color parameter (or OffColor) leaves it alone.",
        },
        new()
        {
            Name = "--bit-ToggleButton-text-border-color",
            DefaultValue = "--bit-ToggleButton-border-color",
            Description = "Border color at rest of an unchecked Text toggle button alone, read ahead of --bit-ToggleButton-border-color so a theme can set this variant apart from the other two. The Color parameter (or OffColor) leaves it alone.",
        },
        new()
        {
            Name = "--bit-ToggleButton-text-hover-color",
            DefaultValue = "--bit-ToggleButton-hover-color",
            Description = "Foreground while hovered (pointer devices only) of an unchecked Text toggle button alone, and the one it wears in every state with FixedColor while the fixed color variables are unset, read ahead of --bit-ToggleButton-hover-color so a theme can set this variant apart from the other two. The Color parameter (or OffColor) wins over it.",
        },
        new()
        {
            Name = "--bit-ToggleButton-text-hover-background",
            DefaultValue = "--bit-ToggleButton-hover-background",
            Description = "Background while hovered (pointer devices only) of an unchecked Text toggle button alone, read ahead of --bit-ToggleButton-hover-background so a theme can set this variant apart from the other two. The Color parameter (or OffColor) wins over it.",
        },
        new()
        {
            Name = "--bit-ToggleButton-text-hover-border-color",
            DefaultValue = "--bit-ToggleButton-hover-border-color",
            Description = "Border color while hovered (pointer devices only) of an unchecked Text toggle button alone, read ahead of --bit-ToggleButton-hover-border-color so a theme can set this variant apart from the other two. The Color parameter (or OffColor) wins over it.",
        },
        new()
        {
            Name = "--bit-ToggleButton-text-active-color",
            DefaultValue = "--bit-ToggleButton-active-color",
            Description = "Foreground while pressed of an unchecked Text toggle button alone, read ahead of --bit-ToggleButton-active-color so a theme can set this variant apart from the other two. The Color parameter (or OffColor) wins over it.",
        },
        new()
        {
            Name = "--bit-ToggleButton-text-active-background",
            DefaultValue = "--bit-ToggleButton-active-background",
            Description = "Background while pressed of an unchecked Text toggle button alone, read ahead of --bit-ToggleButton-active-background so a theme can set this variant apart from the other two. The Color parameter (or OffColor) wins over it.",
        },
        new()
        {
            Name = "--bit-ToggleButton-text-active-border-color",
            DefaultValue = "--bit-ToggleButton-active-border-color",
            Description = "Border color while pressed of an unchecked Text toggle button alone, read ahead of --bit-ToggleButton-active-border-color so a theme can set this variant apart from the other two. The Color parameter (or OffColor) wins over it.",
        },
        new()
        {
            Name = "--bit-ToggleButton-text-disabled-color",
            DefaultValue = "--bit-ToggleButton-disabled-color",
            Description = "Foreground when disabled of an unchecked Text toggle button alone, read ahead of --bit-ToggleButton-disabled-color so a theme can set this variant apart from the other two. It also draws the focus ring of a disabled toggle button of this variant, checked or not, while AllowDisabledFocus keeps it in the tab order. The Color parameter (or OnColor / OffColor) wins over it.",
        },
        new()
        {
            Name = "--bit-ToggleButton-text-disabled-background",
            DefaultValue = "--bit-ToggleButton-disabled-background",
            Description = "Background when disabled of an unchecked Text toggle button alone, read ahead of --bit-ToggleButton-disabled-background so a theme can set this variant apart from the other two. The Color parameter (or OnColor / OffColor) leaves it alone.",
        },
        new()
        {
            Name = "--bit-ToggleButton-text-disabled-border-color",
            DefaultValue = "--bit-ToggleButton-disabled-border-color",
            Description = "Border color when disabled of an unchecked Text toggle button alone, read ahead of --bit-ToggleButton-disabled-border-color so a theme can set this variant apart from the other two. The Color parameter (or OnColor / OffColor) leaves it alone.",
        },
        new()
        {
            Name = "--bit-ToggleButton-text-fixed-color",
            DefaultValue = "--bit-ToggleButton-fixed-color",
            Description = "Foreground of an unchecked Text toggle button with FixedColor alone, read ahead of --bit-ToggleButton-fixed-color so a theme can set this variant apart from the other two. The Color parameter (or OffColor) wins over it.",
        },
        new()
        {
            Name = "--bit-ToggleButton-checked-disabled-opacity",
            DefaultValue = "--bit-opa-dis",
            Description = "Dimming of a disabled toggle button that is checked. It keeps the checked colors rather than taking the disabled ones, since a setting greyed out at \"on\" and one greyed out at \"off\" are different facts, so the disabled variables above do not reach it; set it to 1 to remove the dimming and leave it in its checked colors at full strength, and restyle it through the checked variables.",
        },
        new()
        {
            Name = "--bit-ToggleButton-focus-color",
            DefaultValue = "--bit-clr-pri-focus",
            Description = "Color of the keyboard focus ring. The Color parameter (or OnColor / OffColor) wins over it. While it is unset, the focus ring is the library's own --bit-shd-focus-ring, so replacing that token re-shapes it too.",
        },
        new()
        {
            Name = "--bit-ToggleButton-radius",
            DefaultValue = "--bit-shp-radius-button",
            Description = "Corner radius of the box, which the background and the focus ring follow. Set it to 999px for the pill-shaped toggle buttons of a filter row.",
        },
        new()
        {
            Name = "--bit-ToggleButton-border-width",
            DefaultValue = "--bit-shp-brd-width",
            Description = "Thickness of the border. The Fill and Text variants draw theirs in the background color, so thickening it only shows on Outline unless a border color is set with it.",
        },
        new()
        {
            Name = "--bit-ToggleButton-min-width",
            DefaultValue = "--bit-siz-ctrl-min-width",
            Description = "Smallest width of the box. An icon-only toggle button falls back to its minimum height rather than to the control minimum, which is what keeps it square, and a FullWidth one drops the minimum altogether, since a button measured by its container should not be pushed out of one narrower than it. A value set here is honoured in both cases.",
        },
        new()
        {
            Name = "--bit-ToggleButton-min-height",
            DefaultValue = "--bit-siz-ctrl-md",
            Description = "Smallest height of the box, which is what lines a toggle button up with the other controls of its size and keeps the smallest one above the 24px minimum pointer target of WCAG 2.2. It is a floor, not a height: a wrapped label still grows the box. It is also the minimum width of an icon-only toggle button. The Size parameter wins over it.",
        },
        new()
        {
            Name = "--bit-ToggleButton-padding",
            DefaultValue = "--bit-siz-ctrl-pad-y-md --bit-siz-ctrl-pad-x-md, --bit-siz-ctrl-pad-y-md when icon-only",
            Description = "Padding of the box. The Size parameter wins over it.",
        },
        new()
        {
            Name = "--bit-ToggleButton-gap",
            DefaultValue = "spacing(0.5), 0 when there is no text",
            Description = "Room between the check mark, the icon and the text.",
        },
        new()
        {
            Name = "--bit-ToggleButton-font-size",
            DefaultValue = "--bit-tpg-fs-sm",
            Description = "Font size of the text. The Size parameter wins over it.",
        },
        new()
        {
            Name = "--bit-ToggleButton-font-weight",
            DefaultValue = "--bit-tpg-font-weight",
            Description = "Font weight of the text. Raising it on the checked state alone is not possible from here, since one box carries both states; use Styles.Checked for that.",
        },
        new()
        {
            Name = "--bit-ToggleButton-icon-size",
            DefaultValue = "The text size, or spacing(2.35) when icon-only",
            Description = "Size of the icon and the check mark. With a label beside it the glyph rides the text by default, which is what keeps the two lined up at any font scale. The Size parameter wins over it on an icon-only toggle button.",
        },
        new()
        {
            Name = "--bit-ToggleButton-spinner-size",
            DefaultValue = "spacing(2.35)",
            Description = "Diameter of the spinner shown in the loading state. The Size parameter wins over it.",
        },
        new()
        {
            Name = "--bit-ToggleButton-loading-label-font-size",
            DefaultValue = "--bit-tpg-fs-xs",
            Description = "Font size of the LoadingLabel beside the spinner, one step of the ramp below the text of the toggle button. The Size parameter wins over it.",
        },
    ];

    private readonly List<ComponentSubClass> componentSubClasses =
    [
        new()
        {
            Id = "class-styles",
            Title = "BitToggleButtonClassStyles",
            Parameters =
            [
               new()
               {
                   Name = "Root",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the root element of the BitToggleButton.",
               },
               new()
               {
                   Name = "CheckMark",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the check mark element of the BitToggleButton.",
               },
               new()
               {
                   Name = "Checked",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the checked state of the BitToggleButton.",
               },
               new()
               {
                   Name = "HiddenContent",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the container of the hidden content of the BitToggleButton in the loading state.",
               },
               new()
               {
                   Name = "Icon",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the icon element of the BitToggleButton.",
               },
               new()
               {
                   Name = "LoadingContainer",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the loading container of the BitToggleButton.",
               },
               new()
               {
                   Name = "LoadingLabel",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the loading label of the BitToggleButton.",
               },
               new()
               {
                   Name = "Spinner",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the loading spinner of the BitToggleButton.",
               },
               new()
               {
                   Name = "Text",
                   Type = "string?",
                   DefaultValue = "null",
                   Description = "Custom CSS classes/styles for the text element of the BitToggleButton.",
               }
            ]
        },
        new()
        {
            Id = "change-args",
            Title = "BitToggleButtonChangeArgs",
            Description = "The arguments of the OnChanging callback of the BitToggleButton.",
            Parameters =
            [
                new()
                {
                    Name = "Value",
                    Type = "bool",
                    DefaultValue = "false",
                    Description = "The checked state the toggle button is about to move to.",
                },
                new()
                {
                    Name = "Cancel",
                    Type = "bool",
                    DefaultValue = "false",
                    Description = "Set to true to cancel the change and keep the current checked state.",
                }
            ]
        }
    ];

    private readonly List<ComponentSubEnum> componentSubEnums =
    [
        new()
        {
            Id = "aria-mode-enum",
            Name = "BitToggleButtonAriaMode",
            Description = "Determines which ARIA state attribute the toggle button exposes to assistive technologies.",
            Items =
            [
                new()
                {
                    Name= "Auto",
                    Description="Renders aria-pressed, unless the accessible name of the toggle button changes between the checked and unchecked states, in which case no state attribute is rendered.",
                    Value="0",
                },
                new()
                {
                    Name= "Pressed",
                    Description="Always renders aria-pressed, even when the accessible name changes between the two states.",
                    Value="1",
                },
                new()
                {
                    Name= "Switch",
                    Description="Renders role=\"switch\" along with aria-checked instead of aria-pressed.",
                    Value="2",
                },
                new()
                {
                    Name= "None",
                    Description="Renders no state attribute at all, for content that already conveys the state.",
                    Value="3",
                },
                new()
                {
                    Name= "Expanded",
                    Description="Renders aria-expanded instead of aria-pressed, for a toggle button whose checked state is another part of the page being shown.",
                    Value="4",
                }
            ]
        },
        DemoSharedEnums.BitColor(),
        DemoSharedEnums.BitPlacement(),
        DemoSharedEnums.BitSize(),
        DemoSharedEnums.BitVariant()
    ];



    private bool twoWayBoundValue;
    private bool onChangeValue;
    private BitToggleButton programmaticToggleRef = default!;

    private int clickCounter;
    private bool allowChange;
    private int cancelledCounter;
    private int containerClickCounter;

    private bool isLoading;
    private int reclickCounter;
    private int blockedClickCounter;

    private bool detailsVisible;
    private bool statusBarVisible;

    private readonly BitToggleButtonParams[] toolbarToggleButtonParams =
    [
        new()
        {
            IconOnly = true,
            Variant = BitVariant.Outline
        }
    ];

    private readonly BitToggleButtonParams[] checkedToggleButtonParams =
    [
        new()
        {
            DefaultChecked = true,
            Variant = BitVariant.Outline
        }
    ];



    private async Task FocusTheToggleButton() => await programmaticToggleRef.FocusAsync();

    private void HandleOnChanging(BitToggleButtonChangeArgs args)
    {
        if (allowChange) return;

        args.Cancel = true;
        cancelledCounter++;
    }

    private async Task HandleAutoLoadingChange()
    {
        // stands in for persisting the new state somewhere slow
        await Task.Delay(2000);
    }
}
