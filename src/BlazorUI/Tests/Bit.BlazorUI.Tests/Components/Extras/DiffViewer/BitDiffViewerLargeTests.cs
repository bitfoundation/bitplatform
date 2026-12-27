using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.DiffViewer;

/// <summary>
/// Large comparisons in a BitDiffViewer (BL-55 stage 5): long texts compared and highlighted away from the render, with
/// "Comparing..." and a busy grid meanwhile and the comparison before them still drawn (its buttons gone), newer texts
/// canceling an older comparison, an action on long texts done once they are compared again, a change of language
/// highlighted away from the render; short texts and a static render comparing at once; the notice of a comparison the
/// MaxCost cut short; MaxHighlightLength; a side highlighted a part at a time, as WebAssembly does, its lines in the
/// colors of the sides before it meanwhile; and WordWrap.
/// </summary>
[TestClass]
public class BitDiffViewerLargeTests : BunitTestContext
{
    // Over 100,000 characters together: compared away from the render.
    private static string Long(int count = 12_000, string word = "line") =>
        string.Concat(Enumerable.Range(1, count).Select(i => FormattableString.Invariant($"{word} {i}\n")));

    // Two texts every line of which is one of four, in another order: every line is in both, so the search can skip none,
    // and with no limit their comparison takes seconds - long enough to look at a viewer while it is being made.
    private static readonly (string Original, string Modified) _slow = (Unrelated(1), Unrelated(2));

    private static string Unrelated(int seed)
    {
        var random = new Random(seed);
        return string.Concat(Enumerable.Range(0, 30_000).Select(_ => FormattableString.Invariant($"line {random.Next(4)}\n")));
    }

    private IRenderedComponent<BitDiffViewer> RenderViewer(string? original, string? modified,
                                                          Action<ComponentParameterCollectionBuilder<BitDiffViewer>>? extra = null)
    {
        return RenderComponent<BitDiffViewer>(p =>
        {
            p.Add(c => c.Original, original);
            p.Add(c => c.Modified, modified);
            extra?.Invoke(p);
        });
    }

    private static string? Notice(IRenderedComponent<BitDiffViewer> viewer) => viewer.FindAll(".bit-dfv-ntc").SingleOrDefault()?.TextContent;

    [TestMethod]
    public void LongTexts_AreComparedAwayFromTheRender_AndDrawnOnceThatIsDone()
    {
        var original = Long();
        var modified = original.Replace("line 6000\n", "line six thousand\n");
        var reported = new List<BitDiffResult>();
        var viewer = RenderViewer(original, modified, p => p.Add(c => c.OnChangesComputed, r => reported.Add(r)));

        viewer.WaitForAssertion(() => Assert.AreEqual("12000", viewer.Find("[role=grid]").GetAttribute("aria-rowcount")));
        Assert.IsNull(Notice(viewer));
        Assert.IsFalse(viewer.Find("[role=grid]").HasAttribute("aria-busy"));
        Assert.AreEqual("1 change", viewer.Find(".bit-dfv-scn").TextContent);

        // Reported once, after the render that drew it.
        viewer.WaitForAssertion(() => Assert.AreEqual(1, reported.Count));
        Assert.AreSame(viewer.Instance.Result, reported[0]);
        Assert.AreEqual(1, reported[0].Changes.Count);
    }

    [TestMethod]
    public void WhileTheFirstTextsAreCompared_TheViewerSaysSo_WithNoGridYetAndNoEmptyState()
    {
        var viewer = RenderViewer(_slow.Original, _slow.Modified, p =>
        {
            p.Add(c => c.MaxCost, 0);
            p.Add(c => c.EmptyText, "Nothing to compare");
        });

        Assert.AreEqual("Comparing...", Notice(viewer));
        Assert.IsEmpty(viewer.FindAll("[role=grid]"));
        Assert.IsEmpty(viewer.FindAll(".bit-dfv-hsb"));
        Assert.IsEmpty(viewer.FindAll(".bit-dfv-emp"));
        Assert.IsEmpty(viewer.FindAll(".bit-dfv-noc"));
        Assert.IsEmpty(viewer.FindAll(".bit-dfv-sum"));

        // What will describe the grid says it too.
        Assert.AreEqual("Comparing...", viewer.Find("[id$='-dsc']").TextContent);
    }

    [TestMethod]
    public void WhileNewerTextsAreCompared_TheGridIsBusy()
    {
        var viewer = RenderViewer("one\n", "two\n");
        Assert.IsFalse(viewer.Find("[role=grid]").HasAttribute("aria-busy"));

        viewer.Render(p =>
        {
            p.Add(c => c.Original, _slow.Original);
            p.Add(c => c.Modified, _slow.Modified);
            p.Add(c => c.MaxCost, 0);
        });

        Assert.AreEqual("true", viewer.Find("[role=grid]").GetAttribute("aria-busy"));
        var described = viewer.Find("[role=grid]").GetAttribute("aria-describedby");
        Assert.AreEqual("Comparing...", viewer.Find($"[id='{described}']").TextContent);
    }

    [TestMethod]
    public void WhileNewerTextsAreCompared_TheComparisonBeforeThemStaysDrawn_WithoutItsButtons()
    {
        // Both texts bound, so a change has both its buttons.
        var viewer = RenderViewer("a\nb\nc\n", "a\nB\nc\n", p =>
        {
            p.Add(c => c.Actions, BitDiffActions.All);
            p.Add(c => c.OriginalChanged, _ => { });
            p.Add(c => c.ModifiedChanged, _ => { });
        });
        Assert.AreEqual(2, viewer.FindAll(".bit-dfv-act").Count);

        viewer.Render(p =>
        {
            p.Add(c => c.Original, _slow.Original);
            p.Add(c => c.Modified, _slow.Modified);
            p.Add(c => c.MaxCost, 0);
        });

        Assert.AreEqual("Comparing...", Notice(viewer));
        Assert.AreEqual("3", viewer.Find("[role=grid]").GetAttribute("aria-rowcount"));
        Assert.AreEqual("1 change", viewer.Find(".bit-dfv-scn").TextContent);
        Assert.IsEmpty(viewer.FindAll(".bit-dfv-act"), "The changes drawn are not the newer texts' ones.");
        Assert.AreEqual("b", viewer.Instance.GetChangeText(0, original: true), "The change drawn is the one asked about.");
    }

    [TestMethod]
    public async Task AnActionWhileLongTextsAreCompared_IsRefused()
    {
        string? handedOut = null;
        var viewer = RenderViewer(_slow.Original, _slow.Modified, p =>
        {
            p.Add(c => c.MaxCost, 0);
            p.Add(c => c.ModifiedChanged, v => handedOut = v);
        });

        Assert.IsFalse(await viewer.InvokeAsync(() => viewer.Instance.RevertChangeAsync(0)));
        Assert.IsNull(handedOut);
    }

    [TestMethod]
    public async Task AMoveToAChange_WhileLongTextsAreCompared_SaysSo_RatherThanNoChanges()
    {
        var viewer = RenderViewer("one\n", "one\n");
        viewer.Render(p =>
        {
            p.Add(c => c.Original, _slow.Original);
            p.Add(c => c.Modified, _slow.Modified);
            p.Add(c => c.MaxCost, 0);
        });

        await viewer.InvokeAsync(() => viewer.Instance.GoToNextChangeAsync());
        Assert.AreEqual("Comparing...", viewer.Instance.Announcement);

        // Nor is it still said once they are compared.
        viewer.Render(p =>
        {
            p.Add(c => c.Original, "one\n");
            p.Add(c => c.Modified, "two\n");
        });
        Assert.AreEqual("", viewer.Find("[role=status]").TextContent);
    }

    [TestMethod]
    public void NewerTexts_CancelTheComparisonOfOlderOnes_WhichIsNeverDrawn()
    {
        var reported = new List<BitDiffResult>();
        var viewer = RenderViewer(_slow.Original, _slow.Modified, p =>
        {
            p.Add(c => c.MaxCost, 0);
            p.Add(c => c.OnChangesComputed, r => reported.Add(r));
        });
        Assert.AreEqual("Comparing...", Notice(viewer));

        var original = Long();
        viewer.Render(p =>
        {
            p.Add(c => c.Original, original);
            p.Add(c => c.Modified, original + "one more\n");
        });

        viewer.WaitForAssertion(() => Assert.AreEqual("12001", viewer.Find("[role=grid]").GetAttribute("aria-rowcount")));
        viewer.WaitForAssertion(() => Assert.AreEqual(1, reported.Count));
        Assert.AreEqual(12_000, reported[0].OriginalLines.Count);
        Assert.IsNull(Notice(viewer));
    }

    [TestMethod]
    public void NewerShortTexts_AreDrawnAtOnce_CancelingTheComparisonOfLongOnes()
    {
        var viewer = RenderViewer(_slow.Original, _slow.Modified, p => p.Add(c => c.MaxCost, 0));
        Assert.AreEqual("Comparing...", Notice(viewer));

        viewer.Render(p =>
        {
            p.Add(c => c.Original, "one\n");
            p.Add(c => c.Modified, "two\n");
        });

        Assert.IsNull(Notice(viewer));
        Assert.IsFalse(viewer.Find("[role=grid]").HasAttribute("aria-busy"));
        Assert.AreEqual("1", viewer.Find("[role=grid]").GetAttribute("aria-rowcount"));
    }

    [TestMethod]
    public void ShortTexts_AreComparedAtOnce()
    {
        var viewer = RenderViewer("one\ntwo\n", "one\n2\n");

        Assert.IsNull(Notice(viewer));
        Assert.AreEqual("2", viewer.Find("[role=grid]").GetAttribute("aria-rowcount"));
    }

    [TestMethod]
    public void AStaticRender_ComparesLongTextsAtOnce()
    {
        Context.SetRendererInfo(new RendererInfo("Static", isInteractive: false));

        // 1,500 lines of 70 characters a side: 210,000 together, drawn whole as a static render is.
        var original = Long(1_500, "a line long enough for two texts of it to need comparing away:");
        var viewer = RenderViewer(original, original.Replace(": 750\n", ": seven hundred fifty\n"));

        Assert.IsNull(Notice(viewer));
        Assert.AreEqual(1_500, viewer.FindAll(".bit-dfv-row").Count);
        Assert.AreEqual("1 change", viewer.Find(".bit-dfv-scn").TextContent);
    }

    [TestMethod]
    public async Task AnActionOnLongTexts_IsDoneOnceTheyAreComparedAgain()
    {
        var original = Long();
        string? handedOut = null;
        var viewer = RenderViewer(original, original.Replace("line 6000\n", "line six thousand\n"), p =>
        {
            p.Add(c => c.Actions, BitDiffActions.All);
            p.Add(c => c.ModifiedChanged, v => handedOut = v);
        });
        viewer.WaitForAssertion(() => Assert.AreEqual(1, viewer.Instance.Result.Changes.Count));

        Assert.IsTrue(await viewer.InvokeAsync(() => viewer.Instance.RevertChangeAsync(0)));

        // By the time the method is done, the new texts are compared and drawn.
        Assert.AreEqual(original, handedOut);
        Assert.IsTrue(viewer.Instance.Result.Identical);
        Assert.AreEqual("Change 1 reverted.", viewer.Instance.Announcement);
        viewer.WaitForAssertion(() => Assert.AreEqual("No changes", viewer.Find(".bit-dfv-noc").TextContent));
    }

    [TestMethod]
    public void AChangeOfLanguage_HighlightsLongTextsAwayFromTheRender_WithNoComparingNotice()
    {
        var original = Long(12_000, "public");
        var viewer = RenderViewer(original, original + "public more\n");
        viewer.WaitForAssertion(() => Assert.AreEqual("12001", viewer.Find("[role=grid]").GetAttribute("aria-rowcount")));
        Assert.IsEmpty(viewer.FindAll(".bit-dfv-kwd"));

        viewer.Render(p => p.Add(c => c.Language, "csharp"));

        Assert.IsNull(Notice(viewer), "Nothing is compared: the lines are only colored.");
        viewer.WaitForAssertion(() => Assert.IsNotEmpty(viewer.FindAll(".bit-dfv-kwd")));
        Assert.AreEqual("public", viewer.Find(".bit-dfv-kwd").TextContent);
    }

    [TestMethod]
    public void AComparisonTheMaxCostCutShort_SaysItIsSimplified()
    {
        var original = string.Concat(Enumerable.Range(0, 60).Select(i => FormattableString.Invariant($"L{i % 4}\n")));
        var modified = string.Concat(Enumerable.Range(0, 60).Select(i => FormattableString.Invariant($"L{(i * 7) % 4}\n")));

        var viewer = RenderViewer(original, modified, p =>
        {
            p.Add(c => c.MaxCost, 1);
            p.Add(c => c.Classes, new() { Notice = "my-notice" });
            p.Add(c => c.Styles, new() { Notice = "color: red" });
        });

        Assert.IsTrue(viewer.Instance.Result.Approximate);
        var notice = viewer.Find(".bit-dfv-ntc");
        StringAssert.StartsWith(notice.TextContent, "Showing a simplified comparison");
        Assert.IsTrue(notice.ClassList.Contains("my-notice"));
        Assert.AreEqual("color: red", notice.GetAttribute("style"));

        // No limit: the full comparison, and no notice.
        viewer.Render(p => p.Add(c => c.MaxCost, 0));
        Assert.IsFalse(viewer.Instance.Result.Approximate);
        Assert.IsNull(Notice(viewer));
    }

    [TestMethod]
    public void TheMaxCost_IsTheComparisonsLimit_ByDefaultTheModelsOwn()
    {
        var viewer = RenderViewer("a\n", "b\n");

        Assert.AreEqual(BitDiffOptions.DefaultMaxCost, viewer.Instance.MaxCost);
        Assert.AreEqual(4_000_000, BitDiffOptions.DefaultMaxCost);
    }

    [TestMethod]
    public void MaxHighlightLength_DrawsALongerSidePlain_AndZeroSetsNoLimit()
    {
        var viewer = RenderViewer("public class A { }\n", "public class B { }\n", p => p.Add(c => c.Language, "csharp"));
        Assert.AreEqual(BitDiffViewer.DefaultMaxHighlightLength, viewer.Instance.MaxHighlightLength);
        Assert.IsNotEmpty(viewer.FindAll(".bit-dfv-kwd"));

        viewer.Render(p => p.Add(c => c.MaxHighlightLength, 5));
        Assert.IsEmpty(viewer.FindAll(".bit-dfv-kwd"));
        Assert.AreEqual("public class A { }", viewer.FindAll(".bit-dfv-old .bit-dfv-cod")[0].TextContent);

        viewer.Render(p => p.Add(c => c.MaxHighlightLength, 0));
        Assert.IsNotEmpty(viewer.FindAll(".bit-dfv-kwd"));
    }

    [TestMethod]
    public void ASideHighlightedAPartAtATime_EndsAsOneHighlightedAtOnce_ItsLinesDrawnPlainMeanwhileDrawnAgain()
    {
        // How WebAssembly highlights long texts: the first screen with the comparison, the rest in slices after it is drawn.
        // Comments over two lines, so spans run across the ends of lines and of the slices, and tabs on the longest line,
        // which is wider than it is long.
        var original = string.Concat(Enumerable.Range(1, 400).Select(i => FormattableString.Invariant(
            $"    /* step {i}\n{(i == 300 ? "\t\t\t" : "")}       of many */ var value{i} = Compute({i}); // {i}\n")));
        var result = BitDiff.Compare(original, original.Replace("Compute(7)", "Calculate(7)", StringComparison.Ordinal));

        var whole = _BitDiffViewerSide.Create(result, result.OriginalLines, result.OriginalEndsWithNewline, "csharp", 0, original: true);
        var side = _BitDiffViewerSide.Create(result, result.OriginalLines, result.OriginalEndsWithNewline, "csharp", 0, original: true,
                                             highlightedLines: 10);

        Assert.IsFalse(whole.Pending);
        Assert.IsTrue(side.Pending);
        Assert.IsTrue(side.IsHighlighted(9));
        Assert.IsFalse(side.IsHighlighted(799));

        Assert.IsNull(side.ColorsOf(799), "Drawn plain.");
        Assert.IsFalse(side.TakeRedraw(), "Its spans are not found yet.");

        // Its widths are found first, and it is drawn again for them, line 799 once more before its spans are found: only
        // that is what the redraw after it is for.
        while (side.WidthPending && side.TakeRedraw() is false) side.WorkFor(TimeSpan.Zero);
        Assert.AreEqual(whole.Width, side.Width);
        Assert.IsFalse(side.IsHighlighted(799));
        Assert.IsNull(side.ColorsOf(799));
        Assert.IsFalse(side.TakeRedraw());

        var slices = 0;
        while (side.Pending)
        {
            side.WorkFor(TimeSpan.Zero);
            slices++;
        }

        Assert.IsGreaterThan(1, slices);
        Assert.IsTrue(side.IsHighlighted(799));
        Assert.IsTrue(side.TakeRedraw());
        Assert.IsFalse(side.TakeRedraw(), "Drawn again once.");
        CollectionAssert.AreEqual(whole.Tokens, side.Tokens);
        CollectionAssert.AreEqual(whole.FirstToken, side.FirstToken);
        Assert.AreEqual(whole.Width, side.Width);
        Assert.AreEqual(whole.LastWidth, side.LastWidth);
    }

    [TestMethod]
    [DataRow("csharp", "using System;\n/* a comment\n   over lines */\npublic class A\n{\n    private string _s = @\"C:\\\n\"\"x\"\"\";\n    private string _r = \"\"\"\n        raw \"q\"\n        \"\"\";\n    #if DEBUG\n    void M() => Run(1.5e3, 'c'); // done\n    #endif\n}\n")]
    [DataRow("bash", "ls -la | grep x \\\n  --color=auto && echo \"$HOME ${PATH}\"\n# a note\nfor f in *.txt; do cat \"$f\"; done\n")]
    [DataRow("powershell", "Get-ChildItem -Recurse `\n  -Filter *.cs | Where-Object { $_.Length -gt 10 }\n<# a\n   block #>\n$x = @\"\nhere\n\"@\n")]
    [DataRow("razor", "@page \"/a\"\n<h1 class=\"t\">Hi @_name &amp; more</h1>\n<!-- a\n     note -->\n@code {\n    private string _name = \"x\";\n    /* kept\n       across */\n}\n<p>@(1 + 2)</p>\n")]
    [DataRow("diff", "diff --git a/x b/x\nindex 1..2 100644\n--- a/x\n+++ b/x\n@@ -1,3 +1,3 @@\n a\n--- removed\n+++ added\n c\nGIT binary patch\nliteral 12\nabc\n")]
    public void ASideHighlightedAStepAtATime_FindsTheSpansOfOnePass_ItsHighlightedLinesComplete(string language, string text)
    {
        var result = BitDiff.Compare(text, text);
        var whole = _BitDiffViewerSide.Create(result, result.OriginalLines, result.OriginalEndsWithNewline, language, 0, original: true);
        IList wholeTokens = whole.Tokens;
        Assert.IsGreaterThan(0, wholeTokens.Count, language);

        foreach (var step in new[] { 1, 2, 3, 7, 16, 64 })
        {
            var side = _BitDiffViewerSide.Create(result, result.OriginalLines, result.OriginalEndsWithNewline, language, 0, original: true,
                                                 highlightedLines: 0);
            IList tokens = side.Tokens;

            while (side.Pending)
            {
                side.WorkFor(TimeSpan.Zero, step);

                // The lines counted as highlighted have all their spans: the ones the whole highlighting found up to the next
                // line, and the first of each line where it says.
                var lines = side.HighlightedLines;
                var message = $"{language}, a step of {step}, {lines} lines";
                for (var t = 0; t < whole.FirstToken[lines]; t++) Assert.AreEqual(wholeTokens[t], tokens[t], message);
                CollectionAssert.AreEqual(whole.FirstToken[..lines], side.FirstToken[..lines], message);
            }

            Assert.AreEqual(whole.Lines.Count, side.HighlightedLines);
            CollectionAssert.AreEqual(wholeTokens, tokens, $"{language}, a step of {step}");
            CollectionAssert.AreEqual(whole.FirstToken, side.FirstToken, $"{language}, a step of {step}");
        }
    }

    [TestMethod]
    public void ASideOfAChangedText_KeepsTheColorsOfTheOneBefore_UntilItsOwnAreFound_AndItsWidth()
    {
        // What a Take does to the original on WebAssembly: a line in the middle becomes two, and the widest line, which a
        // tab makes wider than it is long, stays - and so the side is as wide from the start.
        var original = Code(400, i => i == 350 ? "\t\t\t\t" : "");
        var changed = original.Replace("var value200 = 200; // 200\n", "let changed = 1; // new\nlet another = 2; // new\n", StringComparison.Ordinal);
        var before = Side(original, "csharp");
        var whole = Side(changed, "csharp");
        var side = Side(changed, "csharp", highlightedLines: 10, before);

        Assert.IsTrue(side.Pending);
        Assert.AreEqual(before.Width, side.Width);
        Assert.AreEqual((side, 5), side.ColorsOf(5));
        Assert.AreEqual((before, 150), side.ColorsOf(150), "Above the change, a line is where it was.");
        Assert.IsNull(side.ColorsOf(199), "The changed line has no colors yet.");
        Assert.AreEqual((before, 299), side.ColorsOf(300), "Below the change, a line is as far from the end as it was.");

        // Another change meanwhile: the colors are still those of the side highlighted whole.
        var next = Side(changed + "// more\n", "csharp", highlightedLines: 10, side);
        Assert.AreEqual((before, 150), next.ColorsOf(150));

        Finish(side);
        AssertSame(whole, side);
        Assert.AreEqual((side, 300), side.ColorsOf(300));
    }

    [TestMethod]
    public void ASideTurnedNarrower_IsAsWideAsItsOwnLines_FromTheStart()
    {
        // Were it as wide as the one before until its lines are measured, it would stay scrolled past the end of them all.
        var before = Side(Code(400, i => i == 350 ? new string(' ', 400) : ""), "csharp");
        foreach (var text in new[] { Code(400, _ => ""), Code(400, i => i == 350 ? "\t\t" : "") })
        {
            var whole = Side(text, "csharp");
            var side = Side(text, "csharp", highlightedLines: 10, before);
            Assert.IsTrue(side.Pending);
            Assert.IsFalse(side.WidthPending);
            Assert.AreEqual(whole.Width, side.Width);

            Finish(side);
            AssertSame(whole, side);
        }
    }

    [TestMethod]
    public void ASideWhoseWidestLineIsPassedOnTheWay_IsDrawnAgainForItsWidthOnce_AndNotAtAllWithWrappedLines()
    {
        // Indented deeper and deeper, so nearly every step finds a wider line.
        var text = Code(4_000, i => new string('\t', i / 200));
        foreach (var widths in new[] { true, false })
        {
            var side = Side(text, null, highlightedLines: 10);
            var redraws = 0;
            while (side.Pending)
            {
                side.WorkFor(TimeSpan.Zero);
                if (side.TakeRedraw(widths)) redraws++;
            }

            Assert.AreEqual(widths ? 1 : 0, redraws);
            Assert.AreEqual(Side(text, null).Width, side.Width);
        }
    }

    [TestMethod]
    public void ASideDrawnBeforeItWasHighlightedWhole_LendsTheColorsItHad()
    {
        // The first text, highlighted half way, with nothing but the empty side before it.
        var text = Code(400, _ => "");
        var first = Side(text, "csharp", highlightedLines: 200, _BitDiffViewerSide.Empty);
        Assert.IsTrue(first.Pending);

        // A change taken: the lines colored so far keep their colors.
        var second = Side("// new\n" + text, "csharp", highlightedLines: 10, first);
        Assert.AreEqual((first, 150), second.ColorsOf(151));
        Assert.IsNull(second.ColorsOf(300), "It had none yet.");

        // And in another language.
        var other = Side(text, "javascript", highlightedLines: 10, first);
        Assert.AreEqual((first, 150), other.ColorsOf(150));

        // After another file, highlighted whole: the colors of the file drawn, not of the one before it.
        var file = Side(string.Concat(Enumerable.Range(1, 400).Select(i => FormattableString.Invariant($"int other{i};\n"))), "csharp");
        first = Side(text, "csharp", highlightedLines: 200, file);
        second = Side("// new\n" + text, "csharp", highlightedLines: 10, first);
        Assert.AreEqual((first, 150), second.ColorsOf(151));
    }

    [TestMethod]
    public void ChangesTakenOneAfterAnother_KeepTheColorsOfAllTheLinesBetweenThem()
    {
        // Each take puts a line in, further down each time, before the one before it is highlighted whole.
        var text = Code(400, _ => "");
        var whole = Side(text, "csharp");
        var side = whole;
        foreach (var (line, highlighted) in new[] { (100, 150), (200, 10), (300, 10) })
        {
            text = text.Replace(FormattableString.Invariant($"var value{line} ="), FormattableString.Invariant($"// new\nvar value{line} ="), StringComparison.Ordinal);
            side = Side(text, "csharp", highlighted, side);
            side.Drawn();
        }

        Assert.AreEqual((whole, 50), side.ColorsOf(50));
        Assert.AreEqual((whole, 350), side.ColorsOf(353));
        Finish(side);
        AssertSame(Side(text, "csharp"), side);

        // Two of them: the lines between them are where neither end of the first text has them, but the side between has.
        var one = Side("// new\n" + Code(400, _ => ""), "csharp", highlightedLines: 350, whole);
        var two = Side("// new\n" + Code(400, _ => "").Replace("var value300 =", "// new\nvar value300 =", StringComparison.Ordinal), "csharp", highlightedLines: 10, one);
        two.Drawn();
        Assert.AreEqual((one, 200), two.ColorsOf(200));
        Assert.AreEqual((whole, 398), two.ColorsOf(400));
    }

    [TestMethod]
    public void VeryLongLines_AreHighlightedUpToALengthBeforeTheSideIsDrawn_AndDrawnAgainOnceAllInViewAre()
    {
        var text = string.Concat(Enumerable.Range(1, 20).Select(i => string.Concat(Enumerable.Repeat(FormattableString.Invariant($"var v{i} = 1; "), 400)) + "\n"));
        var result = BitDiff.Compare(text, text);
        var side = _BitDiffViewerSide.Create(result, result.OriginalLines, result.OriginalEndsWithNewline, "csharp", 0, original: true,
                                             highlightedLines: 100, text: text, highlightedLength: 10_000);

        Assert.IsTrue(side.Pending);
        Assert.AreEqual(2, side.HighlightedLines);

        for (var line = 0; line < 10; line++) side.ColorsOf(line);
        while (side.HighlightedLines < 5) side.WorkFor(TimeSpan.Zero);
        Assert.IsFalse(side.TakeRedraw(partial: false), "Some of the lines drawn are still without their colors.");
        while (side.HighlightedLines < 10) side.WorkFor(TimeSpan.Zero);
        Assert.IsTrue(side.TakeRedraw(partial: false));

        Finish(side);
        AssertSame(Side(text, "csharp"), side);
    }

    [TestMethod]
    public void TheSideWorkedOnNext_IsOneNotMeasuredYet_ThenTheOneWithFewerLinesHighlighted()
    {
        // The original drawn plain, as past the MaxHighlightLength, counts all its lines as highlighted.
        var text = Code(2_000, _ => "\t");
        var plain = Side(text, null, highlightedLines: 10);
        var colored = Side(text, "csharp", highlightedLines: 10);

        Assert.AreSame(plain, _BitDiffViewerSide.Next(plain, colored));
        Finish(plain);
        Assert.AreSame(colored, _BitDiffViewerSide.Next(plain, colored));
        Assert.AreSame(colored, _BitDiffViewerSide.Next(colored, plain));

        var ahead = Side(text, "csharp", highlightedLines: 10);
        while (colored.WidthPending && colored.TakeRedraw() is false) colored.WorkFor(TimeSpan.Zero);
        while (ahead.HighlightedLines < 100) ahead.WorkFor(TimeSpan.Zero);
        Assert.AreSame(colored, _BitDiffViewerSide.Next(ahead, colored));
        Assert.AreSame(colored, _BitDiffViewerSide.Next(colored, ahead));
    }

    [TestMethod]
    public void ASideOfTheSameText_TakesOverWhatWasFound_AndFindsTheRest()
    {
        // The other side of a change taken or reverted.
        var text = Code(400, i => i == 350 ? "\t" : "");
        var whole = Side(text, "csharp");
        var again = Side(text, "csharp", highlightedLines: 10, whole);
        Assert.IsFalse(again.Pending);
        AssertSame(whole, again);

        // One still being highlighted goes on from where it was.
        var part = Side(text, "csharp", highlightedLines: 10);
        while (part.HighlightedLines < 100) part.WorkFor(TimeSpan.Zero);
        var rest = Side(text, "csharp", highlightedLines: 10, part);
        Assert.IsTrue(rest.Pending);
        Assert.IsGreaterThanOrEqualTo(100, rest.HighlightedLines);
        Finish(rest);
        AssertSame(whole, rest);
    }

    [TestMethod]
    public void ASideInAnotherLanguage_KeepsItsWidth_AndTheColorsOfTheOneBefore_UntilItsOwnAreFound()
    {
        var text = Code(400, i => i == 350 ? "\t\t\t" : "");
        var before = Side(text, "csharp");
        var side = Side(text, "javascript", highlightedLines: 10, before);

        Assert.AreEqual(before.Width, side.Width);
        Assert.AreEqual((side, 5), side.ColorsOf(5));
        Assert.AreEqual((before, 300), side.ColorsOf(300));

        Finish(side);
        AssertSame(Side(text, "javascript"), side);

        // No language draws the lines plain at once.
        var plain = Side(text, null, highlightedLines: 10, before);
        Assert.IsFalse(plain.Pending);
        Assert.IsEmpty(plain.Tokens);
        Assert.AreEqual((plain, 300), plain.ColorsOf(300));
    }

    [TestMethod]
    public void TheCodeOfARazorFile_IsHighlightedAPartAtATimeToo()
    {
        // The @code of a file may be nearly all of it.
        var text = $"<h1>Hi</h1>\n@code {{\n{Code(400, _ => "    ")}}}\n<p>@(1 + 2)</p>\n";
        var side = Side(text, "razor", highlightedLines: 10);

        Assert.IsTrue(side.Pending);
        Assert.IsLessThan(20, side.HighlightedLines);

        Finish(side);
        AssertSame(Side(text, "razor"), side);
    }

    private static string Code(int lines, Func<int, string> indent) => string.Concat(Enumerable.Range(1, lines).Select(i =>
        FormattableString.Invariant($"{indent(i)}var value{i} = {i}; // {i}\n")));

    private static _BitDiffViewerSide Side(string text, string? language, int highlightedLines = int.MaxValue, _BitDiffViewerSide? before = null)
    {
        var result = BitDiff.Compare(text, text);
        return _BitDiffViewerSide.Create(result, result.OriginalLines, result.OriginalEndsWithNewline, language, 0, original: true,
                                         highlightedLines, text, before);
    }

    private static void Finish(_BitDiffViewerSide side)
    {
        while (side.Pending) side.WorkFor(TimeSpan.Zero);
    }

    private static void AssertSame(_BitDiffViewerSide expected, _BitDiffViewerSide side)
    {
        CollectionAssert.AreEqual(expected.Tokens, side.Tokens);
        CollectionAssert.AreEqual(expected.FirstToken, side.FirstToken);
        Assert.AreEqual(expected.HighlightedLines, side.HighlightedLines);
        Assert.AreEqual(expected.Width, side.Width);
        Assert.AreEqual(expected.LastWidth, side.LastWidth);
    }

    [TestMethod]
    public void WordWrap_WrapsTheLines_WithNoScrollBars_AndRowsTheListMeasures()
    {
        var viewer = RenderViewer("one\ntwo\n", "one\n2\n", p =>
        {
            p.Add(c => c.WordWrap, true);
            p.Add(c => c.LineHeight, 24f);
        });

        Assert.IsTrue(viewer.Find(".bit-dfv").ClassList.Contains("bit-dfv-wrp"));
        Assert.IsEmpty(viewer.FindAll(".bit-dfv-hsb"));
        // The rows have no height of their own: each is as high as what it holds.
        Assert.IsFalse((viewer.Find(".bit-dfv-row").GetAttribute("style") ?? "").Contains("height:", StringComparison.Ordinal));

        viewer.Render(p => p.Add(c => c.WordWrap, false));
        Assert.IsFalse(viewer.Find(".bit-dfv").ClassList.Contains("bit-dfv-wrp"));
        Assert.AreEqual(2, viewer.FindAll(".bit-dfv-hsb").Count);
        StringAssert.Contains(viewer.Find(".bit-dfv-row").GetAttribute("style"), "height:24px");
    }

    [TestMethod]
    public void WordWrap_TurnedOn_TakesBackTheSideScrollTheScriptSet()
    {
        int Syncs() => Context.JSInterop.Invocations.Count(i => i.Identifier == "BitBlazorUI.DiffViewer.sync");

        var viewer = RenderViewer("one\n", "two\n");
        Assert.AreEqual(0, Syncs());

        // The bars go, and so does the offset of the text they scrolled; and back again, the new bars start unscrolled.
        viewer.Render(p => p.Add(c => c.WordWrap, true));
        Assert.AreEqual(1, Syncs());

        viewer.Render(p => p.Add(c => c.Modified, "three\n"));
        Assert.AreEqual(1, Syncs());

        viewer.Render(p => p.Add(c => c.WordWrap, false));
        Assert.AreEqual(2, Syncs());
    }
}
