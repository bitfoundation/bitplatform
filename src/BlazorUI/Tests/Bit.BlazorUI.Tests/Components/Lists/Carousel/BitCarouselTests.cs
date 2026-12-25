using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Lists.Carousel;

[TestClass]
public partial class BitCarouselTests : BunitTestContext
{
    [TestInitialize]
    public void Init()
    {
        Services.AddScoped(_ => new BitPageVisibility(new TestJsRuntime()));
    }

    [TestMethod]
    public void BitCarouselShouldRenderItemsAndControls()
    {
        var component = RenderComponent<BitCarouselTest>();

        var items = component.FindAll(".bit-crsi");
        Assert.AreEqual(3, items.Count);

        // container
        var container = component.Find(".bit-csl-cnt");
        Assert.IsNotNull(container);

        // next/prev buttons should exist by default and be real buttons
        var nextButton = component.Find("button.bit-csl-nbt");
        var prevButton = component.Find("button.bit-csl-pbt");
        Assert.IsNotNull(nextButton);
        Assert.IsNotNull(prevButton);

        // the dots appear once the carousel has been laid out and knows its pages count
        component.WaitForAssertion(() => Assert.AreEqual(3, component.FindAll(".bit-csl-dot").Count));
    }

    [TestMethod]
    public void BitCarouselShouldRenderAccessibilityAttributes()
    {
        var component = RenderComponent<BitCarouselTest>();

        var root = component.Find(".bit-csl");
        Assert.AreEqual("region", root.GetAttribute("role"));
        Assert.AreEqual("carousel", root.GetAttribute("aria-roledescription"));
        Assert.AreEqual("0", root.GetAttribute("tabindex"));

        var items = component.FindAll(".bit-crsi");
        foreach (var (item, index) in items.Select((item, index) => (item, index)))
        {
            Assert.AreEqual("group", item.GetAttribute("role"));
            Assert.AreEqual("slide", item.GetAttribute("aria-roledescription"));
            Assert.AreEqual($"{index + 1} of 3", item.GetAttribute("aria-label"));
        }

        component.WaitForAssertion(() =>
        {
            var dotsGroup = component.Find(".bit-csl-dts");
            Assert.AreEqual("group", dotsGroup.GetAttribute("role"));
            Assert.AreEqual("Choose slide to display", dotsGroup.GetAttribute("aria-label"));

            var dots = component.FindAll("button.bit-csl-dot");
            Assert.AreEqual(3, dots.Count);
            Assert.AreEqual("Slide 1", dots[0].GetAttribute("aria-label"));
            Assert.AreEqual("true", dots[0].GetAttribute("aria-current"));
            Assert.IsNull(dots[1].GetAttribute("aria-current"));
        });
    }

    [TestMethod]
    public void BitCarouselShouldRespectCustomAriaLabels()
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.DotAriaLabel, "Page");
            parameters.Add(p => p.NextAriaLabel, "Go forwards");
            parameters.Add(p => p.PrevAriaLabel, "Go back");
        });

        Assert.AreEqual("Go forwards", component.Find(".bit-csl-nbt").GetAttribute("aria-label"));
        Assert.AreEqual("Go back", component.Find(".bit-csl-pbt").GetAttribute("aria-label"));

        component.WaitForAssertion(() =>
        {
            var dots = component.FindAll(".bit-csl-dot");
            Assert.AreEqual("Page 2", dots[1].GetAttribute("aria-label"));
        });
    }

    // The buttons swap edges in right-to-left, and what a page names them goes along: the next button sits at the left
    // edge there (the stylesheet places it off the bit-csl-rtl class of the root), and it is the one that goes forward.
    [TestMethod]
    public async Task BitCarouselShouldKeepCustomAriaLabelsOnTheButtonsTheyNameInRtl()
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.Dir, BitDir.Rtl);
            parameters.Add(p => p.NextAriaLabel, "Next");
            parameters.Add(p => p.PrevAriaLabel, "Previous");
        });

        component.WaitForAssertion(() => Assert.AreEqual(3, component.FindAll(".bit-csl-dot").Count));

        Assert.IsTrue(component.Find(".bit-csl").ClassList.Contains("bit-csl-rtl"));

        var next = component.Find(".bit-csl-nbt");

        Assert.AreEqual("Next", next.GetAttribute("aria-label"));
        Assert.AreEqual("Previous", component.Find(".bit-csl-pbt").GetAttribute("aria-label"));

        await next.ClickAsync(new MouseEventArgs());

        component.WaitForAssertion(() => Assert.AreEqual(1, component.Instance.Carousel.CurrentPage));
    }

    [TestMethod,
        DataRow(null),
        DataRow(BitDir.Auto)
    ]
    public void BitCarouselShouldKeepCustomAriaLabelsOnTheButtonsTheyNameInAResolvedRtl(BitDir? dir)
    {
        Context.JSInterop.Setup<bool>("BitBlazorUI.Utils.isRtl", _ => true).SetResult(true);
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.Dir, dir);
            parameters.Add(p => p.NextAriaLabel, "Next");
            parameters.Add(p => p.PrevAriaLabel, "Previous");
        });

        component.WaitForAssertion(() => Assert.IsTrue(component.Find(".bit-csl").ClassList.Contains("bit-csl-rtl")));
        Assert.AreEqual("Next", component.Find(".bit-csl-nbt").GetAttribute("aria-label"));
        Assert.AreEqual("Previous", component.Find(".bit-csl-pbt").GetAttribute("aria-label"));
    }

    [TestMethod]
    public void BitCarouselShouldRenderDefaultNavigationAriaLabels()
    {
        var component = RenderComponent<BitCarouselTest>();

        Assert.AreEqual("Next slide", component.Find(".bit-csl-nbt").GetAttribute("aria-label"));
        Assert.AreEqual("Previous slide", component.Find(".bit-csl-pbt").GetAttribute("aria-label"));
    }

    // Each button keeps its class and its name in either direction, and the direction class of the root is what moves
    // the next button to the left edge of a right-to-left carousel.
    [TestMethod]
    public void BitCarouselShouldPlaceTheButtonsByTheDirectionInRtl()
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.Dir, BitDir.Rtl);
        });

        Assert.IsTrue(component.Find(".bit-csl").ClassList.Contains("bit-csl-rtl"));
        Assert.AreEqual("Next slide", component.Find(".bit-csl-nbt").GetAttribute("aria-label"));
        Assert.AreEqual("Previous slide", component.Find(".bit-csl-pbt").GetAttribute("aria-label"));
    }

    [TestMethod]
    public void BitCarouselShouldNotMarkALeftToRightCarouselAsRtl()
    {
        var component = RenderComponent<BitCarouselTest>();

        component.WaitForAssertion(() => Assert.AreEqual(3, component.FindAll(".bit-csl-dot").Count));

        Assert.IsFalse(component.Find(".bit-csl").ClassList.Contains("bit-csl-rtl"));
    }

    // A Dir that names no direction leaves it to the page (unset) or to the content (Auto): the slides are placed with
    // physical transforms, so the carousel reads the direction its container is laid out in with every measurement
    // and lays itself out - the buttons, their icons, the slides - the way it reads.
    [TestMethod,
        DataRow(null),
        DataRow(BitDir.Auto)
    ]
    public void BitCarouselShouldPlaceTheButtonsByTheDirectionInAResolvedRtl(BitDir? dir)
    {
        Context.JSInterop.Setup<bool>("BitBlazorUI.Utils.isRtl", _ => true).SetResult(true);
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.Dir, dir);
        });

        component.WaitForAssertion(() => Assert.IsTrue(component.Find(".bit-csl").ClassList.Contains("bit-csl-rtl")));
        Assert.AreEqual("Next slide", component.Find(".bit-csl-nbt").GetAttribute("aria-label"));
        Assert.AreEqual("Previous slide", component.Find(".bit-csl-pbt").GetAttribute("aria-label"));
    }

    [TestMethod]
    public void BitCarouselShouldNotReadTheDirectionItsDirNames()
    {
        Context.JSInterop.Setup<bool>("BitBlazorUI.Utils.isRtl", _ => true).SetResult(true);
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.Dir, BitDir.Ltr);
        });

        component.WaitForAssertion(() => Assert.AreEqual(3, component.FindAll(".bit-csl-dot").Count));

        Assert.IsFalse(component.Find(".bit-csl").ClassList.Contains("bit-csl-rtl"));
        Context.JSInterop.VerifyNotInvoke("BitBlazorUI.Utils.isRtl");
    }

    [TestMethod]
    public void BitCarouselShouldHideDotsWhenHideDotsTrue()
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.HideDots, true);
        });

        var dots = component.FindAll(".bit-csl-dcn");
        Assert.AreEqual(0, dots.Count);
    }

    [TestMethod]
    public void BitCarouselShouldHideDotsWhenSinglePage()
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.ItemsCount, 3);
            parameters.Add(p => p.VisibleItemsCount, 3);
        });

        component.WaitForAssertion(() => Assert.AreEqual(0, component.FindAll(".bit-csl-dcn").Count));
    }

    [TestMethod]
    public void BitCarouselShouldHideNextPrevWhenHideNextPrevTrue()
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.HideNextPrev, true);
        });

        var next = component.FindAll(".bit-csl-nbt");
        var prev = component.FindAll(".bit-csl-pbt");

        Assert.AreEqual(0, next.Count);
        Assert.AreEqual(0, prev.Count);
    }

    [TestMethod]
    [DataRow(BitColorKind.Primary, "bit-csl-apri")]
    [DataRow(BitColorKind.Secondary, "bit-csl-asec")]
    [DataRow(BitColorKind.Tertiary, "bit-csl-ater")]
    [DataRow(BitColorKind.Transparent, "bit-csl-atra")]
    public void BitCarouselShouldRespectAccent(BitColorKind accent, string expectedClass)
    {
        var component = RenderComponent<BitCarousel>(parameters =>
        {
            parameters.Add(p => p.Accent, accent);
        });

        var root = component.Find(".bit-csl");
        Assert.IsTrue(root.ClassList.Contains(expectedClass));
    }

    [TestMethod]
    public void BitCarouselShouldPublishNoColorAccentOrSizeWhileTheyAreUnset()
    {
        var component = RenderComponent<BitCarousel>();

        // An unset Color, Accent or Size publishes nothing, so the public --bit-Carousel-* variables restyle the
        // default while an explicit value - which does publish its class - wins over them.
        var root = component.Find(".bit-csl");
        var published = new[]
        {
            "bit-csl-pri", "bit-csl-sec", "bit-csl-ter", "bit-csl-inf", "bit-csl-suc", "bit-csl-wrn", "bit-csl-swr", "bit-csl-err",
            "bit-csl-pbg", "bit-csl-sbg", "bit-csl-tbg", "bit-csl-pfg", "bit-csl-sfg", "bit-csl-tfg", "bit-csl-pbr", "bit-csl-sbr", "bit-csl-tbr",
            "bit-csl-apri", "bit-csl-asec", "bit-csl-ater", "bit-csl-atra",
            "bit-csl-sm", "bit-csl-md", "bit-csl-lg",
        };

        foreach (var cssClass in published)
        {
            Assert.IsFalse(root.ClassList.Contains(cssClass), $"An unset parameter published {cssClass}.");
        }
    }

    [TestMethod]
    [DataRow(BitColor.Primary, "bit-csl-pri")]
    [DataRow(BitColor.Secondary, "bit-csl-sec")]
    [DataRow(BitColor.Tertiary, "bit-csl-ter")]
    [DataRow(BitColor.Info, "bit-csl-inf")]
    [DataRow(BitColor.Success, "bit-csl-suc")]
    [DataRow(BitColor.Warning, "bit-csl-wrn")]
    [DataRow(BitColor.SevereWarning, "bit-csl-swr")]
    [DataRow(BitColor.Error, "bit-csl-err")]
    [DataRow(BitColor.PrimaryBackground, "bit-csl-pbg")]
    [DataRow(BitColor.SecondaryBackground, "bit-csl-sbg")]
    [DataRow(BitColor.TertiaryBackground, "bit-csl-tbg")]
    [DataRow(BitColor.PrimaryForeground, "bit-csl-pfg")]
    [DataRow(BitColor.SecondaryForeground, "bit-csl-sfg")]
    [DataRow(BitColor.TertiaryForeground, "bit-csl-tfg")]
    [DataRow(BitColor.PrimaryBorder, "bit-csl-pbr")]
    [DataRow(BitColor.SecondaryBorder, "bit-csl-sbr")]
    [DataRow(BitColor.TertiaryBorder, "bit-csl-tbr")]
    public void BitCarouselShouldRespectColor(BitColor color, string expectedClass)
    {
        var component = RenderComponent<BitCarousel>(parameters =>
        {
            parameters.Add(p => p.Color, color);
        });

        var root = component.Find(".bit-csl");
        Assert.IsTrue(root.ClassList.Contains(expectedClass));
    }

    [TestMethod]
    [DataRow(BitSize.Small, "bit-csl-sm")]
    [DataRow(BitSize.Medium, "bit-csl-md")]
    [DataRow(BitSize.Large, "bit-csl-lg")]
    public void BitCarouselShouldRespectSize(BitSize size, string expectedClass)
    {
        var component = RenderComponent<BitCarousel>(parameters =>
        {
            parameters.Add(p => p.Size, size);
        });

        var root = component.Find(".bit-csl");
        Assert.IsTrue(root.ClassList.Contains(expectedClass));
    }

    [TestMethod]
    public void BitCarouselShouldRespectVertical()
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.Vertical, true);
        });

        var root = component.Find(".bit-csl");
        Assert.IsTrue(root.ClassList.Contains("bit-csl-vrt"));
    }

    [TestMethod]
    public void BitCarouselShouldRespectGap()
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.Gap, "1rem");
        });

        var root = component.Find(".bit-csl");
        StringAssert.Contains(root.GetAttribute("style"), "--bit-csl-gap:1rem");
    }

    [TestMethod]
    public void BitCarouselShouldRespectNoKeyboard()
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.NoKeyboard, true);
        });

        var root = component.Find(".bit-csl");
        Assert.IsFalse(root.HasAttribute("tabindex"));
    }

    [TestMethod]
    public void BitCarouselShouldRespectNoDrag()
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.NoDrag, true);
        });

        var container = component.Find(".bit-csl-cnt");
        Assert.IsTrue(container.ClassList.Contains("bit-csl-ndr"));
    }

    [TestMethod]
    public void BitCarouselShouldRespectDisabledFalse()
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.Disabled, true);
        });

        var root = component.Find(".bit-csl");
        Assert.IsTrue(root.ClassList.Contains("bit-dis"));
        Assert.IsFalse(root.HasAttribute("tabindex"));

        Assert.IsTrue(component.Find(".bit-csl-nbt").HasAttribute("disabled"));
        Assert.IsTrue(component.Find(".bit-csl-pbt").HasAttribute("disabled"));
    }

    [TestMethod]
    public void BitCarouselShouldRenderPlayPauseButtonAndToggle()
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.AutoPlay, true);
            parameters.Add(p => p.ShowPlayPause, true);
        });

        component.WaitForAssertion(() => Assert.AreEqual(1, component.FindAll(".bit-csl-ppb").Count));

        var button = component.Find(".bit-csl-ppb");
        Assert.AreEqual("Stop automatic slide show", button.GetAttribute("aria-label"));

        button.Click();

        component.WaitForAssertion(() =>
        {
            Assert.AreEqual("Start automatic slide show", component.Find(".bit-csl-ppb").GetAttribute("aria-label"));
        });

        Assert.IsTrue(component.Instance.Carousel.IsPaused);

        component.Find(".bit-csl-ppb").Click();

        component.WaitForAssertion(() =>
        {
            Assert.AreEqual("Stop automatic slide show", component.Find(".bit-csl-ppb").GetAttribute("aria-label"));
        });

        Assert.IsFalse(component.Instance.Carousel.IsPaused);
    }

    [TestMethod]
    public void BitCarouselShouldNotRenderPlayPauseButtonWithoutAutoPlay()
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.ShowPlayPause, true);
        });

        component.WaitForAssertion(() => Assert.AreEqual(3, component.FindAll(".bit-csl-dot").Count));

        Assert.AreEqual(0, component.FindAll(".bit-csl-ppb").Count);
    }

    [TestMethod]
    public async Task BitCarouselShouldNavigateWithPublicApi()
    {
        var changedPage = -1;

        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.OnChange, (int page) => changedPage = page);
        });

        component.WaitForAssertion(() => Assert.AreEqual(3, component.FindAll(".bit-csl-dot").Count));

        var carousel = component.Instance.Carousel;

        Assert.AreEqual(0, carousel.CurrentPage);
        Assert.AreEqual(3, carousel.ItemsCount);
        Assert.AreEqual(3, carousel.PagesCount);

        await component.InvokeAsync(carousel.GoNext);

        component.WaitForAssertion(() =>
        {
            Assert.AreEqual(1, carousel.CurrentPage);
            Assert.AreEqual(1, changedPage);
        });

        await component.InvokeAsync(carousel.GoPrev);

        component.WaitForAssertion(() =>
        {
            Assert.AreEqual(0, carousel.CurrentPage);
            Assert.AreEqual(0, changedPage);
        });

        await component.InvokeAsync(() => carousel.GoTo(3));

        component.WaitForAssertion(() =>
        {
            Assert.AreEqual(2, carousel.CurrentPage);
            Assert.AreEqual(2, changedPage);
        });
    }

    [TestMethod]
    public async Task BitCarouselShouldNotNavigatePastEndsWithoutInfiniteScrolling()
    {
        var component = RenderComponent<BitCarouselTest>();

        component.WaitForAssertion(() => Assert.AreEqual(3, component.FindAll(".bit-csl-dot").Count));

        var carousel = component.Instance.Carousel;

        await component.InvokeAsync(carousel.GoPrev);

        Assert.AreEqual(0, carousel.CurrentPage);

        await component.InvokeAsync(carousel.GoNext);
        await component.InvokeAsync(carousel.GoNext);
        await component.InvokeAsync(carousel.GoNext);
        await component.InvokeAsync(carousel.GoNext);

        component.WaitForAssertion(() => Assert.AreEqual(2, carousel.CurrentPage));
    }

    [TestMethod]
    public async Task BitCarouselShouldWrapAroundWithInfiniteScrolling()
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.InfiniteScrolling, true);
        });

        component.WaitForAssertion(() => Assert.AreEqual(3, component.FindAll(".bit-csl-dot").Count));

        var carousel = component.Instance.Carousel;

        await component.InvokeAsync(carousel.GoPrev);

        component.WaitForAssertion(() => Assert.AreEqual(2, carousel.CurrentPage));

        await component.InvokeAsync(carousel.GoNext);

        component.WaitForAssertion(() => Assert.AreEqual(0, carousel.CurrentPage));
    }

    [TestMethod]
    public void BitCarouselShouldNavigateWithDots()
    {
        var component = RenderComponent<BitCarouselTest>();

        component.WaitForAssertion(() => Assert.AreEqual(3, component.FindAll(".bit-csl-dot").Count));

        component.FindAll(".bit-csl-dot")[2].Click();

        component.WaitForAssertion(() =>
        {
            Assert.AreEqual(2, component.Instance.Carousel.CurrentPage);

            var dots = component.FindAll(".bit-csl-dot");
            Assert.IsFalse(dots[0].ClassList.Contains("bit-csl-cud"));
            Assert.IsTrue(dots[2].ClassList.Contains("bit-csl-cud"));
        });
    }

    [TestMethod,
        DataRow(null, null),
        DataRow(BitPlacement.Bottom, null),
        DataRow(BitPlacement.Top, "bit-csl-dtop"),
        DataRow(BitPlacement.Start, "bit-csl-dstr"),
        DataRow(BitPlacement.End, "bit-csl-dend"),
        DataRow(BitPlacement.Left, null),
        DataRow(BitPlacement.Center, null)
    ]
    public void BitCarouselShouldRespectDotsPlacement(BitPlacement? placement, string? expectedClass)
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.DotsPlacement, placement);
        });

        var classes = component.Find(".bit-csl").ClassList;

        foreach (var cls in new[] { "bit-csl-dtop", "bit-csl-dstr", "bit-csl-dend" })
        {
            Assert.AreEqual(cls == expectedClass, classes.Contains(cls), cls);
        }
    }

    [TestMethod]
    public void BitCarouselShouldMakeTheDotsASingleTabStop()
    {
        var component = RenderComponent<BitCarouselTest>();

        component.WaitForAssertion(() => Assert.AreEqual(3, component.FindAll(".bit-csl-dot").Count));

        var dots = component.FindAll(".bit-csl-dot");
        Assert.AreEqual("0", dots[0].GetAttribute("tabindex"));
        Assert.AreEqual("-1", dots[1].GetAttribute("tabindex"));
        Assert.AreEqual("-1", dots[2].GetAttribute("tabindex"));

        dots[2].Click();

        component.WaitForAssertion(() =>
        {
            var current = component.FindAll(".bit-csl-dot");
            Assert.AreEqual("-1", current[0].GetAttribute("tabindex"));
            Assert.AreEqual("0", current[2].GetAttribute("tabindex"));
        });
    }

    [TestMethod]
    public void BitCarouselShouldKeepEveryDotTabbableWithoutKeyboardNavigation()
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.NoKeyboard, true);
        });

        component.WaitForAssertion(() => Assert.AreEqual(3, component.FindAll(".bit-csl-dot").Count));

        foreach (var dot in component.FindAll(".bit-csl-dot"))
        {
            Assert.IsFalse(dot.HasAttribute("tabindex"));
        }
    }

    [TestMethod]
    public async Task BitCarouselShouldMoveTheFocusToTheNewDotOnKeyboardNavigation()
    {
        var component = RenderComponent<BitCarouselTest>();

        component.WaitForAssertion(() => Assert.AreEqual(3, component.FindAll(".bit-csl-dot").Count));

        // the key was pressed on a dot
        await PressKey(component, "ArrowRight", "dot");

        component.WaitForAssertion(() => Assert.AreEqual(1, component.Instance.Carousel.CurrentPage));

        // the focus is moved once the render of the move has landed, after the last render there is to wait for
        Assert.IsTrue(System.Threading.SpinWait.SpinUntil(() => FocusCalls() == 1, 1000));
    }

    [TestMethod]
    public async Task BitCarouselShouldNotMoveTheFocusToADotThatIsNotRendered()
    {
        var component = RenderComponent<BitCarouselTest>();

        component.WaitForAssertion(() => Assert.AreEqual(3, component.FindAll(".bit-csl-dot").Count));

        // the dot that held the focus went away (HideDots) before the key was handled
        component.Render(parameters => parameters.Add(p => p.HideDots, true));

        await PressKey(component, "ArrowRight", "dot");

        component.WaitForAssertion(() => Assert.AreEqual(1, component.Instance.Carousel.CurrentPage));

        Assert.IsFalse(System.Threading.SpinWait.SpinUntil(() => FocusCalls() > 0, 300));
    }

    [TestMethod]
    public async Task BitCarouselShouldNotMoveTheFocusOnKeyboardNavigationFromTheRoot()
    {
        var component = RenderComponent<BitCarouselTest>();

        component.WaitForAssertion(() => Assert.AreEqual(3, component.FindAll(".bit-csl-dot").Count));

        await PressKey(component, "ArrowRight");

        component.WaitForAssertion(() => Assert.AreEqual(1, component.Instance.Carousel.CurrentPage));

        Assert.IsFalse(System.Threading.SpinWait.SpinUntil(() => FocusCalls() > 0, 300));
    }

    [TestMethod]
    public async Task BitCarouselShouldTakeTheFocusOverWhenAKeyMovesTheFocusedSlideAway()
    {
        var component = RenderComponent<BitCarouselTest>();

        component.WaitForAssertion(() => Assert.AreEqual(3, component.FindAll(".bit-csl-dot").Count));

        // a control inside the first slide holds the focus when the carousel is moved past that slide
        var slide = component.FindAll(".bit-crsi")[0];

        Assert.AreEqual("slide", slide.GetAttribute("data-bit-key-origin"));

        await PressKey(component, "ArrowRight", "slide", slide.Id);

        component.WaitForAssertion(() =>
        {
            Assert.AreEqual(1, component.Instance.Carousel.CurrentPage);
            Assert.AreEqual("true", component.FindAll(".bit-crsi")[0].GetAttribute("aria-hidden"));
        });

        Assert.IsTrue(System.Threading.SpinWait.SpinUntil(() => FocusCalls() == 1, 1000));
    }

    [TestMethod]
    public async Task BitCarouselShouldHandTheFocusOverWhenAKeyHidesTheFocusedButton()
    {
        var component = RenderComponent<BitCarouselTest>();

        component.WaitForAssertion(() => Assert.AreEqual(3, component.FindAll(".bit-csl-dot").Count));

        // the next button sits at the right edge of a left-to-right carousel, and hides itself on the last page
        await PressKey(component, "End", "next");

        component.WaitForAssertion(() =>
        {
            Assert.AreEqual(2, component.Instance.Carousel.CurrentPage);
            Assert.Contains("display:none", component.Find(".bit-csl-nbt").GetAttribute("style") ?? "");
        });

        Assert.IsTrue(System.Threading.SpinWait.SpinUntil(() => FocusCalls() == 1, 1000));
        Assert.AreEqual(ButtonReferenceId(component, "_prevButtonRef"), FocusedReferenceId(0));
    }

    // The buttons swap edges in a right-to-left carousel, but the one a key hides is still the one it moved towards,
    // and the focus it held still goes to the other one: the next button, now at the left edge, hands it to the previous
    // one at the right edge, and the other way around.
    [TestMethod]
    public async Task BitCarouselShouldHandTheFocusOverWhenAKeyHidesTheFocusedButtonInRtl()
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.Dir, BitDir.Rtl);
        });

        component.WaitForAssertion(() => Assert.AreEqual(3, component.FindAll(".bit-csl-dot").Count));

        await PressKey(component, "End", "next");

        component.WaitForAssertion(() =>
        {
            Assert.AreEqual(2, component.Instance.Carousel.CurrentPage);
            Assert.Contains("display:none", component.Find(".bit-csl-nbt").GetAttribute("style") ?? "");
            Assert.DoesNotContain("display:none", component.Find(".bit-csl-pbt").GetAttribute("style") ?? "");
        });

        Assert.IsTrue(System.Threading.SpinWait.SpinUntil(() => FocusCalls() == 1, 1000));
        Assert.AreEqual(ButtonReferenceId(component, "_prevButtonRef"), FocusedReferenceId(0));

        await PressKey(component, "Home", "prev");

        component.WaitForAssertion(() =>
        {
            Assert.AreEqual(0, component.Instance.Carousel.CurrentPage);
            Assert.Contains("display:none", component.Find(".bit-csl-pbt").GetAttribute("style") ?? "");
        });

        Assert.IsTrue(System.Threading.SpinWait.SpinUntil(() => FocusCalls() == 2, 1000));
        Assert.AreEqual(ButtonReferenceId(component, "_nextButtonRef"), FocusedReferenceId(1));
    }

    [TestMethod]
    public void BitCarouselShouldMarkOffscreenItemsHidden()
    {
        var component = RenderComponent<BitCarouselTest>();

        component.WaitForAssertion(() =>
        {
            var items = component.FindAll(".bit-crsi");

            Assert.IsNull(items[0].GetAttribute("aria-hidden"));
            Assert.AreEqual("true", items[1].GetAttribute("aria-hidden"));
            Assert.AreEqual("true", items[2].GetAttribute("aria-hidden"));
        });
    }

    [TestMethod]
    public void BitCarouselShouldRespectDefaultPage()
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.DefaultPage, 2);
        });

        component.WaitForAssertion(() => Assert.AreEqual(1, component.Instance.Carousel.CurrentPage));
    }

    [TestMethod]
    public void BitCarouselShouldStartOnTheBoundSelectedPage()
    {
        var component = RenderComponent<BitCarouselBindingTest>(parameters =>
        {
            parameters.Add(p => p.Page, 2);
        });

        component.WaitForAssertion(() => Assert.AreEqual(1, component.Instance.Carousel.CurrentPage));
        Assert.AreEqual(2, component.Instance.Page);
    }

    [TestMethod]
    public void BitCarouselShouldWriteTheStartPageBackToAnUnsetSelectedPage()
    {
        var component = RenderComponent<BitCarouselBindingTest>();

        component.WaitForAssertion(() => Assert.AreEqual(1, component.Instance.Page));
        Assert.AreEqual(0, component.Instance.Carousel.CurrentPage);
    }

    [TestMethod]
    public void BitCarouselShouldNavigateWhenTheSelectedPageChanges()
    {
        var component = RenderComponent<BitCarouselBindingTest>();

        component.WaitForAssertion(() => Assert.AreEqual(1, component.Instance.Page));

        component.Render(parameters => parameters.Add(p => p.Page, 3));

        component.WaitForAssertion(() => Assert.AreEqual(2, component.Instance.Carousel.CurrentPage));
        Assert.AreEqual(3, component.Instance.Page);
    }

    [TestMethod]
    public async Task BitCarouselShouldWriteEveryMoveBackToTheSelectedPage()
    {
        var component = RenderComponent<BitCarouselBindingTest>();

        component.WaitForAssertion(() => Assert.AreEqual(1, component.Instance.Page));

        await component.InvokeAsync(component.Instance.Carousel.GoNext);

        component.WaitForAssertion(() => Assert.AreEqual(2, component.Instance.Page));
        Assert.AreEqual(1, component.Instance.Carousel.CurrentPage);
    }

    [TestMethod]
    public void BitCarouselShouldClampAnOutOfRangeSelectedPageAndWriteItBack()
    {
        var component = RenderComponent<BitCarouselBindingTest>();

        component.WaitForAssertion(() => Assert.AreEqual(1, component.Instance.Page));

        component.Render(parameters => parameters.Add(p => p.Page, 99));

        component.WaitForAssertion(() => Assert.AreEqual(2, component.Instance.Carousel.CurrentPage));
        component.WaitForAssertion(() => Assert.AreEqual(3, component.Instance.Page));
    }

    [TestMethod]
    public void BitCarouselShouldNotSnapBackAOneWaySelectedPage()
    {
        var component = RenderComponent<BitCarousel>(parameters =>
        {
            parameters.Add(p => p.SelectedPage, 2);
            parameters.AddChildContent<BitCarouselItem>();
            parameters.AddChildContent<BitCarouselItem>();
            parameters.AddChildContent<BitCarouselItem>();
        });

        component.WaitForAssertion(() => Assert.AreEqual(1, component.Instance.CurrentPage));

        component.InvokeAsync(component.Instance.GoNext);
        component.WaitForAssertion(() => Assert.AreEqual(2, component.Instance.CurrentPage));

        // The parent hands the same one-way value in again; the carousel stays where it was moved to.
        component.Render(parameters => parameters.Add(p => p.SelectedPage, 2));

        Assert.AreEqual(2, component.Instance.CurrentPage);
    }

    [TestMethod]
    public void BitCarouselShouldRespectClassesAndStyles()
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.Classes, new BitCarouselClassStyles
            {
                Root = "custom-root",
                Container = "custom-container",
                Item = "custom-item",
                Dots = "custom-dot",
                CurrentDot = "custom-current-dot"
            });
            parameters.Add(p => p.Styles, new BitCarouselClassStyles
            {
                Root = "margin: 1px;",
                Container = "padding: 1px;"
            });
        });

        var root = component.Find(".bit-csl");
        Assert.IsTrue(root.ClassList.Contains("custom-root"));
        StringAssert.Contains(root.GetAttribute("style"), "margin: 1px;");

        var container = component.Find(".bit-csl-cnt");
        Assert.IsTrue(container.ClassList.Contains("custom-container"));
        StringAssert.Contains(container.GetAttribute("style"), "padding: 1px;");

        var item = component.Find(".bit-crsi");
        Assert.IsTrue(item.ClassList.Contains("custom-item"));

        component.WaitForAssertion(() =>
        {
            var dots = component.FindAll(".bit-csl-dot");
            Assert.IsTrue(dots[0].ClassList.Contains("custom-dot"));
            Assert.IsTrue(dots[0].ClassList.Contains("custom-current-dot"));
            Assert.IsFalse(dots[1].ClassList.Contains("custom-current-dot"));
        });
    }

    [TestMethod]
    public void BitCarouselShouldRespectRtl()
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.Dir, BitDir.Rtl);
        });

        var root = component.Find(".bit-csl");
        Assert.AreEqual("rtl", root.GetAttribute("dir"));
        Assert.IsTrue(root.ClassList.Contains("bit-rtl"));

        var container = component.Find(".bit-csl-cnt");
        StringAssert.Contains(container.GetAttribute("style"), "direction:rtl");
    }

    [TestMethod]
    public async Task BitCarouselShouldStopAutoPlayOnInteraction()
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.AutoPlay, true);
            parameters.Add(p => p.StopOnInteraction, true);
            parameters.Add(p => p.InfiniteScrolling, true);
        });

        component.WaitForAssertion(() => Assert.AreEqual(3, component.FindAll(".bit-csl-dot").Count));

        var nextButton = component.Find(".bit-csl-nbt");
        await nextButton.ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());

        component.WaitForAssertion(() => Assert.IsTrue(component.Instance.Carousel.IsPaused));
    }

    [TestMethod]
    public void BitCarouselShouldClampVisibleAndScrollCounts()
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.ItemsCount, 2);
            parameters.Add(p => p.VisibleItemsCount, 5);
            parameters.Add(p => p.ScrollItemsCount, 9);
        });

        // 2 items shown at once (clamped from 5) leaves a single page.
        component.WaitForAssertion(() => Assert.AreEqual(1, component.Instance.Carousel.PagesCount));
    }

    [TestMethod]
    public async Task BitCarouselShouldNavigateWithKeyboard()
    {
        var component = RenderComponent<BitCarouselTest>();

        component.WaitForAssertion(() => Assert.AreEqual(3, component.FindAll(".bit-csl-dot").Count));

        var carousel = component.Instance.Carousel;

        await PressKey(component, "ArrowRight");
        component.WaitForAssertion(() => Assert.AreEqual(1, carousel.CurrentPage));

        await PressKey(component, "ArrowLeft");
        component.WaitForAssertion(() => Assert.AreEqual(0, carousel.CurrentPage));

        await PressKey(component, "End");
        component.WaitForAssertion(() => Assert.AreEqual(2, carousel.CurrentPage));

        await PressKey(component, "Home");
        component.WaitForAssertion(() => Assert.AreEqual(0, carousel.CurrentPage));
    }

    [TestMethod]
    public async Task BitCarouselShouldFlipKeyboardNavigationInRtl()
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.Dir, BitDir.Rtl);
        });

        component.WaitForAssertion(() => Assert.AreEqual(3, component.FindAll(".bit-csl-dot").Count));

        var carousel = component.Instance.Carousel;

        // In a right-to-left carousel the next slide sits on the left, so ArrowLeft moves forwards.
        await PressKey(component, "ArrowLeft");
        component.WaitForAssertion(() => Assert.AreEqual(1, carousel.CurrentPage));

        await PressKey(component, "ArrowRight");
        component.WaitForAssertion(() => Assert.AreEqual(0, carousel.CurrentPage));
    }

    [TestMethod,
        DataRow(null),
        DataRow(BitDir.Auto)
    ]
    public async Task BitCarouselShouldFlipKeyboardNavigationInAResolvedRtl(BitDir? dir)
    {
        Context.JSInterop.Setup<bool>("BitBlazorUI.Utils.isRtl", _ => true).SetResult(true);
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.Dir, dir);
        });

        component.WaitForAssertion(() => Assert.AreEqual(3, component.FindAll(".bit-csl-dot").Count));
        component.WaitForAssertion(() => Assert.IsTrue(component.Find(".bit-csl").ClassList.Contains("bit-csl-rtl")));

        var carousel = component.Instance.Carousel;

        await PressKey(component, "ArrowLeft");
        component.WaitForAssertion(() => Assert.AreEqual(1, carousel.CurrentPage));

        await PressKey(component, "ArrowRight");
        component.WaitForAssertion(() => Assert.AreEqual(0, carousel.CurrentPage));
    }

    [TestMethod]
    public async Task BitCarouselShouldNavigateWithKeyboardVertically()
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.Vertical, true);
        });

        component.WaitForAssertion(() => Assert.AreEqual(3, component.FindAll(".bit-csl-dot").Count));

        var carousel = component.Instance.Carousel;

        await PressKey(component, "ArrowDown");
        component.WaitForAssertion(() => Assert.AreEqual(1, carousel.CurrentPage));

        await PressKey(component, "ArrowUp");
        component.WaitForAssertion(() => Assert.AreEqual(0, carousel.CurrentPage));
    }

    [TestMethod]
    public void BitCarouselShouldRegisterTheNavigationKeysOfItsAxis()
    {
        // The browser takes the keys (unmodified, and not consumed by a control inside a slide) and hands
        // them over, so what it is handed decides both what is suppressed and what moves the carousel.
        string[] RegisteredKeys() => (string[])Context.JSInterop.Invocations
                                                      .Last(i => i.Identifier == "BitBlazorUI.Utils.registerNavigationKeys")
                                                      .Arguments[1]!;

        var component = RenderComponent<BitCarouselTest>();

        component.WaitForAssertion(() => CollectionAssert.AreEqual(new[] { "ArrowLeft", "ArrowRight", "Home", "End" }, RegisteredKeys()));

        component.Render(parameters => parameters.Add(p => p.Vertical, true));

        component.WaitForAssertion(() => CollectionAssert.AreEqual(new[] { "ArrowUp", "ArrowDown", "Home", "End" }, RegisteredKeys()));

        component.Render(parameters => parameters.Add(p => p.NoKeyboard, true));

        component.WaitForAssertion(() => Assert.AreEqual(0, RegisteredKeys().Length));
    }

    [TestMethod]
    public void BitCarouselShouldNavigateWithWheel()
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.Wheel, true);
        });

        component.WaitForAssertion(() => Assert.AreEqual(3, component.FindAll(".bit-csl-dot").Count));

        var container = component.Find(".bit-csl-cnt");
        var carousel = component.Instance.Carousel;

        container.Wheel(new Microsoft.AspNetCore.Components.Web.WheelEventArgs { DeltaY = 100 });

        component.WaitForAssertion(() => Assert.AreEqual(1, carousel.CurrentPage));
    }

    [TestMethod]
    public void BitCarouselShouldIgnoreWheelWhenWheelNotEnabled()
    {
        var component = RenderComponent<BitCarouselTest>();

        component.WaitForAssertion(() => Assert.AreEqual(3, component.FindAll(".bit-csl-dot").Count));

        var container = component.Find(".bit-csl-cnt");

        // Not even listened to, so a page scrolled over the carousel sends nothing to .NET.
        Assert.ThrowsExactly<MissingEventHandlerException>(() => container.Wheel(new Microsoft.AspNetCore.Components.Web.WheelEventArgs { DeltaY = 100 }));

        Assert.AreEqual(0, component.Instance.Carousel.CurrentPage);
    }

    [TestMethod]
    public void BitCarouselShouldClampDefaultPageToLastPage()
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.DefaultPage, 99);
        });

        component.WaitForAssertion(() => Assert.AreEqual(2, component.Instance.Carousel.CurrentPage));
    }

    [TestMethod]
    public async Task BitCarouselShouldKeepLastPageFullWithUnevenItems()
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.ItemsCount, 5);
            parameters.Add(p => p.VisibleItemsCount, 2);
            parameters.Add(p => p.ScrollItemsCount, 2);
        });

        component.WaitForAssertion(() => Assert.AreEqual(3, component.Instance.Carousel.PagesCount));

        var carousel = component.Instance.Carousel;

        await component.InvokeAsync(carousel.GoNext);
        component.WaitForAssertion(() => Assert.AreEqual(1, carousel.CurrentPage));

        // The last move only advances by one item (instead of two), so the last page holds the last
        // two items instead of the last item and a blank space.
        await component.InvokeAsync(carousel.GoNext);
        component.WaitForAssertion(() => Assert.AreEqual(2, carousel.CurrentPage));

        await component.InvokeAsync(carousel.GoNext);
        component.WaitForAssertion(() => Assert.AreEqual(2, carousel.CurrentPage));
    }

    [TestMethod]
    public async Task BitCarouselShouldWrapPartialLastPageWithInfiniteScrolling()
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.ItemsCount, 5);
            parameters.Add(p => p.VisibleItemsCount, 2);
            parameters.Add(p => p.InfiniteScrolling, true);
        });

        // An infinite carousel that moves by one item has a page (and a dot) per item.
        component.WaitForAssertion(() => Assert.AreEqual(5, component.Instance.Carousel.PagesCount));

        var carousel = component.Instance.Carousel;

        // The last page starts on the last item, so its second slot borrows the first item of the carousel.
        await component.InvokeAsync(() => carousel.GoTo(5));

        component.WaitForAssertion(() =>
        {
            Assert.AreEqual(4, carousel.CurrentPage);

            var items = component.FindAll(".bit-crsi");
            Assert.IsNull(items[4].GetAttribute("aria-hidden"));
            Assert.IsNull(items[0].GetAttribute("aria-hidden"));
        });

        await component.InvokeAsync(() => carousel.GoTo(1));

        component.WaitForAssertion(() => Assert.AreEqual(0, carousel.CurrentPage));
    }

    [TestMethod]
    public void BitCarouselShouldAutoPlayAdvancePages()
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.AutoPlay, true);
            parameters.Add(p => p.AutoPlayInterval, 50d);
        });

        var carousel = component.Instance.Carousel;

        component.WaitForAssertion(() => Assert.IsTrue(carousel.CurrentPage > 0), TimeSpan.FromSeconds(5));
    }

    [TestMethod]
    public void BitCarouselShouldAutoPlayBackwardsWithAutoPlayReverse()
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.AutoPlay, true);
            parameters.Add(p => p.AutoPlayReverse, true);
            parameters.Add(p => p.AutoPlayInterval, 50d);
            parameters.Add(p => p.InfiniteScrolling, true);
        });

        var carousel = component.Instance.Carousel;

        // Playing backwards from the first page of an infinite carousel wraps around to the last one.
        component.WaitForAssertion(() => Assert.AreEqual(2, carousel.CurrentPage), TimeSpan.FromSeconds(5));
    }

    [TestMethod]
    public void BitCarouselShouldStopAutoPlayOnLastSlide()
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.AutoPlay, true);
            parameters.Add(p => p.StopOnLastSlide, true);
            parameters.Add(p => p.AutoPlayInterval, 50d);
        });

        var carousel = component.Instance.Carousel;

        component.WaitForAssertion(() => Assert.AreEqual(2, carousel.CurrentPage), TimeSpan.FromSeconds(5));

        component.WaitForAssertion(() => Assert.IsTrue(carousel.IsPaused), TimeSpan.FromSeconds(5));

        Assert.IsFalse(carousel.IsPlaying);
        Assert.AreEqual(2, carousel.CurrentPage);
    }

    [TestMethod]
    public async Task BitCarouselShouldNotAutoPlayWhilePaused()
    {
        // The timer starts with the first render, so it is only made quick once the carousel is paused: a quick one
        // could tick - and start a move that lands after the pause - before the pause is reached on a loaded machine.
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.AutoPlay, true);
            parameters.Add(p => p.AutoPlayInterval, 5000d);
        });

        var carousel = component.Instance.Carousel;

        await component.InvokeAsync(carousel.Pause);

        component.Render(parameters => parameters.Add(p => p.AutoPlayInterval, 50d));

        Assert.IsFalse(carousel.IsPlaying);

        // A few intervals worth of quiet proves the timer is not ticking behind the paused state.
        await Task.Delay(250);

        Assert.AreEqual(0, carousel.CurrentPage);
    }

    [TestMethod]
    public async Task BitCarouselShouldSurviveOnChangeThrowingDuringAutoPlay()
    {
        // The timer elapses on a thread pool thread, so an exception the navigation lets through used
        // to escape the async void handler and take the whole process (this test host included) down.
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.AutoPlay, true);
            parameters.Add(p => p.AutoPlayInterval, 50d);
            parameters.Add(p => p.InfiniteScrolling, true);
            parameters.Add(p => p.OnChange, (int _) => throw new InvalidOperationException("boom"));
        });

        var carousel = component.Instance.Carousel;

        // The instance is polled directly (instead of through WaitForAssertion) because the thrown
        // exception ends up at the renderer, which rethrows it from the render-tree helpers.
        for (var i = 0; i < 100 && carousel.CurrentPage == 0; i++)
        {
            await Task.Delay(50);
        }

        Assert.IsTrue(carousel.CurrentPage > 0);

        // The test (and the test host) surviving a few more failing ticks is the actual assertion here.
        await Task.Delay(250);
    }

    [TestMethod]
    public async Task BitCarouselShouldHandleEmptyCarouselSafely()
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.ItemsCount, 0);
            parameters.Add(p => p.AutoPlay, true);
            parameters.Add(p => p.AutoPlayInterval, 50d);
        });

        var carousel = component.Instance.Carousel;

        Assert.AreEqual(0, carousel.ItemsCount);
        Assert.AreEqual(0, carousel.PagesCount);
        Assert.IsFalse(carousel.IsPlaying);

        await component.InvokeAsync(carousel.GoNext);
        await component.InvokeAsync(carousel.GoPrev);
        await component.InvokeAsync(() => carousel.GoTo(2));

        // A few intervals worth of quiet proves the timer never starts against an empty carousel.
        await Task.Delay(250);

        Assert.AreEqual(0, carousel.CurrentPage);
    }

    [TestMethod]
    public async Task BitCarouselShouldDropNavigationStartedMidMove()
    {
        var component = RenderComponent<BitCarouselTest>();

        component.WaitForAssertion(() => Assert.AreEqual(3, component.FindAll(".bit-csl-dot").Count));

        var carousel = component.Instance.Carousel;
        var release = HoldBoundingClientRect();

        // The second move starts while the first one still waits for the browser to have laid its starting frame out, so
        // it is dropped rather than applied on top of the half-applied state of the first one.
        Task moves = Task.CompletedTask;
        await component.InvokeAsync(() => { moves = Task.WhenAll(carousel.GoNext(), carousel.GoNext()); });

        Assert.IsFalse(moves.IsCompleted);
        Assert.AreEqual(0, carousel.CurrentPage);

        release();
        await moves;

        component.WaitForAssertion(() => Assert.AreEqual(1, carousel.CurrentPage));
    }

    // In a browser on WebAssembly the layout is read by a synchronous call, as every call of this test context is, so
    // nothing but the wait for the render lets the incoming slide be drawn where it starts from.
    [TestMethod]
    public void BitCarouselShouldDrawTheIncomingSlideOutsideTheViewBeforeItMoves()
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.ItemsCount, 4);
            parameters.Add(p => p.InfiniteScrolling, true);
        });
        component.WaitForAssertion(() => Assert.AreEqual(4, component.FindAll(".bit-csl-dot").Count));

        var last = component.FindComponents<BitCarouselItem>()[^1];
        var styles = new List<string>();
        last.OnMarkupUpdated += (_, _) => styles.Add(last.Find(".bit-crsi").GetAttribute("style") ?? string.Empty);

        // The slide before the first one of an endless carousel is its last one, which sits at the far end until then.
        component.Find(".bit-csl-pbt").Click();
        component.WaitForAssertion(() => Assert.AreEqual(3, component.Instance.Carousel.CurrentPage));

        Assert.IsTrue(styles.Count >= 2, string.Join(" | ", styles));
        StringAssert.Contains(styles[0], "-100%");
        Assert.IsFalse(styles[0].Contains("transition"), styles[0]);
        StringAssert.Contains(styles[^1], "transition");
    }

    [TestMethod]
    public async Task BitCarouselShouldEndAMoveItIsDisposedInTheMiddleOf()
    {
        var component = RenderComponent<BitCarouselTest>();
        component.WaitForAssertion(() => Assert.AreEqual(3, component.FindAll(".bit-csl-dot").Count));
        var carousel = component.Instance.Carousel;
        HoldBoundingClientRect();

        // The first move takes the render it waits for; the disposal is asked for ahead of that render.
        Task move = Task.CompletedTask;
        await component.InvokeAsync(async () =>
        {
            move = carousel.GoNext();
            await carousel.DisposeAsync();
        });

        Assert.AreEqual(0, carousel.CurrentPage);
        Assert.IsFalse(move.IsFaulted);
    }

    [TestMethod]
    public async Task BitCarouselShouldMoveWhenItsReadOfTheLayoutIsCancelled()
    {
        var component = RenderComponent<BitCarouselTest>();
        component.WaitForAssertion(() => Assert.AreEqual(3, component.FindAll(".bit-csl-dot").Count));
        var carousel = component.Instance.Carousel;

        // The read is cancelled when the circuit goes away, or drops for a while, before it is answered.
        HoldBoundingClientRect(cancel: true)();

        await component.InvokeAsync(carousel.GoNext);

        Assert.AreEqual(1, carousel.CurrentPage);
    }

    [TestMethod]
    public async Task BitCarouselShouldNotMoveWhenItsReadOfTheLayoutIsCancelledWhileItIsDisposed()
    {
        var changes = 0;
        var component = RenderComponent<BitCarouselTest>(parameters => parameters.Add(p => p.OnChange, (int _) => changes++));
        component.WaitForAssertion(() => Assert.AreEqual(3, component.FindAll(".bit-csl-dot").Count));
        var carousel = component.Instance.Carousel;
        var cancel = HoldBoundingClientRect(cancel: true);
        var unregister = Context.JSInterop.SetupVoid("BitBlazorUI.Observers.unregisterResize", _ => true);

        Task move = Task.CompletedTask;
        await component.InvokeAsync(() => { move = carousel.GoNext(); });
        Assert.IsFalse(move.IsCompleted);

        // The disposal still waits for its own call when the read of the move is cancelled.
        Task disposal = Task.CompletedTask;
        await component.InvokeAsync(() => { disposal = carousel.DisposeAsync().AsTask(); });
        Assert.IsFalse(disposal.IsCompleted);

        cancel();
        await move;

        Assert.AreEqual(0, changes);
        Assert.AreEqual(0, carousel.CurrentPage);

        unregister.SetVoidResult();
        await disposal;
    }

    [TestMethod]
    public async Task BitCarouselShouldFinishItsDisposalWhenTheUnregisteringIsCancelled()
    {
        var component = RenderComponent<BitCarouselTest>();
        component.WaitForAssertion(() => Assert.AreEqual(3, component.FindAll(".bit-csl-dot").Count));
        var carousel = component.Instance.Carousel;
        var register = Context.JSInterop.Invocations.Single(i => i.Identifier == "BitBlazorUI.Observers.registerResize");
        var reference = (DotNetObjectReference<BitCarousel>)register.Arguments[2]!;
        var unregister = Context.JSInterop.SetupVoid("BitBlazorUI.Observers.unregisterResize", _ => true);
        unregister.SetCanceled();

        await component.InvokeAsync(async () => await carousel.DisposeAsync());

        Assert.HasCount(1, unregister.Invocations);
        Assert.ThrowsExactly<ObjectDisposedException>(() => _ = reference.Value);

        // Only a disposal that reached its end leaves nothing for another one to do.
        await component.InvokeAsync(async () => await carousel.DisposeAsync());

        Assert.HasCount(1, unregister.Invocations);
    }

    // Leaves the measurements asked for from now on unanswered until the returned action is called, which answers or
    // cancels them. The rect the script answers with is internal, so its handler is made through reflection.
    private Action HoldBoundingClientRect(bool cancel = false)
    {
        var rect = typeof(BitCarousel).Assembly.GetType("Bit.BlazorUI.BoundingClientRect")!;
        InvocationMatcher matcher = invocation => invocation.Identifier == "BitBlazorUI.Utils.getBoundingClientRect";
        var setup = typeof(BunitJSInteropSetupExtensions).GetMethods()
                                                         .Single(m => m.Name == nameof(BunitJSInteropSetupExtensions.Setup)
                                                                   && m.GetParameters() is [_, { ParameterType: var second }, _] && second == typeof(InvocationMatcher));
        var handler = setup.MakeGenericMethod(rect).Invoke(null, [Context.JSInterop, matcher, false])!;

        return cancel
            ? () => handler.GetType().GetMethod("SetCanceled")!.Invoke(handler, null)
            : () => handler.GetType().GetMethod("SetResult")!.Invoke(handler, [Activator.CreateInstance(rect)]);
    }

    [TestMethod]
    public async Task BitCarouselShouldClampStateWhenItemsRemoved()
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.AutoPlay, true);
            parameters.Add(p => p.AutoPlayInterval, 50d);
        });

        component.WaitForAssertion(() => Assert.AreEqual(3, component.FindAll(".bit-csl-dot").Count));

        var carousel = component.Instance.Carousel;

        await component.InvokeAsync(() => carousel.GoTo(3));

        component.WaitForAssertion(() => Assert.AreEqual(2, carousel.CurrentPage));

        component.Render(parameters => parameters.Add(p => p.ItemsCount, 1));

        component.WaitForAssertion(() =>
        {
            Assert.AreEqual(1, carousel.ItemsCount);
            Assert.AreEqual(1, carousel.PagesCount);
            Assert.AreEqual(0, carousel.CurrentPage);
        });

        // A single page has nowhere to rotate to, so losing the items also stops the auto play.
        Assert.IsFalse(carousel.IsPlaying);
    }

    [TestMethod]
    public async Task BitCarouselShouldKeepWrappedPageAcrossRefreshWithInfiniteScrolling()
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.ItemsCount, 5);
            parameters.Add(p => p.VisibleItemsCount, 2);
            parameters.Add(p => p.InfiniteScrolling, true);
        });

        component.WaitForAssertion(() => Assert.AreEqual(5, component.Instance.Carousel.PagesCount));

        var carousel = component.Instance.Carousel;

        // The last page holds the last item and the first one it borrowed from the other end.
        await component.InvokeAsync(() => carousel.GoTo(5));

        component.WaitForAssertion(() =>
        {
            var items = component.FindAll(".bit-crsi");
            Assert.IsNull(items[4].GetAttribute("aria-hidden"));
            Assert.IsNull(items[0].GetAttribute("aria-hidden"));
        });

        await component.InvokeAsync(carousel.Refresh);

        // A re-layout keeps the borrowed slide on the page instead of cutting it off.
        component.WaitForAssertion(() =>
        {
            Assert.AreEqual(4, carousel.CurrentPage);

            var items = component.FindAll(".bit-crsi");
            Assert.IsNull(items[4].GetAttribute("aria-hidden"));
            Assert.IsNull(items[0].GetAttribute("aria-hidden"));
            Assert.AreEqual("true", items[2].GetAttribute("aria-hidden"));
        });
    }

    [TestMethod]
    [DataRow(0d)]
    [DataRow(-100d)]
    [DataRow(double.MaxValue)]
    public void BitCarouselShouldSurviveUnusableAutoPlayInterval(double interval)
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.AutoPlay, true);
            parameters.Add(p => p.AutoPlayInterval, interval);
        });

        var carousel = component.Instance.Carousel;

        // The unusable interval is replaced instead of being handed to the timer (which throws on it),
        // so the auto play still comes up.
        component.WaitForAssertion(() => Assert.IsTrue(carousel.IsPlaying), TimeSpan.FromSeconds(5));
    }

    [TestMethod]
    public void BitCarouselShouldRenderControlsBeforeSlides()
    {
        var component = RenderComponent<BitCarouselTest>();

        // The carousel pattern of the ARIA authoring practices puts the controls before the content
        // they control, so the next/prev buttons have to come before the slides in the DOM. Between
        // the two buttons, the one at the start of the reading order comes first, so tabbing through
        // the carousel does not run backwards over it: the previous button sits at the left edge of a
        // left-to-right carousel and is therefore the one reached first.
        var container = component.Find(".bit-csl-cnt");

        Assert.IsTrue(container.Children[0].ClassList.Contains("bit-csl-pbt"));
        Assert.IsTrue(container.Children[1].ClassList.Contains("bit-csl-nbt"));
        Assert.IsTrue(container.Children[2].ClassList.Contains("bit-crsi"));

        Assert.AreEqual("false", container.GetAttribute("aria-atomic"));
    }

    [TestMethod]
    public void BitCarouselShouldRenderControlsInReadingOrderInRtl()
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.Dir, BitDir.Rtl);
        });

        // The buttons swap edges in right-to-left, which is read the other way around, so the previous
        // button, now at the right edge, is still at the start of the reading order and still comes first.
        var container = component.Find(".bit-csl-cnt");

        Assert.IsTrue(container.Children[0].ClassList.Contains("bit-csl-pbt"));
        Assert.IsTrue(container.Children[1].ClassList.Contains("bit-csl-nbt"));
        Assert.IsTrue(container.Children[2].ClassList.Contains("bit-crsi"));
    }

    [TestMethod,
        DataRow(null),
        DataRow(BitDir.Auto)
    ]
    public void BitCarouselShouldRenderControlsInReadingOrderInAResolvedRtl(BitDir? dir)
    {
        Context.JSInterop.Setup<bool>("BitBlazorUI.Utils.isRtl", _ => true).SetResult(true);
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.Dir, dir);
        });

        component.WaitForAssertion(() => Assert.IsTrue(component.Find(".bit-csl").ClassList.Contains("bit-csl-rtl")));
        Assert.IsTrue(component.Find(".bit-csl-cnt").Children[0].ClassList.Contains("bit-csl-pbt"));
        Assert.IsTrue(component.Find(".bit-csl-cnt").Children[1].ClassList.Contains("bit-csl-nbt"));

        // The container keeps the direction it inherits rather than being handed one: only an explicit Dir writes it.
        Assert.IsFalse((component.Find(".bit-csl-cnt").GetAttribute("style") ?? "").Contains("direction:rtl"));
    }

    [TestMethod]
    public void BitCarouselShouldNavigateVisuallyOnHorizontalWheelInRtl()
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.Dir, BitDir.Rtl);
            parameters.Add(p => p.Wheel, true);
            parameters.Add(p => p.InfiniteScrolling, true);
        });

        component.WaitForAssertion(() => Assert.AreEqual(3, component.FindAll(".bit-csl-dot").Count));

        var container = component.Find(".bit-csl-cnt");
        var carousel = component.Instance.Carousel;

        // A horizontal scroll is a physical motion along the slides, so in right-to-left scrolling
        // to the right reveals the slides sitting on the right, which are the previous ones.
        container.Wheel(new Microsoft.AspNetCore.Components.Web.WheelEventArgs { DeltaX = 100 });

        component.WaitForAssertion(() => Assert.AreEqual(2, carousel.CurrentPage));
    }

    [TestMethod]
    public void BitCarouselShouldIgnoreWheelWhenDisabled()
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.Wheel, true);
            parameters.Add(p => p.Disabled, true);
        });

        var container = component.Find(".bit-csl-cnt");
        var carousel = component.Instance.Carousel;

        // The page count only comes out of the measurement, so waiting for it is waiting for the
        // carousel to be laid out: the wheel below is the reason the page does not move, not the
        // carousel not being ready yet.
        component.WaitForAssertion(() => Assert.AreEqual(3, carousel.PagesCount));

        // A disabled carousel does not listen to the wheel.
        Assert.ThrowsExactly<MissingEventHandlerException>(() => component.Find(".bit-csl-cnt").Wheel(new Microsoft.AspNetCore.Components.Web.WheelEventArgs { DeltaY = 100 }));

        Assert.AreEqual(0, carousel.CurrentPage);
    }

    [TestMethod]
    public void BitCarouselShouldIgnoreHorizontalWheelWhenVertical()
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.Wheel, true);
            parameters.Add(p => p.Vertical, true);
            parameters.Add(p => p.InfiniteScrolling, true);
        });

        var container = component.Find(".bit-csl-cnt");
        var carousel = component.Instance.Carousel;

        component.WaitForAssertion(() => Assert.AreEqual(3, carousel.PagesCount));

        // A horizontal scroll runs across a vertical carousel rather than along it, so it is left to
        // the page the same way a drag across the carousel is.
        container.Wheel(new Microsoft.AspNetCore.Components.Web.WheelEventArgs { DeltaX = 100 });

        Assert.AreEqual(0, carousel.CurrentPage);

        // The axis the carousel does run on still moves it.
        container.Wheel(new Microsoft.AspNetCore.Components.Web.WheelEventArgs { DeltaY = 100 });

        component.WaitForAssertion(() => Assert.AreEqual(1, carousel.CurrentPage));
    }

    [TestMethod]
    public void BitCarouselShouldForceSinglePageItemsWithFade()
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.Fade, true);
            parameters.Add(p => p.ItemsCount, 4);
            parameters.Add(p => p.VisibleItemsCount, 3);
        });

        // A fading carousel shows exactly one slide at a time, so the visible count collapses to 1
        // and every item becomes a page of its own.
        component.WaitForAssertion(() => Assert.AreEqual(4, component.Instance.Carousel.PagesCount));
    }

    [TestMethod]
    public async Task BitCarouselShouldCrossFadeSlidesWithFade()
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.Fade, true);
        });

        // The opacities belong to a laid out carousel, so it is handed a size the way the browser
        // hands it one: through the resize observer of the container its slides live in.
        await component.InvokeAsync(() => component.Instance.Carousel._OnResize(new ContentRect { Width = 900, Height = 300 }));

        component.WaitForAssertion(() =>
        {
            var items = component.FindAll(".bit-crsi");
            StringAssert.Contains(items[0].GetAttribute("style"), "opacity:1");
            StringAssert.Contains(items[1].GetAttribute("style"), "opacity:0");
        });

        await component.InvokeAsync(component.Instance.Carousel.GoNext);

        // The slides cross-fade in place: the incoming one is stacked on top and faded in while the
        // outgoing one is faded out, with no transform involved.
        component.WaitForAssertion(() =>
        {
            var items = component.FindAll(".bit-crsi");
            StringAssert.Contains(items[1].GetAttribute("style"), "opacity:1");
            StringAssert.Contains(items[1].GetAttribute("style"), "transition:opacity");
            StringAssert.Contains(items[0].GetAttribute("style"), "opacity:0");
            Assert.IsFalse(items[1].GetAttribute("style")!.Contains("translate"));
        });
    }

    [TestMethod]
    [DataRow(700d, 2)]
    [DataRow(1000d, 3)]
    public async Task BitCarouselShouldResolveResponsiveVisibleItemsCount(double width, int expectedVisible)
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.ItemsCount, 6);
            parameters.Add(p => p.VisibleItemsCountSm, 2);
            parameters.Add(p => p.VisibleItemsCountMd, 3);
        });

        await component.InvokeAsync(() => component.Instance.Carousel._OnResize(new ContentRect { Width = width, Height = 300 }));

        // The breakpoints go by the width of the carousel itself: from 600px up the Sm value
        // applies, and from 960px up the Md value overrides it.
        component.WaitForAssertion(() => Assert.AreEqual(expectedVisible, component.FindAll(".bit-crsi-cur").Count));
    }

    [TestMethod]
    public async Task BitCarouselShouldFallBackToBaseVisibleItemsCountBelowBreakpoints()
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.ItemsCount, 6);
            parameters.Add(p => p.VisibleItemsCount, 4);
            parameters.Add(p => p.VisibleItemsCountSm, 2);
            parameters.Add(p => p.VisibleItemsCountMd, 3);
        });

        await component.InvokeAsync(() => component.Instance.Carousel._OnResize(new ContentRect { Width = 500, Height = 300 }));

        // Below the smallest breakpoint that was set, the base VisibleItemsCount applies. It is set
        // to something other than the default of a single slide, so a carousel that fell through to
        // one of the variants instead does not pass this by accident.
        component.WaitForAssertion(() => Assert.AreEqual(4, component.FindAll(".bit-crsi-cur").Count));
    }

    [TestMethod]
    public async Task BitCarouselShouldPreferResponsiveOptionsOverVisibleItemsCountVariants()
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.ItemsCount, 6);
            parameters.Add(p => p.VisibleItemsCountSm, 2);
            parameters.Add(p => p.ResponsiveOptions, [new BitCarouselResponsiveOption { Breakpoint = 800, VisibleItemsCount = 4 }]);
        });

        await component.InvokeAsync(() => component.Instance.Carousel._OnResize(new ContentRect { Width = 700, Height = 300 }));

        // A matching responsive option is the most specific thing the carousel was told about its
        // width, so it wins over the breakpoint variants of VisibleItemsCount.
        component.WaitForAssertion(() => Assert.AreEqual(4, component.FindAll(".bit-crsi-cur").Count));
    }

    [TestMethod]
    public void BitCarouselShouldRespectAnimationDuration()
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.AnimationDuration, 1.5);
        });

        var root = component.Find(".bit-csl");

        // The duration is handed to the stylesheet as the -full token, so the reduced-motion
        // media query can still collapse it.
        StringAssert.Contains(root.GetAttribute("style"), "--bit-csl-dur-full:1.5s");
    }

    [TestMethod]
    public void BitCarouselShouldClampNegativeAnimationDurationToZero()
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.AnimationDuration, -3d);
        });

        var root = component.Find(".bit-csl");

        StringAssert.Contains(root.GetAttribute("style"), "--bit-csl-dur-full:0s");
    }

    [TestMethod]
    public void BitCarouselShouldRespectCustomIconNames()
    {
        var component = RenderComponent<BitCarousel>(parameters =>
        {
            parameters.Add(p => p.NextIconName, "Add");
            parameters.Add(p => p.PrevIconName, "Remove");
        });

        var nextIcon = component.Find(".bit-csl-nbt i");
        var prevIcon = component.Find(".bit-csl-pbt i");

        Assert.IsTrue(nextIcon.ClassList.Contains("bit-icon--Add"));
        Assert.IsTrue(prevIcon.ClassList.Contains("bit-icon--Remove"));
    }

    [TestMethod]
    public void BitCarouselShouldKeepCustomIconsAndPartsOnTheButtonsTheyNameInRtl()
    {
        var component = RenderComponent<BitCarousel>(parameters =>
        {
            parameters.Add(p => p.Dir, BitDir.Rtl);
            parameters.Add(p => p.NextIcon, BitIconInfo.Css("next-icon"));
            parameters.Add(p => p.PrevIconName, "Remove");
            parameters.Add(p => p.Classes, new BitCarouselClassStyles
            {
                NextButton = "next-button",
                NextButtonIcon = "next-button-icon",
                PrevButton = "prev-button",
                PrevButtonIcon = "prev-button-icon"
            });
            parameters.Add(p => p.Styles, new BitCarouselClassStyles
            {
                NextButton = "color: red",
                PrevButton = "color: blue"
            });
        });

        // The next button sits at the left edge of a right-to-left carousel.
        var next = component.Find(".bit-csl-nbt");
        var prev = component.Find(".bit-csl-pbt");

        Assert.IsTrue(next.ClassList.Contains("next-button"));
        Assert.IsTrue(next.QuerySelector("i")!.ClassList.Contains("next-icon"));
        Assert.IsTrue(next.QuerySelector("i")!.ClassList.Contains("next-button-icon"));
        StringAssert.Contains(next.GetAttribute("style"), "color: red");

        Assert.IsTrue(prev.ClassList.Contains("prev-button"));
        Assert.IsTrue(prev.QuerySelector("i")!.ClassList.Contains("bit-icon--Remove"));
        Assert.IsTrue(prev.QuerySelector("i")!.ClassList.Contains("prev-button-icon"));
        StringAssert.Contains(prev.GetAttribute("style"), "color: blue");
    }

    // The default chevrons point to the edge their button sits at, whichever way the button goes: the next button sits
    // at the right edge of a left-to-right carousel and at the left edge of a right-to-left one.
    [TestMethod,
        DataRow(BitDir.Ltr),
        DataRow(BitDir.Rtl)
    ]
    public void BitCarouselShouldPointTheDefaultIconsToTheEdgesOfTheirButtons(BitDir dir)
    {
        var component = RenderComponent<BitCarousel>(parameters =>
        {
            parameters.Add(p => p.Dir, dir);
        });

        AssertDefaultIconsPointTo(component.Find(".bit-csl-nbt i"), component.Find(".bit-csl-pbt i"), dir is BitDir.Rtl);
    }

    // A direction Dir does not name is only known once the carousel has measured its slides, and the chevrons turn with
    // the buttons then, the way their names and their reading order do.
    [TestMethod,
        DataRow(null),
        DataRow(BitDir.Auto)
    ]
    public void BitCarouselShouldPointTheDefaultIconsToTheEdgesOfTheirButtonsInAResolvedRtl(BitDir? dir)
    {
        Context.JSInterop.Setup<bool>("BitBlazorUI.Utils.isRtl", _ => true).SetResult(true);
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.Dir, dir);
        });

        component.WaitForAssertion(() => Assert.IsTrue(component.Find(".bit-csl").ClassList.Contains("bit-csl-rtl")));

        AssertDefaultIconsPointTo(component.Find(".bit-csl-nbt i"), component.Find(".bit-csl-pbt i"), rtl: true);
    }

    // A custom icon is given for a left-to-right carousel, and goes along with its button to the other edge of a
    // right-to-left one, so it is mirrored there to keep pointing outwards.
    [TestMethod,
        DataRow(BitDir.Ltr),
        DataRow(BitDir.Rtl)
    ]
    public void BitCarouselShouldMirrorCustomIconsInRtl(BitDir dir)
    {
        var component = RenderComponent<BitCarousel>(parameters =>
        {
            parameters.Add(p => p.Dir, dir);
            parameters.Add(p => p.NextIcon, BitIconInfo.Css("next-icon"));
            parameters.Add(p => p.PrevIconName, "Remove");
        });

        var nextIcon = component.Find(".bit-csl-nbt i");
        var prevIcon = component.Find(".bit-csl-pbt i");

        Assert.IsTrue(nextIcon.ClassList.Contains("next-icon"));
        Assert.IsTrue(prevIcon.ClassList.Contains("bit-icon--Remove"));
        Assert.AreEqual(dir is BitDir.Rtl, nextIcon.ClassList.Contains("bit-csl-mir"));
        Assert.AreEqual(dir is BitDir.Rtl, prevIcon.ClassList.Contains("bit-csl-mir"));
    }

    // A page cannot mirror its icons for a direction Dir does not name, which only the carousel learns with its measurement.
    [TestMethod,
        DataRow(null),
        DataRow(BitDir.Auto)
    ]
    public void BitCarouselShouldMirrorCustomIconsInAResolvedRtl(BitDir? dir)
    {
        Context.JSInterop.Setup<bool>("BitBlazorUI.Utils.isRtl", _ => true).SetResult(true);
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.Dir, dir);
            parameters.Add(p => p.NextIcon, BitIconInfo.Css("next-icon"));
            parameters.Add(p => p.PrevIconName, "Remove");
        });

        component.WaitForAssertion(() => Assert.IsTrue(component.Find(".bit-csl-nbt i").ClassList.Contains("bit-csl-mir")));
        Assert.IsTrue(component.Find(".bit-csl-pbt i").ClassList.Contains("bit-csl-mir"));
    }

    // The default chevrons are picked for the edge rather than mirrored, and a vertical carousel keeps its buttons at
    // the top and the bottom in either direction, so neither is mirrored.
    [TestMethod]
    public void BitCarouselShouldNotMirrorTheDefaultIconsOrTheIconsOfAVerticalCarousel()
    {
        var horizontal = RenderComponent<BitCarousel>(parameters =>
        {
            parameters.Add(p => p.Dir, BitDir.Rtl);
        });

        Assert.IsFalse(horizontal.Find(".bit-csl-nbt i").ClassList.Contains("bit-csl-mir"));
        Assert.IsFalse(horizontal.Find(".bit-csl-pbt i").ClassList.Contains("bit-csl-mir"));

        var vertical = RenderComponent<BitCarousel>(parameters =>
        {
            parameters.Add(p => p.Dir, BitDir.Rtl);
            parameters.Add(p => p.Vertical, true);
            parameters.Add(p => p.NextIcon, BitIconInfo.Css("next-icon"));
            parameters.Add(p => p.PrevIconName, "Remove");
        });

        Assert.IsFalse(vertical.Find(".bit-csl-nbt i").ClassList.Contains("bit-csl-mir"));
        Assert.IsFalse(vertical.Find(".bit-csl-pbt i").ClassList.Contains("bit-csl-mir"));
    }

    [TestMethod]
    public void BitCarouselShouldRenderVerticalDefaultIcons()
    {
        var component = RenderComponent<BitCarousel>(parameters =>
        {
            parameters.Add(p => p.Vertical, true);
        });

        // The next button moves to the bottom of a vertical carousel and the previous one to the
        // top, so their default chevrons point down and up.
        var nextIcon = component.Find(".bit-csl-nbt i");
        var prevIcon = component.Find(".bit-csl-pbt i");

        Assert.IsTrue(nextIcon.ClassList.Contains("bit-icon--ChevronDown"));
        Assert.IsTrue(prevIcon.ClassList.Contains("bit-icon--ChevronUp"));
    }

    [TestMethod]
    public async Task BitCarouselShouldAlignLastPageToLastItemOnGoTo()
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.ItemsCount, 5);
            parameters.Add(p => p.VisibleItemsCount, 2);
            parameters.Add(p => p.ScrollItemsCount, 2);
        });

        component.WaitForAssertion(() => Assert.AreEqual(3, component.Instance.Carousel.PagesCount));

        var carousel = component.Instance.Carousel;

        await component.InvokeAsync(() => carousel.GoTo(3));

        component.WaitForAssertion(() => Assert.AreEqual(2, carousel.CurrentPage));

        await component.InvokeAsync(() => carousel.GoTo(1));

        component.WaitForAssertion(() => Assert.AreEqual(0, carousel.CurrentPage));
    }

    [TestMethod]
    public void BitCarouselShouldPageByTheScrollCount()
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.ItemsCount, 9);
            parameters.Add(p => p.VisibleItemsCount, 3);
            parameters.Add(p => p.ScrollItemsCount, 1);
        });

        // A carousel that shows three slides and moves them one at a time stops in seven places, so it
        // gets a dot per place instead of one per screenful (which the dots could never keep up with).
        component.WaitForAssertion(() =>
        {
            Assert.AreEqual(7, component.Instance.Carousel.PagesCount);
            Assert.AreEqual(7, component.FindAll(".bit-csl-dot").Count);
        });
    }

    [TestMethod]
    public void BitCarouselShouldPageByTheScreenfulWhenScrollCountMatchesVisibleCount()
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.ItemsCount, 9);
            parameters.Add(p => p.VisibleItemsCount, 3);
            parameters.Add(p => p.ScrollItemsCount, 3);
        });

        component.WaitForAssertion(() =>
        {
            Assert.AreEqual(3, component.Instance.Carousel.PagesCount);
            Assert.AreEqual(3, component.FindAll(".bit-csl-dot").Count);
        });
    }

    [TestMethod]
    public async Task BitCarouselShouldTrackTheCurrentPageOnEveryScrollStep()
    {
        var changedPages = new List<int>();

        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.ItemsCount, 9);
            parameters.Add(p => p.VisibleItemsCount, 3);
            parameters.Add(p => p.ScrollItemsCount, 1);
            parameters.Add(p => p.OnChange, (int page) => changedPages.Add(page));
        });

        component.WaitForAssertion(() => Assert.AreEqual(7, component.Instance.Carousel.PagesCount));

        var carousel = component.Instance.Carousel;

        await component.InvokeAsync(carousel.GoNext);
        component.WaitForAssertion(() => Assert.AreEqual(1, carousel.CurrentPage));

        await component.InvokeAsync(carousel.GoNext);
        component.WaitForAssertion(() => Assert.AreEqual(2, carousel.CurrentPage));

        await component.InvokeAsync(carousel.GoPrev);
        component.WaitForAssertion(() => Assert.AreEqual(1, carousel.CurrentPage));

        CollectionAssert.AreEqual(new[] { 1, 2, 1 }, changedPages);

        component.WaitForAssertion(() =>
        {
            var dots = component.FindAll(".bit-csl-dot");
            Assert.IsTrue(dots[1].ClassList.Contains("bit-csl-cud"));
            Assert.AreEqual("true", dots[1].GetAttribute("aria-current"));
        });
    }

    [TestMethod]
    public async Task BitCarouselShouldKeepSharedSlidesWhenJumpingToAnAdjacentPage()
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.ItemsCount, 9);
            parameters.Add(p => p.VisibleItemsCount, 3);
            parameters.Add(p => p.ScrollItemsCount, 1);
        });

        component.WaitForAssertion(() => Assert.AreEqual(7, component.Instance.Carousel.PagesCount));

        var carousel = component.Instance.Carousel;

        // Page 2 shows the slides 2, 3 and 4, two of which page 1 was already showing.
        await component.InvokeAsync(() => carousel.GoTo(2));

        component.WaitForAssertion(() =>
        {
            Assert.AreEqual(1, carousel.CurrentPage);

            var items = component.FindAll(".bit-crsi");
            Assert.AreEqual("true", items[0].GetAttribute("aria-hidden"));
            Assert.IsNull(items[1].GetAttribute("aria-hidden"));
            Assert.IsNull(items[2].GetAttribute("aria-hidden"));
            Assert.IsNull(items[3].GetAttribute("aria-hidden"));
            Assert.AreEqual("true", items[4].GetAttribute("aria-hidden"));
        });
    }

    [TestMethod]
    public async Task BitCarouselShouldTakeTheShorterWayAroundAnInfiniteLoop()
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.ItemsCount, 5);
            parameters.Add(p => p.InfiniteScrolling, true);
        });

        component.WaitForAssertion(() => Assert.AreEqual(5, component.Instance.Carousel.PagesCount));

        var carousel = component.Instance.Carousel;

        // The last page is one step back from the first one, so that is the way the carousel goes.
        await component.InvokeAsync(() => carousel.GoTo(5));

        component.WaitForAssertion(() => Assert.AreEqual(4, carousel.CurrentPage));

        await component.InvokeAsync(() => carousel.GoTo(1));

        component.WaitForAssertion(() => Assert.AreEqual(0, carousel.CurrentPage));
    }

    [TestMethod]
    public async Task BitCarouselShouldStepBackOntoThePageGridFromAClampedLastPage()
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.ItemsCount, 5);
            parameters.Add(p => p.VisibleItemsCount, 2);
            parameters.Add(p => p.ScrollItemsCount, 2);
        });

        component.WaitForAssertion(() => Assert.AreEqual(3, component.Instance.Carousel.PagesCount));

        var carousel = component.Instance.Carousel;

        await component.InvokeAsync(() => carousel.GoTo(3));

        component.WaitForAssertion(() => Assert.AreEqual(2, carousel.CurrentPage));

        // The last page was pulled back by one item to stay full, so the step off it is one item short.
        await component.InvokeAsync(carousel.GoPrev);

        component.WaitForAssertion(() =>
        {
            Assert.AreEqual(1, carousel.CurrentPage);

            var items = component.FindAll(".bit-crsi");
            Assert.IsNull(items[2].GetAttribute("aria-hidden"));
            Assert.IsNull(items[3].GetAttribute("aria-hidden"));
            Assert.AreEqual("true", items[4].GetAttribute("aria-hidden"));
        });
    }

    [TestMethod]
    public void BitCarouselShouldRenderAriaControlsOnEveryControl()
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.AutoPlay, true);
            parameters.Add(p => p.ShowPlayPause, true);
        });

        var container = component.Find(".bit-csl-cnt");
        var containerId = container.GetAttribute("id");

        Assert.IsFalse(string.IsNullOrEmpty(containerId));

        Assert.AreEqual(containerId, component.Find(".bit-csl-nbt").GetAttribute("aria-controls"));
        Assert.AreEqual(containerId, component.Find(".bit-csl-pbt").GetAttribute("aria-controls"));

        component.WaitForAssertion(() =>
        {
            Assert.AreEqual(containerId, component.Find(".bit-csl-ppb").GetAttribute("aria-controls"));

            foreach (var dot in component.FindAll(".bit-csl-dot"))
            {
                Assert.AreEqual(containerId, dot.GetAttribute("aria-controls"));
            }
        });
    }

    [TestMethod]
    public void BitCarouselShouldPutThePlayPauseButtonBeforeTheSlides()
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.AutoPlay, true);
            parameters.Add(p => p.ShowPlayPause, true);
        });

        // The carousel pattern of the ARIA authoring practices asks for the rotation control to be the
        // first focusable element of the carousel, so the motion can be stopped before anything else.
        component.WaitForAssertion(() =>
        {
            var root = component.Find(".bit-csl");
            var focusables = root.QuerySelectorAll("button");

            Assert.IsTrue(focusables.Length > 1);
            Assert.IsTrue(focusables[0].ClassList.Contains("bit-csl-ppb"));
        });
    }

    [TestMethod]
    public void BitCarouselShouldToggleTheLiveRegionWithTheAutoPlay()
    {
        var component = RenderComponent<BitCarouselTest>();

        // A carousel that does not move on its own announces the slide the reader navigated to.
        Assert.AreEqual("polite", component.Find(".bit-csl-cnt").GetAttribute("aria-live"));

        var playing = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.AutoPlay, true);
            parameters.Add(p => p.AutoPlayInterval, 5000d);
        });

        // A rotating one would talk over everything else, so it stays quiet until it is paused.
        playing.WaitForAssertion(() => Assert.AreEqual("off", playing.Find(".bit-csl-cnt").GetAttribute("aria-live")));

        playing.InvokeAsync(playing.Instance.Carousel.Pause);

        playing.WaitForAssertion(() => Assert.AreEqual("polite", playing.Find(".bit-csl-cnt").GetAttribute("aria-live")));
    }

    [TestMethod]
    public void BitCarouselShouldRespectItemAriaLabelFormat()
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.ItemAriaLabelFormat, "Slide {0} from {1}");
        });

        var items = component.FindAll(".bit-crsi");

        Assert.AreEqual("Slide 1 from 3", items[0].GetAttribute("aria-label"));
        Assert.AreEqual("Slide 3 from 3", items[2].GetAttribute("aria-label"));
    }

    [TestMethod]
    public void BitCarouselShouldRefreshItemAriaLabelsWhenItemsChange()
    {
        var component = RenderComponent<BitCarouselTest>();

        component.WaitForAssertion(() =>
        {
            Assert.AreEqual("1 of 3", component.FindAll(".bit-crsi")[0].GetAttribute("aria-label"));
        });

        component.Render(parameters => parameters.Add(p => p.ItemsCount, 5));

        // The label of a slide counts the slides around it, so the ones that were already there are
        // brought up to date instead of being left claiming a count the carousel no longer has.
        component.WaitForAssertion(() =>
        {
            var items = component.FindAll(".bit-crsi");

            Assert.AreEqual(5, items.Count);
            Assert.AreEqual("1 of 5", items[0].GetAttribute("aria-label"));
            Assert.AreEqual("5 of 5", items[4].GetAttribute("aria-label"));
        });
    }

    [TestMethod]
    public void BitCarouselShouldMarkTheCurrentItems()
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.ItemsCount, 4);
            parameters.Add(p => p.VisibleItemsCount, 2);
            parameters.Add(p => p.Classes, new BitCarouselClassStyles { CurrentItem = "custom-current-item" });
            parameters.Add(p => p.Styles, new BitCarouselClassStyles { CurrentItem = "outline: 1px solid red;" });
        });

        component.WaitForAssertion(() =>
        {
            var items = component.FindAll(".bit-crsi");

            Assert.IsTrue(items[0].ClassList.Contains("bit-crsi-cur"));
            Assert.IsTrue(items[0].ClassList.Contains("custom-current-item"));
            StringAssert.Contains(items[0].GetAttribute("style"), "outline: 1px solid red;");

            Assert.IsTrue(items[1].ClassList.Contains("bit-crsi-cur"));

            Assert.IsFalse(items[2].ClassList.Contains("bit-crsi-cur"));
            Assert.IsFalse(items[2].ClassList.Contains("custom-current-item"));
        });
    }

    [TestMethod]
    public void BitCarouselShouldRenderDotTemplate()
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.DotTemplate, (int index) => (builder) =>
            {
                builder.AddContent(0, $"P{index + 1}");
            });
        });

        component.WaitForAssertion(() =>
        {
            var dots = component.FindAll(".bit-csl-dot");

            Assert.AreEqual(3, dots.Count);
            Assert.AreEqual("P1", dots[0].TextContent);
            Assert.AreEqual("P3", dots[2].TextContent);
            Assert.IsTrue(dots[0].ClassList.Contains("bit-csl-dtt"));

            // The accessible name of a dot stays the one the carousel gives it, whatever it shows.
            Assert.AreEqual("Slide 1", dots[0].GetAttribute("aria-label"));
        });
    }

    [TestMethod]
    public void BitCarouselShouldNotMarkPlainDotsAsTemplated()
    {
        var component = RenderComponent<BitCarouselTest>();

        component.WaitForAssertion(() =>
        {
            Assert.IsFalse(component.FindAll(".bit-csl-dot")[0].ClassList.Contains("bit-csl-dtt"));
        });
    }

    [TestMethod]
    public async Task BitCarouselShouldRespectResponsiveOptions()
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.ItemsCount, 6);
            parameters.Add(p => p.VisibleItemsCount, 3);
            parameters.Add(p => p.ScrollItemsCount, 3);
            parameters.Add(p => p.ResponsiveOptions,
            [
                new BitCarouselResponsiveOption { Breakpoint = 600, VisibleItemsCount = 1, ScrollItemsCount = 1 },
                new BitCarouselResponsiveOption { Breakpoint = 900, VisibleItemsCount = 2, ScrollItemsCount = 2 },
            ]);
        });

        var carousel = component.Instance.Carousel;

        // Nothing has been measured yet, so the counts of the carousel itself are the ones that apply.
        component.WaitForAssertion(() => Assert.AreEqual(2, carousel.PagesCount));

        await component.InvokeAsync(() => carousel._OnResize(new ContentRect { Width = 800 }));

        // The narrowest option the carousel still fits in wins: two slides at a time over six items.
        component.WaitForAssertion(() => Assert.AreEqual(3, carousel.PagesCount));

        await component.InvokeAsync(() => carousel._OnResize(new ContentRect { Width = 500 }));

        component.WaitForAssertion(() => Assert.AreEqual(6, carousel.PagesCount));

        await component.InvokeAsync(() => carousel._OnResize(new ContentRect { Width = 1200 }));

        // A carousel wider than every breakpoint is back to the counts of its own parameters.
        component.WaitForAssertion(() => Assert.AreEqual(2, carousel.PagesCount));
    }

    [TestMethod]
    public async Task BitCarouselShouldNavigateWithDrag()
    {
        var component = RenderComponent<BitCarouselTest>();

        component.WaitForAssertion(() => Assert.AreEqual(3, component.FindAll(".bit-csl-dot").Count));

        var container = component.Find(".bit-csl-cnt");
        var carousel = component.Instance.Carousel;

        await container.PointerDownAsync(new PointerEventArgs { ClientX = 200, ClientY = 100 });
        await container.PointerMoveAsync(new PointerEventArgs { ClientX = 100, ClientY = 100, Buttons = 1 });

        component.WaitForAssertion(() => Assert.AreEqual(1, carousel.CurrentPage));

        await container.PointerDownAsync(new PointerEventArgs { ClientX = 100, ClientY = 100 });
        await container.PointerMoveAsync(new PointerEventArgs { ClientX = 200, ClientY = 100, Buttons = 1 });

        component.WaitForAssertion(() => Assert.AreEqual(0, carousel.CurrentPage));
    }

    [TestMethod]
    public async Task BitCarouselShouldIgnoreDragsShorterThanTheThreshold()
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.DragThreshold, 100);
        });

        component.WaitForAssertion(() => Assert.AreEqual(3, component.FindAll(".bit-csl-dot").Count));

        var container = component.Find(".bit-csl-cnt");

        await container.PointerDownAsync(new PointerEventArgs { ClientX = 200, ClientY = 100 });
        await container.PointerMoveAsync(new PointerEventArgs { ClientX = 150, ClientY = 100, Buttons = 1 });

        Assert.AreEqual(0, component.Instance.Carousel.CurrentPage);
    }

    [TestMethod]
    public async Task BitCarouselShouldIgnoreDragsAcrossItsAxis()
    {
        var component = RenderComponent<BitCarouselTest>();

        component.WaitForAssertion(() => Assert.AreEqual(3, component.FindAll(".bit-csl-dot").Count));

        var container = component.Find(".bit-csl-cnt");

        // A drag that travels further up and down than sideways is a scroll of the page that happens to
        // pass over the carousel, so it is left alone.
        await container.PointerDownAsync(new PointerEventArgs { ClientX = 200, ClientY = 100 });
        await container.PointerMoveAsync(new PointerEventArgs { ClientX = 160, ClientY = 300, Buttons = 1 });

        Assert.AreEqual(0, component.Instance.Carousel.CurrentPage);
    }

    [TestMethod]
    public async Task BitCarouselShouldIgnoreDragWhenNoDrag()
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.NoDrag, true);
        });

        component.WaitForAssertion(() => Assert.AreEqual(3, component.FindAll(".bit-csl-dot").Count));

        var container = component.Find(".bit-csl-cnt");

        await container.PointerDownAsync(new PointerEventArgs { ClientX = 200, ClientY = 100 });

        // The press grabbed nothing, so the moves after it are not even listened to.
        await Assert.ThrowsExactlyAsync<MissingEventHandlerException>(() => component.Find(".bit-csl-cnt").PointerMoveAsync(new PointerEventArgs { ClientX = 100, ClientY = 100, Buttons = 1 }));

        Assert.AreEqual(0, component.Instance.Carousel.CurrentPage);
    }

    [TestMethod]
    public async Task BitCarouselShouldDecideAFlickWithNoMoveFromItsRelease()
    {
        // On the server the moves of a press are listened to a round trip after it, so a flick quicker than that brings
        // the press and the release alone: the release decides it, as a move there would have.
        var component = RenderComponent<BitCarouselTest>();

        component.WaitForAssertion(() => Assert.AreEqual(3, component.FindAll(".bit-csl-dot").Count));

        await component.Find(".bit-csl-cnt").PointerDownAsync(new PointerEventArgs { ClientX = 200, ClientY = 100 });
        await component.Find(".bit-csl-cnt").PointerUpAsync(new PointerEventArgs { ClientX = 100, ClientY = 100 });

        component.WaitForAssertion(() => Assert.AreEqual(1, component.Instance.Carousel.CurrentPage));

        // A release short of the threshold is a click, which flips nothing.
        await component.Find(".bit-csl-cnt").PointerDownAsync(new PointerEventArgs { ClientX = 200, ClientY = 100 });
        await component.Find(".bit-csl-cnt").PointerUpAsync(new PointerEventArgs { ClientX = 195, ClientY = 100 });

        Assert.AreEqual(1, component.Instance.Carousel.CurrentPage);
        Assert.IsFalse(component.Find(".bit-csl-cnt").HasAttribute("blazor:onpointermove"));
    }

    [TestMethod]
    public async Task BitCarouselShouldListenToMovesOnlyWhileItsSlidesArePressed()
    {
        var component = RenderComponent<BitCarouselTest>();

        component.WaitForAssertion(() => Assert.AreEqual(3, component.FindAll(".bit-csl-dot").Count));

        // A pointer passing over the slides without pressing them sends nothing to .NET.
        Assert.IsFalse(component.Find(".bit-csl-cnt").HasAttribute("blazor:onpointermove"));

        await component.Find(".bit-csl-cnt").PointerDownAsync(new PointerEventArgs { ClientX = 200, ClientY = 100 });
        Assert.IsTrue(component.Find(".bit-csl-cnt").HasAttribute("blazor:onpointermove"));

        // A move with no button held is a release the carousel never heard: the drag is over, and so is the listening.
        await component.Find(".bit-csl-cnt").PointerMoveAsync(new PointerEventArgs { ClientX = 190, ClientY = 100, Buttons = 0 });
        Assert.IsFalse(component.Find(".bit-csl-cnt").HasAttribute("blazor:onpointermove"));
        Assert.AreEqual(0, component.Instance.Carousel.CurrentPage);
    }

    [TestMethod]
    public async Task BitCarouselShouldNavigateWhileFading()
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.Fade, true);
            parameters.Add(p => p.VisibleItemsCount, 3);
            parameters.Add(p => p.ScrollItemsCount, 3);
        });

        // A fading carousel shows exactly one slide at a time, whatever it was asked for.
        component.WaitForAssertion(() => Assert.AreEqual(3, component.Instance.Carousel.PagesCount));

        var carousel = component.Instance.Carousel;

        await component.InvokeAsync(carousel.GoNext);

        component.WaitForAssertion(() =>
        {
            Assert.AreEqual(1, carousel.CurrentPage);

            var items = component.FindAll(".bit-crsi");
            StringAssert.Contains(items[1].GetAttribute("style"), "opacity:1");
            StringAssert.Contains(items[0].GetAttribute("style"), "opacity:0");
        });
    }

    [TestMethod]
    public async Task BitCarouselShouldNavigateWithoutAnimation()
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.AnimationDuration, 0);
        });

        component.WaitForAssertion(() => Assert.AreEqual(3, component.FindAll(".bit-csl-dot").Count));

        var carousel = component.Instance.Carousel;

        await component.InvokeAsync(carousel.GoNext);

        Assert.AreEqual(1, carousel.CurrentPage);
    }

    [TestMethod]
    public async Task BitCarouselShouldNotPauseOnHoverWhenPauseOnHoverIsOff()
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.AutoPlay, true);
            parameters.Add(p => p.AutoPlayInterval, 5000d);
            parameters.Add(p => p.PauseOnHover, false);
        });

        var carousel = component.Instance.Carousel;

        component.WaitForAssertion(() => Assert.IsTrue(carousel.IsPlaying));

        // The hover is not even listened to where it pauses nothing.
        await Assert.ThrowsExactlyAsync<MissingEventHandlerException>(() => component.Find(".bit-csl").MouseEnterAsync(new MouseEventArgs()));

        Assert.IsTrue(carousel.IsPlaying);
    }

    [TestMethod]
    public void BitCarouselShouldListenToTheHoverOnlyWhereItPausesTheRotation()
    {
        // Without AutoPlay there is no rotation for the hover to pause, so a pointer passing over sends nothing to .NET.
        var component = RenderComponent<BitCarouselTest>();

        Assert.IsFalse(component.Find(".bit-csl").HasAttribute("blazor:onmouseenter"));
        Assert.IsFalse(component.Find(".bit-csl").HasAttribute("blazor:onmouseleave"));

        component.Render(parameters => parameters.Add(p => p.AutoPlay, true));

        Assert.IsTrue(component.Find(".bit-csl").HasAttribute("blazor:onmouseenter"));
        Assert.IsTrue(component.Find(".bit-csl").HasAttribute("blazor:onmouseleave"));
    }

    [TestMethod]
    public async Task BitCarouselShouldPauseOnHoverAndResumeOnLeave()
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.AutoPlay, true);
            parameters.Add(p => p.AutoPlayInterval, 5000d);
        });

        var carousel = component.Instance.Carousel;

        component.WaitForAssertion(() => Assert.IsTrue(carousel.IsPlaying));

        await component.Find(".bit-csl").MouseEnterAsync(new MouseEventArgs());

        component.WaitForAssertion(() => Assert.IsFalse(carousel.IsPlaying));

        // Hovering only holds the rotation, it never counts as taking the carousel over.
        Assert.IsFalse(carousel.IsPaused);

        await component.Find(".bit-csl").MouseLeaveAsync(new MouseEventArgs());

        component.WaitForAssertion(() => Assert.IsTrue(carousel.IsPlaying));
    }

    [TestMethod]
    public async Task BitCarouselShouldPauseOnFocusAndResumeOnBlur()
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.AutoPlay, true);
            parameters.Add(p => p.AutoPlayInterval, 5000d);
        });

        var carousel = component.Instance.Carousel;

        component.WaitForAssertion(() => Assert.IsTrue(carousel.IsPlaying));

        await component.Find(".bit-csl").FocusInAsync(new FocusEventArgs());

        component.WaitForAssertion(() => Assert.IsFalse(carousel.IsPlaying));

        await component.Find(".bit-csl").FocusOutAsync(new FocusEventArgs());

        component.WaitForAssertion(() => Assert.IsTrue(carousel.IsPlaying));
    }

    [TestMethod]
    public async Task BitCarouselShouldNotPauseOnFocusWhenPauseOnFocusIsOff()
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.AutoPlay, true);
            parameters.Add(p => p.AutoPlayInterval, 5000d);
            parameters.Add(p => p.PauseOnFocus, false);
        });

        var carousel = component.Instance.Carousel;

        component.WaitForAssertion(() => Assert.IsTrue(carousel.IsPlaying));

        await component.Find(".bit-csl").FocusInAsync(new FocusEventArgs());

        Assert.IsTrue(carousel.IsPlaying);
    }

    [TestMethod]
    public async Task BitCarouselShouldNotAutoPlayInAPageThatIsAlreadyHidden()
    {
        var visibility = new BitPageVisibility(new PageStateJsRuntime("""{"hidden":true,"blurred":false}"""));
        Services.AddSingleton(visibility);

        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.AutoPlay, true);
            parameters.Add(p => p.AutoPlayInterval, 5000d);
        });

        var carousel = component.Instance.Carousel;

        // No visibilitychange is coming for a tab that was already in the background when the carousel started.
        Assert.IsFalse(carousel.IsPlaying);

        // Holding the rotation for a hidden page never counts as taking the carousel over.
        Assert.IsFalse(carousel.IsPaused);

        await component.InvokeAsync(() => visibility._VisibilityChanged(false));

        component.WaitForAssertion(() => Assert.IsTrue(carousel.IsPlaying));
    }

    [TestMethod]
    public void BitCarouselShouldAutoPlayAsUsualWhenThePageVisibilityScriptFails()
    {
        var visibility = new BitPageVisibility(new PageStateJsRuntime(new JSException("BitBlazorUI.PageVisibility is not defined")));
        Services.AddSingleton(visibility);

        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.AutoPlay, true);
            parameters.Add(p => p.AutoPlayInterval, 5000d);
        });

        component.WaitForAssertion(() => Assert.IsTrue(component.Instance.Carousel.IsPlaying));
    }

    [TestMethod]
    public void BitCarouselShouldBeHeldByARetriedPageVisibilityInitWithoutRenderingAgain()
    {
        var js = new PageStateJsRuntime("""{"hidden":true,"blurred":false}""")
        {
            Failure = new JSException("BitBlazorUI.PageVisibility is not defined")
        };
        Services.AddSingleton(new BitPageVisibility(js));

        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.AutoPlay, true);
            parameters.Add(p => p.AutoPlayInterval, 5000d);
        });

        var carousel = component.Instance.Carousel;

        component.WaitForAssertion(() => Assert.IsTrue(carousel.IsPlaying));

        // The script has loaded by the time the utility asks again on its own, and the hidden page it then reads
        // reaches the carousel as a change: nothing has to render it again, and no render polls the page.
        js.Failure = null;

        component.WaitForAssertion(() => Assert.IsFalse(carousel.IsPlaying), TimeSpan.FromSeconds(5));

        Assert.AreEqual(2, js.InitCount);

        component.Render(parameters => parameters.Add(p => p.AutoPlayInterval, 7000d));

        Assert.AreEqual(2, js.InitCount);
    }

    [TestMethod]
    public async Task BitCarouselShouldTogglePlayFromCode()
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.AutoPlay, true);
            parameters.Add(p => p.AutoPlayInterval, 5000d);
        });

        var carousel = component.Instance.Carousel;

        component.WaitForAssertion(() => Assert.IsTrue(carousel.IsPlaying));

        await component.InvokeAsync(carousel.TogglePlay);

        Assert.IsTrue(carousel.IsPaused);
        Assert.IsFalse(carousel.IsPlaying);

        await component.InvokeAsync(carousel.TogglePlay);

        Assert.IsFalse(carousel.IsPaused);
        Assert.IsTrue(carousel.IsPlaying);
    }

    [TestMethod]
    public async Task BitCarouselShouldResumeAfterStopOnInteraction()
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.AutoPlay, true);
            parameters.Add(p => p.AutoPlayInterval, 5000d);
            parameters.Add(p => p.InfiniteScrolling, true);
            parameters.Add(p => p.StopOnInteraction, true);
        });

        component.WaitForAssertion(() => Assert.AreEqual(3, component.FindAll(".bit-csl-dot").Count));

        var carousel = component.Instance.Carousel;

        await component.Find(".bit-csl-nbt").ClickAsync(new MouseEventArgs());

        component.WaitForAssertion(() => Assert.IsTrue(carousel.IsPaused));

        // A carousel that was taken over only starts moving again when it is explicitly told to.
        await component.InvokeAsync(carousel.Resume);

        Assert.IsFalse(carousel.IsPaused);
        Assert.IsTrue(carousel.IsPlaying);
    }

    [TestMethod]
    public void BitCarouselShouldNavigateWithHorizontalWheel()
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.Wheel, true);
        });

        component.WaitForAssertion(() => Assert.AreEqual(3, component.FindAll(".bit-csl-dot").Count));

        var container = component.Find(".bit-csl-cnt");
        var carousel = component.Instance.Carousel;

        container.Wheel(new WheelEventArgs { DeltaX = 100 });

        component.WaitForAssertion(() => Assert.AreEqual(1, carousel.CurrentPage));
    }

    [TestMethod]
    public void BitCarouselShouldNavigateForwardsWithTheWheelInRtl()
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.Wheel, true);
            parameters.Add(p => p.Dir, BitDir.Rtl);
        });

        component.WaitForAssertion(() => Assert.AreEqual(3, component.FindAll(".bit-csl-dot").Count));

        var container = component.Find(".bit-csl-cnt");
        var carousel = component.Instance.Carousel;

        // A wheel is not a grab of the slides (a drag is, and that one follows the layout), so scrolling
        // away from the reader moves the carousel forwards whichever way its slides are laid out.
        container.Wheel(new WheelEventArgs { DeltaY = 100 });

        component.WaitForAssertion(() => Assert.AreEqual(1, carousel.CurrentPage));

        // A single flick of a trackpad fires a long tail of events, so the carousel keeps a quiet period
        // between the moves. The other direction is checked on a carousel of its own because of it.
        var backwards = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.Wheel, true);
            parameters.Add(p => p.Dir, BitDir.Rtl);
            parameters.Add(p => p.InfiniteScrolling, true);
        });

        backwards.WaitForAssertion(() => Assert.AreEqual(3, backwards.FindAll(".bit-csl-dot").Count));

        backwards.Find(".bit-csl-cnt").Wheel(new WheelEventArgs { DeltaY = -100 });

        backwards.WaitForAssertion(() => Assert.AreEqual(2, backwards.Instance.Carousel.CurrentPage));
    }

    [TestMethod]
    public async Task BitCarouselShouldFollowTheLayoutWhenDraggedInRtl()
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.Dir, BitDir.Rtl);
        });

        component.WaitForAssertion(() => Assert.AreEqual(3, component.FindAll(".bit-csl-dot").Count));

        var container = component.Find(".bit-csl-cnt");
        var carousel = component.Instance.Carousel;

        // The next slide of a right-to-left carousel sits on its left, so it is pulled in to the right.
        await container.PointerDownAsync(new PointerEventArgs { ClientX = 100, ClientY = 100 });
        await container.PointerMoveAsync(new PointerEventArgs { ClientX = 200, ClientY = 100, Buttons = 1 });

        component.WaitForAssertion(() => Assert.AreEqual(1, carousel.CurrentPage));
    }

    [TestMethod]
    public void BitCarouselShouldHideNextPrevButtonsAtTheEnds()
    {
        var component = RenderComponent<BitCarouselTest>();

        component.WaitForAssertion(() => Assert.AreEqual(3, component.FindAll(".bit-csl-dot").Count));

        // The first page cannot go back, so the button that would is out of the way.
        component.WaitForAssertion(() =>
        {
            StringAssert.Contains(component.Find(".bit-csl-pbt").GetAttribute("style") ?? "", "display:none");
            Assert.IsFalse(component.Find(".bit-csl-nbt").GetAttribute("style")?.Contains("display:none") is true);
        });

        component.FindAll(".bit-csl-dot")[2].Click();

        component.WaitForAssertion(() =>
        {
            StringAssert.Contains(component.Find(".bit-csl-nbt").GetAttribute("style") ?? "", "display:none");
            Assert.IsFalse(component.Find(".bit-csl-pbt").GetAttribute("style")?.Contains("display:none") is true);
        });
    }

    [TestMethod]
    public void BitCarouselShouldKeepBothNextPrevButtonsWithInfiniteScrolling()
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.InfiniteScrolling, true);
        });

        component.WaitForAssertion(() =>
        {
            Assert.IsFalse(component.Find(".bit-csl-nbt").GetAttribute("style")?.Contains("display:none") is true);
            Assert.IsFalse(component.Find(".bit-csl-pbt").GetAttribute("style")?.Contains("display:none") is true);
        });
    }

    [TestMethod]
    public void BitCarouselShouldRespectAriaLabel()
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.AriaLabel, "Our latest work");
            parameters.Add(p => p.DotsAriaLabel, "Pick a project");
        });

        Assert.AreEqual("Our latest work", component.Find(".bit-csl").GetAttribute("aria-label"));

        component.WaitForAssertion(() =>
        {
            Assert.AreEqual("Pick a project", component.Find(".bit-csl-dts").GetAttribute("aria-label"));
        });
    }

    [TestMethod]
    public async Task BitCarouselShouldNotNavigateWhenDisabled()
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.Disabled, true);
        });

        var carousel = component.Instance.Carousel;

        await component.InvokeAsync(carousel.GoNext);
        await component.InvokeAsync(() => carousel.GoTo(3));

        Assert.AreEqual(0, carousel.CurrentPage);

        await PressKey(component, "ArrowRight");

        Assert.AreEqual(0, carousel.CurrentPage);
    }

    [TestMethod]
    public void BitCarouselShouldNotAutoPlayWhenDisabled()
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.Disabled, true);
            parameters.Add(p => p.AutoPlay, true);
            parameters.Add(p => p.AutoPlayInterval, 50d);
        });

        Assert.IsFalse(component.Instance.Carousel.IsPlaying);
    }

    [TestMethod]
    public void BitCarouselShouldStartTheAutoPlayPausedUnderReducedMotion()
    {
        Context.JSInterop.Setup<bool>("BitBlazorUI.Utils.prefersReducedMotion", _ => true).SetResult(true);

        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.AutoPlay, true);
            parameters.Add(p => p.ShowPlayPause, true);
        });

        var carousel = component.Instance.Carousel;

        component.WaitForAssertion(() => Assert.IsTrue(carousel.IsPaused));
        Assert.IsFalse(carousel.IsPlaying);
        Assert.AreEqual("Start automatic slide show", component.Find(".bit-csl-ppb").GetAttribute("aria-label"));

        // The play/pause button still starts it.
        component.Find(".bit-csl-ppb").Click();

        component.WaitForAssertion(() => Assert.IsTrue(carousel.IsPlaying));
    }

    [TestMethod]
    public async Task BitCarouselShouldPlayWhenStartedWithThePointerAndTheFocusOnThePlayPauseButton()
    {
        Context.JSInterop.Setup<bool>("BitBlazorUI.Utils.prefersReducedMotion", _ => true).SetResult(true);

        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.AutoPlay, true);
            parameters.Add(p => p.AutoPlayInterval, 5000d);
            parameters.Add(p => p.ShowPlayPause, true);
        });

        var carousel = component.Instance.Carousel;

        component.WaitForAssertion(() => Assert.IsTrue(carousel.IsPaused));

        // A click in a browser reaches the button with the pointer over the carousel and the focus moved
        // into it, both of which pause the rotation on their own.
        await component.Find(".bit-csl").MouseEnterAsync(new MouseEventArgs());
        await component.Find(".bit-csl").FocusInAsync(new FocusEventArgs());

        component.Find(".bit-csl-ppb").Click();

        component.WaitForAssertion(() => Assert.IsTrue(carousel.IsPlaying));

        // Moving the focus on (or the pointer out and back in) pauses it again, as it would anywhere else.
        await component.Find(".bit-csl").FocusOutAsync(new FocusEventArgs());
        await component.Find(".bit-csl").FocusInAsync(new FocusEventArgs());

        component.WaitForAssertion(() => Assert.IsFalse(carousel.IsPlaying));

        await component.Find(".bit-csl").FocusOutAsync(new FocusEventArgs());

        component.WaitForAssertion(() => Assert.IsTrue(carousel.IsPlaying));

        await component.Find(".bit-csl").MouseLeaveAsync(new MouseEventArgs());
        await component.Find(".bit-csl").MouseEnterAsync(new MouseEventArgs());

        component.WaitForAssertion(() => Assert.IsFalse(carousel.IsPlaying));
        Assert.IsFalse(carousel.IsPaused);
    }

    [TestMethod]
    public void BitCarouselShouldStartTheAutoPlayPausedWhenItIsSwitchedOnUnderReducedMotion()
    {
        Context.JSInterop.Setup<bool>("BitBlazorUI.Utils.prefersReducedMotion", _ => true).SetResult(true);

        var component = RenderComponent<BitCarouselTest>();

        var carousel = component.Instance.Carousel;

        component.WaitForAssertion(() => Assert.AreEqual(3, component.FindAll(".bit-csl-dot").Count));

        component.Render(parameters => parameters.Add(p => p.AutoPlay, true));

        Assert.IsTrue(carousel.IsPaused);
        Assert.IsFalse(carousel.IsPlaying);
    }

    [TestMethod]
    public void BitCarouselShouldAskAboutReducedMotionBeforeTheFirstLayout()
    {
        Context.JSInterop.Setup<bool>("BitBlazorUI.Utils.prefersReducedMotion", _ => true).SetResult(true);

        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.AutoPlay, true);
        });

        var carousel = component.Instance.Carousel;

        component.WaitForAssertion(() => Assert.IsTrue(carousel.IsPaused));

        // The first layout is what starts the timer of a carousel that has pages to rotate through, so the
        // answer has to be in before it, or the rotation would run (and could move a slide) until it came.
        var identifiers = Context.JSInterop.Invocations.Select(i => i.Identifier).ToList();

        var reducedMotion = identifiers.IndexOf("BitBlazorUI.Utils.prefersReducedMotion");
        var firstLayout = identifiers.IndexOf("BitBlazorUI.Utils.getBoundingClientRect");

        Assert.IsTrue(reducedMotion >= 0 && reducedMotion < firstLayout);
    }

    [TestMethod]
    public async Task BitCarouselShouldLeaveTheBrowserAloneWhenItGoesAwayDuringItsFirstRender()
    {
        var reducedMotion = Context.JSInterop.Setup<bool>("BitBlazorUI.Utils.prefersReducedMotion", _ => true);

        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.AutoPlay, true);
            parameters.Add(p => p.AutoPlayInterval, 50d);
        });

        var carousel = component.Instance.Carousel;

        await Context.DisposeComponentsAsync();

        reducedMotion.SetResult(false);

        Assert.IsFalse(Context.JSInterop.Invocations.Any(i => i.Identifier == "BitBlazorUI.Utils.registerNavigationKeys"));
        Assert.IsFalse(carousel.IsPlaying);
    }

    [TestMethod]
    public async Task BitCarouselShouldNotNavigateWithKeyboardWhenNoKeyboard()
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.NoKeyboard, true);
        });

        component.WaitForAssertion(() => Assert.AreEqual(3, component.FindAll(".bit-csl-dot").Count));

        await PressKey(component, "ArrowRight");

        Assert.AreEqual(0, component.Instance.Carousel.CurrentPage);
    }

    [TestMethod]
    public async Task BitCarouselShouldIgnoreKeysItDoesNotNavigateWith()
    {
        var component = RenderComponent<BitCarouselTest>();

        component.WaitForAssertion(() => Assert.AreEqual(3, component.FindAll(".bit-csl-dot").Count));

        // The up/down arrows are not the keys of a horizontal carousel, and neither is a letter.
        await PressKey(component, "ArrowDown");
        await PressKey(component, "a");

        Assert.AreEqual(0, component.Instance.Carousel.CurrentPage);
    }

    [TestMethod]
    public void BitCarouselShouldMarkWhereANavigationKeyWasPressed()
    {
        var component = RenderComponent<BitCarouselTest>();

        component.WaitForAssertion(() => Assert.AreEqual(3, component.FindAll(".bit-csl-dot").Count));

        Assert.AreEqual("next", component.Find(".bit-csl-nbt").GetAttribute("data-bit-key-origin"));
        Assert.AreEqual("prev", component.Find(".bit-csl-pbt").GetAttribute("data-bit-key-origin"));
        Assert.IsTrue(component.FindAll(".bit-csl-dot").All(d => d.GetAttribute("data-bit-key-origin") == "dot"));
        Assert.IsTrue(component.FindAll(".bit-crsi").All(s => s.GetAttribute("data-bit-key-origin") == "slide"));
    }

    [TestMethod]
    public void BitCarouselShouldHandTheFocusOverWhenANextPrevButtonHidesItself()
    {
        var component = RenderComponent<BitCarouselTest>();

        component.WaitForAssertion(() => Assert.AreEqual(3, component.FindAll(".bit-csl-dot").Count));

        // The click focused the button it landed on.
        component.Find(".bit-csl").FocusIn();

        // A move that leaves the button in place keeps the focus where it is.
        component.Find(".bit-csl-nbt").Click();
        component.WaitForAssertion(() => Assert.AreEqual(1, component.Instance.Carousel.CurrentPage));
        Assert.AreEqual(0, FocusCalls());

        // The move onto the last page hides the button that made it, so the focus goes to the other one.
        component.Find(".bit-csl-nbt").Click();
        component.WaitForAssertion(() => Assert.AreEqual(2, component.Instance.Carousel.CurrentPage));
        component.WaitForAssertion(() => Assert.AreEqual(1, FocusCalls()));
    }

    [TestMethod]
    public void BitCarouselShouldNotPullTheFocusInWhenAClickDidNotFocusTheButton()
    {
        var component = RenderComponent<BitCarouselTest>();

        component.WaitForAssertion(() => Assert.AreEqual(3, component.FindAll(".bit-csl-dot").Count));

        // A click (or a tap in Safari) that does not focus the button leaves the focus outside the carousel.
        component.Find(".bit-csl-nbt").Click();
        component.WaitForAssertion(() => Assert.AreEqual(1, component.Instance.Carousel.CurrentPage));

        component.Find(".bit-csl-nbt").Click();
        component.WaitForAssertion(() => Assert.AreEqual(2, component.Instance.Carousel.CurrentPage));

        Assert.IsFalse(System.Threading.SpinWait.SpinUntil(() => FocusCalls() > 0, 300));
    }

    [TestMethod]
    public void BitCarouselShouldKeepASelectedPageRequestedWhileItHasNoPages()
    {
        var component = RenderComponent<BitCarouselBindingTest>();

        component.WaitForAssertion(() => Assert.AreEqual(1, component.Instance.Page));

        // The items are reloaded, and the page is asked for while they are gone.
        component.Render(parameters => parameters.Add(p => p.ItemsCount, 0));
        component.WaitForAssertion(() => Assert.AreEqual(0, component.Instance.Carousel.PagesCount));

        component.Render(parameters => parameters.Add(p => p.Page, 3));

        component.Render(parameters => parameters.Add(p => p.ItemsCount, 5));

        component.WaitForAssertion(() => Assert.AreEqual(2, component.Instance.Carousel.CurrentPage));
        Assert.AreEqual(3, component.Instance.Page);
    }

    [TestMethod]
    public void BitCarouselShouldKeepASelectedPageRequestedWhileItIsDisabled()
    {
        var component = RenderComponent<BitCarouselBindingTest>();

        component.WaitForAssertion(() => Assert.AreEqual(1, component.Instance.Page));

        component.Render(parameters => parameters.Add(p => p.Disabled, true));

        // A disabled carousel does not move, but it neither drops the request nor writes its page over it.
        component.Render(parameters => parameters.Add(p => p.Page, 3));

        Assert.AreEqual(0, component.Instance.Carousel.CurrentPage);
        Assert.AreEqual(3, component.Instance.Page);

        component.Render(parameters => parameters.Add(p => p.Disabled, false));

        component.WaitForAssertion(() => Assert.AreEqual(2, component.Instance.Carousel.CurrentPage));
        Assert.AreEqual(3, component.Instance.Page);
    }

    [TestMethod]
    public async Task BitCarouselShouldEndTheDragWhenThePointerIsCancelled()
    {
        var component = RenderComponent<BitCarouselTest>();

        component.WaitForAssertion(() => Assert.AreEqual(3, component.FindAll(".bit-csl-dot").Count));

        var container = component.Find(".bit-csl-cnt");

        await container.PointerDownAsync(new PointerEventArgs { ClientX = 200, ClientY = 100 });
        await container.TriggerEventAsync("onpointercancel", new PointerEventArgs());

        // A pointer that is no longer pressed does not drag the carousel when it moves on: its moves are not even
        // listened to any more.
        await Assert.ThrowsExactlyAsync<MissingEventHandlerException>(() => component.Find(".bit-csl-cnt").PointerMoveAsync(new PointerEventArgs { ClientX = 50, ClientY = 100, Buttons = 1 }));

        Assert.AreEqual(0, component.Instance.Carousel.CurrentPage);
    }

    [TestMethod]
    public void BitCarouselShouldRegisterTheDragThresholdForSwallowingTheClickThatEndsADrag()
    {
        var component = RenderComponent<BitCarouselTest>(parameters =>
        {
            parameters.Add(p => p.DragThreshold, 35);
        });

        component.WaitForAssertion(() =>
        {
            var invocation = Context.JSInterop.Invocations.Last(i => i.Identifier == "BitBlazorUI.Utils.registerPreventPointerDown");

            Assert.AreEqual(true, invocation.Arguments[1]);
            Assert.AreEqual(35, invocation.Arguments[2]);
            Assert.AreEqual("x", invocation.Arguments[3]);
        });

        // A vertical carousel is dragged along the other axis, which the click is measured along too.
        component.Render(parameters => parameters.Add(p => p.Vertical, true));

        component.WaitForAssertion(() =>
        {
            var invocation = Context.JSInterop.Invocations.Last(i => i.Identifier == "BitBlazorUI.Utils.registerPreventPointerDown");

            Assert.AreEqual("y", invocation.Arguments[3]);
        });
    }

    [TestMethod]
    public void BitCarouselParamsShouldHaveCorrectParamName()
    {
        Assert.AreEqual($"{nameof(BitParams)}.{nameof(BitCarousel)}", BitCarouselParams.ParamName);
    }

    [TestMethod]
    public void BitCarouselParamsShouldImplementIBitComponentParams()
    {
        var @params = new BitCarouselParams();

        Assert.IsInstanceOfType<IBitComponentParams>(@params);
        Assert.AreEqual(BitCarouselParams.ParamName, @params.Name);
    }

    [TestMethod]
    public void BitCarouselShouldApplyCascadingParametersFromBitParams()
    {
        var component = RenderCarouselInBitParams(new BitCarouselParams
        {
            Color = BitColor.Success,
            Size = BitSize.Large,
            Vertical = true,
            InfiniteScrolling = true,
            DotAriaLabel = "Page",
            Gap = "12px",
            AnimationDuration = 1,
        });

        var root = component.Find(".bit-csl");

        Assert.IsTrue(root.ClassList.Contains("bit-csl-suc"));
        Assert.IsTrue(root.ClassList.Contains("bit-csl-lg"));
        Assert.IsTrue(root.ClassList.Contains("bit-csl-vrt"));
        StringAssert.Contains(root.GetAttribute("style"), "--bit-csl-gap:12px");
        StringAssert.Contains(root.GetAttribute("style"), "--bit-csl-dur-full:1s");

        var carousel = component.FindComponent<BitCarousel>().Instance;

        Assert.IsTrue(carousel.InfiniteScrolling);

        component.WaitForAssertion(() => Assert.AreEqual("Page 1", component.FindAll(".bit-csl-dot")[0].GetAttribute("aria-label")));
    }

    [TestMethod]
    public void BitCarouselDirectParametersShouldOverrideCascadingParameters()
    {
        var component = RenderCarouselInBitParams(new BitCarouselParams
        {
            Color = BitColor.Success,
            Size = BitSize.Large,
            HideDots = true,
        }, builder =>
        {
            builder.AddAttribute(10, nameof(BitCarousel.Color), BitColor.Error);
            builder.AddAttribute(11, nameof(BitCarousel.HideDots), false);
        });

        var root = component.Find(".bit-csl");

        // What the carousel set for itself wins, and only what it left unset comes from the cascade.
        Assert.IsTrue(root.ClassList.Contains("bit-csl-err"));
        Assert.IsFalse(root.ClassList.Contains("bit-csl-suc"));
        Assert.IsTrue(root.ClassList.Contains("bit-csl-lg"));

        component.WaitForAssertion(() => Assert.AreEqual(3, component.FindAll(".bit-csl-dot").Count));
    }

    [TestMethod]
    public void BitCarouselParamsUpdateParametersShouldSetAllProperties()
    {
        var responsiveOptions = new[] { new BitCarouselResponsiveOption { Breakpoint = 600, VisibleItemsCount = 1 } };
        var classes = new BitCarouselClassStyles { Root = "root-class" };
        var styles = new BitCarouselClassStyles { Root = "color: red;" };
        var nextIcon = BitIconInfo.Css("next");
        var prevIcon = BitIconInfo.Css("prev");
        var pauseIcon = BitIconInfo.Css("pause");
        var playIcon = BitIconInfo.Css("play");
        RenderFragment<int> dotTemplate = index => builder => builder.AddContent(0, index);

        var @params = new BitCarouselParams
        {
            Accent = BitColorKind.Secondary,
            AnimationDuration = 1.5,
            AutoPlay = true,
            AutoPlayInterval = 3000,
            AutoPlayReverse = true,
            ButtonsPlacement = BitPlacement.Top,
            Classes = classes,
            Color = BitColor.Warning,
            DotAriaLabel = "Page",
            DotsAriaLabel = "Pages",
            DotsPlacement = BitPlacement.End,
            DotTemplate = dotTemplate,
            DragThreshold = 40,
            Fade = true,
            Gap = "1rem",
            HideDots = true,
            HideNextPrev = true,
            InfiniteScrolling = true,
            ItemAriaLabelFormat = "Photo {0}",
            NextAriaLabel = "Forwards",
            NextIcon = nextIcon,
            NextIconName = "Forward",
            NoDrag = true,
            NoKeyboard = true,
            PauseButtonAriaLabel = "Stop",
            PauseIcon = pauseIcon,
            PauseIconName = "Pause",
            PauseOnFocus = false,
            PauseOnHover = false,
            PlayButtonAriaLabel = "Start",
            PlayIcon = playIcon,
            PlayIconName = "Play",
            PrevAriaLabel = "Backwards",
            PrevIcon = prevIcon,
            PrevIconName = "Back",
            ResponsiveOptions = responsiveOptions,
            ScrollItemsCount = 2,
            ShowPlayPause = true,
            Size = BitSize.Small,
            StopOnInteraction = true,
            StopOnLastSlide = true,
            Styles = styles,
            Vertical = true,
            VisibleItemsCount = 3,
            VisibleItemsCountXs = 1,
            VisibleItemsCountSm = 2,
            VisibleItemsCountMd = 3,
            VisibleItemsCountLg = 4,
            VisibleItemsCountXl = 5,
            VisibleItemsCountXxl = 6,
            Wheel = true,
        };

        var carousel = new BitCarousel();

        @params.UpdateParameters(carousel);

        Assert.AreEqual(BitColorKind.Secondary, carousel.Accent);
        Assert.AreEqual(1.5, carousel.AnimationDuration);
        Assert.IsTrue(carousel.AutoPlay);
        Assert.AreEqual(3000, carousel.AutoPlayInterval);
        Assert.IsTrue(carousel.AutoPlayReverse);
        Assert.AreEqual(BitPlacement.Top, carousel.ButtonsPlacement);
        Assert.AreSame(classes, carousel.Classes);
        Assert.AreEqual(BitColor.Warning, carousel.Color);
        Assert.AreEqual("Page", carousel.DotAriaLabel);
        Assert.AreEqual("Pages", carousel.DotsAriaLabel);
        Assert.AreEqual(BitPlacement.End, carousel.DotsPlacement);
        Assert.AreSame(dotTemplate, carousel.DotTemplate);
        Assert.AreEqual(40, carousel.DragThreshold);
        Assert.IsTrue(carousel.Fade);
        Assert.AreEqual("1rem", carousel.Gap);
        Assert.IsTrue(carousel.HideDots);
        Assert.IsTrue(carousel.HideNextPrev);
        Assert.IsTrue(carousel.InfiniteScrolling);
        Assert.AreEqual("Photo {0}", carousel.ItemAriaLabelFormat);
        Assert.AreEqual("Forwards", carousel.NextAriaLabel);
        Assert.AreSame(nextIcon, carousel.NextIcon);
        Assert.AreEqual("Forward", carousel.NextIconName);
        Assert.IsTrue(carousel.NoDrag);
        Assert.IsTrue(carousel.NoKeyboard);
        Assert.AreEqual("Stop", carousel.PauseButtonAriaLabel);
        Assert.AreSame(pauseIcon, carousel.PauseIcon);
        Assert.AreEqual("Pause", carousel.PauseIconName);
        Assert.IsFalse(carousel.PauseOnFocus);
        Assert.IsFalse(carousel.PauseOnHover);
        Assert.AreEqual("Start", carousel.PlayButtonAriaLabel);
        Assert.AreSame(playIcon, carousel.PlayIcon);
        Assert.AreEqual("Play", carousel.PlayIconName);
        Assert.AreEqual("Backwards", carousel.PrevAriaLabel);
        Assert.AreSame(prevIcon, carousel.PrevIcon);
        Assert.AreEqual("Back", carousel.PrevIconName);
        Assert.AreSame(responsiveOptions, carousel.ResponsiveOptions);
        Assert.AreEqual(2, carousel.ScrollItemsCount);
        Assert.IsTrue(carousel.ShowPlayPause);
        Assert.AreEqual(BitSize.Small, carousel.Size);
        Assert.IsTrue(carousel.StopOnInteraction);
        Assert.IsTrue(carousel.StopOnLastSlide);
        Assert.AreSame(styles, carousel.Styles);
        Assert.IsTrue(carousel.Vertical);
        Assert.AreEqual(3, carousel.VisibleItemsCount);
        Assert.AreEqual(1, carousel.VisibleItemsCountXs);
        Assert.AreEqual(2, carousel.VisibleItemsCountSm);
        Assert.AreEqual(3, carousel.VisibleItemsCountMd);
        Assert.AreEqual(4, carousel.VisibleItemsCountLg);
        Assert.AreEqual(5, carousel.VisibleItemsCountXl);
        Assert.AreEqual(6, carousel.VisibleItemsCountXxl);
        Assert.IsTrue(carousel.Wheel);
    }

    [TestMethod]
    public void BitCarouselShouldRenderWithDefaultsOutsideBitParams()
    {
        var component = RenderComponent<BitCarouselTest>();

        var root = component.Find(".bit-csl");

        Assert.IsNull(component.Instance.Carousel.CascadingParameters);
        Assert.IsFalse(root.ClassList.Contains("bit-csl-vrt"));
        Assert.IsFalse(root.ClassList.Contains("bit-csl-lg"));
    }

    // A navigation key reaches the carousel from the browser (registerNavigationKeys), already filtered down
    // to a plain key that no control inside a slide consumes, with the marker of where it was pressed.
    private static Task PressKey(IRenderedComponent<BitCarouselTest> component, string key, string? origin = null, string? originId = null)
    {
        return component.InvokeAsync(() => component.Instance.Carousel._OnNavigationKey(key, origin, originId));
    }

    // The default chevron of the button at the right edge points right, and the one of the button at the left edge (the
    // right chevron turned) points left: the next button sits at the right edge unless the carousel is right to left.
    private static void AssertDefaultIconsPointTo(AngleSharp.Dom.IElement nextIcon, AngleSharp.Dom.IElement prevIcon, bool rtl)
    {
        var (rightEdgeIcon, leftEdgeIcon) = rtl ? (prevIcon, nextIcon) : (nextIcon, prevIcon);

        Assert.IsTrue(rightEdgeIcon.ClassList.Contains("bit-icon--ChevronRight"));
        Assert.IsFalse(rightEdgeIcon.ClassList.Contains("bit-ico-r180"));
        Assert.IsTrue(leftEdgeIcon.ClassList.Contains("bit-icon--ChevronRight"));
        Assert.IsTrue(leftEdgeIcon.ClassList.Contains("bit-ico-r180"));
    }

    // The markup drops the reference of an element a re-render keeps, and the carousel renders again as it lays itself
    // out, so the button a focus call was handed is told by the reference the carousel holds to it.
    private static string ButtonReferenceId(IRenderedComponent<BitCarouselTest> component, string field)
    {
        var reference = typeof(BitCarousel).GetField(field, BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(component.Instance.Carousel);

        return ((ElementReference)reference!).Id;
    }

    private string FocusedReferenceId(int call)
    {
        return ((ElementReference)Context.JSInterop.Invocations["Blazor._internal.domWrapper.focus"][call].Arguments[0]!).Id;
    }

    // The focus call lands on the renderer's thread while the test polls for it, so a read that races a write
    // to the log of invocations is simply taken as "not yet".
    private int FocusCalls()
    {
        try
        {
            return Context.JSInterop.Invocations["Blazor._internal.domWrapper.focus"].Count;
        }
        catch (InvalidOperationException)
        {
            return -1;
        }
    }

    private IRenderedComponent<BitParams> RenderCarouselInBitParams(BitCarouselParams @params, Action<Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder>? addAttributes = null)
    {
        return RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, new List<IBitComponentParams> { @params });
            parameters.AddChildContent(builder =>
            {
                builder.OpenComponent<BitCarousel>(0);
                addAttributes?.Invoke(builder);
                builder.AddAttribute(20, nameof(BitCarousel.ChildContent), (RenderFragment)(items =>
                {
                    for (int i = 0; i < 3; i++)
                    {
                        items.OpenComponent<BitCarouselItem>(0);
                        items.CloseComponent();
                    }
                }));
                builder.CloseComponent();
            });
        });
    }

    [TestMethod]
    public void BitCarouselShouldKeepASplattedAriaLabel()
    {
        var component = Context.Render(builder =>
        {
            builder.OpenComponent<BitCarousel>(0);
            builder.AddAttribute(1, "aria-label", "Featured");
            builder.AddAttribute(2, nameof(BitCarousel.ChildContent), (RenderFragment)(items =>
            {
                items.OpenComponent<BitCarouselItem>(0);
                items.CloseComponent();
            }));
            builder.CloseComponent();
        });

        Assert.AreEqual("Featured", component.Find(".bit-csl").GetAttribute("aria-label"));
    }
}
