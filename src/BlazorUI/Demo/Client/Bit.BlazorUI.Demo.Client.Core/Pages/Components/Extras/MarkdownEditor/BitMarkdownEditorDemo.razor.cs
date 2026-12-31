using Microsoft.AspNetCore.Components.Forms;

namespace Bit.BlazorUI.Demo.Client.Core.Pages.Components.Extras.MarkdownEditor;

public partial class BitMarkdownEditorDemo
{
    /// <summary>The topic the address names (/components/markdowneditor/{Topic}); null for the overview.</summary>
    [Parameter] public string? Topic { get; set; }

    private readonly List<ComponentParameter> componentParameters =
    [
        new()
        {
            Name = "AcceptedImageTypes",
            Type = "string?",
            DefaultValue = "null",
            Description = "The image types the paste/drop/picker upload accepts, as a comma separated list of MIME types or extensions (image/png,image/jpeg or .png,.jpg). Null accepts every image type.",
        },
        new()
        {
            Name = "AutoClosePairs",
            Type = "bool",
            DefaultValue = "false",
            Description = "Closes a bracket or a quote as it is typed with nothing selected: the closing half is inserted after the caret, typing that closing character steps over it instead of doubling it, and Backspace between the two halves removes both. Only ( [ { ` and \" take part.",
        },
        new()
        {
            Name = "AutoFocus",
            Type = "bool",
            DefaultValue = "false",
            Description = "Moves the keyboard focus into the editor as soon as it is initialized.",
        },
        new()
        {
            Name = "AutoHeight",
            Type = "bool",
            DefaultValue = "false",
            Description = "Grows the editor with its content instead of scrolling it, from MinHeight up to MaxHeight (past which it scrolls again). Height and Resizable have no effect while it is on.",
        },
        new()
        {
            Name = "AutoPair",
            Type = "bool",
            DefaultValue = "true",
            Description = "Enables wrapping the current selection when a pairing character (for example *, `, [) is typed.",
        },
        new()
        {
            Name = "AutoSaveId",
            Type = "string?",
            DefaultValue = "null",
            Description = "A stable key under which the editor content is autosaved to the browser's localStorage. When set, a draft is written as the user types and restored on initialization if no Value/DefaultValue is supplied.",
        },
        new()
        {
            Name = "BoldStyle",
            Type = "BitMarkdownEditorEmphasisStyle",
            DefaultValue = "BitMarkdownEditorEmphasisStyle.Asterisk",
            Description = "The characters the Bold command wraps a selection in: ** (the default) or __.",
            LinkType = LinkType.Link,
            Href = "#emphasis-style-enum",
        },
        new()
        {
            Name = "BulletStyle",
            Type = "BitMarkdownEditorBulletStyle",
            DefaultValue = "BitMarkdownEditorBulletStyle.Dash",
            Description = "The character an unordered or task list item starts with: - (the default), * or +.",
            LinkType = LinkType.Link,
            Href = "#bullet-style-enum",
        },
        new()
        {
            Name = "ChangeDebounceTime",
            Type = "int",
            DefaultValue = "0",
            Description = "The debounce window (in milliseconds) before the typed value is pushed to .NET. Increase it to reduce interop traffic on Blazor Server.",
        },
        new()
        {
            Name = "Classes",
            Type = "BitMarkdownEditorClassStyles?",
            DefaultValue = "null",
            Description = "Custom CSS classes for different parts of the editor.",
            LinkType = LinkType.Link,
            Href = "#class-styles",
        },
        new()
        {
            Name = "DebounceTime",
            Type = "int",
            DefaultValue = "150",
            Description = "The debounce window (in milliseconds) before the preview re-renders while typing.",
        },
        new()
        {
            Name = "Description",
            Type = "string?",
            DefaultValue = "null",
            Description = "A hint rendered below the panes and tied to the textarea through aria-describedby, so assistive tech reads it out with the field.",
        },
        new()
        {
            Name = "DescriptionTemplate",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "A custom template for the description of the editor, replacing Description.",
        },
        new()
        {
            Name = "ErrorMessage",
            Type = "string?",
            DefaultValue = "null",
            Description = "The message shown under the editor when its content was rejected. It marks the editor invalid, describes the textarea and is announced as it appears. Inside an EditForm, ShowValidationMessage shows the messages of the cascading EditContext in this same place while it is not set.",
        },
        new()
        {
            Name = "FullScreen",
            Type = "bool",
            DefaultValue = "false",
            Description = "Whether the editor is rendered in full-screen mode (two-way bindable).",
        },
        new()
        {
            Name = "Height",
            Type = "string?",
            DefaultValue = "null",
            Description = "The height of the editor (any CSS length). Ignored in full-screen mode.",
        },
        new()
        {
            Name = "IndentUnit",
            Type = "string",
            DefaultValue = "\"  \"",
            Description = "The string inserted per indent level (default: two spaces).",
        },
        new()
        {
            Name = "Invalid",
            Type = "bool",
            DefaultValue = "false",
            Description = "Marks the content as invalid (error border and aria-invalid) for a rejection that does not come from the cascading EditContext.",
        },
        new()
        {
            Name = "ItalicStyle",
            Type = "BitMarkdownEditorEmphasisStyle",
            DefaultValue = "BitMarkdownEditorEmphasisStyle.Asterisk",
            Description = "The character the Italic command wraps a selection in: * (the default) or _.",
            LinkType = LinkType.Link,
            Href = "#emphasis-style-enum",
        },
        new()
        {
            Name = "Label",
            Type = "string?",
            DefaultValue = "null",
            Description = "A visible label rendered above the toolbar and tied to the textarea, so clicking it moves the focus into the editor and assistive tech announces it as the field's name.",
        },
        new()
        {
            Name = "LabelTemplate",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "A custom template for the label of the editor, replacing Label.",
        },
        new()
        {
            Name = "MaxHeight",
            Type = "string?",
            DefaultValue = "null",
            Description = "The largest height the editor may grow to (any CSS length), which is also the ceiling of the Resizable drag handle. Ignored in full-screen mode.",
        },
        new()
        {
            Name = "MaxImageSize",
            Type = "long?",
            DefaultValue = "null",
            Description = "The largest pasted, dropped or picked image (in bytes) the editor uploads. A bigger file is refused before its bytes are read and reported through OnImageRejected.",
        },
        new()
        {
            Name = "MaxLength",
            Type = "int?",
            DefaultValue = "null",
            Description = "The maximum number of characters the editor accepts. When set, the status bar counter shows the limit alongside the count. A command or an image upload that would overrun the limit is refused whole instead of cutting the end of the document off; pasted text is cut down to what still fits.",
        },
        new()
        {
            Name = "MinHeight",
            Type = "string?",
            DefaultValue = "null",
            Description = "The smallest height the editor may shrink to (any CSS length), which is also the floor of the Resizable drag handle. Ignored in full-screen mode.",
        },
        new()
        {
            Name = "Mode",
            Type = "BitMarkdownEditorMode",
            DefaultValue = "BitMarkdownEditorMode.Split",
            Description = "Determines which panes of the editor are visible (edit / split / preview). Two-way bindable.",
            LinkType = LinkType.Link,
            Href = "#editor-mode-enum",
        },
        new()
        {
            Name = "OnBlur",
            Type = "EventCallback",
            DefaultValue = "",
            Description = "Callback for when the editor loses the keyboard focus.",
        },
        new()
        {
            Name = "OnDraftRestored",
            Type = "EventCallback<string?>",
            DefaultValue = "",
            Description = "Callback for an autosaved draft restored at initialization, carrying the restored text. It only fires when AutoSaveId is set and the draft was actually used.",
        },
        new()
        {
            Name = "OnFocus",
            Type = "EventCallback",
            DefaultValue = "",
            Description = "Callback for when the editor receives the keyboard focus.",
        },
        new()
        {
            Name = "OnImageRejected",
            Type = "EventCallback<BitMarkdownEditorImageRejection>",
            DefaultValue = "",
            Description = "Callback for a pasted, dropped or picked image the editor refused to upload because of MaxImageSize, AcceptedImageTypes or MaxLength.",
            LinkType = LinkType.Link,
            Href = "#image-rejection",
        },
        new()
        {
            Name = "OnImageUpload",
            Type = "Func<BitMarkdownEditorImageUploadInfo, Task<string?>>?",
            DefaultValue = "null",
            Description = "A handler that uploads a pasted, dropped or picked image and returns the URL to reference it by. When set, the editor enables clipboard-paste and drag-and-drop image upload and shows the toolbar's upload button; returning null cancels the insertion.",
            LinkType = LinkType.Link,
            Href = "#image-upload-info",
        },
        new()
        {
            Name = "OnSubmit",
            Type = "EventCallback<string?>",
            DefaultValue = "",
            Description = "Callback for Ctrl/Cmd+Enter pressed inside the editor, carrying the current value. The shortcut is only captured while this callback is set, so a form that binds it elsewhere keeps its own submit key otherwise.",
        },
        new()
        {
            Name = "Placeholder",
            Type = "string?",
            DefaultValue = "null",
            Description = "The placeholder text shown when the editor is empty.",
        },
        new()
        {
            Name = "PreviewPipeline",
            Type = "BitMarkdownPipeline?",
            DefaultValue = "null",
            Description = "The markdown processing pipeline used by the preview pane. Defaults to BitMarkdownPipelines.GitHub.",
        },
        new()
        {
            Name = "PreviewTemplate",
            Type = "RenderFragment<string>?",
            DefaultValue = "null",
            Description = "A custom template to render the preview pane. Receives the current markdown value and replaces the built-in BitMarkdownViewer based preview.",
        },
        new()
        {
            Name = "Resizable",
            Type = "bool",
            DefaultValue = "false",
            Description = "Lets the user drag the bottom edge of the editor to change its height.",
        },
        new()
        {
            Name = "ShowCursorPosition",
            Type = "bool",
            DefaultValue = "false",
            Description = "Whether the status bar reports the caret's line and column, and how much text is selected. Reporting it costs a (debounced) round trip per caret move, so it is off by default.",
        },
        new()
        {
            Name = "ShowReadingTime",
            Type = "bool",
            DefaultValue = "false",
            Description = "Whether the estimated reading time is shown in the status bar.",
        },
        new()
        {
            Name = "ShowStatusBar",
            Type = "bool",
            DefaultValue = "true",
            Description = "Whether the word/character status bar is shown.",
        },
        new()
        {
            Name = "ShowToolbar",
            Type = "bool",
            DefaultValue = "true",
            Description = "Whether the formatting toolbar is shown.",
        },
        new()
        {
            Name = "ShowValidationMessage",
            Type = "bool",
            DefaultValue = "false",
            Description = "Shows the messages the cascading EditContext holds for the bound field under the editor, where ErrorMessage goes, so an EditForm needs no ValidationMessage component beside the editor. The textarea references them through aria-describedby, so they are read out whenever it takes the focus; they are not announced as they appear, since a submit validates every field at once. An ErrorMessage of the app's own wins the place while it is set.",
        },
        new()
        {
            Name = "SpellCheck",
            Type = "bool",
            DefaultValue = "true",
            Description = "Enables the native browser spell checking in the textarea.",
        },
        new()
        {
            Name = "StickyToolbar",
            Type = "bool",
            DefaultValue = "false",
            Description = "Keeps the toolbar on screen while the page scrolls past a tall editor, pinned --bit-MarkdownEditor-toolbar-sticky-offset below the top of the scrolling ancestor.",
        },
        new()
        {
            Name = "Strings",
            Type = "BitMarkdownEditorStrings?",
            DefaultValue = "null",
            Description = "The localized strings of the editor UI (toolbar titles, status bar, find panel, help panel, aria labels). Defaults to English.",
            LinkType = LinkType.Link,
            Href = "#strings",
        },
        new()
        {
            Name = "Styles",
            Type = "BitMarkdownEditorClassStyles?",
            DefaultValue = "null",
            Description = "Custom CSS styles for different parts of the editor.",
            LinkType = LinkType.Link,
            Href = "#class-styles",
        },
        new()
        {
            Name = "SyncScroll",
            Type = "bool",
            DefaultValue = "true",
            Description = "Synchronizes scrolling between the editor and preview panes in split mode.",
        },
        new()
        {
            Name = "TabIndents",
            Type = "bool",
            DefaultValue = "true",
            Description = "Whether the Tab key indents the selection instead of moving the focus to the next control. Pressing Escape first always lets a single Tab out, either way.",
        },
        new()
        {
            Name = "TableColumns",
            Type = "int",
            DefaultValue = "2",
            Description = "How many columns the toolbar's table command inserts.",
        },
        new()
        {
            Name = "TableRows",
            Type = "int",
            DefaultValue = "1",
            Description = "How many body rows the toolbar's table command inserts, beside its header row.",
        },
        new()
        {
            Name = "Toolbar",
            Type = "IReadOnlyList<BitMarkdownEditorToolbarItem>?",
            DefaultValue = "null",
            Description = "A custom toolbar layout. Defaults to BitMarkdownEditorToolbar.Default when null.",
            LinkType = LinkType.Link,
            Href = "#toolbar-item",
        },
        new()
        {
            Name = "WordsPerMinute",
            Type = "int",
            DefaultValue = "200",
            Description = "Words-per-minute used to estimate the reading time shown in the status bar.",
        },
    ];

    private readonly List<ComponentParameter> componentPublicMembers =
    [
        new()
        {
            Name = "CanUndo",
            Type = "bool",
            DefaultValue = "false",
            Description = "True when there is at least one change that can be undone.",
        },
        new()
        {
            Name = "CanRedo",
            Type = "bool",
            DefaultValue = "false",
            Description = "True when there is at least one undone change that can be redone.",
        },
        new()
        {
            Name = "GetValue",
            Type = "Func<ValueTask<string>>",
            DefaultValue = "",
            Description = "Returns the current value of the editor directly from the textarea.",
        },
        new()
        {
            Name = "Run",
            Type = "Func<BitMarkdownEditorCommand, ValueTask>",
            DefaultValue = "",
            Description = "Runs a specific command on the current selection of the editor.",
            LinkType = LinkType.Link,
            Href = "#command-enum",
        },
        new()
        {
            Name = "Insert",
            Type = "Func<string, ValueTask>",
            DefaultValue = "",
            Description = "Inserts the given markdown text at the current selection (replacing it) as a single undo step.",
        },
        new()
        {
            Name = "Replace",
            Type = "Func<string, string, bool, bool, ValueTask<int>>",
            DefaultValue = "",
            Description = "Replaces occurrences of a search term and returns the replacement count. With all off, the first occurrence at or after the caret is replaced (wrapping to the top).",
        },
        new()
        {
            Name = "FindNext",
            Type = "Func<string, bool, ValueTask<BitMarkdownEditorFindResult>>",
            DefaultValue = "",
            Description = "Selects the next occurrence of the search term after the caret, wrapping around the end of the document.",
            LinkType = LinkType.Link,
            Href = "#find-result",
        },
        new()
        {
            Name = "FindPrevious",
            Type = "Func<string, bool, ValueTask<BitMarkdownEditorFindResult>>",
            DefaultValue = "",
            Description = "Selects the occurrence of the search term before the caret, wrapping around the start of the document.",
            LinkType = LinkType.Link,
            Href = "#find-result",
        },
        new()
        {
            Name = "GetSelection",
            Type = "Func<ValueTask<BitMarkdownEditorSelection>>",
            DefaultValue = "",
            Description = "Returns the current selection range of the editor along with the selected text.",
            LinkType = LinkType.Link,
            Href = "#selection",
        },
        new()
        {
            Name = "SetSelection",
            Type = "Func<int, int, ValueTask>",
            DefaultValue = "",
            Description = "Selects the given range in the editor and moves the focus into it. The range is clamped to the current content length.",
        },
        new()
        {
            Name = "ClearDraft",
            Type = "Func<ValueTask>",
            DefaultValue = "",
            Description = "Clears the autosaved draft (if AutoSaveId is set), e.g. after the content has been persisted server-side.",
        },
        new()
        {
            Name = "Undo",
            Type = "Func<ValueTask>",
            DefaultValue = "",
            Description = "Reverts the editor to the previous state in the undo history.",
        },
        new()
        {
            Name = "Redo",
            Type = "Func<ValueTask>",
            DefaultValue = "",
            Description = "Re-applies the most recently undone change.",
        },
        new()
        {
            Name = "Focus",
            Type = "Func<ValueTask>",
            DefaultValue = "",
            Description = "Moves the keyboard focus into the editor textarea.",
        },
        new()
        {
            Name = "Blur",
            Type = "Func<ValueTask>",
            DefaultValue = "",
            Description = "Moves the keyboard focus out of the editor textarea.",
        },
    ];

    private readonly List<ComponentCssVariable> componentCssVariables =
    [
        new() { Name = "--bit-MarkdownEditor-color", DefaultValue = "--bit-clr-fg-pri", Description = "Text color of the editor." },
        new() { Name = "--bit-MarkdownEditor-background", DefaultValue = "--bit-clr-bg-pri", Description = "Background of the editor." },
        new() { Name = "--bit-MarkdownEditor-border-color", DefaultValue = "--bit-clr-brd-pri", Description = "Color of the outer border." },
        new() { Name = "--bit-MarkdownEditor-border-width", DefaultValue = "--bit-shp-brd-width", Description = "Width of the outer border." },
        new() { Name = "--bit-MarkdownEditor-border-radius", DefaultValue = "--bit-shp-radius-surface", Description = "Corner radius of the editor." },
        new() { Name = "--bit-MarkdownEditor-divider-color", DefaultValue = "--bit-clr-brd-sec", Description = "Lines between the toolbar, panes and status bar, and the toolbar separators." },
        new() { Name = "--bit-MarkdownEditor-focus-color", DefaultValue = "--bit-clr-pri-focus", Description = "Every focus indicator of the editor, and the drop-target frame. While it is unset, the focus ring is the library's own --bit-shd-focus-ring, so replacing that token re-shapes it too." },
        new() { Name = "--bit-MarkdownEditor-error-color", DefaultValue = "--bit-clr-err / --bit-clr-err-fg", Description = "Border of an invalid editor, its error message, the required asterisk and the counter at its limit." },
        new() { Name = "--bit-MarkdownEditor-height", DefaultValue = "spacing(40)", Description = "Height of the panes (the Height parameter sets it on the instance)." },
        new() { Name = "--bit-MarkdownEditor-min-height", DefaultValue = "spacing(15)", Description = "Smallest height of the panes (the MinHeight parameter sets it on the instance)." },
        new() { Name = "--bit-MarkdownEditor-max-height", DefaultValue = "none", Description = "Largest height of the panes (the MaxHeight parameter sets it on the instance)." },
        new() { Name = "--bit-MarkdownEditor-pane-min-width", DefaultValue = "18rem", Description = "Narrowest a split pane gets before the two stack; 0 keeps them side by side." },
        new() { Name = "--bit-MarkdownEditor-font-family", DefaultValue = "--bit-tpg-font-family-mono", Description = "Font of the textarea." },
        new() { Name = "--bit-MarkdownEditor-font-size", DefaultValue = "--bit-tpg-fs-sm", Description = "Font size of the textarea." },
        new() { Name = "--bit-MarkdownEditor-line-height", DefaultValue = "1.6", Description = "Line height of the textarea." },
        new() { Name = "--bit-MarkdownEditor-padding", DefaultValue = "spacing(1.5) spacing(1.75)", Description = "Padding of the textarea." },
        new() { Name = "--bit-MarkdownEditor-placeholder-color", DefaultValue = "--bit-clr-fg-sec", Description = "Placeholder text of the textarea and of the find and replace boxes." },
        new() { Name = "--bit-MarkdownEditor-label-color", DefaultValue = "--bit-MarkdownEditor-color", Description = "Text of the label." },
        new() { Name = "--bit-MarkdownEditor-label-font-size", DefaultValue = "--bit-tpg-fs-sm", Description = "Size of the label." },
        new() { Name = "--bit-MarkdownEditor-label-font-weight", DefaultValue = "--bit-tpg-field-label-font-weight", Description = "Weight of the label." },
        new() { Name = "--bit-MarkdownEditor-label-letter-spacing", DefaultValue = "--bit-tpg-ctrl-letter-spacing", Description = "Tracking of the label." },
        new() { Name = "--bit-MarkdownEditor-preview-background", DefaultValue = "transparent", Description = "Background of the preview pane." },
        new() { Name = "--bit-MarkdownEditor-preview-padding", DefaultValue = "spacing(1.5) spacing(2)", Description = "Padding of the preview pane." },
        new() { Name = "--bit-MarkdownEditor-toolbar-background", DefaultValue = "--bit-clr-bg-sec", Description = "Background of the toolbar and the find panel." },
        new() { Name = "--bit-MarkdownEditor-toolbar-sticky-offset", DefaultValue = "0", Description = "Gap between a StickyToolbar and the top of the scrolling ancestor once it is pinned (the height of a fixed header)." },
        new() { Name = "--bit-MarkdownEditor-button-size", DefaultValue = "--bit-siz-ctrl-md", Description = "Width and height of a toolbar button." },
        new() { Name = "--bit-MarkdownEditor-button-color", DefaultValue = "--bit-clr-fg-sec", Description = "Glyph of a toolbar button." },
        new() { Name = "--bit-MarkdownEditor-button-radius", DefaultValue = "--bit-shp-radius-button", Description = "Corner radius of a toolbar button." },
        new() { Name = "--bit-MarkdownEditor-button-hover-color", DefaultValue = "--bit-clr-fg-pri", Description = "Glyph of a toolbar button under the pointer." },
        new() { Name = "--bit-MarkdownEditor-button-hover-background", DefaultValue = "--bit-clr-bg-sec-hover", Description = "Background of a toolbar button under the pointer." },
        new() { Name = "--bit-MarkdownEditor-button-active-color", DefaultValue = "--bit-clr-pri-text", Description = "Glyph of a pressed button (the format at the caret, an open panel)." },
        new() { Name = "--bit-MarkdownEditor-button-active-background", DefaultValue = "--bit-clr-pri", Description = "Background of a pressed button." },
        new() { Name = "--bit-MarkdownEditor-statusbar-color", DefaultValue = "--bit-clr-fg-sec", Description = "Text of the status bar." },
        new() { Name = "--bit-MarkdownEditor-statusbar-background", DefaultValue = "--bit-clr-bg-sec", Description = "Background of the status bar." },
    ];

    private readonly List<ComponentSubClass> componentSubClasses =
    [
        new()
        {
            Id = "toolbar-item",
            Title = "BitMarkdownEditorToolbarItem",
            Description = "Describes a single button (or separator) in the editor toolbar. The toolbar is fully data-driven, so consumers can reorder, remove, or add items by supplying their own list to the Toolbar parameter.",
            Parameters =
            [
                new()
                {
                    Name = "Name",
                    Type = "string",
                    DefaultValue = "string.Empty",
                    Description = "Stable identifier, handy for tests and custom styling. The names of the default toolbar are also the keys the Strings parameter localizes by.",
                },
                new()
                {
                    Name = "Title",
                    Type = "string",
                    DefaultValue = "string.Empty",
                    Description = "Tooltip / accessible label shown to the user.",
                },
                new()
                {
                    Name = "Icon",
                    Type = "string",
                    DefaultValue = "string.Empty",
                    Description = "Raw inline markup rendered inside the button: an SVG, or the element of an external icon font. Takes precedence over IconName.",
                },
                new()
                {
                    Name = "IconName",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "The name of a built-in Fabric MDL2 icon (e.g. BitIconName.Save) drawn when Icon is empty.",
                },
                new()
                {
                    Name = "Type",
                    Type = "BitMarkdownEditorToolbarItemType",
                    DefaultValue = "BitMarkdownEditorToolbarItemType.Command",
                    Description = "How the item behaves when activated.",
                    LinkType = LinkType.Link,
                    Href = "#toolbar-item-type-enum",
                },
                new()
                {
                    Name = "Command",
                    Type = "BitMarkdownEditorCommand?",
                    DefaultValue = "null",
                    Description = "The text command to run when the Type is Command.",
                    LinkType = LinkType.Link,
                    Href = "#command-enum",
                },
                new()
                {
                    Name = "Shortcut",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "The keyboard shortcut of the item, e.g. \"Ctrl+S\": shown in the tooltip and reported as aria-keyshortcuts. On a Command or Custom item it is also bound (ahead of a built-in shortcut on the same keys), and a custom one is listed in the shortcuts panel. It needs Ctrl/Cmd or Alt unless it is a function key.",
                },
                new()
                {
                    Name = "OnClick",
                    Type = "Func<BitMarkdownEditor, Task>?",
                    DefaultValue = "null",
                    Description = "Callback used when the Type is Custom. Receives the editor instance so the handler can read or rewrite the content; a handler written in a component re-renders it afterwards.",
                },
                new()
                {
                    Name = "Children",
                    Type = "IReadOnlyList<BitMarkdownEditorToolbarItem>?",
                    DefaultValue = "null",
                    Description = "Child items shown in the menu when the Type is Dropdown.",
                },
                new()
                {
                    Name = "Text",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "A short text rendered beside the icon: the label of a menu item, or of a toolbar button worth spelling out (Save, Publish). Names the item when it has no Title.",
                },
                new()
                {
                    Name = "AlwaysEnabled",
                    Type = "bool",
                    DefaultValue = "false",
                    Description = "Keeps the item enabled while the editor is read-only, for custom items that only read the content (export, copy, save).",
                },
            ]
        },
        new()
        {
            Id = "class-styles",
            Title = "BitMarkdownEditorClassStyles",
            Description = "Custom CSS classes/styles for different parts of the BitMarkdownEditor.",
            Parameters =
            [
                new()
                {
                    Name = "Root",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the root element of the BitMarkdownEditor.",
                },
                new()
                {
                    Name = "Label",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the label of the BitMarkdownEditor.",
                },
                new()
                {
                    Name = "Toolbar",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the toolbar of the BitMarkdownEditor.",
                },
                new()
                {
                    Name = "ToolbarButton",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the toolbar buttons of the BitMarkdownEditor.",
                },
                new()
                {
                    Name = "TextArea",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the text area of the BitMarkdownEditor.",
                },
                new()
                {
                    Name = "Preview",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the preview pane of the BitMarkdownEditor.",
                },
                new()
                {
                    Name = "ErrorMessage",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the error message (the ErrorMessage parameter) of the BitMarkdownEditor.",
                },
                new()
                {
                    Name = "Description",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the description of the BitMarkdownEditor.",
                },
                new()
                {
                    Name = "StatusBar",
                    Type = "string?",
                    DefaultValue = "null",
                    Description = "Custom CSS classes/styles for the status bar of the BitMarkdownEditor.",
                },
            ]
        },
        new()
        {
            Id = "image-upload-info",
            Title = "BitMarkdownEditorImageUploadInfo",
            Description = "Describes an image pasted into, dropped onto or picked for the editor, passed to the OnImageUpload handler.",
            Parameters =
            [
                new()
                {
                    Name = "FileName",
                    Type = "string",
                    DefaultValue = "",
                    Description = "The original file name (may be a generic name for clipboard images).",
                },
                new()
                {
                    Name = "ContentType",
                    Type = "string",
                    DefaultValue = "",
                    Description = "The MIME type of the image, for example image/png.",
                },
                new()
                {
                    Name = "Data",
                    Type = "byte[]",
                    DefaultValue = "",
                    Description = "The raw image bytes.",
                },
            ]
        },
        new()
        {
            Id = "image-rejection",
            Title = "BitMarkdownEditorImageRejection",
            Description = "Describes an image the editor refused to upload, passed to the OnImageRejected callback so the app can tell the user why nothing was inserted.",
            Parameters =
            [
                new()
                {
                    Name = "FileName",
                    Type = "string",
                    DefaultValue = "",
                    Description = "The original file name (may be a generic name for clipboard images).",
                },
                new()
                {
                    Name = "ContentType",
                    Type = "string",
                    DefaultValue = "",
                    Description = "The MIME type of the image, for example image/png.",
                },
                new()
                {
                    Name = "Size",
                    Type = "long",
                    DefaultValue = "0",
                    Description = "The size of the file in bytes.",
                },
                new()
                {
                    Name = "Reason",
                    Type = "BitMarkdownEditorImageRejectionReason",
                    DefaultValue = "BitMarkdownEditorImageRejectionReason.Type",
                    Description = "Why the file was refused.",
                    LinkType = LinkType.Link,
                    Href = "#image-rejection-reason-enum",
                },
            ]
        },
        new()
        {
            Id = "find-result",
            Title = "BitMarkdownEditorFindResult",
            Description = "The outcome of a find (or find & replace) round trip.",
            Parameters =
            [
                new()
                {
                    Name = "Count",
                    Type = "int",
                    DefaultValue = "0",
                    Description = "How many occurrences of the search term the document contains.",
                },
                new()
                {
                    Name = "Index",
                    Type = "int",
                    DefaultValue = "0",
                    Description = "The 1-based position of the currently selected occurrence, or 0 when none is selected.",
                },
                new()
                {
                    Name = "HasMatches",
                    Type = "bool",
                    DefaultValue = "false",
                    Description = "True when at least one occurrence was found.",
                },
            ]
        },
        new()
        {
            Id = "selection",
            Title = "BitMarkdownEditorSelection",
            Description = "A selection range inside the editor textarea.",
            Parameters =
            [
                new()
                {
                    Name = "Start",
                    Type = "int",
                    DefaultValue = "0",
                    Description = "The selection start (char index).",
                },
                new()
                {
                    Name = "End",
                    Type = "int",
                    DefaultValue = "0",
                    Description = "The selection end (char index).",
                },
                new()
                {
                    Name = "Text",
                    Type = "string",
                    DefaultValue = "",
                    Description = "The selected text, empty when the selection is a caret.",
                },
                new()
                {
                    Name = "IsEmpty",
                    Type = "bool",
                    DefaultValue = "false",
                    Description = "True when nothing is selected and the range is a plain caret position.",
                },
            ]
        },
        new()
        {
            Id = "strings",
            Title = "BitMarkdownEditorStrings",
            Description = "The strings of the editor UI. All strings default to English; override individual properties to localize the editor. The counting strings are format templates so the translation controls the word order.",
            Parameters =
            [
                new()
                {
                    Name = "ToolbarAriaLabel, EditorAriaLabel, PreviewAriaLabel",
                    Type = "string",
                    DefaultValue = "\"Markdown formatting\", \"Markdown editor\", \"Markdown preview\"",
                    Description = "The accessible names of the toolbar, the textarea and the preview pane.",
                },
                new()
                {
                    Name = "ToolbarUndo … ToolbarHelp",
                    Type = "string",
                    DefaultValue = "\"Undo\" … \"Keyboard shortcuts\"",
                    Description = "The tooltip and aria-label of every button of the default toolbar, keyed by the item Name so a custom toolbar reusing those names is localized automatically.",
                },
                new()
                {
                    Name = "WordsFormat, CharsFormat, CharsWithMaxFormat, ReadingTimeFormat, CursorPositionFormat, SelectedFormat",
                    Type = "string",
                    DefaultValue = "\"{0} words\", \"{0} chars\", \"{0} / {1} chars\", \"{0} min read\", \"Ln {0}, Col {1}\", \"{0} selected\"",
                    Description = "The status bar templates. CharsWithMaxFormat replaces CharsFormat while a MaxLength is set, and the last two are the ShowCursorPosition readouts.",
                },
                new()
                {
                    Name = "ModeEdit, ModeSplit, ModePreview, ModeAnnouncementFormat",
                    Type = "string",
                    DefaultValue = "\"Edit\", \"Split\", \"Preview\", \"{0} mode\"",
                    Description = "The mode label of the status bar, and what a screen reader is told once the mode is cycled.",
                },
                new()
                {
                    Name = "FindReplaceTitle, FindPlaceholder, ReplacePlaceholder, ReplaceButton, ReplaceAllButton, ReplaceAllAriaLabel, FindNextAriaLabel, FindPreviousAriaLabel, MatchCaseAriaLabel, MatchesFormat, NoMatchesText",
                    Type = "string",
                    DefaultValue = "\"Find and replace\" …",
                    Description = "The find & replace panel. MatchesFormat is a template of the current match and the total ({0} of {1}), and ReplaceAllAriaLabel is the accessible name of the short \"All\" button.",
                },
                new()
                {
                    Name = "KeyboardShortcutsTitle, CloseAriaLabel, Shortcut*",
                    Type = "string",
                    DefaultValue = "\"Keyboard shortcuts\" …",
                    Description = "The shortcut help dialog: its title, its close button and the label of every listed shortcut.",
                },
                new()
                {
                    Name = "PreviewEmptyText",
                    Type = "string",
                    DefaultValue = "\"Nothing to preview yet.\"",
                    Description = "The text shown in the preview pane while the editor is empty.",
                },
                new()
                {
                    Name = "UploadingText",
                    Type = "string",
                    DefaultValue = "\"uploading\"",
                    Description = "The word shown inside the placeholder that stands in for an image while it uploads.",
                },
            ]
        },
    ];

    private readonly List<ComponentSubEnum> componentSubEnums =
    [
        new()
        {
            Id = "command-enum",
            Name = "BitMarkdownEditorCommand",
            Description = "The set of built-in editing commands the toolbar, the keyboard shortcuts and the Run method can invoke. These are pure text transformations executed in C#.",
            Items =
            [
                new() { Name = "Bold", Value = "0", Description = "Toggles bold formatting on the current selection." },
                new() { Name = "Italic", Value = "1", Description = "Toggles italic formatting on the current selection." },
                new() { Name = "Strikethrough", Value = "2", Description = "Toggles strikethrough formatting on the current selection." },
                new() { Name = "InlineCode", Value = "3", Description = "Toggles inline code formatting on the current selection." },
                new() { Name = "Heading1", Value = "4", Description = "Toggles a level 1 heading on the selected lines." },
                new() { Name = "Heading2", Value = "5", Description = "Toggles a level 2 heading on the selected lines." },
                new() { Name = "Heading3", Value = "6", Description = "Toggles a level 3 heading on the selected lines." },
                new() { Name = "Heading4", Value = "7", Description = "Toggles a level 4 heading on the selected lines." },
                new() { Name = "Heading5", Value = "8", Description = "Toggles a level 5 heading on the selected lines." },
                new() { Name = "Heading6", Value = "9", Description = "Toggles a level 6 heading on the selected lines." },
                new() { Name = "Quote", Value = "10", Description = "Toggles a blockquote on the selected lines." },
                new() { Name = "CodeBlock", Value = "11", Description = "Wraps the current selection in a fenced code block." },
                new() { Name = "Link", Value = "12", Description = "Inserts a link, turns the current selection into a link's label, or uses a selected url as its target." },
                new() { Name = "Image", Value = "13", Description = "Inserts an image, turns the current selection into an image's alt text, or uses a selected url as its source." },
                new() { Name = "UnorderedList", Value = "14", Description = "Toggles an unordered (bullet) list on the selected lines." },
                new() { Name = "OrderedList", Value = "15", Description = "Toggles an ordered (numbered) list on the selected lines." },
                new() { Name = "TaskList", Value = "16", Description = "Toggles a task (checkbox) list on the selected lines." },
                new() { Name = "Table", Value = "17", Description = "Inserts a table template at the caret position." },
                new() { Name = "HorizontalRule", Value = "18", Description = "Inserts a horizontal rule at the caret position." },
                new() { Name = "Indent", Value = "19", Description = "Increases the indentation of the selected lines (Tab), or walks to the next table cell when the caret is inside a table." },
                new() { Name = "Outdent", Value = "20", Description = "Decreases the indentation of the selected lines (Shift+Tab), or walks to the previous table cell when the caret is inside a table." },
                new() { Name = "NewLine", Value = "21", Description = "Smart newline that continues lists and quotes (Enter)." },
                new() { Name = "Superscript", Value = "22", Description = "Toggles superscript (^text^) on the current selection. None of the BitMarkdownPipelines renders that extension, so the built-in preview shows it verbatim." },
                new() { Name = "Subscript", Value = "23", Description = "Toggles subscript (~text~) on the current selection. None of the BitMarkdownPipelines renders that extension, so the built-in preview shows it verbatim." },
                new() { Name = "ClearFormatting", Value = "24", Description = "Removes inline and block markdown formatting (including links) from the selected lines." },
                new() { Name = "MoveLineUp", Value = "25", Description = "Swaps the selected lines with the line above them (Alt+Up)." },
                new() { Name = "MoveLineDown", Value = "26", Description = "Swaps the selected lines with the line below them (Alt+Down)." },
                new() { Name = "DuplicateLine", Value = "27", Description = "Duplicates the selected lines right below themselves (Ctrl+D)." },
                new() { Name = "DeleteLine", Value = "28", Description = "Deletes the selected lines entirely (Ctrl+Shift+D)." },
                new() { Name = "TableInsertRowAbove", Value = "29", Description = "Inserts an empty row above the table row the caret is in (from the header row, the first body row). Does nothing outside a table." },
                new() { Name = "TableInsertRowBelow", Value = "30", Description = "Inserts an empty row below the table row the caret is in. Does nothing outside a table." },
                new() { Name = "TableDeleteRow", Value = "31", Description = "Deletes the table row the caret is in, keeping the header row. Does nothing outside a table." },
                new() { Name = "TableInsertColumnBefore", Value = "32", Description = "Inserts an empty column before the caret's column and moves the caret into its header cell. Does nothing outside a table." },
                new() { Name = "TableInsertColumnAfter", Value = "33", Description = "Inserts an empty column after the caret's column and moves the caret into its header cell. Does nothing outside a table." },
                new() { Name = "TableDeleteColumn", Value = "34", Description = "Deletes the caret's table column, keeping the last remaining one. Does nothing outside a table." },
                new() { Name = "TableAlignLeft", Value = "35", Description = "Left-aligns the caret's table column (:---). Does nothing outside a table." },
                new() { Name = "TableAlignCenter", Value = "36", Description = "Centers the caret's table column (:---:). Does nothing outside a table." },
                new() { Name = "TableAlignRight", Value = "37", Description = "Right-aligns the caret's table column (---:). Does nothing outside a table." },
                new() { Name = "TableNextCell", Value = "38", Description = "Selects the next cell of the caret's table, adding a row past the last one. This is what Indent (Tab) does inside a table. Does nothing outside a table." },
                new() { Name = "TablePreviousCell", Value = "39", Description = "Selects the previous cell of the caret's table. This is what Outdent (Shift+Tab) does inside a table. Does nothing at the first cell or outside a table." },
            ]
        },
        new()
        {
            Id = "emphasis-style-enum",
            Name = "BitMarkdownEditorEmphasisStyle",
            Description = "Which characters the emphasis commands wrap a selection in. Both spellings mean the same thing to a markdown parser, so this is purely a house style.",
            Items =
            [
                new() { Name = "Asterisk", Value = "0", Description = "**bold** and *italic*." },
                new() { Name = "Underscore", Value = "1", Description = "__bold__ and _italic_. A CommonMark parser does not read underscores inside a word as emphasis, so snake_case_name stays intact." },
            ]
        },
        new()
        {
            Id = "bullet-style-enum",
            Name = "BitMarkdownEditorBulletStyle",
            Description = "Which character an unordered (or task) list item starts with. Every one of them is a valid bullet; which to use is a house style.",
            Items =
            [
                new() { Name = "Dash", Value = "0", Description = "- item" },
                new() { Name = "Asterisk", Value = "1", Description = "* item" },
                new() { Name = "Plus", Value = "2", Description = "+ item" },
            ]
        },
        new()
        {
            Id = "editor-mode-enum",
            Name = "BitMarkdownEditorMode",
            Description = "Controls which panes the BitMarkdownEditor displays.",
            Items =
            [
                new() { Name = "Edit", Value = "0", Description = "Only the markdown text area is shown." },
                new() { Name = "Split", Value = "1", Description = "Editor and rendered preview are shown side by side." },
                new() { Name = "Preview", Value = "2", Description = "Only the rendered preview is shown." },
            ]
        },
        new()
        {
            Id = "image-rejection-reason-enum",
            Name = "BitMarkdownEditorImageRejectionReason",
            Description = "Why the editor refused to upload a pasted, dropped or picked image.",
            Items =
            [
                new() { Name = "Type", Value = "0", Description = "The file's type is not one of the accepted image types." },
                new() { Name = "Size", Value = "1", Description = "The file is larger than the allowed maximum size." },
                new() { Name = "Length", Value = "2", Description = "MaxLength leaves no room for the image's markdown, so nothing was inserted." },
            ]
        },
        new()
        {
            Id = "toolbar-item-type-enum",
            Name = "BitMarkdownEditorToolbarItemType",
            Description = "Describes how a BitMarkdownEditorToolbarItem behaves when clicked.",
            Items =
            [
                new() { Name = "Command", Value = "0", Description = "Runs the associated BitMarkdownEditorCommand against the text." },
                new() { Name = "Undo", Value = "1", Description = "Reverts the editor to the previous state in the undo history." },
                new() { Name = "Redo", Value = "2", Description = "Re-applies the most recently undone change." },
                new() { Name = "Separator", Value = "3", Description = "A non-interactive vertical divider in the toolbar." },
                new() { Name = "TogglePreview", Value = "4", Description = "Cycles the editor display mode (edit / split / preview)." },
                new() { Name = "ToggleFullScreen", Value = "5", Description = "Toggles the full-screen mode of the editor." },
                new() { Name = "Help", Value = "6", Description = "Toggles the keyboard-shortcut help panel." },
                new() { Name = "Find", Value = "7", Description = "Toggles the find & replace panel." },
                new() { Name = "Custom", Value = "8", Description = "Invokes a user-supplied callback." },
                new() { Name = "Dropdown", Value = "9", Description = "A button that reveals a menu of child items (e.g. a heading picker)." },
                new() { Name = "ImageUpload", Value = "10", Description = "Opens the file picker and uploads the chosen images through OnImageUpload. Only rendered while OnImageUpload is set." },
            ]
        },
    ];



    private string? introValue =
@"# BitMarkdownEditor in action

A **native** Blazor markdown editor with:

- [x] Data-driven toolbar
- [x] Keyboard shortcuts (Ctrl+B, Ctrl+I, Ctrl+K, ...)
- [x] Smart list continuation & Tab indentation
- [x] Undo/Redo history (Ctrl+Z / Ctrl+Y)
- [x] Find & replace (Ctrl+F)
- [x] Live *GitHub flavored* preview via `BitMarkdownViewer`

| Mode | Description |
| ---- | ----------- |
| Edit | Only the text area |
| Split | Side-by-side |
| Preview | Only the preview |

Start typing here...";

    private string? bindingValue = "# Two-way binding";

    private string? onChangeValue;

    private BitMarkdownEditorMode mode = BitMarkdownEditorMode.Split;
    private string modeDefaultValue =
@"# Mode
Switch between **Edit**, **Split** and **Preview** using the choice group above,
the eye button of the toolbar, the F9 key, or the `@bind-Mode` parameter.";

    private string? customToolbarValue = "The toolbar of this editor only offers **basic** formatting, a custom *clear* button and a *Save* button bound to Ctrl+S.";
    private IReadOnlyList<BitMarkdownEditorToolbarItem> customToolbar = [];
    private string? toolbarStatus;

    private BitMarkdownEditor commandsRef = default!;
    private string? getValueResult;

    private string previewDefaultValue =
@"GitHub flavored extras like ~~strikethrough~~, https://bitplatform.dev autolinks,

- [ ] task
- [x] lists

| and | tables |
| --- | ------ |
| are | here   |";

    private bool fullScreen;

    private string markdownStyleDefaultValue =
@"Select some text and hit Ctrl+B or Ctrl+I, or use the list buttons.";

    private string readOnlyDefaultValue =
@"# Read-only
The content of this editor **cannot** be edited, but can still be *selected* and the preview stays live.";

    private BitMarkdownEditor findRef = default!;
    private string? findText = "markdown";
    private string? replaceText = "Markdown";
    private string? findStatus;
    private string findDefaultValue =
@"# Find and replace

The markdown editor finds every markdown word in this markdown document.
Press Ctrl+F to open the built-in panel, or use the buttons above.";

    private string? imageStatus;

    private string imageDefaultValue =
@"# Image upload
Paste an image, drop one anywhere on this editor, or pick one with the upload button of the toolbar.";

    private string? draftStatus;
    private BitMarkdownEditor autoSaveRef = default!;

    private string statusDefaultValue =
@"The status bar counts words and characters 👋 and estimates the reading time.";

    private string localizationDefaultValue =
@"# Un éditeur **localisé**

Chaque libellé de l'éditeur vient du paramètre `Strings` :
survolez la barre d'outils, ouvrez la recherche ou lisez la barre d'état.";

    private BitMarkdownEditorStrings frenchStrings = new()
    {
        ToolbarAriaLabel = "Mise en forme Markdown",
        EditorAriaLabel = "Éditeur Markdown",
        PreviewAriaLabel = "Aperçu Markdown",
        ToolbarBold = "Gras",
        ToolbarItalic = "Italique",
        ToolbarHeading = "Titre",
        ToolbarQuote = "Citation",
        ToolbarLink = "Lien",
        ToolbarImage = "Image",
        ToolbarTable = "Tableau",
        ToolbarFind = "Rechercher et remplacer",
        ToolbarTogglePreview = "Changer de mode",
        ToolbarHelp = "Raccourcis clavier",
        WordsFormat = "{0} mots",
        CharsFormat = "{0} caractères",
        ReadingTimeFormat = "{0} min de lecture",
        ModeEdit = "Édition",
        ModeSplit = "Partagé",
        ModePreview = "Aperçu",
        ModeAnnouncementFormat = "Mode {0}",
        FindPlaceholder = "Rechercher",
        ReplacePlaceholder = "Remplacer par",
        ReplaceButton = "Remplacer",
        ReplaceAllButton = "Tout",
        MatchesFormat = "{0} sur {1}",
        NoMatchesText = "Aucun résultat",
        UploadingText = "envoi",
        KeyboardShortcutsTitle = "Raccourcis clavier",
        PreviewEmptyText = "Rien à prévisualiser pour l'instant.",
    };

    private string? focusStatus;
    private string? submittedStatus;
    private readonly ReleaseNotesModel formModel = new();
    private EditContext formEditContext = default!;

    private string? commentMarkdown = "Buy **now**!";
    private string? commentError;
    // Stands in for a server round trip that refuses the content.
    private void SaveComment() => commentError = "The server refused the comment: it reads like spam.";

    public class ReleaseNotesModel
    {
        [Required(ErrorMessage = "Release notes are required.")]
        [MinLength(20, ErrorMessage = "Write at least 20 characters.")]
        public string? ReleaseNotes { get; set; }
    }

    private readonly BitMarkdownEditorParams[] markdownEditorParams =
    [
        new()
        {
            Height = "8rem",
            Resizable = true,
            ShowReadingTime = true,
            Placeholder = "Defaults come from BitParams...",
        }
    ];

    private string accessibilityDefaultValue =
@"# Keyboard tour

- Tab indents this item, Shift+Tab outdents it
- Escape, then Tab, moves the focus out

| Tab | walks |
| --- | ----- |
| the | cells |

F9 cycles the panes, F11 goes full-screen and Ctrl+/ lists every shortcut.";

    private const string cssVariablesStyle = "--bit-MarkdownEditor-border-radius:1rem;" +
                                             "--bit-MarkdownEditor-border-color:var(--bit-clr-pri);" +
                                             "--bit-MarkdownEditor-toolbar-background:color-mix(in srgb, var(--bit-clr-pri) 12%, transparent);" +
                                             "--bit-MarkdownEditor-statusbar-background:color-mix(in srgb, var(--bit-clr-pri) 12%, transparent);" +
                                             "--bit-MarkdownEditor-button-radius:999px;" +
                                             "--bit-MarkdownEditor-button-active-background:var(--bit-clr-sec);" +
                                             "--bit-MarkdownEditor-preview-background:var(--bit-clr-bg-sec);" +
                                             "--bit-MarkdownEditor-font-family:Georgia,serif;" +
                                             "--bit-MarkdownEditor-font-size:1rem;" +
                                             "--bit-MarkdownEditor-pane-min-width:0";

    private string cssVariablesDefaultValue =
@"# Restyled with **CSS variables**

Rounded corners, a tinted toolbar, pill buttons, a serif writing font,
and split panes that never stack (`--bit-MarkdownEditor-pane-min-width:0`).";

    private BitMarkdownEditor tableRef = default!;
    private string tableDefaultValue =
@"| Package | Downloads | Notes |
| ------- | --------- | ----- |
| Core    | 1.2M      | ships the components |
| Extras  | 480K      | ships this editor |";

    private string rtlDefaultValue =
@"# ویرایشگر مارک‌داون
این یک متن **راست به چپ** برای نمایش قابلیت RTL است.

This English sentence reads left to right.

- پشتیبانی کامل از لیست‌ها
- میانبرهای صفحه‌کلید";

    protected override void OnInitialized()
    {
        formEditContext = new(formModel);

        customToolbar =
        [
            new() { Name = "bold", Title = "Bold", Command = BitMarkdownEditorCommand.Bold, Icon = BitMarkdownEditorToolbar.Icons.Bold, Shortcut = "Ctrl+B" },
            new() { Name = "italic", Title = "Italic", Command = BitMarkdownEditorCommand.Italic, Icon = BitMarkdownEditorToolbar.Icons.Italic, Shortcut = "Ctrl+I" },
            new()
            {
                Name = "heading",
                Title = "Heading",
                Icon = BitMarkdownEditorToolbar.Icons.Heading,
                Type = BitMarkdownEditorToolbarItemType.Dropdown,
                Children =
                [
                    new() { Name = "h1", Title = "Heading 1", Text = "Heading 1", Command = BitMarkdownEditorCommand.Heading1, Icon = BitMarkdownEditorToolbar.Icons.H1 },
                    new() { Name = "h2", Title = "Heading 2", Text = "Heading 2", Command = BitMarkdownEditorCommand.Heading2, Icon = BitMarkdownEditorToolbar.Icons.H2 },
                    new() { Name = "h3", Title = "Heading 3", Text = "Heading 3", Command = BitMarkdownEditorCommand.Heading3, Icon = BitMarkdownEditorToolbar.Icons.H3 },
                ]
            },
            BitMarkdownEditorToolbarItem.Separator,
            new() { Name = "link", Title = "Link", Command = BitMarkdownEditorCommand.Link, Icon = BitMarkdownEditorToolbar.Icons.Link, Shortcut = "Ctrl+K" },
            new() { Name = "image", Title = "Image", Command = BitMarkdownEditorCommand.Image, Icon = BitMarkdownEditorToolbar.Icons.Image },
            BitMarkdownEditorToolbarItem.Separator,
            new()
            {
                Name = "clear",
                Title = "Clear content",
                IconName = BitIconName.Delete,
                Type = BitMarkdownEditorToolbarItemType.Custom,
                OnClick = _ =>
                {
                    customToolbarValue = string.Empty;
                    return Task.CompletedTask;
                }
            },
            new()
            {
                Name = "save",
                Text = "Save",
                IconName = BitIconName.Save,
                Shortcut = "Ctrl+S",
                Type = BitMarkdownEditorToolbarItemType.Custom,
                OnClick = _ =>
                {
                    toolbarStatus = $"Saved {customToolbarValue?.Length ?? 0} characters at {DateTime.Now:T}.";
                    return Task.CompletedTask;
                }
            },
        ];
    }

    private async Task RunCommand(BitMarkdownEditorCommand command)
    {
        await commandsRef.Run(command);
    }

    private async Task InsertSignature()
    {
        await commandsRef.Insert("\n\n---\n_Written with **BitMarkdownEditor**._\n");
    }

    private async Task Undo()
    {
        await commandsRef.Undo();
    }

    private async Task Redo()
    {
        await commandsRef.Redo();
    }

    private async Task GetValue()
    {
        getValueResult = await commandsRef.GetValue();
    }

    private async Task ShowSelection()
    {
        var selection = await commandsRef.GetSelection();
        getValueResult = $"[{selection.Start}..{selection.End}] {selection.Text}";
    }

    private async Task SelectFirstLine()
    {
        var value = await commandsRef.GetValue();
        var end = value.IndexOf('\n');
        await commandsRef.SetSelection(0, end < 0 ? value.Length : end);
    }

    private async Task FindNext()
    {
        var result = await findRef.FindNext(findText ?? string.Empty);
        findStatus = result.HasMatches ? $"{result.Index} of {result.Count}" : "No results";
    }

    private async Task FindPrevious()
    {
        var result = await findRef.FindPrevious(findText ?? string.Empty);
        findStatus = result.HasMatches ? $"{result.Index} of {result.Count}" : "No results";
    }

    private async Task ReplaceAll()
    {
        var count = await findRef.Replace(findText ?? string.Empty, replaceText ?? string.Empty);
        findStatus = $"{count} replaced";
    }

    private async Task<string?> UploadImage(BitMarkdownEditorImageUploadInfo info)
    {
        // A real handler would post the bytes to a storage service and return the url.
        await Task.Delay(500);
        return $"data:{info.ContentType};base64,{Convert.ToBase64String(info.Data)}";
    }

    private void ImageRejected(BitMarkdownEditorImageRejection rejection)
    {
        imageStatus = rejection.Reason switch
        {
            BitMarkdownEditorImageRejectionReason.Size => $"{rejection.FileName} is too large ({rejection.Size} bytes).",
            BitMarkdownEditorImageRejectionReason.Length => $"{rejection.FileName} does not fit in the remaining characters.",
            _ => $"{rejection.FileName} is not an accepted image type ({rejection.ContentType})."
        };
    }

    private void DraftRestored(string? value)
    {
        draftStatus = $"{value?.Length ?? 0} characters restored from the last session.";
    }

    private void EditorFocused() => focusStatus = "The editor has the keyboard focus.";

    private void EditorBlurred() => focusStatus = "The editor lost the keyboard focus.";

    private async Task SubmitFromEditor(string? value)
    {
        formModel.ReleaseNotes = value;

        if (await formEditContext.ValidateAsync()) HandleValidSubmit();
    }

    private void HandleValidSubmit() => submittedStatus = $"Published {formModel.ReleaseNotes?.Length ?? 0} characters.";

    private async Task RunTableCommand(BitMarkdownEditorCommand command)
    {
        await tableRef.Run(command);
    }

    private async Task ClearDraft()
    {
        await autoSaveRef.ClearDraft();
        draftStatus = "Draft cleared.";
    }
}
