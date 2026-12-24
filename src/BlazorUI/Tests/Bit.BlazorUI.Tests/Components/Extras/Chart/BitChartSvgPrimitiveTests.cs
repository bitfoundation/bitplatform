using System;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using AngleSharp.Dom;
using Bunit;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.Chart;

/// <summary>
/// The one SVG element <see cref="BitChartSvgPrimitive"/> renders for a node of the chart's scene: an element per kind of
/// node, its numbers written through <see cref="BitChartSvg.N"/>, its title as an SVG tooltip, and nothing written for an
/// attribute the node leaves unset.
/// </summary>
[TestClass]
public class BitChartSvgPrimitiveTests : BunitTestContext
{
    [TestMethod]
    public void BitChartSvgPrimitiveShouldRenderNothingWithoutANode()
    {
        // A missing parameter renders nothing, never a NullReferenceException.
        var component = RenderComponent<BitChartSvgPrimitive>();

        Assert.AreEqual("", component.Markup.Trim());
    }

    // What a culture writes into a number and no SVG attribute may carry: the bidi marks before a minus sign, the minus
    // sign itself (U+2212) and the Arabic decimal and group separators.
    private static readonly Regex CultureMarks = new("[‎‏؜−٫٬]");

    [TestMethod]
    [DataRow(0d, "0")]
    [DataRow(12d, "12")]
    [DataRow(-1.5, "-1.5")]
    [DataRow(1.23456, "1.235")]
    [DataRow(1e7, "10000000")]
    public void NShouldRoundToThreeDecimalsAndWriteInvariantly(double value, string expected)
    {
        Assert.AreEqual(expected, BitChartSvg.N(value));
    }

    [TestMethod]
    [DataRow(double.NaN)]
    [DataRow(double.PositiveInfinity)]
    [DataRow(double.NegativeInfinity)]
    public void NShouldWriteZeroForANumberThatIsNotFinite(double value)
    {
        Assert.AreEqual("0", BitChartSvg.N(value));
    }

    [TestMethod]
    public void DashShouldJoinItsNumbersWithCommasAndWriteNothingForNone()
    {
        Assert.AreEqual("4,2.5,0.333", BitChartSvg.Dash([4, 2.5, 1d / 3]));
        Assert.AreEqual("", BitChartSvg.Dash(null));
        Assert.AreEqual("", BitChartSvg.Dash([]));
    }

    [TestMethod]
    public void BitChartSvgPrimitiveShouldRenderALine()
    {
        var component = Render(new BitChartSvgLine
        {
            X1 = 1.23456,
            Y1 = -2,
            X2 = 30,
            Y2 = 40.5,
            Stroke = "red",
            StrokeWidth = 2.5,
            Opacity = 0.5,
            Dash = "4,2",
            Transform = "translate(1,2)",
            CssClass = "grid",
        });

        var line = component.Find("line");
        Assert.AreEqual("1.235", line.GetAttribute("x1"));
        Assert.AreEqual("-2", line.GetAttribute("y1"));
        Assert.AreEqual("30", line.GetAttribute("x2"));
        Assert.AreEqual("40.5", line.GetAttribute("y2"));
        Assert.AreEqual("red", line.GetAttribute("stroke"));
        Assert.AreEqual("2.5", line.GetAttribute("stroke-width"));
        Assert.AreEqual("0.5", line.GetAttribute("opacity"));
        Assert.AreEqual("4,2", line.GetAttribute("stroke-dasharray"));
        Assert.AreEqual("translate(1,2)", line.GetAttribute("transform"));
        Assert.AreEqual("grid", line.GetAttribute("class"));
        Assert.AreEqual(1, component.Nodes.OfType<IElement>().Count());
    }

    [TestMethod]
    public void BitChartSvgPrimitiveShouldLeaveOutTheAttributesALineDoesNotSet()
    {
        var line = Render(new BitChartSvgLine { X2 = 10 }).Find("line");

        Assert.AreEqual("#000", line.GetAttribute("stroke"));
        Assert.AreEqual("1", line.GetAttribute("stroke-width"));
        Assert.AreEqual("1", line.GetAttribute("opacity"));
        Assert.IsFalse(line.HasAttribute("stroke-dasharray"));
        Assert.IsFalse(line.HasAttribute("transform"));
        Assert.IsFalse(line.HasAttribute("class"));
        Assert.AreEqual(0, line.Children.Length);
    }

    [TestMethod]
    public void BitChartSvgPrimitiveShouldRenderARect()
    {
        var rect = Render(new BitChartSvgRect
        {
            X = 10,
            Y = 20.0004,
            Width = 30.5,
            Height = 40,
            Rx = 4,
            Fill = "#336699",
            Stroke = "white",
            StrokeWidth = 1,
            Opacity = 0.25,
            Transform = "rotate(90)",
            CssClass = "bar",
        }).Find("rect");

        Assert.AreEqual("10", rect.GetAttribute("x"));
        Assert.AreEqual("20", rect.GetAttribute("y"));
        Assert.AreEqual("30.5", rect.GetAttribute("width"));
        Assert.AreEqual("40", rect.GetAttribute("height"));
        Assert.AreEqual("4", rect.GetAttribute("rx"));
        Assert.AreEqual("#336699", rect.GetAttribute("fill"));
        Assert.AreEqual("white", rect.GetAttribute("stroke"));
        Assert.AreEqual("1", rect.GetAttribute("stroke-width"));
        Assert.AreEqual("0.25", rect.GetAttribute("opacity"));
        Assert.AreEqual("rotate(90)", rect.GetAttribute("transform"));
        Assert.AreEqual("bar", rect.GetAttribute("class"));
    }

    [TestMethod]
    public void BitChartSvgPrimitiveShouldLeaveOutTheStrokeOfARectWithoutOne()
    {
        var rect = Render(new BitChartSvgRect { Width = 5, Height = 5 }).Find("rect");

        Assert.AreEqual("none", rect.GetAttribute("fill"));
        Assert.IsFalse(rect.HasAttribute("stroke"));
        Assert.AreEqual("0", rect.GetAttribute("stroke-width"));
        Assert.AreEqual("0", rect.GetAttribute("rx"));
        Assert.IsFalse(rect.HasAttribute("transform"));
        Assert.IsFalse(rect.HasAttribute("class"));
    }

    [TestMethod]
    public void BitChartSvgPrimitiveShouldRenderACircle()
    {
        var circle = Render(new BitChartSvgCircle
        {
            Cx = 5.5,
            Cy = -6,
            R = 3.14159,
            Fill = "blue",
            Stroke = "black",
            StrokeWidth = 2,
            Opacity = 0.75,
            Transform = "scale(2)",
            CssClass = "point",
        }).Find("circle");

        Assert.AreEqual("5.5", circle.GetAttribute("cx"));
        Assert.AreEqual("-6", circle.GetAttribute("cy"));
        Assert.AreEqual("3.142", circle.GetAttribute("r"));
        Assert.AreEqual("blue", circle.GetAttribute("fill"));
        Assert.AreEqual("black", circle.GetAttribute("stroke"));
        Assert.AreEqual("2", circle.GetAttribute("stroke-width"));
        Assert.AreEqual("0.75", circle.GetAttribute("opacity"));
        Assert.AreEqual("scale(2)", circle.GetAttribute("transform"));
        Assert.AreEqual("point", circle.GetAttribute("class"));
    }

    [TestMethod]
    public void BitChartSvgPrimitiveShouldRenderAPath()
    {
        var path = Render(new BitChartSvgPath
        {
            D = "M0,0 L10,10",
            Fill = "none",
            Stroke = "green",
            StrokeWidth = 1.5,
            Dash = "2,2",
            DashOffset = -3.25,
            LineCap = "round",
            LineJoin = "bevel",
            Opacity = 0.9,
            Transform = "translate(0,5)",
            CssClass = "series",
        }).Find("path");

        Assert.AreEqual("M0,0 L10,10", path.GetAttribute("d"));
        Assert.AreEqual("none", path.GetAttribute("fill"));
        Assert.AreEqual("green", path.GetAttribute("stroke"));
        Assert.AreEqual("1.5", path.GetAttribute("stroke-width"));
        Assert.AreEqual("2,2", path.GetAttribute("stroke-dasharray"));
        Assert.AreEqual("-3.25", path.GetAttribute("stroke-dashoffset"));
        Assert.AreEqual("round", path.GetAttribute("stroke-linecap"));
        Assert.AreEqual("bevel", path.GetAttribute("stroke-linejoin"));
        Assert.AreEqual("0.9", path.GetAttribute("opacity"));
        Assert.AreEqual("translate(0,5)", path.GetAttribute("transform"));
        Assert.AreEqual("series", path.GetAttribute("class"));
        Assert.IsFalse(HasPathLength(path));
    }

    [TestMethod]
    public void BitChartSvgPrimitiveShouldLeaveOutTheDashOffsetAndTheStrokeOfAPathWithoutThem()
    {
        var path = Render(new BitChartSvgPath { D = "M0,0" }).Find("path");

        Assert.IsFalse(path.HasAttribute("stroke-dashoffset"));
        Assert.IsFalse(path.HasAttribute("stroke-dasharray"));
        Assert.IsFalse(path.HasAttribute("stroke"));
        Assert.AreEqual("butt", path.GetAttribute("stroke-linecap"));
        Assert.AreEqual("miter", path.GetAttribute("stroke-linejoin"));
        Assert.IsFalse(path.HasAttribute("class"));
    }

    [TestMethod]
    public void BitChartSvgPrimitiveShouldDrawAPathInThroughAUnitPathLength()
    {
        var path = Render(new BitChartSvgPath { D = "M0,0 L1,1", AnimateDraw = true }).Find("path");

        Assert.AreEqual("bit-cht-draw", path.GetAttribute("class"));
        Assert.IsTrue(HasPathLength(path));
        Assert.AreEqual("1", path.Attributes.Single(a => string.Equals(a.Name, "pathLength", StringComparison.OrdinalIgnoreCase)).Value);
    }

    [TestMethod]
    public void BitChartSvgPrimitiveShouldLeaveTheDashOffsetOffAPathThatDrawsItselfIn()
    {
        // The stylesheet draws it as one dash of the path's whole length, which an offset would push off the line.
        var drawn = Render(new BitChartSvgPath { D = "M0,0 L1,1", DashOffset = 0.5, AnimateDraw = true }).Find("path");
        var faded = Render(new BitChartSvgPath { D = "M0,0 L1,1", Dash = "4 2", DashOffset = 0.5, AnimateFade = true }).Find("path");

        Assert.IsFalse(drawn.HasAttribute("stroke-dashoffset"));
        Assert.AreEqual("0.5", faded.GetAttribute("stroke-dashoffset"));
    }

    [TestMethod]
    public void BitChartSvgPrimitiveShouldFadeAPathInWithoutAPathLength()
    {
        var path = Render(new BitChartSvgPath { D = "M0,0 L1,1", AnimateFade = true }).Find("path");

        Assert.AreEqual("bit-cht-fade", path.GetAttribute("class"));
        Assert.IsFalse(HasPathLength(path));
    }

    [TestMethod]
    public void BitChartSvgPrimitiveShouldDrawRatherThanFadeAPathAskedForBoth()
    {
        var path = Render(new BitChartSvgPath { D = "M0,0", AnimateDraw = true, AnimateFade = true }).Find("path");

        Assert.AreEqual("bit-cht-draw", path.GetAttribute("class"));
    }

    [TestMethod]
    [DataRow(true, false, "series bit-cht-draw")]
    [DataRow(false, true, "series bit-cht-fade")]
    [DataRow(false, false, "series")]
    public void BitChartSvgPrimitiveShouldAddTheAnimationClassToThePathsOwnClass(bool draw, bool fade, string expected)
    {
        var path = Render(new BitChartSvgPath { D = "M0,0", CssClass = "series", AnimateDraw = draw, AnimateFade = fade }).Find("path");

        Assert.AreEqual(expected, path.GetAttribute("class"));
    }

    [TestMethod]
    public void BitChartSvgPrimitiveShouldRenderAClosedPolygon()
    {
        var polygon = Render(new BitChartSvgPolygon
        {
            Points = [(0, 0), (10.5, -2), (1d / 3, 4)],
            Fill = "yellow",
            Stroke = "orange",
            StrokeWidth = 2,
            Opacity = 0.4,
            Transform = "translate(3,3)",
            CssClass = "radar",
        }).Find("polygon");

        Assert.AreEqual("0,0 10.5,-2 0.333,4", polygon.GetAttribute("points"));
        Assert.AreEqual("yellow", polygon.GetAttribute("fill"));
        Assert.AreEqual("orange", polygon.GetAttribute("stroke"));
        Assert.AreEqual("2", polygon.GetAttribute("stroke-width"));
        Assert.AreEqual("round", polygon.GetAttribute("stroke-linejoin"));
        Assert.AreEqual("0.4", polygon.GetAttribute("opacity"));
        Assert.AreEqual("translate(3,3)", polygon.GetAttribute("transform"));
        Assert.AreEqual("radar", polygon.GetAttribute("class"));
    }

    [TestMethod]
    public void BitChartSvgPrimitiveShouldRenderAnOpenPolygonAsAnUnfilledPolyline()
    {
        var component = Render(new BitChartSvgPolygon
        {
            Points = [(1, 2), (3, 4)],
            Closed = false,
            Fill = "yellow",
            Stroke = "orange",
            StrokeWidth = 1.25,
            CssClass = "radar",
        });

        Assert.AreEqual(0, component.FindAll("polygon").Count);
        var polyline = component.Find("polyline");
        Assert.AreEqual("1,2 3,4", polyline.GetAttribute("points"));
        Assert.AreEqual("none", polyline.GetAttribute("fill"));
        Assert.AreEqual("orange", polyline.GetAttribute("stroke"));
        Assert.AreEqual("1.25", polyline.GetAttribute("stroke-width"));
        Assert.AreEqual("1", polyline.GetAttribute("opacity"));
        Assert.AreEqual("radar", polyline.GetAttribute("class"));
        Assert.IsFalse(polyline.HasAttribute("stroke-linejoin"));
    }

    [TestMethod]
    public void BitChartSvgPrimitiveShouldRenderAnEmptyPolygonWithNoPoints()
    {
        var polygon = Render(new BitChartSvgPolygon()).Find("polygon");

        Assert.AreEqual("", polygon.GetAttribute("points"));
    }

    [TestMethod]
    public void BitChartSvgPrimitiveShouldRenderAText()
    {
        var text = Render(new BitChartSvgText
        {
            X = 10.5,
            Y = -20,
            Text = "Revenue",
            Fill = "#333",
            FontFamily = "Segoe UI",
            FontSize = 13.33333,
            FontWeight = "bold",
            FontStyle = "italic",
            Anchor = "middle",
            Baseline = "central",
            Opacity = 0.8,
            CssClass = "label",
        }).Find("text");

        Assert.AreEqual("10.5", text.GetAttribute("x"));
        Assert.AreEqual("-20", text.GetAttribute("y"));
        Assert.AreEqual("#333", text.GetAttribute("fill"));
        Assert.AreEqual("Segoe UI", text.GetAttribute("font-family"));
        Assert.AreEqual("13.333", text.GetAttribute("font-size"));
        Assert.AreEqual("bold", text.GetAttribute("font-weight"));
        Assert.AreEqual("italic", text.GetAttribute("font-style"));
        Assert.AreEqual("middle", text.GetAttribute("text-anchor"));
        Assert.AreEqual("central", text.GetAttribute("dominant-baseline"));
        Assert.AreEqual("0.8", text.GetAttribute("opacity"));
        Assert.AreEqual("label", text.GetAttribute("class"));
        Assert.AreEqual("Revenue", text.TextContent);
        Assert.IsFalse(text.HasAttribute("transform"));
    }

    [TestMethod]
    public void BitChartSvgPrimitiveShouldRenderATextWithItsDefaults()
    {
        var text = Render(new BitChartSvgText { Text = "A" }).Find("text");

        Assert.AreEqual("#000", text.GetAttribute("fill"));
        Assert.AreEqual("sans-serif", text.GetAttribute("font-family"));
        Assert.AreEqual("12", text.GetAttribute("font-size"));
        Assert.AreEqual("normal", text.GetAttribute("font-weight"));
        Assert.AreEqual("normal", text.GetAttribute("font-style"));
        Assert.AreEqual("start", text.GetAttribute("text-anchor"));
        Assert.AreEqual("auto", text.GetAttribute("dominant-baseline"));
        Assert.AreEqual("1", text.GetAttribute("opacity"));
        Assert.IsFalse(text.HasAttribute("class"));
        Assert.IsFalse(text.HasAttribute("transform"));
        Assert.AreEqual(0, text.Children.Length);
    }

    [TestMethod]
    public void BitChartSvgPrimitiveShouldRotateATextAroundItsOwnPoint()
    {
        var text = Render(new BitChartSvgText { X = 10, Y = 20.5, Rotation = -45, Text = "Slanted" }).Find("text");

        Assert.AreEqual("rotate(-45 10 20.5)", text.GetAttribute("transform"));
    }

    [TestMethod]
    public void BitChartSvgPrimitiveShouldApplyATextsTransformAheadOfItsRotation()
    {
        var rotated = Render(new BitChartSvgText { X = 1, Y = 2, Rotation = 90, Transform = "translate(5,5)", Text = "R" }).Find("text");
        var moved = Render(new BitChartSvgText { X = 1, Y = 2, Transform = "translate(5,5)", Text = "M" }).Find("text");

        Assert.AreEqual("translate(5,5) rotate(90 1 2)", rotated.GetAttribute("transform"));
        Assert.AreEqual("translate(5,5)", moved.GetAttribute("transform"));
    }

    [TestMethod]
    public void BitChartSvgPrimitiveShouldAnchorAPhysicallyPlacedTextLeftToRightThroughATspan()
    {
        var text = Render(new BitChartSvgText { Text = "Q1 2025", Anchor = "end", PhysicalAnchor = true }).Find("text");

        // The direction goes on a tspan around the text rather than on the text element, which sets the direction the
        // label reads in.
        Assert.IsFalse(text.HasAttribute("direction"));
        var tspan = text.QuerySelector("tspan")!;
        Assert.IsNotNull(tspan);
        Assert.AreEqual("ltr", tspan.GetAttribute("direction"));
        Assert.AreEqual("Q1 2025", tspan.TextContent);
        Assert.AreEqual("end", text.GetAttribute("text-anchor"));
    }

    [TestMethod]
    public void BitChartSvgPrimitiveShouldRenderATextWithoutATspanUnlessItIsPhysicallyAnchored()
    {
        var text = Render(new BitChartSvgText { Text = "Q1 2025", Anchor = "end" }).Find("text");

        Assert.IsNull(text.QuerySelector("tspan"));
        Assert.AreEqual("Q1 2025", text.TextContent);
    }

    [TestMethod]
    public void BitChartSvgPrimitiveShouldEncodeTheTextAndTheTitleOfAText()
    {
        var component = Render(new BitChartSvgText { Text = "<b>Sales</b> & more", Title = "<i>tip</i>" });

        var text = component.Find("text");
        Assert.IsNull(text.QuerySelector("b"));
        Assert.IsNull(text.QuerySelector("i"));
        StringAssert.StartsWith(text.TextContent, "<b>Sales</b> & more");
        Assert.AreEqual("<i>tip</i>", text.QuerySelector("title")!.TextContent);
    }

    [TestMethod]
    public void BitChartSvgPrimitiveShouldPutTheTitleOfATextAfterItsText()
    {
        var text = Render(new BitChartSvgText { Text = "Label", Title = "Full label", PhysicalAnchor = true }).Find("text");

        Assert.AreEqual(2, text.Children.Length);
        Assert.AreEqual("tspan", text.Children[0].LocalName);
        Assert.AreEqual("title", text.Children[1].LocalName);
        Assert.AreEqual("Full label", text.Children[1].TextContent);
    }

    [TestMethod]
    public void BitChartSvgPrimitiveShouldGiveEveryKindOfNodeItsTitleAsATooltip()
    {
        foreach (var (node, tag) in EveryKindOfNode("Tooltip text"))
        {
            var element = Render(node).Find(tag);
            var titles = element.Children.Where(c => c.LocalName == "title").ToList();

            Assert.AreEqual(1, titles.Count, tag);
            Assert.AreEqual("Tooltip text", titles[0].TextContent, tag);
        }
    }

    [TestMethod]
    public void BitChartSvgPrimitiveShouldGiveNoNodeAnEmptyTitle()
    {
        foreach (var title in new[] { null, "" })
        {
            foreach (var (node, tag) in EveryKindOfNode(title))
            {
                var element = Render(node).Find(tag);

                Assert.IsFalse(element.Children.Any(c => c.LocalName == "title"), tag);
            }
        }
    }

    [TestMethod]
    public void BitChartSvgPrimitiveShouldRenderNothingForAKindOfNodeItDoesNotKnow()
    {
        var component = Render(new UnknownNode { Title = "Nothing", CssClass = "unknown" });

        Assert.AreEqual(string.Empty, component.Markup.Trim());
    }

    [TestMethod]
    public void BitChartSvgPrimitiveShouldWriteNoNumberThatIsNotFinite()
    {
        var circle = Render(new BitChartSvgCircle { Cx = double.NaN, Cy = double.PositiveInfinity, R = double.NegativeInfinity, Opacity = double.NaN }).Find("circle");

        Assert.AreEqual("0", circle.GetAttribute("cx"));
        Assert.AreEqual("0", circle.GetAttribute("cy"));
        Assert.AreEqual("0", circle.GetAttribute("r"));
        Assert.AreEqual("0", circle.GetAttribute("opacity"));
    }

    [TestMethod]
    public void BitChartSvgPrimitiveShouldNotWriteTheIndexesOfItsDataPoint()
    {
        var rect = Render(new BitChartSvgRect { Width = 1, Height = 1, DatasetIndex = 2, DataIndex = 3 }).Find("rect");

        Assert.IsFalse(rect.Attributes.Any(a => a.Value is "2" or "3"));
    }

    [TestMethod, DataRow("fa-IR"), DataRow("ar-SA"), DataRow("de-DE")]
    public void BitChartSvgPrimitiveShouldWriteEveryNumberInvariantlyInEveryCulture(string culture)
    {
        var (current, defaultCulture) = (CultureInfo.CurrentCulture, CultureInfo.DefaultThreadCurrentCulture);

        try
        {
            CultureInfo.CurrentCulture = CultureInfo.DefaultThreadCurrentCulture = CultureInfo.GetCultureInfo(culture);

            var nodes = new BitChartSvgNode[]
            {
                new BitChartSvgLine { X1 = -1.5, Y1 = 2.25, X2 = -3, Y2 = 4.5, StrokeWidth = 1.5, Opacity = 0.5 },
                new BitChartSvgRect { X = -1.5, Y = -2.5, Width = 3.5, Height = 4.5, Rx = 0.5, StrokeWidth = 1.5, Opacity = 0.5 },
                new BitChartSvgCircle { Cx = -1.5, Cy = -2.5, R = 3.5, StrokeWidth = 1.5, Opacity = 0.5 },
                new BitChartSvgPath { D = "M0,0", StrokeWidth = 1.5, DashOffset = -2.5, Opacity = 0.5 },
                new BitChartSvgPolygon { Points = [(-1.5, 2.5), (3.5, -4.5)], StrokeWidth = 1.5, Opacity = 0.5 },
                new BitChartSvgPolygon { Points = [(-1.5, 2.5), (3.5, -4.5)], Closed = false, StrokeWidth = 1.5, Opacity = 0.5 },
                new BitChartSvgText { X = -1.5, Y = 2.5, FontSize = 12.5, Rotation = -30.5, Opacity = 0.5, Text = "t" },
            };

            foreach (var node in nodes)
            {
                var component = Render(node);
                var offenders = component.FindAll("*")
                                         .SelectMany(e => e.Attributes.Select(a => $"<{e.LocalName}> {a.Name}=\"{a.Value}\""))
                                         .Where(a => CultureMarks.IsMatch(a) || a.Contains(','))
                                         .Where(a => a.Contains("points=") is false && a.Contains(" d=") is false)
                                         .ToList();

                Assert.IsEmpty(offenders, string.Join(Environment.NewLine, offenders));
            }

            Assert.AreEqual("-1.5,2.5 3.5,-4.5", Render(nodes[4]).Find("polygon").GetAttribute("points"));
            Assert.AreEqual("rotate(-30.5 -1.5 2.5)", Render(nodes[6]).Find("text").GetAttribute("transform"));
            Assert.AreEqual("-2.5", Render(nodes[3]).Find("path").GetAttribute("stroke-dashoffset"));
        }
        finally
        {
            (CultureInfo.CurrentCulture, CultureInfo.DefaultThreadCurrentCulture) = (current, defaultCulture);
        }
    }

    [TestMethod]
    public void BitChartSvgPrimitiveShouldFollowANewNode()
    {
        var component = Render(new BitChartSvgCircle { R = 1 });
        Assert.AreEqual(1, component.FindAll("circle").Count);

        component.Render(parameters => parameters.Add(p => p.Node, new BitChartSvgRect { Width = 2, Height = 2 }));

        Assert.AreEqual(0, component.FindAll("circle").Count);
        Assert.AreEqual("2", component.Find("rect").GetAttribute("width"));
    }

    private IRenderedComponent<BitChartSvgPrimitive> Render(BitChartSvgNode node)
        => RenderComponent<BitChartSvgPrimitive>(parameters => parameters.Add(p => p.Node, node));

    private static bool HasPathLength(IElement path)
        => path.Attributes.Any(a => string.Equals(a.Name, "pathLength", StringComparison.OrdinalIgnoreCase));

    private static (BitChartSvgNode Node, string Tag)[] EveryKindOfNode(string? title) =>
    [
        (new BitChartSvgLine { Title = title }, "line"),
        (new BitChartSvgRect { Title = title }, "rect"),
        (new BitChartSvgCircle { Title = title }, "circle"),
        (new BitChartSvgPath { Title = title }, "path"),
        (new BitChartSvgPolygon { Title = title }, "polygon"),
        (new BitChartSvgPolygon { Title = title, Closed = false }, "polyline"),
        (new BitChartSvgText { Title = title, Text = "t" }, "text"),
    ];

    private sealed class UnknownNode : BitChartSvgNode;
}
