using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.DiffViewer;

/// <summary>
/// BitDiffViewer (BL-55 stage 2): the rows of the comparison side by side and inline, the line numbers and the + and -
/// beside the changed lines, the words a screen reader hears, the highlighting of each side whole cut at the line ends, the
/// changed words, the missing final line break, the titles, the empty and no-changes states, the options handed to the
/// comparison, the virtualized rows of a long text, the grid it is to assistive technologies, and the callback.
/// </summary>
[TestClass]
public class BitDiffViewerTests : BunitTestContext
{
    private const string Original = "one\ntwo\nthree\nfour\n";
    private const string Modified = "one\n2\nthree\nfour\nfive\n";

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

    // Each drawn row as its cells' text, the cells joined by a bar and the words a screen reader hears left out.
    private static List<string> Rows(IRenderedComponent<BitDiffViewer> viewer) =>
        viewer.FindAll(".bit-dfv-row").Select(row => string.Join("|", row.Children.Select(cell =>
        {
            var text = cell.TextContent;
            foreach (var spoken in cell.QuerySelectorAll(".bit-dfv-srt")) text = text.Replace(spoken.TextContent, "");
            return text;
        }))).ToList();

    [TestMethod]
    public void SideBySide_PairsAChangedLine_AndPutsAFillerOppositeAnAddedOne()
    {
        var viewer = RenderViewer(Original, Modified);

        Assert.IsTrue(viewer.Find(".bit-dfv").ClassList.Contains("bit-dfv-sbs"));
        CollectionAssert.AreEqual(new[]
        {
            "1|one|1|one",
            "2-|two|2+|2",
            "3|three|3|three",
            "4|four|4|four",
            "||5+|five",
        }, Rows(viewer));

        var changed = viewer.FindAll(".bit-dfv-row")[1];
        Assert.IsTrue(changed.QuerySelector(".bit-dfv-old")!.ClassList.Contains("bit-dfv-rem"));
        Assert.IsTrue(changed.QuerySelector(".bit-dfv-new")!.ClassList.Contains("bit-dfv-add"));

        var added = viewer.FindAll(".bit-dfv-row")[4];
        Assert.IsTrue(added.QuerySelector(".bit-dfv-old")!.ClassList.Contains("bit-dfv-fil"));
        Assert.IsTrue(added.QuerySelector(".bit-dfv-ono")!.ClassList.Contains("bit-dfv-fil"));
        Assert.IsNull(added.QuerySelector(".bit-dfv-old .bit-dfv-cod"));
    }

    [TestMethod]
    public void SideBySide_ARemovedBlockLongerThanItsReplacement_EndsOppositeFillers()
    {
        var viewer = RenderViewer("a\nb\nc\nd\n", "a\nx\nd\n");

        CollectionAssert.AreEqual(new[] { "1|a|1|a", "2-|b|2+|x", "3-|c||", "4|d|3|d" }, Rows(viewer));
        Assert.IsTrue(viewer.FindAll(".bit-dfv-row")[2].QuerySelector(".bit-dfv-new")!.ClassList.Contains("bit-dfv-fil"));
    }

    [TestMethod]
    public void Inline_PutsAChangesRemovedLinesAboveItsAddedOnes_WithBothLineNumbers()
    {
        var viewer = RenderViewer(Original, Modified, p => p.Add(c => c.View, BitDiffView.Inline));

        Assert.IsTrue(viewer.Find(".bit-dfv").ClassList.Contains("bit-dfv-inl"));
        CollectionAssert.AreEqual(new[]
        {
            "1|1|one",
            "2|-|two",
            "|2+|2",
            "3|3|three",
            "4|4|four",
            "|5+|five",
        }, Rows(viewer));

        var rows = viewer.FindAll(".bit-dfv-row");
        Assert.IsTrue(rows[1].QuerySelector(".bit-dfv-txt")!.ClassList.Contains("bit-dfv-rem"));
        Assert.IsTrue(rows[2].QuerySelector(".bit-dfv-txt")!.ClassList.Contains("bit-dfv-add"));
        Assert.IsTrue(rows[0].QuerySelector(".bit-dfv-txt")!.ClassList.Contains("bit-dfv-cel"));
    }

    [TestMethod]
    public void EveryRow_SaysInWordsWhatItIs_AndDrawsItsMarkerHiddenFromScreenReaders()
    {
        var viewer = RenderViewer(Original, Modified, p => p.Add(c => c.Strings, new BitDiffViewerStrings { Added = "plus", Removed = "minus", Unchanged = "same" }));

        var rows = viewer.FindAll(".bit-dfv-row");
        Assert.AreEqual("same", rows[0].QuerySelector(".bit-dfv-ono .bit-dfv-srt")!.TextContent);
        Assert.IsNull(rows[0].QuerySelector(".bit-dfv-nno .bit-dfv-srt"), "An unchanged line is said once.");
        Assert.AreEqual("minus", rows[1].QuerySelector(".bit-dfv-ono .bit-dfv-srt")!.TextContent);
        Assert.AreEqual("plus", rows[1].QuerySelector(".bit-dfv-nno .bit-dfv-srt")!.TextContent);
        Assert.AreEqual("true", rows[1].QuerySelector(".bit-dfv-mrk")!.GetAttribute("aria-hidden"));
        Assert.IsNull(rows[4].QuerySelector(".bit-dfv-ono .bit-dfv-srt"), "A filler says nothing.");
    }

    [TestMethod]
    public void TheChangedWords_AreDelAndIns_OnTheirSides()
    {
        var viewer = RenderViewer("var total = price + tax;\n", "var total = price + fee;\n");

        var row = viewer.Find(".bit-dfv-row");
        Assert.AreEqual("tax", row.QuerySelector(".bit-dfv-old del.bit-dfv-wrd")!.TextContent);
        Assert.AreEqual("fee", row.QuerySelector(".bit-dfv-new ins.bit-dfv-wrd")!.TextContent);
        Assert.AreEqual("var total = price + tax;", row.QuerySelector(".bit-dfv-old .bit-dfv-cod")!.TextContent);
    }

    [TestMethod]
    public void EachSide_IsHighlightedWhole_SoACommentOpenedOnOneLineColorsTheNext()
    {
        var text = "/* a comment\nstill the comment */\nreturn 1;\n";
        var viewer = RenderViewer(text, text.Replace("1;", "2;"), p => p.Add(c => c.Language, "csharp"));

        var rows = viewer.FindAll(".bit-dfv-row");
        Assert.AreEqual("still the comment */", rows[1].QuerySelector(".bit-dfv-new .bit-dfv-cmt")!.TextContent);
        Assert.AreEqual("return", rows[2].QuerySelector(".bit-dfv-old .bit-dfv-kwd")!.TextContent);

        // A highlighted span cut by a changed word goes on after it: the number is a token inside the ins.
        Assert.AreEqual("2", rows[2].QuerySelector(".bit-dfv-new ins.bit-dfv-wrd .bit-dfv-num")!.TextContent);
        Assert.AreEqual("return 2;", rows[2].QuerySelector(".bit-dfv-new .bit-dfv-cod")!.TextContent);
    }

    [TestMethod]
    public void WithNoLanguage_TheTextIsPlain()
    {
        var viewer = RenderViewer("int x = 1;\n", "int x = 2;\n");

        Assert.AreEqual(0, viewer.FindAll(".bit-dfv-kwd").Count);
        Assert.AreEqual("int x = 2;", viewer.Find(".bit-dfv-new .bit-dfv-cod").TextContent);
    }

    [TestMethod]
    public void TheLastLineOfATextWithNoFinalLineBreak_SaysSo_WhereItChanged()
    {
        var viewer = RenderViewer("a\nb\n", "a\nb", p => p.Add(c => c.Strings, new BitDiffViewerStrings { NoNewline = "no break" }));

        var rows = viewer.FindAll(".bit-dfv-row");
        Assert.AreEqual(2, rows.Count);
        Assert.IsNull(rows[1].QuerySelector(".bit-dfv-old .bit-dfv-eof"));
        Assert.AreEqual("no break", rows[1].QuerySelector(".bit-dfv-new .bit-dfv-eof")!.TextContent);
        Assert.AreEqual(0, viewer.FindAll(".bit-dfv-wrd").Count, "The words of the line are the same.");
    }

    [TestMethod]
    public void TheTitles_StandOverTheirSides_AndNameTheGrid()
    {
        var viewer = RenderViewer(Original, Modified, p =>
        {
            p.Add(c => c.OriginalTitle, "a/Program.cs");
            p.Add(c => c.ModifiedTitle, "b/Program.cs");
        });

        Assert.AreEqual("a/Program.cs", viewer.Find(".bit-dfv-hdr .bit-dfv-ott").TextContent);
        Assert.AreEqual("b/Program.cs", viewer.Find(".bit-dfv-hdr .bit-dfv-mtt").TextContent);
        Assert.AreEqual("Comparison of a/Program.cs and b/Program.cs", viewer.Find("[role=grid]").GetAttribute("aria-label"));
    }

    [TestMethod]
    public void WithoutTitles_ThereIsNoHeader_AndTheGridIsNamedByItsWords_OrItsAriaLabel()
    {
        var viewer = RenderViewer(Original, Modified);

        Assert.AreEqual(0, viewer.FindAll(".bit-dfv-hdr").Count);
        Assert.AreEqual("Comparison of original and modified", viewer.Find("[role=grid]").GetAttribute("aria-label"));

        viewer.Render(p => p.Add(c => c.AriaLabel, "Changes to the readme"));
        Assert.AreEqual("Changes to the readme", viewer.Find("[role=grid]").GetAttribute("aria-label"));
    }

    [TestMethod]
    public void TheGrid_IsReadOnly_CountsEveryRow_AndPlacesEachDrawnOne()
    {
        var viewer = RenderViewer(Original, Modified);

        var grid = viewer.Find("[role=grid]");
        Assert.AreEqual("true", grid.GetAttribute("aria-readonly"));
        Assert.AreEqual("5", grid.GetAttribute("aria-rowcount"));

        var rows = viewer.FindAll("[role=row]");
        CollectionAssert.AreEqual(new[] { "1", "2", "3", "4", "5" }, rows.Select(r => r.GetAttribute("aria-rowindex")).ToArray());
        Assert.IsTrue(rows.All(r => r.Children.All(c => c.GetAttribute("role") == "gridcell")));
    }

    [TestMethod]
    public void TwoEmptyTexts_ShowTheEmptyState_InItsWrapper()
    {
        var viewer = RenderViewer(null, "");

        Assert.AreEqual(BitStrings.Current.NoItemsFound, viewer.Find(".bit-dfv-emp").TextContent.Trim());
        Assert.AreEqual(0, viewer.FindAll("[role=grid]").Count);

        viewer.Render(p => p.Add(c => c.EmptyText, "Nothing to compare"));
        Assert.AreEqual("Nothing to compare", viewer.Find(".bit-dfv-emp").TextContent.Trim());

        viewer.Render(p => p.Add(c => c.EmptyTemplate, b => b.AddMarkupContent(0, "<b>Pick two files</b>")));
        Assert.AreEqual("Pick two files", viewer.Find(".bit-dfv-emp b").TextContent);
    }

    [TestMethod]
    public void OneEmptyText_IsAllAddedLines()
    {
        var viewer = RenderViewer(null, "a\nb\n");

        CollectionAssert.AreEqual(new[] { "||1+|a", "||2+|b" }, Rows(viewer));
        Assert.AreEqual(0, viewer.FindAll(".bit-dfv-noc").Count);
    }

    [TestMethod]
    public void TwoEqualTexts_SaySoAboveTheirLines()
    {
        var viewer = RenderViewer("a\nb\n", "a\nb\n");

        Assert.AreEqual("No changes", viewer.Find(".bit-dfv-noc").TextContent);
        Assert.AreEqual(2, viewer.FindAll(".bit-dfv-row").Count);

        viewer.Render(p => p.Add(c => c.NoChangesText, "Identical"));
        Assert.AreEqual("Identical", viewer.Find(".bit-dfv-noc").TextContent);
    }

    [TestMethod]
    public void TheWhitespaceAndCaseOptions_ReachTheComparison_ButNeverTheTextShown()
    {
        var viewer = RenderViewer("Hello  world\n", "hello world \n");
        Assert.AreEqual(1, viewer.Instance.Result.Changes.Count);

        viewer.Render(p =>
        {
            p.Add(c => c.Whitespace, BitDiffWhitespace.IgnoreChanges);
            p.Add(c => c.IgnoreCase, true);
        });

        Assert.IsTrue(viewer.Instance.Result.Identical);
        Assert.AreEqual("Hello  world", viewer.Find(".bit-dfv-old .bit-dfv-cod").TextContent);
        Assert.AreEqual("hello world ", viewer.Find(".bit-dfv-new .bit-dfv-cod").TextContent);
    }

    [TestMethod]
    public void LineNumbersOff_DrawsNoNumbers_AndNoGutter_ButStillTheMarkers()
    {
        var viewer = RenderViewer(Original, Modified, p => p.Add(c => c.LineNumbers, false));

        Assert.IsTrue(viewer.Find(".bit-dfv").ClassList.Contains("bit-dfv-nln"));
        Assert.AreEqual(0, viewer.FindAll(".bit-dfv-lno").Count);
        Assert.AreEqual(3, viewer.FindAll(".bit-dfv-mrk").Count);
        StringAssert.Contains(viewer.Find(".bit-dfv").GetAttribute("style"), "--bit-dfv-gw:0ch");
    }

    [TestMethod]
    public void TheGutter_IsAsWideAsTheLongestLineNumber_AndTheRowsAsHighAsTheLineHeight()
    {
        var text = string.Concat(Enumerable.Range(1, 1200).Select(i => $"line {i}\n"));
        var viewer = RenderViewer(text, text + "more\n", p => p.Add(c => c.LineHeight, 24f));

        var style = viewer.Find(".bit-dfv").GetAttribute("style")!;
        StringAssert.Contains(style, "--bit-dfv-gw:4ch");
        StringAssert.Contains(style, "--bit-dfv-lh:24px");
        StringAssert.Contains(viewer.Find(".bit-dfv-row").GetAttribute("style"), "height:24px");
    }

    [TestMethod]
    public void ALongComparison_DrawsOnlyAScreenOfRows()
    {
        var original = string.Concat(Enumerable.Range(1, 10_000).Select(i => $"line {i}\n"));
        var modified = original.Replace("line 5000\n", "line five thousand\n");
        var viewer = RenderViewer(original, modified);

        // Over 100,000 characters together: compared away from the render, and drawn once that is done.
        viewer.WaitForAssertion(() => Assert.AreEqual("10000", viewer.Find("[role=grid]").GetAttribute("aria-rowcount")));
        var drawn = viewer.FindAll(".bit-dfv-row").Count;
        Assert.IsTrue(drawn > 0 && drawn < 200, $"{drawn} rows drawn.");
    }

    [TestMethod]
    public void EachScrollBar_IsAsWideAsItsSidesLongestLine_WithTabsExpanded()
    {
        var viewer = RenderViewer("ab\n\tx\n", "abcdefgh\n");

        Assert.AreEqual("width:5ch", viewer.Find(".bit-dfv-hso .bit-dfv-hsw").GetAttribute("style"));
        Assert.AreEqual("width:8ch", viewer.Find(".bit-dfv-hsn .bit-dfv-hsw").GetAttribute("style"));

        viewer.Render(p => p.Add(c => c.View, BitDiffView.Inline));
        Assert.AreEqual("width:8ch", viewer.Find(".bit-dfv-hsi .bit-dfv-hsw").GetAttribute("style"));
        Assert.AreEqual(1, viewer.FindAll(".bit-dfv-hsb").Count);
    }

    [TestMethod]
    public void EachScrollBar_CountsAWideCharacterAsTwoColumns()
    {
        // Two ideographs, a fullwidth letter, and an emoji outside the basic plane after a narrow letter.
        var viewer = RenderViewer("日本Ａ\n", "a😀\n");

        Assert.AreEqual("width:6ch", viewer.Find(".bit-dfv-hso .bit-dfv-hsw").GetAttribute("style"));
        Assert.AreEqual("width:3ch", viewer.Find(".bit-dfv-hsn .bit-dfv-hsw").GetAttribute("style"));

        // A tab after a wide character goes on to the tab stop after its two columns.
        viewer.Render(p => p.Add(c => c.Original, "日本語\tx\n"));
        Assert.AreEqual("width:9ch", viewer.Find(".bit-dfv-hso .bit-dfv-hsw").GetAttribute("style"));
    }

    [TestMethod]
    public void EachScrollBar_MakesRoomForTheNoNewlineNote_WhereItIsDrawn()
    {
        var viewer = RenderViewer("a\nb\n", "a\nbb", p => p.Add(c => c.Strings, new BitDiffViewerStrings { NoNewline = "no break" }));

        Assert.AreEqual("width:1ch", viewer.Find(".bit-dfv-hso .bit-dfv-hsw").GetAttribute("style"), "The original has its line break.");
        Assert.AreEqual("width:11ch", viewer.Find(".bit-dfv-hsn .bit-dfv-hsw").GetAttribute("style"), "The last line, a column, and the note.");

        viewer.Render(p => p.Add(c => c.View, BitDiffView.Inline));
        Assert.AreEqual("width:11ch", viewer.Find(".bit-dfv-hsi .bit-dfv-hsw").GetAttribute("style"));

        // An unchanged last line is drawn with no note, so it takes no room.
        viewer.Render(p =>
        {
            p.Add(c => c.Original, "x\nb");
            p.Add(c => c.Modified, "a\nb");
        });
        Assert.AreEqual("width:1ch", viewer.Find(".bit-dfv-hsi .bit-dfv-hsw").GetAttribute("style"));
    }

    [TestMethod]
    public void TheScrollBars_AreInTheTabOrder_NamedScrollBarsOfTheGrid()
    {
        var viewer = RenderViewer(Original, Modified, p =>
        {
            p.Add(c => c.Id, "cmp");
            p.Add(c => c.OriginalTitle, "a/x.cs");
        });

        Assert.AreEqual("cmp-grd", viewer.Find("[role=grid]").Id);
        Assert.IsNull(viewer.Find(".bit-dfv-hsr").GetAttribute("aria-hidden"));

        var bars = viewer.FindAll(".bit-dfv-hsb");
        Assert.AreEqual(2, bars.Count);
        foreach (var bar in bars)
        {
            Assert.AreEqual("0", bar.GetAttribute("tabindex"));
            Assert.AreEqual("scrollbar", bar.GetAttribute("role"));
            Assert.AreEqual("horizontal", bar.GetAttribute("aria-orientation"));
            Assert.AreEqual("cmp-grd", bar.GetAttribute("aria-controls"));
            Assert.AreEqual("0", bar.GetAttribute("aria-valuenow"));
        }
        Assert.AreEqual("Scroll a/x.cs sideways", bars[0].GetAttribute("aria-label"));
        Assert.AreEqual("Scroll modified sideways", bars[1].GetAttribute("aria-label"));

        viewer.Render(p => p.Add(c => c.View, BitDiffView.Inline));
        Assert.AreEqual("Scroll the lines sideways", viewer.Find(".bit-dfv-hsi").GetAttribute("aria-label"));
    }

    [TestMethod]
    public void RenderedStatically_DrawsEveryRow_WithNoVirtualizedListAndNoScrollBars()
    {
        Context.SetRendererInfo(new RendererInfo("Static", isInteractive: false));

        var original = string.Concat(Enumerable.Range(1, 1000).Select(i => $"line {i}\n"));
        var viewer = RenderViewer(original, original.Replace("line 500\n", "line five hundred\n"));

        var grid = viewer.Find("[role=grid]");
        Assert.IsTrue(grid.ClassList.Contains("bit-dfv-stl"));
        Assert.AreEqual("1000", grid.GetAttribute("aria-rowcount"));
        Assert.AreEqual("Comparison of original and modified", grid.GetAttribute("aria-label"));

        var rows = viewer.FindAll("[role=row]");
        Assert.AreEqual(1000, rows.Count);
        Assert.AreEqual("1000", rows[^1].GetAttribute("aria-rowindex"));
        Assert.IsTrue(rows[499].QuerySelector(".bit-dfv-new")!.ClassList.Contains("bit-dfv-add"));

        Assert.AreEqual(0, viewer.FindAll(".bit-vir").Count);
        Assert.AreEqual(0, viewer.FindAll(".bit-dfv-hsb").Count);
    }

    [TestMethod]
    public async Task ADispose_WhileTheSetupIsLoadingTheScript_WaitsForIt_AndThenTearsItDown()
    {
        var setup = Context.JSInterop.SetupVoid("BitBlazorUI.DiffViewer.setup", _ => true);
        RenderViewer(Original, Modified);
        Assert.AreEqual(1, setup.Invocations.Count);

        var disposing = Context.DisposeComponentsAsync();
        Assert.AreEqual(0, Context.JSInterop.Invocations.Count(i => i.Identifier == "BitBlazorUI.DiffViewer.dispose"));

        setup.SetVoidResult();
        await disposing;
        Assert.AreEqual(1, Context.JSInterop.Invocations.Count(i => i.Identifier == "BitBlazorUI.DiffViewer.dispose"));
    }

    [TestMethod]
    public void AChangeOfTheView_SyncsTheSidesOffsetsWithTheNewBars_OnlyThen()
    {
        var viewer = RenderViewer(Original, Modified);
        Assert.AreEqual(0, Context.JSInterop.Invocations.Count(i => i.Identifier == "BitBlazorUI.DiffViewer.sync"));

        viewer.Render(p => p.Add(c => c.View, BitDiffView.Inline));
        Assert.AreEqual(1, Context.JSInterop.Invocations.Count(i => i.Identifier == "BitBlazorUI.DiffViewer.sync"));

        viewer.Render(p => p.Add(c => c.Modified, Original));
        Assert.AreEqual(1, Context.JSInterop.Invocations.Count(i => i.Identifier == "BitBlazorUI.DiffViewer.sync"));

        viewer.Render(p => p.Add(c => c.View, BitDiffView.SideBySide));
        Assert.AreEqual(2, Context.JSInterop.Invocations.Count(i => i.Identifier == "BitBlazorUI.DiffViewer.sync"));
    }

    [TestMethod]
    public async Task TheScript_IsSetUpOnce_AndDisposedWithTheViewer()
    {
        var viewer = RenderViewer(Original, Modified);
        viewer.Render(p => p.Add(c => c.Modified, Original));

        Assert.AreEqual(1, Context.JSInterop.Invocations["BitBlazorUI.DiffViewer.setup"].Count);

        await Context.DisposeComponentsAsync();
        Assert.AreEqual(1, Context.JSInterop.Invocations["BitBlazorUI.DiffViewer.dispose"].Count);
    }

    [TestMethod]
    public void OnChangesComputed_IsRaisedOncePerComparison()
    {
        var results = new List<BitDiffResult>();
        var viewer = RenderViewer(Original, Modified, p => p.Add(c => c.OnChangesComputed, r => results.Add(r)));

        Assert.AreEqual(1, results.Count);
        Assert.AreEqual(2, results[0].AddedLines);
        Assert.AreEqual(1, results[0].RemovedLines);

        viewer.Render(p => p.Add(c => c.View, BitDiffView.Inline));
        Assert.AreEqual(1, results.Count, "The layout changed, not the comparison.");

        viewer.Render(p => p.Add(c => c.Modified, Original));
        Assert.AreEqual(2, results.Count);
        Assert.IsTrue(results[1].Identical);
    }

    [TestMethod]
    public void TheParts_TakeTheirClassesAndStyles()
    {
        var viewer = RenderViewer(Original, Modified, p =>
        {
            p.Add(c => c.OriginalTitle, "a");
            p.Add(c => c.Classes, new() { Root = "c-root", Header = "c-hdr", Row = "c-row", LineNumber = "c-num", Text = "c-txt", List = "c-lst", ScrollBar = "c-bar" });
            p.Add(c => c.Styles, new() { Row = "color: red", Text = "color: blue" });
        });

        Assert.IsTrue(viewer.Find(".bit-dfv").ClassList.Contains("c-root"));
        Assert.IsTrue(viewer.Find(".bit-dfv-hdr").ClassList.Contains("c-hdr"));
        Assert.IsTrue(viewer.Find(".bit-dfv-lst").ClassList.Contains("c-lst"));
        Assert.IsTrue(viewer.FindAll(".bit-dfv-row").All(r => r.ClassList.Contains("c-row")));
        StringAssert.Contains(viewer.Find(".bit-dfv-row").GetAttribute("style"), "color: red");
        Assert.IsTrue(viewer.FindAll(".bit-dfv-lnc").All(r => r.ClassList.Contains("c-num")));
        Assert.IsTrue(viewer.FindAll(".bit-dfv-cel").All(r => r.ClassList.Contains("c-txt") && r.GetAttribute("style") == "color: blue"));
        Assert.IsTrue(viewer.FindAll(".bit-dfv-hsb").All(r => r.ClassList.Contains("c-bar")));
    }
}