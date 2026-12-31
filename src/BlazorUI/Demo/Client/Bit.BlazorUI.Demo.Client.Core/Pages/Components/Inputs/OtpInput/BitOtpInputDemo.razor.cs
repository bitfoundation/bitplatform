using Microsoft.AspNetCore.Components.Web;

namespace Bit.BlazorUI.Demo.Client.Core.Pages.Components.Inputs.OtpInput;

public partial class BitOtpInputDemo
{
    private readonly List<ComponentParameter> componentParameters =
    [
        new()
        {
            Name = "Accent",
            Type = "BitColor?",
            DefaultValue = "null",
            Description = "The color of the focused input's border and focus ring, and of the loading bar. The error state wins over it. An explicit value wins over --bit-OtpInput-focus-border-color, --bit-OtpInput-focus-color and --bit-OtpInput-loader-color; left unset, the accent is primary unless they say otherwise.",
            LinkType = LinkType.Link,
            Href = "#color-enum",
        },
        new()
        {
            Name = "AutoFocus",
            Type = "bool",
            DefaultValue = "false",
            Description = "Focuses the first empty input on the first render that finds the component enabled.",
        },
        new()
        {
            Name = "AutoShift",
            Type = "bool",
            DefaultValue = "false",
            Description = "Shifts the rest of the code one input back when a character is cleared with Backspace or Delete, instead of leaving a hole.",
        },
        new()
        {
            Name = "AutoSubmit",
            Type = "bool",
            DefaultValue = "false",
            Description = "Submits the enclosing form (a plain form or an EditForm) right after OnFill, the way pressing Enter would: the form still validates first. Nothing happens outside of a form.",
        },
        new()
        {
            Name = "BlurOnFill",
            Type = "bool",
            DefaultValue = "false",
            Description = "Removes the focus from the inputs once the code is complete, which dismisses a phone's virtual keyboard.",
        },
        new()
        {
            Name = "Classes",
            Type = "BitOtpInputClassStyles?",
            DefaultValue = "null",
            Description = "Custom CSS classes for different parts of the BitOtpInput.",
            LinkType = LinkType.Link,
            Href = "#class-styles",
        },
        new()
        {
            Name = "Description",
            Type = "string?",
            DefaultValue = "null",
            Description = "Helper text under the inputs, referenced by the group's aria-describedby. While Invalid or Loading is on it is also announced through a live region.",
        },
        new()
        {
            Name = "DescriptionTemplate",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "Custom template for the helper text, taking precedence over Description. It is described the same way but never copied into the live region.",
        },
        new()
        {
            Name = "ErrorMessage",
            Type = "string?",
            DefaultValue = "null",
            Description = "A line under the inputs, ahead of the description, saying why the value was rejected - by a server, a rule spanning two fields - which marks the code invalid in the same way Invalid does. The group of the inputs is described by it, and a live region announces it the moment it shows up. Inside an EditForm, ShowValidationMessage shows the messages of the cascading EditContext in this same place while it is not set.",
        },
        new()
        {
            Name = "ErrorMessageAriaLabel",
            Type = "string?",
            DefaultValue = "null",
            Description = "The text a screen reader is given for a rejection with no text of its own: an ErrorMessageTemplate, in place of the default \"Invalid input\", or the forced Invalid state, which is only announced when this is set. The group of the inputs references it through its aria-describedby as well. A plain ErrorMessage is its own text and never uses it.",
        },
        new()
        {
            Name = "ErrorMessageTemplate",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "Custom content of the error message, replacing the plain ErrorMessage text and marking the code invalid in the same way. It is announced through ErrorMessageAriaLabel, or as \"Invalid input\" when that is not set.",
        },
        new()
        {
            Name = "FullWidth",
            Type = "bool",
            DefaultValue = "false",
            Description = "Stretches the row across its container and shares the width evenly between the inputs. The height stays the one of the Size.",
        },
        new()
        {
            Name = "InputAriaLabelFormat",
            Type = "string?",
            DefaultValue = "null",
            Description = "Composite format of each input's aria-label: {0} is the one based position and {1} the Length. Defaults to \"{0} of {1}\".",
        },
        new()
        {
            Name = "InputMode",
            Type = "BitInputMode?",
            DefaultValue = "null",
            Description = "The inputmode attribute of the inputs, which picks the virtual keyboard without changing the accepted characters. Defaults to the one the Type implies.",
            LinkType = LinkType.Link,
            Href = "#input-mode-enum",
        },
        new()
        {
            Name = "Invalid",
            Type = "bool",
            DefaultValue = "false",
            Description = "Paints the error state and sets aria-invalid without an EditContext, e.g. for a code the server rejected. A failing validation shows the same state on its own, and an ErrorMessage, which says why, implies it.",
        },
        new()
        {
            Name = "Label",
            Type = "string?",
            DefaultValue = "null",
            Description = "Label displayed above the inputs, bound to the first input and naming the group of inputs.",
        },
        new()
        {
            Name = "LabelTemplate",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "Custom template for the label displayed above the inputs, taking precedence over Label.",
        },
        new()
        {
            Name = "Length",
            Type = "int",
            DefaultValue = "5",
            Description = "The number of inputs, which is the length of the code. Values below 1 are treated as 1.",
        },
        new()
        {
            Name = "Loading",
            Type = "bool",
            DefaultValue = "false",
            Description = "The busy state of a submitted code: draws a progress bar, marks the group aria-busy, announces the Description and holds the code still like ReadOnly. Clear is not blocked by it.",
        },
        new()
        {
            Name = "Lowercase",
            Type = "bool",
            DefaultValue = "false",
            Description = "Converts every character to lower case before the Pattern is applied. Uppercase wins when both are set.",
        },
        new()
        {
            Name = "Mask",
            Type = "string?",
            DefaultValue = "null",
            Description = "Text shown in place of every filled input's character. The value stays the typed code, and a masked code is kept off the clipboard.",
        },
        new()
        {
            Name = "Merged",
            Type = "bool",
            DefaultValue = "false",
            Description = "Glues the inputs of each group (the ones the Separator makes) into a single field with rounding only at its ends.",
        },
        new()
        {
            Name = "NormalizeDigits",
            Type = "bool",
            DefaultValue = "false",
            Description = "Converts the digits of other numbering systems (Persian, Arabic-Indic, full width, ...) to ASCII before the Type and the Pattern are applied.",
        },
        new()
        {
            Name = "NoSmsAutoFill",
            Type = "bool",
            DefaultValue = "false",
            Description = "Turns off the WebOTP SMS auto fill, the one-time-code autocomplete and the password managers' autofill.",
        },
        new()
        {
            Name = "OnFill",
            Type = "EventCallback<string?>",
            Description = "Callback for when all of the inputs are filled, raised once per completed code.",
        },
        new()
        {
            Name = "OnFocusIn",
            Type = "EventCallback<(FocusEventArgs Event, int Index)>",
            Description = "onfocusin event callback for each input, with the index of the input.",
        },
        new()
        {
            Name = "OnFocusOut",
            Type = "EventCallback<(FocusEventArgs Event, int Index)>",
            Description = "onfocusout event callback for each input, with the index of the input.",
        },
        new()
        {
            Name = "OnInput",
            Type = "EventCallback<(ChangeEventArgs Event, int Index)>",
            Description = "oninput event callback for each input, with the index of the input.",
        },
        new()
        {
            Name = "OnInvalid",
            Type = "EventCallback<(string Value, int Index)>",
            Description = "Callback for when a keystroke, paste or auto fill is rejected in full by the Type, the Pattern or the PasteTransformer, with the rejected text and the index of the input. A paste that only loses some characters does not raise it.",
        },
        new()
        {
            Name = "OnKeyDown",
            Type = "EventCallback<(KeyboardEventArgs Event, int Index)>",
            Description = "onkeydown event callback for each input, with the index of the input.",
        },
        new()
        {
            Name = "OnPaste",
            Type = "EventCallback<(ClipboardEventArgs Event, int Index)>",
            Description = "onpaste event callback for each input, with the index of the input.",
        },
        new()
        {
            Name = "PasteTransformer",
            Type = "Func<string, string>?",
            DefaultValue = "null",
            Description = "Applied to a pasted or auto filled chunk before it is filtered, e.g. to pull the code out of the message around it. An empty result rejects the chunk; an exception leaves it untouched. Not applied to a single typed character.",
        },
        new()
        {
            Name = "Pattern",
            Type = "string?",
            DefaultValue = "null",
            Description = "A regular expression every single character has to match. Non-matching characters are rejected when typed and dropped when pasted; an invalid expression is ignored.",
        },
        new()
        {
            Name = "Placeholder",
            Type = "string?",
            DefaultValue = "null",
            Description = "Hint text of the empty inputs. A string exactly Length long is spread one character per input; any other is shown in every input.",
        },
        new()
        {
            Name = "Reversed",
            Type = "bool",
            DefaultValue = "false",
            Description = "Renders the inputs in the opposite order. The arrow keys follow.",
        },
        new()
        {
            Name = "Separator",
            Type = "string?",
            DefaultValue = "null",
            Description = "Text rendered between the groups of inputs. It is hidden from assistive technologies and never part of the value.",
        },
        new()
        {
            Name = "SeparatorInterval",
            Type = "int",
            DefaultValue = "1",
            Description = "The number of inputs in each group the Separator is rendered between, e.g. 3 for 123-456. Values below 1 are treated as 1.",
        },
        new()
        {
            Name = "SeparatorTemplate",
            Type = "RenderFragment<int>?",
            DefaultValue = "null",
            Description = "Custom template rendered in place of the Separator text, with the zero based index of the next input as its context.",
        },
        new()
        {
            Name = "Sequential",
            Type = "bool",
            DefaultValue = "false",
            Description = "Keeps the code free of holes: focusing, or pasting into, an input past the first empty one lands on that first empty input instead. A complete code is left editable anywhere.",
        },
        new()
        {
            Name = "ShowValidationMessage",
            Type = "bool",
            DefaultValue = "false",
            Description = "Shows the messages the cascading EditContext holds for the bound field under the inputs, where ErrorMessage goes, so an EditForm needs no ValidationMessage component beside the code. The group of the inputs references them through aria-describedby, so they are read out whenever the code is entered; they are not announced as they appear, since a submit validates every field at once. An ErrorMessage or ErrorMessageTemplate of the app's own wins the place while it is set.",
        },
        new()
        {
            Name = "SingleTabStop",
            Type = "bool",
            DefaultValue = "false",
            Description = "Makes the whole component a single tab stop: only the first input is reachable with Tab.",
        },
        new()
        {
            Name = "Size",
            Type = "BitSize?",
            DefaultValue = "null",
            Description = "The size of the inputs. An explicit value wins over the --bit-OtpInput-* size variables (the box size, width and height, the font size and the description font size); left unset, the boxes are medium unless they say otherwise.",
            LinkType = LinkType.Link,
            Href = "#size-enum",
        },
        new()
        {
            Name = "Styles",
            Type = "BitOtpInputClassStyles?",
            DefaultValue = "null",
            Description = "Custom CSS styles for different parts of the BitOtpInput.",
            LinkType = LinkType.Link,
            Href = "#class-styles",
        },
        new()
        {
            Name = "Type",
            Type = "BitInputType?",
            DefaultValue = "null",
            Description = "Type of the inputs, deciding the accepted characters and the virtual keyboard. Number accepts digits only; Number, Email and Url render as text inputs.",
            LinkType = LinkType.Link,
            Href = "#input-type-enum",
        },
        new()
        {
            Name = "Uppercase",
            Type = "bool",
            DefaultValue = "false",
            Description = "Converts every character to upper case before the Pattern is applied.",
        },
        new()
        {
            Name = "Variant",
            Type = "BitVariant?",
            DefaultValue = "null",
            Description = "The visual variant of the inputs: Outline (default), Fill or Text (underline only).",
            LinkType = LinkType.Link,
            Href = "#variant-enum",
        },
        new()
        {
            Name = "Vertical",
            Type = "bool",
            DefaultValue = "false",
            Description = "Renders the inputs vertically. The arrow keys follow.",
        },
    ];

    private readonly List<ComponentSubClass> componentSubClasses =
    [
        new()
        {
            Id = "class-styles",
            Title = "BitOtpInputClassStyles",
            Description = "",
            Parameters =
            [
                new()
                {
                    Name = "Root",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the root element of the otp input.",
                },
                new()
                {
                    Name = "Label",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the label of the otp input.",
                },
                new()
                {
                    Name = "Description",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the description (helper text) of the otp input.",
                },
                new()
                {
                    Name = "ErrorMessageContainer",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the error message container of the otp input.",
                },
                new()
                {
                    Name = "ErrorMessage",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the error message text of the otp input.",
                },
                new()
                {
                    Name = "InputsWrapper",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the wrapper element of the inputs.",
                },
                new()
                {
                    Name = "Input",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for each input in otp input.",
                },
                new()
                {
                    Name = "Focused",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the focused input in otp input.",
                },
                new()
                {
                    Name = "Filled",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for each input that already holds a character in otp input.",
                },
                new()
                {
                    Name = "Separator",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the separator rendered between the inputs of the otp input.",
                },
                new()
                {
                    Name = "Loader",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the progress bar rendered under the inputs while the otp input is in the loading state.",
                }
            ]
        }
    ];

    private readonly List<ComponentSubEnum> componentSubEnums =
    [

        DemoSharedEnums.BitSize(),
        DemoSharedEnums.BitInputType().Only("Text", "Password", "Number", "Email", "Tel", "Url"),
        DemoSharedEnums.BitInputMode(),
        DemoSharedEnums.BitVariant(),
        DemoSharedEnums.BitColor()
    ];

    private readonly List<ComponentCssVariable> componentCssVariables =
    [
        new()
        {
            Name = "--bit-OtpInput-gap",
            DefaultValue = "0.625rem",
            Description = "Room between the inputs. Merged closes it to 0 whatever this holds.",
        },
        new()
        {
            Name = "--bit-OtpInput-input-size",
            DefaultValue = "--bit-siz-ctrl-md",
            Description = "Width and height of every input, which is a square of the control height of its size class. FullWidth overrides the width alone. The Size parameter wins over it.",
        },
        new()
        {
            Name = "--bit-OtpInput-input-width",
            DefaultValue = "--bit-OtpInput-input-size",
            Description = "Width of an input on its own, for a box wider than it is tall. The Size parameter wins over it.",
        },
        new()
        {
            Name = "--bit-OtpInput-input-height",
            DefaultValue = "--bit-OtpInput-input-size",
            Description = "Height of an input on its own. The Size parameter wins over it.",
        },
        new()
        {
            Name = "--bit-OtpInput-font-family",
            DefaultValue = "--bit-tpg-font-family",
            Description = "Typeface of the whole component, which is where a tabular or monospaced face for the code is set - the one piece of text in a form that is read character by character.",
        },
        new()
        {
            Name = "--bit-OtpInput-font-size",
            DefaultValue = "--bit-tpg-fs-sm",
            Description = "Size of the code, inherited by the placeholder. The Size parameter wins over it.",
        },
        new()
        {
            Name = "--bit-OtpInput-label-font-size",
            DefaultValue = "--bit-tpg-fs-sm",
            Description = "Size of the label above the inputs, whatever the size of the code. The Size parameter wins over it.",
        },
        new()
        {
            Name = "--bit-OtpInput-label-font-weight",
            DefaultValue = "--bit-tpg-field-label-font-weight",
            Description = "Weight of the label above the inputs.",
        },
        new()
        {
            Name = "--bit-OtpInput-description-font-size",
            DefaultValue = "--bit-tpg-fs-xs",
            Description = "Size of the helper text under the inputs, one step of the type ramp below the code. The Size parameter wins over it.",
        },
        new()
        {
            Name = "--bit-OtpInput-font-weight",
            DefaultValue = "--bit-tpg-fw-regular",
            Description = "Weight of the character inside an input.",
        },
        new()
        {
            Name = "--bit-OtpInput-radius",
            DefaultValue = "--bit-shp-radius-control",
            Description = "Corner radius of an input, and of the two ends of every group while Merged is on. The Text variant squares them off whatever this holds.",
        },
        new()
        {
            Name = "--bit-OtpInput-border-width",
            DefaultValue = "--bit-shp-border-width",
            Description = "Thickness of an input's rule, and with it the overlap that glues two Merged inputs together.",
        },
        new()
        {
            Name = "--bit-OtpInput-color",
            DefaultValue = "--bit-clr-fg-pri",
            Description = "Color of the typed character.",
        },
        new()
        {
            Name = "--bit-OtpInput-background",
            DefaultValue = "Per Variant: --bit-clr-bg-pri (Outline), --bit-clr-bg-sec (Fill), transparent (Text)",
            Description = "Input background at rest, and the fallback of the hover and filled backgrounds below. Shared by the variants: --bit-OtpInput-fill-background, --bit-OtpInput-outline-background and --bit-OtpInput-text-background are read ahead of it.",
        },
        new()
        {
            Name = "--bit-OtpInput-hover-background",
            DefaultValue = "Per Variant: the rest background (Outline, Text), --bit-clr-bg-sec-hover (Fill)",
            Description = "Input background while hovered, on an input that is neither disabled nor read-only. Shared by the variants: --bit-OtpInput-fill-hover-background, --bit-OtpInput-outline-hover-background and --bit-OtpInput-text-hover-background are read ahead of it.",
        },
        new()
        {
            Name = "--bit-OtpInput-border-color",
            DefaultValue = "Per Variant: --bit-clr-brd-pri (Outline, Text), transparent (Fill)",
            Description = "Input rule at rest, and the fallback of the hover and filled rules below. Shared by the variants: --bit-OtpInput-fill-border-color, --bit-OtpInput-outline-border-color and --bit-OtpInput-text-border-color are read ahead of it.",
        },
        new()
        {
            Name = "--bit-OtpInput-hover-border-color",
            DefaultValue = "Per Variant: --bit-clr-brd-pri-hover (Outline, Text), the rest rule (Fill)",
            Description = "Input rule while hovered. Shared by the variants: --bit-OtpInput-fill-hover-border-color, --bit-OtpInput-outline-hover-border-color and --bit-OtpInput-text-hover-border-color are read ahead of it.",
        },
        new()
        {
            Name = "--bit-OtpInput-filled-background",
            DefaultValue = "--bit-OtpInput-background",
            Description = "Background of an input that already holds a character, which is what turns the row into its own progress indicator. It has no parameter behind it. Shared by the variants: --bit-OtpInput-fill-filled-background, --bit-OtpInput-outline-filled-background and --bit-OtpInput-text-filled-background are read ahead of it.",
        },
        new()
        {
            Name = "--bit-OtpInput-filled-border-color",
            DefaultValue = "--bit-OtpInput-border-color",
            Description = "Rule of an input that already holds a character. Shared by the variants: --bit-OtpInput-fill-filled-border-color, --bit-OtpInput-outline-filled-border-color and --bit-OtpInput-text-filled-border-color are read ahead of it.",
        },
        new()
        {
            Name = "--bit-OtpInput-fill-background",
            DefaultValue = "--bit-OtpInput-background",
            Description = "Input background at rest of a Fill otp input alone, read ahead of --bit-OtpInput-background so a theme can set this variant apart from the others. The Accent parameter leaves it alone.",
        },
        new()
        {
            Name = "--bit-OtpInput-fill-hover-background",
            DefaultValue = "--bit-OtpInput-hover-background",
            Description = "Input background while hovered of a Fill otp input alone, read ahead of --bit-OtpInput-hover-background so a theme can set this variant apart from the others. The Accent parameter leaves it alone.",
        },
        new()
        {
            Name = "--bit-OtpInput-fill-filled-background",
            DefaultValue = "--bit-OtpInput-filled-background",
            Description = "Background of an input that already holds a character of a Fill otp input alone, read ahead of --bit-OtpInput-filled-background so a theme can set this variant apart from the others. The Accent parameter leaves it alone.",
        },
        new()
        {
            Name = "--bit-OtpInput-fill-border-color",
            DefaultValue = "--bit-OtpInput-border-color",
            Description = "Input rule at rest of a Fill otp input alone, read ahead of --bit-OtpInput-border-color so a theme can set this variant apart from the others. The Accent parameter leaves it alone.",
        },
        new()
        {
            Name = "--bit-OtpInput-fill-hover-border-color",
            DefaultValue = "--bit-OtpInput-hover-border-color",
            Description = "Input rule while hovered of a Fill otp input alone, read ahead of --bit-OtpInput-hover-border-color so a theme can set this variant apart from the others. The Accent parameter leaves it alone.",
        },
        new()
        {
            Name = "--bit-OtpInput-fill-filled-border-color",
            DefaultValue = "--bit-OtpInput-filled-border-color",
            Description = "Rule of an input that already holds a character of a Fill otp input alone, read ahead of --bit-OtpInput-filled-border-color so a theme can set this variant apart from the others. The Accent parameter leaves it alone.",
        },
        new()
        {
            Name = "--bit-OtpInput-outline-background",
            DefaultValue = "--bit-OtpInput-background",
            Description = "Input background at rest of an Outline otp input alone, read ahead of --bit-OtpInput-background so a theme can set this variant apart from the others. The Accent parameter leaves it alone.",
        },
        new()
        {
            Name = "--bit-OtpInput-outline-hover-background",
            DefaultValue = "--bit-OtpInput-hover-background",
            Description = "Input background while hovered of an Outline otp input alone, read ahead of --bit-OtpInput-hover-background so a theme can set this variant apart from the others. The Accent parameter leaves it alone.",
        },
        new()
        {
            Name = "--bit-OtpInput-outline-filled-background",
            DefaultValue = "--bit-OtpInput-filled-background",
            Description = "Background of an input that already holds a character of an Outline otp input alone, read ahead of --bit-OtpInput-filled-background so a theme can set this variant apart from the others. The Accent parameter leaves it alone.",
        },
        new()
        {
            Name = "--bit-OtpInput-outline-border-color",
            DefaultValue = "--bit-OtpInput-border-color",
            Description = "Input rule at rest of an Outline otp input alone, read ahead of --bit-OtpInput-border-color so a theme can set this variant apart from the others. The Accent parameter leaves it alone.",
        },
        new()
        {
            Name = "--bit-OtpInput-outline-hover-border-color",
            DefaultValue = "--bit-OtpInput-hover-border-color",
            Description = "Input rule while hovered of an Outline otp input alone, read ahead of --bit-OtpInput-hover-border-color so a theme can set this variant apart from the others. The Accent parameter leaves it alone.",
        },
        new()
        {
            Name = "--bit-OtpInput-outline-filled-border-color",
            DefaultValue = "--bit-OtpInput-filled-border-color",
            Description = "Rule of an input that already holds a character of an Outline otp input alone, read ahead of --bit-OtpInput-filled-border-color so a theme can set this variant apart from the others. The Accent parameter leaves it alone.",
        },
        new()
        {
            Name = "--bit-OtpInput-text-background",
            DefaultValue = "--bit-OtpInput-background",
            Description = "Input background at rest of a Text otp input alone, read ahead of --bit-OtpInput-background so a theme can set this variant apart from the others. The Accent parameter leaves it alone.",
        },
        new()
        {
            Name = "--bit-OtpInput-text-hover-background",
            DefaultValue = "--bit-OtpInput-hover-background",
            Description = "Input background while hovered of a Text otp input alone, read ahead of --bit-OtpInput-hover-background so a theme can set this variant apart from the others. The Accent parameter leaves it alone.",
        },
        new()
        {
            Name = "--bit-OtpInput-text-filled-background",
            DefaultValue = "--bit-OtpInput-filled-background",
            Description = "Background of an input that already holds a character of a Text otp input alone, read ahead of --bit-OtpInput-filled-background so a theme can set this variant apart from the others. The Accent parameter leaves it alone.",
        },
        new()
        {
            Name = "--bit-OtpInput-text-border-color",
            DefaultValue = "--bit-OtpInput-border-color",
            Description = "Input rule at rest of a Text otp input alone, read ahead of --bit-OtpInput-border-color so a theme can set this variant apart from the others. The Accent parameter leaves it alone.",
        },
        new()
        {
            Name = "--bit-OtpInput-text-hover-border-color",
            DefaultValue = "--bit-OtpInput-hover-border-color",
            Description = "Input rule while hovered of a Text otp input alone, read ahead of --bit-OtpInput-hover-border-color so a theme can set this variant apart from the others. The Accent parameter leaves it alone.",
        },
        new()
        {
            Name = "--bit-OtpInput-text-filled-border-color",
            DefaultValue = "--bit-OtpInput-filled-border-color",
            Description = "Rule of an input that already holds a character of a Text otp input alone, read ahead of --bit-OtpInput-filled-border-color so a theme can set this variant apart from the others. The Accent parameter leaves it alone.",
        },
        new()
        {
            Name = "--bit-OtpInput-focus-border-color",
            DefaultValue = "--bit-clr-pri",
            Description = "Input rule while focused. The Accent parameter wins over it.",
        },
        new()
        {
            Name = "--bit-OtpInput-focus-color",
            DefaultValue = "--bit-clr-pri-focus",
            Description = "Color of the keyboard focus ring. The Accent parameter wins over it. While it is unset, the focus ring is the library's own --bit-shd-focus-ring, so replacing that token re-shapes it too. Shared by the variants: --bit-OtpInput-fill-focus-color, --bit-OtpInput-outline-focus-color and --bit-OtpInput-text-focus-color are read ahead of it.",
        },
        new()
        {
            Name = "--bit-OtpInput-fill-focus-color",
            DefaultValue = "--bit-OtpInput-focus-color",
            Description = "Color of the keyboard focus ring of a Fill otp input alone, read ahead of --bit-OtpInput-focus-color so a theme can set this variant apart from the others. The Accent parameter wins over it.",
        },
        new()
        {
            Name = "--bit-OtpInput-outline-focus-color",
            DefaultValue = "--bit-OtpInput-focus-color",
            Description = "Color of the keyboard focus ring of an Outline otp input alone, read ahead of --bit-OtpInput-focus-color so a theme can set this variant apart from the others. The Accent parameter wins over it.",
        },
        new()
        {
            Name = "--bit-OtpInput-text-focus-color",
            DefaultValue = "--bit-OtpInput-focus-color",
            Description = "Color of the keyboard focus ring (drawn as an underline) of a Text otp input alone, read ahead of --bit-OtpInput-focus-color so a theme can set this variant apart from the others. The Accent parameter wins over it.",
        },
        new()
        {
            Name = "--bit-OtpInput-placeholder-color",
            DefaultValue = "--bit-clr-fg-sec",
            Description = "Hint character of an empty input.",
        },
        new()
        {
            Name = "--bit-OtpInput-label-color",
            DefaultValue = "--bit-clr-fg-pri",
            Description = "Label above the inputs.",
        },
        new()
        {
            Name = "--bit-OtpInput-description-color",
            DefaultValue = "--bit-clr-fg-sec",
            Description = "Helper text under the inputs, outside the error state.",
        },
        new()
        {
            Name = "--bit-OtpInput-separator-color",
            DefaultValue = "--bit-clr-fg-sec",
            Description = "Text drawn between the groups of the code.",
        },
        new()
        {
            Name = "--bit-OtpInput-invalid-color",
            DefaultValue = "--bit-clr-err / --bit-clr-err-fg",
            Description = "Input rule and loading bar while the code is invalid, the error message, and the helper text where there is no message to say why.",
        },
        new()
        {
            Name = "--bit-OtpInput-invalid-focus-color",
            DefaultValue = "--bit-clr-err-focus",
            Description = "Focus ring color in the error state. Shared by the variants: --bit-OtpInput-fill-invalid-focus-color, --bit-OtpInput-outline-invalid-focus-color and --bit-OtpInput-text-invalid-focus-color are read ahead of it.",
        },
        new()
        {
            Name = "--bit-OtpInput-fill-invalid-focus-color",
            DefaultValue = "--bit-OtpInput-invalid-focus-color",
            Description = "Focus ring color in the error state of a Fill otp input alone, read ahead of --bit-OtpInput-invalid-focus-color so a theme can set this variant apart from the others. The Accent parameter leaves it alone.",
        },
        new()
        {
            Name = "--bit-OtpInput-outline-invalid-focus-color",
            DefaultValue = "--bit-OtpInput-invalid-focus-color",
            Description = "Focus ring color in the error state of an Outline otp input alone, read ahead of --bit-OtpInput-invalid-focus-color so a theme can set this variant apart from the others. The Accent parameter leaves it alone.",
        },
        new()
        {
            Name = "--bit-OtpInput-text-invalid-focus-color",
            DefaultValue = "--bit-OtpInput-invalid-focus-color",
            Description = "Focus ring color in the error state of a Text otp input alone, read ahead of --bit-OtpInput-invalid-focus-color so a theme can set this variant apart from the others. The Accent parameter leaves it alone.",
        },
        new()
        {
            Name = "--bit-OtpInput-disabled-color",
            DefaultValue = "--bit-clr-fg-dis",
            Description = "Character, placeholder, label, helper text, separator and loading bar when Disabled is true.",
        },
        new()
        {
            Name = "--bit-OtpInput-disabled-background",
            DefaultValue = "--bit-clr-bg-dis",
            Description = "Input background when Disabled is true.",
        },
        new()
        {
            Name = "--bit-OtpInput-disabled-border-color",
            DefaultValue = "--bit-clr-brd-dis",
            Description = "Input rule when Disabled is true.",
        },
        new()
        {
            Name = "--bit-OtpInput-loader-color",
            DefaultValue = "--bit-clr-pri",
            Description = "The sweep of the bar drawn while Loading is on. The error and disabled states paint it with their own color instead. The Accent parameter wins over it.",
        },
        new()
        {
            Name = "--bit-OtpInput-loader-background",
            DefaultValue = "--bit-clr-bg-sec",
            Description = "The track the sweep of the loading bar travels along.",
        },
        new()
        {
            Name = "--bit-OtpInput-loader-height",
            DefaultValue = "--bit-siz-track-sm",
            Description = "Thickness of the loading bar.",
        },
    ];

    private readonly List<ComponentParameter> componentPublicMembers =
    [
        new()
        {
            Name = "InputElements",
            Type = "ElementReference[]",
            Description = "The ElementReferences to the input elements of the BitOtpInput. The inherited InputElement is the first of them.",
        },
        new()
        {
            Name = "BlurAsync",
            Type = "() => ValueTask",
            Description = "Removes the focus from the input that holds it, dismissing a phone's virtual keyboard. Does nothing when the focus is elsewhere on the page.",
        },
        new()
        {
            Name = "Clear",
            Type = "() => Task",
            Description = "Clears all of the inputs and the value. Does nothing while the component is disabled or read-only.",
        },
        new()
        {
            Name = "FocusAsync",
            Type = "(int index = 0) => ValueTask",
            Description = "Focuses the input at the given index, clamped into range. The inherited FocusAsync() and FocusAsync(bool preventScroll) focus the first input. Does nothing before the first render.",
        }
    ];



    private readonly BitOtpInputParams[] otpInputParams =
    [
        new()
        {
            Length = 6,
            Separator = "-",
            SeparatorInterval = 3,
            Type = BitInputType.Number,
            Variant = BitVariant.Fill,
            NormalizeDigits = true,
            PasteTransformer = v => System.Text.RegularExpressions.Regex.Match(v, @"\p{Nd}{6}").Value,
        }
    ];



    private string? normalizeDigitsValue;

    private string? maskValue;

    private string? pasteValue;
    private string? transformedPasteValue;

    private string? oneWayValue;
    private string? twoWayValue;

    private string? onChangeValue;
    private string? onFillValue;
    private (string Value, int Index)? onInvalidArgs;
    private (FocusEventArgs Event, int Index)? onFocusInArgs;
    private (FocusEventArgs Event, int Index)? onFocusOutArgs;
    private (ChangeEventArgs Event, int Index)? onInputArgs;
    private (KeyboardEventArgs Event, int Index)? onKeyDownArgs;
    private (ClipboardEventArgs Event, int Index)? onPasteArgs;

    private BitOtpInput? apiOtpInput;
    private async Task HandleClearClick()
    {
        if (apiOtpInput is null) return;

        await apiOtpInput.Clear();
        await apiOtpInput.FocusAsync();
    }

    private ValidationOtpInputModel validationOtpInputModel = new();
    public bool formIsValidSubmit;
    private async Task HandleValidSubmit()
    {
        formIsValidSubmit = true;

        await Task.Delay(3000);

        formIsValidSubmit = false;

        StateHasChanged();
    }

    private void HandleInvalidSubmit()
    {
        formIsValidSubmit = false;
    }

    private bool autoSubmitted;
    private ValidationOtpInputModel autoSubmitOtpInputModel = new();
    private async Task HandleAutoSubmit()
    {
        autoSubmitted = true;

        await Task.Delay(3000);

        autoSubmitted = false;
        autoSubmitOtpInputModel = new();

        StateHasChanged();
    }

    private bool isLoading;
    private bool loadingInvalid;
    private BitOtpInput? loadingOtpInput;
    private string loadingDescription = "Enter the 6 digit code we sent you. Try 123456.";
    private async Task HandleLoadingDemoFill(string? value)
    {
        // The code is on its way to the server, which is what the component says while the answer is
        // awaited: the boxes are held still and the wait is announced along with the group.
        isLoading = true;
        loadingInvalid = false;
        loadingDescription = "Checking the code…";

        await Task.Delay(2000);

        isLoading = false;
        loadingInvalid = value != "123456";

        loadingDescription = loadingInvalid
            ? "That code is not correct or has expired. Try 123456."
            : "That code is correct.";
    }

    private async Task HandleLoadingDemoRetry()
    {
        isLoading = false;
        loadingInvalid = false;
        loadingDescription = "Enter the 6 digit code we sent you. Try 123456.";

        if (loadingOtpInput is null) return;

        await loadingOtpInput.Clear();
        await loadingOtpInput.FocusAsync();
    }

    private string? backupCodeError;
    private void HandleBackupCodeFill(string? value)
    {
        backupCodeError = value == "654321" ? null : "That code was used already, or is not one of yours.";
    }
}
