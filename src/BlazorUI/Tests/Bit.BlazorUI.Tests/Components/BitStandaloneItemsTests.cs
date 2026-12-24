using System;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components;

/// <summary>
/// The items a list-like component renders for each of its items are components of their own (_BitDropdownItem,
/// _BitNavChild, ...), always handed their parent and their item by it. Written on their own, without either, they have
/// nothing to draw, so they render nothing rather than throw a NullReferenceException out of the render.
/// </summary>
[TestClass]
public class BitStandaloneItemsTests : BunitTestContext
{
    [TestMethod]
    public void AnItemWrittenWithoutItsParentShouldRenderNothing()
    {
        Assert.AreEqual(string.Empty, RenderComponent<_BitButtonGroupItem<BitButtonGroupItem>>().Markup.Trim());
        Assert.AreEqual(string.Empty, RenderComponent<_BitMenuButtonItem<BitMenuButtonItem>>().Markup.Trim());
        Assert.AreEqual(string.Empty, RenderComponent<_BitChoiceGroupItem<BitChoiceGroupItem<string>, string>>().Markup.Trim());
        Assert.AreEqual(string.Empty, RenderComponent<_BitDropdownItem<BitDropdownItem<string>, string>>().Markup.Trim());
        Assert.AreEqual(string.Empty, RenderComponent<_BitFileUploadItem>().Markup.Trim());
        Assert.AreEqual(string.Empty, RenderComponent<_BitTimelineItem<BitTimelineItem>>().Markup.Trim());
        Assert.AreEqual(string.Empty, RenderComponent<_BitNavChild<BitNavItem>>().Markup.Trim());
        Assert.AreEqual(string.Empty, RenderComponent<_BitNavBarItem<BitNavBarItem>>().Markup.Trim());
    }

    // An item renders only when what it draws changed, and one handed no item draws nothing: that is what it drew last,
    // so the very same item handed back to it is a change, which it draws again rather than stay empty.
    [TestMethod]
    public void AnItemTakenAwayAndHandedBackShouldRenderAgain()
    {
        BitDropdownItem<string>[] dropdownItems = [new() { Text = "One", Value = "1" }];
        var dropdown = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(p => p.Add(c => c.IsOpen, true).Add(c => c.Items, dropdownItems));
        TakeAwayAndHandBack(dropdown.FindComponent<_BitDropdownItem<BitDropdownItem<string>, string>>(), c => c.Item, dropdownItems[0]);

        BitChoiceGroupItem<string>[] choiceItems = [new() { Text = "One", Value = "1" }];
        var choiceGroup = RenderComponent<BitChoiceGroup<BitChoiceGroupItem<string>, string>>(p => p.Add(c => c.Items, choiceItems));
        TakeAwayAndHandBack(choiceGroup.FindComponent<_BitChoiceGroupItem<BitChoiceGroupItem<string>, string>>(), c => c.Item, choiceItems[0]);

        BitTimelineItem[] timelineItems = [new() { PrimaryText = "One" }];
        var timeline = RenderComponent<BitTimeline<BitTimelineItem>>(p => p.Add(c => c.Items, timelineItems));
        TakeAwayAndHandBack(timeline.FindComponent<_BitTimelineItem<BitTimelineItem>>(), c => c.Item, timelineItems[0]);

        BitNavItem[] navItems = [new() { Text = "One", Url = "/one" }];
        var nav = RenderComponent<BitNav<BitNavItem>>(p => p.Add(c => c.Items, navItems));
        TakeAwayAndHandBack(nav.FindComponent<_BitNavChild<BitNavItem>>(), c => c.Item, navItems[0]);

        BitFileInfo[] files = [new() { FileId = "1", Name = "one.txt", Size = 1 }];
        var fileUpload = RenderComponent<BitFileUpload>(p => p.Add(c => c.PreloadedFiles, files));
        var fileItem = fileUpload.FindComponent<_BitFileUploadItem>();
        TakeAwayAndHandBack(fileItem, c => c.Item, fileItem.Instance.Item);
    }

    private static void TakeAwayAndHandBack<TPart, TItem>(IRenderedComponent<TPart> part, System.Linq.Expressions.Expression<Func<TPart, TItem>> parameter, TItem item)
        where TPart : IComponent
    {
        var drawn = part.FindAll("*").Count;
        Assert.AreNotEqual(0, drawn, $"{typeof(TPart).Name} drew nothing of its item");

        part.Render(p => p.Add(parameter, default(TItem)!));
        Assert.AreEqual(string.Empty, part.Markup.Trim(), $"{typeof(TPart).Name} still draws the item taken away");

        part.Render(p => p.Add(parameter, item));
        Assert.HasCount(drawn, part.FindAll("*"), $"{typeof(TPart).Name} does not draw the item handed back");
    }
}
