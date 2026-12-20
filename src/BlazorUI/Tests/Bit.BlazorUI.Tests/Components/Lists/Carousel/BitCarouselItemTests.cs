using System.Linq;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Lists.Carousel;

/// <summary>
/// The BitCarouselItem on its own: the name it gives its slide, its own class, style and id beside the ones the carousel
/// gives it, its index and the first-slide marker as slides join and leave the carousel at run time, and which of the
/// attributes a page splats onto it are its own to rename and which are the carousel's to decide.
/// </summary>
[TestClass]
public class BitCarouselItemTests : BunitTestContext
{
    [TestInitialize]
    public void Init()
    {
        Services.AddScoped(_ => new BitPageVisibility(new TestJsRuntime()));
    }

    [TestMethod]
    public void BitCarouselItemShouldNameItsSlideWithItsOwnAriaLabelOverThePosition()
    {
        var component = RenderComponent<BitCarousel>(parameters =>
        {
            parameters.Add(p => p.ItemAriaLabelFormat, "Slide {0} from {1}");
            parameters.AddChildContent<BitCarouselItem>(item => item.Add(p => p.AriaLabel, "The aurora"));
            parameters.AddChildContent<BitCarouselItem>();
        });

        var items = component.FindAll(".bit-crsi");

        Assert.AreEqual("The aurora", items[0].GetAttribute("aria-label"));
        Assert.AreEqual("Slide 2 from 2", items[1].GetAttribute("aria-label"));
    }

    [TestMethod]
    public void BitCarouselItemShouldFallBackToTheDefaultNameWhenTheFormatCannotBeFilledIn()
    {
        var component = RenderComponent<BitCarousel>(parameters =>
        {
            parameters.Add(p => p.ItemAriaLabelFormat, "Slide {2}");
            parameters.AddChildContent<BitCarouselItem>();
            parameters.AddChildContent<BitCarouselItem>();
        });

        var items = component.FindAll(".bit-crsi");

        Assert.AreEqual("1 of 2", items[0].GetAttribute("aria-label"));
        Assert.AreEqual("2 of 2", items[1].GetAttribute("aria-label"));
    }

    [TestMethod]
    public void BitCarouselItemShouldAddItsOwnClassAndStyleAfterThoseTheCarouselGivesItsItems()
    {
        var component = RenderComponent<BitCarousel>(parameters =>
        {
            parameters.Add(p => p.Classes, new BitCarouselClassStyles { Item = "carousel-item" });
            parameters.Add(p => p.Styles, new BitCarouselClassStyles { Item = "color:blue" });
            parameters.AddChildContent<BitCarouselItem>(item => item.Add(p => p.Class, "own-item").Add(p => p.Style, "color:red"));
            parameters.AddChildContent<BitCarouselItem>();
        });

        var items = component.FindAll(".bit-crsi");

        Assert.IsTrue(items[0].ClassList.Contains("carousel-item"));
        Assert.IsTrue(items[0].ClassList.Contains("own-item"));

        // The slide's own style comes last, so it wins over the carousel's (and over the layout it computes).
        var style = items[0].GetAttribute("style")!;
        Assert.IsTrue(style.IndexOf("color:blue") >= 0);
        Assert.IsTrue(style.IndexOf("color:red") > style.IndexOf("color:blue"));

        Assert.IsTrue(items[1].ClassList.Contains("carousel-item"));
        Assert.IsFalse(items[1].ClassList.Contains("own-item"));
        Assert.IsFalse(items[1].GetAttribute("style")!.Contains("color:red"));
    }

    [TestMethod]
    public void BitCarouselItemShouldAlwaysRenderAnIdOfItsOwnOrTheOneItIsGiven()
    {
        var component = RenderComponent<BitCarousel>(parameters =>
        {
            parameters.AddChildContent<BitCarouselItem>(item => item.Add(p => p.Id, "hero"));
            parameters.AddChildContent<BitCarouselItem>();
            parameters.AddChildContent<BitCarouselItem>();
        });

        var ids = component.FindAll(".bit-crsi").Select(i => i.Id).ToArray();

        // The carousel tells the slide a focus came from by the id the browser reports for it.
        Assert.AreEqual("hero", ids[0]);
        Assert.IsTrue(ids.All(id => string.IsNullOrEmpty(id) is false));
        Assert.AreEqual(3, ids.Distinct().Count());
    }

    [TestMethod]
    public void BitCarouselItemShouldKnowItsIndexAndMarkOnlyTheFirstSlide()
    {
        var component = RenderComponent<BitCarouselItemTest>();

        var items = component.FindComponents<BitCarouselItem>();

        CollectionAssert.AreEqual(new[] { 0, 1, 2 }, items.Select(i => i.Instance.Index).ToArray());

        var slides = component.FindAll(".bit-crsi");

        Assert.IsTrue(slides[0].ClassList.Contains("bit-crsi-fst"));
        Assert.IsFalse(slides[1].ClassList.Contains("bit-crsi-fst"));
        Assert.IsFalse(slides[2].ClassList.Contains("bit-crsi-fst"));
    }

    [TestMethod]
    public void BitCarouselItemShouldJoinTheCarouselWhenItIsAddedAndLeaveItWhenItIsRemoved()
    {
        var component = RenderComponent<BitCarouselItemTest>();

        Assert.AreEqual(3, component.Instance.Carousel.ItemsCount);

        component.Render(p => p.Add(c => c.Keys, new[] { "a", "b", "c", "d" }));

        Assert.AreEqual(4, component.Instance.Carousel.ItemsCount);
        Assert.AreEqual(3, component.FindComponents<BitCarouselItem>().Single(i => i.Instance.Id == "slide-d").Instance.Index);

        // Taking the first slide away moves every slide after it one place up, and the marker of the first with it.
        component.Render(p => p.Add(c => c.Keys, new[] { "b", "c", "d" }));

        Assert.AreEqual(3, component.Instance.Carousel.ItemsCount);

        component.WaitForAssertion(() =>
        {
            var items = component.FindComponents<BitCarouselItem>();

            CollectionAssert.AreEqual(new[] { "slide-b", "slide-c", "slide-d" }, items.Select(i => i.Instance.Id).ToArray());
            CollectionAssert.AreEqual(new[] { 0, 1, 2 }, items.Select(i => i.Instance.Index).ToArray());

            var slides = component.FindAll(".bit-crsi");

            Assert.AreEqual("slide-b", slides[0].Id);
            Assert.IsTrue(slides[0].ClassList.Contains("bit-crsi-fst"));
            Assert.AreEqual("1 of 3", slides[0].GetAttribute("aria-label"));
            Assert.AreEqual("3 of 3", slides[2].GetAttribute("aria-label"));
        });
    }

    [TestMethod]
    public void BitCarouselItemShouldLetThePageRenameTheSlideButNotDecideWhetherItIsShown()
    {
        var component = Context.Render(builder =>
        {
            builder.OpenComponent<BitCarousel>(0);
            builder.AddAttribute(1, nameof(BitCarousel.ChildContent), (RenderFragment)(items =>
            {
                for (var i = 0; i < 2; i++)
                {
                    items.OpenComponent<BitCarouselItem>(0);
                    items.AddAttribute(1, "role", "listitem");
                    items.AddAttribute(2, "aria-roledescription", "photo");
                    items.AddAttribute(3, "aria-hidden", "false");
                    items.AddAttribute(4, "data-test", "slide");
                    items.CloseComponent();
                }
            }));
            builder.CloseComponent();
        });

        component.WaitForAssertion(() =>
        {
            var slides = component.FindAll(".bit-crsi");

            foreach (var slide in slides)
            {
                Assert.AreEqual("listitem", slide.GetAttribute("role"));
                Assert.AreEqual("photo", slide.GetAttribute("aria-roledescription"));
                Assert.AreEqual("slide", slide.GetAttribute("data-test"));
            }

            // Which slide is the one in view is the carousel's to say, whatever the page wrote.
            Assert.IsNull(slides[0].GetAttribute("aria-hidden"));
            Assert.IsFalse(slides[0].HasAttribute("inert"));
            Assert.AreEqual("true", slides[1].GetAttribute("aria-hidden"));
            Assert.IsTrue(slides[1].HasAttribute("inert"));
        });
    }

    [TestMethod]
    public void BitCarouselItemOutsideACarouselShouldRenderItsContentAsAShownSlideWithNoPosition()
    {
        var component = RenderComponent<BitCarouselItem>(parameters =>
        {
            parameters.AddChildContent("<p class=\"content\">Alone</p>");
        });

        var slide = component.Find(".bit-crsi");

        Assert.AreEqual("group", slide.GetAttribute("role"));
        Assert.AreEqual("slide", slide.GetAttribute("aria-roledescription"));
        Assert.AreEqual("Alone", slide.QuerySelector(".content")!.TextContent);

        // Without a carousel there is no count to name it by, and nothing to keep it out of view.
        Assert.IsNull(slide.GetAttribute("aria-label"));
        Assert.IsNull(slide.GetAttribute("aria-hidden"));
        Assert.IsFalse(slide.HasAttribute("inert"));
        Assert.IsTrue(slide.ClassList.Contains("bit-crsi-cur"));
    }
}
