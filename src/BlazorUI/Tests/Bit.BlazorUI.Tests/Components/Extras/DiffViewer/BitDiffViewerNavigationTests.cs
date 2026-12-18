using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.DiffViewer;

/// <summary>
/// BitDiffViewer's navigation and folding (BL-55 stage 3): the summary and its buttons, what describes the grid, the moves
/// to the next and the previous change from the row the user is on with their wrap and their words in the live region, the
/// keys the script hands over, and the folds of the unchanged lines - their context, their steps and showing them all.
/// </summary>
[TestClass]
public class BitDiffViewerNavigationTests : BunitTestContext
{
    // Three changes: line 2 and line 6 changed, line 8 added. Side by side, their first rows are 1, 5 and 7.
    private const string Original = "a\nb\nc\nd\ne\nf\ng\n";
    private const string Modified = "a\nB\nc\nd\ne\nF\ng\nh\n";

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

    // Makes the list's browser side report a viewport, which initializes it: only then does it move the focus, and draw the
    // rows of a viewport this high (an uninitialized list draws a first screen of rows only).
    private void SetupViewport(double viewportSize = 400)
    {
        Context.JSInterop.Setup<BitVirtualizeMetrics?>("BitBlazorUI.Virtualize.setup", _ => true)
                         .SetResult(new BitVirtualizeMetrics { ViewportSize = viewportSize, ScrollOffset = 0 });
    }

    private static string Lines(int count, Func<int, string>? line = null) =>
        string.Concat(Enumerable.Range(1, count).Select(i => (line ?? (n => FormattableString.Invariant($"line {n}")))(i) + "\n"));

    // The row the grid's roving tabindex is on, by its place among the rows (from 0); -1 for none drawn.
    private static int CurrentRow(IRenderedComponent<BitDiffViewer> viewer)
    {
        var row = viewer.FindAll("[role=row]").FirstOrDefault(r => r.GetAttribute("tabindex") == "0");
        return row is null ? -1 : int.Parse(row.GetAttribute("aria-rowindex")!, CultureInfo.InvariantCulture) - 1;
    }

    private static List<string> FoldTexts(IRenderedComponent<BitDiffViewer> viewer) =>
        viewer.FindAll(".bit-dfv-fld").Select(f => f.QuerySelector(".bit-dfv-fal")!.TextContent).ToList();

    [TestMethod]
    public void TheSummary_CountsTheChangesAndTheLines_WithTheirWordsForAScreenReader()
    {
        var viewer = RenderViewer(Original, Modified);

        var summary = viewer.Find(".bit-dfv-sum");
        Assert.AreEqual("3 changes", summary.QuerySelector(".bit-dfv-scn")!.TextContent);
        Assert.AreEqual("+3", summary.QuerySelector(".bit-dfv-sad")!.TextContent);
        Assert.AreEqual("-2", summary.QuerySelector(".bit-dfv-srm")!.TextContent);
        Assert.AreEqual("true", summary.QuerySelector(".bit-dfv-sad")!.GetAttribute("aria-hidden"));
        Assert.AreEqual("true", summary.QuerySelector(".bit-dfv-srm")!.GetAttribute("aria-hidden"));
        Assert.AreEqual("3 added, 2 removed", summary.QuerySelector(".bit-dfv-srt")!.TextContent);

        var previous = summary.QuerySelector(".bit-dfv-pcb")!;
        var next = summary.QuerySelector(".bit-dfv-ncb")!;
        Assert.AreEqual("Previous change", previous.GetAttribute("aria-label"));
        Assert.AreEqual("Shift+F7", previous.GetAttribute("aria-keyshortcuts"));
        Assert.AreEqual("Next change", next.GetAttribute("aria-label"));
        Assert.AreEqual("F7", next.GetAttribute("aria-keyshortcuts"));

        viewer.Render(p => p.Add(c => c.Modified, Original.Replace("b", "B")));
        Assert.AreEqual("1 change", viewer.Find(".bit-dfv-scn").TextContent);
    }

    [TestMethod]
    public void TheSummary_IsLeftOut_ByShowSummary_AndForTwoEqualTexts_WhichSayNoChangesInstead()
    {
        var viewer = RenderViewer(Original, Modified, p => p.Add(c => c.ShowSummary, false));
        Assert.AreEqual(0, viewer.FindAll(".bit-dfv-sum").Count);

        viewer.Render(p =>
        {
            p.Add(c => c.ShowSummary, true);
            p.Add(c => c.Modified, Original);
        });
        Assert.AreEqual(0, viewer.FindAll(".bit-dfv-sum").Count);
        Assert.AreEqual("No changes", viewer.Find(".bit-dfv-noc").TextContent);
    }

    [TestMethod]
    public void TheGrid_IsDescribedByTheSummaryAndTheKeys()
    {
        var viewer = RenderViewer(Original, Modified, p => p.Add(c => c.Id, "cmp"));

        var grid = viewer.Find("[role=grid]");
        Assert.AreEqual("cmp-dsc", grid.GetAttribute("aria-describedby"));

        var description = viewer.Find("#cmp-dsc");
        Assert.IsTrue(description.HasAttribute("hidden"));
        Assert.AreEqual("3 changes, 3 added, 2 removed. F7 and Shift+F7 go to the next and the previous change.", description.TextContent);

        viewer.Render(p => p.Add(c => c.Modified, Original));
        Assert.AreEqual("No changes", viewer.Find("#cmp-dsc").TextContent);
    }

    [TestMethod]
    public void TheLiveRegion_IsThereFromTheFirstRender_AndSaysNothingYet()
    {
        var viewer = RenderViewer(Original, Modified);

        var live = viewer.Find(".bit-dfv-liv");
        Assert.AreEqual("status", live.GetAttribute("role"));
        Assert.AreEqual("", live.TextContent);
    }

    [TestMethod]
    public async Task GoToNextChange_StepsThroughTheChanges_AndFromTheLastOnToTheFirst_SayingSo()
    {
        var viewer = RenderViewer(Original, Modified);

        await viewer.InvokeAsync(() => viewer.Instance.GoToNextChangeAsync());
        Assert.AreEqual("Change 1 of 3: line 2 removed, line 2 added.", viewer.Instance.Announcement);
        Assert.AreEqual(1, CurrentRow(viewer));
        Assert.AreEqual(viewer.Instance.Announcement, viewer.Find(".bit-dfv-liv").TextContent.TrimEnd(' '));

        await viewer.InvokeAsync(() => viewer.Instance.GoToNextChangeAsync());
        Assert.AreEqual("Change 2 of 3: line 6 removed, line 6 added.", viewer.Instance.Announcement);
        Assert.AreEqual(5, CurrentRow(viewer));

        await viewer.InvokeAsync(() => viewer.Instance.GoToNextChangeAsync());
        Assert.AreEqual("Change 3 of 3: line 8 added.", viewer.Instance.Announcement);
        Assert.AreEqual(7, CurrentRow(viewer));

        await viewer.InvokeAsync(() => viewer.Instance.GoToNextChangeAsync());
        Assert.AreEqual("Change 1 of 3: line 2 removed, line 2 added. Back at the first change.", viewer.Instance.Announcement);
        Assert.AreEqual(1, CurrentRow(viewer));
    }

    [TestMethod]
    public async Task GoToPreviousChange_StartsAtTheLastChange_AndFromTheFirstGoesBackToTheLast_SayingSo()
    {
        var viewer = RenderViewer(Original, Modified);

        await viewer.InvokeAsync(() => viewer.Instance.GoToPreviousChangeAsync());
        Assert.AreEqual("Change 3 of 3: line 8 added.", viewer.Instance.Announcement, "No row yet: the last change, not a wrap.");

        await viewer.InvokeAsync(() => viewer.Instance.GoToPreviousChangeAsync());
        await viewer.InvokeAsync(() => viewer.Instance.GoToPreviousChangeAsync());
        Assert.AreEqual("Change 1 of 3: line 2 removed, line 2 added.", viewer.Instance.Announcement);

        await viewer.InvokeAsync(() => viewer.Instance.GoToPreviousChangeAsync());
        Assert.AreEqual("Change 3 of 3: line 8 added. Back at the last change.", viewer.Instance.Announcement);
        Assert.AreEqual(7, CurrentRow(viewer));
    }

    [TestMethod]
    public async Task AChangeOfManyLines_IsSaidAsARangeOfEachSide()
    {
        var viewer = RenderViewer("a\nb\nc\nd\n", "a\nx\ny\nz\nd\n", p => p.Add(c => c.View, BitDiffView.Inline));

        await viewer.InvokeAsync(() => viewer.Instance.GoToNextChangeAsync());
        Assert.AreEqual("Change 1 of 1: lines 2 to 3 removed, lines 2 to 4 added.", viewer.Instance.Announcement);
        Assert.AreEqual(1, CurrentRow(viewer));
    }

    [TestMethod]
    public async Task TheKeys_GoFromTheRowTheyWerePressedOn_AndTakeTheFocusThereFromTheGridOnly()
    {
        SetupViewport();
        var viewer = RenderViewer(Original, Modified);

        // F7 on row 3 (line d): the next change is the one on row 5.
        await viewer.InvokeAsync(() => viewer.Instance._GoToChange(true, 3, true));
        Assert.AreEqual(5, CurrentRow(viewer));
        Assert.AreEqual(5, Convert.ToInt32(Context.JSInterop.Invocations["BitBlazorUI.Virtualize.focusIndex"][^1].Arguments[1], CultureInfo.InvariantCulture));

        // Shift+F7 on row 3, pressed on the summary's button: the change before it, and the focus stays on the button.
        var focuses = Context.JSInterop.Invocations["BitBlazorUI.Virtualize.focusIndex"].Count;
        await viewer.InvokeAsync(() => viewer.Instance._GoToChange(false, 3, false));
        Assert.AreEqual(1, CurrentRow(viewer));
        Assert.AreEqual(focuses, Context.JSInterop.Invocations["BitBlazorUI.Virtualize.focusIndex"].Count);
    }

    [TestMethod]
    public async Task AKeyPressedBeforeTheFocusReachedTheLastMove_GoesOnFromThatMove()
    {
        var viewer = RenderViewer(Original, Modified);

        // F7 twice on row 3, the second press sent before the focus left it: the second goes on to the third change.
        await viewer.InvokeAsync(() => viewer.Instance._GoToChange(true, 3, true));
        await viewer.InvokeAsync(() => viewer.Instance._GoToChange(true, 3, true));
        Assert.AreEqual(7, CurrentRow(viewer));

        // Once the focus is reported on a row, the keys go from the row they are pressed on again.
        await viewer.InvokeAsync(() => viewer.Instance._RowFocused(7));
        await viewer.InvokeAsync(() => viewer.Instance._GoToChange(false, 2, true));
        Assert.AreEqual(1, CurrentRow(viewer));
    }

    [TestMethod]
    public async Task TheButtons_GoFromTheRowTheFocusWentToLast()
    {
        var viewer = RenderViewer(Original, Modified);

        await viewer.InvokeAsync(() => viewer.Instance._RowFocused(6));
        await viewer.Find(".bit-dfv-ncb").ClickAsync(new());
        Assert.AreEqual("Change 3 of 3: line 8 added.", viewer.Instance.Announcement);

        await viewer.Find(".bit-dfv-pcb").ClickAsync(new());
        Assert.AreEqual("Change 2 of 3: line 6 removed, line 6 added.", viewer.Instance.Announcement);

        // A row outside the grid is no row.
        await viewer.InvokeAsync(() => viewer.Instance._RowFocused(80));
        await viewer.Find(".bit-dfv-ncb").ClickAsync(new());
        Assert.AreEqual("Change 3 of 3: line 8 added.", viewer.Instance.Announcement);
    }

    [TestMethod]
    public async Task WithNoChanges_AMoveSaysSo_AndTheSameWordsAreSpelledApartToBeSaidAgain()
    {
        var viewer = RenderViewer(Original, Original);

        await viewer.InvokeAsync(() => viewer.Instance._GoToChange(true, -1, true));
        var first = viewer.Find(".bit-dfv-liv").TextContent;

        await viewer.InvokeAsync(() => viewer.Instance._GoToChange(true, -1, true));
        var second = viewer.Find(".bit-dfv-liv").TextContent;

        Assert.AreEqual("No changes", viewer.Instance.Announcement);
        Assert.AreNotEqual(first, second);
        Assert.AreEqual(first.TrimEnd(' '), second.TrimEnd(' '));
    }

    [TestMethod]
    public void CollapseUnchanged_FoldsEachRunToItsContext_WithOneRowForTheRest()
    {
        var original = Lines(100);
        var viewer = RenderViewer(original, original.Replace("line 50\n", "LINE 50\n"), p => p.Add(c => c.CollapseUnchanged, true));

        // Lines 1 to 46 folded, 47 to 49 kept above the change, 51 to 53 below it, 54 to 100 folded.
        Assert.AreEqual("9", viewer.Find("[role=grid]").GetAttribute("aria-rowcount"));
        CollectionAssert.AreEqual(new[] { "46 unchanged lines", "47 unchanged lines" }, FoldTexts(viewer));

        var rows = viewer.FindAll("[role=row]");
        Assert.IsNotNull(rows[0].QuerySelector(".bit-dfv-fld"));
        Assert.AreEqual("47", rows[1].QuerySelector(".bit-dfv-ono .bit-dfv-lno")!.TextContent);
        Assert.AreEqual("53", rows[7].QuerySelector(".bit-dfv-ono .bit-dfv-lno")!.TextContent);
        Assert.IsNotNull(rows[8].QuerySelector(".bit-dfv-fld"));

        // A fold is one cell across the row, and its button showing all its lines says how many.
        Assert.AreEqual(1, rows[0].Children.Length);
        Assert.AreEqual("gridcell", rows[0].Children[0].GetAttribute("role"));
        var all = rows[0].QuerySelector(".bit-dfv-fal")!;
        Assert.AreEqual("Show the 46 unchanged lines", all.GetAttribute("aria-label"));
        Assert.AreEqual("-1", all.GetAttribute("tabindex"));
    }

    [TestMethod]
    public void AFold_StepsOnlyFromTheEndsThatHaveLinesBeyondThem()
    {
        var original = Lines(100);
        var modified = original.Replace("line 30\n", "LINE 30\n").Replace("line 70\n", "LINE 70\n");
        var viewer = RenderViewer(original, modified, p => p.Add(c => c.CollapseUnchanged, true));

        var folds = viewer.FindAll(".bit-dfv-fld");
        Assert.AreEqual(3, folds.Count);

        // At the start, only up from the lines below it; between two changes, both; at the end, only down.
        CollectionAssert.AreEqual(new[] { "Show 20 more lines up" }, folds[0].QuerySelectorAll(".bit-dfv-fxb").Select(b => b.GetAttribute("aria-label")).ToArray());
        CollectionAssert.AreEqual(new[] { "Show 20 more lines down", "Show 20 more lines up" }, folds[1].QuerySelectorAll(".bit-dfv-fxb").Select(b => b.GetAttribute("aria-label")).ToArray());
        CollectionAssert.AreEqual(new[] { "Show 20 more lines down" }, folds[2].QuerySelectorAll(".bit-dfv-fxb").Select(b => b.GetAttribute("aria-label")).ToArray());
        Assert.AreEqual("true", folds[0].QuerySelector(".bit-dfv-fxb span")!.GetAttribute("aria-hidden"));
    }

    [TestMethod]
    public void TheRunAfterLinesInsertedAtTheTop_KeepsItsContextAndStepsDown()
    {
        // The run starts at the original's first line, and still has a change above it.
        var original = Lines(30);
        var viewer = RenderViewer(original, "new\n" + original, p => p.Add(c => c.CollapseUnchanged, true));

        // The added line, three lines kept under it, the fold.
        Assert.AreEqual("5", viewer.Find("[role=grid]").GetAttribute("aria-rowcount"));
        CollectionAssert.AreEqual(new[] { "27 unchanged lines" }, FoldTexts(viewer));
        CollectionAssert.AreEqual(new[] { "Show 20 more lines down" }, viewer.FindAll(".bit-dfv-fxb").Select(b => b.GetAttribute("aria-label")).ToArray());
    }

    [TestMethod]
    public void TheRunBeforeLinesAddedAtTheEnd_KeepsItsContextAndStepsUp()
    {
        // The run ends at the original's last line, and still has a change below it.
        var original = Lines(30);
        var viewer = RenderViewer(original, original + "new\n", p => p.Add(c => c.CollapseUnchanged, true));

        // The fold, three lines kept over the added line, the added line.
        Assert.AreEqual("5", viewer.Find("[role=grid]").GetAttribute("aria-rowcount"));
        CollectionAssert.AreEqual(new[] { "27 unchanged lines" }, FoldTexts(viewer));
        CollectionAssert.AreEqual(new[] { "Show 20 more lines up" }, viewer.FindAll(".bit-dfv-fxb").Select(b => b.GetAttribute("aria-label")).ToArray());
    }

    [TestMethod]
    public void AStep_ShowsTwentyMoreLines_AndAFoldOfNoMoreThanAStepHasNoSteps()
    {
        SetupViewport(4000);
        var original = Lines(100);
        var viewer = RenderViewer(original, original.Replace("line 50\n", "LINE 50\n"), p => p.Add(c => c.CollapseUnchanged, true));

        viewer.FindAll(".bit-dfv-fld")[0].QuerySelector(".bit-dfv-fxb")!.Click();
        Assert.AreEqual("20 unchanged lines shown.", viewer.Instance.Announcement);
        Assert.AreEqual("26 unchanged lines", FoldTexts(viewer)[0]);
        Assert.AreEqual(0, CurrentRow(viewer), "The fold stays on its row, the lines shown come under it.");

        viewer.FindAll(".bit-dfv-fld")[0].QuerySelector(".bit-dfv-fxb")!.Click();
        Assert.AreEqual("6 unchanged lines", FoldTexts(viewer)[0]);
        Assert.AreEqual(0, viewer.FindAll(".bit-dfv-fld")[0].QuerySelectorAll(".bit-dfv-fxb").Length);

        // Down, the fold moves down under the lines it showed.
        viewer.FindAll(".bit-dfv-fld")[^1].QuerySelector(".bit-dfv-fxb")!.Click();
        Assert.AreEqual("27 unchanged lines", FoldTexts(viewer)[^1]);
        var lastFold = viewer.FindAll("[role=row]").Last(r => r.QuerySelector(".bit-dfv-fld") is not null);
        Assert.AreEqual(int.Parse(lastFold.GetAttribute("aria-rowindex")!, CultureInfo.InvariantCulture) - 1, CurrentRow(viewer));
    }

    [TestMethod]
    public void AStepThatWouldLeaveOneLine_ShowsThemAll()
    {
        // 24 lines before the change: 3 kept, 21 folded, and a step of 20 would leave one.
        var original = Lines(30);
        var viewer = RenderViewer(original, original.Replace("line 25\n", "LINE 25\n"), p => p.Add(c => c.CollapseUnchanged, true));
        Assert.AreEqual("21 unchanged lines", FoldTexts(viewer)[0]);

        viewer.Find(".bit-dfv-fxb").Click();
        Assert.AreEqual("21 unchanged lines shown.", viewer.Instance.Announcement);
        CollectionAssert.AreEqual(new[] { "2 unchanged lines" }, FoldTexts(viewer), "Only the fold after the change is left.");
    }

    [TestMethod]
    public async Task ShowingAll_ByAClickOrEnter_PutsTheCurrentRowOnTheFirstLineShown()
    {
        var original = Lines(100);
        var viewer = RenderViewer(original, original.Replace("line 50\n", "LINE 50\n"), p => p.Add(c => c.CollapseUnchanged, true));

        viewer.FindAll(".bit-dfv-fal")[0].Click();
        Assert.AreEqual("46 unchanged lines shown.", viewer.Instance.Announcement);
        Assert.AreEqual("54", viewer.Find("[role=grid]").GetAttribute("aria-rowcount"), "49 lines, the change, three lines and the last fold.");
        Assert.AreEqual(0, CurrentRow(viewer));

        // Enter on the fold's row (the last row): the script names the row, and every line comes back.
        await viewer.InvokeAsync(() => viewer.Instance._Expand(53));
        Assert.AreEqual("47 unchanged lines shown.", viewer.Instance.Announcement);
        Assert.AreEqual("100", viewer.Find("[role=grid]").GetAttribute("aria-rowcount"));

        // A row that is no fold opens nothing.
        await viewer.InvokeAsync(() => viewer.Instance._Expand(4));
        Assert.AreEqual("47 unchanged lines shown.", viewer.Instance.Announcement);
    }

    [TestMethod]
    public void ARunHidingFewerThanTwoLines_IsNotFolded_AndContextLinesSetsWhatIsKept()
    {
        // Four lines before the first change and seven between the changes: three kept would fold one line of each, so
        // neither is folded; the seven after the last change keep three and fold four.
        var original = Lines(20);
        var modified = original.Replace("line 5\n", "LINE 5\n").Replace("line 13\n", "LINE 13\n");
        var viewer = RenderViewer(original, modified, p => p.Add(c => c.CollapseUnchanged, true));

        CollectionAssert.AreEqual(new[] { "4 unchanged lines" }, FoldTexts(viewer));

        viewer.Render(p => p.Add(c => c.ContextLines, 1));
        CollectionAssert.AreEqual(new[] { "3 unchanged lines", "5 unchanged lines", "6 unchanged lines" }, FoldTexts(viewer));

        viewer.Render(p => p.Add(c => c.ContextLines, 0));
        CollectionAssert.AreEqual(new[] { "4 unchanged lines", "7 unchanged lines", "7 unchanged lines" }, FoldTexts(viewer));
    }

    [TestMethod]
    public void TwoEqualTexts_FoldToOneRow_WithNoSteps()
    {
        var text = Lines(30);
        var viewer = RenderViewer(text, text, p => p.Add(c => c.CollapseUnchanged, true));

        Assert.AreEqual("1", viewer.Find("[role=grid]").GetAttribute("aria-rowcount"));
        CollectionAssert.AreEqual(new[] { "30 unchanged lines" }, FoldTexts(viewer));
        Assert.AreEqual(0, viewer.FindAll(".bit-dfv-fxb").Count);
    }

    [TestMethod]
    public void ANewComparison_FoldsEveryRunAgain_AndSoDoesFoldingTurnedOnAgain()
    {
        var original = Lines(100);
        var viewer = RenderViewer(original, original.Replace("line 50\n", "LINE 50\n"), p => p.Add(c => c.CollapseUnchanged, true));

        viewer.FindAll(".bit-dfv-fal")[0].Click();
        Assert.AreEqual("54", viewer.Find("[role=grid]").GetAttribute("aria-rowcount"));

        viewer.Render(p => p.Add(c => c.Modified, original.Replace("line 50\n", "LINE FIFTY\n")));
        Assert.AreEqual("9", viewer.Find("[role=grid]").GetAttribute("aria-rowcount"));

        viewer.FindAll(".bit-dfv-fal")[0].Click();
        viewer.Render(p => p.Add(c => c.CollapseUnchanged, false));
        Assert.AreEqual("100", viewer.Find("[role=grid]").GetAttribute("aria-rowcount"));

        viewer.Render(p => p.Add(c => c.CollapseUnchanged, true));
        Assert.AreEqual("9", viewer.Find("[role=grid]").GetAttribute("aria-rowcount"));
    }

    [TestMethod]
    public async Task AMoveToAChange_LandsOnItsRowAmongTheFolds()
    {
        var original = Lines(100);
        var modified = original.Replace("line 30\n", "LINE 30\n").Replace("line 70\n", "LINE 70\n");
        var viewer = RenderViewer(original, modified, p => p.Add(c => c.CollapseUnchanged, true));

        // A fold, three lines, the change (row 4), three lines, a fold, three lines, the change (row 12).
        await viewer.InvokeAsync(() => viewer.Instance.GoToNextChangeAsync());
        Assert.AreEqual(4, CurrentRow(viewer));
        Assert.AreEqual("Change 1 of 2: line 30 removed, line 30 added.", viewer.Instance.Announcement);

        await viewer.InvokeAsync(() => viewer.Instance.GoToNextChangeAsync());
        Assert.AreEqual(12, CurrentRow(viewer));
    }

    [TestMethod]
    public void Inline_FoldsTheSameRuns()
    {
        var original = Lines(100);
        var viewer = RenderViewer(original, original.Replace("line 50\n", "LINE 50\n"), p =>
        {
            p.Add(c => c.CollapseUnchanged, true);
            p.Add(c => c.View, BitDiffView.Inline);
        });

        CollectionAssert.AreEqual(new[] { "46 unchanged lines", "47 unchanged lines" }, FoldTexts(viewer));
        Assert.AreEqual("10", viewer.Find("[role=grid]").GetAttribute("aria-rowcount"));
    }

    [TestMethod]
    public void RenderedStatically_NothingIsFolded_AndThereAreNoButtonsAndNoLiveRegion()
    {
        Context.SetRendererInfo(new RendererInfo("Static", isInteractive: false));

        var original = Lines(100);
        var viewer = RenderViewer(original, original.Replace("line 50\n", "LINE 50\n"), p => p.Add(c => c.CollapseUnchanged, true));

        // Nothing could show a fold's lines again there, so every line is drawn.
        Assert.AreEqual(0, viewer.FindAll(".bit-dfv-fld").Count);
        Assert.AreEqual("100", viewer.Find("[role=grid]").GetAttribute("aria-rowcount"));
        Assert.IsTrue(viewer.FindAll(".bit-dfv-cod").Any(c => c.TextContent == "line 20"));
        Assert.AreEqual(0, viewer.FindAll("button").Count);
        Assert.AreEqual(0, viewer.FindAll(".bit-dfv-liv").Count);
        Assert.AreEqual("1 change", viewer.Find(".bit-dfv-scn").TextContent);
        Assert.AreEqual("1 change, 1 added, 1 removed.", viewer.Find("[hidden]").TextContent, "No keys where nothing answers them.");
    }

    [TestMethod]
    public void TheWords_AreTheStrings()
    {
        var original = Lines(100);
        var viewer = RenderViewer(original, original.Replace("line 50\n", "LINE 50\n"), p =>
        {
            p.Add(c => c.CollapseUnchanged, true);
            p.Add(c => c.Strings, new BitDiffViewerStrings
            {
                OneChange = "one edit",
                LineCounts = "{0} in, {1} out",
                UnchangedLines = "{0} same",
                ShowUnchangedLines = "open {0}",
                ExpandUp = "{0} up",
                NextChange = "onward",
            });
        });

        Assert.AreEqual("one edit", viewer.Find(".bit-dfv-scn").TextContent);
        Assert.AreEqual("1 in, 1 out", viewer.Find(".bit-dfv-sum .bit-dfv-srt").TextContent);
        Assert.AreEqual("46 same", FoldTexts(viewer)[0]);
        Assert.AreEqual("open 46", viewer.Find(".bit-dfv-fal").GetAttribute("aria-label"));
        Assert.AreEqual("20 up", viewer.Find(".bit-dfv-fxb").GetAttribute("aria-label"));
        Assert.AreEqual("onward", viewer.Find(".bit-dfv-ncb").GetAttribute("aria-label"));
    }

    [TestMethod]
    public void TheSummaryAndTheFolds_TakeTheirClassesAndStyles()
    {
        var original = Lines(100);
        var viewer = RenderViewer(original, original.Replace("line 50\n", "LINE 50\n"), p =>
        {
            p.Add(c => c.CollapseUnchanged, true);
            p.Add(c => c.Classes, new() { Summary = "c-sum", Fold = "c-fld" });
            p.Add(c => c.Styles, new() { Summary = "color: red", Fold = "color: blue" });
        });

        Assert.IsTrue(viewer.Find(".bit-dfv-sum").ClassList.Contains("c-sum"));
        Assert.AreEqual("color: red", viewer.Find(".bit-dfv-sum").GetAttribute("style"));
        Assert.IsTrue(viewer.FindAll(".bit-dfv-fld").All(f => f.ClassList.Contains("c-fld") && f.GetAttribute("style") == "color: blue"));
    }

    [TestMethod]
    public void TheScript_IsHandedTheViewer_ToCallBack()
    {
        RenderViewer(Original, Modified);

        var setup = Context.JSInterop.Invocations["BitBlazorUI.DiffViewer.setup"].Single();
        Assert.AreEqual(3, setup.Arguments.Count);
        Assert.IsInstanceOfType<Microsoft.JSInterop.DotNetObjectReference<BitDiffViewer>>(setup.Arguments[2]);
    }
}