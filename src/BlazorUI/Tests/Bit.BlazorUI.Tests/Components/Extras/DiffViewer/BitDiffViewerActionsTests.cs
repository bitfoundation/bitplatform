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
/// Acting on the changes of a BitDiffViewer (BL-55 stage 4): the Revert and Take buttons Actions asks for, on the first row
/// of each change and only for a side that can change, the new texts they send out through the bound texts, the methods
/// that do the same from code, the text of a change (GetChangeText), and the whole-line edit under them, which keeps each
/// text's own line breaks.
/// </summary>
[TestClass]
public class BitDiffViewerActionsTests : BunitTestContext
{
    // Three changes: line 2 and line 6 changed, line 8 added. Side by side, their first rows are 1, 5 and 7.
    private const string Original = "a\nb\nc\nd\ne\nf\ng\n";
    private const string Modified = "a\nB\nc\nd\ne\nF\ng\nh\n";

    // A viewer with both texts bound: what each callback hands out is kept here. The viewer has already taken the new text
    // itself, which is what a parent handing it back through @bind would give it.
    private sealed class Texts
    {
        public string? Original;
        public string? Modified;
    }

    private IRenderedComponent<BitDiffViewer> RenderBound(Texts texts, Action<ComponentParameterCollectionBuilder<BitDiffViewer>>? extra = null)
    {
        return RenderComponent<BitDiffViewer>(p =>
        {
            p.Add(c => c.Original, texts.Original);
            p.Add(c => c.OriginalChanged, v => texts.Original = v);
            p.Add(c => c.Modified, texts.Modified);
            p.Add(c => c.ModifiedChanged, v => texts.Modified = v);
            extra?.Invoke(p);
        });
    }

    private void SetupViewport(double viewportSize = 400)
    {
        Context.JSInterop.Setup<BitVirtualizeMetrics?>("BitBlazorUI.Virtualize.setup", _ => true)
                         .SetResult(new BitVirtualizeMetrics { ViewportSize = viewportSize, ScrollOffset = 0 });
    }

    private static string Lines(int count, Func<int, string>? line = null) =>
        string.Concat(Enumerable.Range(1, count).Select(i => (line ?? (n => FormattableString.Invariant($"line {n}")))(i) + "\n"));

    private static int CurrentRow(IRenderedComponent<BitDiffViewer> viewer)
    {
        var row = viewer.FindAll("[role=row]").FirstOrDefault(r => r.GetAttribute("tabindex") == "0");
        return row is null ? -1 : int.Parse(row.GetAttribute("aria-rowindex")!, CultureInfo.InvariantCulture) - 1;
    }

    private static int RowOf(AngleSharp.Dom.IElement element) =>
        int.Parse(element.Closest("[role=row]")!.GetAttribute("aria-rowindex")!, CultureInfo.InvariantCulture) - 1;



    [DataTestMethod]
    // A line in the middle, then lines with \r\n, and with a lone \r: the lines put in take the target's break.
    [DataRow("a\nX\nc\n", 1, 1, "a\nb\nc\n", 1, 1, "a\nb\nc\n")]
    [DataRow("a\r\nX\r\nc\r\n", 1, 1, "a\nb\nb2\nc\n", 1, 2, "a\r\nb\r\nb2\r\nc\r\n")]
    [DataRow("a\rX\rc\r", 1, 1, "a\nb\nc\n", 1, 1, "a\rb\rc\r")]
    // At the start, and into or out of an empty text.
    [DataRow("b\n", 0, 0, "a\nb\n", 0, 1, "a\nb\n")]
    [DataRow("", 0, 0, "p\nq\n", 0, 2, "p\nq\n")]
    [DataRow("x\ny\n", 0, 2, "", 0, 0, "")]
    // At the end: the text ends with a break where the source does.
    [DataRow("a", 1, 0, "a\nb", 1, 1, "a\nb")]
    [DataRow("a\n", 1, 0, "a\nb\n", 1, 1, "a\nb\n")]
    [DataRow("a\nb", 1, 1, "a", 1, 0, "a")]
    [DataRow("a\nb\n", 1, 1, "a\n", 1, 0, "a\n")]
    [DataRow("a\nb\n", 1, 1, "a\nc", 1, 1, "a\nc")]
    [DataRow("a\nb", 1, 1, "a\nb\nc\n", 1, 2, "a\nb\nc\n")]
    public void TheEdit_ReplacesWholeLines_WithTheTargetsLineBreaks(string target, int targetStart, int targetCount,
                                                                    string source, int sourceStart, int sourceCount, string expected)
    {
        Assert.AreEqual(expected, _BitDiffViewerEdit.Replace(target, targetStart, targetCount, source, sourceStart, sourceCount));
    }

    [DataTestMethod]
    [DataRow("\n")]
    [DataRow("\r\n")]
    public void RevertingEveryChange_GivesTheOriginal_AndTakingEveryOne_TheModified(string newline)
    {
        var random = new Random(55);
        string Text()
        {
            var lines = Enumerable.Range(0, random.Next(0, 12)).Select(_ => "abcde"[random.Next(5)].ToString());
            var text = string.Join(newline, lines);
            return text.Length > 0 && random.Next(2) == 0 ? text + newline : text;
        }

        for (var i = 0; i < 300; i++)
        {
            var original = Text();
            var modified = Text();
            var result = BitDiff.Compare(original, modified);

            var reverted = modified;
            var taken = original;
            for (var c = result.Changes.Count - 1; c >= 0; c--)
            {
                var change = result.Changes[c];
                reverted = _BitDiffViewerEdit.Replace(reverted, change.ModifiedStart, change.ModifiedCount, original, change.OriginalStart, change.OriginalCount);
                taken = _BitDiffViewerEdit.Replace(taken, change.OriginalStart, change.OriginalCount, modified, change.ModifiedStart, change.ModifiedCount);
            }

            Assert.AreEqual(original, reverted, $"Reverting every change of {Escape(original)} -> {Escape(modified)}.");
            Assert.AreEqual(modified, taken, $"Taking every change of {Escape(original)} -> {Escape(modified)}.");

            // Reverting one change takes at least its lines off the comparison.
            if (result.Changes.Count == 0) continue;
            var one = result.Changes[random.Next(result.Changes.Count)];
            var after = BitDiff.Compare(original, _BitDiffViewerEdit.Replace(modified, one.ModifiedStart, one.ModifiedCount, original, one.OriginalStart, one.OriginalCount));
            Assert.IsTrue(after.AddedLines + after.RemovedLines <= result.AddedLines + result.RemovedLines - one.OriginalCount - one.ModifiedCount,
                          $"Reverting {one} of {Escape(original)} -> {Escape(modified)}.");
        }

        static string Escape(string text) => text.Replace("\r", "\\r").Replace("\n", "\\n");
    }

    [TestMethod]
    public void GetChangeText_GivesAChangesLinesOnOneSide_AsTheyAreWritten()
    {
        var viewer = RenderComponent<BitDiffViewer>(p =>
        {
            p.Add(c => c.Original, "a\r\nb\r\nc\r\nd\r\n");
            p.Add(c => c.Modified, "a\r\nB\r\nB2\r\nc\r\n");
        });

        // Two changes: b became B and B2, and d was removed.
        Assert.AreEqual("B\r\nB2", viewer.Instance.GetChangeText(0));
        Assert.AreEqual("b", viewer.Instance.GetChangeText(0, original: true));
        Assert.AreEqual("", viewer.Instance.GetChangeText(1), "The removal has no modified line.");
        Assert.AreEqual("d", viewer.Instance.GetChangeText(1, original: true));
        Assert.IsNull(viewer.Instance.GetChangeText(2));
        Assert.IsNull(viewer.Instance.GetChangeText(-1));
    }

    [TestMethod]
    public void NoActions_DrawNoButtons()
    {
        var texts = new Texts { Original = Original, Modified = Modified };
        var viewer = RenderBound(texts);

        Assert.AreEqual(0, viewer.FindAll(".bit-dfv-act").Count);
    }

    [TestMethod]
    public void TheButtons_AreOnTheFirstRowOfEachChange_TakeInTheOriginalAndRevertInTheModified()
    {
        var texts = new Texts { Original = Original, Modified = Modified };
        var viewer = RenderBound(texts, p => p.Add(c => c.Actions, BitDiffActions.All));

        var takes = viewer.FindAll(".bit-dfv-atk");
        var reverts = viewer.FindAll(".bit-dfv-arv");
        CollectionAssert.AreEqual(new[] { 1, 5, 7 }, takes.Select(RowOf).ToArray());
        CollectionAssert.AreEqual(new[] { 1, 5, 7 }, reverts.Select(RowOf).ToArray());
        Assert.IsTrue(takes.All(b => b.Closest(".bit-dfv-old") is not null));
        Assert.IsTrue(reverts.All(b => b.Closest(".bit-dfv-new") is not null));

        var revert = reverts[1];
        Assert.AreEqual("Revert", revert.TextContent);
        Assert.AreEqual("Revert change 2", revert.GetAttribute("aria-label"));
        Assert.AreEqual("Revert change 2", revert.GetAttribute("title"));
        Assert.AreEqual("button", revert.GetAttribute("type"));
        Assert.AreEqual("-1", revert.GetAttribute("tabindex"), "In the tab order only while the focus is on its row (the script).");
        Assert.IsFalse(revert.HasAttribute("disabled"));

        Assert.AreEqual("Take", takes[2].TextContent);
        Assert.AreEqual("Take change 3 into the original", takes[2].GetAttribute("aria-label"));

        viewer.Render(p => p.Add(c => c.Actions, BitDiffActions.Revert));
        Assert.AreEqual(0, viewer.FindAll(".bit-dfv-atk").Count);
        Assert.AreEqual(3, viewer.FindAll(".bit-dfv-arv").Count);
    }

    [TestMethod]
    public void Inline_BothButtonsAreInTheOneText()
    {
        var texts = new Texts { Original = Original, Modified = Modified };
        var viewer = RenderBound(texts, p =>
        {
            p.Add(c => c.Actions, BitDiffActions.All);
            p.Add(c => c.View, BitDiffView.Inline);
        });

        var groups = viewer.FindAll(".bit-dfv-acs");
        Assert.AreEqual(3, groups.Count);
        Assert.IsTrue(groups.All(g => g.ParentElement!.ClassList.Contains("bit-dfv-txt")));
        CollectionAssert.AreEqual(new[] { "Take", "Revert" }, groups[0].Children.Select(b => b.TextContent).ToArray());
        // Inline, the removed line of a change comes first: rows 1, 6 and 9.
        CollectionAssert.AreEqual(new[] { 1, 6, 9 }, groups.Select(RowOf).ToArray());
    }

    [TestMethod]
    public void ASideHandedOneWay_HasNoButton_AndAnUnsetOneHas()
    {
        var oneWay = RenderComponent<BitDiffViewer>(p =>
        {
            p.Add(c => c.Original, Original);
            p.Add(c => c.Modified, Modified);
            p.Add(c => c.Actions, BitDiffActions.All);
        });
        Assert.AreEqual(0, oneWay.FindAll(".bit-dfv-act").Count);

        var unset = RenderComponent<BitDiffViewer>(p =>
        {
            p.Add(c => c.Original, Original);
            p.Add(c => c.Actions, BitDiffActions.All);
        });
        Assert.AreEqual(0, unset.FindAll(".bit-dfv-atk").Count, "The original is handed one way.");
        Assert.AreEqual(1, unset.FindAll(".bit-dfv-arv").Count, "The unset modified can change.");
    }

    [TestMethod]
    public void Revert_SendsTheNewModifiedOut_ComparesAgain_AndSaysSo()
    {
        var texts = new Texts { Original = Original, Modified = Modified };
        BitDiffResult? computed = null;
        var viewer = RenderBound(texts, p =>
        {
            p.Add(c => c.Actions, BitDiffActions.All);
            p.Add(c => c.OnChangesComputed, r => computed = r);
        });

        viewer.FindAll(".bit-dfv-arv")[0].Click();

        Assert.AreEqual("a\nb\nc\nd\ne\nF\ng\nh\n", texts.Modified);
        Assert.AreEqual(Original, texts.Original);
        Assert.AreEqual(2, viewer.Instance.Result.Changes.Count);
        Assert.AreSame(viewer.Instance.Result, computed);
        Assert.AreEqual("Change 1 reverted.", viewer.Instance.Announcement);
        Assert.AreEqual(2, viewer.FindAll(".bit-dfv-arv").Count);
    }

    [TestMethod]
    public void Take_SendsTheNewOriginalOut_AndComparesAgain()
    {
        var texts = new Texts { Original = Original, Modified = Modified };
        var viewer = RenderBound(texts, p => p.Add(c => c.Actions, BitDiffActions.Take));

        viewer.FindAll(".bit-dfv-atk")[2].Click();

        Assert.AreEqual("a\nb\nc\nd\ne\nf\ng\nh\n", texts.Original);
        Assert.AreEqual(Modified, texts.Modified);
        Assert.AreEqual(2, viewer.Instance.Result.Changes.Count);
        Assert.AreEqual("Change 3 taken into the original.", viewer.Instance.Announcement);
    }

    [TestMethod]
    public void AnUnsetSide_TakesTheNewTextItself()
    {
        var viewer = RenderComponent<BitDiffViewer>(p =>
        {
            p.Add(c => c.Original, "a\nb\n");
            p.Add(c => c.Actions, BitDiffActions.Revert);
        });

        viewer.Find(".bit-dfv-arv").Click();

        Assert.AreEqual("a\nb\n", viewer.Instance.Modified);
        Assert.IsTrue(viewer.Instance.Result.Identical);
        Assert.AreEqual(0, viewer.FindAll(".bit-dfv-arv").Count);
        Assert.AreEqual("No changes", viewer.Find(".bit-dfv-noc").TextContent);
    }

    [TestMethod]
    public void TheButtonsPressed_MakeTheRowOfTheChangesLineTheCurrentOne()
    {
        SetupViewport();
        var texts = new Texts { Original = Original, Modified = Modified };
        var viewer = RenderBound(texts, p => p.Add(c => c.Actions, BitDiffActions.All));

        viewer.FindAll(".bit-dfv-arv")[1].Click();

        // Line 6 of the original is row 5 now that its change is gone.
        Assert.AreEqual(5, CurrentRow(viewer));
    }

    [TestMethod]
    public async Task TheMethods_ActWhateverActionsAllows_AndSayWhetherTheTextChanged()
    {
        var texts = new Texts { Original = Original, Modified = Modified };
        var viewer = RenderBound(texts);

        Assert.IsTrue(await viewer.InvokeAsync(() => viewer.Instance.RevertChangeAsync(1)));
        Assert.AreEqual("a\nB\nc\nd\ne\nf\ng\nh\n", texts.Modified);
        Assert.AreEqual("Change 2 reverted.", viewer.Instance.Announcement);

        Assert.IsTrue(await viewer.InvokeAsync(() => viewer.Instance.TakeChangeAsync(0)));
        Assert.AreEqual("a\nB\nc\nd\ne\nf\ng\n", texts.Original);

        Assert.IsFalse(await viewer.InvokeAsync(() => viewer.Instance.RevertChangeAsync(5)));
        Assert.IsFalse(await viewer.InvokeAsync(() => viewer.Instance.TakeChangeAsync(-1)));

        var oneWay = RenderComponent<BitDiffViewer>(p =>
        {
            p.Add(c => c.Original, Original);
            p.Add(c => c.Modified, Modified);
        });
        Assert.IsFalse(await oneWay.InvokeAsync(() => oneWay.Instance.RevertChangeAsync(0)));
        Assert.AreEqual(Modified, oneWay.Instance.Modified);
        Assert.AreEqual(3, oneWay.Instance.Result.Changes.Count);
    }

    [TestMethod]
    public void Disabled_DrawsTheButtonsDisabled_AndAPressDoesNothing()
    {
        var texts = new Texts { Original = Original, Modified = Modified };
        var viewer = RenderBound(texts, p =>
        {
            p.Add(c => c.Actions, BitDiffActions.All);
            p.Add(c => c.Disabled, true);
        });

        var revert = viewer.FindAll(".bit-dfv-arv")[0];
        Assert.IsTrue(revert.HasAttribute("disabled"));
        Assert.AreEqual("true", revert.GetAttribute("aria-disabled"));

        revert.Click();
        Assert.AreEqual(Modified, texts.Modified);
        Assert.AreEqual(3, viewer.Instance.Result.Changes.Count);
    }

    [TestMethod]
    public void AStaticRender_HasNoButtons()
    {
        Context.SetRendererInfo(new RendererInfo("Static", isInteractive: false));

        var texts = new Texts { Original = Original, Modified = Modified };
        var viewer = RenderBound(texts, p => p.Add(c => c.Actions, BitDiffActions.All));

        Assert.AreEqual(0, viewer.FindAll(".bit-dfv-act").Count);
    }

    [TestMethod]
    public void AnAction_KeepsWhatWasShownOfTheOtherFolds_MovedWithTheOriginalsLines()
    {
        SetupViewport(4000);
        var original = Lines(100);
        // Line 20 became three lines, and lines 50 and 80 changed.
        var modified = original.Replace("line 20\n", "line 20a\nline 20b\nline 20c\n")
                               .Replace("line 50\n", "LINE 50\n")
                               .Replace("line 80\n", "LINE 80\n");
        var texts = new Texts { Original = original, Modified = modified };
        var viewer = RenderBound(texts, p =>
        {
            p.Add(c => c.Actions, BitDiffActions.All);
            p.Add(c => c.CollapseUnchanged, true);
        });

        // The folds: before line 20, between 20 and 50, between 50 and 80, after 80. The third shows all its lines.
        Assert.AreEqual(4, viewer.FindAll(".bit-dfv-fld").Count);
        viewer.FindAll(".bit-dfv-fal")[2].Click();
        Assert.AreEqual(3, viewer.FindAll(".bit-dfv-fld").Count);

        // Taking the first change puts two more lines into the original before that run: it stays shown.
        viewer.FindAll(".bit-dfv-atk")[0].Click();

        Assert.AreEqual(original.Replace("line 20\n", "line 20a\nline 20b\nline 20c\n"), texts.Original);
        Assert.AreEqual(2, viewer.Instance.Result.Changes.Count);
        var folds = viewer.FindAll(".bit-dfv-fld");
        Assert.AreEqual(2, folds.Count, "The run before line 50 (now one with the lines of the change taken) and the one after line 80.");

        // Taking the change of line 50 merges the run before it with the one shown after it: the lines shown stay shown,
        // and only the lines above them fold - all but the context before line 80, as one run would fold them.
        viewer.FindAll(".bit-dfv-atk")[0].Click();

        Assert.AreEqual(1, viewer.Instance.Result.Changes.Count);
        var labels = viewer.FindAll(".bit-dfv-fal").Select(f => f.TextContent).ToArray();
        CollectionAssert.AreEqual(new[] { "55 unchanged lines", "17 unchanged lines" }, labels);
        var drawn = viewer.FindAll(".bit-dfv-old .bit-dfv-cod").Select(c => c.TextContent).ToArray();
        CollectionAssert.Contains(drawn, "line 54", "The first line the opened fold showed.");
        CollectionAssert.Contains(drawn, "line 76", "The last line the opened fold showed.");
        CollectionAssert.DoesNotContain(drawn, "line 53");
    }

    [TestMethod]
    public void OpeningAFold_ThenMergingItsRunWithAFoldedOne_KeepsTheOtherOnesLinesFolded()
    {
        SetupViewport(4000);
        var original = Lines(100);
        var modified = original.Replace("line 30\n", "LINE 30\n").Replace("line 60\n", "LINE 60\n");
        var texts = new Texts { Original = original, Modified = modified };
        var viewer = RenderBound(texts, p =>
        {
            p.Add(c => c.Actions, BitDiffActions.All);
            p.Add(c => c.CollapseUnchanged, true);
        });

        // The folds: before line 30, between 30 and 60, after 60. The first shows all its lines.
        CollectionAssert.AreEqual(new[] { "26 unchanged lines", "23 unchanged lines", "37 unchanged lines" },
                                  viewer.FindAll(".bit-dfv-fal").Select(f => f.TextContent).ToArray());
        viewer.FindAll(".bit-dfv-fal")[0].Click();
        CollectionAssert.AreEqual(new[] { "23 unchanged lines", "37 unchanged lines" },
                                  viewer.FindAll(".bit-dfv-fal").Select(f => f.TextContent).ToArray());

        // Reverting the change of line 30 merges the shown run with the folded one after it: the lines shown stay shown,
        // and the rest of the merged run folds as one run would (up to the context before line 60) - it is not all shown.
        viewer.FindAll(".bit-dfv-arv")[0].Click();

        CollectionAssert.AreEqual(new[] { "30 unchanged lines", "37 unchanged lines" },
                                  viewer.FindAll(".bit-dfv-fal").Select(f => f.TextContent).ToArray());
        var drawn = viewer.FindAll(".bit-dfv-old .bit-dfv-cod").Select(c => c.TextContent).ToArray();
        CollectionAssert.Contains(drawn, "line 1");
        CollectionAssert.Contains(drawn, "line 26");
        CollectionAssert.DoesNotContain(drawn, "line 34");
    }

    [TestMethod]
    public async Task TextsTheAppHandsInWhileAnActionsTextIsHandedOut_FoldEveryRunAgain()
    {
        SetupViewport(4000);
        var pending = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var original = Lines(100);
        var viewer = RenderComponent<BitDiffViewer>(p =>
        {
            p.Add(c => c.Original, original);
            p.Add(c => c.Modified, original.Replace("line 50\n", "LINE 50\n"));
            p.Add(c => c.CollapseUnchanged, true);
            p.Add(c => c.ModifiedChanged, async (string? _) => await pending.Task);
        });

        // The folds: before line 50 and after it. The first shows all its lines.
        Assert.AreEqual(2, viewer.FindAll(".bit-dfv-fld").Count);
        viewer.FindAll(".bit-dfv-fal")[0].Click();
        Assert.AreEqual(1, viewer.FindAll(".bit-dfv-fld").Count);

        // Started, not awaited: the callback holds it.
        Task<bool> action = null!;
        await viewer.InvokeAsync(() => { action = viewer.Instance.RevertChangeAsync(0); });

        // Texts of the app's own meanwhile, not the ones the action made: their comparison folds every run, as any new
        // comparison does, and keeps none of the lines shown of the comparison before them.
        var other = original.Replace("line", "row", StringComparison.Ordinal);
        viewer.Render(p =>
        {
            p.Add(c => c.Original, other);
            p.Add(c => c.Modified, other.Replace("row 50\n", "ROW 50\n", StringComparison.Ordinal));
        });
        Assert.AreEqual(2, viewer.FindAll(".bit-dfv-fld").Count);

        pending.SetResult();
        Assert.IsTrue(await action);
        Assert.AreEqual(2, viewer.FindAll(".bit-dfv-fld").Count);
    }

    [TestMethod]
    public async Task ASecondAction_WhileTheFirstOnesTextIsStillHandedOut_IsRefused()
    {
        var pending = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var handed = new List<string?>();
        var viewer = RenderComponent<BitDiffViewer>(p =>
        {
            p.Add(c => c.Original, Original);
            p.Add(c => c.Modified, Modified);
            p.Add(c => c.ModifiedChanged, async (string? v) =>
            {
                handed.Add(v);
                await pending.Task;
            });
        });

        // Started, not awaited: the callback holds it.
        Task<bool> first = null!;
        await viewer.InvokeAsync(() => { first = viewer.Instance.RevertChangeAsync(0); });
        Assert.IsFalse(first.IsCompleted, "The callback still holds the first text.");

        // Built from the text before the first one, it would hand out a text undoing it.
        Assert.IsFalse(await viewer.InvokeAsync(() => viewer.Instance.RevertChangeAsync(1)));
        Assert.IsFalse(await viewer.InvokeAsync(() => viewer.Instance.TakeChangeAsync(1)));
        CollectionAssert.AreEqual(new[] { "a\nb\nc\nd\ne\nF\ng\nh\n" }, handed);

        pending.SetResult();
        Assert.IsTrue(await first);
        Assert.AreEqual(2, viewer.Instance.Result.Changes.Count);

        // Once it is done, the next one is built from its text.
        Assert.IsTrue(await viewer.InvokeAsync(() => viewer.Instance.RevertChangeAsync(0)));
        Assert.AreEqual("a\nb\nc\nd\ne\nf\ng\nh\n", handed[^1]);
    }

    [TestMethod]
    public async Task ATextHandedOut_CountsAsChanged_WhenTheViewerIsGoneBeforeItCompares()
    {
        var pending = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        string? handed = null;
        var viewer = RenderComponent<BitDiffViewer>(p =>
        {
            p.Add(c => c.Original, Original);
            p.Add(c => c.Modified, Modified);
            p.Add(c => c.ModifiedChanged, async (string? v) =>
            {
                handed = v;
                await pending.Task;
            });
        });

        Task<bool> action = null!;
        await viewer.InvokeAsync(() => { action = viewer.Instance.RevertChangeAsync(0); });
        await Context.DisposeComponentsAsync();
        pending.SetResult();

        Assert.IsTrue(await action, "The callback took the new text, which stays.");
        Assert.AreEqual("a\nb\nc\nd\ne\nF\ng\nh\n", handed);
    }
}