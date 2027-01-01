namespace Bit.BlazorUI.Demo.Client.Core.Pages.Components.Extras.DiffViewer;

public partial class BitDiffViewerDemo
{
    private readonly List<ComponentParameter> componentParameters =
    [
        new()
        {
            Name = "Actions",
            Type = "BitDiffActions",
            DefaultValue = "BitDiffActions.None",
            Description = "What the user can do with each change, from the buttons on its first row: revert it (the modified text takes the original's lines back) and take it (the original text takes the modified's lines). The new text goes out through ModifiedChanged or OriginalChanged, and the texts are compared again. A button is shown for a side the app binds (@bind-Modified for Revert, @bind-Original for Take), or leaves unset; a side handed one way stays as it is given. Disabled, the buttons are drawn disabled.",
            LinkType = LinkType.Link,
            Href = "#diff-actions-enum",
        },
        new()
        {
            Name = "Classes",
            Type = "BitDiffViewerClassStyles?",
            DefaultValue = "null",
            Description = "Custom CSS classes for different parts of the diff viewer.",
            LinkType = LinkType.Link,
            Href = "#class-styles",
        },
        new()
        {
            Name = "CollapseUnchanged",
            Type = "bool",
            DefaultValue = "false",
            Description = "Folds the runs of unchanged lines away: a run is cut to the ContextLines next to the changes around it, and one row stands for the rest (\"42 unchanged lines\"), which shows them again on a click or Enter - all of them, or 20 more at a time down from the lines above it or up from the lines below it.",
        },
        new()
        {
            Name = "ContextLines",
            Type = "int",
            DefaultValue = "3",
            Description = "How many unchanged lines stay in view next to each change while CollapseUnchanged folds the rest.",
        },
        new()
        {
            Name = "EmptyTemplate",
            Type = "RenderFragment?",
            DefaultValue = "null",
            Description = "What the viewer shows in place of the lines when both texts are empty, in place of EmptyText.",
        },
        new()
        {
            Name = "EmptyText",
            Type = "string?",
            DefaultValue = "null",
            Description = "What the viewer says in place of the lines when both texts are empty. Unset, the NoItemsFound of BitStrings.Current.",
        },
        new()
        {
            Name = "IgnoreCase",
            Type = "bool",
            DefaultValue = "false",
            Description = "Compares the texts with the case of their letters ignored: lines that differ only in it are unchanged.",
        },
        new()
        {
            Name = "Language",
            Type = "string?",
            DefaultValue = "null",
            Description = "The language of the texts, which both sides are highlighted in: the names and aliases of BitCodeBlock and BitCodeEditor (csharp, js, ts, json, html, xml, razor, css, scss, sql, bash, powershell, python, go, rust, java, kotlin, yaml, toml, ini, diff). Unset or unknown, the texts are drawn plain.",
        },
        new()
        {
            Name = "LineHeight",
            Type = "float",
            DefaultValue = "20",
            Description = "The height of a line, in pixels: every row of the viewer is this high, which is what lets the list draw only the rows in view of a long comparison.",
        },
        new()
        {
            Name = "LineNumbers",
            Type = "bool",
            DefaultValue = "true",
            Description = "Shows the line numbers of the texts beside their lines.",
        },
        new()
        {
            Name = "MaxCost",
            Type = "long",
            DefaultValue = "BitDiffOptions.DefaultMaxCost (4,000,000)",
            Description = "How much work the comparison of the lines may do before it settles for a simpler answer (the MaxCost of BitDiffOptions): two long texts with little in common cost the most, and past the limit the rest of them is shown as one changed block, with a notice saying so. Zero or less sets no limit. The default is sized for a WebAssembly client; a viewer on a server compares long texts away from the render, and can afford more.",
        },
        new()
        {
            Name = "MaxHighlightLength",
            Type = "int",
            DefaultValue = "2000000",
            Description = "The longest text, in characters, that is highlighted: a longer side is drawn as plain text, which keeps a very large comparison quick to draw. Zero or less highlights a text of any length.",
        },
        new()
        {
            Name = "Modified",
            Type = "string?",
            DefaultValue = "null",
            Description = "The modified text: what the original became. Bind it (@bind-Modified) for the Revert of Actions, which changes it.",
        },
        new()
        {
            Name = "ModifiedChanged",
            Type = "EventCallback<string?>",
            DefaultValue = "",
            Description = "The callback raised with the new modified text after a change was reverted.",
        },
        new()
        {
            Name = "ModifiedTitle",
            Type = "string?",
            DefaultValue = "null",
            Description = "The title of the modified text - a file name, a version - shown above its side, which also names it to a screen reader.",
        },
        new()
        {
            Name = "NoChangesText",
            Type = "string?",
            DefaultValue = "null",
            Description = "What the viewer says above the lines when the two texts are the same under the options. Unset, the NoChanges of the Strings (\"No changes\").",
        },
        new()
        {
            Name = "OnChangesComputed",
            Type = "EventCallback<BitDiffResult>",
            DefaultValue = "",
            Description = "The callback raised after the viewer has drawn a new comparison - its texts or its options changed - with the comparison: its changes and the counts of the added and removed lines. On WebAssembly, the lines of long texts past the first ones may still get their colors after it.",
            LinkType = LinkType.Link,
            Href = "#diff-result",
        },
        new()
        {
            Name = "Original",
            Type = "string?",
            DefaultValue = "null",
            Description = "The original text: what the modified one is compared with. Bind it (@bind-Original) for the Take of Actions, which changes it.",
        },
        new()
        {
            Name = "OriginalChanged",
            Type = "EventCallback<string?>",
            DefaultValue = "",
            Description = "The callback raised with the new original text after a change was taken into it.",
        },
        new()
        {
            Name = "OriginalTitle",
            Type = "string?",
            DefaultValue = "null",
            Description = "The title of the original text - a file name, a version - shown above its side, which also names it to a screen reader.",
        },
        new()
        {
            Name = "ShowSummary",
            Type = "bool",
            DefaultValue = "true",
            Description = "Shows the summary above the lines: how many changes there are and how many lines were added and removed, and the buttons that go to the previous and the next change (as Shift+F7 and F7 do).",
        },
        new()
        {
            Name = "Strings",
            Type = "BitDiffViewerStrings?",
            DefaultValue = "null",
            Description = "The words of the viewer, to translate or reword them. Without it, the English ones.",
            LinkType = LinkType.Link,
            Href = "#strings",
        },
        new()
        {
            Name = "Styles",
            Type = "BitDiffViewerClassStyles?",
            DefaultValue = "null",
            Description = "Custom CSS styles for different parts of the diff viewer.",
            LinkType = LinkType.Link,
            Href = "#class-styles",
        },
        new()
        {
            Name = "View",
            Type = "BitDiffView",
            DefaultValue = "BitDiffView.SideBySide",
            Description = "How the two texts are laid out: side by side, or inline in one column.",
            LinkType = LinkType.Link,
            Href = "#diff-view-enum",
        },
        new()
        {
            Name = "Whitespace",
            Type = "BitDiffWhitespace",
            DefaultValue = "BitDiffWhitespace.Compare",
            Description = "How the white space of the lines is compared: all of it, or with the trailing white space, the changes in its amount, or all of it ignored, as git's --ignore-space-at-eol, -b and -w do. The text shown is never changed.",
            LinkType = LinkType.Link,
            Href = "#diff-whitespace-enum",
        },
        new()
        {
            Name = "WordWrap",
            Type = "bool",
            DefaultValue = "false",
            Description = "Wraps the long lines at the edge of their side rather than scrolling the side sideways: a row is then as high as the longer of its two lines, and the list measures its rows as they are drawn.",
        },
    ];

    private readonly List<ComponentParameter> componentPublicMembers =
    [
        new()
        {
            Name = "GetChangeText",
            Type = "Func<int, bool, string?>",
            DefaultValue = "",
            Description = "GetChangeText(int change, bool original = false) - the text of a change's lines on one side, the original's or the modified's, with the line breaks between them as they are written and none after the last; empty for a side the change has no lines of, and null when there is no such change.",
        },
        new()
        {
            Name = "GoToNextChangeAsync",
            Type = "Func<Task>",
            DefaultValue = "",
            Description = "Goes to the next change after the row the user is on (the first one when there is none yet, and from the last on to the first): scrolls it into view, makes its first row the grid's current one and announces it to screen readers, as F7 does. The focus stays where it is.",
        },
        new()
        {
            Name = "GoToPreviousChangeAsync",
            Type = "Func<Task>",
            DefaultValue = "",
            Description = "Goes to the previous change before the row the user is on (the last one when there is none yet, and from the first back to the last), as Shift+F7 does. The focus stays where it is.",
        },
        new()
        {
            Name = "RevertChangeAsync",
            Type = "Func<int, Task<bool>>",
            DefaultValue = "",
            Description = "RevertChangeAsync(int change) - reverts a change as its Revert button does, whatever Actions allows: the modified text takes the original's lines back and goes out through ModifiedChanged. Returns whether the text changed: not for an index with no change, nor for a Modified handed one way.",
        },
        new()
        {
            Name = "TakeChangeAsync",
            Type = "Func<int, Task<bool>>",
            DefaultValue = "",
            Description = "TakeChangeAsync(int change) - takes a change as its Take button does, whatever Actions allows: the original text takes the modified's lines and goes out through OriginalChanged. Returns whether the text changed: not for an index with no change, nor for an Original handed one way.",
        },
    ];

    private readonly List<ComponentSubClass> componentSubClasses =
    [
        new()
        {
            Id = "diff-result",
            Title = "BitDiffResult",
            Description = "A comparison of two texts, as BitDiff.Compare makes it: the lines of each, the changes in order, and the counts of the added and removed lines.",
            Parameters =
            [
                new() { Name = "AddedLines", Type = "int", DefaultValue = "", Description = "How many lines of the modified text are not in the original." },
                new() { Name = "Approximate", Type = "bool", DefaultValue = "", Description = "Whether the cost cap stopped the search: the changes are still correct, but not the fewest (the viewer says so above the lines)." },
                new() { Name = "Changes", Type = "IReadOnlyList<BitDiffChange>", DefaultValue = "", Description = "The changes, in the order of the lines.", LinkType = LinkType.Link, Href = "#diff-change" },
                new() { Name = "Identical", Type = "bool", DefaultValue = "", Description = "Whether the texts are the same under the options." },
                new() { Name = "ModifiedEndsWithNewline", Type = "bool", DefaultValue = "", Description = "Whether the modified text ends with a line break." },
                new() { Name = "ModifiedLines", Type = "IReadOnlyList<string>", DefaultValue = "", Description = "The lines of the modified text, without their line breaks." },
                new() { Name = "OriginalEndsWithNewline", Type = "bool", DefaultValue = "", Description = "Whether the original text ends with a line break." },
                new() { Name = "OriginalLines", Type = "IReadOnlyList<string>", DefaultValue = "", Description = "The lines of the original text, without their line breaks." },
                new() { Name = "RemovedLines", Type = "int", DefaultValue = "", Description = "How many lines of the original text are not in the modified." },
                new() { Name = "ToUnifiedDiff", Type = "string", DefaultValue = "", Description = "ToUnifiedDiff(contextLines = 3, originalName = \"original\", modifiedName = \"modified\") - writes the changes as git diff prints them." },
            ]
        },
        new()
        {
            Id = "diff-change",
            Title = "BitDiffChange",
            Description = "A run of changed lines: where it is in each text, and the changed words of its lines.",
            Parameters =
            [
                new() { Name = "Kind", Type = "BitDiffChangeKind", DefaultValue = "", Description = "Added (no line of the original), Removed (no line of the modified) or Modified (lines of both)." },
                new() { Name = "OriginalStart", Type = "int", DefaultValue = "", Description = "The index of the change's first line in the original (from 0)." },
                new() { Name = "OriginalCount", Type = "int", DefaultValue = "", Description = "How many lines of the original the change has." },
                new() { Name = "OriginalWordRanges", Type = "IReadOnlyList<BitDiffRange>", DefaultValue = "", Description = "The changed words of the change's original lines: each a line (from 0), a start and a length." },
                new() { Name = "ModifiedStart", Type = "int", DefaultValue = "", Description = "The index of the change's first line in the modified (from 0)." },
                new() { Name = "ModifiedCount", Type = "int", DefaultValue = "", Description = "How many lines of the modified the change has." },
                new() { Name = "ModifiedWordRanges", Type = "IReadOnlyList<BitDiffRange>", DefaultValue = "", Description = "The changed words of the change's modified lines." },
            ]
        },
        new()
        {
            Id = "strings",
            Title = "BitDiffViewerStrings",
            Description = "The words of the viewer, each defaulting to the English text.",
            Parameters =
            [
                new() { Name = "Added", Type = "string", DefaultValue = "\"added\"", Description = "What screen readers hear before a line the modified text added." },
                new() { Name = "Approximate", Type = "string", DefaultValue = "\"Showing a simplified comparison: the texts differ too much to compare them line by line in full.\"", Description = "What the viewer says above the lines when the texts differ too much to be compared in full within the MaxCost of the viewer, and part of them is shown as one changed block." },
                new() { Name = "ChangeAnnouncement", Type = "string", DefaultValue = "\"Change {0} of {1}: {2}.\"", Description = "What a move to a change announces, with its number ({0}), the number of the changes ({1}) and its lines ({2})." },
                new() { Name = "ChangeCount", Type = "string", DefaultValue = "\"{0} changes\"", Description = "How many changes the summary above the lines counts ({0}), when there is more than one." },
                new() { Name = "ChangeReverted", Type = "string", DefaultValue = "\"Change {0} reverted.\"", Description = "What a reverted change announces, with its number ({0})." },
                new() { Name = "ChangeTaken", Type = "string", DefaultValue = "\"Change {0} taken into the original.\"", Description = "What a change taken into the original announces, with its number ({0})." },
                new() { Name = "Comparing", Type = "string", DefaultValue = "\"Comparing...\"", Description = "What the viewer says above the lines while it compares long texts away from the render, before it draws them." },
                new() { Name = "Comparison", Type = "string", DefaultValue = "\"Comparison of {0} and {1}\"", Description = "The name of the comparison for screen readers, with the names of the original ({0}) and the modified ({1}) text, when the viewer has no AriaLabel of its own." },
                new() { Name = "ExpandDown", Type = "string", DefaultValue = "\"Show {0} more lines down\"", Description = "The name of the button of a fold that shows the next lines down from the lines above it ({0} of them)." },
                new() { Name = "ExpandUp", Type = "string", DefaultValue = "\"Show {0} more lines up\"", Description = "The name of the button of a fold that shows the next lines up from the lines below it ({0} of them)." },
                new() { Name = "KeysHint", Type = "string", DefaultValue = "\"F7 and Shift+F7 go to the next and the previous change.\"", Description = "What the grid tells a screen reader of the keys that move between the changes." },
                new() { Name = "LineAdded", Type = "string", DefaultValue = "\"line {0} added\"", Description = "What a move to a change says of the change's added line, with its number in the modified text ({0})." },
                new() { Name = "LineCounts", Type = "string", DefaultValue = "\"{0} added, {1} removed\"", Description = "What screen readers hear of the counts of the summary: the lines the modified text added ({0}) and removed ({1})." },
                new() { Name = "LineRemoved", Type = "string", DefaultValue = "\"line {0} removed\"", Description = "What a move to a change says of the change's removed line, with its number in the original text ({0})." },
                new() { Name = "LinesAdded", Type = "string", DefaultValue = "\"lines {0} to {1} added\"", Description = "What a move to a change says of the change's added lines, with the numbers of the first ({0}) and the last ({1}) in the modified text." },
                new() { Name = "LinesRemoved", Type = "string", DefaultValue = "\"lines {0} to {1} removed\"", Description = "What a move to a change says of the change's removed lines, with the numbers of the first ({0}) and the last ({1}) in the original text." },
                new() { Name = "Modified", Type = "string", DefaultValue = "\"modified\"", Description = "What the modified text is called where it has no ModifiedTitle." },
                new() { Name = "NextChange", Type = "string", DefaultValue = "\"Next change\"", Description = "The name of the button that goes to the next change." },
                new() { Name = "NoChanges", Type = "string", DefaultValue = "\"No changes\"", Description = "What the viewer says when the two texts are the same, unless NoChangesText says otherwise." },
                new() { Name = "NoNewline", Type = "string", DefaultValue = "\"No newline at end of file\"", Description = "What follows the last line of a text that has no line break at its end, where that line changed." },
                new() { Name = "OneChange", Type = "string", DefaultValue = "\"1 change\"", Description = "How many changes the summary above the lines counts, when there is one." },
                new() { Name = "Original", Type = "string", DefaultValue = "\"original\"", Description = "What the original text is called where it has no OriginalTitle." },
                new() { Name = "PreviousChange", Type = "string", DefaultValue = "\"Previous change\"", Description = "The name of the button that goes to the previous change." },
                new() { Name = "Removed", Type = "string", DefaultValue = "\"removed\"", Description = "What screen readers hear before a line the modified text removed." },
                new() { Name = "Revert", Type = "string", DefaultValue = "\"Revert\"", Description = "The word drawn on the button that reverts a change." },
                new() { Name = "RevertChange", Type = "string", DefaultValue = "\"Revert change {0}\"", Description = "The name of the button that reverts a change, with its number ({0}); it starts with the word drawn on the button." },
                new() { Name = "ScrollLinesSideways", Type = "string", DefaultValue = "\"Scroll the lines sideways\"", Description = "The name of the scroll bar that scrolls the lines sideways when they are inline, in one column." },
                new() { Name = "ScrollSideways", Type = "string", DefaultValue = "\"Scroll {0} sideways\"", Description = "The name of the scroll bar under a side, with the name of that side's text ({0}), when they are side by side." },
                new() { Name = "ShowUnchangedLines", Type = "string", DefaultValue = "\"Show the {0} unchanged lines\"", Description = "The name of a fold, which shows all the unchanged lines it hides ({0} of them)." },
                new() { Name = "Take", Type = "string", DefaultValue = "\"Take\"", Description = "The word drawn on the button that takes a change into the original." },
                new() { Name = "TakeChange", Type = "string", DefaultValue = "\"Take change {0} into the original\"", Description = "The name of the button that takes a change into the original, with its number ({0}); it starts with the word drawn on the button." },
                new() { Name = "Unchanged", Type = "string", DefaultValue = "\"unchanged\"", Description = "What screen readers hear before a line both texts have." },
                new() { Name = "UnchangedLines", Type = "string", DefaultValue = "\"{0} unchanged lines\"", Description = "What a fold says of the unchanged lines it hides ({0} of them)." },
                new() { Name = "UnchangedLinesShown", Type = "string", DefaultValue = "\"{0} unchanged lines shown.\"", Description = "What a fold that was opened announces, with the number of the lines it showed ({0})." },
                new() { Name = "WrappedToFirst", Type = "string", DefaultValue = "\"Back at the first change.\"", Description = "What a move from the last change on to the first one adds to its announcement." },
                new() { Name = "WrappedToLast", Type = "string", DefaultValue = "\"Back at the last change.\"", Description = "What a move from the first change back to the last one adds to its announcement." },
            ]
        },
        new()
        {
            Id = "class-styles",
            Title = "BitDiffViewerClassStyles",
            Parameters =
            [
                new() { Name = "Root", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the root element of the BitDiffViewer." },
                new() { Name = "Summary", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the summary above the lines of the BitDiffViewer: the counts of the changes and of the added and removed lines, and the buttons that go to the previous and the next change." },
                new() { Name = "Header", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the bar of the titles above the lines of the BitDiffViewer." },
                new() { Name = "OriginalTitle", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the title of the original text of the BitDiffViewer." },
                new() { Name = "ModifiedTitle", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the title of the modified text of the BitDiffViewer." },
                new() { Name = "NoChanges", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for what the BitDiffViewer says above the lines when the two texts are the same." },
                new() { Name = "Notice", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the notices the BitDiffViewer shows above the lines: that it is comparing long texts, and that the comparison it shows is a simplified one." },
                new() { Name = "Empty", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for what the BitDiffViewer shows in place of the lines when both texts are empty." },
                new() { Name = "List", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the list of the lines of the BitDiffViewer, which scrolls up and down." },
                new() { Name = "Row", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for every row of the BitDiffViewer: a line of each side, or of one." },
                new() { Name = "LineNumber", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for every cell of the line numbers (and the + and - markers) of the BitDiffViewer." },
                new() { Name = "Text", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for every cell of the text of a line of the BitDiffViewer." },
                new() { Name = "Action", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for every button of a change of the BitDiffViewer (Revert and Take, as its Actions allow)." },
                new() { Name = "Fold", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for every fold of the BitDiffViewer: the row standing for the unchanged lines it hides, with the buttons that show them again." },
                new() { Name = "ScrollBar", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for each side's scroll bar under the lines of the BitDiffViewer, which scrolls that side's text sideways (by the arrow keys too, while it is focused)." },
            ]
        },
    ];

    private readonly List<ComponentSubEnum> componentSubEnums =
    [
        new()
        {
            Id = "diff-actions-enum",
            Name = "BitDiffActions",
            Description = "What a BitDiffViewer lets the user do with each change, from the buttons on its first row. A [Flags] enum.",
            Items =
            [
                new() { Name = "None", Value = "0", Description = "No buttons: the viewer only shows the changes (the default)." },
                new() { Name = "Revert", Value = "1", Description = "A button that reverts the change: the modified text takes the original's lines back, through ModifiedChanged." },
                new() { Name = "Take", Value = "2", Description = "A button that takes the change: the original text takes the modified's lines, through OriginalChanged." },
                new() { Name = "All", Value = "3", Description = "Both buttons." },
            ]
        },
        new()
        {
            Id = "diff-view-enum",
            Name = "BitDiffView",
            Description = "How a BitDiffViewer lays out the two texts it compares.",
            Items =
            [
                new() { Name = "SideBySide", Value = "0", Description = "The original on the start side and the modified on the end side, a line of one opposite its line of the other, with an empty filler opposite a line the other side does not have, so the unchanged lines stay level." },
                new() { Name = "Inline", Value = "1", Description = "One column: the removed lines of a change above its added ones, with the line numbers of both texts beside them." },
            ]
        },
        new()
        {
            Id = "diff-whitespace-enum",
            Name = "BitDiffWhitespace",
            Description = "How the white space of the lines is compared.",
            Items =
            [
                new() { Name = "Compare", Value = "0", Description = "All of it counts, and so does a missing line break at the end of a text, as in git." },
                new() { Name = "IgnoreTrailing", Value = "1", Description = "The white space at the end of a line is ignored (git's --ignore-space-at-eol)." },
                new() { Name = "IgnoreChanges", Value = "2", Description = "Any run of white space equals any other, and the trailing white space is ignored (git's -b)." },
                new() { Name = "IgnoreAll", Value = "3", Description = "All white space is ignored (git's -w)." },
            ]
        },
    ];

    private readonly List<ComponentCssVariable> componentCssVariables =
    [
        new() { Name = "--bit-DiffViewer-background", DefaultValue = "--bit-clr-bg-pri", Description = "Background of the viewer." },
        new() { Name = "--bit-DiffViewer-color", DefaultValue = "--bit-clr-fg-pri", Description = "Text color of the lines." },
        new() { Name = "--bit-DiffViewer-border-color", DefaultValue = "--bit-clr-brd-sec", Description = "Border of the viewer and under its header." },
        new() { Name = "--bit-DiffViewer-radius", DefaultValue = "--bit-shp-radius-surface", Description = "Corner radius of the viewer." },
        new() { Name = "--bit-DiffViewer-max-height", DefaultValue = "30rem", Description = "Height past which the lines scroll." },
        new() { Name = "--bit-DiffViewer-font-family", DefaultValue = "--bit-tg-font-family-mono", Description = "Font of the lines and their numbers." },
        new() { Name = "--bit-DiffViewer-font-size", DefaultValue = "--bit-tg-fs-sm", Description = "Text size of the lines and their numbers." },
        new() { Name = "--bit-DiffViewer-header-background", DefaultValue = "4% of --bit-clr-fg-pri", Description = "Background of the bars of the summary and the titles. The no-changes note is restyled through Styles.NoChanges and Classes.NoChanges." },
        new() { Name = "--bit-DiffViewer-header-color", DefaultValue = "--bit-clr-fg-sec", Description = "Text color of the summary, the titles and the no-changes note." },
        new() { Name = "--bit-DiffViewer-line-number-color", DefaultValue = "--bit-clr-fg-sec", Description = "The line numbers." },
        new() { Name = "--bit-DiffViewer-fold-background", DefaultValue = "8% of --bit-clr-pri", Description = "The row standing for folded unchanged lines." },
        new() { Name = "--bit-DiffViewer-fold-color", DefaultValue = "--bit-clr-fg-sec", Description = "Text color of a fold and its buttons." },
        new() { Name = "--bit-DiffViewer-action-background", DefaultValue = "--bit-clr-bg-pri", Description = "Background of the Revert and Take buttons of a change." },
        new() { Name = "--bit-DiffViewer-action-color", DefaultValue = "--bit-clr-pri-fg", Description = "Text color of the Revert and Take buttons." },
        new() { Name = "--bit-DiffViewer-added-background", DefaultValue = "10% of --bit-clr-suc", Description = "Tint of an added line." },
        new() { Name = "--bit-DiffViewer-removed-background", DefaultValue = "10% of --bit-clr-err", Description = "Tint of a removed line." },
        new() { Name = "--bit-DiffViewer-added-word-background", DefaultValue = "32% of --bit-clr-suc", Description = "Tint of a changed word in an added line, which is drawn in the text color: the syntax colors fall under 4.5:1 over a tint this strong." },
        new() { Name = "--bit-DiffViewer-removed-word-background", DefaultValue = "32% of --bit-clr-err", Description = "Tint of a changed word in a removed line, which is drawn in the text color." },
        new() { Name = "--bit-DiffViewer-filler-background", DefaultValue = "4% of --bit-clr-fg-pri", Description = "The empty side opposite a line the other side has alone." },
        new() { Name = "--bit-DiffViewer-added-marker-color", DefaultValue = "--bit-clr-suc-fg", Description = "The + beside an added line, and the count of the added lines." },
        new() { Name = "--bit-DiffViewer-removed-marker-color", DefaultValue = "--bit-clr-err-fg", Description = "The - beside a removed line, and the count of the removed lines." },
        new() { Name = "--bit-DiffViewer-keyword-color", DefaultValue = "--bit-clr-pri-fg", Description = "Keywords." },
        new() { Name = "--bit-DiffViewer-type-color", DefaultValue = "--bit-clr-suc-fg", Description = "Type names, lifetimes and labels." },
        new() { Name = "--bit-DiffViewer-string-color", DefaultValue = "--bit-clr-swr-fg", Description = "String and character literals." },
        new() { Name = "--bit-DiffViewer-number-color", DefaultValue = "--bit-clr-sec-fg", Description = "Numeric literals and colors." },
        new() { Name = "--bit-DiffViewer-comment-color", DefaultValue = "--bit-clr-fg-ter with 15% of --bit-clr-fg-pri", Description = "Comments." },
        new() { Name = "--bit-DiffViewer-function-color", DefaultValue = "--bit-clr-wrn-fg with 15% of --bit-clr-fg-pri", Description = "Function and command names." },
        new() { Name = "--bit-DiffViewer-operator-color", DefaultValue = "--bit-clr-fg-sec", Description = "Operators." },
        new() { Name = "--bit-DiffViewer-punctuation-color", DefaultValue = "--bit-clr-fg-sec", Description = "Punctuation." },
        new() { Name = "--bit-DiffViewer-property-color", DefaultValue = "--bit-clr-pri-fg", Description = "Keys and properties (JSON, YAML, CSS)." },
        new() { Name = "--bit-DiffViewer-tag-color", DefaultValue = "--bit-clr-err-fg", Description = "Markup tags." },
        new() { Name = "--bit-DiffViewer-attribute-color", DefaultValue = "--bit-clr-sec-fg", Description = "Markup attributes, annotations, options." },
        new() { Name = "--bit-DiffViewer-constant-color", DefaultValue = "--bit-clr-sec-fg", Description = "true, false, null and other constants." },
        new() { Name = "--bit-DiffViewer-inserted-color", DefaultValue = "--bit-clr-suc-fg", Description = "Lines a diff adds (a patch shown as the text)." },
        new() { Name = "--bit-DiffViewer-deleted-color", DefaultValue = "--bit-clr-err-fg", Description = "Lines a diff removes." },
        new() { Name = "--bit-DiffViewer-meta-color", DefaultValue = "--bit-clr-fg-ter with 15% of --bit-clr-fg-pri", Description = "Preprocessor lines, diff headers." },
        new() { Name = "--bit-DiffViewer-variable-color", DefaultValue = "the property color", Description = "Variables written with a sigil ($name)." },
    ];



    private const string basicOriginal = "The quick brown fox\njumps over\nthe lazy dog.\nThe end.\n";
    private const string basicModified = "The quick red fox\njumps over\nthe lazy dog.\nThe very end.\nAnd a new line.\n";

    private const string codeOriginal = """
        /* Greets the people
           of the world. */
        public class Greeter
        {
            public string Greet(string name)
            {
                return "Hello, " + name;
            }
        }

        """;

    private const string codeModified = """
        /* Greets the people
           of the world, by name. */
        public class Greeter
        {
            public string Greet(string name, bool shout = false)
            {
                var greeting = $"Hello, {name}!";
                return shout ? greeting.ToUpperInvariant() : greeting;
            }
        }

        """;

    private const string spacingOriginal = "if (ready)   {\n    Start();\n}\nreturn Done;\n";
    private const string spacingModified = "if (ready) {\n\tStart();  \n}\nRETURN DONE;\n";

    private BitDiffWhitespace whitespace;
    private bool ignoreCase;

    private static readonly string longOriginal = string.Concat(Enumerable.Range(1, 10_000).Select(i => $"Line {i}: the quick brown fox jumps over the lazy dog, and then runs a long way off to the end of this rather long line.\n"));
    private static readonly string longModified = longOriginal.Replace("Line 120: the quick", "Line 120: the slow")
                                                              .Replace("Line 4000: ", "Line 4000 (edited): ")
                                                              .Replace("Line 9990: the quick brown fox", "Line 9990: a new line\nLine 9990: the quick brown fox");

    private BitDiffResult? summary;

    private BitDiffViewer navViewer = default!;
    private bool collapse = true;

    private string? actionOriginal = codeOriginal;
    private string? actionModified = codeModified;
    private void ResetTexts()
    {
        actionOriginal = codeOriginal;
        actionModified = codeModified;
    }

    private BitDiffViewer textViewer = default!;
    private string? changeText;

    private bool wordWrap = true;

    // 200 lines, each one of five, in two orders: too different to compare in full within a MaxCost of 2,000.
    private static readonly string scrambledOriginal = string.Concat(Enumerable.Range(0, 200).Select(i => $"item {i % 5}\n"));
    private static readonly string scrambledModified = string.Concat(Enumerable.Range(0, 200).Select(i => $"item {(i * 3 + 1) % 5}\n"));

    private readonly BitDiffViewerParams[] viewerParams =
    [
        new() { View = BitDiffView.Inline, ShowSummary = false }
    ];

    private const string rtlOriginal = "سلام دنیا\nخط دوم\n";
    private const string rtlModified = "سلام دنیای زیبا\nخط دوم\nخط سوم\n";
}