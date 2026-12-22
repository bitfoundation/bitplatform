using System.Collections.Generic;
using System.Linq;
using Bunit;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Buttons.MenuButton;

/// <summary>
/// Whether a menu reserves the check column (C2 of docs/plans/Performance/04-core-components.md): the menu's own render
/// asks each item once, rather than every item asking all of them, and the options keep the answer until one of them
/// changes - which an option turned checkable through its parameters alone, or one coming or going, still does, and the
/// others render again to line up with it.
/// </summary>
[TestClass]
public class BitMenuButtonCheckColumnTests : BunitTestContext
{
    [TestMethod]
    public void TheItemsShouldBeAskedWhetherTheyAreCheckableAFewTimesEachPerRender()
    {
        var asked = 0;
        var items = Enumerable.Range(0, 20).Select(i => new CheckModel { Label = $"Item {i}", Check = i == 19 }).ToList();
        var com = RenderComponent<BitMenuButton<CheckModel>>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Items, items);
            parameters.Add(p => p.NameSelectors, new BitMenuButtonNameSelectors<CheckModel>
            {
                Text = { Name = nameof(CheckModel.Label) },
                Checkable = { Selector = m => { asked++; return m.Check; } }
            });
        });
        Assert.AreEqual(20, com.FindAll(".bit-mnb-itm .bit-mnb-ick").Count, "Every row lines up with the checkable one.");

        asked = 0;
        com.Render(parameters => parameters.Add(p => p.Items, items));

        // Every item asking all twenty was four hundred.
        Assert.IsTrue(asked <= 20 * 4, $"{asked} reads for 20 items");
    }

    [TestMethod]
    public void AnOptionTurnedCheckableThroughItsParametersShouldReserveTheColumnForItsMenu()
    {
        var component = RenderComponent<BitMenuButtonCheckColumnTest>();
        Assert.IsNull(TopItem(component, "Copy").QuerySelector(".bit-mnb-ick"));

        component.Render(p => p.Add(c => c.GridCheckable, true));
        Assert.IsNotNull(TopItem(component, "Copy").QuerySelector(".bit-mnb-ick"));

        component.Render(p => p.Add(c => c.GridCheckable, false));
        Assert.IsNull(TopItem(component, "Copy").QuerySelector(".bit-mnb-ick"));
    }

    [TestMethod]
    public void ASubmenuOptionGivenARadioGroupThroughItsParametersShouldReserveTheColumnForItsSubmenu()
    {
        var component = RenderComponent<BitMenuButtonCheckColumnTest>();
        Assert.IsNull(SubmenuItem(component, "Bar").QuerySelector(".bit-mnb-ick"));

        component.Render(p => p.Add(c => c.LineGroup, "kind"));
        Assert.IsNotNull(SubmenuItem(component, "Bar").QuerySelector(".bit-mnb-ick"));
        Assert.IsNull(TopItem(component, "Copy").QuerySelector(".bit-mnb-ick"), "The top-level menu needs no column for it.");

        component.Render(p => p.Add(c => c.LineGroup, null));
        Assert.IsNull(SubmenuItem(component, "Bar").QuerySelector(".bit-mnb-ick"));
    }

    [TestMethod]
    public void ACheckableOptionComingAndGoingShouldReserveTheColumnAndGiveItUp()
    {
        var component = RenderComponent<BitMenuButtonCheckColumnTest>();

        component.Render(p => p.Add(c => c.ShowFind, true));
        Assert.IsNotNull(TopItem(component, "Copy").QuerySelector(".bit-mnb-ick"));

        component.Render(p => p.Add(c => c.ShowFind, false));
        Assert.IsNull(TopItem(component, "Copy").QuerySelector(".bit-mnb-ick"));
    }

    private static AngleSharp.Dom.IElement TopItem(IRenderedComponent<BitMenuButtonCheckColumnTest> component, string text)
        => component.FindAll(".bit-mnb-cal:not(.bit-mnb-sub) > ul > li > .bit-mnb-itm").Single(i => i.QuerySelector(".bit-mnb-btx")!.TextContent.Trim() == text);

    private static AngleSharp.Dom.IElement SubmenuItem(IRenderedComponent<BitMenuButtonCheckColumnTest> component, string text)
        => component.FindAll(".bit-mnb-sub .bit-mnb-itm").Single(i => i.TextContent.Contains(text));

    private class CheckModel
    {
        public string? Label { get; set; }

        public bool Check { get; set; }
    }
}
