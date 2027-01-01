namespace Bit.BlazorUI.Demo.Client.Core.Pages.Components.Extras.DiffViewer;

public partial class BitDiffViewerDemo
{
    private const string BasicTexts = @"
private const string basicOriginal = ""The quick brown fox\njumps over\nthe lazy dog.\nThe end.\n"";
private const string basicModified = ""The quick red fox\njumps over\nthe lazy dog.\nThe very end.\nAnd a new line.\n"";";

    private const string CodeTexts = @"
private const string codeOriginal = """"""
    /* Greets the people
       of the world. */
    public class Greeter
    {
        public string Greet(string name)
        {
            return ""Hello, "" + name;
        }
    }

    """""";

private const string codeModified = """"""
    /* Greets the people
       of the world, by name. */
    public class Greeter
    {
        public string Greet(string name, bool shout = false)
        {
            var greeting = $""Hello, {name}!"";
            return shout ? greeting.ToUpperInvariant() : greeting;
        }
    }

    """""";";

    private readonly string example1RazorCode = @"
<BitDiffViewer Original=""@basicOriginal"" Modified=""@basicModified"" />";
    private readonly string example1CsharpCode = BasicTexts;

    private readonly string example2RazorCode = @"
<BitDiffViewer Original=""@codeOriginal"" Modified=""@codeModified"" Language=""csharp"" />";
    private readonly string example2CsharpCode = CodeTexts;

    private readonly string example3RazorCode = @"
<BitDiffViewer Original=""@codeOriginal"" Modified=""@codeModified"" Language=""csharp"" View=""BitDiffView.Inline"" />";
    private readonly string example3CsharpCode = CodeTexts;

    private readonly string example4RazorCode = @"
<BitDiffViewer Original=""@codeOriginal""
               Modified=""@codeModified""
               Language=""csharp""
               OriginalTitle=""a/Greeter.cs""
               ModifiedTitle=""b/Greeter.cs"" />";
    private readonly string example4CsharpCode = CodeTexts;

    private readonly string example5RazorCode = @"
<BitChoiceGroup @bind-Value=""whitespace"" Horizontal TItem=""BitChoiceGroupOption<BitDiffWhitespace>"" TValue=""BitDiffWhitespace"">
    <BitChoiceGroupOption Text=""Compare"" Value=""BitDiffWhitespace.Compare"" />
    <BitChoiceGroupOption Text=""IgnoreTrailing"" Value=""BitDiffWhitespace.IgnoreTrailing"" />
    <BitChoiceGroupOption Text=""IgnoreChanges"" Value=""BitDiffWhitespace.IgnoreChanges"" />
    <BitChoiceGroupOption Text=""IgnoreAll"" Value=""BitDiffWhitespace.IgnoreAll"" />
</BitChoiceGroup>
<BitCheckbox @bind-Value=""ignoreCase"" Label=""IgnoreCase"" />

<BitDiffViewer Original=""@spacingOriginal"" Modified=""@spacingModified"" Whitespace=""whitespace"" IgnoreCase=""ignoreCase"" />";
    private readonly string example5CsharpCode = @"
private const string spacingOriginal = ""if (ready)   {\n    Start();\n}\nreturn Done;\n"";
private const string spacingModified = ""if (ready) {\n\tStart();  \n}\nRETURN DONE;\n"";

private BitDiffWhitespace whitespace;
private bool ignoreCase;";

    private readonly string example6RazorCode = @"
<BitDiffViewer Original=""@basicOriginal"" Modified=""@basicModified"" LineNumbers=""false"" LineHeight=""26"" />";
    private readonly string example6CsharpCode = BasicTexts;

    private readonly string example7RazorCode = @"
<BitDiffViewer EmptyText=""Pick two versions to compare."" />

<BitDiffViewer Original=""@basicOriginal"" Modified=""@basicOriginal"" NoChangesText=""The two versions are the same."" />";
    private readonly string example7CsharpCode = BasicTexts;

    private readonly string example8RazorCode = @"
<BitDiffViewer Original=""@longOriginal"" Modified=""@longModified"" />";
    private readonly string example8CsharpCode = LongTexts;

    private readonly string example9RazorCode = @"
<BitDiffViewer Original=""@codeOriginal"" Modified=""@codeModified"" Language=""csharp"" OnChangesComputed=""r => summary = r"" />

<div>@(summary is null ? """" : $""{summary.Changes.Count} changes: +{summary.AddedLines} -{summary.RemovedLines}"")</div>";
    private readonly string example9CsharpCode = CodeTexts + @"

private BitDiffResult? summary;";

    private const string LongTexts = @"
private static readonly string longOriginal = string.Concat(Enumerable.Range(1, 10_000).Select(i => $""Line {i}: the quick brown fox jumps over the lazy dog, and then runs a long way off to the end of this rather long line.\n""));
private static readonly string longModified = longOriginal.Replace(""Line 120: the quick"", ""Line 120: the slow"")
                                                          .Replace(""Line 4000: "", ""Line 4000 (edited): "")
                                                          .Replace(""Line 9990: the quick brown fox"", ""Line 9990: a new line\nLine 9990: the quick brown fox"");";

    private readonly string example10RazorCode = @"
<BitButton Variant=""BitVariant.Outline"" OnClick=""() => navViewer.GoToPreviousChangeAsync()"">Previous change</BitButton>
<BitButton Variant=""BitVariant.Outline"" OnClick=""() => navViewer.GoToNextChangeAsync()"">Next change</BitButton>

<BitDiffViewer @ref=""navViewer"" Original=""@longOriginal"" Modified=""@longModified"" ShowSummary=""false"" />";
    private readonly string example10CsharpCode = LongTexts + @"

private BitDiffViewer navViewer = default!;";

    private readonly string example11RazorCode = @"
<BitCheckbox @bind-Value=""collapse"" Label=""CollapseUnchanged"" />

<BitDiffViewer Original=""@longOriginal"" Modified=""@longModified"" CollapseUnchanged=""collapse"" ContextLines=""2"" />";
    private readonly string example11CsharpCode = LongTexts + @"

private bool collapse = true;";

    private readonly string example12RazorCode = @"
<BitButton Variant=""BitVariant.Outline"" OnClick=""ResetTexts"">Reset the texts</BitButton>

<BitDiffViewer @bind-Original=""actionOriginal""
               @bind-Modified=""actionModified""
               Actions=""BitDiffActions.All""
               Language=""csharp"" />";
    private readonly string example12CsharpCode = CodeTexts + @"

private string? actionOriginal = codeOriginal;
private string? actionModified = codeModified;

private void ResetTexts()
{
    actionOriginal = codeOriginal;
    actionModified = codeModified;
}";

    private readonly string example13RazorCode = @"
<BitButton Variant=""BitVariant.Outline"" OnClick=""() => changeText = textViewer.GetChangeText(1)"">The modified lines of change 2</BitButton>
<BitButton Variant=""BitVariant.Outline"" OnClick=""() => changeText = textViewer.GetChangeText(1, original: true)"">Its original lines</BitButton>

<BitDiffViewer @ref=""textViewer"" Original=""@codeOriginal"" Modified=""@codeModified"" Language=""csharp"" />

<pre>@changeText</pre>";
    private readonly string example13CsharpCode = CodeTexts + @"

private BitDiffViewer textViewer = default!;
private string? changeText;";

    private readonly string example14RazorCode = @"
<BitCheckbox @bind-Value=""wordWrap"" Label=""WordWrap"" />

<BitDiffViewer Original=""@longOriginal"" Modified=""@longModified"" WordWrap=""wordWrap"" />";
    private readonly string example14CsharpCode = LongTexts + @"

private bool wordWrap = true;";

    private readonly string example15RazorCode = @"
<BitDiffViewer Original=""@scrambledOriginal"" Modified=""@scrambledModified"" MaxCost=""2000"" />

<BitDiffViewer Original=""@codeOriginal"" Modified=""@codeModified"" Language=""csharp"" MaxHighlightLength=""100"" />";
    private readonly string example15CsharpCode = CodeTexts + @"

// 200 lines, each one of five, in two orders: too different to compare in full within a MaxCost of 2,000.
private static readonly string scrambledOriginal = string.Concat(Enumerable.Range(0, 200).Select(i => $""item {i % 5}\n""));
private static readonly string scrambledModified = string.Concat(Enumerable.Range(0, 200).Select(i => $""item {(i * 3 + 1) % 5}\n""));";

    private readonly string example16RazorCode = @"
<BitParams Parameters=""viewerParams"">
    <BitDiffViewer Original=""@basicOriginal"" Modified=""@basicModified"" />
    <br />
    <BitDiffViewer Original=""@basicOriginal"" Modified=""@basicModified"" View=""BitDiffView.SideBySide"" />
</BitParams>";
    private readonly string example16CsharpCode = BasicTexts + @"

private readonly BitDiffViewerParams[] viewerParams =
[
    new() { View = BitDiffView.Inline, ShowSummary = false }
];";

    private readonly string example17RazorCode = @"
<style>
    .custom-header {
        text-transform: uppercase;
        letter-spacing: 0.05em;
    }

    .custom-text {
        font-style: italic;
    }
</style>

<BitDiffViewer Original=""@basicOriginal""
               Modified=""@basicModified""
               Style=""--bit-DiffViewer-added-background: rgb(0 120 212 / 0.14); --bit-DiffViewer-added-word-background: rgb(0 120 212 / 0.32); --bit-DiffViewer-added-marker-color: var(--bit-clr-pri);"" />

<BitDiffViewer Original=""@basicOriginal""
               Modified=""@basicModified""
               OriginalTitle=""before""
               ModifiedTitle=""after""
               Classes=""@(new() { Header = ""custom-header"", Text = ""custom-text"" })"" />";
    private readonly string example17CsharpCode = BasicTexts;

    private readonly string example18RazorCode = @"
<div dir=""rtl"">
    <BitDiffViewer Original=""@rtlOriginal"" Modified=""@rtlModified"" OriginalTitle=""نسخه قبلی"" ModifiedTitle=""نسخه جدید"" Dir=""BitDir.Rtl"" />
</div>";
    private readonly string example18CsharpCode = @"
private const string rtlOriginal = ""سلام دنیا\nخط دوم\n"";
private const string rtlModified = ""سلام دنیای زیبا\nخط دوم\nخط سوم\n"";";
}