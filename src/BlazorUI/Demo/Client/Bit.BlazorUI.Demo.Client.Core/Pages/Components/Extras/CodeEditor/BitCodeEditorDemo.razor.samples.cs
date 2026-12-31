namespace Bit.BlazorUI.Demo.Client.Core.Pages.Components.Extras.CodeEditor;

public partial class BitCodeEditorDemo
{
    private readonly string example1RazorCode = @"
<BitCodeEditor @bind-Value=""basicCode"" Language=""csharp"" />
<div>Characters: @(basicCode?.Length ?? 0)</div>";
    private readonly string example1CsharpCode = @"
private string? basicCode = """"""
    // A record, a list and a query.
    public record Person(string Name, int Age);

    var people = new List<Person> { new(""Ada"", 36), new(""Alan"", 41) };
    var names = people.Where(p => p.Age > 40).Select(p => p.Name);

    Console.WriteLine($""Found {names.Count()} people: {string.Join("", "", names)}"");
    """""";";

    private readonly string example2RazorCode = @"
@foreach (var sample in samples)
{
    <BitButton Variant=""@(sample.Language == sampleLanguage ? BitVariant.Fill : BitVariant.Outline)""
               OnClick=""() => PickSample(sample)"">@sample.Name</BitButton>
}

<BitCodeEditor @bind-Value=""sampleCode"" Language=""@sampleLanguage"" />";
    private readonly string example2CsharpCode = @"
private record CodeSample(string Name, string Language, string Code);

private static readonly CodeSample[] samples =
[
    new(""TypeScript"", ""typescript"", ""interface User {\n    id: number;\n    name: string;\n}\n\nexport async function load(id: number): Promise<User | null> {\n    const response = await fetch(`/api/users/${id}`);\n    return response.ok ? response.json() : null; // not found\n}""),
    new(""JSON"", ""json"", ""{\n    \""name\"": \""bit\"",\n    \""version\"": 10,\n    \""private\"": true,\n    \""tags\"": [\""blazor\"", \""ui\""],\n    \""repository\"": null\n}""),
    new(""HTML"", ""html"", ""<!-- A card -->\n<article class=\""card\"" data-id=\""7\"">\n    <h2>Title &amp; more</h2>\n    <p>Some <b>text</b>.</p>\n</article>""),
    new(""CSS"", ""css"", "".card {\n    padding: 1rem 1.5rem;\n    border-radius: 8px;\n    color: var(--text, #333);\n}\n\n@media (min-width: 600px) {\n    .card { display: grid; }\n}""),
    new(""SQL"", ""sql"", ""-- Orders of the last week\nSELECT o.id, c.name, SUM(i.price) AS total\nFROM orders o\nJOIN customers c ON c.id = o.customer_id\nWHERE o.created > NOW() - INTERVAL '7 days'\nGROUP BY o.id, c.name;""),
    new(""PowerShell"", ""powershell"", ""# The ten largest files\nGet-ChildItem -Path $HOME -Recurse -File |\n    Sort-Object Length -Descending |\n    Select-Object -First 10 Name, Length""),
    new(""YAML"", ""yaml"", ""# A workflow\nname: build\non: [push]\njobs:\n  build:\n    runs-on: ubuntu-latest\n    steps:\n      - uses: actions/checkout@v4\n      - run: dotnet build -c Release""),
    new(""Markdown"", ""markdown"", ""# Notes\n\nSome **bold** text and `code`.\n\n- [x] Done\n- [ ] To do\n\n```csharp\nvar x = 1;\n```\n\nSee [the docs](https://bitplatform.dev).""),
    new(""Diff"", ""diff"", ""--- a/app.cs\n+++ b/app.cs\n@@ -1,3 +1,3 @@\n var x = 1;\n-var y = 2;\n+var y = 3;\n var z = x + y;""),
];

private string sampleLanguage = samples[0].Language;
private string? sampleCode = samples[0].Code;

private void PickSample(CodeSample sample)
{
    sampleLanguage = sample.Language;
    sampleCode = sample.Code;
}";

    private readonly string example3RazorCode = @"
<BitCodeEditor Label=""Query"" Language=""sql"" Placeholder=""SELECT * FROM ..."" />";

    private readonly string example4RazorCode = @"
<BitCodeEditor Value=""@wrapCode"" Language=""markdown"" LineNumbers=""false"" />
<BitCodeEditor Value=""@wrapCode"" Language=""markdown"" WordWrap />";
    private readonly string example4CsharpCode = @"
private readonly string wrapCode = ""# Wrapping\n\nA long line of text that runs on past the edge of the editor, to show what WordWrap does with it: without it the line scrolls sideways, and with it the line breaks at the edge and keeps one line number.\n\nShort line."";";

    private readonly string example5RazorCode = @"
<BitButton OnClick=""() => commandsEditor.UndoAsync()"" Disabled=""@(commandsEditor?.CanUndo is not true)"" Variant=""BitVariant.Outline"">Undo</BitButton>
<BitButton OnClick=""() => commandsEditor.RedoAsync()"" Disabled=""@(commandsEditor?.CanRedo is not true)"" Variant=""BitVariant.Outline"">Redo</BitButton>

<BitCodeEditor @ref=""commandsEditor"" @bind-Value=""commandsCode"" Language=""json"" />";
    private readonly string example5CsharpCode = @"
private BitCodeEditor commandsEditor = default!;
private string? commandsCode = ""{\n    \""theme\"": \""dark\"",\n    \""fontSize\"": 14\n}"";";

    private readonly string example6RazorCode = @"
<BitCodeEditor Value=""@customCode"" Language=""log"" Languages=""customLanguages"" />";
    private readonly string example6CsharpCode = @"
private readonly string customCode = ""2026-11-30 10:42:01 INFO  Server started on port 5000\n2026-11-30 10:42:07 WARN  Cache is cold\n2026-11-30 10:43:15 ERROR Request failed: \""timeout\"" after 30s\n# A comment line"";

private readonly BitCodeEditorLanguage[] customLanguages =
[
    new()
    {
        Name = ""log"",
        DisplayName = ""Log"",
        Keywords = [""INFO"", ""WARN"", ""ERROR""],
        LineComments = [""#""],
        StringDelimiters = ""\"""",
    }
];";

    private readonly string example7RazorCode = @"
<BitCodeEditor Value=""@lockedCode"" Language=""yaml"" ReadOnly />
<BitCodeEditor Value=""@lockedCode"" Language=""yaml"" Disabled />";
    private readonly string example7CsharpCode = @"
private readonly string lockedCode = ""server:\n  port: 8080\n  host: localhost\nlogging: true"";";

    private readonly string example8RazorCode = @"
<BitCodeEditor Value=""@indentCode"" Language=""csharp"" />
<BitCodeEditor Value=""@yamlCode"" Language=""yaml"" TabSize=""2"" />
<BitCodeEditor Value=""@tabsCode"" Language=""javascript"" InsertSpaces=""false"" TabIndents=""false"" AutoClosePairs=""false"" />";
    private readonly string example8CsharpCode = @"
private readonly string indentCode = ""public class Greeter\n{\n    public string Greet(string name)\n    {\n        return $\""Hello, {name}!\"";\n    }\n}"";

private readonly string yamlCode = ""services:\n  web:\n    image: nginx\n    ports:\n      - \""80:80\"""";

private readonly string tabsCode = ""function sum(items) {\n\treturn items.reduce((a, b) => a + b, 0);\n}"";";

    private readonly string example9RazorCode = @"
<BitCodeEditor Value=""@searchCode"" Language=""csharp"" />

<BitTextField @bind-Value=""searchQuery"" Placeholder=""Find"" />
<BitTextField @bind-Value=""searchReplacement"" Placeholder=""Replace with"" />
<BitCheckbox @bind-Value=""searchMatchCase"" Label=""Match case"" />

<BitButton Variant=""BitVariant.Outline"" OnClick=""() => FindMatch(backwards: true)"">Previous</BitButton>
<BitButton Variant=""BitVariant.Outline"" OnClick=""() => FindMatch(backwards: false)"">Next</BitButton>
<BitButton Variant=""BitVariant.Outline"" OnClick=""ReplaceMatch"">Replace</BitButton>
<BitButton Variant=""BitVariant.Outline"" OnClick=""ReplaceAllMatches"">Replace all</BitButton>
<span>@searchStatus</span>

<BitCodeEditor @ref=""searchEditor"" @bind-Value=""ownSearchCode"" Language=""csharp"" ShowSearchPanel=""false"" />";
    private readonly string example9CsharpCode = @"
private readonly string searchCode = ""public record Person(string Name, int Age);\n\nvar people = new List<Person> { new(\""Ada\"", 36), new(\""Alan\"", 41) };\nforeach (var person in people)\n{\n    Console.WriteLine($\""{person.Name} is {person.Age}\"");\n}"";

private BitCodeEditor searchEditor = default!;
private string? ownSearchCode = ""public record Person(string Name, int Age);\n\nvar people = new List<Person> { new(\""Ada\"", 36), new(\""Alan\"", 41) };\nforeach (var person in people)\n{\n    Console.WriteLine($\""{person.Name} is {person.Age}\"");\n}"";
private string? searchQuery = ""person"";
private string? searchReplacement = ""member"";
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
    searchStatus = $""{count} replaced"";
}

private static string SearchStatus(BitCodeEditorSearchResult result)
    => result.InvalidPattern ? ""Invalid expression"" : result.HasMatches ? $""{result.Index} of {result.Count}"" : ""No results"";";

    private readonly string example10RazorCode = @"
<BitCodeEditor @bind-Value=""jsonCode"" @bind-Value:after=""CheckJson"" Language=""json"" Diagnostics=""jsonDiagnostics"" />
@if (jsonDiagnostics.Count == 0)
{
    <div>No problems.</div>
}
@foreach (var problem in jsonDiagnostics)
{
    <div>Line @problem.Line, column @problem.Column: @problem.Message</div>
}";
    private readonly string example10CsharpCode = @"
private const string JsonCode = ""{\n    \""name\"": \""bit\"",\n    \""homepage\"": \""http://bitplatform.dev\"",\n    \""version\"": 10,\n    \""tags\"": [\""blazor\"", \""ui\"",]\n}"";

private string? jsonCode = JsonCode;
private List<BitCodeEditorDiagnostic> jsonDiagnostics = FindJsonProblems(JsonCode);

private void CheckJson() => jsonDiagnostics = FindJsonProblems(jsonCode);

// A link that is not https is a warning, and JSON that does not parse an error where the parser stopped.
private static List<BitCodeEditorDiagnostic> FindJsonProblems(string? json)
{
    var problems = new List<BitCodeEditorDiagnostic>();

    var lines = (json ?? """").Split('\n');
    for (var k = 0; k < lines.Length; k++)
    {
        var at = lines[k].IndexOf(""\""http://"", StringComparison.Ordinal);
        if (at < 0) continue;

        problems.Add(new()
        {
            Line = k + 1,
            Column = at + 2,
            EndColumn = at + 9,
            Severity = BitCodeEditorDiagnosticSeverity.Warning,
            Message = ""Prefer https:// for links."",
        });
    }

    try
    {
        using var document = System.Text.Json.JsonDocument.Parse(json ?? """");
    }
    catch (System.Text.Json.JsonException exception) when (exception.LineNumber is not null)
    {
        problems.Add(new()
        {
            Line = (int)exception.LineNumber.Value + 1,
            Column = (int)(exception.BytePositionInLine ?? 0) + 1,
            Message = exception.Message.Split("" LineNumber:"")[0],
            Code = ""JSON"",
        });
    }

    return problems;
}";

    private readonly string example11RazorCode = @"
<BitCodeEditor @bind-Value=""completionCode"" Language=""csharp"" />
<BitCodeEditor @bind-Value=""sqlCode"" Language=""sql"" CompletionProvider=""SuggestSql"" CompletionTriggers=""."" />";
    private readonly string example11CsharpCode = @"
private string? completionCode = ""var message = \""Hello\"";\nvar messageLength = message.Length;\n"";
private string? sqlCode = ""SELECT o.total\nFROM orders o\nWHERE "";

private static readonly Dictionary<string, string[]> sqlTables = new(StringComparer.OrdinalIgnoreCase)
{
    [""customers""] = [""id"", ""name"", ""email"", ""created""],
    [""orders""] = [""id"", ""customer_id"", ""total"", ""created""],
    [""products""] = [""id"", ""name"", ""price""],
};

// The columns of a table after ""table."" (or its alias's, when it is one letter of it), else the tables and a few keywords.
private Task<IEnumerable<BitCodeEditorCompletionItem>?> SuggestSql(BitCodeEditorCompletionContext context)
{
    var text = context.Text;
    var start = context.Position - context.Word.Length;
    var owner = """";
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
            Detail = ""table"",
            Documentation = $""Columns: {string.Join("", "", t.Value)}"",
        }).Concat(new[] { ""SELECT"", ""FROM"", ""WHERE"", ""JOIN"", ""GROUP BY"", ""ORDER BY"" }.Select(keyword => new BitCodeEditorCompletionItem
        {
            Label = keyword,
            Kind = BitCodeEditorCompletionKind.Keyword,
        }));

    return Task.FromResult<IEnumerable<BitCodeEditorCompletionItem>?>(items);
}";

    private readonly string example12RazorCode = @"
<BitButton Variant=""BitVariant.Outline"" OnClick=""() => foldingEditor.FoldAllAsync()"">Fold all</BitButton>
<BitButton Variant=""BitVariant.Outline"" OnClick=""() => foldingEditor.UnfoldAllAsync()"">Unfold all</BitButton>

<BitCodeEditor @ref=""foldingEditor"" @bind-Value=""foldingCode"" Language=""csharp"" />";
    private readonly string example12CsharpCode = @"
private BitCodeEditor foldingEditor = default!;
private string? foldingCode = ""public class Inventory\n{\n    private readonly List<Item> items = [];\n\n    public void Add(Item item)\n    {\n        if (item.Quantity <= 0)\n        {\n            throw new ArgumentException(\""Nothing to add.\"");\n        }\n\n        items.Add(item);\n    }\n\n    public int Count() => items.Count;\n}"";";

    private readonly string example13RazorCode = @"
<BitCodeEditor @bind-Value=""caretsCode"" Language=""csharp"" />";
    private readonly string example13CsharpCode = @"
private string? caretsCode = ""var name = person.Name;\nvar email = person.Email;\nvar phone = person.Phone;\nvar city = person.City;"";";

    private readonly string example14RazorCode = @"
<BitCodeEditor @bind-Value=""keysCode"" Language=""csharp"" KeyBindings=""keyBindings"" Diagnostics=""keysDiagnostics"" />";
    private readonly string example14CsharpCode = @"
private string? keysCode = ""var first = 1;\nvar second = 2;\nvar third = first + second;"";

private readonly BitCodeEditorKeyBinding[] keyBindings =
[
    new() { Command = BitCodeEditorCommand.ToggleComment, Keys = ""Ctrl+K"" },
    new() { Command = BitCodeEditorCommand.MoveLinesUp, Keys = ""Ctrl+Shift+K"" },
    new() { Command = BitCodeEditorCommand.NextDiagnostic, Keys = null },
];

private readonly BitCodeEditorDiagnostic[] keysDiagnostics =
[
    new() { Line = 2, Column = 5, EndColumn = 11, Severity = BitCodeEditorDiagnosticSeverity.Warning, Message = ""'second' could be a constant."" },
];";

    private readonly string example15RazorCode = @"
<BitButton Variant=""BitVariant.Outline"" OnClick=""LoadLargeFile"">Load 100,000 lines</BitButton>

<BitCodeEditor @bind-Value=""largeCode"" Language=""csharp"" />";
    private readonly string example15CsharpCode = @"
private string? largeCode = ""// Load a large file with the button above."";

private void LoadLargeFile()
{
    largeCode = string.Join('\n', Enumerable.Range(1, 100_000).Select(i => $""var v{i} = {i};""));
}";

    private readonly string example16RazorCode = @"
<EditForm Model=""queryModel"" OnValidSubmit=""() => queryRan = true"" OnInvalidSubmit=""() => queryRan = false"" novalidate>
    <DataAnnotationsValidator />
    <BitCodeEditor @bind-Value=""queryModel.Sql"" Label=""Query"" Language=""sql"" Required ShowValidationMessage />
    <BitButton ButtonType=""BitButtonType.Submit"">Run</BitButton>
    @if (queryRan)
    {
        <div>The query ran.</div>
    }
</EditForm>

<BitCodeEditor @bind-Value=""scriptCode"" @bind-Value:after=""() => scriptError = null""
               Label=""Script"" Language=""javascript"" ErrorMessage=""@scriptError"" />
<BitButton Variant=""BitVariant.Outline"" OnClick=""SaveScript"">Save script</BitButton>";
    private readonly string example16CsharpCode = @"
public class QueryModel
{
    [Required(ErrorMessage = ""Write a query to run."")]
    [RegularExpression(@""(?is)\s*select\b.*"", ErrorMessage = ""Only SELECT queries can run here."")]
    public string? Sql { get; set; }
}

private readonly QueryModel queryModel = new() { Sql = ""DELETE FROM orders;"" };
private bool queryRan;

private string? scriptCode = ""while (true) {\n    poll();\n}"";
private string? scriptError;

// Stands in for a server round trip that refuses the script.
private void SaveScript() => scriptError = ""The server refused the script: its loop never ends."";";

    private readonly string example17RazorCode = @"
<BitParams Parameters=""editorParams"">
    <BitCodeEditor Value=""@paramsCode"" Language=""javascript"" />
    <BitCodeEditor Value=""@paramsCode"" Language=""javascript"" LineNumbers />
</BitParams>";
    private readonly string example17CsharpCode = @"
private readonly BitCodeEditorParams[] editorParams =
[
    new() { LineNumbers = false, TabSize = 2, WordWrap = true }
];

private readonly string paramsCode = ""const total = items\n  .filter(item => item.price > 10)\n  .length;"";";

    private readonly string example18RazorCode = @"
<style>
    .custom-editor {
        --bit-CodeEditor-height: 8rem;
        --bit-CodeEditor-border-radius: 0;
        --bit-CodeEditor-background: #1e1e2e;
        --bit-CodeEditor-color: #cdd6f4;
        --bit-CodeEditor-caret-color: #f5e0dc;
        --bit-CodeEditor-keyword-color: #cba6f7;
        --bit-CodeEditor-string-color: #a6e3a1;
        --bit-CodeEditor-number-color: #fab387;
        --bit-CodeEditor-comment-color: #9399b2;
        --bit-CodeEditor-function-color: #89b4fa;
        --bit-CodeEditor-punctuation-color: #bac2de;
        --bit-CodeEditor-operator-color: #89dceb;
        --bit-CodeEditor-constant-color: #fab387;
        --bit-CodeEditor-current-line-background: rgb(255 255 255 / 6%);
    }

    .custom-gutter {
        --bit-CodeEditor-line-number-color: #7f849c;
        --bit-CodeEditor-current-line-number-color: #cdd6f4;
        background: #181825;
    }
</style>

<BitCodeEditor Value=""@styleCode"" Language=""javascript""
               Style=""--bit-CodeEditor-height: 8rem; --bit-CodeEditor-keyword-color: #c026d3; --bit-CodeEditor-font-size: 0.9375rem;"" />
<BitCodeEditor Value=""@styleCode"" Language=""javascript""
               Class=""custom-editor""
               Classes=""@(new() { Gutter = ""custom-gutter"" })"" />";
    private readonly string example18CsharpCode = @"
private readonly string styleCode = ""const total = items\n    .filter(item => item.price > 10)\n    .reduce((sum, item) => sum + item.price, 0); // a sum"";";

    private readonly string example19RazorCode = @"
<div dir=""rtl"">
    <BitCodeEditor Dir=""BitDir.Rtl"" Label=""کد"" Value=""@rtlCode"" Language=""csharp"" />
</div>";
    private readonly string example19CsharpCode = @"
private readonly string rtlCode = ""var greeting = \""سلام\"";\nConsole.WriteLine(greeting);"";";
}
