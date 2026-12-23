using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Bunit;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.AI.DataTable;

[TestClass]
public class BitAiDataTableTests : BitAiTestBase
{
    private static JsonElement Json(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }



    [TestMethod]
    public void BitAiDataTableShouldTakeItsColumnsFromTheUnionOfTheKeysInTheOrderTheyAppear()
    {
        var table = RenderComponent<BitAiDataTable>(p => p.Add(c => c.Rows, Json("""[{"name":"Ada"},{"name":"Alan","field":"logic"}]""")));

        CollectionAssert.AreEqual(new[] { "Name", "Field" }, table.FindAll("th").Select(th => th.TextContent).ToArray());
        Assert.AreEqual("col", table.Find("th").GetAttribute("scope"));

        var rows = table.FindAll("tbody tr");
        Assert.AreEqual(2, rows.Count);
        CollectionAssert.AreEqual(new[] { "Ada", "" }, rows[0].QuerySelectorAll("td").Select(td => td.TextContent).ToArray());
        CollectionAssert.AreEqual(new[] { "Alan", "logic" }, rows[1].QuerySelectorAll("td").Select(td => td.TextContent).ToArray());
    }

    [TestMethod]
    public void BitAiDataTableShouldShowANestedValueAsItsJsonAndANullAsAnEmptyCell()
    {
        var table = RenderComponent<BitAiDataTable>(p => p.Add(c => c.Rows, Json("""[{"tags":["a","b"],"n":2.50,"x":null,"ok":true}]""")));

        CollectionAssert.AreEqual(new[] { """["a","b"]""", "2.50", "", "true" }, table.FindAll("td").Select(td => td.TextContent).ToArray());
    }

    [TestMethod]
    public void BitAiDataTableShouldRenderAnEmptyTableForAValueThatIsNotAnArray()
    {
        var table = RenderComponent<BitAiDataTable>(p => p.Add(c => c.Rows, Json("""{"a":1}""")));

        Assert.AreEqual(0, table.FindAll("th").Count);
        Assert.AreEqual(0, table.FindAll("tbody tr").Count);
    }

    [TestMethod]
    public void BitAiDataTableShouldBeANamedGroupTheKeyboardCanScroll()
    {
        var table = RenderComponent<BitAiDataTable>(p => p.Add(c => c.Rows, Json("""[{"a":1}]""")));

        // WebKit does not make a scroller focusable on its own, so the box the table scrolls in sideways is put in the
        // tab order itself while the table overflows it (the page script BitAiScrollStops.ts reads the mark), and named
        // for what is reached there - as a group, never a region: the tables of a chat would otherwise be a run of
        // landmarks of one name.
        var root = table.Find(".bit-aidtb");
        Assert.AreEqual("group", root.GetAttribute("role"));
        Assert.IsTrue(root.HasAttribute("data-bit-ai-scroll"));
        Assert.IsNull(root.GetAttribute("tabindex"));
        Assert.AreEqual("Table", root.GetAttribute("aria-label"));

        table.Render(p => p.Add(c => c.AriaLabel, "Flights"));
        Assert.AreEqual("Flights", table.Find(".bit-aidtb").GetAttribute("aria-label"));

        var splatted = RenderComponent<BitAiDataTable>(p => p
            .Add(c => c.Rows, Json("""[{"a":1}]"""))
            .Add(c => c.HtmlAttributes, new Dictionary<string, object> { ["aria-label"] = "Results", ["tabindex"] = "-1" }));
        Assert.AreEqual("Results", splatted.Find(".bit-aidtb").GetAttribute("aria-label"));
        Assert.AreEqual("-1", splatted.Find(".bit-aidtb").GetAttribute("tabindex"));
    }

    [TestMethod]
    public void BitAiDataTableShouldFollowItsRowsAsTheyChange()
    {
        var table = RenderComponent<BitAiDataTable>(p => p.Add(c => c.Rows, Json("""[{"a":1}]""")));

        table.Render(p => p.Add(c => c.Rows, Json("""[{"a":1},{"a":2,"b":3}]""")));

        Assert.AreEqual(2, table.FindAll("th").Count);
        Assert.AreEqual(2, table.FindAll("tbody tr").Count);
    }

    // The table is built again only for another element, and another element of the same document is one.
    [TestMethod]
    public void BitAiDataTableShouldFollowAnotherArrayOfTheSameDocument()
    {
        var document = Json("""{"first":[{"a":1}],"second":[{"b":2},{"c":3}]}""");
        var table = RenderComponent<BitAiDataTable>(p => p.Add(c => c.Rows, document.GetProperty("first")));

        table.Render(p => p.Add(c => c.Rows, document.GetProperty("first")));
        CollectionAssert.AreEqual(new[] { "A" }, table.FindAll("th").Select(h => h.TextContent).ToArray());

        table.Render(p => p.Add(c => c.Rows, document.GetProperty("second")));
        CollectionAssert.AreEqual(new[] { "B", "C" }, table.FindAll("th").Select(h => h.TextContent).ToArray());
        Assert.AreEqual(2, table.FindAll("tbody tr").Count);
    }

    // Telling the rows handed in from the ones built from reads nothing of the latter, whose document the host may have
    // disposed of by the time it hands in another.
    [TestMethod]
    public void BitAiDataTableShouldFollowAnotherDocumentOnceTheOldOneIsDisposed()
    {
        var old = JsonDocument.Parse("""[{"a":1}]""");
        var table = RenderComponent<BitAiDataTable>(p => p.Add(c => c.Rows, old.RootElement));
        old.Dispose();

        using var next = JsonDocument.Parse("""[{"b":2}]""");
        table.Render(p => p.Add(c => c.Rows, next.RootElement));

        CollectionAssert.AreEqual(new[] { "B" }, table.FindAll("th").Select(h => h.TextContent).ToArray());
    }

    [TestMethod]
    public void BitAiDataTableShouldRenderTheRootAndItsParts()
    {
        var table = RenderComponent<BitAiDataTable>(p => p
            .Add(c => c.Rows, Json("""[{"a":1}]"""))
            .Add(c => c.Id, "t1")
            .Add(c => c.Class, "custom")
            .Add(c => c.Style, "margin:1px")
            .Add(c => c.Dir, BitDir.Rtl)
            .Add(c => c.Classes, new() { Root = "c-root", Table = "c-table", HeaderRow = "c-hrow", HeaderCell = "c-head", Row = "c-row", Cell = "c-cell" })
            .Add(c => c.Styles, new() { Cell = "color:red" }));

        var root = table.Find(".bit-aidtb");

        Assert.AreEqual("t1", root.Id);
        Assert.IsTrue(root.ClassList.Contains("custom"));
        Assert.IsTrue(root.ClassList.Contains("c-root"));
        Assert.IsTrue(root.ClassList.Contains("bit-rtl"));
        Assert.AreEqual("rtl", root.GetAttribute("dir"));
        StringAssert.Contains(root.GetAttribute("style"), "margin:1px");
        Assert.IsTrue(table.Find(".bit-aidtb > table.bit-aidtb-tbl").ClassList.Contains("c-table"));
        Assert.IsTrue(table.Find("thead tr.bit-aidtb-hrw").ClassList.Contains("c-hrow"));
        Assert.IsTrue(table.Find("th.bit-aidtb-hcl").ClassList.Contains("c-head"));
        Assert.IsTrue(table.Find("tbody tr.bit-aidtb-row").ClassList.Contains("c-row"));
        Assert.IsTrue(table.Find("td.bit-aidtb-cel").ClassList.Contains("c-cell"));
        Assert.AreEqual("color:red", table.Find("td.bit-aidtb-cel").GetAttribute("style"));
    }

    [TestMethod,
        DataRow(BitVisibility.Visible, null),
        DataRow(BitVisibility.Hidden, "visibility:hidden"),
        DataRow(BitVisibility.Collapsed, "display:none")]
    public void BitAiDataTableShouldRespectVisibility(BitVisibility visibility, string? expected)
    {
        var table = RenderComponent<BitAiDataTable>(p => p.Add(c => c.Rows, Json("[]")).Add(c => c.Visibility, visibility));

        var style = table.Find(".bit-aidtb").GetAttribute("style");

        if (expected is null) Assert.IsTrue(string.IsNullOrEmpty(style));
        else StringAssert.Contains(style, expected);
    }

    [TestMethod]
    public void BitAiDataTableShouldTakeTheCascadedParameters()
    {
        var component = RenderComponent<BitParams>(p =>
        {
            p.Add(x => x.Parameters, new List<IBitComponentParams>
            {
                new BitAiDataTableParams { Class = "cascaded", Classes = new() { Cell = "cascaded-cell" } }
            });
            p.AddChildContent<BitAiDataTable>(c => c.Add(x => x.Rows, Json("""[{"a":1}]""")));
        });

        Assert.IsTrue(component.Find(".bit-aidtb").ClassList.Contains("cascaded"));
        Assert.IsTrue(component.Find(".bit-aidtb-cel").ClassList.Contains("cascaded-cell"));
    }

    private static JsonElement Releases(int count) =>
        Json("[" + string.Join(",", Enumerable.Range(1, count).Select(i => $$"""{"version":"1.{{i}}"}""")) + "]");

    [TestMethod]
    public void BitAiDataTableShouldDrawItsFirstMaxRowsAndAButtonThatShowsTheRest()
    {
        var table = RenderComponent<BitAiDataTable>(p => p.Add(c => c.Rows, Releases(12)).Add(c => c.MaxRows, 5));

        Assert.AreEqual(5, table.FindAll("tbody tr").Count);
        Assert.IsTrue(table.Find("table").ClassList.Contains("bit-aidtb-cut"));
        var button = table.Find(".bit-aidtb-exb");
        Assert.AreEqual("Show all 12 rows", button.TextContent.Trim());
        Assert.AreEqual("false", button.GetAttribute("aria-expanded"));
        Assert.AreEqual(table.Find("tbody").Id, button.GetAttribute("aria-controls"));

        button.Click();

        Assert.AreEqual(12, table.FindAll("tbody tr").Count);
        Assert.AreEqual("1.12", table.FindAll("tbody tr")[11].TextContent);
        Assert.AreEqual("Show fewer rows", table.Find(".bit-aidtb-exb").TextContent.Trim());
        Assert.AreEqual("true", table.Find(".bit-aidtb-exb").GetAttribute("aria-expanded"));

        table.Find(".bit-aidtb-exb").Click();

        Assert.AreEqual(5, table.FindAll("tbody tr").Count);
        Assert.AreEqual("false", table.Find(".bit-aidtb-exb").GetAttribute("aria-expanded"));
    }

    [TestMethod,
        DataRow(null),
        DataRow(0),
        DataRow(-1),
        DataRow(12),
        DataRow(20)]
    public void BitAiDataTableShouldDrawEveryRowItsMaxRowsDoesNotCut(int? maxRows)
    {
        var table = RenderComponent<BitAiDataTable>(p => p.Add(c => c.Rows, Releases(12)).Add(c => c.MaxRows, maxRows));

        Assert.AreEqual(12, table.FindAll("tbody tr").Count);
        Assert.AreEqual(0, table.FindAll(".bit-aidtb-exb").Count);
        Assert.IsFalse(table.Find("table").ClassList.Contains("bit-aidtb-cut"));
    }

    // While a cut table streams in, the rows past the cut are counted on the button rather than drawn.
    [TestMethod]
    public void BitAiDataTableShouldCountTheRowsPastItsCutAsTheyArrive()
    {
        var table = RenderComponent<BitAiDataTable>(p => p.Add(c => c.Rows, Releases(6)).Add(c => c.MaxRows, 5));
        Assert.AreEqual("Show all 6 rows", table.Find(".bit-aidtb-exb").TextContent.Trim());

        table.Render(p => p.Add(c => c.Rows, Releases(9)));

        Assert.AreEqual(5, table.FindAll("tbody tr").Count);
        Assert.AreEqual("Show all 9 rows", table.Find(".bit-aidtb-exb").TextContent.Trim());
    }

    [TestMethod]
    public void BitAiDataTableShouldTakeMaxRowsFromTheCascade()
    {
        var component = RenderComponent<BitParams>(p =>
        {
            p.Add(x => x.Parameters, new List<IBitComponentParams> { new BitAiDataTableParams { MaxRows = 3 } });
            p.AddChildContent<BitAiDataTable>(c => c.Add(x => x.Rows, Releases(12)));
        });

        Assert.AreEqual(3, component.FindAll("tbody tr").Count);
        Assert.AreEqual("Show all 12 rows", component.Find(".bit-aidtb-exb").TextContent.Trim());
    }

    private static readonly System.Type Region = typeof(BitAiDataTable).Assembly.GetType("Bit.BlazorUI.BitAiKeyedRegion")!;

    private static string RowsJson(int count, string last = "") =>
        "[" + string.Join(",", Enumerable.Range(1, count).Select(i => i == count && last.Length > 0 ? last : $$"""{"a":{{i}}}""")) + "]";

    // The rows are drawn in one region until one of them changes, and in regions of several from then on. A row is kept
    // with its cells while its JSON is what it was, so a frame of a streaming table draws the rows around the ones it
    // changed or added and no other.
    [TestMethod]
    public void BitAiDataTableShouldDrawAgainOnlyTheRowsAroundTheOnesThatChanged()
    {
        var table = RenderComponent<BitAiDataTable>(p => p.Add(c => c.Rows, Json(RowsJson(64))));

        using (var log = Performance.RenderLog.Start(Renderer, table))
        {
            table.Render(p => p.Add(c => c.Rows, Json(RowsJson(64))));

            Assert.AreEqual(0, log.Of(Region), "Another document of the rows the table was built from.");
            Assert.IsEmpty(log.Appeared(Region));
        }

        using (var log = Performance.RenderLog.Start(Renderer, table))
        {
            table.Render(p => p.Add(c => c.Rows, Json(RowsJson(64, """{"a":"first"}"""))));

            Assert.AreEqual(0, log.Of(Region), "The region of all the rows, which is gone.");
            Assert.HasCount(2, log.Appeared(Region), "The regions the rows are split into.");
        }

        using (var log = Performance.RenderLog.Start(Renderer, table))
        {
            table.Render(p => p.Add(c => c.Rows, Json(RowsJson(64, """{"a":"changed"}"""))));

            Assert.AreEqual(1, log.Of(Region), "The changed row.");
            Assert.IsEmpty(log.Appeared(Region));
        }

        Assert.AreEqual("changed", table.FindAll("tbody td")[63].TextContent);

        using (var log = Performance.RenderLog.Start(Renderer, table))
        {
            table.Render(p => p.Add(c => c.Rows, Json(RowsJson(64, """{"a":"changed"},{"a":65}"""))));

            Assert.HasCount(1, log.Appeared(Region), "The row past the last region.");
            Assert.AreEqual(0, log.Of(Region), "The regions before it.");
        }

        CollectionAssert.AreEqual(Enumerable.Range(1, 65).Select(i => i == 64 ? "changed" : $"{i}").ToArray(),
                                  table.FindAll("tbody td").Select(td => td.TextContent).ToArray());

        using (var log = Performance.RenderLog.Start(Renderer, table))
        {
            table.Render(p => p.Add(c => c.Rows, Json(RowsJson(64, """{"a":"changed"},{"a":65}"""))));

            Assert.AreEqual(0, log.Of(Region), "Another document of the same rows.");
        }
    }

    // Most tables never change, and a region costs far more memory than a row, so such a table has one however many rows
    // it has. Drawn again with the page, it draws none of them.
    [TestMethod]
    public void BitAiDataTableShouldDrawTheRowsOfATableThatNeverChangedInOneRegion()
    {
        var rows = Json(RowsJson(500));
        var table = RenderComponent<BitAiDataTable>(p => p.Add(c => c.Rows, rows));

        using var log = Performance.RenderLog.Start(Renderer, table);
        table.Render(p => p.Add(c => c.Rows, rows));
        Assert.AreEqual(0, log.Of(Region));

        table.Render(p => p.Add(c => c.Rows, rows).Add(c => c.Classes, new() { Row = "c-row" }));
        Assert.AreEqual(1, log.Of(Region));
        Assert.IsEmpty(log.Appeared(Region));
        Assert.HasCount(500, table.FindAll("tr.c-row"));
    }

    // Whatever the rows were before - fewer, more, other ones, of other keys, none at all -, the table shows what one
    // handed them from the start does, also when the document of the ones before can no longer be read to compare with.
    [TestMethod,
        DataRow(false),
        DataRow(true)]
    public void BitAiDataTableShouldShowWhatATableHandedItsRowsFromTheStartDoes(bool disposed)
    {
        string[] frames =
        [
            RowsJson(1), RowsJson(31), RowsJson(33), RowsJson(70), RowsJson(70, """{"b":1,"a":2}"""), RowsJson(71, """{"a":1,"a":2}"""),
            RowsJson(40), RowsJson(40, "5"), RowsJson(41, """{"a":null,"c":{"d":[1,2]}}"""), "[]", RowsJson(3, """{"é":"ü"}"""), "7", RowsJson(65), "[{}]", RowsJson(2),
        ];

        var table = RenderComponent<BitAiDataTable>(p => p.Add(c => c.Rows, Json(frames[0])));
        JsonDocument? before = null;

        foreach (var frame in frames)
        {
            if (disposed) before?.Dispose();
            before = JsonDocument.Parse(frame);
            table.Render(p => p.Add(c => c.Rows, before.RootElement));

            var once = RenderComponent<BitAiDataTable>(p => p.Add(c => c.Rows, Json(frame)));

            Assert.AreEqual(once.Find("table").TextContent, table.Find("table").TextContent, frame);
            Assert.HasCount(once.FindAll("tbody td").Count, table.FindAll("tbody td"), frame);
        }
    }

    // A row kept from the frame before is drawn again when a later row brings a column, which it then has an empty cell
    // for, and when the classes or styles of the rows change.
    [TestMethod]
    public void BitAiDataTableShouldDrawEveryRowAgainForANewColumnOrNewRowClasses()
    {
        var table = RenderComponent<BitAiDataTable>(p => p.Add(c => c.Rows, Json("""[{"a":1},{"a":2}]""")));

        table.Render(p => p.Add(c => c.Rows, Json("""[{"a":1},{"a":2,"b":3}]""")));

        CollectionAssert.AreEqual(new[] { "1", "" }, table.FindAll("tbody tr")[0].QuerySelectorAll("td").Select(td => td.TextContent).ToArray());
        CollectionAssert.AreEqual(new[] { "2", "3" }, table.FindAll("tbody tr")[1].QuerySelectorAll("td").Select(td => td.TextContent).ToArray());

        table.Render(p => p.Add(c => c.Classes, new() { Row = "c-row" }).Add(c => c.Styles, new() { Cell = "color:red" }));

        Assert.IsTrue(table.FindAll("tbody tr").All(tr => tr.ClassList.Contains("c-row")));
        Assert.IsTrue(table.FindAll("tbody td").All(td => td.GetAttribute("style") == "color:red"));
    }

    [TestMethod]
    public void BitAiDataTableParamsShouldHaveCorrectParamName()
    {
        Assert.AreEqual("BitParams.BitAiDataTable", BitAiDataTableParams.ParamName);
        Assert.AreEqual(BitAiDataTableParams.ParamName, new BitAiDataTableParams().Name);
    }
}
