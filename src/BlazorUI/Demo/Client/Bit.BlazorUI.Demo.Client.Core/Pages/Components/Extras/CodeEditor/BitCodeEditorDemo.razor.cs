namespace Bit.BlazorUI.Demo.Client.Core.Pages.Components.Extras.CodeEditor;

public partial class BitCodeEditorDemo
{
    private readonly List<ComponentParameter> componentParameters =
    [
        new()
        {
            Name = "AutoClosePairs",
            Type = "bool",
            DefaultValue = "true",
            Description = "Whether typing an opening bracket or quote closes it too (and wraps a selection in the pair), typing its closing one over the closer steps over it, and Backspace between an empty pair takes both away.",
        },
        new()
        {
            Name = "Classes",
            Type = "BitCodeEditorClassStyles?",
            DefaultValue = "null",
            Description = "Custom CSS classes for different parts of the editor.",
            LinkType = LinkType.Link,
            Href = "#class-styles",
        },
        new()
        {
            Name = "CompletionDelay",
            Type = "int",
            DefaultValue = "200",
            Description = "How long, in milliseconds, the editor waits after a letter is typed before it asks the CompletionProvider, so a word typed quickly costs one request.",
        },
        new()
        {
            Name = "CompletionProvider",
            Type = "Func<BitCodeEditorCompletionContext, Task<IEnumerable<BitCodeEditorCompletionItem>?>>?",
            DefaultValue = "null",
            Description = "The app's suggestions for the word at the caret - from its own symbols, a Roslyn service on its server or a language server - asked for after a typed letter (and the CompletionDelay), a CompletionTriggers character or Ctrl+Space. The list is filtered as typing goes on, and an answer the typing has moved past is dropped. Without one, the editor offers the language's keywords and the words the code already holds, with no call to .NET.",
            LinkType = LinkType.Link,
            Href = "#completion-context",
        },
        new()
        {
            Name = "CompletionTriggers",
            Type = "string?",
            DefaultValue = "null",
            Description = "The characters that ask the CompletionProvider for suggestions as soon as they are typed, such as \".\" for members.",
        },
        new()
        {
            Name = "Diagnostics",
            Type = "IEnumerable<BitCodeEditorDiagnostic>?",
            DefaultValue = "null",
            Description = "The problems the app found in the code - from its own analyzer, a service on its server or a language server - to underline, mark in the gutter and read out: F8 and Shift+F8 go to the next and the previous one, and the one at the caret is part of the editor's description. Hand a new list whenever the analysis runs, typically after a change of the value; until then the editor moves each one with the edits made after it, and drops one whose range is deleted.",
            LinkType = LinkType.Link,
            Href = "#diagnostic",
        },
        new()
        {
            Name = "ErrorMessage",
            Type = "string?",
            DefaultValue = "null",
            Description = "The message shown under the editor when its content was rejected. It marks the editor invalid, describes the editor for screen readers and is announced as it appears. Inside an EditForm, ShowValidationMessage shows the messages of the cascading EditContext in this same place while it is not set.",
        },
        new()
        {
            Name = "Folding",
            Type = "bool",
            DefaultValue = "true",
            Description = "Whether ranges of lines can be folded to their first line: from a marker in the gutter, with Ctrl+Shift+[ and Ctrl+Shift+] (Cmd on a Mac), and with FoldAllAsync and UnfoldAllAsync. The editor finds the ranges in the code - between a bracket and its partner on a later line, the lines indented under one in YAML and the markup languages, the sections under a Markdown heading - beside the app's FoldRanges.",
        },
        new()
        {
            Name = "FoldRanges",
            Type = "IEnumerable<BitCodeEditorFoldRange>?",
            DefaultValue = "null",
            Description = "The app's own ranges that can be folded, by their lines, beside the ones the editor finds in the code.",
            LinkType = LinkType.Link,
            Href = "#fold-range",
        },
        new()
        {
            Name = "InsertSpaces",
            Type = "bool",
            DefaultValue = "true",
            Description = "Whether a level of indentation is written as spaces (TabSize of them) rather than as a tab character.",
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
            Name = "KeyBindings",
            Type = "IEnumerable<BitCodeEditorKeyBinding>?",
            DefaultValue = "null",
            Description = "Other keys for the editor's commands: each command named here is run by the keys given in place of its own, and by no key when they are empty. A command bound more than once is run by each of its keys. The keys that edit or move the caret, Tab and Escape are not commands.",
            LinkType = LinkType.Link,
            Href = "#key-binding",
        },
        new()
        {
            Name = "Label",
            Type = "string?",
            DefaultValue = "null",
            Description = "The label shown above the editor, which names it for screen readers.",
        },
        new()
        {
            Name = "Language",
            Type = "string?",
            DefaultValue = "null",
            Description = "The language the code is highlighted as, by its name or one of its aliases (csharp or cs, javascript or js, typescript or ts, python or py, json, html, xml or xaml, razor or cshtml, css or scss, sql, bash or sh, powershell or ps1, go, rust or rs, java or kotlin, yaml, toml or ini, markdown or md, diff), or one of Languages. Without one, or with a name no language has, the code is plain text. The built-ins but Markdown are the languages BitCodeBlock highlights, with the same word lists; Markdown is highlighted by the editor alone.",
        },
        new()
        {
            Name = "Languages",
            Type = "IEnumerable<BitCodeEditorLanguage>?",
            DefaultValue = "null",
            Description = "The app's own languages, added to the built-in ones. A language named as a built-in, or as one of its aliases, replaces it in this editor.",
            LinkType = LinkType.Link,
            Href = "#language",
        },
        new()
        {
            Name = "LineNumbers",
            Type = "bool",
            DefaultValue = "true",
            Description = "Whether the line numbers are shown in a gutter beside the code.",
        },
        new()
        {
            Name = "MaxHighlightLength",
            Type = "int",
            DefaultValue = "2000000",
            Description = "The longest code, in characters, that is highlighted: longer code is shown as plain text, which keeps a very large file quick to edit. Zero or less highlights code of any length.",
        },
        new()
        {
            Name = "Placeholder",
            Type = "string?",
            DefaultValue = "null",
            Description = "The text shown while the editor is empty.",
        },
        new()
        {
            Name = "ShowCompletions",
            Type = "bool",
            DefaultValue = "true",
            Description = "Whether the editor offers completions as a word is typed and on Ctrl+Space: the CompletionProvider's, or the language's keywords and the code's own words. A language with no keywords (plain text) offers them on Ctrl+Space only.",
        },
        new()
        {
            Name = "ShowSearchPanel",
            Type = "bool",
            DefaultValue = "true",
            Description = "Whether Ctrl+F (Cmd+F on a Mac) opens the editor's own search panel, and Ctrl+H the same panel with its replace box. Turn it off to leave those keys to the browser and build a search of your own with FindAsync, ReplaceAsync and ReplaceAllAsync.",
        },
        new()
        {
            Name = "ShowValidationMessage",
            Type = "bool",
            DefaultValue = "false",
            Description = "Shows the messages the cascading EditContext holds for the bound field under the editor, where ErrorMessage goes, so an EditForm needs no ValidationMessage component beside the editor. The editor references them through aria-describedby, so they are read out whenever it takes the focus; they are not announced as they appear, since a submit validates every field at once. An ErrorMessage of the app's own wins the place while it is set.",
        },
        new()
        {
            Name = "Strings",
            Type = "BitCodeEditorStrings?",
            DefaultValue = "null",
            Description = "The words of the editor that screen readers read out, in English by default.",
            LinkType = LinkType.Link,
            Href = "#strings",
        },
        new()
        {
            Name = "Styles",
            Type = "BitCodeEditorClassStyles?",
            DefaultValue = "null",
            Description = "Custom CSS styles for different parts of the editor.",
            LinkType = LinkType.Link,
            Href = "#class-styles",
        },
        new()
        {
            Name = "TabIndents",
            Type = "bool",
            DefaultValue = "true",
            Description = "Whether Tab indents (and Shift+Tab outdents) instead of moving the focus to the next control. Escape, then Tab, still moves the focus on, so the editor never traps the keyboard.",
        },
        new()
        {
            Name = "TabSize",
            Type = "int?",
            DefaultValue = "null",
            Description = "The width of a tab and of a level of indentation, in spaces. When unset, the --bit-CodeEditor-tab-size CSS variable decides it (4 by default).",
        },
        new()
        {
            Name = "WordWrap",
            Type = "bool",
            DefaultValue = "false",
            Description = "Whether long lines wrap at the edge of the editor rather than scroll sideways.",
        },
    ];

    private readonly List<ComponentParameter> componentPublicMembers =
    [
        new()
        {
            Name = "CanRedo",
            Type = "bool",
            DefaultValue = "false",
            Description = "Whether there is a change taken back to put back.",
        },
        new()
        {
            Name = "CanUndo",
            Type = "bool",
            DefaultValue = "false",
            Description = "Whether there is a change to take back.",
        },
        new()
        {
            Name = "FindAsync",
            Type = "Task<BitCodeEditorSearchResult>",
            DefaultValue = "",
            Description = "Selects the next match of a query after the caret (or, backwards, the previous one before it), going round past either end, and scrolls it into view; the layer marks every match until the query changes. The same call again goes on to the following match, and an empty query clears the marks. The focus stays where it is.",
            LinkType = LinkType.Link,
            Href = "#search-result",
        },
        new()
        {
            Name = "FoldAllAsync",
            Type = "Task",
            DefaultValue = "",
            Description = "Folds every outermost range that can be folded, so the code reads as an outline. The value does not change.",
        },
        new()
        {
            Name = "RedoAsync",
            Type = "Task",
            DefaultValue = "",
            Description = "Puts back the last change taken back.",
        },
        new()
        {
            Name = "ReplaceAllAsync",
            Type = "Task<int>",
            DefaultValue = "",
            Description = "Replaces every match of a query, as one step of the history, and returns how many there were. A read-only or disabled editor changes nothing.",
            LinkType = LinkType.Link,
            Href = "#search-options",
        },
        new()
        {
            Name = "ReplaceAsync",
            Type = "Task<BitCodeEditorSearchResult>",
            DefaultValue = "",
            Description = "Replaces the selected match of a query (or, when the selection is no match, the next one after the caret), as one step of the history, and selects the match after it. A read-only or disabled editor changes nothing.",
            LinkType = LinkType.Link,
            Href = "#search-result",
        },
        new()
        {
            Name = "UndoAsync",
            Type = "Task",
            DefaultValue = "",
            Description = "Takes back the last change.",
        },
        new()
        {
            Name = "UnfoldAllAsync",
            Type = "Task",
            DefaultValue = "",
            Description = "Unfolds every fold.",
        },
    ];

    private readonly List<ComponentSubClass> componentSubClasses =
    [
        new()
        {
            Id = "class-styles",
            Title = "BitCodeEditorClassStyles",
            Parameters =
            [
                new() { Name = "Root", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the root element of the BitCodeEditor." },
                new() { Name = "Label", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the label of the BitCodeEditor." },
                new() { Name = "Body", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the box holding the gutter and the code." },
                new() { Name = "Gutter", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the gutter beside the code, which holds the line numbers." },
                new() { Name = "Input", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the text area the code is typed into. Its text is drawn by the highlighted layer under it, so a change of its font, size, line height or padding goes in the editor's CSS variables instead." },
                new() { Name = "ErrorMessage", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the error message (the ErrorMessage parameter) of the BitCodeEditor." },
                new() { Name = "SearchPanel", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the search panel, drawn over the top corner of the code while it is open." },
                new() { Name = "Tooltip", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the tooltip that shows the message of a diagnostic, under the pointer or after F8." },
                new() { Name = "Completions", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the list of completions, shown at the caret while it is open." },
            ]
        },
        new()
        {
            Id = "strings",
            Title = "BitCodeEditorStrings",
            Parameters =
            [
                new() { Name = "Editor", Type = "string", DefaultValue = "\"Code editor\"", Description = "The name of the editor when it has no Label or AriaLabel." },
                new() { Name = "LanguageDescription", Type = "string", DefaultValue = "\"{0} code\"", Description = "The description of the editor, with the name of its language ({0})." },
                new() { Name = "TabHint", Type = "string", DefaultValue = "\"Tab indents. Press Escape, then Tab, to move on.\"", Description = "How to leave the editor while Tab indents, part of its description." },
                new() { Name = "Search", Type = "string", DefaultValue = "\"Find and replace\"", Description = "The name of the search panel." },
                new() { Name = "Find", Type = "string", DefaultValue = "\"Find\"", Description = "The label of the box the text to find is typed into." },
                new() { Name = "Replace", Type = "string", DefaultValue = "\"Replace\"", Description = "The label of the box the replacement is typed into." },
                new() { Name = "ToggleReplace", Type = "string", DefaultValue = "\"Toggle replace\"", Description = "The button that shows or hides the replace box." },
                new() { Name = "MatchCase", Type = "string", DefaultValue = "\"Match case\"", Description = "The toggle that tells upper and lower case apart." },
                new() { Name = "WholeWord", Type = "string", DefaultValue = "\"Match whole word\"", Description = "The toggle that matches whole words only." },
                new() { Name = "RegularExpression", Type = "string", DefaultValue = "\"Use regular expression\"", Description = "The toggle that reads the text to find as a regular expression." },
                new() { Name = "PreviousMatch", Type = "string", DefaultValue = "\"Previous match\"", Description = "The button that selects the previous match." },
                new() { Name = "NextMatch", Type = "string", DefaultValue = "\"Next match\"", Description = "The button that selects the next match." },
                new() { Name = "ReplaceOne", Type = "string", DefaultValue = "\"Replace\"", Description = "The button that replaces the selected match." },
                new() { Name = "ReplaceAll", Type = "string", DefaultValue = "\"Replace all\"", Description = "The button that replaces every match." },
                new() { Name = "CloseSearch", Type = "string", DefaultValue = "\"Close\"", Description = "The button that closes the search panel." },
                new() { Name = "MatchCount", Type = "string", DefaultValue = "\"{0} of {1}\"", Description = "Where the selected match stands, with its position ({0}) and the number of matches ({1})." },
                new() { Name = "NoMatches", Type = "string", DefaultValue = "\"No results\"", Description = "What the search panel says when nothing matches." },
                new() { Name = "InvalidPattern", Type = "string", DefaultValue = "\"Invalid expression\"", Description = "What the search panel says when the regular expression is not valid." },
                new() { Name = "Error", Type = "string", DefaultValue = "\"Error\"", Description = "What a diagnostic of the Error severity is called." },
                new() { Name = "Warning", Type = "string", DefaultValue = "\"Warning\"", Description = "What a diagnostic of the Warning severity is called." },
                new() { Name = "Info", Type = "string", DefaultValue = "\"Info\"", Description = "What a diagnostic of the Info severity is called." },
                new() { Name = "Hint", Type = "string", DefaultValue = "\"Hint\"", Description = "What a diagnostic of the Hint severity is called." },
                new() { Name = "DiagnosticAnnouncement", Type = "string", DefaultValue = "\"{0} on line {1}: {2}\"", Description = "A diagnostic as screen readers hear it at the caret and with F8, with its severity ({0}), its line ({1}) and its message ({2})." },
                new() { Name = "OneError", Type = "string", DefaultValue = "\"1 error\"", Description = "The number of errors, part of the editor's description while there is one." },
                new() { Name = "ErrorCount", Type = "string", DefaultValue = "\"{0} errors\"", Description = "The number of errors ({0}), part of the editor's description while there are several." },
                new() { Name = "OneWarning", Type = "string", DefaultValue = "\"1 warning\"", Description = "The number of warnings, part of the editor's description while there is one." },
                new() { Name = "WarningCount", Type = "string", DefaultValue = "\"{0} warnings\"", Description = "The number of warnings ({0}), part of the editor's description while there are several." },
                new() { Name = "Suggestions", Type = "string", DefaultValue = "\"Suggestions\"", Description = "The name of the list of completions." },
                new() { Name = "Folded", Type = "string", DefaultValue = "\"Folded lines {0} to {1}\"", Description = "What screen readers hear when lines are folded, with the first ({0}) and the last ({1}) of them." },
                new() { Name = "Unfolded", Type = "string", DefaultValue = "\"Unfolded lines {0} to {1}\"", Description = "What screen readers hear when lines are unfolded, with the first ({0}) and the last ({1}) of them." },
                new() { Name = "OneCaret", Type = "string", DefaultValue = "\"1 caret\"", Description = "What screen readers hear when the editor goes back to one caret." },
                new() { Name = "CaretCount", Type = "string", DefaultValue = "\"{0} carets\"", Description = "What screen readers hear when carets are added or taken away, with how many there are ({0})." },
            ]
        },
        new()
        {
            Id = "language",
            Title = "BitCodeEditorLanguage",
            Description = "A language the editor highlights, described as data. The tokenizer reads it a line at a time in the browser.",
            Parameters =
            [
                new() { Name = "Name", Type = "string", DefaultValue = "\"\"", Description = "The name Language selects the language by, matched without regard to case." },
                new() { Name = "DisplayName", Type = "string?", DefaultValue = "null", Description = "The name of the language as people read it, which screen readers hear in the editor's description. Defaults to Name." },
                new() { Name = "Aliases", Type = "IReadOnlyList<string>?", DefaultValue = "null", Description = "Other names that select the language." },
                new() { Name = "Keywords", Type = "IReadOnlyList<string>?", DefaultValue = "null", Description = "Words colored as keywords." },
                new() { Name = "Types", Type = "IReadOnlyList<string>?", DefaultValue = "null", Description = "Words colored as type names." },
                new() { Name = "Constants", Type = "IReadOnlyList<string>?", DefaultValue = "null", Description = "Words colored as constants, such as true, false and null." },
                new() { Name = "LineComments", Type = "IReadOnlyList<string>?", DefaultValue = "null", Description = "What starts a comment that runs to the end of the line, such as // or #." },
                new() { Name = "BlockCommentStart", Type = "string?", DefaultValue = "null", Description = "What starts a block comment, such as /*. A block comment may run over several lines." },
                new() { Name = "BlockCommentEnd", Type = "string?", DefaultValue = "null", Description = "What ends a block comment, such as */." },
                new() { Name = "StringDelimiters", Type = "string?", DefaultValue = "null", Description = "The characters that delimit a string, each one on its own: \"'\" for double and single quotes." },
                new() { Name = "EscapeCharacter", Type = "string?", DefaultValue = "null", Description = "The character that escapes the next one inside a string. Defaults to a backslash; an empty string for none." },
                new() { Name = "MultilineStrings", Type = "bool", DefaultValue = "false", Description = "Whether a string may run over several lines." },
                new() { Name = "IgnoreCase", Type = "bool", DefaultValue = "false", Description = "Whether words are matched without regard to case, as in SQL." },
                new() { Name = "ColonProperties", Type = "bool", DefaultValue = "false", Description = "Whether a word or a string followed by a colon is a property, as the keys of JSON and YAML are." },
                new() { Name = "HyphenatedWords", Type = "bool", DefaultValue = "false", Description = "Whether a word may hold hyphens, as CSS properties and YAML keys do." },
                new() { Name = "VariablePrefix", Type = "string?", DefaultValue = "null", Description = "The character that starts a variable, such as $." },
                new() { Name = "AnnotationPrefix", Type = "string?", DefaultValue = "null", Description = "The character that starts an annotation or attribute, such as @. A [ counts only at the start of a line, the way C# writes attributes." },
                new() { Name = "Markup", Type = "bool", DefaultValue = "false", Description = "Whether the language is markup (tags, attributes, entities and comments, as HTML and XML are written), which the word lists and string settings then do not apply to." },
                new() { Name = "Brackets", Type = "string?", DefaultValue = "null", Description = "The bracket pairs, each opening character followed by its closing one: \"()[]{}\" when unset, none for an empty string. The editor marks a bracket's partner, closes a pair as its opening bracket is typed, and indents after an opening one." },
                new() { Name = "IndentOnColon", Type = "bool", DefaultValue = "false", Description = "Whether Enter after a colon adds a level of indentation, as YAML and Python are indented." },
            ]
        },
        new()
        {
            Id = "search-options",
            Title = "BitCodeEditorSearchOptions",
            Description = "How FindAsync, ReplaceAsync and ReplaceAllAsync read the text they are given.",
            Parameters =
            [
                new() { Name = "MatchCase", Type = "bool", DefaultValue = "false", Description = "Whether upper and lower case letters are told apart." },
                new() { Name = "Regex", Type = "bool", DefaultValue = "false", Description = "Whether the text is read as a JavaScript regular expression. A replacement can then name what the expression captured: $1, $<name>, $&. An expression that is not valid finds nothing." },
                new() { Name = "WholeWord", Type = "bool", DefaultValue = "false", Description = "Whether only whole words match: neither end of a match may be next to a letter, a digit or an underscore." },
            ]
        },
        new()
        {
            Id = "search-result",
            Title = "BitCodeEditorSearchResult",
            Description = "Where a search stands: how many matches the code holds and which one is selected.",
            Parameters =
            [
                new() { Name = "Count", Type = "int", DefaultValue = "0", Description = "How many matches the code holds." },
                new() { Name = "Index", Type = "int", DefaultValue = "0", Description = "The 1-based position of the selected match among them, or 0 when none is selected." },
                new() { Name = "Start", Type = "int", DefaultValue = "-1", Description = "Where the selected match starts in the value, in characters (a line break counting as one), or -1." },
                new() { Name = "Length", Type = "int", DefaultValue = "0", Description = "How long the selected match is, in characters." },
                new() { Name = "InvalidPattern", Type = "bool", DefaultValue = "false", Description = "Whether the text was read as a regular expression that is not valid, which finds nothing." },
                new() { Name = "HasMatches", Type = "bool", DefaultValue = "false", Description = "Whether the code holds at least one match." },
                new() { Name = "None", Type = "BitCodeEditorSearchResult", DefaultValue = "", Description = "A search that found nothing (static)." },
            ]
        },
        new()
        {
            Id = "diagnostic",
            Title = "BitCodeEditorDiagnostic",
            Description = "A problem an app found in the code - an error, a warning, a note or a hint. Lines and columns count from 1, a column being a character of the line (a tab counting as one), and are those of the value the app read.",
            Parameters =
            [
                new() { Name = "Line", Type = "int", DefaultValue = "1", Description = "The line the problem starts on, from 1." },
                new() { Name = "Column", Type = "int", DefaultValue = "1", Description = "The column the problem starts at, from 1." },
                new() { Name = "EndLine", Type = "int?", DefaultValue = "null", Description = "The line the problem ends on, from 1. Defaults to Line." },
                new() { Name = "EndColumn", Type = "int?", DefaultValue = "null", Description = "The column the problem ends before, from 1: a range from column 5 to column 8 marks columns 5, 6 and 7. Unset, the range runs to the end of its last line, or, when EndLine is unset too, over the word at its start." },
                new() { Name = "Severity", Type = "BitCodeEditorDiagnosticSeverity", DefaultValue = "BitCodeEditorDiagnosticSeverity.Error", Description = "How serious the problem is, which colors its marks.", LinkType = LinkType.Link, Href = "#diagnostic-severity-enum" },
                new() { Name = "Message", Type = "string", DefaultValue = "\"\"", Description = "What the problem is, as people read it." },
                new() { Name = "Code", Type = "string?", DefaultValue = "null", Description = "The code that identifies the kind of problem, such as CS0103, shown after the message." },
            ]
        },
        new()
        {
            Id = "completion-context",
            Title = "BitCodeEditorCompletionContext",
            Description = "Where the editor asks its CompletionProvider for suggestions: the code, the caret and the word before it, and what made it ask.",
            Parameters =
            [
                new() { Name = "Text", Type = "string", DefaultValue = "\"\"", Description = "The code, as the editor holds it (its line breaks as \\n)." },
                new() { Name = "Position", Type = "int", DefaultValue = "0", Description = "Where the caret is in Text, in characters." },
                new() { Name = "Line", Type = "int", DefaultValue = "1", Description = "The line of the caret, from 1." },
                new() { Name = "Column", Type = "int", DefaultValue = "1", Description = "The column of the caret, from 1." },
                new() { Name = "Word", Type = "string", DefaultValue = "\"\"", Description = "The part of the word before the caret (letters, digits and underscores), which accepting a suggestion replaces; empty after a trigger character or a space." },
                new() { Name = "Trigger", Type = "BitCodeEditorCompletionTrigger", DefaultValue = "BitCodeEditorCompletionTrigger.Typing", Description = "What made the editor ask.", LinkType = LinkType.Link, Href = "#completion-trigger-enum" },
                new() { Name = "TriggerCharacter", Type = "string?", DefaultValue = "null", Description = "The character typed, when Trigger is Character." },
            ]
        },
        new()
        {
            Id = "completion-item",
            Title = "BitCodeEditorCompletionItem",
            Description = "A suggestion the editor offers in its completion list: what it shows, what accepting it inserts, and what it is.",
            Parameters =
            [
                new() { Name = "Label", Type = "string", DefaultValue = "\"\"", Description = "What the list shows, and what what is typed is matched against." },
                new() { Name = "InsertText", Type = "string?", DefaultValue = "null", Description = "What accepting the suggestion inserts in place of the word before the caret. Defaults to Label." },
                new() { Name = "Kind", Type = "BitCodeEditorCompletionKind", DefaultValue = "BitCodeEditorCompletionKind.Text", Description = "What the suggestion is, which picks its icon in the list.", LinkType = LinkType.Link, Href = "#completion-kind-enum" },
                new() { Name = "Detail", Type = "string?", DefaultValue = "null", Description = "A short note shown beside the label, such as a type or a signature." },
                new() { Name = "Documentation", Type = "string?", DefaultValue = "null", Description = "A longer description, shown under the list while the suggestion is the active one." },
            ]
        },
        new()
        {
            Id = "fold-range",
            Title = "BitCodeEditorFoldRange",
            Description = "A range of lines that can be folded, beside the ones the editor finds in the code: folded, its first line stays shown and the lines after it, up to its last, are hidden.",
            Parameters =
            [
                new() { Name = "StartLine", Type = "int", DefaultValue = "1", Description = "The line the range starts on, from 1, which stays shown while it is folded." },
                new() { Name = "EndLine", Type = "int", DefaultValue = "1", Description = "The last line the range hides, from 1; it must be after StartLine." },
            ]
        },
        new()
        {
            Id = "key-binding",
            Title = "BitCodeEditorKeyBinding",
            Description = "The keys of a command of the editor, in place of its own.",
            Parameters =
            [
                new() { Name = "Command", Type = "BitCodeEditorCommand", DefaultValue = "BitCodeEditorCommand.Undo", Description = "The command the keys run.", LinkType = LinkType.Link, Href = "#command-enum" },
                new() { Name = "Keys", Type = "string?", DefaultValue = "null", Description = "The keys, as modifiers and a key joined by plus signs: \"Ctrl+Shift+K\", \"Alt+ArrowUp\", \"F9\", \"Ctrl+Space\". The modifiers are Ctrl (Ctrl, or Cmd on Apple platforms), Meta (Cmd alone), Alt and Shift; the key is a character or a key's name. Null or empty takes the command's keys away, so no key runs it." },
            ]
        },
    ];

    private readonly List<ComponentSubEnum> componentSubEnums =
    [
        new()
        {
            Id = "diagnostic-severity-enum",
            Name = "BitCodeEditorDiagnosticSeverity",
            Description = "How serious a diagnostic is.",
            Items =
            [
                new() { Name = "Error", Value = "0", Description = "Code that does not work: a red wavy underline and a round marker in the gutter." },
                new() { Name = "Warning", Value = "1", Description = "Code that works but probably not as meant: an amber wavy underline and a diamond marker in the gutter." },
                new() { Name = "Info", Value = "2", Description = "Something worth knowing: a blue wavy underline and a ring in the gutter." },
                new() { Name = "Hint", Value = "3", Description = "A suggestion: a faint dotted underline and no marker in the gutter." },
            ]
        },
        new()
        {
            Id = "completion-kind-enum",
            Name = "BitCodeEditorCompletionKind",
            Description = "What a suggestion is, which picks its icon in the completion list.",
            Items =
            [
                new() { Name = "Text", Value = "0", Description = "A word, such as one the document already holds." },
                new() { Name = "Keyword", Value = "1", Description = "A keyword of the language." },
                new() { Name = "Type", Value = "2", Description = "A type name." },
                new() { Name = "Class", Value = "3", Description = "A class." },
                new() { Name = "Interface", Value = "4", Description = "An interface." },
                new() { Name = "Enum", Value = "5", Description = "An enumeration." },
                new() { Name = "Function", Value = "6", Description = "A function." },
                new() { Name = "Method", Value = "7", Description = "A method of a type." },
                new() { Name = "Property", Value = "8", Description = "A property of a type or an object." },
                new() { Name = "Field", Value = "9", Description = "A field of a type, or a column of a table." },
                new() { Name = "Variable", Value = "10", Description = "A variable or a parameter." },
                new() { Name = "Constant", Value = "11", Description = "A constant, such as true, false or null." },
                new() { Name = "Module", Value = "12", Description = "A module, a namespace or a package." },
                new() { Name = "Value", Value = "13", Description = "A value, such as one of a setting." },
                new() { Name = "Snippet", Value = "14", Description = "A piece of code inserted as a whole." },
            ]
        },
        new()
        {
            Id = "completion-trigger-enum",
            Name = "BitCodeEditorCompletionTrigger",
            Description = "What made the editor ask for completions.",
            Items =
            [
                new() { Name = "Typing", Value = "0", Description = "A letter, a digit or an underscore was typed, and the editor waited the CompletionDelay." },
                new() { Name = "Character", Value = "1", Description = "One of the CompletionTriggers characters was typed, such as a dot." },
                new() { Name = "Invoked", Value = "2", Description = "Ctrl+Space asked for them." },
            ]
        },
        new()
        {
            Id = "command-enum",
            Name = "BitCodeEditorCommand",
            Description = "A command of the editor that keys run, which KeyBindings binds to other keys or to none. Cmd stands for Ctrl on Apple platforms.",
            Items =
            [
                new() { Name = "Undo", Value = "0", Description = "Undoes the last step of the history (Ctrl+Z)." },
                new() { Name = "Redo", Value = "1", Description = "Redoes the step undone last (Ctrl+Y and Ctrl+Shift+Z)." },
                new() { Name = "Find", Value = "2", Description = "Opens the search panel (Ctrl+F)." },
                new() { Name = "Replace", Value = "3", Description = "Opens the search panel with its replace box (Ctrl+H, and Cmd+Option+F on a Mac)." },
                new() { Name = "FindNext", Value = "4", Description = "Selects the next match of the search, or opens the panel (F3)." },
                new() { Name = "FindPrevious", Value = "5", Description = "Selects the previous match of the search, or opens the panel (Shift+F3)." },
                new() { Name = "ToggleComment", Value = "6", Description = "Comments or uncomments the selected lines (Ctrl+/)." },
                new() { Name = "GoToBracket", Value = "7", Description = "Puts the caret at the bracket matching the one beside it (Ctrl+Shift+\\)." },
                new() { Name = "Fold", Value = "8", Description = "Folds the innermost range the caret's line is in (Ctrl+Shift+[)." },
                new() { Name = "Unfold", Value = "9", Description = "Unfolds the folds on the caret's line (Ctrl+Shift+])." },
                new() { Name = "Indent", Value = "10", Description = "Indents the selected lines by one level (Ctrl+])." },
                new() { Name = "Outdent", Value = "11", Description = "Outdents the selected lines by one level (Ctrl+[)." },
                new() { Name = "MoveLinesUp", Value = "12", Description = "Moves the selected lines up a line (Alt+Up)." },
                new() { Name = "MoveLinesDown", Value = "13", Description = "Moves the selected lines down a line (Alt+Down)." },
                new() { Name = "CopyLinesUp", Value = "14", Description = "Puts a copy of the selected lines above them (Shift+Alt+Up)." },
                new() { Name = "CopyLinesDown", Value = "15", Description = "Puts a copy of the selected lines below them (Shift+Alt+Down)." },
                new() { Name = "TriggerCompletions", Value = "16", Description = "Opens the completions at the caret (Ctrl+Space)." },
                new() { Name = "NextDiagnostic", Value = "17", Description = "Puts the caret at the next diagnostic (F8)." },
                new() { Name = "PreviousDiagnostic", Value = "18", Description = "Puts the caret at the previous diagnostic (Shift+F8)." },
                new() { Name = "AddNextOccurrence", Value = "19", Description = "Selects the word at the caret, then the next occurrence of the selection too (Ctrl+D)." },
                new() { Name = "AddCaretAbove", Value = "20", Description = "Adds a caret on the line above the highest one (Ctrl+Alt+Up)." },
                new() { Name = "AddCaretBelow", Value = "21", Description = "Adds a caret on the line below the lowest one (Ctrl+Alt+Down)." },
            ]
        },
    ];

    private readonly List<ComponentCssVariable> componentCssVariables =
    [
        new() { Name = "--bit-CodeEditor-color", DefaultValue = "--bit-clr-fg-pri", Description = "Text color of the code." },
        new() { Name = "--bit-CodeEditor-background", DefaultValue = "--bit-clr-bg-pri", Description = "Background of the code." },
        new() { Name = "--bit-CodeEditor-border-color", DefaultValue = "--bit-clr-brd-pri", Description = "Color of the outer border." },
        new() { Name = "--bit-CodeEditor-border-width", DefaultValue = "--bit-shp-brd-width", Description = "Width of the outer border." },
        new() { Name = "--bit-CodeEditor-border-radius", DefaultValue = "--bit-shp-radius-control", Description = "Corner radius of the editor." },
        new() { Name = "--bit-CodeEditor-height", DefaultValue = "20rem", Description = "Height of the box of code." },
        new() { Name = "--bit-CodeEditor-padding", DefaultValue = "spacing(1) spacing(1.5)", Description = "Space around the code." },
        new() { Name = "--bit-CodeEditor-font-family", DefaultValue = "--bit-tpg-font-family-mono", Description = "Font of the code and the line numbers." },
        new() { Name = "--bit-CodeEditor-font-size", DefaultValue = "--bit-tpg-fs-sm", Description = "Text size of the code and the line numbers." },
        new() { Name = "--bit-CodeEditor-line-height", DefaultValue = "1.5em", Description = "Height of a line, as a length." },
        new() { Name = "--bit-CodeEditor-tab-size", DefaultValue = "4", Description = "Width of a tab, in spaces. The TabSize parameter wins over it." },
        new() { Name = "--bit-CodeEditor-focus-color", DefaultValue = "--bit-clr-pri-focus", Description = "The ring around the editor while it has focus. While it is unset, the ring is the library's own --bit-shd-focus-ring." },
        new() { Name = "--bit-CodeEditor-caret-color", DefaultValue = "--bit-CodeEditor-color", Description = "The caret." },
        new() { Name = "--bit-CodeEditor-selection-background", DefaultValue = "30% of --bit-clr-pri", Description = "Selected text, over the colored code." },
        new() { Name = "--bit-CodeEditor-placeholder-color", DefaultValue = "--bit-clr-fg-sec", Description = "Placeholder of an empty editor." },
        new() { Name = "--bit-CodeEditor-current-line-background", DefaultValue = "4% of --bit-clr-fg-pri", Description = "The line of the caret." },
        new() { Name = "--bit-CodeEditor-gutter-background", DefaultValue = "--bit-clr-bg-sec", Description = "The gutter of line numbers." },
        new() { Name = "--bit-CodeEditor-line-number-color", DefaultValue = "--bit-clr-fg-ter", Description = "A line number." },
        new() { Name = "--bit-CodeEditor-current-line-number-color", DefaultValue = "--bit-clr-fg-pri", Description = "The number of the caret's line." },
        new() { Name = "--bit-CodeEditor-label-color", DefaultValue = "--bit-CodeEditor-color", Description = "Text of the label." },
        new() { Name = "--bit-CodeEditor-bracket-match-background", DefaultValue = "12% of --bit-clr-pri", Description = "A bracket and its partner at the caret." },
        new() { Name = "--bit-CodeEditor-bracket-match-border-color", DefaultValue = "60% of --bit-clr-pri", Description = "The outline around a bracket and its partner at the caret." },
        new() { Name = "--bit-CodeEditor-search-match-background", DefaultValue = "25% of --bit-clr-wrn", Description = "A match of the search." },
        new() { Name = "--bit-CodeEditor-search-current-match-background", DefaultValue = "45% of --bit-clr-wrn", Description = "The selected match of the search." },
        new() { Name = "--bit-CodeEditor-search-current-match-border-color", DefaultValue = "--bit-clr-wrn", Description = "The outline around the selected match of the search." },
        new() { Name = "--bit-CodeEditor-error-color", DefaultValue = "--bit-clr-err", Description = "The wavy underline, the gutter marker and the tooltip edge of an error." },
        new() { Name = "--bit-CodeEditor-invalid-color", DefaultValue = "--bit-clr-err / --bit-clr-err-focus / --bit-clr-err-fg", Description = "The border and the focus ring of an invalid editor, and its error message." },
        new() { Name = "--bit-CodeEditor-warning-color", DefaultValue = "--bit-clr-wrn", Description = "The wavy underline, the gutter marker and the tooltip edge of a warning." },
        new() { Name = "--bit-CodeEditor-info-color", DefaultValue = "--bit-clr-inf", Description = "The wavy underline, the gutter marker and the tooltip edge of an info." },
        new() { Name = "--bit-CodeEditor-hint-color", DefaultValue = "--bit-clr-fg-ter", Description = "The dotted underline and the tooltip edge of a hint." },
        new() { Name = "--bit-CodeEditor-fold-marker-color", DefaultValue = "--bit-clr-fg-sec", Description = "The fold markers of the gutter." },
        new() { Name = "--bit-CodeEditor-fold-placeholder-background", DefaultValue = "12% of --bit-clr-fg-pri", Description = "The placeholder that stands for the lines of a fold." },
        new() { Name = "--bit-CodeEditor-keyword-color", DefaultValue = "--bit-clr-pri-fg", Description = "Keywords." },
        new() { Name = "--bit-CodeEditor-type-color", DefaultValue = "--bit-clr-suc-fg", Description = "Type names." },
        new() { Name = "--bit-CodeEditor-string-color", DefaultValue = "--bit-clr-swr-fg", Description = "String and character literals." },
        new() { Name = "--bit-CodeEditor-number-color", DefaultValue = "--bit-clr-sec-fg", Description = "Numeric literals." },
        new() { Name = "--bit-CodeEditor-comment-color", DefaultValue = "--bit-clr-fg-ter with 15% of --bit-clr-fg-pri", Description = "Comments." },
        new() { Name = "--bit-CodeEditor-function-color", DefaultValue = "--bit-clr-wrn-fg with 15% of --bit-clr-fg-pri", Description = "Function and command names." },
        new() { Name = "--bit-CodeEditor-operator-color", DefaultValue = "--bit-clr-fg-sec", Description = "Operators." },
        new() { Name = "--bit-CodeEditor-punctuation-color", DefaultValue = "--bit-clr-fg-sec", Description = "Punctuation." },
        new() { Name = "--bit-CodeEditor-property-color", DefaultValue = "--bit-clr-pri-fg", Description = "Keys and properties (JSON, YAML, CSS)." },
        new() { Name = "--bit-CodeEditor-tag-color", DefaultValue = "--bit-clr-err-fg", Description = "Markup tags." },
        new() { Name = "--bit-CodeEditor-attribute-color", DefaultValue = "--bit-clr-sec-fg", Description = "Markup attributes, annotations and link targets." },
        new() { Name = "--bit-CodeEditor-constant-color", DefaultValue = "--bit-clr-sec-fg", Description = "true, false, null and other constants." },
        new() { Name = "--bit-CodeEditor-inserted-color", DefaultValue = "--bit-clr-suc-fg", Description = "Lines a diff adds." },
        new() { Name = "--bit-CodeEditor-deleted-color", DefaultValue = "--bit-clr-err-fg", Description = "Lines a diff removes." },
        new() { Name = "--bit-CodeEditor-meta-color", DefaultValue = "--bit-clr-fg-ter with 15% of --bit-clr-fg-pri", Description = "Preprocessor lines, diff headers and code fences." },
        new() { Name = "--bit-CodeEditor-variable-color", DefaultValue = "--bit-CodeEditor-property-color", Description = "Variables written with a sigil ($name)." },
    ];



    private string? basicCode = """
        // A record, a list and a query.
        public record Person(string Name, int Age);

        var people = new List<Person> { new("Ada", 36), new("Alan", 41) };
        var names = people.Where(p => p.Age > 40).Select(p => p.Name);

        Console.WriteLine($"Found {names.Count()} people: {string.Join(", ", names)}");
        """;

    private record CodeSample(string Name, string Language, string Code);

    private static readonly CodeSample[] samples =
    [
        new("TypeScript", "typescript", "interface User {\n    id: number;\n    name: string;\n}\n\nexport async function load(id: number): Promise<User | null> {\n    const response = await fetch(`/api/users/${id}`);\n    return response.ok ? response.json() : null; // not found\n}"),
        new("JSON", "json", "{\n    \"name\": \"bit\",\n    \"version\": 10,\n    \"private\": true,\n    \"tags\": [\"blazor\", \"ui\"],\n    \"repository\": null\n}"),
        new("HTML", "html", "<!-- A card -->\n<article class=\"card\" data-id=\"7\">\n    <h2>Title &amp; more</h2>\n    <p>Some <b>text</b>.</p>\n</article>"),
        new("CSS", "css", ".card {\n    padding: 1rem 1.5rem;\n    border-radius: 8px;\n    color: var(--text, #333);\n}\n\n@media (min-width: 600px) {\n    .card { display: grid; }\n}"),
        new("SQL", "sql", "-- Orders of the last week\nSELECT o.id, c.name, SUM(i.price) AS total\nFROM orders o\nJOIN customers c ON c.id = o.customer_id\nWHERE o.created > NOW() - INTERVAL '7 days'\nGROUP BY o.id, c.name;"),
        new("PowerShell", "powershell", "# The ten largest files\nGet-ChildItem -Path $HOME -Recurse -File |\n    Sort-Object Length -Descending |\n    Select-Object -First 10 Name, Length"),
        new("YAML", "yaml", "# A workflow\nname: build\non: [push]\njobs:\n  build:\n    runs-on: ubuntu-latest\n    steps:\n      - uses: actions/checkout@v4\n      - run: dotnet build -c Release"),
        new("Markdown", "markdown", "# Notes\n\nSome **bold** text and `code`.\n\n- [x] Done\n- [ ] To do\n\n```csharp\nvar x = 1;\n```\n\nSee [the docs](https://bitplatform.dev)."),
        new("Diff", "diff", "--- a/app.cs\n+++ b/app.cs\n@@ -1,3 +1,3 @@\n var x = 1;\n-var y = 2;\n+var y = 3;\n var z = x + y;"),
    ];

    private string sampleLanguage = samples[0].Language;
    private string? sampleCode = samples[0].Code;

    private void PickSample(CodeSample sample)
    {
        sampleLanguage = sample.Language;
        sampleCode = sample.Code;
    }

    private readonly string wrapCode = "# Wrapping\n\nA long line of text that runs on past the edge of the editor, to show what WordWrap does with it: without it the line scrolls sideways, and with it the line breaks at the edge and keeps one line number.\n\nShort line.";

    private BitCodeEditor commandsEditor = default!;
    private string? commandsCode = "{\n    \"theme\": \"dark\",\n    \"fontSize\": 14\n}";

    private readonly string customCode = "2026-11-30 10:42:01 INFO  Server started on port 5000\n2026-11-30 10:42:07 WARN  Cache is cold\n2026-11-30 10:43:15 ERROR Request failed: \"timeout\" after 30s\n# A comment line";

    private readonly BitCodeEditorLanguage[] customLanguages =
    [
        new()
        {
            Name = "log",
            DisplayName = "Log",
            Keywords = ["INFO", "WARN", "ERROR"],
            LineComments = ["#"],
            StringDelimiters = "\"",
        }
    ];

    private readonly string lockedCode = "server:\n  port: 8080\n  host: localhost\nlogging: true";

    private readonly string indentCode = "public class Greeter\n{\n    public string Greet(string name)\n    {\n        return $\"Hello, {name}!\";\n    }\n}";

    private readonly string yamlCode = "services:\n  web:\n    image: nginx\n    ports:\n      - \"80:80\"";

    private readonly string tabsCode = "function sum(items) {\n\treturn items.reduce((a, b) => a + b, 0);\n}";

    private const string PeopleCode = "public record Person(string Name, int Age);\n\nvar people = new List<Person> { new(\"Ada\", 36), new(\"Alan\", 41) };\nforeach (var person in people)\n{\n    Console.WriteLine($\"{person.Name} is {person.Age}\");\n}";

    private readonly string searchCode = PeopleCode;

    private BitCodeEditor searchEditor = default!;
    private string? ownSearchCode = PeopleCode;
    private string? searchQuery = "person";
    private string? searchReplacement = "member";
    private bool searchMatchCase;
    private string? searchStatus;

    private async Task FindMatch(bool backwards)
    {
        var result = await searchEditor.FindAsync(searchQuery, new() { MatchCase = searchMatchCase }, backwards);
        searchStatus = SearchStatus(result);
    }

    private async Task ReplaceMatch()
    {
        var result = await searchEditor.ReplaceAsync(searchQuery, searchReplacement, new() { MatchCase = searchMatchCase });
        searchStatus = SearchStatus(result);
    }

    private async Task ReplaceAllMatches()
    {
        var count = await searchEditor.ReplaceAllAsync(searchQuery, searchReplacement, new() { MatchCase = searchMatchCase });
        searchStatus = $"{count} replaced";
    }

    private static string SearchStatus(BitCodeEditorSearchResult result)
        => result.InvalidPattern ? "Invalid expression" : result.HasMatches ? $"{result.Index} of {result.Count}" : "No results";

    private const string JsonCode = "{\n    \"name\": \"bit\",\n    \"homepage\": \"http://bitplatform.dev\",\n    \"version\": 10,\n    \"tags\": [\"blazor\", \"ui\",]\n}";

    private string? jsonCode = JsonCode;
    private List<BitCodeEditorDiagnostic> jsonDiagnostics = FindJsonProblems(JsonCode);

    private void CheckJson() => jsonDiagnostics = FindJsonProblems(jsonCode);

    // A link that is not https is a warning, and JSON that does not parse an error where the parser stopped.
    private static List<BitCodeEditorDiagnostic> FindJsonProblems(string? json)
    {
        var problems = new List<BitCodeEditorDiagnostic>();

        var lines = (json ?? "").Split('\n');
        for (var k = 0; k < lines.Length; k++)
        {
            var at = lines[k].IndexOf("\"http://", StringComparison.Ordinal);
            if (at < 0) continue;

            problems.Add(new()
            {
                Line = k + 1,
                Column = at + 2,
                EndColumn = at + 9,
                Severity = BitCodeEditorDiagnosticSeverity.Warning,
                Message = "Prefer https:// for links.",
            });
        }

        try
        {
            using var document = System.Text.Json.JsonDocument.Parse(json ?? "");
        }
        catch (System.Text.Json.JsonException exception) when (exception.LineNumber is not null)
        {
            problems.Add(new()
            {
                Line = (int)exception.LineNumber.Value + 1,
                Column = (int)(exception.BytePositionInLine ?? 0) + 1,
                Message = exception.Message.Split(" LineNumber:")[0],
                Code = "JSON",
            });
        }

        return problems;
    }

    private string? completionCode = "var message = \"Hello\";\nvar messageLength = message.Length;\n";
    private string? sqlCode = "SELECT o.total\nFROM orders o\nWHERE ";

    private static readonly Dictionary<string, string[]> sqlTables = new(StringComparer.OrdinalIgnoreCase)
    {
        ["customers"] = ["id", "name", "email", "created"],
        ["orders"] = ["id", "customer_id", "total", "created"],
        ["products"] = ["id", "name", "price"],
    };

    // The columns of a table after "table." (or its alias's, when it is one letter of it), else the tables and a few keywords.
    private Task<IEnumerable<BitCodeEditorCompletionItem>?> SuggestSql(BitCodeEditorCompletionContext context)
    {
        var text = context.Text;
        var start = context.Position - context.Word.Length;
        var owner = "";
        if (start > 0 && text[start - 1] == '.')
        {
            var s = start - 1;
            while (s > 0 && (char.IsLetterOrDigit(text[s - 1]) || text[s - 1] == '_')) s--;
            owner = text[s..(start - 1)];
        }

        var table = sqlTables.Keys.FirstOrDefault(t => string.Equals(t, owner, StringComparison.OrdinalIgnoreCase)
                                                    || (owner.Length == 1 && t.StartsWith(owner, StringComparison.OrdinalIgnoreCase)));
        IEnumerable<BitCodeEditorCompletionItem> items = owner.Length > 0
            ? table is null ? [] : sqlTables[table].Select(column => new BitCodeEditorCompletionItem
            {
                Label = column,
                Kind = BitCodeEditorCompletionKind.Field,
                Detail = table,
            })
            : sqlTables.Select(t => new BitCodeEditorCompletionItem
            {
                Label = t.Key,
                Kind = BitCodeEditorCompletionKind.Class,
                Detail = "table",
                Documentation = $"Columns: {string.Join(", ", t.Value)}",
            }).Concat(new[] { "SELECT", "FROM", "WHERE", "JOIN", "GROUP BY", "ORDER BY" }.Select(keyword => new BitCodeEditorCompletionItem
            {
                Label = keyword,
                Kind = BitCodeEditorCompletionKind.Keyword,
            }));

        return Task.FromResult<IEnumerable<BitCodeEditorCompletionItem>?>(items);
    }

    private BitCodeEditor foldingEditor = default!;
    private string? caretsCode = "var name = person.Name;\nvar email = person.Email;\nvar phone = person.Phone;\nvar city = person.City;";
    private string? keysCode = "var first = 1;\nvar second = 2;\nvar third = first + second;";
    private readonly BitCodeEditorKeyBinding[] keyBindings =
    [
        new() { Command = BitCodeEditorCommand.ToggleComment, Keys = "Ctrl+K" },
        new() { Command = BitCodeEditorCommand.MoveLinesUp, Keys = "Ctrl+Shift+K" },
        new() { Command = BitCodeEditorCommand.NextDiagnostic, Keys = null },
    ];
    private readonly BitCodeEditorDiagnostic[] keysDiagnostics =
    [
        new() { Line = 2, Column = 5, EndColumn = 11, Severity = BitCodeEditorDiagnosticSeverity.Warning, Message = "'second' could be a constant." },
    ];
    private string? largeCode = "// Load a large file with the button above.";

    private void LoadLargeFile()
    {
        largeCode = string.Join('\n', Enumerable.Range(1, 100_000).Select(i => $"var v{i} = {i};"));
    }
    private string? foldingCode ="public class Inventory\n{\n    private readonly List<Item> items = [];\n\n    public void Add(Item item)\n    {\n        if (item.Quantity <= 0)\n        {\n            throw new ArgumentException(\"Nothing to add.\");\n        }\n\n        items.Add(item);\n    }\n\n    public int Count() => items.Count;\n}";

    public class QueryModel
    {
        [Required(ErrorMessage = "Write a query to run.")]
        [RegularExpression(@"(?is)\s*select\b.*", ErrorMessage = "Only SELECT queries can run here.")]
        public string? Sql { get; set; }
    }

    private readonly QueryModel queryModel = new() { Sql = "DELETE FROM orders;" };
    private bool queryRan;

    private string? scriptCode = "while (true) {\n    poll();\n}";
    private string? scriptError;
    // Stands in for a server round trip that refuses the script.
    private void SaveScript() => scriptError = "The server refused the script: its loop never ends.";

    private readonly BitCodeEditorParams[] editorParams =
    [
        new() { LineNumbers = false, TabSize = 2, WordWrap = true }
    ];

    private readonly string paramsCode = "const total = items\n  .filter(item => item.price > 10)\n  .length;";

    private readonly string styleCode ="const total = items\n    .filter(item => item.price > 10)\n    .reduce((sum, item) => sum + item.price, 0); // a sum";

    private readonly string rtlCode = "var greeting = \"سلام\";\nConsole.WriteLine(greeting);";
}
