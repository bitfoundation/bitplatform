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
            Name = "InsertSpaces",
            Type = "bool",
            DefaultValue = "true",
            Description = "Whether a level of indentation is written as spaces (TabSize of them) rather than as a tab character.",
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
            Description = "The language the code is highlighted as, by its name or one of its aliases (csharp or cs, javascript or js, typescript or ts, json, html, xml or razor, css or scss, sql, bash or sh, powershell or ps1, yaml, markdown or md, diff), or one of Languages. Without one, or with a name no language has, the code is plain text.",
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
            Name = "ShowSearchPanel",
            Type = "bool",
            DefaultValue = "true",
            Description = "Whether Ctrl+F (Cmd+F on a Mac) opens the editor's own search panel, and Ctrl+H the same panel with its replace box. Turn it off to leave those keys to the browser and build a search of your own with FindAsync, ReplaceAsync and ReplaceAllAsync.",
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
                new() { Name = "SearchPanel", Type = "string?", DefaultValue = "null", Description = "Custom CSS classes/styles for the search panel, drawn over the top corner of the code while it is open." },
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

    private readonly string styleCode ="const total = items\n    .filter(item => item.price > 10)\n    .reduce((sum, item) => sum + item.price, 0); // a sum";

    private readonly string rtlCode = "var greeting = \"سلام\";\nConsole.WriteLine(greeting);";
}
