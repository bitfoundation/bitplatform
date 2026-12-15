using System;
using System.Linq;
using System.Threading;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Progress.Shimmer;

[TestClass]
public class BitShimmerTests : BunitTestContext
{
    [TestMethod]
    public void BitShimmerShouldRenderRootElement()
    {
        var component = RenderComponent<BitShimmer>();

        var root = component.Find(".bit-smr");

        Assert.IsNotNull(root);
        Assert.AreEqual("div", root.TagName.ToLowerInvariant());
    }

    [TestMethod]
    public void BitShimmerShouldRenderTheDefaultPlaceholder()
    {
        var component = RenderComponent<BitShimmer>();

        var wrapper = component.Find(".bit-smr-wrp");
        var shimmer = component.Find(".bit-smr-anm");

        Assert.IsNotNull(wrapper);
        Assert.IsNotNull(shimmer);
        Assert.IsTrue(shimmer.ClassList.Contains("bit-smr-wav"));
    }

    [TestMethod]
    public void BitShimmerShouldRenderTheUniqueIdOnTheRootOnlyWhenAutoIdAsksForIt()
    {
        // Nothing reads the id of a shimmer, so it renders none of its own unless AutoId asks for one.
        var component = RenderComponent<BitShimmer>();

        Assert.IsFalse(component.Find(".bit-smr").HasAttribute("id"));

        component.Render(parameters => parameters.Add(p => p.AutoId, true));

        Assert.AreEqual(component.Instance.UniqueId, component.Find(".bit-smr").GetAttribute("id"));
    }

    [TestMethod]
    public void BitShimmerShouldRespectId()
    {
        var component = RenderComponent<BitShimmer>(parameters => parameters.Add(p => p.Id, "custom-id"));

        Assert.AreEqual("custom-id", component.Find(".bit-smr").GetAttribute("id"));
    }

    [TestMethod]
    public void BitShimmerShouldRespectAriaLabel()
    {
        var component = RenderComponent<BitShimmer>(parameters => parameters.Add(p => p.AriaLabel, "Loading content"));

        Assert.AreEqual("Loading content", component.Find(".bit-smr").GetAttribute("aria-label"));
    }

    [TestMethod]
    public void BitShimmerShouldRespectHtmlAttributes()
    {
        var component = RenderComponent<BitShimmerHtmlAttributesTest>();

        Assert.AreEqual("bit", component.Find(".bit-smr").GetAttribute("data-val-test"));
        Assert.AreEqual("test-shimmer", component.Find(".bit-smr").GetAttribute("id"));
    }

    [TestMethod]
    public void BitShimmerShouldRenderTheExpectedDefaultMarkup()
    {
        var component = RenderComponent<BitShimmerHtmlAttributesTest>();

        component.MarkupMatches(@"
<div data-val-test=""bit"" id=""test-shimmer"" class=""bit-smr bit-smr-lin"" aria-busy=""true"">
    <div class=""bit-smr-wrp"" aria-hidden=""true"">
        <div style="""" class=""bit-smr-anm bit-smr-wav ""></div>
    </div>
</div>");
    }

    [TestMethod]
    public void BitShimmerShouldRespectDisabled()
    {
        var component = RenderComponent<BitShimmer>(parameters => parameters.Add(p => p.Disabled, true));

        Assert.IsTrue(component.Find(".bit-smr").ClassList.Contains("bit-dis"));
    }

    [TestMethod]
    [DataRow(BitVisibility.Visible, "")]
    [DataRow(BitVisibility.Hidden, "visibility:hidden")]
    [DataRow(BitVisibility.Collapsed, "display:none")]
    public void BitShimmerShouldRespectVisibility(BitVisibility visibility, string expectedStyle)
    {
        var component = RenderComponent<BitShimmer>(parameters => parameters.Add(p => p.Visibility, visibility));

        var style = component.Find(".bit-smr").GetAttribute("style") ?? string.Empty;

        if (expectedStyle.Length > 0)
        {
            Assert.IsTrue(style.Contains(expectedStyle));
        }
        else
        {
            Assert.IsFalse(style.Contains("visibility:hidden"));
            Assert.IsFalse(style.Contains("display:none"));
        }
    }

    [TestMethod]
    public void BitShimmerShouldRespectForceAnimation()
    {
        var component = RenderComponent<BitShimmer>(parameters => parameters.Add(p => p.ForceAnimation, true));

        Assert.IsTrue(component.Find(".bit-smr").ClassList.Contains("bit-fam"));
    }



    // ----------------------------------------------------------------- shape

    [TestMethod]
    public void BitShimmerShouldRespectCircleParameter()
    {
        var compLinear = RenderComponent<BitShimmer>();
        var compCircle = RenderComponent<BitShimmer>(parameters => parameters.Add(p => p.Circle, true));

        Assert.IsTrue(compLinear.Find(".bit-smr").ClassList.Contains("bit-smr-lin"));
        Assert.IsTrue(compCircle.Find(".bit-smr").ClassList.Contains("bit-smr-crl"));
        Assert.IsFalse(compCircle.Find(".bit-smr").ClassList.Contains("bit-smr-lin"));
    }

    [TestMethod]
    [DataRow(BitShape.Rounded, "bit-smr-lin")]
    [DataRow(BitShape.Square, "bit-smr-sqr")]
    [DataRow(BitShape.Pill, "bit-smr-pil")]
    [DataRow(BitShape.Circle, "bit-smr-crl")]
    public void BitShimmerShouldRespectShape(BitShape shape, string expectedClass)
    {
        var component = RenderComponent<BitShimmer>(parameters => parameters.Add(p => p.Shape, shape));

        Assert.IsTrue(component.Find(".bit-smr").ClassList.Contains(expectedClass));
    }

    [TestMethod]
    [DataRow(BitShape.Square)]
    [DataRow(BitShape.Pill)]
    public void BitShimmerShouldKeepTheLinearBaseClassForRectangularShapes(BitShape shape)
    {
        var component = RenderComponent<BitShimmer>(parameters => parameters.Add(p => p.Shape, shape));

        Assert.IsTrue(component.Find(".bit-smr").ClassList.Contains("bit-smr-lin"));
    }

    [TestMethod]
    public void BitShimmerShapeShouldWinOverCircle()
    {
        var component = RenderComponent<BitShimmer>(parameters =>
        {
            parameters.Add(p => p.Circle, true);
            parameters.Add(p => p.Shape, BitShape.Pill);
        });

        var root = component.Find(".bit-smr");

        Assert.IsTrue(root.ClassList.Contains("bit-smr-pil"));
        Assert.IsFalse(root.ClassList.Contains("bit-smr-crl"));
    }

    [TestMethod]
    public void BitShimmerShouldChangeTheShapeClassAfterARerender()
    {
        var component = RenderComponent<BitShimmer>();

        Assert.IsTrue(component.Find(".bit-smr").ClassList.Contains("bit-smr-lin"));

        component.Render(parameters => parameters.Add(p => p.Shape, BitShape.Circle));

        Assert.IsTrue(component.Find(".bit-smr").ClassList.Contains("bit-smr-crl"));
        Assert.IsFalse(component.Find(".bit-smr").ClassList.Contains("bit-smr-lin"));
    }


    // ----------------------------------------------------------------- radius

    [TestMethod]
    public void BitShimmerShouldRespectRadius()
    {
        var component = RenderComponent<BitShimmer>(parameters => parameters.Add(p => p.Radius, "0.75rem"));

        Assert.IsTrue(component.Find(".bit-smr").GetAttribute("style").Contains("--bit-smr-rad:0.75rem"));
    }

    [TestMethod]
    public void BitShimmerRadiusShouldBePublishedOverTheShapeThatCarriesOneOfItsOwn()
    {
        var component = RenderComponent<BitShimmer>(parameters =>
        {
            parameters.Add(p => p.Shape, BitShape.Pill);
            parameters.Add(p => p.Radius, "0");
        });

        var root = component.Find(".bit-smr");

        // The shape still names the corner it would draw; the radius lands on the style attribute, which is
        // where it wins over the class that names it.
        Assert.IsTrue(root.ClassList.Contains("bit-smr-pil"));
        Assert.IsTrue(root.GetAttribute("style").Contains("--bit-smr-rad:0"));
    }

    [TestMethod]
    public void BitShimmerShouldChangeTheRadiusAfterARerender()
    {
        var component = RenderComponent<BitShimmer>(parameters => parameters.Add(p => p.Radius, "0.25rem"));

        Assert.IsTrue(component.Find(".bit-smr").GetAttribute("style").Contains("--bit-smr-rad:0.25rem"));

        component.Render(parameters => parameters.Add(p => p.Radius, "1rem"));

        var style = component.Find(".bit-smr").GetAttribute("style");

        Assert.IsTrue(style.Contains("--bit-smr-rad:1rem"));
        Assert.IsFalse(style.Contains("--bit-smr-rad:0.25rem"));
    }



    // ----------------------------------------------------------------- size

    [TestMethod]
    [DataRow(BitSize.Small, "bit-smr-sm")]
    [DataRow(BitSize.Medium, "bit-smr-md")]
    [DataRow(BitSize.Large, "bit-smr-lg")]
    public void BitShimmerShouldRespectSize(BitSize size, string expectedClass)
    {
        var component = RenderComponent<BitShimmer>(parameters => parameters.Add(p => p.Size, size));

        Assert.IsTrue(component.Find(".bit-smr").ClassList.Contains(expectedClass));
    }

    [TestMethod]
    public void BitShimmerShouldPublishNoSizeOrColorClassWhileTheyAreUnset()
    {
        var component = RenderComponent<BitShimmer>();

        // An unset Size, Color or Background is the default the public --bit-Shimmer-* variables restyle; a class
        // carrying it would read to the stylesheet as a choice, and win over a variable set on :root.
        CollectionAssert.AreEquivalent(new[] { "bit-smr", "bit-smr-lin" }, component.Find(".bit-smr").ClassList.ToArray());
        CollectionAssert.AreEquivalent(new[] { "bit-smr-wrp" }, component.Find(".bit-smr-wrp").ClassList.ToArray());
    }

    [TestMethod]
    public void BitShimmerShouldChangeTheSizeAndLayoutClassesAfterARerender()
    {
        var component = RenderComponent<BitShimmer>();

        Assert.IsFalse(component.Find(".bit-smr").ClassList.Contains("bit-smr-lg"));
        Assert.IsFalse(component.Find(".bit-smr").ClassList.Contains("bit-smr-inl"));

        component.Render(parameters =>
        {
            parameters.Add(p => p.Size, BitSize.Large);
            parameters.Add(p => p.Inline, true);
        });

        Assert.IsTrue(component.Find(".bit-smr").ClassList.Contains("bit-smr-lg"));
        Assert.IsTrue(component.Find(".bit-smr").ClassList.Contains("bit-smr-inl"));
        Assert.IsFalse(component.Find(".bit-smr").ClassList.Contains("bit-smr-md"));
    }

    [TestMethod]
    public void BitShimmerShouldChangeTheSizingCustomPropertiesAfterARerender()
    {
        var component = RenderComponent<BitShimmer>(parameters => parameters.Add(p => p.Height, "1rem"));

        Assert.IsTrue(component.Find(".bit-smr").GetAttribute("style").Contains("--bit-smr-hgt:1rem"));

        component.Render(parameters => parameters.Add(p => p.Height, "3rem"));

        Assert.IsTrue(component.Find(".bit-smr").GetAttribute("style").Contains("--bit-smr-hgt:3rem"));
        Assert.IsFalse(component.Find(".bit-smr").GetAttribute("style").Contains("--bit-smr-hgt:1rem"));
    }

    [TestMethod]
    [DataRow("5rem", null)]
    [DataRow(null, "10rem")]
    [DataRow("3rem", "8rem")]
    public void BitShimmerShouldRespectWidthAndHeight(string height, string width)
    {
        var component = RenderComponent<BitShimmer>(parameters =>
        {
            if (height is not null) parameters.Add(p => p.Height, height);
            if (width is not null) parameters.Add(p => p.Width, width);
        });

        var style = component.Find(".bit-smr").GetAttribute("style");

        if (height is not null)
        {
            // The height sizes the placeholder rather than the root, so it is published as a custom property
            // that the line (or each of the lines) reads.
            Assert.IsTrue(style.Contains($"--bit-smr-hgt:{height}"));
        }

        if (width is not null)
        {
            Assert.IsTrue(style.Contains($"width:{width}"));
        }
    }

    [TestMethod]
    public void BitShimmerShouldNotRenderSizingCustomPropertiesWhenTheyAreNotSet()
    {
        var component = RenderComponent<BitShimmer>();

        var style = component.Find(".bit-smr").GetAttribute("style") ?? string.Empty;

        Assert.IsFalse(style.Contains("--bit-smr-hgt"));
        Assert.IsFalse(style.Contains("--bit-smr-gap"));
        Assert.IsFalse(style.Contains("--bit-smr-llw"));
        Assert.IsFalse(style.Contains("--bit-smr-dly"));
    }



    // ----------------------------------------------------------------- lines

    [TestMethod]
    [DataRow(1, 1)]
    [DataRow(3, 3)]
    [DataRow(7, 7)]
    [DataRow(0, 1)]
    [DataRow(-5, 1)]
    public void BitShimmerShouldRenderOneWrapperPerLine(int lines, int expectedCount)
    {
        var component = RenderComponent<BitShimmer>(parameters => parameters.Add(p => p.Lines, lines));

        Assert.AreEqual(expectedCount, component.FindAll(".bit-smr-wrp").Count);
        Assert.AreEqual(expectedCount, component.FindAll(".bit-smr-anm").Count);
    }

    [TestMethod]
    [DataRow(1, false)]
    [DataRow(2, true)]
    public void BitShimmerShouldRespectTheMultiLineClass(int lines, bool expected)
    {
        var component = RenderComponent<BitShimmer>(parameters => parameters.Add(p => p.Lines, lines));

        Assert.AreEqual(expected, component.Find(".bit-smr").ClassList.Contains("bit-smr-mln"));
    }

    [TestMethod]
    public void BitShimmerCircleShouldIgnoreLines()
    {
        var component = RenderComponent<BitShimmer>(parameters =>
        {
            parameters.Add(p => p.Circle, true);
            parameters.Add(p => p.Lines, 4);
        });

        Assert.AreEqual(1, component.FindAll(".bit-smr-wrp").Count);
        Assert.IsFalse(component.Find(".bit-smr").ClassList.Contains("bit-smr-mln"));
    }

    [TestMethod]
    public void BitShimmerShouldRespectGapAndLastLineWidth()
    {
        var component = RenderComponent<BitShimmer>(parameters =>
        {
            parameters.Add(p => p.Lines, 3);
            parameters.Add(p => p.Gap, "1rem");
            parameters.Add(p => p.LastLineWidth, "35%");
        });

        var style = component.Find(".bit-smr").GetAttribute("style");

        Assert.IsTrue(style.Contains("--bit-smr-gap:1rem"));
        Assert.IsTrue(style.Contains("--bit-smr-llw:35%"));
    }

    [TestMethod]
    public void BitShimmerShouldChangeTheLineCountAfterARerender()
    {
        var component = RenderComponent<BitShimmer>();

        Assert.AreEqual(1, component.FindAll(".bit-smr-wrp").Count);

        component.Render(parameters => parameters.Add(p => p.Lines, 4));

        Assert.AreEqual(4, component.FindAll(".bit-smr-wrp").Count);
        Assert.IsTrue(component.Find(".bit-smr").ClassList.Contains("bit-smr-mln"));
    }



    // ----------------------------------------------------------------- line widths

    [TestMethod]
    public void BitShimmerShouldGiveEveryLineAMeasureOfItsOwn()
    {
        var component = RenderComponent<BitShimmer>(parameters =>
        {
            parameters.Add(p => p.Lines, 4);
            parameters.Add(p => p.LineWidths, ["100%", "88%", "94%", "52%"]);
        });

        var wrappers = component.FindAll(".bit-smr-wrp");

        Assert.AreEqual(4, wrappers.Count);
        Assert.AreEqual("width:100%", wrappers[0].GetAttribute("style"));
        Assert.AreEqual("width:88%", wrappers[1].GetAttribute("style"));
        Assert.AreEqual("width:94%", wrappers[2].GetAttribute("style"));
        Assert.AreEqual("width:52%", wrappers[3].GetAttribute("style"));
    }

    [TestMethod]
    public void BitShimmerShouldTreatAShortLineWidthListAsAPrefix()
    {
        var component = RenderComponent<BitShimmer>(parameters =>
        {
            parameters.Add(p => p.Lines, 4);
            parameters.Add(p => p.LineWidths, ["70%", "40%"]);
        });

        var wrappers = component.FindAll(".bit-smr-wrp");

        // A line the list does not reach keeps the width it would have had anyway - the full measure, or the
        // shortened last one the stylesheet draws - so a short list varies the lines it names and no others.
        Assert.AreEqual("width:70%", wrappers[0].GetAttribute("style"));
        Assert.AreEqual("width:40%", wrappers[1].GetAttribute("style"));
        Assert.IsNull(wrappers[2].GetAttribute("style"));
        Assert.IsNull(wrappers[3].GetAttribute("style"));
    }

    [TestMethod]
    public void BitShimmerShouldSkipTheEmptyEntriesOfALineWidthList()
    {
        var component = RenderComponent<BitShimmer>(parameters =>
        {
            parameters.Add(p => p.Lines, 3);
            parameters.Add(p => p.LineWidths, ["70%", "", "45%"]);
        });

        var wrappers = component.FindAll(".bit-smr-wrp");

        // An entry with nothing in it names no measure, so the line it stands for is left as it was rather
        // than being given a `width:` with no length after it.
        Assert.AreEqual("width:70%", wrappers[0].GetAttribute("style"));
        Assert.IsNull(wrappers[1].GetAttribute("style"));
        Assert.AreEqual("width:45%", wrappers[2].GetAttribute("style"));
    }

    [TestMethod]
    public void BitShimmerShouldNotGiveASingleLineAMeasureFromTheLineWidthList()
    {
        var component = RenderComponent<BitShimmer>(parameters => parameters.Add(p => p.LineWidths, ["70%"]));

        // A single bar is sized by Width; only a stack has lines to give a width of their own.
        Assert.IsNull(component.Find(".bit-smr-wrp").GetAttribute("style"));
    }

    [TestMethod]
    public void BitShimmerCircleShouldIgnoreTheLineWidthList()
    {
        var component = RenderComponent<BitShimmer>(parameters =>
        {
            parameters.Add(p => p.Circle, true);
            parameters.Add(p => p.Lines, 3);
            parameters.Add(p => p.LineWidths, ["70%", "40%", "20%"]);
        });

        Assert.AreEqual(1, component.FindAll(".bit-smr-wrp").Count);
        Assert.IsNull(component.Find(".bit-smr-wrp").GetAttribute("style"));
    }

    [TestMethod]
    public void BitShimmerOverlayShouldIgnoreTheLineWidthList()
    {
        var component = RenderComponent<BitShimmer>(parameters =>
        {
            parameters.Add(p => p.Overlay, true);
            parameters.Add(p => p.Lines, 3);
            parameters.Add(p => p.LineWidths, ["70%", "40%", "20%"]);
            parameters.AddChildContent("Covered content");
        });

        // A cover is one box over the whole of the content, so there are no lines for the list to measure.
        Assert.AreEqual(1, component.FindAll(".bit-smr-wrp").Count);
        Assert.IsNull(component.Find(".bit-smr-wrp").GetAttribute("style"));
    }

    [TestMethod]
    public void BitShimmerShouldSpliceTheLineWidthAfterACustomWrapperStyle()
    {
        var component = RenderComponent<BitShimmer>(parameters =>
        {
            parameters.Add(p => p.Lines, 2);
            parameters.Add(p => p.LineWidths, ["70%"]);
            parameters.Add(p => p.Styles, new BitShimmerClassStyles { ShimmerWrapper = "background:tomato" });
        });

        var wrappers = component.FindAll(".bit-smr-wrp");

        // Without the semicolon between them the custom declaration would swallow the width.
        Assert.AreEqual("background:tomato;width:70%", wrappers[0].GetAttribute("style"));
        Assert.AreEqual("background:tomato", wrappers[1].GetAttribute("style"));
    }

    [TestMethod]
    public void BitShimmerShouldChangeTheLineWidthsAfterARerender()
    {
        var component = RenderComponent<BitShimmer>(parameters =>
        {
            parameters.Add(p => p.Lines, 2);
            parameters.Add(p => p.LineWidths, ["70%", "40%"]);
        });

        Assert.AreEqual("width:70%", component.FindAll(".bit-smr-wrp")[0].GetAttribute("style"));

        component.Render(parameters => parameters.Add(p => p.LineWidths, ["30%", "20%"]));

        Assert.AreEqual("width:30%", component.FindAll(".bit-smr-wrp")[0].GetAttribute("style"));
        Assert.AreEqual("width:20%", component.FindAll(".bit-smr-wrp")[1].GetAttribute("style"));
    }

    [TestMethod]
    public void BitShimmerShouldNotRenderALineWidthOnALoadedShimmer()
    {
        var component = RenderComponent<BitShimmer>(parameters =>
        {
            parameters.Add(p => p.Lines, 3);
            parameters.Add(p => p.LineWidths, ["70%", "40%", "20%"]);
            parameters.Add(p => p.Loaded, true);
            parameters.AddChildContent("Loaded content");
        });

        Assert.AreEqual(0, component.FindAll(".bit-smr-wrp").Count);
    }



    // ----------------------------------------------------------------- animation

    [TestMethod]
    [DataRow(BitShimmerAnimation.Wave, "bit-smr-wav")]
    [DataRow(BitShimmerAnimation.Pulse, "bit-smr-pul")]
    [DataRow(BitShimmerAnimation.Fade, "bit-smr-fad")]
    [DataRow(BitShimmerAnimation.None, "bit-smr-non")]
    [DataRow(null, "bit-smr-wav")]
    public void BitShimmerShouldRespectAnimation(BitShimmerAnimation? animation, string expectedClass)
    {
        var component = RenderComponent<BitShimmer>(parameters =>
        {
            if (animation.HasValue) parameters.Add(p => p.Animation, animation.Value);
        });

        Assert.IsTrue(component.Find(".bit-smr-anm").ClassList.Contains(expectedClass));
    }

    [TestMethod]
    public void BitShimmerShouldRespectPulseParameter()
    {
        var component = RenderComponent<BitShimmer>(parameters => parameters.Add(p => p.Pulse, true));

        Assert.IsTrue(component.Find(".bit-smr-anm").ClassList.Contains("bit-smr-pul"));
    }

    [TestMethod]
    public void BitShimmerAnimationShouldWinOverPulse()
    {
        var component = RenderComponent<BitShimmer>(parameters =>
        {
            parameters.Add(p => p.Pulse, true);
            parameters.Add(p => p.Animation, BitShimmerAnimation.Fade);
        });

        var shimmer = component.Find(".bit-smr-anm");

        Assert.IsTrue(shimmer.ClassList.Contains("bit-smr-fad"));
        Assert.IsFalse(shimmer.ClassList.Contains("bit-smr-pul"));
    }

    [TestMethod]
    public void BitShimmerShouldRespectDurationAndDelay()
    {
        var component = RenderComponent<BitShimmer>(parameters =>
        {
            parameters.Add(p => p.Duration, 3000);
            parameters.Add(p => p.Delay, 500);
        });

        var style = component.Find(".bit-smr-anm").GetAttribute("style");

        Assert.IsTrue(style.Contains("animation-duration:3000ms"));
        Assert.IsTrue(style.Contains("animation-delay:500ms"));
    }

    [TestMethod]
    public void BitShimmerShouldNotTimeAnAnimationItDoesNotPlay()
    {
        var component = RenderComponent<BitShimmer>(parameters =>
        {
            parameters.Add(p => p.Animation, BitShimmerAnimation.None);
            parameters.Add(p => p.Duration, 3000);
            parameters.Add(p => p.Delay, 500);
        });

        var style = component.Find(".bit-smr-anm").GetAttribute("style") ?? string.Empty;

        Assert.IsFalse(style.Contains("animation-duration"));
        Assert.IsFalse(style.Contains("animation-delay"));
    }

    [TestMethod]
    public void BitShimmerShouldSpliceTheAnimationStyleAfterACustomShimmerStyle()
    {
        var component = RenderComponent<BitShimmer>(parameters =>
        {
            parameters.Add(p => p.Styles, new BitShimmerClassStyles { Shimmer = "background:tomato" });
            parameters.Add(p => p.Duration, 1200);
        });

        // Without the semicolon between them the custom declaration would swallow the animation one.
        Assert.AreEqual("background:tomato;animation-duration:1200ms", component.Find(".bit-smr-anm").GetAttribute("style"));
    }

    [TestMethod]
    public void BitShimmerShouldRespectDelayOnItsOwn()
    {
        var component = RenderComponent<BitShimmer>(parameters => parameters.Add(p => p.Delay, 250));

        Assert.AreEqual("animation-delay:250ms", component.Find(".bit-smr-anm").GetAttribute("style"));
    }

    [TestMethod]
    public void BitShimmerShouldRespectShowDelay()
    {
        var component = RenderComponent<BitShimmer>(parameters => parameters.Add(p => p.ShowDelay, 750));

        Assert.IsTrue(component.Find(".bit-smr").GetAttribute("style").Contains("--bit-smr-dly:750ms"));
    }


    [TestMethod]
    public void BitShimmerShouldNotTimeAnAnimationWithANegativeNumberOfMilliseconds()
    {
        var component = RenderComponent<BitShimmer>(parameters =>
        {
            parameters.Add(p => p.Duration, -3000);
            parameters.Add(p => p.Delay, -500);
        });

        var style = component.Find(".bit-smr-anm").GetAttribute("style");

        // A negative duration is not a duration a browser accepts, and a negative delay would start the loop
        // part-way through a sweep nobody asked to skip; both are clamped rather than published as they are.
        Assert.AreEqual("animation-delay:0ms;animation-duration:0ms", style);
    }

    [TestMethod]
    public void BitShimmerShouldNotWaitForANegativeShowDelay()
    {
        var component = RenderComponent<BitShimmer>(parameters => parameters.Add(p => p.ShowDelay, -750));

        Assert.IsTrue(component.Find(".bit-smr").GetAttribute("style").Contains("--bit-smr-dly:0ms"));
    }


    // ----------------------------------------------------------------- stagger

    [TestMethod]
    public void BitShimmerShouldStaggerTheLinesOfAStack()
    {
        var component = RenderComponent<BitShimmer>(parameters =>
        {
            parameters.Add(p => p.Lines, 4);
            parameters.Add(p => p.Stagger, 200);
        });

        var shimmers = component.FindAll(".bit-smr-anm");

        // Line n starts at n * Stagger, so the stack reads as a paragraph arriving line by line rather than
        // as one block breathing.
        Assert.AreEqual("animation-delay:0ms", shimmers[0].GetAttribute("style"));
        Assert.AreEqual("animation-delay:200ms", shimmers[1].GetAttribute("style"));
        Assert.AreEqual("animation-delay:400ms", shimmers[2].GetAttribute("style"));
        Assert.AreEqual("animation-delay:600ms", shimmers[3].GetAttribute("style"));
    }

    [TestMethod]
    public void BitShimmerShouldAddTheStaggerToTheDelayRatherThanReplacingIt()
    {
        var component = RenderComponent<BitShimmer>(parameters =>
        {
            parameters.Add(p => p.Lines, 3);
            parameters.Add(p => p.Delay, 500);
            parameters.Add(p => p.Stagger, 100);
        });

        var shimmers = component.FindAll(".bit-smr-anm");

        Assert.AreEqual("animation-delay:500ms", shimmers[0].GetAttribute("style"));
        Assert.AreEqual("animation-delay:600ms", shimmers[1].GetAttribute("style"));
        Assert.AreEqual("animation-delay:700ms", shimmers[2].GetAttribute("style"));
    }

    [TestMethod]
    public void BitShimmerShouldKeepTheDurationOnEveryStaggeredLine()
    {
        var component = RenderComponent<BitShimmer>(parameters =>
        {
            parameters.Add(p => p.Lines, 2);
            parameters.Add(p => p.Duration, 2000);
            parameters.Add(p => p.Stagger, 250);
        });

        var shimmers = component.FindAll(".bit-smr-anm");

        Assert.AreEqual("animation-delay:0ms;animation-duration:2000ms", shimmers[0].GetAttribute("style"));
        Assert.AreEqual("animation-delay:250ms;animation-duration:2000ms", shimmers[1].GetAttribute("style"));
    }

    [TestMethod]
    public void BitShimmerShouldNotStaggerASinglePlaceholderAgainstItself()
    {
        var component = RenderComponent<BitShimmer>(parameters => parameters.Add(p => p.Stagger, 200));

        // There is nothing to offset one line against, which is what keeps a lone placeholder on the pace the
        // stylesheet gives it rather than on an explicit start of its own.
        Assert.AreEqual(string.Empty, component.Find(".bit-smr-anm").GetAttribute("style"));
    }

    [TestMethod]
    public void BitShimmerShouldNotStaggerAnAnimationItDoesNotPlay()
    {
        var component = RenderComponent<BitShimmer>(parameters =>
        {
            parameters.Add(p => p.Lines, 3);
            parameters.Add(p => p.Animation, BitShimmerAnimation.None);
            parameters.Add(p => p.Stagger, 200);
        });

        foreach (var shimmer in component.FindAll(".bit-smr-anm"))
        {
            Assert.AreEqual(string.Empty, shimmer.GetAttribute("style"));
        }
    }

    [TestMethod]
    public void BitShimmerShouldNotStaggerLinesByANegativeNumberOfMilliseconds()
    {
        var component = RenderComponent<BitShimmer>(parameters =>
        {
            parameters.Add(p => p.Lines, 3);
            parameters.Add(p => p.Stagger, -200);
        });

        foreach (var shimmer in component.FindAll(".bit-smr-anm"))
        {
            Assert.AreEqual("animation-delay:0ms", shimmer.GetAttribute("style"));
        }
    }

    [TestMethod]
    public void BitShimmerShouldChangeTheStaggerAfterARerender()
    {
        var component = RenderComponent<BitShimmer>(parameters =>
        {
            parameters.Add(p => p.Lines, 2);
            parameters.Add(p => p.Stagger, 100);
        });

        Assert.AreEqual("animation-delay:100ms", component.FindAll(".bit-smr-anm")[1].GetAttribute("style"));

        component.Render(parameters => parameters.Add(p => p.Stagger, 400));

        Assert.AreEqual("animation-delay:400ms", component.FindAll(".bit-smr-anm")[1].GetAttribute("style"));
    }


    // ----------------------------------------------------------------- min show time

    [TestMethod]
    public void BitShimmerShouldNotHoldBackAPlaceholderThatWasNeverShown()
    {
        var component = RenderComponent<BitShimmer>(parameters =>
        {
            parameters.Add(p => p.ShowDelay, 10_000);
            parameters.Add(p => p.MinShowTime, 10_000);
            parameters.AddChildContent("Loaded content");
        });

        component.Render(parameters => parameters.Add(p => p.Loaded, true));

        // The response beat the delay that was holding the placeholder back, so there was never a placeholder
        // for a shortest life to apply to.
        Assert.IsTrue(component.Find(".bit-smr").ClassList.Contains("bit-smr-ldd"));
        Assert.AreEqual(0, component.FindAll(".bit-smr-wrp").Count);
    }

    [TestMethod]
    public void BitShimmerShouldNotHoldBackAnythingWithoutAMinShowTime()
    {
        var component = RenderComponent<BitShimmer>(parameters => parameters.AddChildContent("Loaded content"));

        component.Render(parameters => parameters.Add(p => p.Loaded, true));

        Assert.IsTrue(component.Find(".bit-smr").ClassList.Contains("bit-smr-ldd"));
    }

    [TestMethod]
    public void BitShimmerShouldNotHoldBackAShimmerThatStartsOutLoaded()
    {
        var component = RenderComponent<BitShimmer>(parameters =>
        {
            parameters.Add(p => p.MinShowTime, 10_000);
            parameters.Add(p => p.Loaded, true);
            parameters.AddChildContent("Loaded content");
        });

        Assert.IsTrue(component.Find(".bit-smr").ClassList.Contains("bit-smr-ldd"));
    }

    [TestMethod]
    public void BitShimmerShouldKeepThePlaceholderForItsMinShowTime()
    {
        var component = RenderComponent<BitShimmer>(parameters =>
        {
            parameters.Add(p => p.MinShowTime, 1000);
            parameters.AddChildContent("Loaded content");
        });

        component.Render(parameters => parameters.Add(p => p.Loaded, true));

        // The response landed while the placeholder was still living out its shortest life, so the swap waits.
        Assert.IsFalse(component.Find(".bit-smr").ClassList.Contains("bit-smr-ldd"));
        Assert.AreEqual(1, component.FindAll(".bit-smr-wrp").Count);

        component.WaitForAssertion(() => Assert.IsTrue(component.Find(".bit-smr").ClassList.Contains("bit-smr-ldd")),
                                   TimeSpan.FromSeconds(5));

        Assert.AreEqual(0, component.FindAll(".bit-smr-wrp").Count);
        Assert.IsTrue(component.Find(".bit-smr-cnt").TextContent.Contains("Loaded content"));
    }

    [TestMethod]
    public void BitShimmerShouldSayThatItIsStillBusyWhileTheSwapIsHeldBack()
    {
        var component = RenderComponent<BitShimmer>(parameters =>
        {
            parameters.Add(p => p.MinShowTime, 1000);
            parameters.Add(p => p.Label, "Loading");
            parameters.Add(p => p.LoadedLabel, "Loaded");
            parameters.AddChildContent("Loaded content");
        });

        component.Render(parameters => parameters.Add(p => p.Loaded, true));

        // What the shimmer reports is what it is showing, so the live region and aria-busy are held back with
        // the swap rather than announcing a wait that is still on the page as over.
        Assert.AreEqual("true", component.Find(".bit-smr").GetAttribute("aria-busy"));
        Assert.AreEqual("Loading", component.Find(".bit-smr-vhd").TextContent);

        component.WaitForAssertion(() => Assert.AreEqual("Loaded", component.Find(".bit-smr-vhd").TextContent),
                                   TimeSpan.FromSeconds(5));

        Assert.IsNull(component.Find(".bit-smr").GetAttribute("aria-busy"));
    }

    [TestMethod]
    public void BitShimmerShouldDropAHeldBackSwapThatIsTakenBackBeforeItLands()
    {
        var component = RenderComponent<BitShimmer>(parameters =>
        {
            parameters.Add(p => p.MinShowTime, 20);
            parameters.AddChildContent("Loaded content");
        });

        component.Render(parameters => parameters.Add(p => p.Loaded, true));
        component.Render(parameters => parameters.Add(p => p.Loaded, false));

        var renders = component.RenderCount;

        // The response was taken back while the shortest life was still running, so the placeholder is what the
        // shimmer should still be showing when the hold would have expired: a hold that still lands would render
        // the swap of its own accord, well inside this wait.
        Assert.IsFalse(SpinWait.SpinUntil(() => component.RenderCount > renders, 80));

        Assert.IsFalse(component.Find(".bit-smr").ClassList.Contains("bit-smr-ldd"));
        Assert.AreEqual(1, component.FindAll(".bit-smr-wrp").Count);
    }

    [TestMethod]
    public void BitShimmerShouldStopHoldingThePlaceholderOnceItHasLivedItsMinShowTimeOut()
    {
        var component = RenderComponent<BitShimmer>(parameters =>
        {
            parameters.Add(p => p.MinShowTime, 1);
            parameters.AddChildContent("Loaded content");
        });

        // The wait is measured on the tick count, so the shortest life is over once that clock has moved on by at
        // least as much - one tick at most, since the wait began no later than this reading.
        var rendered = Environment.TickCount64;
        SpinWait.SpinUntil(() => Environment.TickCount64 - rendered >= 1);

        component.Render(parameters => parameters.Add(p => p.Loaded, true));

        // The placeholder outlived its shortest life before the response even landed, so nothing is held back.
        Assert.IsTrue(component.Find(".bit-smr").ClassList.Contains("bit-smr-ldd"));
    }


    // ----------------------------------------------------------------- reveal

    [TestMethod]
    public void BitShimmerShouldNotFadeInContentThatWasLoadedFromTheStart()
    {
        var component = RenderComponent<BitShimmer>(parameters =>
        {
            parameters.Add(p => p.Loaded, true);
            parameters.AddChildContent("Loaded content");
        });

        // Nothing was waited on, so there is no placeholder for the content to fade in from.
        Assert.IsFalse(component.Find(".bit-smr-cnt").ClassList.Contains("bit-smr-rvl"));
    }

    [TestMethod]
    public void BitShimmerShouldFadeInContentThatReplacesAPlaceholder()
    {
        var component = RenderComponent<BitShimmer>(parameters => parameters.AddChildContent("Loaded content"));

        component.Render(parameters => parameters.Add(p => p.Loaded, true));

        Assert.IsTrue(component.Find(".bit-smr-cnt").ClassList.Contains("bit-smr-rvl"));
    }

    [TestMethod]
    public void BitShimmerShouldNotFadeInContentThatBeatTheShowDelay()
    {
        var component = RenderComponent<BitShimmer>(parameters =>
        {
            parameters.Add(p => p.ShowDelay, 10_000);
            parameters.Add(p => p.Overlay, true);
            parameters.AddChildContent("Loaded content");
        });

        component.Render(parameters => parameters.Add(p => p.Loaded, true));

        // The placeholder was never seen, and the content an overlay covers was still showing all along, so a
        // fade would blink it out and back in.
        Assert.IsFalse(component.Find(".bit-smr-cnt").ClassList.Contains("bit-smr-rvl"));
    }

    [TestMethod]
    public void BitShimmerShouldFadeInContentOnceAHeldBackSwapLands()
    {
        var component = RenderComponent<BitShimmer>(parameters =>
        {
            parameters.Add(p => p.MinShowTime, 300);
            parameters.AddChildContent("Loaded content");
        });

        component.Render(parameters => parameters.Add(p => p.Loaded, true));

        component.WaitForAssertion(() => Assert.IsTrue(component.Find(".bit-smr-cnt").ClassList.Contains("bit-smr-rvl")),
                                   TimeSpan.FromSeconds(5));
    }

    [TestMethod]
    public void BitShimmerShouldNotFadeInOverlayContentBeforeItsCoverHasArrived()
    {
        var component = RenderComponent<BitShimmer>(parameters =>
        {
            parameters.Add(p => p.Overlay, true);
            parameters.AddChildContent("Loaded content");
        });

        component.Render(parameters => parameters.Add(p => p.Loaded, true));

        // With no ShowDelay the cover starts at once, but it fades in, and the covered content is held on the page
        // until it has: a refresh that ends inside that window uncovers content that never went away.
        Assert.IsFalse(component.Find(".bit-smr-cnt").ClassList.Contains("bit-smr-rvl"));
    }

    [TestMethod]
    public void BitShimmerShouldFadeInOverlayContentOnceItsCoverHasArrived()
    {
        var component = RenderComponent<BitShimmer>(parameters =>
        {
            parameters.Add(p => p.Overlay, true);
            parameters.AddChildContent("Loaded content");
        });

        // The cover has arrived once its fade - 400ms, the longest of the packaged presets - is over, measured on the
        // same tick count the component reads; there is no telling the component the cover is in any other way.
        var rendered = Environment.TickCount64;
        SpinWait.SpinUntil(() => Environment.TickCount64 - rendered >= 400);

        component.Render(parameters => parameters.Add(p => p.Loaded, true));

        Assert.IsTrue(component.Find(".bit-smr-cnt").ClassList.Contains("bit-smr-rvl"));
    }

    [TestMethod]
    public void BitShimmerShouldNotFadeInOverlayContentWhoseHoldEndedBeforeItsCoverArrived()
    {
        var component = RenderComponent<BitShimmer>(parameters =>
        {
            parameters.Add(p => p.Overlay, true);
            parameters.Add(p => p.MinShowTime, 50);
            parameters.AddChildContent("Loaded content");
        });

        component.Render(parameters => parameters.Add(p => p.Loaded, true));

        component.WaitForAssertion(() => Assert.IsTrue(component.Find(".bit-smr").ClassList.Contains("bit-smr-ldd")),
                                   TimeSpan.FromSeconds(5));

        Assert.IsFalse(component.Find(".bit-smr-cnt").ClassList.Contains("bit-smr-rvl"));
    }


    // ----------------------------------------------------------------- inline

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void BitShimmerShouldRespectInline(bool inline)
    {
        var component = RenderComponent<BitShimmer>(parameters => parameters.Add(p => p.Inline, inline));

        Assert.AreEqual(inline, component.Find(".bit-smr").ClassList.Contains("bit-smr-inl"));
    }

    [TestMethod]
    [DataRow(true, "span")]
    [DataRow(false, "div")]
    public void BitShimmerShouldRenderARootThatBelongsWhereItIsPut(bool inline, string expectedTag)
    {
        var component = RenderComponent<BitShimmer>(parameters => parameters.Add(p => p.Inline, inline));

        // A placeholder standing in a line of text is phrasing content: a div there would be closed out of the
        // paragraph around it by the HTML parser, taking the sentence apart.
        Assert.AreEqual(expectedTag, component.Find(".bit-smr").TagName.ToLowerInvariant());
    }

    [TestMethod]
    public void BitShimmerShouldKeepEverythingButTheTagAcrossTheTwoRoots()
    {
        var component = RenderComponent<BitShimmer>(parameters =>
        {
            parameters.Add(p => p.Inline, true);
            parameters.Add(p => p.Id, "inline-shimmer");
            parameters.Add(p => p.AriaLabel, "Loading the price");
            parameters.Add(p => p.Width, "4rem");
            parameters.Add(p => p.Dir, BitDir.Rtl);
        });

        var root = component.Find(".bit-smr");

        Assert.AreEqual("inline-shimmer", root.GetAttribute("id"));
        Assert.AreEqual("Loading the price", root.GetAttribute("aria-label"));
        Assert.AreEqual("true", root.GetAttribute("aria-busy"));
        Assert.AreEqual("rtl", root.GetAttribute("dir"));
        Assert.IsTrue(root.GetAttribute("style").Contains("width:4rem"));
        Assert.IsNotNull(component.Find(".bit-smr-wrp"));
        Assert.IsNotNull(component.Find(".bit-smr-anm"));
    }

    [TestMethod]
    public void BitShimmerShouldChangeTheRootTagAfterARerender()
    {
        var component = RenderComponent<BitShimmer>();

        Assert.AreEqual("div", component.Find(".bit-smr").TagName.ToLowerInvariant());

        component.Render(parameters => parameters.Add(p => p.Inline, true));

        Assert.AreEqual("span", component.Find(".bit-smr").TagName.ToLowerInvariant());
    }

    [TestMethod]
    [DataRow(false, "div")]
    [DataRow(true, "span")]
    public void BitShimmerShouldRenderTheWholePlaceholderAsPhrasingContentWhileItIsInline(bool inline, string expectedTag)
    {
        var component = RenderComponent<BitShimmer>(parameters =>
        {
            parameters.Add(p => p.Inline, inline);
            parameters.Add(p => p.Lines, 2);
        });

        Assert.AreEqual(expectedTag, component.Find(".bit-smr-wrp").TagName.ToLowerInvariant());
        Assert.AreEqual(expectedTag, component.Find(".bit-smr-anm").TagName.ToLowerInvariant());
    }

    [TestMethod]
    [DataRow(false, "div")]
    [DataRow(true, "span")]
    public void BitShimmerShouldRenderTheContentBoxAsPhrasingContentWhileItIsInline(bool inline, string expectedTag)
    {
        var component = RenderComponent<BitShimmer>(parameters =>
        {
            parameters.Add(p => p.Inline, inline);
            parameters.Add(p => p.Loaded, true);
            parameters.AddChildContent("Loaded content");
        });

        Assert.AreEqual(expectedTag, component.Find(".bit-smr-cnt").TagName.ToLowerInvariant());
    }

    [TestMethod]
    [DataRow(false, "div")]
    [DataRow(true, "span")]
    public void BitShimmerShouldRenderTheCoveredContentAsPhrasingContentWhileItIsInline(bool inline, string expectedTag)
    {
        var component = RenderComponent<BitShimmer>(parameters =>
        {
            parameters.Add(p => p.Inline, inline);
            parameters.Add(p => p.Overlay, true);
            parameters.AddChildContent("Covered content");
        });

        Assert.AreEqual(expectedTag, component.Find(".bit-smr-cvd").TagName.ToLowerInvariant());
    }



    // ----------------------------------------------------------------- loaded

    [TestMethod]
    public void BitShimmerShouldShowChildContentWhenLoaded()
    {
        var component = RenderComponent<BitShimmer>(parameters =>
        {
            parameters.Add(p => p.Loaded, true);
            parameters.AddChildContent("Loaded content");
        });

        Assert.IsTrue(component.Markup.Contains("Loaded content"));
        Assert.AreEqual(0, component.FindAll(".bit-smr-wrp").Count);
        Assert.IsNotNull(component.Find(".bit-smr-cnt"));
    }

    [TestMethod]
    public void BitShimmerShouldNotShowChildContentWhileItIsNotLoaded()
    {
        var component = RenderComponent<BitShimmer>(parameters => parameters.AddChildContent("Loaded content"));

        Assert.IsFalse(component.Markup.Contains("Loaded content"));
        Assert.AreEqual(0, component.FindAll(".bit-smr-cnt").Count);
    }

    [TestMethod]
    public void BitShimmerShouldRespectTheContentAlias()
    {
        var component = RenderComponent<BitShimmer>(parameters =>
        {
            parameters.Add(p => p.Loaded, true);
            parameters.Add(p => p.Content, (RenderFragment)(builder => builder.AddContent(0, "Aliased content")));
        });

        Assert.IsTrue(component.Markup.Contains("Aliased content"));
    }

    [TestMethod]
    public void BitShimmerChildContentShouldWinOverContent()
    {
        var component = RenderComponent<BitShimmer>(parameters =>
        {
            parameters.Add(p => p.Loaded, true);
            parameters.Add(p => p.Content, (RenderFragment)(builder => builder.AddContent(0, "Aliased content")));
            parameters.AddChildContent("Child content");
        });

        Assert.IsTrue(component.Markup.Contains("Child content"));
        Assert.IsFalse(component.Markup.Contains("Aliased content"));
    }

    [TestMethod]
    public void BitShimmerShouldDropThePlaceholderSizingOnceItIsLoaded()
    {
        var component = RenderComponent<BitShimmer>(parameters =>
        {
            parameters.Add(p => p.Height, "5rem");
            parameters.Add(p => p.Lines, 3);
            parameters.AddChildContent("Loaded content");
        });

        var root = component.Find(".bit-smr");

        Assert.IsTrue(root.ClassList.Contains("bit-smr-lin"));
        Assert.IsTrue(root.ClassList.Contains("bit-smr-mln"));

        component.Render(parameters => parameters.Add(p => p.Loaded, true));

        root = component.Find(".bit-smr");

        // The classes that read the height are gone, so the content is laid out by the page rather than by
        // the box that was standing in for it.
        Assert.IsTrue(root.ClassList.Contains("bit-smr-ldd"));
        Assert.IsFalse(root.ClassList.Contains("bit-smr-lin"));
        Assert.IsFalse(root.ClassList.Contains("bit-smr-mln"));
    }

    [TestMethod]
    public void BitShimmerShouldStopPublishingThePlaceholderSizingOnceItIsLoaded()
    {
        var component = RenderComponent<BitShimmer>(parameters =>
        {
            parameters.Add(p => p.Height, "5rem");
            parameters.Add(p => p.Gap, "1rem");
            parameters.Add(p => p.LastLineWidth, "35%");
            parameters.Add(p => p.Radius, "0.5rem");
            parameters.Add(p => p.ShowDelay, 750);
            parameters.AddChildContent("Loaded content");
        });

        var style = component.Find(".bit-smr").GetAttribute("style") ?? string.Empty;

        Assert.IsTrue(style.Contains("--bit-smr-hgt:5rem"));
        Assert.IsTrue(style.Contains("--bit-smr-gap:1rem"));
        Assert.IsTrue(style.Contains("--bit-smr-llw:35%"));
        Assert.IsTrue(style.Contains("--bit-smr-rad:0.5rem"));
        Assert.IsTrue(style.Contains("--bit-smr-dly:750ms"));

        component.Render(parameters => parameters.Add(p => p.Loaded, true));

        style = component.Find(".bit-smr").GetAttribute("style") ?? string.Empty;

        // The properties are inherited, so leaving them on a loaded shimmer would hand the sizing of a
        // placeholder that is gone to every shimmer the content it made room for happens to contain.
        Assert.IsFalse(style.Contains("--bit-smr-hgt"));
        Assert.IsFalse(style.Contains("--bit-smr-gap"));
        Assert.IsFalse(style.Contains("--bit-smr-llw"));
        Assert.IsFalse(style.Contains("--bit-smr-rad"));
        Assert.IsFalse(style.Contains("--bit-smr-dly"));
    }

    [TestMethod]
    public void BitShimmerShouldKeepTheWidthAfterTheSwap()
    {
        var component = RenderComponent<BitShimmer>(parameters =>
        {
            parameters.Add(p => p.Width, "15rem");
            parameters.Add(p => p.Loaded, true);
            parameters.AddChildContent("Loaded content");
        });

        // A placeholder and the content that replaces it occupy the same column, so the width stays.
        Assert.IsTrue(component.Find(".bit-smr").GetAttribute("style").Contains("width:15rem"));
    }

    [TestMethod]
    public void BitShimmerShouldNotRenderAnyLineOnceItIsLoaded()
    {
        var component = RenderComponent<BitShimmer>(parameters =>
        {
            parameters.Add(p => p.Lines, 5);
            parameters.Add(p => p.Loaded, true);
            parameters.AddChildContent("Loaded content");
        });

        Assert.AreEqual(0, component.FindAll(".bit-smr-wrp").Count);
        Assert.AreEqual(0, component.FindAll(".bit-smr-anm").Count);
    }

    [TestMethod]
    public void BitShimmerShouldSwapBetweenThePlaceholderAndTheContent()
    {
        var component = RenderComponent<BitShimmer>(parameters => parameters.AddChildContent("Loaded content"));

        Assert.AreEqual(1, component.FindAll(".bit-smr-wrp").Count);

        component.Render(parameters => parameters.Add(p => p.Loaded, true));

        Assert.AreEqual(0, component.FindAll(".bit-smr-wrp").Count);
        Assert.AreEqual(1, component.FindAll(".bit-smr-cnt").Count);

        component.Render(parameters => parameters.Add(p => p.Loaded, false));

        Assert.AreEqual(1, component.FindAll(".bit-smr-wrp").Count);
        Assert.AreEqual(0, component.FindAll(".bit-smr-cnt").Count);
    }

    [TestMethod]
    [DataRow(false, "true")]
    [DataRow(true, null)]
    public void BitShimmerShouldRespectAriaBusy(bool loaded, string expectedAriaBusy)
    {
        var component = RenderComponent<BitShimmer>(parameters => parameters.Add(p => p.Loaded, loaded));

        Assert.AreEqual(expectedAriaBusy, component.Find(".bit-smr").GetAttribute("aria-busy"));
    }

    [TestMethod]
    public void BitShimmerShouldHideThePlaceholderFromAssistiveTechnologies()
    {
        var component = RenderComponent<BitShimmer>(parameters => parameters.Add(p => p.Lines, 3));

        foreach (var wrapper in component.FindAll(".bit-smr-wrp"))
        {
            Assert.AreEqual("true", wrapper.GetAttribute("aria-hidden"));
        }
    }



    // ----------------------------------------------------------------- template

    [TestMethod]
    public void BitShimmerShouldRenderTheTemplateInsteadOfThePlaceholder()
    {
        var component = RenderComponent<BitShimmer>(parameters =>
        {
            parameters.Add(p => p.Template, (RenderFragment)(builder =>
            {
                builder.OpenElement(0, "span");
                builder.AddAttribute(1, "class", "custom-template");
                builder.CloseElement();
            }));
        });

        Assert.IsNotNull(component.Find(".custom-template"));
        Assert.AreEqual(0, component.FindAll(".bit-smr-wrp").Count);
        Assert.IsTrue(component.Find(".bit-smr").ClassList.Contains("bit-smr-tpl"));
    }

    [TestMethod]
    public void BitShimmerTemplateShouldNotBeShapedOrStackedLikeTheDefaultPlaceholder()
    {
        var component = RenderComponent<BitShimmer>(parameters =>
        {
            parameters.Add(p => p.Shape, BitShape.Circle);
            parameters.Add(p => p.Lines, 3);
            parameters.Add(p => p.Template, (RenderFragment)(builder =>
            {
                builder.OpenElement(0, "span");
                builder.AddAttribute(1, "class", "custom-template");
                builder.CloseElement();
            }));
        });

        var root = component.Find(".bit-smr");

        // The template brings boxes of its own, so a height meant for a single bar must not crop it.
        Assert.IsTrue(root.ClassList.Contains("bit-smr-tpl"));
        Assert.IsFalse(root.ClassList.Contains("bit-smr-crl"));
        Assert.IsFalse(root.ClassList.Contains("bit-smr-lin"));
        Assert.IsFalse(root.ClassList.Contains("bit-smr-mln"));
        Assert.AreEqual(1, component.FindAll(".custom-template").Count);
    }

    [TestMethod]
    public void BitShimmerShouldNotRenderTheTemplateOnceItIsLoaded()
    {
        var component = RenderComponent<BitShimmer>(parameters =>
        {
            parameters.Add(p => p.Loaded, true);
            parameters.Add(p => p.Template, (RenderFragment)(builder =>
            {
                builder.OpenElement(0, "span");
                builder.AddAttribute(1, "class", "custom-template");
                builder.CloseElement();
            }));
            parameters.AddChildContent("Loaded content");
        });

        Assert.AreEqual(0, component.FindAll(".custom-template").Count);
        Assert.IsFalse(component.Find(".bit-smr").ClassList.Contains("bit-smr-tpl"));
        Assert.IsTrue(component.Markup.Contains("Loaded content"));
    }


    // ----------------------------------------------------------------- overlay

    [TestMethod]
    public void BitShimmerShouldCoverTheContentInsteadOfStandingInForIt()
    {
        var component = RenderComponent<BitShimmer>(parameters =>
        {
            parameters.Add(p => p.Overlay, true);
            parameters.AddChildContent("<span>Covered content</span>");
        });

        var root = component.Find(".bit-smr");

        // The content is on the page, keeping the box the size of what is being waited on, and the placeholder
        // is laid over it rather than in place of it.
        Assert.IsTrue(root.ClassList.Contains("bit-smr-ovl"));
        Assert.IsNotNull(component.Find(".bit-smr-cvd"));
        Assert.IsTrue(component.Markup.Contains("Covered content"));
        Assert.AreEqual(1, component.FindAll(".bit-smr-wrp").Count);
    }

    [TestMethod]
    public void BitShimmerShouldNotCoverAnythingWhileItIsNotAnOverlay()
    {
        var component = RenderComponent<BitShimmer>(parameters => parameters.AddChildContent("<span>Covered content</span>"));

        Assert.AreEqual(0, component.FindAll(".bit-smr-cvd").Count);
        Assert.IsFalse(component.Find(".bit-smr").ClassList.Contains("bit-smr-ovl"));
        Assert.IsFalse(component.Markup.Contains("Covered content"));
    }

    [TestMethod]
    public void BitShimmerOverlayShouldRespectTheContentAlias()
    {
        var component = RenderComponent<BitShimmer>(parameters =>
        {
            parameters.Add(p => p.Overlay, true);
            parameters.Add(p => p.Content, (RenderFragment)(builder => builder.AddContent(0, "Covered content")));
        });

        Assert.IsTrue(component.Find(".bit-smr-cvd").TextContent.Contains("Covered content"));
    }

    [TestMethod]
    public void BitShimmerOverlayShouldBeOneBoxOverTheWholeOfTheContent()
    {
        var component = RenderComponent<BitShimmer>(parameters =>
        {
            parameters.Add(p => p.Overlay, true);
            parameters.Add(p => p.Lines, 4);
            parameters.AddChildContent("Covered content");
        });

        // A cover is one box over content whose size is already known, so the stack of lines is not one of the
        // two layouts the box would then have.
        Assert.AreEqual(1, component.FindAll(".bit-smr-wrp").Count);
        Assert.IsFalse(component.Find(".bit-smr").ClassList.Contains("bit-smr-mln"));
    }

    [TestMethod]
    public void BitShimmerOverlayShouldLeaveTheTemplateToTheInPlacePlaceholder()
    {
        var component = RenderComponent<BitShimmer>(parameters =>
        {
            parameters.Add(p => p.Overlay, true);
            parameters.Add(p => p.Template, (RenderFragment)(builder =>
            {
                builder.OpenElement(0, "div");
                builder.AddAttribute(1, "class", "custom-template");
                builder.CloseElement();
            }));
            parameters.AddChildContent("Covered content");
        });

        var root = component.Find(".bit-smr");

        Assert.AreEqual(0, component.FindAll(".custom-template").Count);
        Assert.IsFalse(root.ClassList.Contains("bit-smr-tpl"));
        Assert.IsTrue(root.ClassList.Contains("bit-smr-ovl"));
        Assert.AreEqual(1, component.FindAll(".bit-smr-wrp").Count);
    }

    [TestMethod]
    public void BitShimmerShouldUncoverTheContentOnceItIsLoaded()
    {
        var component = RenderComponent<BitShimmer>(parameters =>
        {
            parameters.Add(p => p.Overlay, true);
            parameters.AddChildContent("Covered content");
        });

        Assert.AreEqual(1, component.FindAll(".bit-smr-cvd").Count);

        component.Render(parameters => parameters.Add(p => p.Loaded, true));

        var root = component.Find(".bit-smr");

        Assert.AreEqual(0, component.FindAll(".bit-smr-cvd").Count);
        Assert.AreEqual(0, component.FindAll(".bit-smr-wrp").Count);
        Assert.IsFalse(root.ClassList.Contains("bit-smr-ovl"));
        Assert.IsTrue(root.ClassList.Contains("bit-smr-ldd"));
        Assert.IsTrue(component.Find(".bit-smr-cnt").TextContent.Contains("Covered content"));
    }

    [TestMethod]
    public void BitShimmerOverlayShouldKeepTheComponentsItCoversAcrossTheSwap()
    {
        var component = RenderComponent<BitShimmer>(parameters =>
        {
            parameters.Add(p => p.Overlay, true);
            parameters.Add(p => p.Loaded, true);
            parameters.Add(p => p.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<StatefulProbe>(0);
                builder.CloseComponent();
            }));
        });

        var probe = component.FindComponent<StatefulProbe>().Instance;

        // A refresh covers the content and uncovers it again: the components inside it are the same instances
        // throughout, rather than being disposed and initialized - and made to load their data - once more.
        component.Render(parameters => parameters.Add(p => p.Loaded, false));

        Assert.AreSame(probe, component.FindComponent<StatefulProbe>().Instance);
        Assert.AreEqual(1, component.FindAll(".bit-smr-cvd").Count);

        component.Render(parameters => parameters.Add(p => p.Loaded, true));

        Assert.AreSame(probe, component.FindComponent<StatefulProbe>().Instance);
        Assert.AreEqual(1, component.FindAll(".bit-smr-cnt").Count);
        Assert.AreEqual(1, probe.InitializedCount);
    }

    [TestMethod]
    public void BitShimmerOverlayShouldStillReportThatItIsBusy()
    {
        var component = RenderComponent<BitShimmer>(parameters =>
        {
            parameters.Add(p => p.Overlay, true);
            parameters.AddChildContent("Covered content");
        });

        Assert.AreEqual("true", component.Find(".bit-smr").GetAttribute("aria-busy"));
    }

    [TestMethod]
    public void BitShimmerOverlayShouldRespectTheContentClassAndStyle()
    {
        var component = RenderComponent<BitShimmer>(parameters =>
        {
            parameters.Add(p => p.Overlay, true);
            parameters.Add(p => p.Classes, new BitShimmerClassStyles { Content = "custom-content" });
            parameters.Add(p => p.Styles, new BitShimmerClassStyles { Content = "color:tomato" });
            parameters.AddChildContent("Covered content");
        });

        var covered = component.Find(".bit-smr-cvd");

        Assert.IsTrue(covered.ClassList.Contains("custom-content"));
        Assert.AreEqual("color:tomato", covered.GetAttribute("style"));
    }


    // ----------------------------------------------------------------- colors

    [TestMethod]
    [DataRow(BitColor.Primary, "bit-smr-pri")]
    [DataRow(BitColor.Secondary, "bit-smr-sec")]
    [DataRow(BitColor.Tertiary, "bit-smr-ter")]
    [DataRow(BitColor.Info, "bit-smr-inf")]
    [DataRow(BitColor.Success, "bit-smr-suc")]
    [DataRow(BitColor.Warning, "bit-smr-wrn")]
    [DataRow(BitColor.SevereWarning, "bit-smr-swr")]
    [DataRow(BitColor.Error, "bit-smr-err")]
    [DataRow(BitColor.PrimaryBackground, "bit-smr-pbg")]
    [DataRow(BitColor.SecondaryBackground, "bit-smr-sbg")]
    [DataRow(BitColor.TertiaryBackground, "bit-smr-tbg")]
    [DataRow(BitColor.PrimaryForeground, "bit-smr-pfg")]
    [DataRow(BitColor.SecondaryForeground, "bit-smr-sfg")]
    [DataRow(BitColor.TertiaryForeground, "bit-smr-tfg")]
    [DataRow(BitColor.PrimaryBorder, "bit-smr-pbr")]
    [DataRow(BitColor.SecondaryBorder, "bit-smr-sbr")]
    [DataRow(BitColor.TertiaryBorder, "bit-smr-tbr")]
    public void BitShimmerShouldRespectColor(BitColor color, string expectedClass)
    {
        var component = RenderComponent<BitShimmer>(parameters => parameters.Add(p => p.Color, color));

        Assert.IsTrue(component.Find(".bit-smr").ClassList.Contains(expectedClass));
    }

    [TestMethod]
    [DataRow(BitColor.Primary, "bit-smr-bpri")]
    [DataRow(BitColor.Secondary, "bit-smr-bsec")]
    [DataRow(BitColor.Tertiary, "bit-smr-bter")]
    [DataRow(BitColor.Info, "bit-smr-binf")]
    [DataRow(BitColor.Success, "bit-smr-bsuc")]
    [DataRow(BitColor.Warning, "bit-smr-bwrn")]
    [DataRow(BitColor.SevereWarning, "bit-smr-bswr")]
    [DataRow(BitColor.Error, "bit-smr-berr")]
    [DataRow(BitColor.PrimaryBackground, "bit-smr-bpbg")]
    [DataRow(BitColor.SecondaryBackground, "bit-smr-bsbg")]
    [DataRow(BitColor.TertiaryBackground, "bit-smr-btbg")]
    [DataRow(BitColor.PrimaryForeground, "bit-smr-bpfg")]
    [DataRow(BitColor.SecondaryForeground, "bit-smr-bsfg")]
    [DataRow(BitColor.TertiaryForeground, "bit-smr-btfg")]
    [DataRow(BitColor.PrimaryBorder, "bit-smr-bpbr")]
    [DataRow(BitColor.SecondaryBorder, "bit-smr-bsbr")]
    [DataRow(BitColor.TertiaryBorder, "bit-smr-btbr")]
    public void BitShimmerShouldRespectBackground(BitColor background, string expectedClass)
    {
        var component = RenderComponent<BitShimmer>(parameters => parameters.Add(p => p.Background, background));

        Assert.IsTrue(component.Find(".bit-smr-wrp").ClassList.Contains(expectedClass));
    }

    [TestMethod]
    public void BitShimmerShouldRespectBackgroundOnEveryLine()
    {
        var component = RenderComponent<BitShimmer>(parameters =>
        {
            parameters.Add(p => p.Lines, 3);
            parameters.Add(p => p.Background, BitColor.Error);
        });

        var wrappers = component.FindAll(".bit-smr-wrp");

        Assert.AreEqual(3, wrappers.Count);
        foreach (var wrapper in wrappers)
        {
            Assert.IsTrue(wrapper.ClassList.Contains("bit-smr-berr"));
        }
    }



    // ----------------------------------------------------------------- live region

    [TestMethod]
    public void BitShimmerShouldNotRenderALiveRegionWithNothingToSay()
    {
        var component = RenderComponent<BitShimmer>();

        Assert.AreEqual(0, component.FindAll(".bit-smr-vhd").Count);
    }

    [TestMethod]
    public void BitShimmerShouldRenderTheLabelInALiveRegion()
    {
        var component = RenderComponent<BitShimmer>(parameters => parameters.Add(p => p.Label, "Loading your profile"));

        var region = component.Find(".bit-smr-vhd");

        Assert.AreEqual("status", region.GetAttribute("role"));
        Assert.AreEqual("polite", region.GetAttribute("aria-live"));
        Assert.AreEqual("true", region.GetAttribute("aria-atomic"));
        Assert.AreEqual("Loading your profile", region.TextContent);
    }

    [TestMethod]
    public void BitShimmerShouldSwapTheLabelForTheLoadedLabel()
    {
        var component = RenderComponent<BitShimmer>(parameters =>
        {
            parameters.Add(p => p.Label, "Loading your profile");
            parameters.Add(p => p.LoadedLabel, "Profile loaded");
            parameters.AddChildContent("Xafan Salina");
        });

        Assert.AreEqual("Loading your profile", component.Find(".bit-smr-vhd").TextContent);

        component.Render(parameters => parameters.Add(p => p.Loaded, true));

        // The region stays on the page across the swap, which is what makes the change announceable.
        Assert.AreEqual("Profile loaded", component.Find(".bit-smr-vhd").TextContent);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void BitShimmerShouldRenderTheLiveRegionOutsideTheBusyRoot(bool inline)
    {
        var component = RenderComponent<BitShimmer>(parameters =>
        {
            parameters.Add(p => p.Inline, inline);
            parameters.Add(p => p.Label, "Loading your profile");
            parameters.Add(p => p.AriaLabel, "Profile");
        });

        var root = component.Find(".bit-smr");
        var region = component.Find(".bit-smr-vhd");

        // Inside the root, a change to the region could be held back while the root is aria-busy, and the
        // children of the progressbar the labelled root becomes are presentational - so it is the next sibling.
        Assert.AreEqual("true", root.GetAttribute("aria-busy"));
        Assert.AreEqual("progressbar", root.GetAttribute("role"));
        Assert.IsNull(root.QuerySelector(".bit-smr-vhd"));
        Assert.IsTrue(root.NextElementSibling!.ClassList.Contains("bit-smr-vhd"));
        Assert.AreEqual("span", region.TagName.ToLowerInvariant());
    }

    [TestMethod]
    [DataRow(BitVisibility.Visible, false)]
    [DataRow(BitVisibility.Hidden, true)]
    [DataRow(BitVisibility.Collapsed, true)]
    public void BitShimmerShouldSilenceTheLiveRegionOfAHiddenShimmer(BitVisibility visibility, bool expectedHidden)
    {
        var component = RenderComponent<BitShimmer>(parameters =>
        {
            parameters.Add(p => p.Label, "Loading your profile");
            parameters.Add(p => p.Visibility, visibility);
        });

        Assert.AreEqual(expectedHidden, component.Find(".bit-smr-vhd").HasAttribute("hidden"));
    }

    [TestMethod]
    [DataRow("aria-hidden", "true", true)]
    [DataRow("aria-hidden", "TRUE", true)]
    [DataRow("aria-hidden", "false", false)]
    [DataRow("hidden", "", true)]
    [DataRow("inert", "", true)]
    public void BitShimmerShouldSilenceTheLiveRegionOfAShimmerHiddenByASplattedAttribute(string name, string value, bool expectedHidden)
    {
        // BitComponentBase takes its HTML attributes in SetParametersAsync rather than through a CaptureUnmatchedValues
        // parameter, which the parameter builder insists on, so the shimmer is rendered from a fragment instead.
        var component = Context.Render(builder =>
        {
            builder.OpenComponent<BitShimmer>(0);
            builder.AddAttribute(1, nameof(BitShimmer.Label), "Loading your profile");
            builder.AddAttribute(2, name, value);
            builder.CloseComponent();
        });

        Assert.AreEqual(expectedHidden, component.Find(".bit-smr-vhd").HasAttribute("hidden"));
    }

    [TestMethod]
    public void BitShimmerShouldReadTheLiveRegionInTheLanguageAndTheDirectionOfTheRoot()
    {
        var component = Context.Render(builder =>
        {
            builder.OpenComponent<BitShimmer>(0);
            builder.AddAttribute(1, nameof(BitShimmer.Label), "Loading your profile");
            builder.AddAttribute(2, nameof(BitShimmer.Dir), BitDir.Rtl);
            builder.AddAttribute(3, "lang", "fa");
            builder.CloseComponent();
        });

        var root = component.Find(".bit-smr");
        var region = component.Find(".bit-smr-vhd");

        // The region is the root's sibling, so it inherits neither from it and has to be handed both.
        Assert.AreEqual("fa", region.GetAttribute("lang"));
        Assert.AreEqual("rtl", region.GetAttribute("dir"));
        Assert.AreEqual(root.GetAttribute("lang"), region.GetAttribute("lang"));
        Assert.AreEqual(root.GetAttribute("dir"), region.GetAttribute("dir"));
    }

    [TestMethod]
    public void BitShimmerShouldGiveTheLiveRegionOnlyTheDirectionTheRootCarries()
    {
        var component = Context.Render(builder =>
        {
            builder.OpenComponent<BitShimmer>(0);
            builder.AddAttribute(1, nameof(BitShimmer.Label), "Loading your profile");
            builder.AddAttribute(2, "dir", "rtl");
            builder.CloseComponent();
        });

        Assert.AreEqual(component.Find(".bit-smr").GetAttribute("dir"), component.Find(".bit-smr-vhd").GetAttribute("dir"));
    }

    [TestMethod]
    public void BitShimmerShouldRenderTheLiveRegionForALoadedLabelAlone()
    {
        var component = RenderComponent<BitShimmer>(parameters => parameters.Add(p => p.LoadedLabel, "Profile loaded"));

        Assert.AreEqual(1, component.FindAll(".bit-smr-vhd").Count);
        Assert.AreEqual(string.Empty, component.Find(".bit-smr-vhd").TextContent);
    }

    [TestMethod]
    [DataRow(BitPoliteness.Off, "off", null)]
    [DataRow(BitPoliteness.Polite, "polite", "status")]
    [DataRow(BitPoliteness.Assertive, "assertive", "alert")]
    public void BitShimmerShouldRespectPoliteness(BitPoliteness politeness, string expectedAriaLive, string expectedRole)
    {
        var component = RenderComponent<BitShimmer>(parameters =>
        {
            parameters.Add(p => p.Label, "Loading");
            parameters.Add(p => p.Politeness, politeness);
        });

        var region = component.Find(".bit-smr-vhd");

        Assert.AreEqual(expectedAriaLive, region.GetAttribute("aria-live"));

        // Both roles carry a politeness of their own, so the one that is rendered is the one that agrees with
        // aria-live - and a region asked to stay silent drops the role along with the live region it implies.
        Assert.AreEqual(expectedRole, region.GetAttribute("role"));
    }



    // ----------------------------------------------------------------- the role of the root

    [TestMethod]
    public void BitShimmerShouldNotTakeARoleItWasNotGivenAnythingToSay()
    {
        var component = RenderComponent<BitShimmer>();

        // A page of a dozen unlabelled placeholders is a dozen progress bars a screen reader has to walk
        // past, so the role arrives with the label rather than by default.
        Assert.IsNull(component.Find(".bit-smr").GetAttribute("role"));
    }

    [TestMethod]
    public void BitShimmerShouldPublishALabelledPlaceholderAsAProgressBar()
    {
        var component = RenderComponent<BitShimmer>(parameters => parameters.Add(p => p.AriaLabel, "Profile"));

        var root = component.Find(".bit-smr");

        // aria-label names nothing at all on a plain element, so the label comes with the role that carries it.
        Assert.AreEqual("progressbar", root.GetAttribute("role"));
        Assert.AreEqual("Profile", root.GetAttribute("aria-label"));
        Assert.AreEqual("true", root.GetAttribute("aria-busy"));
    }

    [TestMethod]
    public void BitShimmerShouldGiveTheProgressBarRoleBackOnceItIsLoaded()
    {
        var component = RenderComponent<BitShimmer>(parameters =>
        {
            parameters.Add(p => p.AriaLabel, "Profile");
            parameters.AddChildContent("Loaded content");
        });

        Assert.AreEqual("progressbar", component.Find(".bit-smr").GetAttribute("role"));

        component.Render(parameters => parameters.Add(p => p.Loaded, true));

        // What is left is the box around the content, which is nobody's progress bar.
        Assert.IsNull(component.Find(".bit-smr").GetAttribute("role"));
        Assert.AreEqual("Profile", component.Find(".bit-smr").GetAttribute("aria-label"));
    }

    [TestMethod]
    public void BitShimmerShouldKeepTheProgressBarRoleWhileTheSwapIsHeldBack()
    {
        var component = RenderComponent<BitShimmer>(parameters =>
        {
            parameters.Add(p => p.MinShowTime, 1000);
            parameters.Add(p => p.AriaLabel, "Profile");
            parameters.AddChildContent("Loaded content");
        });

        component.Render(parameters => parameters.Add(p => p.Loaded, true));

        // What the shimmer reports is what it is showing, so the role goes when the placeholder does.
        Assert.AreEqual("progressbar", component.Find(".bit-smr").GetAttribute("role"));

        component.WaitForAssertion(() => Assert.IsNull(component.Find(".bit-smr").GetAttribute("role")),
                                   TimeSpan.FromSeconds(5));
    }

    [TestMethod]
    public void BitShimmerShouldPublishAnInlinePlaceholderAsAProgressBarToo()
    {
        var component = RenderComponent<BitShimmer>(parameters =>
        {
            parameters.Add(p => p.Inline, true);
            parameters.Add(p => p.AriaLabel, "The price");
        });

        var root = component.Find(".bit-smr");

        Assert.AreEqual("span", root.TagName.ToLowerInvariant());
        Assert.AreEqual("progressbar", root.GetAttribute("role"));
    }

    [TestMethod]
    public void BitShimmerShouldPublishATemplatedSkeletonAsOneProgressBar()
    {
        var component = RenderComponent<BitShimmer>(parameters =>
        {
            parameters.Add(p => p.AriaLabel, "The card");
            parameters.Add(p => p.Template, (RenderFragment)(builder =>
            {
                builder.OpenElement(0, "span");
                builder.AddAttribute(1, "class", "custom-template");
                builder.CloseElement();
            }));
        });

        Assert.AreEqual("progressbar", component.Find(".bit-smr").GetAttribute("role"));
    }



    // ----------------------------------------------------------------- classes & styles

    [TestMethod]
    public void BitShimmerShouldRespectClassesAndStyles()
    {
        var component = RenderComponent<BitShimmer>(parameters =>
        {
            parameters.Add(p => p.Classes, new BitShimmerClassStyles { Root = "custom-root", Shimmer = "custom-shimmer", ShimmerWrapper = "custom-wrapper" });
            parameters.Add(p => p.Styles, new BitShimmerClassStyles { Root = "background:tomato;", ShimmerWrapper = "background-color: darkgoldenrod;" });
            parameters.AddChildContent("Content");
        });

        var markup = component.Markup;

        Assert.IsTrue(markup.Contains("custom-root"));
        Assert.IsTrue(markup.Contains("custom-shimmer"));
        Assert.IsTrue(markup.Contains("custom-wrapper"));
        Assert.IsTrue(markup.Contains("background:tomato"));
        Assert.IsTrue(markup.Contains("darkgoldenrod"));
    }

    [TestMethod]
    public void BitShimmerShouldRespectStyleAndClass()
    {
        var component = RenderComponent<BitShimmer>(parameters =>
        {
            parameters.Add(p => p.Style, "border:2px solid gray");
            parameters.Add(p => p.Class, "custom-class");
            parameters.Add(p => p.Width, "10rem");
        });

        var root = component.Find(".bit-smr");

        Assert.IsTrue(root.ClassList.Contains("custom-class"));
        Assert.IsTrue(root.GetAttribute("style").Contains("border:2px solid gray"));
        Assert.IsTrue(root.GetAttribute("style").Contains("width:10rem"));
    }

    [TestMethod]
    public void BitShimmerShouldRespectTheContentClassAndStyle()
    {
        var component = RenderComponent<BitShimmer>(parameters =>
        {
            parameters.Add(p => p.Loaded, true);
            parameters.Add(p => p.Classes, new BitShimmerClassStyles { Content = "custom-content" });
            parameters.Add(p => p.Styles, new BitShimmerClassStyles { Content = "color:tomato" });
            parameters.AddChildContent("Content");
        });

        var content = component.Find(".bit-smr-cnt");

        Assert.IsTrue(content.ClassList.Contains("custom-content"));
        Assert.AreEqual("color:tomato", content.GetAttribute("style"));
    }

    [TestMethod]
    public void BitShimmerShouldRespectTheLabelClassAndStyle()
    {
        var component = RenderComponent<BitShimmer>(parameters =>
        {
            parameters.Add(p => p.Label, "Loading");
            parameters.Add(p => p.Classes, new BitShimmerClassStyles { Label = "custom-label" });
            parameters.Add(p => p.Styles, new BitShimmerClassStyles { Label = "color:tomato" });
        });

        var region = component.Find(".bit-smr-vhd");

        Assert.IsTrue(region.ClassList.Contains("custom-label"));
        Assert.AreEqual("color:tomato", region.GetAttribute("style"));
    }

    [TestMethod]
    public void BitShimmerShouldApplyTheLineClassesToEveryLine()
    {
        var component = RenderComponent<BitShimmer>(parameters =>
        {
            parameters.Add(p => p.Lines, 3);
            parameters.Add(p => p.Classes, new BitShimmerClassStyles { Shimmer = "custom-shimmer", ShimmerWrapper = "custom-wrapper" });
        });

        Assert.AreEqual(3, component.FindAll(".custom-wrapper").Count);
        Assert.AreEqual(3, component.FindAll(".custom-shimmer").Count);
    }



    // ----------------------------------------------------------------- direction

    [TestMethod]
    public void BitShimmerShouldRespectDir()
    {
        var component = RenderComponent<BitShimmer>(parameters => parameters.Add(p => p.Dir, BitDir.Rtl));

        var root = component.Find(".bit-smr");

        Assert.AreEqual("rtl", root.GetAttribute("dir"));
        Assert.IsTrue(root.ClassList.Contains("bit-rtl"));
    }



    // ----------------------------------------------------------------- cascading parameters

    [TestMethod]
    public void BitShimmerShouldTakeWhatItDidNotSetFromTheCascadingParameters()
    {
        var component = RenderComponent<BitShimmerCascadingParamsTest>();

        var first = component.FindAll(".bit-smr")[0];

        foreach (var cls in new[] { "bit-smr-lg", "bit-smr-pri", "bit-smr-mln", "cascaded-root" })
        {
            Assert.IsTrue(first.ClassList.Contains(cls), cls);
        }

        var style = first.GetAttribute("style")!;

        foreach (var declaration in new[] { "margin: 1px;", "width:10rem", "--bit-smr-hgt:0.5rem", "--bit-smr-gap:1rem",
                                            "--bit-smr-llw:30%", "--bit-smr-rad:2px", "--bit-smr-dly:200ms" })
        {
            StringAssert.Contains(style, declaration);
        }

        var wrappers = first.QuerySelectorAll(".bit-smr-wrp");

        Assert.AreEqual(3, wrappers.Length);
        Assert.IsTrue(wrappers.All(w => w.ClassList.Contains("bit-smr-bsuc") && w.ClassList.Contains("cascaded-wrapper")));
        Assert.AreEqual("width:90%", wrappers[0].GetAttribute("style"));

        var shimmers = first.QuerySelectorAll(".bit-smr-anm");

        Assert.IsTrue(shimmers.All(a => a.ClassList.Contains("bit-smr-pul")));
        Assert.AreEqual("animation-delay:100ms;animation-duration:3000ms", shimmers[0].GetAttribute("style"));
        Assert.AreEqual("animation-delay:150ms;animation-duration:3000ms", shimmers[1].GetAttribute("style"));
        Assert.AreEqual("animation-delay:200ms;animation-duration:3000ms", shimmers[2].GetAttribute("style"));

        var region = component.FindAll(".bit-smr-vhd")[0];

        Assert.AreEqual("assertive", region.GetAttribute("aria-live"));
        Assert.AreEqual("alert", region.GetAttribute("role"));
    }

    [TestMethod]
    public void BitShimmerShouldKeepWhatItSetItselfOverTheCascadingParameters()
    {
        var component = RenderComponent<BitShimmerCascadingParamsTest>();

        var second = component.FindAll(".bit-smr")[1];

        Assert.IsTrue(second.ClassList.Contains("bit-smr-err"));
        Assert.IsFalse(second.ClassList.Contains("bit-smr-pri"));
        Assert.IsFalse(second.ClassList.Contains("bit-smr-mln"));

        var style = second.GetAttribute("style")!;

        StringAssert.Contains(style, "--bit-smr-hgt:2rem");
        StringAssert.Contains(style, "--bit-smr-rad:0");
        Assert.IsFalse(style.Contains("--bit-smr-hgt:0.5rem"));
        Assert.IsFalse(style.Contains("--bit-smr-rad:2px"));

        // A single line has nothing to stagger and nothing for the cascaded list of widths to reach.
        Assert.AreEqual(1, second.QuerySelectorAll(".bit-smr-wrp").Length);
        Assert.IsTrue(string.IsNullOrEmpty(second.QuerySelector(".bit-smr-wrp")!.GetAttribute("style")));

        var shimmer = second.QuerySelector(".bit-smr-anm")!;

        Assert.IsTrue(shimmer.ClassList.Contains("bit-smr-fad"));
        Assert.AreEqual("animation-delay:100ms;animation-duration:3000ms", shimmer.GetAttribute("style"));

        Assert.AreEqual("polite", component.FindAll(".bit-smr-vhd")[1].GetAttribute("aria-live"));
    }

    [TestMethod]
    public void BitShimmerShouldTakeTheShapeAndTheLayoutFromTheCascadingParameters()
    {
        var component = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, [new BitShimmerParams { Shape = BitShape.Pill, Inline = true, Overlay = true }]);
            parameters.AddChildContent<BitShimmer>(shimmer => shimmer.AddChildContent("Covered"));
        });

        var root = component.Find(".bit-smr");

        Assert.AreEqual("span", root.TagName.ToLowerInvariant());
        Assert.IsTrue(root.ClassList.Contains("bit-smr-pil"));
        Assert.IsTrue(root.ClassList.Contains("bit-smr-inl"));
        Assert.IsTrue(root.ClassList.Contains("bit-smr-ovl"));
        Assert.AreEqual(1, component.FindAll(".bit-smr-cvd").Count);
    }

    [TestMethod]
    public void BitShimmerShouldTakeTheCircleAndThePulseFromTheCascadingParameters()
    {
        var component = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, [new BitShimmerParams { Circle = true, Pulse = true }]);
            parameters.AddChildContent<BitShimmer>();
        });

        Assert.IsTrue(component.Find(".bit-smr").ClassList.Contains("bit-smr-crl"));
        Assert.IsTrue(component.Find(".bit-smr-anm").ClassList.Contains("bit-smr-pul"));
    }

    [TestMethod]
    public void BitShimmerShouldHoldThePlaceholderForACascadedMinShowTime()
    {
        var cascade = new BitShimmerParams[] { new() { MinShowTime = 1000 } };

        var component = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, cascade);
            parameters.AddChildContent<BitShimmer>(shimmer => shimmer.Add(p => p.Loaded, false).AddChildContent("Loaded content"));
        });

        component.Render(parameters =>
        {
            parameters.Add(p => p.Parameters, cascade);
            parameters.AddChildContent<BitShimmer>(shimmer => shimmer.Add(p => p.Loaded, true).AddChildContent("Loaded content"));
        });

        // The cascaded value is in place before the swap is decided, so a response that lands at once is held back.
        Assert.IsFalse(component.Find(".bit-smr").ClassList.Contains("bit-smr-ldd"));

        component.WaitForAssertion(() => Assert.IsTrue(component.Find(".bit-smr").ClassList.Contains("bit-smr-ldd")),
                                   TimeSpan.FromSeconds(5));
    }


    // A component with state of its own, standing for anything an overlay covers that must survive a refresh.
    private class StatefulProbe : ComponentBase
    {
        public int InitializedCount { get; private set; }

        protected override void OnInitialized() => InitializedCount++;
    }

    [TestMethod]
    public void BitShimmerShouldKeepASplattedAriaLabel()
    {
        var component = Context.Render(builder =>
        {
            builder.OpenComponent<BitShimmer>(0);
            builder.AddAttribute(1, "aria-label", "Main");
            builder.CloseComponent();
        });

        var root = component.Find(".bit-smr");

        Assert.AreEqual("Main", root.GetAttribute("aria-label"));
        Assert.AreEqual("progressbar", root.GetAttribute("role"));
    }
}
