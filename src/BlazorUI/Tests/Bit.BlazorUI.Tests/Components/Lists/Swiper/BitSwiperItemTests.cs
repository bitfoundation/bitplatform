using System.Linq;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Lists.Swiper;

/// <summary>
/// The BitSwiperItem on its own: the name it falls back to (and what it does with a format it cannot fill in), its own
/// class, style and id beside the ones the swiper gives it, its index as items join and leave the swiper at run time,
/// the attributes a page splats onto it, and that an item is never hidden the way a carousel's slide is.
/// </summary>
[TestClass]
public class BitSwiperItemTests : BunitTestContext
{
    [TestInitialize]
    public void Init()
    {
        Services.AddScoped(_ => new BitPageVisibility(new TestJsRuntime()));
    }

    [TestMethod]
    public void BitSwiperItemShouldFallBackToTheDefaultNameWhenTheFormatCannotBeFilledIn()
    {
        var component = RenderComponent<BitSwiperItemTest>(parameters =>
        {
            parameters.Add(p => p.ItemAriaLabelFormat, "Photo {2}");
        });

        var items = component.FindAll(".bit-swpi");

        Assert.AreEqual("1 of 3", items[0].GetAttribute("aria-label"));
        Assert.AreEqual("3 of 3", items[2].GetAttribute("aria-label"));
    }

    [TestMethod]
    public void BitSwiperItemShouldPreferItsOwnAriaLabelOverTheFormat()
    {
        var component = RenderComponent<BitSwiper>(parameters =>
        {
            parameters.Add(p => p.ItemAriaLabelFormat, "Photo {0} of {1}");
            parameters.AddChildContent<BitSwiperItem>(item => item.Add(p => p.AriaLabel, "The aurora"));
            parameters.AddChildContent<BitSwiperItem>();
        });

        var items = component.FindAll(".bit-swpi");

        Assert.AreEqual("The aurora", items[0].GetAttribute("aria-label"));
        Assert.AreEqual("Photo 2 of 2", items[1].GetAttribute("aria-label"));
    }

    [TestMethod]
    public void BitSwiperItemShouldAddItsOwnClassAndStyleAfterThoseTheSwiperGivesItsItems()
    {
        var component = RenderComponent<BitSwiper>(parameters =>
        {
            parameters.Add(p => p.Classes, new BitSwiperClassStyles { Item = "swiper-item" });
            parameters.Add(p => p.Styles, new BitSwiperClassStyles { Item = "color:blue" });
            parameters.AddChildContent<BitSwiperItem>(item => item.Add(p => p.Class, "own-item").Add(p => p.Style, "color:red"));
            parameters.AddChildContent<BitSwiperItem>();
        });

        var items = component.FindAll(".bit-swpi");

        Assert.IsTrue(items[0].ClassList.Contains("swiper-item"));
        Assert.IsTrue(items[0].ClassList.Contains("own-item"));

        // The item's own style comes last, so it wins over the swiper's.
        var style = items[0].GetAttribute("style")!;
        Assert.IsTrue(style.IndexOf("color:blue") >= 0);
        Assert.IsTrue(style.IndexOf("color:red") > style.IndexOf("color:blue"));

        Assert.IsTrue(items[1].ClassList.Contains("swiper-item"));
        Assert.IsFalse(items[1].ClassList.Contains("own-item"));
        Assert.AreEqual("color:blue", items[1].GetAttribute("style"));
    }

    [TestMethod]
    public void BitSwiperItemShouldRenderAnIdOnlyWhenItIsGivenOne()
    {
        var component = RenderComponent<BitSwiper>(parameters =>
        {
            parameters.AddChildContent<BitSwiperItem>(item => item.Add(p => p.Id, "first"));
            parameters.AddChildContent<BitSwiperItem>();
        });

        var items = component.FindAll(".bit-swpi");

        Assert.AreEqual("first", items[0].Id);
        Assert.IsFalse(items[1].HasAttribute("id"));
    }

    [TestMethod]
    public void BitSwiperItemShouldJoinTheSwiperWhenItIsAddedAndLeaveItWhenItIsRemoved()
    {
        var component = RenderComponent<BitSwiperItemTest>();

        CollectionAssert.AreEqual(new[] { 0, 1, 2 }, component.FindComponents<BitSwiperItem>().Select(i => i.Instance.Index).ToArray());

        component.Render(p => p.Add(c => c.Keys, new[] { "a", "b", "c", "d" }));

        Assert.AreEqual(4, component.Instance.Swiper.ItemsCount);
        Assert.AreEqual(3, component.FindComponents<BitSwiperItem>().Single(i => i.Instance.Id == "item-d").Instance.Index);

        // Taking the first item away moves every item after it one place up.
        component.Render(p => p.Add(c => c.Keys, new[] { "b", "c", "d" }));

        Assert.AreEqual(3, component.Instance.Swiper.ItemsCount);

        var items = component.FindComponents<BitSwiperItem>();

        CollectionAssert.AreEqual(new[] { "item-b", "item-c", "item-d" }, items.Select(i => i.Instance.Id).ToArray());
        CollectionAssert.AreEqual(new[] { 0, 1, 2 }, items.Select(i => i.Instance.Index).ToArray());

        var elements = component.FindAll(".bit-swpi");

        Assert.AreEqual("1 of 3", elements[0].GetAttribute("aria-label"));
        Assert.AreEqual("3 of 3", elements[2].GetAttribute("aria-label"));
    }

    [TestMethod]
    public void BitSwiperItemShouldKeepTheAttributesThePageSplatsOnIt()
    {
        var component = Context.Render(builder =>
        {
            builder.OpenComponent<BitSwiper>(0);
            builder.AddAttribute(1, nameof(BitSwiper.ChildContent), (RenderFragment)(items =>
            {
                items.OpenComponent<BitSwiperItem>(0);
                items.AddAttribute(1, "role", "listitem");
                items.AddAttribute(2, "aria-roledescription", "photo");
                items.AddAttribute(3, "aria-label", "Sunset");
                items.AddAttribute(4, "data-test", "item");
                items.CloseComponent();
            }));
            builder.CloseComponent();
        });

        var item = component.Find(".bit-swpi");

        Assert.AreEqual("listitem", item.GetAttribute("role"));
        Assert.AreEqual("photo", item.GetAttribute("aria-roledescription"));
        Assert.AreEqual("Sunset", item.GetAttribute("aria-label"));
        Assert.AreEqual("item", item.GetAttribute("data-test"));
    }

    [TestMethod]
    public void BitSwiperItemShouldNeverBeHiddenOrMadeInertWhileItIsNotTheCurrentOne()
    {
        var component = RenderComponent<BitSwiperItemTest>();

        foreach (var item in component.FindAll(".bit-swpi"))
        {
            // Every item of a swiper is on screen or one scroll away from it, so each stays readable and reachable.
            Assert.IsNull(item.GetAttribute("aria-hidden"));
            Assert.IsFalse(item.HasAttribute("inert"));
            Assert.AreEqual("group", item.GetAttribute("role"));
            Assert.AreEqual("slide", item.GetAttribute("aria-roledescription"));
        }
    }

    [TestMethod]
    public void BitSwiperItemOutsideASwiperShouldRenderItsContentWithNoPosition()
    {
        var component = RenderComponent<BitSwiperItem>(parameters =>
        {
            parameters.AddChildContent("<p class=\"content\">Alone</p>");
        });

        var item = component.Find(".bit-swpi");

        Assert.AreEqual("Alone", item.QuerySelector(".content")!.TextContent);
        Assert.AreEqual(0, component.Instance.Index);

        // Without a swiper there is no count to name it by, nor a current item to be.
        Assert.IsNull(item.GetAttribute("aria-label"));
        Assert.IsFalse(item.ClassList.Contains("bit-swpi-cur"));
    }
}
