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
}
