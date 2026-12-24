using System;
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
/// MaxCost cut short; MaxHighlightLength; and WordWrap.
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
