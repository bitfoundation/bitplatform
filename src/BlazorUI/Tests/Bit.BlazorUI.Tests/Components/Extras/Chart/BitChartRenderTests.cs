using System;
using System.Linq;
using System.Threading.Tasks;
using Bunit;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.Chart;

/// <summary>
/// What BitChart builds and draws again: a page rendering with the same inputs builds no scene, so no primitive draws
/// again, while new data, a point added, other options, another type or a dataset hidden in place build it; a value
/// changed in place shows once Refresh is called, as its documentation says; the handlers of the elements keep their
/// ids from one render to the next; a primitive draws again only for another node; a legend that changes nothing for
/// the pointer renders nothing; a legend click renders no more than its event does; and the wheel's notches summed
/// zoom as far as the notches one by one. A hover draws the runs of elements it activates and lets go of, and no other
/// layer of the drawing nor the data table.
/// </summary>
[TestClass]
public class BitChartRenderTests : BunitTestContext
{
    private static BitChartData TwoSeries() => new()
    {
        Labels = { "Jan", "Feb", "Mar" },
        Datasets =
        {
            new BitChartDataset { Label = "Alpha", Data = { 1, 2, 3 } },
            new BitChartDataset { Label = "Beta", Data = { 3, 2, 1 } }
        }
    };

    private IRenderedComponent<BitChart> Render(BitChartData data, BitChartOptions options, BitChartType type = BitChartType.Bar)
        => RenderComponent<BitChart>(p =>
        {
            p.Add(c => c.Type, type);
            p.Add(c => c.Data, data);
            p.Add(c => c.Options, options);
        });

    private static void Again(IRenderedComponent<BitChart> component, BitChartData data, BitChartOptions options, BitChartType type = BitChartType.Bar)
        => component.Render(p =>
        {
            p.Add(c => c.Type, type);
            p.Add(c => c.Data, data);
            p.Add(c => c.Options, options);
        });

    private static int[] PrimitiveRenders(IRenderedComponent<BitChart> component)
        => component.FindComponents<BitChartSvgPrimitive>().Select(p => p.RenderCount).ToArray();

    private static string? FirstBarHeight(IRenderedComponent<BitChart> component)
        => component.FindAll("g.bit-cht-el rect")[0].GetAttribute("height");

    [TestMethod]
    public void APageRenderingWithTheSameInputsShouldBuildNoScene()
    {
        var data = TwoSeries();
        var options = new BitChartOptions();
        var component = Render(data, options);
        var renders = PrimitiveRenders(component);

        Again(component, data, options);
        Again(component, data, options);

        CollectionAssert.AreEqual(renders, PrimitiveRenders(component), "No primitive drew again.");
    }

    [TestMethod]
    [DataRow("Data")]
    [DataRow("PointAdded")]
    [DataRow("Options")]
    [DataRow("Type")]
    [DataRow("Hidden")]
    [DataRow("Labels")]
    public void AnInputChangedShouldBuildTheSceneAgain(string change)
    {
        var data = TwoSeries();
        var options = new BitChartOptions();
        var component = Render(data, options);
        var bars = component.FindAll("g.bit-cht-el").Count;
        var renders = PrimitiveRenders(component);

        var type = BitChartType.Bar;
        switch (change)
        {
            case "Data": data = TwoSeries(); data.Datasets[0].Data[0] = 9; break;
            case "PointAdded": data.Datasets[0].Data.Add(4); data.Datasets[1].Data.Add(4); data.Labels.Add("Apr"); break;
            case "Options": options = new BitChartOptions { IndexAxis = BitChartIndexAxis.Y }; break;
            case "Type": type = BitChartType.Line; break;
            case "Hidden": data.Datasets[1].Hidden = true; break;
            case "Labels": data.Labels = ["A", "B", "C"]; break;
        }
        Again(component, data, options, type);

        Assert.IsTrue(component.FindComponents<BitChartSvgPrimitive>().Any(p => p.RenderCount > 1) || PrimitiveRenders(component).Length != renders.Length,
                      "The scene was built again.");
        switch (change)
        {
            case "PointAdded": Assert.AreEqual(bars + 2, component.FindAll("g.bit-cht-el").Count); break;
            case "Hidden": Assert.AreEqual(bars / 2, component.FindAll("g.bit-cht-el").Count); break;
            case "Labels": StringAssert.Contains(component.Find(".bit-cht-svg").TextContent, "B"); break;
        }
    }

    [TestMethod]
    [DataRow("Type")]
    [DataRow("Options")]
    [DataRow("Data")]
    public void APartReplacedOnTheSameConfigShouldShowOnTheNextParentRender(string part)
    {
        static BitChartData Data(params double[] values) => new()
        {
            Labels = { "Jan", "Feb", "Mar" },
            Datasets = { new BitChartDataset { Label = "Alpha", Data = [.. values.Select(v => (double?)v)] } }
        };
        var config = new BitChartConfig(BitChartType.Bar, Data(1, 2, 3));
        var component = RenderComponent<BitChart>(p => p.Add(c => c.Config, config));
        var before = component.Find("svg.bit-cht-svg").InnerHtml;

        switch (part)
        {
            case "Type": config.Type = BitChartType.Line; break;
            case "Options": config.Options = new BitChartOptions { IndexAxis = BitChartIndexAxis.Y }; break;
            case "Data": config.Data = Data(3, 1, 2); break;
        }
        component.Render(p => p.Add(c => c.Config, config));

        Assert.AreNotEqual(before, component.Find("svg.bit-cht-svg").InnerHtml);
    }

    [TestMethod]
    public void AValueChangedInPlaceShouldShowOnceRefreshIsCalled()
    {
        var data = TwoSeries();
        var options = new BitChartOptions();
        var component = Render(data, options);
        var height = FirstBarHeight(component);

        data.Datasets[0].Data[0] = 2.5;
        Again(component, data, options);
        Assert.AreEqual(height, FirstBarHeight(component), "Nothing the page handed in changed.");

        component.InvokeAsync(component.Instance.Refresh);

        Assert.AreNotEqual(height, FirstBarHeight(component));
    }

    [TestMethod]
    public void TheHandlersOfTheElementsShouldKeepTheirIdsFromOneRenderToTheNext()
    {
        var data = TwoSeries();
        var options = new BitChartOptions();
        var component = Render(data, options);
        string? Ids() => string.Join(",", component.FindAll("g.bit-cht-el").Select(g =>
            $"{g.GetAttribute("blazor:onmouseenter")}/{g.GetAttribute("blazor:onpointerdown")}/{g.GetAttribute("blazor:onclick")}"));
        var ids = Ids();

        component.FindAll("g.bit-cht-el")[1].MouseEnter();
        Again(component, data, options);

        Assert.AreEqual(ids, Ids());
    }

    private static BitChartData Line(int points) => new()
    {
        Labels = [.. Enumerable.Range(0, points).Select(i => $"p{i}")],
        Datasets = { new BitChartDataset { Label = "Alpha", Data = [.. Enumerable.Range(0, points).Select(i => (double?)i)] } }
    };

    private static int[] Renders<TState>(IRenderedComponent<BitChart> component) where TState : IEquatable<TState>
        => [.. component.FindComponents<_BitItemGate<TState>>().Select(g => g.RenderCount)];

    [TestMethod]
    public void AHoverShouldDrawOnlyTheRunsOfElementsItActivates()
    {
        var component = Render(Line(200), new BitChartOptions(), BitChartType.Line);
        CollectionAssert.AreEqual(new[] { 1, 1, 1, 1 }, Renders<BitChart.ElementsState>(component), "200 elements are four runs of up to 64.");

        component.FindAll("g.bit-cht-el")[70].MouseEnter();
        Assert.AreEqual(1, component.FindAll(".bit-cht-tt").Count);
        Assert.AreEqual(70, component.FindAll("g.bit-cht-el").ToList().FindIndex(g => g.ClassList.Contains("bit-cht-active")));
        CollectionAssert.AreEqual(new[] { 1, 2, 1, 1 }, Renders<BitChart.ElementsState>(component));

        // From one element to another of the next run, without a leave between.
        component.FindAll("g.bit-cht-el")[130].MouseEnter();
        Assert.AreEqual(130, component.FindAll("g.bit-cht-el").ToList().FindIndex(g => g.ClassList.Contains("bit-cht-active")));
        CollectionAssert.AreEqual(new[] { 1, 3, 2, 1 }, Renders<BitChart.ElementsState>(component));

        component.FindAll("g.bit-cht-el")[130].MouseLeave();
        Assert.AreEqual(0, component.FindAll(".bit-cht-active, .bit-cht-tt").Count);
        CollectionAssert.AreEqual(new[] { 1, 3, 3, 1 }, Renders<BitChart.ElementsState>(component));

        CollectionAssert.AreEqual(new[] { 1, 1, 1 }, Renders<BitChart.LayerState>(component), "The background, the series and the foreground.");
        CollectionAssert.AreEqual(new[] { 1 }, Renders<BitChart.BandsState>(component));
        CollectionAssert.AreEqual(new[] { 1 }, Renders<BitChart.TableState>(component));
    }

    [TestMethod]
    public void AHoverShouldActivateEveryElementOfItsDatasetInDatasetMode()
    {
        var options = new BitChartOptions { Interaction = { Mode = BitChartInteractionMode.Dataset } };
        var component = Render(Line(130), options, BitChartType.Line);

        component.FindAll("g.bit-cht-el")[0].MouseEnter();

        Assert.AreEqual(130, component.FindAll(".bit-cht-active").Count);
    }

    [TestMethod]
    public void ALayerShouldDrawAgainForWhatItReadsBesideTheScene()
    {
        var data = TwoSeries();
        var options = new BitChartOptions();
        var component = Render(data, options);
        var elements = Renders<BitChart.ElementsState>(component)[0];
        var bands = Renders<BitChart.BandsState>(component)[0];

        component.Render(p => p.Add(c => c.OnElementClick, () => { }));
        Assert.AreEqual(elements + 1, Renders<BitChart.ElementsState>(component)[0]);
        Assert.AreEqual(bands + 1, Renders<BitChart.BandsState>(component)[0]);
        StringAssert.Contains(component.FindAll("g.bit-cht-el")[0].GetAttribute("style"), "cursor:pointer");
        StringAssert.Contains(component.Find(".bit-cht-band").GetAttribute("style"), "cursor:pointer");

        component.Render(p => p.Add(c => c.AriaLabel, "Sales"));
        StringAssert.StartsWith(component.Find("caption").TextContent, "Sales");
        Assert.AreEqual(elements + 1, Renders<BitChart.ElementsState>(component)[0]);
    }

    [TestMethod]
    public void APrimitiveShouldDrawAgainOnlyForAnotherNode()
    {
        var node = new BitChartSvgCircle { Cx = 1, Cy = 2, R = 3 };
        var component = RenderComponent<BitChartSvgPrimitive>(p => p.Add(c => c.Node, node));

        component.Render(p => p.Add(c => c.Node, node));
        Assert.AreEqual(1, component.RenderCount);

        component.Render(p => p.Add(c => c.Node, new BitChartSvgCircle { Cx = 4, Cy = 2, R = 3 }));
        Assert.AreEqual(2, component.RenderCount);
        Assert.AreEqual("4", component.Find("circle").GetAttribute("cx"));
    }

    [TestMethod]
    public void ALegendThatChangesNothingForThePointerShouldRenderNothing()
    {
        var options = new BitChartOptions { Plugins = { Legend = { HighlightOnHover = false } } };
        var component = Render(TwoSeries(), options);
        var renders = component.RenderCount;

        component.FindAll(".bit-cht-lgd-itm")[0].MouseEnter();
        component.FindAll(".bit-cht-lgd-itm")[0].MouseLeave();
        component.FindAll(".bit-cht-lgd-itm")[0].Focus();
        component.FindAll(".bit-cht-lgd-itm")[0].Blur();

        Assert.AreEqual(renders, component.RenderCount);
    }

    [TestMethod]
    public void ALegendHighlightingOnHoverShouldRenderAsTheHighlightChanges()
    {
        var component = Render(TwoSeries(), new BitChartOptions());
        var renders = component.RenderCount;

        component.FindAll(".bit-cht-lgd-itm")[0].MouseEnter();
        Assert.AreEqual(renders + 1, component.RenderCount);
        Assert.IsTrue(component.FindAll("g.bit-cht-el").Any(g => g.ClassList.Contains("bit-cht-dim")));

        component.FindAll(".bit-cht-lgd-itm")[0].MouseEnter();
        Assert.AreEqual(renders + 1, component.RenderCount, "The same highlight again changes nothing.");

        component.FindAll(".bit-cht-lgd-itm")[0].MouseLeave();
        Assert.AreEqual(renders + 2, component.RenderCount);
        Assert.IsFalse(component.FindAll("g.bit-cht-el").Any(g => g.ClassList.Contains("bit-cht-dim")));

        component.FindAll(".bit-cht-lgd-itm")[0].MouseLeave();
        Assert.AreEqual(renders + 2, component.RenderCount);
    }

    [TestMethod]
    public async Task ALegendClickShouldNotRenderAgainAfterItsCallback()
    {
        var component = RenderComponent<BitChart>(p =>
        {
            p.Add(c => c.Type, BitChartType.Bar);
            p.Add(c => c.Data, TwoSeries());
            p.Add(c => c.OnLegendItemClick, async (BitChartLegendItemModel _) => await Task.Yield());
        });
        var renders = component.RenderCount;

        await component.FindAll(".bit-cht-lgd-itm")[0].ClickAsync(new MouseEventArgs());

        Assert.AreEqual("false", component.FindAll(".bit-cht-lgd-itm")[0].GetAttribute("aria-pressed"), "The series is hidden.");
        // The click's render and its completion's; with the trailing StateHasChanged, three.
        Assert.AreEqual(renders + 2, component.RenderCount);
    }

    [TestMethod]
    public void TheRoomOfAnAlignedLabelShouldFollowTheDirection()
    {
        // A label aligned to the Start runs rightwards from its tick, or leftwards in a right-to-left chart, so the room
        // for the outer one is on the other side once the direction changes (#15980).
        var data = TwoSeries();
        var options = new BitChartOptions
        {
            Scales = { ["x"] = new BitChartScaleOptions { Id = "x", Type = BitChartScaleType.Category, Ticks = { Align = BitPlacement.Start } }, ["y"] = new BitChartScaleOptions { Id = "y", Display = false } }
        };
        var component = Render(data, options, BitChartType.Line);
        double X(string label) => double.Parse(component.FindAll("text").First(t => t.TextContent == label).GetAttribute("x")!, System.Globalization.CultureInfo.InvariantCulture);

        Assert.AreEqual(4, X("Jan"), 0.01);
        Assert.AreEqual(596 - BitChartTextMeasure.Width("Mar", new BitChartFont().Size), X("Mar"), 0.01);

        component.Render(p => p.Add(c => c.Dir, BitDir.Rtl));

        Assert.AreEqual(4 + BitChartTextMeasure.Width("Jan", new BitChartFont().Size), X("Jan"), 0.01);
        Assert.AreEqual(596, X("Mar"), 0.01);
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow(BitDir.Auto)]
    [DataRow(BitDir.Ltr)]
    [DataRow(BitDir.Rtl)]
    public async Task TheRoomOfAnAlignedLabelShouldFollowTheDirectionOfThePageDirDoesNotName(BitDir? dir)
    {
        // The labels follow the direction the page lays the chart out in, which the script reports (#15980).
        var options = new BitChartOptions
        {
            Scales = { ["x"] = new BitChartScaleOptions { Id = "x", Type = BitChartScaleType.Category, Ticks = { Align = BitPlacement.Start } }, ["y"] = new BitChartScaleOptions { Id = "y", Display = false } }
        };
        var component = RenderComponent<BitChart>(p =>
        {
            p.Add(c => c.Type, BitChartType.Line);
            p.Add(c => c.Data, TwoSeries());
            p.Add(c => c.Options, options);
            p.Add(c => c.Dir, dir);
        });
        double First() => double.Parse(component.FindAll("text").First(t => t.TextContent == "Jan").GetAttribute("x")!, System.Globalization.CultureInfo.InvariantCulture);
        double ltr = 4, rtl = 4 + BitChartTextMeasure.Width("Jan", new BitChartFont().Size);

        Assert.AreEqual(dir == BitDir.Rtl ? rtl : ltr, First(), 0.01);

        await component.InvokeAsync(() => component.Instance.OnDirectionChange(true));
        Assert.AreEqual(dir == BitDir.Ltr ? ltr : rtl, First(), 0.01);

        await component.InvokeAsync(() => component.Instance.OnDirectionChange(false));
        Assert.AreEqual(dir == BitDir.Rtl ? rtl : ltr, First(), 0.01);
    }

    [TestMethod]
    public async Task RefreshShouldMeasureTheTextsACallbackWritesAgain()
    {
        // The room for the widest label of a zoomable axis is kept while it pans, but not past a Refresh, which draws what
        // the callback writes now (#15980).
        string last = "A considerably longer month";
        int calls = 0;
        var options = new BitChartOptions
        {
            Zoom = { Enabled = true },
            Scales =
            {
                ["x"] = new BitChartScaleOptions { Id = "x", Type = BitChartScaleType.Category, Ticks = { MaxRotation = 0, Callback = (v, _) => { calls++; return v == 2 ? last : "A"; } } },
                ["y"] = new BitChartScaleOptions { Id = "y", Display = false }
            }
        };
        var component = Render(TwoSeries(), options, BitChartType.Line);
        double LastX() => component.FindAll("text").Where(t => t.TextContent is "A" || t.TextContent == last)
            .Max(t => double.Parse(t.GetAttribute("x")!, System.Globalization.CultureInfo.InvariantCulture));
        double Room() => 596 - BitChartTextMeasure.Width(last, new BitChartFont().Size) / 2;

        Assert.AreEqual(Room(), LastX(), 0.01);

        // A rebuild for the same inputs calls it for the labels it draws alone.
        calls = 0;
        await component.InvokeAsync(() => component.Instance.OnDirectionChange(true));
        int rebuilt = calls;

        last = "Mar";
        calls = 0;
        await component.InvokeAsync(component.Instance.Refresh);
        Assert.IsTrue(calls > rebuilt, "every category is measured again");
        Assert.AreEqual(Room(), LastX(), 0.01);
    }

    [TestMethod]
    public async Task TheWheelsNotchesSummedShouldZoomAsFarAsTheNotchesOneByOne()
    {
        BitChartOptions Zoom() => new()
        {
            Zoom = new BitChartZoomOptions { Enabled = true, Mode = BitChartZoomMode.X },
            Scales = { ["x"] = new BitChartScaleOptions { Id = "x", Type = BitChartScaleType.Linear } }
        };
        var data = new BitChartData { Datasets = { new BitChartDataset { Points = [.. Enumerable.Range(0, 51).Select(i => new BitChartDataPoint(i, i))] } } };
        var one = Render(data, Zoom(), BitChartType.Scatter);
        var summed = Render(data, Zoom(), BitChartType.Scatter);

        for (int i = 0; i < 3; i++) await one.InvokeAsync(() => one.Instance.OnWheelZoom(0.3, 0.5, -100));
        await summed.InvokeAsync(() => summed.Instance.OnWheelZoomSteps(0.3, 0.5, -3));

        var a = one.Instance.GetAxisRange("x")!.Value;
        var b = summed.Instance.GetAxisRange("x")!.Value;
        Assert.AreEqual(a.Min, b.Min, 1e-9);
        Assert.AreEqual(a.Max, b.Max, 1e-9);
        Assert.IsTrue(b.Max - b.Min < 50, $"{b.Min}..{b.Max}");

        await summed.InvokeAsync(() => summed.Instance.OnWheelZoomSteps(0.3, 0.5, 0));
        Assert.AreEqual(b, summed.Instance.GetAxisRange("x")!.Value, "No notch zooms nothing.");
    }
}
