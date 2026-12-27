using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.DiffViewer;

/// <summary>
/// BitDiff, the comparison BitDiffViewer draws (BL-55 §3): the changes it finds are correct (the lines between them pair up
/// equal under the options), the fewest (checked against a longest common subsequence computed the slow way, and against
/// <c>git diff --minimal</c> for the white-space options, where git can be started), readable where several answers are
/// equally small, and written as git writes a unified diff.
/// </summary>
[TestClass]
public sealed class BitDiffTests
{
    private static readonly BitDiffWhitespace[] Modes = Enum.GetValues<BitDiffWhitespace>();

    [TestMethod]
    public void IdenticalTexts_HaveNoChanges()
    {
        var diff = BitDiff.Compare("a\nb\nc\n", "a\nb\nc\n");

        Assert.IsTrue(diff.Identical);
        Assert.IsFalse(diff.Approximate);
        Assert.AreEqual(0, diff.AddedLines);
        Assert.AreEqual(0, diff.RemovedLines);
        Assert.AreEqual("", diff.ToUnifiedDiff());
        CollectionAssert.AreEqual(new[] { "a", "b", "c" }, diff.OriginalLines.ToArray());
        Assert.IsTrue(diff.OriginalEndsWithNewline);
    }

    [TestMethod]
    [DataRow(null, null)]
    [DataRow(null, "")]
    [DataRow("", null)]
    public void NullIsAnEmptyText(string? original, string? modified)
    {
        var diff = BitDiff.Compare(original, modified);

        Assert.IsTrue(diff.Identical);
        Assert.AreEqual(0, diff.OriginalLines.Count);
        Assert.AreEqual(0, diff.ModifiedLines.Count);
    }

    [TestMethod]
    public void AnEmptyText_IsAllAddedOrAllRemoved()
    {
        var added = BitDiff.Compare(null, "a\nb\n");
        Assert.AreEqual(1, added.Changes.Count);
        Assert.AreEqual(BitDiffChangeKind.Added, added.Changes[0].Kind);
        Assert.AreEqual(2, added.AddedLines);
        Assert.AreEqual("-0,0 +1,2", added.Changes[0].ToString());

        var removed = BitDiff.Compare("a\nb\n", "");
        Assert.AreEqual(BitDiffChangeKind.Removed, removed.Changes.Single().Kind);
        Assert.AreEqual(2, removed.RemovedLines);
    }

    [TestMethod]
    public void TheThreeKinds_AreReportedWhereTheyHappen()
    {
        var diff = BitDiff.Compare("a\nb\nc\nd\ne\n", "a\nB\nc\nx\nd\n");

        Assert.AreEqual(3, diff.Changes.Count);

        Assert.AreEqual(BitDiffChangeKind.Modified, diff.Changes[0].Kind);
        Assert.AreEqual((1, 1, 1, 1), Span(diff.Changes[0]));

        Assert.AreEqual(BitDiffChangeKind.Added, diff.Changes[1].Kind);
        Assert.AreEqual((3, 0, 3, 1), Span(diff.Changes[1]));

        Assert.AreEqual(BitDiffChangeKind.Removed, diff.Changes[2].Kind);
        Assert.AreEqual((4, 1, 5, 0), Span(diff.Changes[2]));

        Assert.AreEqual(2, diff.AddedLines);
        Assert.AreEqual(2, diff.RemovedLines);
    }

    [TestMethod]
    public void LineEndings_NeverCount()
    {
        var diff = BitDiff.Compare("a\r\nb\r\nc", "a\nb\rc");

        Assert.IsTrue(diff.Identical);
        CollectionAssert.AreEqual(new[] { "a", "b", "c" }, diff.OriginalLines.ToArray());
        CollectionAssert.AreEqual(new[] { "a", "b", "c" }, diff.ModifiedLines.ToArray());
    }

    [TestMethod]
    public void LineBreaks_AreFoundWhereverTheyFall_AmongCharsJustBelowAndAboveThem()
    {
        // The lines are read four chars at a time where no line break is among them.
        var random = new Random(15919);
        char[] chars = ['a', ' ', '\t', '\v', '\f', '\0', '\u000E', '\n', '\r', 'é', '中', '\uFFFF'];

        for (var n = 0; n < 3000; n++)
        {
            var text = new string(Enumerable.Range(0, random.Next(0, 41)).Select(_ => chars[random.Next(chars.Length)]).ToArray());

            var normalized = text.Replace("\r\n", "\n").Replace('\r', '\n');
            var expected = normalized.Length == 0 ? new List<string>() : normalized.Split('\n').ToList();
            var endsWithNewline = normalized.EndsWith('\n');
            if (endsWithNewline) expected.RemoveAt(expected.Count - 1);

            var (lines, endsWith) = BitDiff.SplitLines(text);
            var escaped = text.Replace("\r", "\\r").Replace("\n", "\\n");
            CollectionAssert.AreEqual(expected, lines, escaped);
            Assert.AreEqual(endsWithNewline, endsWith, escaped);
        }
    }

    [TestMethod]
    public void TheModifiedLines_AreSplitAsTheOriginalsAre_WhereTheyTakeTheOriginalsLines()
    {
        // The modified text is read along the original's lines, which it takes where it goes on with one of them.
        var random = new Random(15920);
        string[] pool = ["a", "b", "", "a b", "\tc", "中", "d\v", "ab"];
        string[] breaks = ["\n", "\r\n", "\r"];

        for (var n = 0; n < 3000; n++)
        {
            var lines = Enumerable.Range(0, random.Next(0, 12)).Select(_ => pool[random.Next(pool.Length)]).ToList();
            var originalLines = lines.Where(_ => random.Next(4) != 0).ToList();
            originalLines.Insert(random.Next(originalLines.Count + 1), pool[random.Next(pool.Length)]);
            var original = Join(originalLines);
            var modified = Join(lines);

            var (expected, endsWithNewline) = BitDiff.SplitLines(modified);
            var diff = BitDiff.Compare(original, modified);
            var escaped = $"{original}|{modified}".Replace("\r", "\\r").Replace("\n", "\\n");
            CollectionAssert.AreEqual(expected, diff.ModifiedLines.ToList(), escaped);
            Assert.AreEqual(endsWithNewline, diff.ModifiedEndsWithNewline, escaped);

            // The helpers read "\n" alone; each kind of line break is one.
            var a = Keys(Normalize(original), new());
            var b = Keys(Normalize(modified), new());
            AssertValid(Normalize(original), Normalize(modified), new(), diff, escaped);
            Assert.AreEqual(a.Count + b.Count - 2 * Lcs(a, b), diff.AddedLines + diff.RemovedLines, escaped);
        }

        static string Normalize(string text) => text.Replace("\r\n", "\n").Replace('\r', '\n');

        string Join(List<string> lines)
        {
            var text = string.Concat(lines.Select(line => line + breaks[random.Next(breaks.Length)]));
            return text.Length > 0 && random.Next(3) == 0 ? text.TrimEnd('\r', '\n') : text;
        }
    }

    [TestMethod]
    public void AMissingFinalLineBreak_ChangesTheLastLine_OnlyWhileWhitespaceCounts()
    {
        var compared = BitDiff.Compare("a\nb\n", "a\nb");
        Assert.AreEqual((1, 1, 1, 1), Span(compared.Changes.Single()));
        Assert.IsTrue(compared.OriginalEndsWithNewline);
        Assert.IsFalse(compared.ModifiedEndsWithNewline);
        // The words are the same: nothing within the line is marked.
        Assert.AreEqual(0, compared.Changes[0].OriginalWordRanges.Count);

        foreach (var mode in Modes.Where(m => m != BitDiffWhitespace.Compare))
        {
            Assert.IsTrue(BitDiff.Compare("a\nb\n", "a\nb", new() { Whitespace = mode }).Identical, mode.ToString());
        }
    }

    [TestMethod]
    [DataRow(BitDiffWhitespace.Compare, false, false, false)]
    [DataRow(BitDiffWhitespace.IgnoreTrailing, true, false, false)]
    [DataRow(BitDiffWhitespace.IgnoreChanges, true, true, false)]
    [DataRow(BitDiffWhitespace.IgnoreAll, true, true, true)]
    public void TheWhitespaceOptions_ReadAsGitReadsThem(BitDiffWhitespace mode, bool trailing, bool runs, bool all)
    {
        var options = new BitDiffOptions { Whitespace = mode };

        Assert.AreEqual(trailing, BitDiff.Compare("a b\n", "a b \t\n", options).Identical, "trailing");
        Assert.AreEqual(runs, BitDiff.Compare("a b\n", "a \t  b\n", options).Identical, "runs");
        Assert.AreEqual(all, BitDiff.Compare("a b\n", "ab\n", options).Identical, "all");
        Assert.AreEqual(all, BitDiff.Compare("a\n", "  a\n", options).Identical, "leading");
    }

    [TestMethod]
    public void IgnoreCase_EqualsTheLettersOfEitherCase()
    {
        Assert.IsFalse(BitDiff.Compare("Hello World\n", "hello world\n").Identical);
        Assert.IsTrue(BitDiff.Compare("Hello World\n", "hello world\n", new() { IgnoreCase = true }).Identical);
    }

    [TestMethod]
    public void TheIgnoredDifferences_StillShowTheTextAsItIs()
    {
        var diff = BitDiff.Compare("a  \nb\n", "a\nc\n", new() { Whitespace = BitDiffWhitespace.IgnoreTrailing });

        Assert.AreEqual((1, 1, 1, 1), Span(diff.Changes.Single()));
        Assert.AreEqual("a  ", diff.OriginalLines[0]);
        Assert.AreEqual("a", diff.ModifiedLines[0]);
    }

    [TestMethod]
    public void AnInsertedBlock_EndsBeforeTheEndOfTheText_RatherThanOneBraceEarly()
    {
        var diff = BitDiff.Compare(Lines("f() {", "  x", "}"), Lines("f() {", "  x", "}", "", "g() {", "  x", "}"));

        Assert.AreEqual((3, 0, 3, 4), Span(diff.Changes.Single()));
    }

    [TestMethod]
    public void AnInsertedBlock_EndsBeforeABlankLine()
    {
        var diff = BitDiff.Compare(Lines("m1() {", "}", "", "m3() {", "}"),
                                   Lines("m1() {", "}", "", "m2() {", "}", "", "m3() {", "}"));

        var change = diff.Changes.Single();
        Assert.AreEqual(BitDiffChangeKind.Added, change.Kind);
        CollectionAssert.AreEqual(new[] { "", "m2() {", "}" }, diff.ModifiedLines.Skip(change.ModifiedStart).Take(change.ModifiedCount).ToArray());
    }

    [TestMethod]
    public void ARemovedBlock_StartsAtItsLeastIndentedLine()
    {
        var diff = BitDiff.Compare(Lines("if (a) {", "  x();", "}", "if (b) {", "  x();", "}", "done();"),
                                   Lines("if (a) {", "  x();", "}", "done();"));

        var change = diff.Changes.Single();
        Assert.AreEqual(BitDiffChangeKind.Removed, change.Kind);
        CollectionAssert.AreEqual(new[] { "if (b) {", "  x();", "}" }, diff.OriginalLines.Skip(change.OriginalStart).Take(change.OriginalCount).ToArray());
    }

    [TestMethod]
    public void TheChangedWords_OfAChangedLine_AreMarked()
    {
        var diff = BitDiff.Compare("var x = 1;\n", "var y = 1;\n");

        var change = diff.Changes.Single();
        CollectionAssert.AreEqual(new[] { new BitDiffRange(0, 4, 1) }, change.OriginalWordRanges.ToArray());
        CollectionAssert.AreEqual(new[] { new BitDiffRange(0, 4, 1) }, change.ModifiedWordRanges.ToArray());
    }

    [TestMethod]
    public void NeighbouringChangedWords_AreOneRange_SpacesBetweenThemIncluded()
    {
        var diff = BitDiff.Compare("the quick brown fox jumps\n", "the slow red fox jumps\n");

        var change = diff.Changes.Single();
        CollectionAssert.AreEqual(new[] { new BitDiffRange(0, 4, 11) }, change.OriginalWordRanges.ToArray());
        CollectionAssert.AreEqual(new[] { new BitDiffRange(0, 4, 8) }, change.ModifiedWordRanges.ToArray());
    }

    [TestMethod]
    public void TheChangedWords_AreCutAtTheLineEnds()
    {
        var diff = BitDiff.Compare("x = 1;\ny = 2;\n", "x = 5;\ny = 6;\n");

        var change = diff.Changes.Single();
        CollectionAssert.AreEqual(new[] { new BitDiffRange(0, 4, 1), new BitDiffRange(1, 4, 1) }, change.OriginalWordRanges.ToArray());
        CollectionAssert.AreEqual(new[] { new BitDiffRange(0, 4, 1), new BitDiffRange(1, 4, 1) }, change.ModifiedWordRanges.ToArray());
    }

    [TestMethod]
    public void ChangedIndentation_IsMarked_WhileWhitespaceCounts()
    {
        var diff = BitDiff.Compare("  x();\n", "    x();\n");

        var change = diff.Changes.Single();
        CollectionAssert.AreEqual(new[] { new BitDiffRange(0, 0, 2) }, change.OriginalWordRanges.ToArray());
        CollectionAssert.AreEqual(new[] { new BitDiffRange(0, 0, 4) }, change.ModifiedWordRanges.ToArray());
    }

    [TestMethod]
    public void LinesWithLittleInCommon_HaveNoWordsMarked()
    {
        var diff = BitDiff.Compare("alpha beta gamma\n", "one two three\n");

        var change = diff.Changes.Single();
        Assert.AreEqual(BitDiffChangeKind.Modified, change.Kind);
        Assert.AreEqual(0, change.OriginalWordRanges.Count);
        Assert.AreEqual(0, change.ModifiedWordRanges.Count);
    }

    [TestMethod]
    public void AWideRunOfSpaces_DoesNotMakeLinesAlike_WhenRunsAreEqual()
    {
        var diff = BitDiff.Compare("x" + new string(' ', 20) + "abc\n", "x def\n", new() { Whitespace = BitDiffWhitespace.IgnoreChanges });

        var change = diff.Changes.Single();
        Assert.AreEqual(0, change.OriginalWordRanges.Count);
        Assert.AreEqual(0, change.ModifiedWordRanges.Count);
    }

    [TestMethod]
    public void IgnoreAll_ComparesTheWordsAsIfTheLinesHadNoWhitespace()
    {
        var diff = BitDiff.Compare("foo bar = 1;\n", "foobar = 2;\n", new() { Whitespace = BitDiffWhitespace.IgnoreAll });

        var change = diff.Changes.Single();
        CollectionAssert.AreEqual(new[] { new BitDiffRange(0, 10, 1) }, change.OriginalWordRanges.ToArray());
        CollectionAssert.AreEqual(new[] { new BitDiffRange(0, 9, 1) }, change.ModifiedWordRanges.ToArray());
    }

    [TestMethod]
    public void ACombiningMark_StaysInItsWord()
    {
        var diff = BitDiff.Compare("café is open today\n", "cafe is open today\n");

        var change = diff.Changes.Single();
        CollectionAssert.AreEqual(new[] { new BitDiffRange(0, 0, 5) }, change.OriginalWordRanges.ToArray());
        CollectionAssert.AreEqual(new[] { new BitDiffRange(0, 0, 4) }, change.ModifiedWordRanges.ToArray());
    }

    [TestMethod]
    public void CompareWordsOff_MarksNoWords()
    {
        var diff = BitDiff.Compare("var x = 1;\n", "var y = 1;\n", new() { CompareWords = false });

        Assert.AreEqual(0, diff.Changes.Single().OriginalWordRanges.Count);
    }

    [TestMethod]
    public void TheWordPass_FollowsTheOptions()
    {
        var diff = BitDiff.Compare("Total = A+B;\n", "total = a + c;\n", new() { IgnoreCase = true, Whitespace = BitDiffWhitespace.IgnoreAll });

        var change = diff.Changes.Single();
        CollectionAssert.AreEqual(new[] { new BitDiffRange(0, 10, 1) }, change.OriginalWordRanges.ToArray());
        CollectionAssert.AreEqual(new[] { new BitDiffRange(0, 12, 1) }, change.ModifiedWordRanges.ToArray());
    }

    [TestMethod]
    public void TheUnifiedDiff_IsWrittenAsGitWritesIt()
    {
        var diff = BitDiff.Compare("a\nb\nc\nd\n", "a\nB\nc\nd\ne");

        Assert.AreEqual("""
                        --- a/file.txt
                        +++ b/file.txt
                        @@ -1,4 +1,5 @@
                         a
                        -b
                        +B
                         c
                         d
                        +e
                        \ No newline at end of file

                        """.Replace("\r\n", "\n"), diff.ToUnifiedDiff(1, "a/file.txt", "b/file.txt"));

        Assert.AreEqual("""
                        --- original
                        +++ modified
                        @@ -2 +2 @@
                        -b
                        +B
                        @@ -4,0 +5 @@
                        +e
                        \ No newline at end of file

                        """.Replace("\r\n", "\n"), diff.ToUnifiedDiff(0));
    }

    [TestMethod]
    public void TheUnifiedDiff_SplitsHunks_MoreThanTwiceTheContextApart()
    {
        var original = string.Join("\n", Enumerable.Range(1, 20).Select(i => $"line {i}")) + "\n";
        var modified = original.Replace("line 2\n", "line two\n").Replace("line 15\n", "line fifteen\n");

        var unified = BitDiff.Compare(original, modified).ToUnifiedDiff();

        StringAssert.Contains(unified, "@@ -1,5 +1,5 @@\n line 1\n-line 2\n+line two\n line 3\n line 4\n line 5\n");
        StringAssert.Contains(unified, "@@ -12,7 +12,7 @@\n");
        Assert.AreEqual(2, Regex.Matches(unified, "^@@", RegexOptions.Multiline).Count);
    }

    [TestMethod]
    public void TheUnifiedDiff_TakesAnyContextSize()
    {
        var original = string.Join("\n", Enumerable.Range(1, 20).Select(i => $"line {i}")) + "\n";
        var modified = original.Replace("line 2\n", "line two\n").Replace("line 15\n", "line fifteen\n");
        var diff = BitDiff.Compare(original, modified);

        var unified = diff.ToUnifiedDiff(int.MaxValue);

        Assert.AreEqual(diff.ToUnifiedDiff(20), unified);
        StringAssert.StartsWith(unified, "--- original\n+++ modified\n@@ -1,20 +1,20 @@\n line 1\n-line 2\n+line two\n");
    }

    [TestMethod]
    public void TheUnifiedDiff_WritesTheNamesAsGitDoes()
    {
        var diff = BitDiff.Compare("a\n", "b\n");

        StringAssert.StartsWith(diff.ToUnifiedDiff(0, "a/my file.txt", "b/my file.txt"), "--- a/my file.txt\t\n+++ b/my file.txt\t\n@@ ");
        StringAssert.StartsWith(diff.ToUnifiedDiff(0, "a/\"q\"\\x.txt", "b/tab\there.txt"), "--- \"a/\\\"q\\\"\\\\x.txt\"\n+++ \"b/tab\\there.txt\"\n@@ ");
        StringAssert.StartsWith(diff.ToUnifiedDiff(0, "a/é.txt", "b/é.txt"), "--- a/é.txt\n+++ b/é.txt\n@@ ");
    }

    [TestMethod]
    public void TheUnifiedDiff_KeepsTheFinalLineBreak_OfALineTheOptionsCallEqual()
    {
        var options = new BitDiffOptions { Whitespace = BitDiffWhitespace.IgnoreTrailing };

        var added = BitDiff.Compare("a", "a\nb\n", options);
        Assert.AreEqual((1, 0, 1, 1), Span(added.Changes.Single()));
        Assert.AreEqual("""
                        --- original
                        +++ modified
                        @@ -1 +1,2 @@
                        -a
                        \ No newline at end of file
                        +a
                        +b

                        """.Replace("\r\n", "\n"), added.ToUnifiedDiff());

        var removed = BitDiff.Compare("a\nb\n", "a", options);
        Assert.AreEqual("""
                        --- original
                        +++ modified
                        @@ -1,2 +1 @@
                        -a
                        -b
                        +a
                        \ No newline at end of file

                        """.Replace("\r\n", "\n"), removed.ToUnifiedDiff());
    }

    [TestMethod]
    public void TheCostCap_SettlesForAStillCorrectAnswer()
    {
        var random = new Random(55);
        var original = string.Join("\n", Enumerable.Range(0, 2000).Select(i => $"L{i % 300}")) + "\n";
        var modified = string.Join("\n", Enumerable.Range(0, 2000).Select(_ => $"L{random.Next(300)}")) + "\n";

        var capped = BitDiff.Compare(original, modified, new() { MaxCost = 1_000 });
        Assert.IsTrue(capped.Approximate);
        AssertValid(original, modified, new(), capped);

        var full = BitDiff.Compare(original, modified, new() { MaxCost = 0 });
        Assert.IsFalse(full.Approximate);
        AssertValid(original, modified, new(), full);
        Assert.IsTrue(full.AddedLines + full.RemovedLines < capped.AddedLines + capped.RemovedLines);
    }

    // MaxCost bounds the word comparisons of all the changes together, beside the work of the lines. With a limit for
    // each change alone, the total grew with the number of changes. The changes left once it is spent have no word
    // ranges.
    [TestMethod]
    public void TheWordsOfAllTheChanges_ShareOneBudget()
    {
        // Forty changes, each a line whose words are shuffled into another order around the ones that stay.
        var random = new Random(57);
        string Line(int i, bool shuffled)
        {
            var words = Enumerable.Range(0, 60).Select(w => $"w{i}x{w}").ToArray();
            if (shuffled) for (var k = 0; k < 12; k++) { var a = random.Next(60); var b = random.Next(60); (words[a], words[b]) = (words[b], words[a]); }
            return string.Join(' ', words);
        }
        var original = string.Join("\n", Enumerable.Range(0, 40).SelectMany(i => new[] { $"same {i}", Line(i, false) }));
        var modified = string.Join("\n", Enumerable.Range(0, 40).SelectMany(i => new[] { $"same {i}", Line(i, true) }));
        static int WithWords(BitDiffResult result) => result.Changes.Count(c => c.OriginalWordRanges.Count > 0 && c.ModifiedWordRanges.Count > 0);

        var full = BitDiff.Compare(original, modified);
        Assert.AreEqual(40, full.Changes.Count);
        Assert.AreEqual(40, WithWords(full), "The default leaves every change its words.");
        Assert.AreEqual(40, WithWords(BitDiff.Compare(original, modified, new() { MaxCost = 0 })), "No limit.");

        // Enough for any one of them, and for the lines, but not for all: the first ones have their words, the last none.
        var capped = BitDiff.Compare(original, modified, new() { MaxCost = 20_000 });
        Assert.IsFalse(capped.Approximate);
        Assert.AreEqual(40, capped.Changes.Count);
        Assert.IsTrue(WithWords(capped) is > 0 and < 40, $"{WithWords(capped)} changes have their words");
        Assert.IsNotEmpty(capped.Changes[0].OriginalWordRanges);
        Assert.IsEmpty(capped.Changes[^1].OriginalWordRanges);
        AssertValid(original, modified, new(), capped);
    }

    [TestMethod]
    public void ACanceledComparison_Stops()
    {
        var random = new Random(56);
        var original = string.Join("\n", Enumerable.Range(0, 5000).Select(_ => $"L{random.Next(500)}"));
        var modified = string.Join("\n", Enumerable.Range(0, 5000).Select(_ => $"L{random.Next(500)}"));

        using var cts = new CancellationTokenSource();
        cts.Cancel();

        Assert.ThrowsExactly<OperationCanceledException>(() => BitDiff.Compare(original, modified, new() { MaxCost = 0 }, cts.Token));
    }

    [TestMethod]
    public void ACanceledComparison_Stops_EvenWhereItWouldCostNothing()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        // Equal texts need only their common ends cut, and these changes' word passes are cut the same way: nothing here
        // spends the budget, which is where a long search checks the token.
        Assert.ThrowsExactly<OperationCanceledException>(() => BitDiff.Compare("a\nb\n", "a\nb\n", cancellationToken: cts.Token));
        Assert.ThrowsExactly<OperationCanceledException>(() => BitDiff.Compare("x = 1;\ny = 2;\n", "x = 1;\ny = 2; // two\n", cancellationToken: cts.Token));
        Assert.ThrowsExactly<OperationCanceledException>(() => BitDiff.Compare(null, null, cancellationToken: cts.Token));
    }

    [TestMethod]
    [DataRow("", 0)]
    [DataRow("one line", 8)]
    public void AShortTextComparedWithALongOne_KeepsNoRoomForTheLinesOfTheLongOne(string modified, int most)
    {
        var result = BitDiff.Compare(string.Concat(Enumerable.Repeat("a line\n", 10_000)), modified);

        var lines = (List<string>)result.ModifiedLines;
        Assert.AreEqual(modified, string.Concat(lines));
        Assert.IsLessThanOrEqualTo(most, lines.Capacity);
    }

    [TestMethod]
    public void AFewEditsInALongText_AreCheap()
    {
        var lines = Enumerable.Range(0, 100_000).Select(i => $"    statement{i}();").ToList();
        var original = string.Join("\n", lines) + "\n";
        for (var i = 500; i < lines.Count; i += 2_000) lines[i] = lines[i] + " // changed";
        lines.Insert(50_000, "    added();");
        var modified = string.Join("\n", lines) + "\n";

        var diff = BitDiff.Compare(original, modified);

        Assert.IsFalse(diff.Approximate);
        Assert.AreEqual(51, diff.Changes.Count);
        Assert.AreEqual(51, diff.AddedLines);
        Assert.AreEqual(50, diff.RemovedLines);
        AssertValid(original, modified, new(), diff);
    }

    [TestMethod]
    public void GeneratedPairs_AreCorrectAndMinimal_UnderEveryOption()
    {
        var random = new Random(5500);
        for (var round = 0; round < 400; round++)
        {
            var (original, modified) = GeneratePair(random, endWithNewline: random.Next(4) != 0);

            foreach (var mode in Modes)
            {
                foreach (var ignoreCase in new[] { false, true })
                {
                    var options = new BitDiffOptions { Whitespace = mode, IgnoreCase = ignoreCase };
                    var diff = BitDiff.Compare(original, modified, options);

                    var context = $"round {round}, {mode}, ignoreCase {ignoreCase}\n--- original\n{original}\n--- modified\n{modified}";
                    Assert.IsFalse(diff.Approximate, context);
                    AssertValid(original, modified, options, diff, context);

                    var a = Keys(original, options);
                    var b = Keys(modified, options);
                    Assert.AreEqual(a.Count + b.Count - 2 * Lcs(a, b), diff.AddedLines + diff.RemovedLines, context);
                }
            }
        }
    }

    [TestMethod]
    public void GeneratedPairs_CountAsGitDiffMinimalCountsThem()
    {
        var directory = Path.Combine(Path.GetTempPath(), "bit-diff-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var aPath = Path.Combine(directory, "a.txt");
            var bPath = Path.Combine(directory, "b.txt");

            // An empty order file of the fixture's own, which overrides a diff.orderFile set in the machine's config.
            File.WriteAllText(Path.Combine(directory, "order.txt"), "");
            var flags = new Dictionary<BitDiffWhitespace, string>
            {
                [BitDiffWhitespace.Compare] = "",
                [BitDiffWhitespace.IgnoreTrailing] = "--ignore-space-at-eol",
                [BitDiffWhitespace.IgnoreChanges] = "-b",
                [BitDiffWhitespace.IgnoreAll] = "-w",
            };

            var random = new Random(5501);
            for (var round = 0; round < 25; round++)
            {
                foreach (var mode in Modes)
                {
                    // git reads a missing final line break as white space under its options, as BitDiff does; the pairs
                    // compared with white space counting are the ones that test it.
                    var (original, modified) = GeneratePair(random, endWithNewline: mode != BitDiffWhitespace.Compare || random.Next(3) != 0);
                    File.WriteAllText(aPath, original, new UTF8Encoding(false));
                    File.WriteAllText(bPath, modified, new UTF8Encoding(false));

                    var (added, removed) = GitNumstat(directory, flags[mode]);
                    var diff = BitDiff.Compare(original, modified, new() { Whitespace = mode });

                    var context = $"round {round}, {mode}\n--- original\n{original}\n--- modified\n{modified}";
                    Assert.AreEqual(added, diff.AddedLines, context);
                    Assert.AreEqual(removed, diff.RemovedLines, context);
                }
            }
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }



    private static (int, int, int, int) Span(BitDiffChange change) =>
        (change.OriginalStart, change.OriginalCount, change.ModifiedStart, change.ModifiedCount);

    private static string Lines(params string[] lines) => string.Join("\n", lines) + "\n";

    // Lines from a small pool, so that pairs have much in common and many equally small answers, with the white space and
    // case variants the options tell apart.
    private static readonly string[] Pool = ["a", "b", "c", "A", "a ", " a", "a\t", "a b", "a  b", "ab", "{", "}", "", "  x();", "\tx();", "B"];

    private static (string Original, string Modified) GeneratePair(Random random, bool endWithNewline)
    {
        var original = Enumerable.Range(0, random.Next(0, 25)).Select(_ => Pool[random.Next(Pool.Length)]).ToList();
        var modified = new List<string>(original);

        var edits = random.Next(0, 8);
        for (var e = 0; e < edits; e++)
        {
            var at = random.Next(modified.Count + 1);
            switch (random.Next(3))
            {
                case 0:
                    modified.Insert(at, Pool[random.Next(Pool.Length)]);
                    break;
                case 1 when at < modified.Count:
                    modified.RemoveAt(at);
                    break;
                case 2 when at < modified.Count:
                    modified[at] = Pool[random.Next(Pool.Length)];
                    break;
            }
        }

        return (Join(original, endWithNewline), Join(modified, endWithNewline || random.Next(2) == 0));

        static string Join(List<string> lines, bool newline) => lines.Count == 0 ? "" : string.Join("\n", lines) + (newline ? "\n" : "");
    }

    // The lines as the options compare them, written here apart from BitDiff, after git's definitions.
    private static List<string> Keys(string text, BitDiffOptions options)
    {
        var lines = text.Replace("\r\n", "\n").Split('\n').ToList();
        var endsWithNewline = text.EndsWith('\n');
        if (endsWithNewline || text.Length == 0) lines.RemoveAt(lines.Count - 1);

        var keys = lines.Select(line => options.Whitespace switch
        {
            BitDiffWhitespace.IgnoreTrailing => line.TrimEnd(),
            BitDiffWhitespace.IgnoreChanges => Regex.Replace(line.TrimEnd(), @"\s+", " "),
            BitDiffWhitespace.IgnoreAll => Regex.Replace(line, @"\s+", ""),
            _ => line,
        }).Select(key => options.IgnoreCase ? key.ToLowerInvariant() : key).ToList();

        if (options.Whitespace == BitDiffWhitespace.Compare && endsWithNewline is false && keys.Count > 0)
        {
            keys[^1] += "\n";
        }

        return keys;
    }

    private static int Lcs(List<string> a, List<string> b)
    {
        var table = new int[a.Count + 1, b.Count + 1];
        for (var i = a.Count - 1; i >= 0; i--)
        {
            for (var j = b.Count - 1; j >= 0; j--)
            {
                table[i, j] = a[i] == b[j] ? table[i + 1, j + 1] + 1 : Math.Max(table[i + 1, j], table[i, j + 1]);
            }
        }

        return table[0, 0];
    }

    // The changes are in order and apart, they cover what differs, and the lines between them pair up equal under the
    // options (exactly the same text while every character counts).
    private static void AssertValid(string original, string modified, BitDiffOptions options, BitDiffResult diff, string context = "")
    {
        var a = Keys(original, options);
        var b = Keys(modified, options);
        Assert.AreEqual(a.Count, diff.OriginalLines.Count, context);
        Assert.AreEqual(b.Count, diff.ModifiedLines.Count, context);

        int i = 0, j = 0;
        foreach (var change in diff.Changes)
        {
            Assert.IsTrue(change.OriginalCount > 0 || change.ModifiedCount > 0, context);
            Assert.AreEqual(change.OriginalStart - i, change.ModifiedStart - j, $"unequal gaps before {change}\n{context}");
            Assert.IsTrue(change.OriginalStart >= i, context);
            if (i > 0 || j > 0) Assert.IsTrue(change.OriginalStart > i, $"{change} touches the change before it\n{context}");

            for (; i < change.OriginalStart; i++, j++) Assert.AreEqual(a[i], b[j], $"line {i} / {j}\n{context}");

            i += change.OriginalCount;
            j += change.ModifiedCount;
        }

        Assert.AreEqual(a.Count - i, b.Count - j, context);
        for (; i < a.Count; i++, j++) Assert.AreEqual(a[i], b[j], $"line {i} / {j}\n{context}");

        if (options.Whitespace == BitDiffWhitespace.Compare && options.IgnoreCase is false)
        {
            Assert.AreEqual(Normalize(modified), Apply(diff), context);
        }

        static string Normalize(string text) => text.Replace("\r\n", "\n").Replace('\r', '\n');
    }

    // The original with every change applied, which while every character counts is the modified text.
    private static string Apply(BitDiffResult diff)
    {
        var lines = new List<string>();
        var i = 0;
        foreach (var change in diff.Changes)
        {
            for (; i < change.OriginalStart; i++) lines.Add(diff.OriginalLines[i]);
            for (var k = 0; k < change.ModifiedCount; k++) lines.Add(diff.ModifiedLines[change.ModifiedStart + k]);
            i += change.OriginalCount;
        }

        for (; i < diff.OriginalLines.Count; i++) lines.Add(diff.OriginalLines[i]);

        return lines.Count == 0 ? "" : string.Join("\n", lines) + (diff.ModifiedEndsWithNewline ? "\n" : "");
    }

    private static (int Added, int Removed) GitNumstat(string directory, string flag)
    {
        var info = new ProcessStartInfo("git")
        {
            WorkingDirectory = directory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };

        // -O overrides a diff.orderFile of the machine's config, which git fails on when it cannot read it, and
        // --diff-algorithm a diff.algorithm, which --minimal alone does not.
        foreach (var argument in new[] { "-c", "core.autocrlf=false", "diff", "--no-index", "--no-ext-diff", "--numstat", "--minimal",
                                         "--diff-algorithm=minimal", "-O", Path.Combine(directory, "order.txt") })
        {
            info.ArgumentList.Add(argument);
        }

        if (flag.Length > 0) info.ArgumentList.Add(flag);
        info.ArgumentList.Add("a.txt");
        info.ArgumentList.Add("b.txt");

        Process process;
        try
        {
            process = Process.Start(info) ?? throw new Win32Exception("git did not start.");
        }
        catch (Win32Exception e)
        {
            Assert.Inconclusive($"git could not be started ({e.Message}); this check needs git on the PATH.");
            throw;
        }

        using (process)
        {
            var output = process.StandardOutput.ReadToEnd();
            var error = process.StandardError.ReadToEnd();
            process.WaitForExit();

            // git diff exits with 1 when the files differ and 0 when they do not; anything else is a failure.
            Assert.IsTrue(process.ExitCode is 0 or 1, $"git diff failed ({process.ExitCode}): {error}");

            var line = output.Split('\n', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
            if (line is null) return (0, 0);

            var parts = line.Split('\t');
            return (int.Parse(parts[0]), int.Parse(parts[1]));
        }
    }
}
