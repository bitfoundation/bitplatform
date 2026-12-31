using System.Globalization;

namespace Bit.BlazorUI.Demo.Client.Core.Pages.Components.Inputs.CircularTimePicker;

public partial class BitCircularTimePickerDemo
{
    /// <summary>The topic the address names (/components/circulartimepicker/{Topic}); null for the overview.</summary>
    [Parameter] public string? Topic { get; set; }

    private readonly List<ComponentParameter> componentParameters =
    [
        new()
        {
            Name = "AllowedHours",
            Type = "Func<int, bool>?",
            DefaultValue = "null",
            Description = "The hours that can be selected, on top of what MinTime, MaxTime and HourStep already allow. The predicate receives an hour of the day (0-23) whichever TimeFormat the clock is in.",
        },
        new()
        {
            Name = "AllowedMinutes",
            Type = "Func<int, bool>?",
            DefaultValue = "null",
            Description = "The minutes that can be selected, on top of what MinTime, MaxTime and MinuteStep already allow. The predicate receives a minute of the hour (0-59).",
        },
        new()
        {
            Name = "AllowedSeconds",
            Type = "Func<int, bool>?",
            DefaultValue = "null",
            Description = "The seconds that can be selected, on top of what MinTime, MaxTime and SecondStep already allow. The predicate receives a second of the minute (0-59).",
        },
        new()
        {
            Name = "AllowTextInput",
            Type = "bool",
            DefaultValue = "false",
            Description = "Makes the field editable, so a time can be typed instead of dialled. The text is read on every keystroke with the ValueFormat, or, left unset, with the pattern of the Culture with or without the leading zeros. A typed time is checked against MinTime, MaxTime and the Allowed* predicates but not the steps. On an editable field Enter and Space no longer open the callout, and opening it leaves the focus in the field.",
        },
        new()
        {
            Name = "AmPmInClock",
            Type = "bool",
            DefaultValue = "false",
            Description = "Renders the AM/PM pair under the clock instead of beside the time in the toolbar. Only the 12-hour format has a meridiem to place."
        },
        new()
        {
            Name = "AutoClose",
            Type = "bool",
            DefaultValue = "false",
            Description = "Closes the callout as soon as the selection is complete - the last part the dial offers is picked, or the \"now\" button is used - without waiting for the close button or a click outside of it. A standalone picker has no callout and ignores it."
        },
        new()
        {
            Name = "AutoCloseDelay",
            Type = "int",
            DefaultValue = "0",
            Description = "How long, in milliseconds, an AutoClose picker waits before it closes, so the pick that completed the selection can be seen being made. A further pick inside the wait supersedes it and starts it over.",
        },
        new()
        {
            Name = "AutoFocus",
            Type = "bool",
            DefaultValue = "false",
            Description = "If true, the input of the TimePicker automatically receives focus when the page renders - the dial of a standalone picker, which has no visible input."
        },
        new()
        {
            Name = "CalloutAriaLabel",
            Type = "string",
            DefaultValue = "Clock",
            Description = "The accessible name of the callout: the dialog that holds the clock, or the group of a standalone picker."
        },
        new()
        {
            Name = "CalloutFooterTemplate",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "Custom template to render at the bottom of the callout, below everything it holds.",
        },
        new()
        {
            Name = "CalloutHeaderTemplate",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "Custom template to render at the top of the callout, above everything it holds.",
        },
        new()
        {
            Name = "CalloutHtmlAttributes",
            Type = "Dictionary<string, object>",
            DefaultValue = "new Dictionary<string, object>()",
            Description = "Capture and render additional attributes in addition to the main callout's parameters."
        },
        new()
        {
            Name = "Classes",
            Type = "BitCircularTimePickerClassStyles",
            DefaultValue = "null",
            Description = "Custom CSS classes for different parts of the TimePicker.",
            Href = "#timepicker-class-styles",
            LinkType = LinkType.Link
        },
        new()
        {
            Name = "ClearButtonText",
            Type = "string",
            DefaultValue = "Clear",
            Description = "The text of the button that clears the value of the TimePicker."
        },
        new()
        {
            Name = "CloseButtonIcon",
            Type = "BitIconInfo?",
            DefaultValue = "null",
            Description = "The icon for the close button using external icon libraries. Takes precedence over CloseButtonIconName when both are set."
        },
        new()
        {
            Name = "CloseButtonIconName",
            Type = "string?",
            DefaultValue = "Cancel",
            Description = "The name of the icon for the close button from the built-in Fluent UI icons. For external icon libraries, use CloseButtonIcon instead."
        },
        new()
        {
            Name = "CloseButtonTitle",
            Type = "string",
            DefaultValue = "Close time picker",
            Description = "The title of the close button (tooltip)."
        },
        new()
        {
            Name = "Color",
            Type = "BitColor?",
            DefaultValue = "null",
            Description = "The general color of the TimePicker, applied to the toolbar, the dial pointer and the selected numbers. An explicit value wins over the --bit-CircularTimePicker-* accent, text and focus color variables and every color variable that defaults to them; left unset, the picker is primary unless they say otherwise.",
            Href = "#color-enum",
            LinkType = LinkType.Link
        },
        new()
        {
            Name = "Culture",
            Type = "CultureInfo?",
            DefaultValue = "CultureInfo.CurrentUICulture",
            Description = "The culture the value is formatted and parsed with and the AM/PM designators are taken from; left unset it follows CultureInfo.CurrentUICulture. It does not change the TimeFormat, and the numbers of the dial are always written with the digits 0-9."
        },
        new()
        {
            Name = "DisableFuture",
            Type = "bool",
            DefaultValue = "false",
            Description = "Disables every time of day after the current time, exactly as a MaxTime of now would. Where both are set the earlier of the two wins. The current time is taken to the precision the dial shows."
        },
        new()
        {
            Name = "DisablePast",
            Type = "bool",
            DefaultValue = "false",
            Description = "Disables every time of day before the current time, exactly as a MinTime of now would. Where both are set the later of the two wins. The current time is taken to the precision the dial shows."
        },
        new()
        {
            Name = "DisallowedTimeErrorMessage",
            Type = "string?",
            DefaultValue = "null",
            Description = "The custom validation error message for a time entered as text that AllowedHours, AllowedMinutes or AllowedSeconds rejects. The steps are the one constraint typed text is not held to. Left unset it is \"The {DisplayName or field name} field is not an allowed time.\"",
        },
        new()
        {
            Name = "DropDirection",
            Type = "BitDropDirection",
            DefaultValue = "BitDropDirection.TopAndBottom",
            Description = "Determines the allowed drop directions of the callout: TopAndBottom keeps it above or below the field, All lets it take any side. Ignored by a standalone picker.",
            Href = "#drop-direction-enum",
            LinkType = LinkType.Link
        },
        new()
        {
            Name = "EditMode",
            Type = "BitCircularTimePickerEditMode",
            LinkType = LinkType.Link,
            Href = "#edit-mode-enum",
            DefaultValue = "BitCircularTimePickerEditMode.Normal",
            Description = "Choose the edition mode. By default, you can edit every part the picker shows. A mode pinned to one part leaves the rest as it is, the AM/PM pair included - it is shown but only offered where the hour is a part the picker edits."
        },
        new()
        {
            Name = "ErrorMessage",
            Type = "string?",
            DefaultValue = "null",
            Description = "A line under the field (under the dial, with Standalone), saying why the value was rejected - by a server, a rule spanning two fields - which marks the picker invalid in the same way Invalid does. The input (the dial, with Standalone) is described by it, and a live region announces it the moment it shows up. Inside an EditForm, ShowValidationMessage shows the messages of the cascading EditContext in this same place while it is not set.",
        },
        new()
        {
            Name = "ErrorMessageAriaLabel",
            Type = "string?",
            DefaultValue = "null",
            Description = "The text a screen reader is given for a rejection with no text of its own: an ErrorMessageTemplate, in place of the default \"Invalid input\", or the forced Invalid state, which is only announced when this is set. The input (the dial, with Standalone) references it through its aria-describedby as well. A plain ErrorMessage is its own text and never uses it.",
        },
        new()
        {
            Name = "ErrorMessageTemplate",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "Custom content of the error message, replacing the plain ErrorMessage text and marking the picker invalid in the same way. It is announced through ErrorMessageAriaLabel, or as \"Invalid input\" when that is not set.",
        },
        new()
        {
            Name = "HasBorder",
            Type = "bool",
            DefaultValue = "true",
            Description = "Determines if the field of the TimePicker has a border. Set it to false for a picker that sits inside a container of its own.",
        },
        new()
        {
            Name = "HourButtonTitle",
            Type = "string",
            DefaultValue = "Select hour",
            Description = "The title (and accessible name) of the button that switches the dial to the hours."
        },
        new()
        {
            Name = "HourStep",
            Type = "int",
            DefaultValue = "1",
            Description = "The step, in hours, the dial and the keyboard move the hour by. A step greater than 1 lays a grid over the day that the pick snaps to, dimming the hours in between, starting at the hour of MinTime and at midnight where there is none. Values below 1 are treated as 1."
        },
        new()
        {
            Name = "Icon",
            Type = "BitIconInfo?",
            DefaultValue = "null",
            Description = "The icon to display using custom CSS classes for external icon libraries (e.g., FontAwesome, Bootstrap Icons). Takes precedence over IconName when both are set."
        },
        new()
        {
            Name = "IconName",
            Type = "string?",
            DefaultValue = "Clock",
            Description = "The name of the icon from the built-in Fluent UI icons. For external icon libraries, use Icon instead."
        },
        new()
        {
            Name = "IconPlacement",
            Type = "BitPlacement",
            LinkType = LinkType.Link,
            Href = "#placement-enum",
            DefaultValue = "BitPlacement.End",
            Description = "Determines the side of the input the TimePicker's icon is rendered on. Only Start and End are honoured; any other value leaves the icon on the end side. The side follows the reading direction: Start is the left of an LTR input and the right of an RTL one."
        },
        new()
        {
            Name = "IconTemplate",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "Custom markup for the glyph of the field, which wins over Icon and IconName."
        },
        new()
        {
            Name = "Invalid",
            Type = "bool",
            DefaultValue = "false",
            Description = "Marks the picker as invalid, giving a value rejected by something other than the cascading EditContext the same look and the same aria-invalid that a failing data annotation gives it. Pair it with ErrorMessage to say what is wrong; a message on its own already implies this state.",
        },
        new()
        {
            Name = "InvalidErrorMessage",
            Type = "string?",
            DefaultValue = "null",
            Description = "The custom validation error message for a time entered as text that cannot be read with the ValueFormat. Left unset it is \"The {DisplayName or field name} field is not valid.\""
        },
        new()
        {
            Name = "InvertMouseWheel",
            Type = "bool",
            DefaultValue = "false",
            Description = "Reverses the direction the mouse wheel moves the dial in."
        },
        new()
        {
            Name = "IsOpen",
            Type = "bool",
            DefaultValue = "false",
            Description = "Whether or not the callout of this TimePicker is open. Supports two-way binding; a change pushed in raises OnOpen or OnClose too, and closing it this way leaves the focus where it is. Ignored by a standalone picker.",
        },
        new()
        {
            Name = "Label",
            Type = "string?",
            DefaultValue = "null",
            Description = "Label for the TimePicker.",
        },
        new()
        {
            Name = "LabelTemplate",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "Used to customize the label for the TimePicker."
        },
        new()
        {
            Name = "Landscape",
            Type = "bool",
            DefaultValue = "false",
            Description = "Lays the clock out beside its toolbar instead of under it, from the small breakpoint up."
        },
        new()
        {
            Name = "MaxTime",
            Type = "TimeSpan?",
            DefaultValue = "null",
            Description = "The latest time that can be selected. Later hours, and the minutes past it inside its own hour, are dimmed on the dial and refused by the pointer, the keyboard and the text input. With MinTime it forms a range inside one day that does not wrap past midnight - use AllowedHours for a window that does.",
        },
        new()
        {
            Name = "MinTime",
            Type = "TimeSpan?",
            DefaultValue = "null",
            Description = "The earliest time that can be selected. Earlier hours, and the minutes before it inside its own hour, are dimmed on the dial and refused by the pointer, the keyboard and the text input. It is also where the grids of HourStep, MinuteStep and SecondStep start.",
        },
        new()
        {
            Name = "MinuteButtonTitle",
            Type = "string",
            DefaultValue = "Select minute",
            Description = "The title (and accessible name) of the button that switches the dial to the minutes."
        },
        new()
        {
            Name = "MinuteStep",
            Type = "int",
            DefaultValue = "1",
            Description = "The step, in minutes, the dial and the keyboard move the minute by. A step greater than 1 lays a grid over the hour that the pick snaps to, starting at the minute of MinTime and at the top of the hour where there is none. Values below 1 are treated as 1, and typed text is not held to it."
        },
        new()
        {
            Name = "NoMouseWheel",
            Type = "bool",
            DefaultValue = "false",
            Description = "Disables moving the dial with the mouse wheel entirely. By default the wheel moves it by one step while scrolled over the focused dial with the Shift key held down."
        },
        new()
        {
            Name = "NowButtonText",
            Type = "string",
            DefaultValue = "Now",
            Description = "The text of the button that sets the TimePicker to the current time."
        },
        new()
        {
            Name = "OnClear",
            Type = "EventCallback",
            Description = "Callback for when the value is cleared using the clear button.",
        },
        new()
        {
            Name = "OnClick",
            Type = "EventCallback",
            Description = "Callback for when the field of the TimePicker is clicked, raised after the click has opened the callout. Opening it through OpenCallout or IsOpen does not raise it, and a standalone picker has no field to click.",
        },
        new()
        {
            Name = "OnClose",
            Type = "EventCallback",
            Description = "Callback for when the callout of the TimePicker closes.",
        },
        new()
        {
            Name = "OnFocus",
            Type = "EventCallback",
            Description = "Callback for when the TimePicker input receives focus. Unlike OnFocusIn it does not bubble, so it is the one to use when only the input itself receiving focus is of interest.",
        },
        new()
        {
            Name = "OnFocusIn",
            Type = "EventCallback",
            Description = "Callback for when focus moves into the TimePicker input or any of its descendants, since unlike OnFocus it bubbles.",
        },
        new()
        {
            Name = "OnFocusOut",
            Type = "EventCallback",
            Description = "Callback for when focus moves out of the TimePicker input.",
        },
        new()
        {
            Name = "OnOpen",
            Type = "EventCallback",
            Description = "Callback for when the callout of the TimePicker opens.",
        },
        new()
        {
            Name = "OnSelectTime",
            Type = "EventCallback<TimeSpan?>",
            Description = "Callback for every change of the time the picker itself makes - a pick or drag on the dial, a key, the AM/PM pair, the now and clear buttons (clear passes null) and each keystroke of typed text - with the new value.",
        },
        new()
        {
            Name = "OnViewChange",
            Type = "EventCallback<BitCircularTimePickerView>",
            Description = "Callback for when the dial switches between the hours, the minutes and the seconds.",
            Href = "#view-enum",
            LinkType = LinkType.Link
        },
        new()
        {
            Name = "OutOfRangeErrorMessage",
            Type = "string?",
            DefaultValue = "null",
            Description = "The custom validation error message for a time entered as text that falls outside of MinTime and MaxTime. Text that does not read as a time at all reports InvalidErrorMessage instead. Left unset it is \"The {DisplayName or field name} field is out of the allowed range.\"",
        },
        new()
        {
            Name = "Placeholder",
            Type = "string?",
            DefaultValue = "null",
            Description = "Placeholder text for the TimePicker.",
        },
        new()
        {
            Name = "Responsive",
            Type = "bool",
            DefaultValue = "false",
            Description = "Below the small breakpoint, turns the callout into a sheet anchored to the top of the screen that can be swiped away upwards. Ignored by a standalone picker.",
        },
        new()
        {
            Name = "SecondButtonTitle",
            Type = "string",
            DefaultValue = "Select second",
            Description = "The title (and accessible name) of the button that switches the dial to the seconds."
        },
        new()
        {
            Name = "SecondStep",
            Type = "int",
            DefaultValue = "1",
            Description = "The step, in seconds, the dial and the keyboard move the second by. A step greater than 1 lays a grid over the minute that the pick snaps to, starting at the second of MinTime and at the top of the minute where there is none. Values below 1 are treated as 1."
        },
        new()
        {
            Name = "ShowClearButton",
            Type = "bool",
            DefaultValue = "false",
            Description = "Renders a button that clears the value of the TimePicker under the clock. It is disabled while the picker is empty, and clearing moves the dial back to its start view and raises OnClear."
        },
        new()
        {
            Name = "ShowCloseButton",
            Type = "bool",
            DefaultValue = "false",
            Description = "Whether the TimePicker's close button is shown in the corner of the callout - over the toolbar, or over the CalloutHeaderTemplate where there is one. A standalone picker has no callout to close and shows none."
        },
        new()
        {
            Name = "ShowNowButton",
            Type = "bool",
            DefaultValue = "false",
            Description = "Renders a button that sets the TimePicker to the current time under the clock, snapped to the steps and clamped into the selectable range."
        },
        new()
        {
            Name = "ShowSeconds",
            Type = "bool",
            DefaultValue = "false",
            Description = "Adds the seconds to the picker: a third ring the dial moves on to after the minute, a third part in the toolbar, and the seconds of the value kept instead of zeroed."
        },
        new()
        {
            Name = "ShowValidationMessage",
            Type = "bool",
            DefaultValue = "false",
            Description = "Shows the messages the cascading EditContext holds for the bound field under the field (under the dial, with Standalone), where ErrorMessage goes, so an EditForm needs no ValidationMessage component beside the picker. The input (the dial, with Standalone) references them through aria-describedby, so they are read out whenever it takes the focus; they are not announced as they appear, since a submit validates every field at once. An ErrorMessage or ErrorMessageTemplate of the app's own wins the place while it is set.",
        },
        new()
        {
            Name = "Size",
            Type = "BitSize?",
            DefaultValue = "null",
            Description = "The size of the TimePicker. An explicit value wins over the --bit-CircularTimePicker-* size variables (label, field, read-out, meridiem and number text sizes, field height, clock, number and thumb sizes); left unset, the picker is medium unless they say otherwise.",
            Href = "#size-enum",
            LinkType = LinkType.Link
        },
        new()
        {
            Name = "Standalone",
            Type = "bool",
            DefaultValue = "false",
            Description = "Renders the clock inline on the page instead of a field that opens it in a callout. The value still travels through a hidden input, and the dial takes the focus, the name of the field and its validation state. Everything about the callout (IsOpen, AutoClose, ShowCloseButton, DropDirection, Responsive) is ignored.",
        },
        new()
        {
            Name = "StartingValue",
            Type = "TimeSpan?",
            DefaultValue = "null",
            Description = "The time an empty TimePicker starts from, instead of midnight. It is not a value: an untouched picker stays empty and the dial shows nothing selected - it is only where the first change lands.",
        },
        new()
        {
            Name = "StartView",
            Type = "BitCircularTimePickerView",
            DefaultValue = "BitCircularTimePickerView.Hour",
            Description = "The part of the time the clock starts on when the picker opens. The EditMode wins over it, and so does a Second start view on a picker that does not show the seconds.",
            Href = "#view-enum",
            LinkType = LinkType.Link
        },
        new()
        {
            Name = "Styles",
            Type = "BitCircularTimePickerClassStyles",
            DefaultValue = "null",
            Description = "Custom CSS styles for different parts of the TimePicker.",
            Href = "#timepicker-class-styles",
            LinkType = LinkType.Link
        },
        new()
        {
            Name = "TimeFormat",
            Type = "BitTimeFormat",
            DefaultValue = "BitTimeFormat.TwentyFourHours",
            Description = "The face of the clock: TwentyFourHours draws a double ring (13-00 outside, 01-12 inside), TwelveHours a single 1-12 ring with the AM/PM pair. The value is the same TimeSpan of the day either way, and the default ValueFormat follows it.",
            LinkType = LinkType.Link,
            Href = "#time-format-enum",
        },
        new()
        {
            Name = "Underlined",
            Type = "bool",
            DefaultValue = "false",
            Description = "Whether or not the field of the TimePicker is drawn as a single rule under it instead of a box.",
        },
        new()
        {
            Name = "ValueFormat",
            Type = "string?",
            DefaultValue = "null",
            Description = @"The format of the time in the TimePicker like ""HH:mm"". Left unset it follows the time pattern of the culture, rewritten into the TimeFormat, extended with the seconds where ShowSeconds is set and padded with the leading zeros. A format set here is used exactly as given, to write and to read the field, whatever TimeFormat and ShowSeconds say.",
        }
    ];

    private readonly List<ComponentParameter> componentPublicMembers =
    [
        new()
        {
            Name = "InputId",
            Type = "string?",
            Description = "The id of the input element of the TimePicker."
        },
        new()
        {
            Name = "View",
            Type = "BitCircularTimePickerView",
            Description = "The part of the time the clock is currently editing.",
            Href = "#view-enum",
            LinkType = LinkType.Link
        },
        new()
        {
            Name = "OpenCallout",
            Type = "Task OpenCallout()",
            Description = "Opens the callout of the TimePicker on its start view and moves the focus to the dial (unless AllowTextInput keeps it in the field), doing nothing when it is already open, disabled, or standalone and has no callout to open. It raises OnOpen but not OnClick."
        },
        new()
        {
            Name = "DismissCallout",
            Type = "Task DismissCallout()",
            Description = "Closes the callout of the TimePicker, leaving the focus where it is - unlike a close the person makes, which hands it back to the field."
        },
        new()
        {
            Name = "SwitchView",
            Type = "Task SwitchView(BitCircularTimePickerView view)",
            Description = "Switches the dial to the hours, the minutes or the seconds, as far as the EditMode and ShowSeconds allow it."
        }
    ];

    private readonly List<ComponentSubEnum> componentSubEnums =
    [
        DemoSharedEnums.BitPlacement(),
        DemoSharedEnums.BitDropDirection(),
        new()
        {
            Id = "edit-mode-enum",
            Name = "BitCircularTimePickerEditMode",
            Description = "",
            Items =
            [
                new()
                {
                    Name = "Normal",
                    Description = "Every part the picker shows can be edited, and settling one moves the dial on to the next.",
                    Value = "0",
                },
                new()
                {
                    Name = "OnlyMinutes",
                    Description = "Only the minute can be edited; the rest of the current value is kept as it is.",
                    Value = "1",
                },
                new()
                {
                    Name = "OnlyHours",
                    Description = "Only the hour can be edited; the rest of the current value is kept as it is.",
                    Value = "2",
                },
                new()
                {
                    Name = "OnlySeconds",
                    Description = "Only the second can be edited; the rest of the current value is kept as it is. The picker deals in seconds in this mode whether or not ShowSeconds is set.",
                    Value = "3",
                }
            ]
        },
        new()
        {
            Id = "view-enum",
            Name = "BitCircularTimePickerView",
            Description = "",
            Items =
            [
                new()
                {
                    Name = "Hour",
                    Description = "The dial selects the hour.",
                    Value = "0",
                },
                new()
                {
                    Name = "Minute",
                    Description = "The dial selects the minute.",
                    Value = "1",
                },
                new()
                {
                    Name = "Second",
                    Description = "The dial selects the second, which only a picker that shows the seconds ever moves on to.",
                    Value = "2",
                }
            ]
        },
        DemoSharedEnums.BitTimeFormat(),
        DemoSharedEnums.BitSize(),
        DemoSharedEnums.BitColor()
    ];

    private readonly List<ComponentSubClass> componentSubClasses =
    [
        new()
        {
            Id = "timepicker-class-styles",
            Title = "BitCircularTimePickerClassStyles",
            Parameters =
            [
                new()
                {
                    Name = "Root",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the root element of the BitCircularTimePicker."
                },
                new()
                {
                    Name = "Focused",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles added to the root of the BitCircularTimePicker while the field or its open callout holds the focus."
                },
                new()
                {
                    Name = "Label",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the Label of the BitCircularTimePicker."
                },
                new()
                {
                    Name = "InputWrapper",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the input wrapper of the BitCircularTimePicker."
                },
                new()
                {
                    Name = "InputContainer",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the input container of the BitCircularTimePicker."
                },
                new()
                {
                    Name = "Input",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the input of the BitCircularTimePicker."
                },
                new()
                {
                    Name = "Icon",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the icon of the BitCircularTimePicker."
                },
                new()
                {
                    Name = "ErrorMessageContainer",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the error message container of the circular time picker.",
                },
                new()
                {
                    Name = "ErrorMessage",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the error message text of the circular time picker.",
                },
                new()
                {
                    Name = "Overlay",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the transparent overlay behind the open callout, a click on which closes it."
                },
                new()
                {
                    Name = "Callout",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the callout of the BitCircularTimePicker - the dial of a standalone picker. It is rendered beside the root rather than inside it, so Class does not reach it."
                },
                new()
                {
                    Name = "CalloutContainer",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the callout container of the BitCircularTimePicker."
                },
                new()
                {
                    Name = "CalloutHeader",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the callout header, the container of the CalloutHeaderTemplate."
                },
                new()
                {
                    Name = "CalloutFooter",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the callout footer, the container of the CalloutFooterTemplate."
                },
                new()
                {
                    Name = "Toolbar",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the toolbar of the BitCircularTimePicker."
                },
                new()
                {
                    Name = "Body",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the body of the BitCircularTimePicker - everything under the toolbar: the clock, the AM/PM pair when it is placed there, and the row of actions."
                },
                new()
                {
                    Name = "HourMinuteContainer",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the hour and minute container of the BitCircularTimePicker."
                },
                new()
                {
                    Name = "HourButton",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the hour button of the BitCircularTimePicker."
                },
                new()
                {
                    Name = "MinuteButton",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the minute button of the BitCircularTimePicker."
                },
                new()
                {
                    Name = "SecondButton",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the second button of the BitCircularTimePicker."
                },
                new()
                {
                    Name = "HourMinuteSeparator",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the hour minute separator of the BitCircularTimePicker."
                },
                new()
                {
                    Name = "HourMinuteText",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the hour/minute text rendered in the single-part edit modes of the BitCircularTimePicker."
                },
                new()
                {
                    Name = "AmPmContainer",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the AM/PM container of the BitCircularTimePicker."
                },
                new()
                {
                    Name = "AmButton",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the AM button of the BitCircularTimePicker."
                },
                new()
                {
                    Name = "PmButton",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the PM button of the BitCircularTimePicker."
                },
                new()
                {
                    Name = "SelectedButtons",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles added to the toolbar part the dial is on and to the selected half of the AM/PM pair."
                },
                new()
                {
                    Name = "ClockContainer",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the clock container of the BitCircularTimePicker."
                },
                new()
                {
                    Name = "ClockFace",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the clock face of the BitCircularTimePicker."
                },
                new()
                {
                    Name = "ClockPin",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the clock pin of the BitCircularTimePicker."
                },
                new()
                {
                    Name = "ClockNumber",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the clock number of the BitCircularTimePicker."
                },
                new()
                {
                    Name = "ClockSelectedNumber",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the clock selected number of the BitCircularTimePicker."
                },
                new()
                {
                    Name = "ClockDisabledNumber",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for a clock number that cannot be selected, because of the time bounds, the steps or the allowed-value predicates."
                },
                new()
                {
                    Name = "ClockPointer",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the clock pointer of the BitCircularTimePicker."
                },
                new()
                {
                    Name = "ClockPointerThumb",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the clock pointer thumb of the BitCircularTimePicker."
                },
                new()
                {
                    Name = "ClockPointerThumbMinute",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the clock pointer thumb of the BitCircularTimePicker when it does not rest on a number of the dial - between two marks, or on a part of the time that has not been set yet."
                },
                new()
                {
                    Name = "Actions",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the row holding the \"now\" and \"clear\" buttons of the BitCircularTimePicker."
                },
                new()
                {
                    Name = "NowButton",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the button that sets the BitCircularTimePicker to the current time."
                },
                new()
                {
                    Name = "ClearButton",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the button that clears the value of the BitCircularTimePicker."
                },
                new()
                {
                    Name = "CloseButton",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the close button of the BitCircularTimePicker."
                },
                new()
                {
                    Name = "CloseButtonIcon",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the close button icon of the BitCircularTimePicker."
                }
            ]
        }
    ];



    private readonly List<ComponentCssVariable> componentCssVariables =
    [
        new()
        {
            Name = "--bit-CircularTimePicker-color",
            DefaultValue = "--bit-clr-pri",
            Description = "The accent of the picker: the toolbar, the hand, the pin, the selected number and the action buttons. Every part that follows it can also be re-pointed on its own. The Color parameter wins over it."
        },
        new()
        {
            Name = "--bit-CircularTimePicker-text-color",
            DefaultValue = "--bit-clr-pri-text",
            Description = "The foreground drawn on top of the accent - the read-out in the toolbar, the selected number and the selected meridiem. The Color parameter wins over it."
        },
        new()
        {
            Name = "--bit-CircularTimePicker-focus-color",
            DefaultValue = "--bit-clr-pri-focus",
            Description = "The focus ring of the field, the dial, the action buttons and the close button. The Color parameter wins over it. While it is unset, the focus ring is the library's own --bit-shd-focus-ring, so replacing that token re-shapes it too."
        },
        new()
        {
            Name = "--bit-CircularTimePicker-label-color",
            DefaultValue = "--bit-clr-fg-pri",
            Description = "The label above the field."
        },
        new()
        {
            Name = "--bit-CircularTimePicker-label-font-size",
            DefaultValue = "--bit-tpg-fs-sm",
            Description = "The text size of that label. Small, medium and large map to --bit-tpg-fs-xs, --bit-tpg-fs-sm and --bit-tpg-fs-md. The Size parameter wins over it."
        },
        new()
        {
            Name = "--bit-CircularTimePicker-input-background",
            DefaultValue = "--bit-clr-bg-pri",
            Description = "The background of the field."
        },
        new()
        {
            Name = "--bit-CircularTimePicker-input-color",
            DefaultValue = "--bit-clr-fg-pri",
            Description = "The text in the field."
        },
        new()
        {
            Name = "--bit-CircularTimePicker-placeholder-color",
            DefaultValue = "--bit-clr-fg-sec",
            Description = "The placeholder of the field. It replaces the grey the browser picks on its own, which is not derived from the theme and drops below the contrast floor on most surfaces."
        },
        new()
        {
            Name = "--bit-CircularTimePicker-input-font-size",
            DefaultValue = "--bit-tpg-fs-sm",
            Description = "The size of that text. Small, medium and large map to --bit-tpg-fs-xs, --bit-tpg-fs-sm and --bit-tpg-fs-md. The Size parameter wins over it."
        },
        new()
        {
            Name = "--bit-CircularTimePicker-input-height",
            DefaultValue = "--bit-siz-ctrl-md",
            Description = "The height of the field, which is what lines it up with the other controls of a form. Small, medium and large map to --bit-siz-ctrl-sm, --bit-siz-ctrl-md and --bit-siz-ctrl-lg. The Size parameter wins over it."
        },
        new()
        {
            Name = "--bit-CircularTimePicker-input-padding",
            DefaultValue = "spacing(1) on the inline sides",
            Description = "The padding of the field, around the text and the icon together."
        },
        new()
        {
            Name = "--bit-CircularTimePicker-border-color",
            DefaultValue = "--bit-clr-brd-pri",
            Description = "The border of the field, the underline of the Underlined variant and the frame of the meridiem pair under the clock."
        },
        new()
        {
            Name = "--bit-CircularTimePicker-border-width",
            DefaultValue = "--bit-shp-brd-width",
            Description = "The thickness of all three."
        },
        new()
        {
            Name = "--bit-CircularTimePicker-border-radius",
            DefaultValue = "--bit-shp-radius-control",
            Description = "The corner radius of the field, the action buttons, the close button and the meridiem pair."
        },
        new()
        {
            Name = "--bit-CircularTimePicker-icon-color",
            DefaultValue = "--bit-clr-fg-sec",
            Description = "The clock glyph in the field. It takes the accent instead while the field holds focus."
        },
        new()
        {
            Name = "--bit-CircularTimePicker-callout-background",
            DefaultValue = "--bit-clr-bg-pri",
            Description = "The surface the clock sits on."
        },
        new()
        {
            Name = "--bit-CircularTimePicker-callout-radius",
            DefaultValue = "--bit-shp-radius-popup",
            Description = "The corner radius of that surface."
        },
        new()
        {
            Name = "--bit-CircularTimePicker-callout-shadow",
            DefaultValue = "--bit-shd-popup",
            Description = "The shadow under the callout. The responsive sheet keeps its own."
        },
        new()
        {
            Name = "--bit-CircularTimePicker-toolbar-background",
            DefaultValue = "--bit-CircularTimePicker-color",
            Description = "The bar carrying the read-out. Set it on its own for a toolbar that does not follow the accent of the dial. The Color parameter wins over it."
        },
        new()
        {
            Name = "--bit-CircularTimePicker-toolbar-color",
            DefaultValue = "--bit-CircularTimePicker-text-color",
            Description = "The foreground of that bar, which the parts of the time and the meridiem pair inside it inherit. The Color parameter wins over it."
        },
        new()
        {
            Name = "--bit-CircularTimePicker-toolbar-padding",
            DefaultValue = "spacing(2) on the block sides",
            Description = "The padding of that bar."
        },
        new()
        {
            Name = "--bit-CircularTimePicker-time-font-size",
            DefaultValue = "--bit-tpg-fs-4xl * 1.375",
            Description = "The size of the read-out in the toolbar. The Size parameter wins over it."
        },
        new()
        {
            Name = "--bit-CircularTimePicker-inactive-color",
            DefaultValue = "The toolbar foreground, undimmed",
            Description = "The parts of the time the dial is not on, and the half of the meridiem that is not selected. They are told apart by the rule under the active one rather than by being dimmed, since the toolbar foreground barely clears the contrast floor over the accent to begin with - set this only on a theme whose accent has the headroom for a dim."
        },
        new()
        {
            Name = "--bit-CircularTimePicker-clock-size",
            DefaultValue = "spacing(32.5)",
            Description = "The diameter of the dial. Both rings, the length of the hand and the hit test are derived from it, so overriding it re-lays the whole clock out. The Size parameter wins over it."
        },
        new()
        {
            Name = "--bit-CircularTimePicker-clock-background",
            DefaultValue = "--bit-clr-bg-sec",
            Description = "The face of the dial."
        },
        new()
        {
            Name = "--bit-CircularTimePicker-clock-margin",
            DefaultValue = "spacing(2)",
            Description = "The room between the dial and everything around it."
        },
        new()
        {
            Name = "--bit-CircularTimePicker-number-size",
            DefaultValue = "spacing(4)",
            Description = "The diameter of one number on the dial, which is also its pointer target and the size of its selected disc. The two rings of the 24-hour dial are laid out from what it leaves of the clock, and the pointer tells them apart at a fixed fraction of the radius - so a much larger number wants a larger --bit-CircularTimePicker-clock-size with it. The Size parameter wins over it."
        },
        new()
        {
            Name = "--bit-CircularTimePicker-number-font-size",
            DefaultValue = "1em (the callout's --bit-tpg-fs-sm)",
            Description = "The text size of those numbers. The Size parameter wins over it."
        },
        new()
        {
            Name = "--bit-CircularTimePicker-number-color",
            DefaultValue = "--bit-clr-fg-pri",
            Description = "The numbers of the outer ring, the meridiem pair under the clock and the close button."
        },
        new()
        {
            Name = "--bit-CircularTimePicker-inner-number-color",
            DefaultValue = "--bit-clr-fg-sec",
            Description = "The numbers of the inner ring, which only the 24-hour dial has."
        },
        new()
        {
            Name = "--bit-CircularTimePicker-number-hover-background",
            DefaultValue = "--bit-clr-bg-pri-hover",
            Description = "The number under the pointer. Only a number that can still be picked lights up."
        },
        new()
        {
            Name = "--bit-CircularTimePicker-selected-number-color",
            DefaultValue = "--bit-CircularTimePicker-text-color",
            Description = "The number the hand rests on. The Color parameter wins over it."
        },
        new()
        {
            Name = "--bit-CircularTimePicker-selected-number-background",
            DefaultValue = "--bit-CircularTimePicker-color",
            Description = "The disc behind it. The Color parameter wins over it."
        },
        new()
        {
            Name = "--bit-CircularTimePicker-disabled-number-color",
            DefaultValue = "--bit-clr-fg-dis",
            Description = "A number the bounds, the steps or the allowed-value predicates rule out."
        },
        new()
        {
            Name = "--bit-CircularTimePicker-pointer-color",
            DefaultValue = "--bit-CircularTimePicker-color",
            Description = "The hand, the pin at the center and the ring of the thumb, which are one object drawn in three pieces. The Color parameter wins over it."
        },
        new()
        {
            Name = "--bit-CircularTimePicker-pointer-width",
            DefaultValue = "spacing(0.25)",
            Description = "The thickness of the hand."
        },
        new()
        {
            Name = "--bit-CircularTimePicker-pin-size",
            DefaultValue = "spacing(0.75)",
            Description = "The diameter of the pin at the center of the dial."
        },
        new()
        {
            Name = "--bit-CircularTimePicker-thumb-size",
            DefaultValue = "spacing(3.5)",
            Description = "The disc at the end of the hand where it rests on a number. The Size parameter wins over it."
        },
        new()
        {
            Name = "--bit-CircularTimePicker-minor-thumb-size",
            DefaultValue = "spacing(1.75)",
            Description = "The ring the thumb shrinks to between two marks, or on a part of the time that has not been set yet. The Size parameter wins over it."
        },
        new()
        {
            Name = "--bit-CircularTimePicker-ampm-font-size",
            DefaultValue = "--bit-tpg-fs-xl",
            Description = "The meridiem pair beside the time in the toolbar. The Size parameter wins over it."
        },
        new()
        {
            Name = "--bit-CircularTimePicker-clock-ampm-font-size",
            DefaultValue = "--bit-tpg-fs-sm",
            Description = "The meridiem pair under the clock, which AmPmInClock moves it to. The Size parameter wins over it."
        },
        new()
        {
            Name = "--bit-CircularTimePicker-selected-ampm-color",
            DefaultValue = "--bit-CircularTimePicker-text-color",
            Description = "The foreground of the selected half of that pair. The Color parameter wins over it."
        },
        new()
        {
            Name = "--bit-CircularTimePicker-selected-ampm-background",
            DefaultValue = "--bit-CircularTimePicker-color",
            Description = "Its background and border. The Color parameter wins over it."
        },
        new()
        {
            Name = "--bit-CircularTimePicker-action-color",
            DefaultValue = "--bit-CircularTimePicker-color",
            Description = "The \"now\" and \"clear\" buttons under the clock. The Color parameter wins over it."
        },
        new()
        {
            Name = "--bit-CircularTimePicker-action-font-size",
            DefaultValue = "--bit-tpg-fs-sm",
            Description = "The text size of those buttons."
        },
        new()
        {
            Name = "--bit-CircularTimePicker-close-button-color",
            DefaultValue = "--bit-CircularTimePicker-toolbar-color",
            Description = "The close button. It is laid over the corner of the toolbar, so it is painted for the accent there; under a CalloutHeaderTemplate it takes that corner instead and falls back to --bit-clr-fg-pri. Over the toolbar the Color parameter wins over it; under a header it is the variable's alone."
        },
        new()
        {
            Name = "--bit-CircularTimePicker-disabled-color",
            DefaultValue = "--bit-clr-fg-dis",
            Description = "The foreground of every disabled part - the label, the field, the toolbar, the numbers and the actions."
        },
        new()
        {
            Name = "--bit-CircularTimePicker-disabled-background",
            DefaultValue = "--bit-clr-bg-dis",
            Description = "The background of the disabled field and toolbar, and of the hand and the selected number with it."
        },
        new()
        {
            Name = "--bit-CircularTimePicker-disabled-border-color",
            DefaultValue = "--bit-clr-brd-dis",
            Description = "The border of the disabled field and of the meridiem pair."
        },
        new()
        {
            Name = "--bit-CircularTimePicker-invalid-color",
            DefaultValue = "--bit-clr-err / --bit-clr-err-fg",
            Description = "The border and the icon of an invalid field, the rule around an invalid standalone dial, and the error message."
        }
    ];



    private readonly BitCircularTimePickerParams[] bookingPickerParams =
    [
        new()
        {
            MinuteStep = 15,
            ShowNowButton = true,
            ShowClearButton = true,
            AmPmInClock = true,
            Color = BitColor.Tertiary,
            StartingValue = new TimeSpan(14, 0, 0),
            TimeFormat = BitTimeFormat.TwelveHours
        }
    ];

    private TimeSpan? selectedTime = new(5, 12, 0);
    private TimeSpan? changedTime;
    private TimeSpan? secondsTime = new(14, 5, 30);
    private TimeSpan? readOnlyTime = new(2, 50, 0);
    private TimeSpan? classesValue;
    private bool isCalloutOpen;
    private BitCircularTimePickerView? changedView;
    private FormValidationCircularTimePickerModel formValidationCircularTimePickerModel = new();
    private FormValidationCircularTimePickerModel standaloneValidationModel = new();
    private string successMessage = string.Empty;
    private BitCircularTimePicker circularTimePicker = default!;
    private readonly List<string> eventLogs = [];

    private void LogOpen() => Log("OnOpen");
    private void LogClose() => Log("OnClose");
    private void LogClick() => Log("OnClick");
    private void LogClear() => Log("OnClear");
    private void LogFocusIn() => Log("OnFocusIn");
    private void LogFocusOut() => Log("OnFocusOut");
    private void LogViewChange(BitCircularTimePickerView view) => Log($"OnViewChange: {view}");
    private void LogSelectTime(TimeSpan? time) => Log($"OnSelectTime: {time}");
    private void LogChange(TimeSpan? time) => Log($"OnChange: {time}");

    private void Log(string message)
    {
        eventLogs.Insert(0, message);

        if (eventLogs.Count > 8)
        {
            eventLogs.RemoveRange(8, eventLogs.Count - 8);
        }
    }

    // The short time pattern of a culture spells the hour with an "h" where its readers expect a 12-hour clock
    // and with an "H" where they expect a 24-hour one. Only the format tokens of the pattern say so: the "HH 'h' mm"
    // of fr-CA carries an h of its own, as a quoted literal that is text of the culture rather than an hour token.
    private static BitTimeFormat GetTimeFormatOf(CultureInfo culture)
    {
        var pattern = culture.DateTimeFormat.ShortTimePattern;

        char? quote = null;

        for (var i = 0; i < pattern.Length; i++)
        {
            var current = pattern[i];

            // An escaped character stands for itself, so it is skipped along with the backslash escaping it.
            if (current == '\\')
            {
                i++;
                continue;
            }

            if (quote.HasValue)
            {
                if (current == quote) quote = null;
                continue;
            }

            if (current is '\'' or '"')
            {
                quote = current;
                continue;
            }

            if (current == 'h') return BitTimeFormat.TwelveHours;
        }

        return BitTimeFormat.TwentyFourHours;
    }

    private async Task OpenCallout()
    {
        await circularTimePicker.OpenCallout();
    }

    private async Task HandleValidSubmit()
    {
        successMessage = "Form Submitted Successfully!";
        await Task.Delay(3000);
        successMessage = string.Empty;
        StateHasChanged();
    }

    private void HandleInvalidSubmit()
    {
        successMessage = string.Empty;
    }
}
