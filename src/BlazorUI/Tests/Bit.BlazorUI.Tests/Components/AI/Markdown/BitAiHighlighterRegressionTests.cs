using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.AI.Markdown;

[TestClass]
public class BitAiHighlighterRegressionTests
{
    [TestMethod]
    public void TripleQuotedStringsAreOneToken()
    {
        const string code = "def f():\n    \"\"\"It's done.\n    Really.\"\"\"\n    return 1";
        var tokens = BitAiSyntaxHighlighter.Highlight(code, "python");

        Assert.Contains(t => t.Kind is BitAiTokenKind.String && t.Slice(code).ToString() == "\"\"\"It's done.\n    Really.\"\"\"", tokens);
        Assert.Contains(t => t.Kind is BitAiTokenKind.Keyword && t.Slice(code).ToString() == "return", tokens);
    }

    [TestMethod]
    public void AnIndexerIsNotAnAttribute()
    {
        const string code = "[Fact]\nvar x = items[index];";
        var tokens = BitAiSyntaxHighlighter.Highlight(code, "csharp");

        // The bracket of an attribute is punctuation and its name the attribute, as the editor draws them.
        Assert.Contains(t => t.Kind is BitAiTokenKind.Attribute && t.Slice(code).ToString() == "Fact", tokens);
        Assert.DoesNotContain(t => t.Kind is BitAiTokenKind.Attribute && t.Slice(code).ToString() == "index", tokens);
    }

    [TestMethod]
    public void RustLifetimesAndLabelsAreNotStrings()
    {
        const string code = "fn longest<'a>(x: &'a str) -> &'static str {\n    let c = 'a';\n    let n = '\\n';\n    'outer: loop { break 'outer; }\n}";
        var tokens = BitAiSyntaxHighlighter.Highlight(code, "rust");
        string[] Texts(BitAiTokenKind kind) => tokens.Where(t => t.Kind == kind).Select(t => t.Slice(code).ToString()).ToArray();

        CollectionAssert.AreEqual(new[] { "'a", "'a", "'static", "'outer", "'outer" }, Texts(BitAiTokenKind.Label).ToArray());
        Assert.DoesNotContain(t => t.StartsWith('\''), Texts(BitAiTokenKind.Type));
        CollectionAssert.AreEqual(new[] { "'a'", "'\\n'" }, Texts(BitAiTokenKind.String).ToArray());
        Assert.Contains("str", Texts(BitAiTokenKind.Type));
        Assert.Contains("loop", Texts(BitAiTokenKind.Keyword));
    }

    [TestMethod]
    public void RustAttributesAreAttributes()
    {
        const string code = "#![allow(dead_code)]\n#[derive(Debug, Clone)]\nstruct S;\n#[tokio::main]\nasync fn main() {}";
        var tokens = BitAiSyntaxHighlighter.Highlight(code, "rust");

        // The hash (and bang) are the attribute's, the bracket punctuation, the name - a path being one - the attribute.
        CollectionAssert.AreEqual(
            new[] { "#!", "allow", "#", "derive", "#", "tokio::main" },
            tokens.Where(t => t.Kind is BitAiTokenKind.Attribute).Select(t => t.Slice(code).ToString()).ToArray());
        Assert.Contains(t => t.Kind is BitAiTokenKind.Type && t.Slice(code).ToString() == "Debug", tokens);
    }

    [TestMethod]
    [DataRow("css", ".a { background: url(https://x.dev/a.png); color: red; }", "https://x.dev/a.png")]
    [DataRow("css", ".a { background: URL(//cdn.x.dev/a.png) }", "//cdn.x.dev/a.png")]
    [DataRow("scss", ".a { b: url(\"a).png\"); }", "\"a).png\"")]
    [DataRow("css", ".a { b: url(data:image/png;base64,iVBOR//8=) }", "data:image/png;base64,iVBOR//8=")]
    public void ACssUrlIsOneStringEvenWithSlashes(string language, string code, string argument)
    {
        var tokens = BitAiSyntaxHighlighter.Highlight(code, language);

        Assert.DoesNotContain(t => t.Kind is BitAiTokenKind.Comment, tokens);
        Assert.Contains(t => t.Kind is BitAiTokenKind.String && t.Slice(code).ToString() == argument, tokens);
        Assert.Contains(t => t.Kind is BitAiTokenKind.Function && t.Slice(code).ToString().Equals("url", StringComparison.OrdinalIgnoreCase), tokens);
    }

    [TestMethod]
    public void ScssLineCommentsStillWorkAroundUrls()
    {
        const string code = "// header\n.a { background: url(https://x.dev/a.png); } // trailing\n.b { color: red; }";
        var tokens = BitAiSyntaxHighlighter.Highlight(code, "scss");

        CollectionAssert.AreEqual(new[] { "// header", "// trailing" }, tokens.Where(t => t.Kind is BitAiTokenKind.Comment).Select(t => t.Slice(code).ToString()).ToArray());
        Assert.Contains(t => t.Kind is BitAiTokenKind.Property && t.Slice(code).ToString() == "color", tokens);
    }

    [TestMethod]
    public void AnUnclosedUrlStillStreamsAsAString()
    {
        const string code = ".a { background: url(https://x.dev/a";
        var tokens = BitAiSyntaxHighlighter.Highlight(code, "css");

        Assert.DoesNotContain(t => t.Kind is BitAiTokenKind.Comment, tokens);
        Assert.AreEqual(BitAiTokenKind.String, tokens[^1].Kind);
        Assert.AreEqual(code.Length, tokens[^1].Start + tokens[^1].Length);
    }

    [TestMethod]
    public void AnUnclosedCSharpStringEndsAtItsLine()
    {
        const string code = "var s = \"abc\nvar t = @\"a\nb\";\nint n = 1;";
        var tokens = BitAiSyntaxHighlighter.Highlight(code, "csharp");
        string[] Texts(BitAiTokenKind kind) => tokens.Where(t => t.Kind == kind).Select(t => t.Slice(code).ToString()).ToArray();

        // A plain string does not run over its line; a verbatim one does.
        CollectionAssert.AreEqual(new[] { "\"abc", "@\"a\nb\"" }, Texts(BitAiTokenKind.String));
        CollectionAssert.AreEqual(new[] { "var", "var", "int" }, Texts(BitAiTokenKind.Type));
    }

    [TestMethod]
    [DataRow("sql", "SELECT '''' AS quote, name FROM users WHERE id = 1")]
    [DataRow("powershell", "$q = '''' + $name")]
    [DataRow("yaml", "quote: '''' # one apostrophe")]
    public void ADoubledQuoteIsNoTripleQuotedString(string language, string code)
    {
        var tokens = BitAiSyntaxHighlighter.Highlight(code, language);

        // '''' is a string holding one quote, written as two strings: what follows it is not one.
        CollectionAssert.AreEqual(new[] { "''", "''" }, tokens.Where(t => t.Kind is BitAiTokenKind.String).Select(t => t.Slice(code).ToString()).ToArray());
    }

    [TestMethod]
    public void ALanguageWrittenFromScratchStillReadsTripleQuotes()
    {
        const string code = "x = '''a\nb'''";
        BitAiLanguageRegistry.Register(new BitAiLanguageDefinition("regression-triple"));
        var tokens = BitAiSyntaxHighlighter.Highlight(code, "regression-triple");

        Assert.Contains(t => t.Kind is BitAiTokenKind.String && t.Slice(code).ToString() == "'''a\nb'''", tokens);
    }

    [TestMethod]
    public void PowerShellTypeNamesAreTypes()
    {
        const string code = "function f {\n    param([string]$Name, [Int]$Count)\n    $d = [hashtable]@{}\n}";
        var tokens = BitAiSyntaxHighlighter.Highlight(code, "powershell");

        CollectionAssert.AreEqual(
            new[] { "string", "Int", "hashtable" },
            tokens.Where(t => t.Kind is BitAiTokenKind.Type).Select(t => t.Slice(code).ToString()).ToArray());
    }

    [TestMethod]
    public void ReplacingALanguageAlsoReplacesItUnderItsAliases()
    {
        var original = new BitAiLanguageDefinition("regression-lang") { Aliases = ["regression-alias"] };
        var replacement = new BitAiLanguageDefinition("regression-lang");

        BitAiLanguageRegistry.Register(original);
        BitAiLanguageRegistry.Register(replacement);

        Assert.AreSame(replacement, BitAiLanguageRegistry.Find("regression-alias"));
        Assert.AreSame(replacement, Assert.ContainsSingle(l => l.Id == "regression-lang", BitAiLanguageRegistry.All));
    }

    [TestMethod]
    public void RegisteringADefinitionAgainReadsTheWordsItHoldsNow()
    {
        // A case-insensitive language reads its words through a copy of the app's set, which is what goes stale.
        var keywords = new HashSet<string>(StringComparer.Ordinal) { "alpha" };
        var language = new BitAiLanguageDefinition("regression-rereg") { Keywords = keywords, IgnoreCase = true };
        const string code = "alpha beta";

        BitAiLanguageRegistry.Register(language);
        Assert.DoesNotContain(t => t.Slice(code).ToString() == "beta", BitAiSyntaxHighlighter.Highlight(code, "regression-rereg"));

        keywords.Add("beta");
        BitAiLanguageRegistry.Register(language);

        Assert.Contains(t => t.Kind is BitAiTokenKind.Keyword && t.Slice(code).ToString() == "beta", BitAiSyntaxHighlighter.Highlight(code, "regression-rereg"));
    }

    [TestMethod]
    public void APercentIsAUnitOfCssAndTheRemainderElsewhere()
    {
        const string csharp = "var r = 10%2;";
        var tokens = BitAiSyntaxHighlighter.Highlight(csharp, "csharp");

        CollectionAssert.AreEqual(new[] { "10", "2" }, Texts(tokens, csharp, BitAiTokenKind.Number));
        Assert.Contains("%", Texts(tokens, csharp, BitAiTokenKind.Operator));

        const string css = ".a { width: 50%; }";
        Assert.Contains("50%", Texts(BitAiSyntaxHighlighter.Highlight(css, "css"), css, BitAiTokenKind.Number));
    }

    [TestMethod]
    public void ALetterOutsideTheBasicPlaneIsPartOfItsWord()
    {
        const string code = "var \U00010400bc = Run\U00010400(1);";
        var tokens = BitAiSyntaxHighlighter.Highlight(code, "csharp");

        Assert.Contains("Run\U00010400", Texts(tokens, code, BitAiTokenKind.Function));
        Assert.DoesNotContain("bc", Texts(tokens, code, BitAiTokenKind.Type));
        Assert.IsTrue(tokens.All(t => char.IsLowSurrogate(code[t.Start]) is false));
    }

    [TestMethod]
    public void AStringRightAfterAnOperatorKeepsItsPrefix()
    {
        const string compact = "x=@\"C:\\\";y";
        const string spaced = "x = @\"C:\\\"; y";

        Assert.Contains("@\"C:\\\"", Texts(BitAiSyntaxHighlighter.Highlight(compact, "csharp"), compact, BitAiTokenKind.String));
        Assert.Contains("=", Texts(BitAiSyntaxHighlighter.Highlight(compact, "csharp"), compact, BitAiTokenKind.Operator));
        Assert.Contains("@\"C:\\\"", Texts(BitAiSyntaxHighlighter.Highlight(spaced, "csharp"), spaced, BitAiTokenKind.String));

        // A run of prefixes opening no string is still read in one go, as operators.
        var run = "x" + new string('@', 20_000) + ";";
        Assert.Contains(new string('@', 20_000), Texts(BitAiSyntaxHighlighter.Highlight(run, "csharp"), run, BitAiTokenKind.Operator));
    }

    [TestMethod]
    public void AShellCommentMayFollowTheEndOfACommand()
    {
        const string code = "Get-Item .;# note\necho a#b";
        var tokens = BitAiSyntaxHighlighter.Highlight(code, "powershell");

        CollectionAssert.AreEqual(new[] { "# note" }, Texts(tokens, code, BitAiTokenKind.Comment));
    }

    [TestMethod]
    public void ABracedVariableClosesOnItsOwnLine()
    {
        const string code = "echo ${name} ${open\necho }";
        var tokens = BitAiSyntaxHighlighter.Highlight(code, "bash");

        CollectionAssert.AreEqual(new[] { "${name}" }, Texts(tokens, code, BitAiTokenKind.Variable));
    }

    [TestMethod]
    public void ARazorCodeBlockMayOpenOnTheNextLineAndHoldAVerbatimString()
    {
        const string code = "<p>Hi</p>\n@code\n{\n    string s = @\"a\n}\";\n    int x = 1;\n}\n<p>Bye</p>";
        var tokens = BitAiSyntaxHighlighter.Highlight(code, "razor");

        Assert.Contains("@\"a\n}\"", Texts(tokens, code, BitAiTokenKind.String));
        Assert.Contains("int", Texts(tokens, code, BitAiTokenKind.Type));
        // The markup after the block is markup again.
        Assert.HasCount(4, Texts(tokens, code, BitAiTokenKind.Tag));
    }

    [TestMethod]
    public void ALineOfAHunkIsWhatItsFirstCharacterSays()
    {
        const string code = "--- a/q.sql\n+++ b/q.sql\n@@ -1,2 +1,2 @@\n--- old note\n+++ new note\n select 1;\n--- a/r.sql\n+++ b/r.sql";
        var tokens = BitAiSyntaxHighlighter.Highlight(code, "diff");

        CollectionAssert.AreEqual(new[] { "--- old note" }, Texts(tokens, code, BitAiTokenKind.Deleted));
        CollectionAssert.AreEqual(new[] { "+++ new note" }, Texts(tokens, code, BitAiTokenKind.Inserted));
        CollectionAssert.AreEqual(
            new[] { "--- a/q.sql", "+++ b/q.sql", "@@ -1,2 +1,2 @@", "--- a/r.sql", "+++ b/r.sql" },
            Texts(tokens, code, BitAiTokenKind.Meta));
    }

    [TestMethod]
    public void OutsideAHunkOnlyTheHeadersOfFilesAndHunksAreHeaders()
    {
        const string code = "---\n+++\tb/q.sql\n+++x\n---y\n@ note\n@@ hunk";
        var tokens = BitAiSyntaxHighlighter.Highlight(code, "diff");

        CollectionAssert.AreEqual(new[] { "---", "+++\tb/q.sql", "@@ hunk" }, Texts(tokens, code, BitAiTokenKind.Meta));
        CollectionAssert.AreEqual(new[] { "+++x" }, Texts(tokens, code, BitAiTokenKind.Inserted));
        CollectionAssert.AreEqual(new[] { "---y" }, Texts(tokens, code, BitAiTokenKind.Deleted));
    }

    [TestMethod]
    public void GitsExtendedHeadersAreHeaders()
    {
        string[] headers =
        [
            "diff --git a/x b/y", "old mode 100644", "new mode 100755", "deleted file mode 100644", "new file mode 100644",
            "mode 100644,100644..100755", "copy from x", "copy to y", "rename from x", "rename to y", "similarity index 90%",
            "dissimilarity index 60%", "index 83db48f..f735c20 100644", "Binary files a/logo.png and b/logo.png differ",
        ];
        var code = string.Join('\n', headers) + "\nrenamed nothing\nbinary files are lower case here";
        var tokens = BitAiSyntaxHighlighter.Highlight(code, "diff");

        CollectionAssert.AreEqual(headers, Texts(tokens, code, BitAiTokenKind.Meta));
    }

    [TestMethod]
    public void ABinaryPatchHasItsBlocksAsHeadersAndItsDataLeftAsItIs()
    {
        const string code = "diff --git a/i.png b/i.png\nGIT binary patch\nliteral 12\nTcmd1QD9cDzXJ%<-WN8EL\n\ndelta 7\n" +
                            "OcmZ3+-UW!-+uRd\n\nliteral 3 x\ndiff --git a/j.txt b/j.txt\nliteral 5";
        var tokens = BitAiSyntaxHighlighter.Highlight(code, "diff");

        CollectionAssert.AreEqual(
            new[] { "diff --git a/i.png b/i.png", "GIT binary patch", "literal 12", "delta 7", "diff --git a/j.txt b/j.txt" },
            Texts(tokens, code, BitAiTokenKind.Meta));
        Assert.HasCount(5, tokens);
    }

    private static string[] Texts(IReadOnlyList<BitAiCodeToken> tokens, string code, BitAiTokenKind kind) =>
        tokens.Where(t => t.Kind == kind).Select(t => t.Slice(code).ToString()).ToArray();
}
