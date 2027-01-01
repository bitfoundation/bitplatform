using System;
using System.Linq;
using System.Threading.Tasks;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Surfaces.Tooltip;

[TestClass]
public class BitTooltipTests : BunitTestContext
{
    private static RenderFragment Markup(string html) => builder => builder.AddMarkupContent(0, html);

    private static PointerEventArgs Mouse() => new() { PointerType = "mouse" };

    private static PointerEventArgs Touch() => new() { PointerType = "touch" };

    private static void Tap(IRenderedComponent<BitTooltip> component)
    {
        component.Find(".bit-ttp").TriggerEvent("onpointerenter", Touch());
        component.Find(".bit-ttp").TriggerEvent("onpointerdown", Touch());
        component.Find(".bit-ttp").TriggerEvent("onpointerup", Touch());
        component.Find(".bit-ttp").TriggerEvent("onpointerleave", Touch());
    }

    // A wait for a render that a delay of the tooltip makes returns while the rest of that delay's work still holds
    // the dispatcher, where an event sent right away would only be queued - and asserted on before it is handled.
    private static Task SettleAsync(IRenderedComponent<BitTooltip> component) => component.InvokeAsync(() => { });



    [TestMethod]
    public void BitTooltipShouldKeepTheIdItsScriptFindsItByOverASplattedOne()
    {
        // The script finds the anchor by the id the component knows, so an id passed among the attributes does not
        // replace it.
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "This is a tooltip");
            parameters.Add(p => p.HtmlAttributes, new System.Collections.Generic.Dictionary<string, object> { ["id"] = "splatted" });
        });

        Assert.AreEqual(component.Instance.UniqueId, component.Find(".bit-ttp").Id);
    }

    [TestMethod]
    public void BitTooltipShouldRenderTextAndRespectDefaultShown()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "This is a tooltip");
        });

        var wrapper = component.Find(".bit-ttp-wrp");

        // By default tooltip should not be visible
        Assert.IsFalse(wrapper.ClassList.Contains("bit-ttp-vis"));
        Assert.IsTrue(component.Find(".bit-ttp-ctn").TextContent.Contains("This is a tooltip"));

        var component2 = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Shown tooltip");
            parameters.Add(p => p.DefaultShown, true);
        });

        var wrapper2 = component2.Find(".bit-ttp-wrp");

        Assert.IsTrue(wrapper2.ClassList.Contains("bit-ttp-vis"));
    }

    [TestMethod]
    public void BitTooltipShouldRenderTemplateContent()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Template, Markup("<span class=\"tpl\">TemplateContent</span>"));
        });

        var tooltip = component.Find(".bit-ttp-ctn");

        Assert.IsTrue(tooltip.OuterHtml.Contains("TemplateContent"));
    }

    [TestMethod]
    public void BitTooltipTemplateShouldWinOverText()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "PlainText");
            parameters.Add(p => p.Template, Markup("<span>TemplateContent</span>"));
        });

        var tooltip = component.Find(".bit-ttp-ctn");

        Assert.IsTrue(tooltip.TextContent.Contains("TemplateContent"));
        Assert.IsFalse(tooltip.TextContent.Contains("PlainText"));
    }

    [TestMethod]
    public void BitTooltipShouldRenderAnchorWhenProvided()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Anchor, Markup("<button class=\"anchor-btn\">Anchor</button>"));
        });

        var anchor = component.Find(".anchor-btn");

        Assert.IsNotNull(anchor);
        Assert.IsTrue(anchor.OuterHtml.Contains("Anchor"));
    }

    [TestMethod]
    public void BitTooltipAnchorShouldWinOverChildContent()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.AddChildContent("<button class=\"child\">Child</button>");
            parameters.Add(p => p.Anchor, Markup("<button class=\"anchor-btn\">Anchor</button>"));
        });

        Assert.AreEqual(1, component.FindAll(".anchor-btn").Count);
        Assert.AreEqual(0, component.FindAll(".child").Count);
    }



    // Every side crossed with every alignment. The two are handed to the stylesheet as they are - a class for the
    // side and one for the alignment along the axis that side leaves free - so a logical value stays logical for
    // the browser to read against the direction. The alignment of a tooltip beside its anchor runs top to bottom,
    // so Start and End are its Top and Bottom there. A physical alignment only means anything on its own axis, so
    // off it - like Center and the two combined values, which name no edge - it centers the tooltip.
    [TestMethod]
    [DataRow(BitPlacement.Top, BitPlacement.Center, "bit-ttp-top", "bit-ttp-ahc")]
    [DataRow(BitPlacement.Top, BitPlacement.Start, "bit-ttp-top", "bit-ttp-ast")]
    [DataRow(BitPlacement.Top, BitPlacement.End, "bit-ttp-top", "bit-ttp-aen")]
    [DataRow(BitPlacement.Bottom, BitPlacement.Center, "bit-ttp-btm", "bit-ttp-ahc")]
    [DataRow(BitPlacement.Bottom, BitPlacement.Start, "bit-ttp-btm", "bit-ttp-ast")]
    [DataRow(BitPlacement.Bottom, BitPlacement.End, "bit-ttp-btm", "bit-ttp-aen")]
    [DataRow(BitPlacement.Start, BitPlacement.Center, "bit-ttp-sta", "bit-ttp-avc")]
    [DataRow(BitPlacement.Start, BitPlacement.Start, "bit-ttp-sta", "bit-ttp-atp")]
    [DataRow(BitPlacement.Start, BitPlacement.End, "bit-ttp-sta", "bit-ttp-abm")]
    [DataRow(BitPlacement.End, BitPlacement.Center, "bit-ttp-end", "bit-ttp-avc")]
    [DataRow(BitPlacement.End, BitPlacement.Start, "bit-ttp-end", "bit-ttp-atp")]
    [DataRow(BitPlacement.End, BitPlacement.End, "bit-ttp-end", "bit-ttp-abm")]
    [DataRow(BitPlacement.Left, BitPlacement.Center, "bit-ttp-lft", "bit-ttp-avc")]
    [DataRow(BitPlacement.Left, BitPlacement.Start, "bit-ttp-lft", "bit-ttp-atp")]
    [DataRow(BitPlacement.Left, BitPlacement.End, "bit-ttp-lft", "bit-ttp-abm")]
    [DataRow(BitPlacement.Right, BitPlacement.Center, "bit-ttp-rgt", "bit-ttp-avc")]
    [DataRow(BitPlacement.Right, BitPlacement.Start, "bit-ttp-rgt", "bit-ttp-atp")]
    [DataRow(BitPlacement.Right, BitPlacement.End, "bit-ttp-rgt", "bit-ttp-abm")]
    [DataRow(BitPlacement.Top, BitPlacement.Left, "bit-ttp-top", "bit-ttp-alf")]
    [DataRow(BitPlacement.Top, BitPlacement.Right, "bit-ttp-top", "bit-ttp-arg")]
    [DataRow(BitPlacement.Bottom, BitPlacement.Left, "bit-ttp-btm", "bit-ttp-alf")]
    [DataRow(BitPlacement.Bottom, BitPlacement.Right, "bit-ttp-btm", "bit-ttp-arg")]
    [DataRow(BitPlacement.Left, BitPlacement.Top, "bit-ttp-lft", "bit-ttp-atp")]
    [DataRow(BitPlacement.Left, BitPlacement.Bottom, "bit-ttp-lft", "bit-ttp-abm")]
    [DataRow(BitPlacement.Right, BitPlacement.Top, "bit-ttp-rgt", "bit-ttp-atp")]
    [DataRow(BitPlacement.Right, BitPlacement.Bottom, "bit-ttp-rgt", "bit-ttp-abm")]
    [DataRow(BitPlacement.Start, BitPlacement.Top, "bit-ttp-sta", "bit-ttp-atp")]
    [DataRow(BitPlacement.End, BitPlacement.Bottom, "bit-ttp-end", "bit-ttp-abm")]
    [DataRow(BitPlacement.Top, BitPlacement.Top, "bit-ttp-top", "bit-ttp-ahc")]
    [DataRow(BitPlacement.Top, BitPlacement.Bottom, "bit-ttp-top", "bit-ttp-ahc")]
    [DataRow(BitPlacement.Bottom, BitPlacement.Bottom, "bit-ttp-btm", "bit-ttp-ahc")]
    [DataRow(BitPlacement.Left, BitPlacement.Left, "bit-ttp-lft", "bit-ttp-avc")]
    [DataRow(BitPlacement.Left, BitPlacement.Right, "bit-ttp-lft", "bit-ttp-avc")]
    [DataRow(BitPlacement.Right, BitPlacement.Right, "bit-ttp-rgt", "bit-ttp-avc")]
    [DataRow(BitPlacement.Start, BitPlacement.Left, "bit-ttp-sta", "bit-ttp-avc")]
    [DataRow(BitPlacement.End, BitPlacement.Right, "bit-ttp-end", "bit-ttp-avc")]
    [DataRow(BitPlacement.Top, BitPlacement.TopAndBottom, "bit-ttp-top", "bit-ttp-ahc")]
    [DataRow(BitPlacement.Top, BitPlacement.StartAndEnd, "bit-ttp-top", "bit-ttp-ahc")]
    [DataRow(BitPlacement.Start, BitPlacement.StartAndEnd, "bit-ttp-sta", "bit-ttp-avc")]
    [DataRow(BitPlacement.Start, BitPlacement.TopAndBottom, "bit-ttp-sta", "bit-ttp-avc")]
    public void BitTooltipShouldRespectSideAndAlignment(BitPlacement side, BitPlacement alignment, string sideClass, string alignmentClass)
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.Placement, side);
            parameters.Add(p => p.Alignment, alignment);
        });

        var wrapper = component.Find(".bit-ttp-wrp");

        Assert.IsTrue(wrapper.ClassList.Contains(sideClass), sideClass);
        Assert.IsTrue(wrapper.ClassList.Contains(alignmentClass), alignmentClass);
    }

    // The two sides that name no single edge are not meaningful for a tooltip, so they leave it where an
    // unset Placement would put it rather than dropping the placement class altogether.
    [TestMethod]
    [DataRow(BitPlacement.TopAndBottom)]
    [DataRow(BitPlacement.StartAndEnd)]
    public void BitTooltipShouldFallBackToTheTopForACombinedSide(BitPlacement side)
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.Placement, side);
        });

        Assert.IsTrue(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-top"));
    }

    [TestMethod]
    public void BitTooltipShouldChangePositionClassWhenPositionChanges()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
        });

        Assert.IsTrue(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-top"));

        component.Render(parameters => parameters.Add(p => p.Placement, BitPlacement.Bottom));

        Assert.IsTrue(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-btm"));
    }



    [TestMethod]
    public void BitTooltipShouldRenderArrowUnlessHidden()
    {
        var component = RenderComponent<BitTooltip>(parameters => parameters.Add(p => p.Text, "Tip"));

        Assert.AreEqual(1, component.FindAll(".bit-ttp-arw").Count);

        component.Render(parameters => parameters.Add(p => p.HideArrow, true));

        Assert.AreEqual(0, component.FindAll(".bit-ttp-arw").Count);
    }



    [TestMethod]
    [DataRow(BitColor.Primary, "bit-ttp-pri")]
    [DataRow(BitColor.Secondary, "bit-ttp-sec")]
    [DataRow(BitColor.Tertiary, "bit-ttp-ter")]
    [DataRow(BitColor.Info, "bit-ttp-inf")]
    [DataRow(BitColor.Success, "bit-ttp-suc")]
    [DataRow(BitColor.Warning, "bit-ttp-wrn")]
    [DataRow(BitColor.SevereWarning, "bit-ttp-swr")]
    [DataRow(BitColor.Error, "bit-ttp-err")]
    [DataRow(BitColor.PrimaryBackground, "bit-ttp-pbg")]
    [DataRow(BitColor.SecondaryBackground, "bit-ttp-sbg")]
    [DataRow(BitColor.TertiaryBackground, "bit-ttp-tbg")]
    [DataRow(BitColor.PrimaryForeground, "bit-ttp-pfg")]
    [DataRow(BitColor.SecondaryForeground, "bit-ttp-sfg")]
    [DataRow(BitColor.TertiaryForeground, "bit-ttp-tfg")]
    [DataRow(BitColor.PrimaryBorder, "bit-ttp-pbr")]
    [DataRow(BitColor.SecondaryBorder, "bit-ttp-sbr")]
    [DataRow(BitColor.TertiaryBorder, "bit-ttp-tbr")]
    public void BitTooltipShouldRespectColor(BitColor color, string expectedClass)
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.Color, color);
        });

        Assert.IsTrue(component.Find(".bit-ttp").ClassList.Contains(expectedClass));
    }

    [TestMethod]
    [DataRow(BitSize.Small, "bit-ttp-sm")]
    [DataRow(BitSize.Medium, "bit-ttp-md")]
    [DataRow(BitSize.Large, "bit-ttp-lg")]
    public void BitTooltipShouldRespectSize(BitSize size, string expectedClass)
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.Size, size);
        });

        Assert.IsTrue(component.Find(".bit-ttp").ClassList.Contains(expectedClass));
    }

    [TestMethod]
    public void BitTooltipShouldRenderNoColorOrSizeClassByDefault()
    {
        var component = RenderComponent<BitTooltip>(parameters => parameters.Add(p => p.Text, "Tip"));

        var css = component.Find(".bit-ttp").ClassList;

        Assert.IsFalse(css.Contains("bit-ttp-pri"));
        Assert.IsFalse(css.Contains("bit-ttp-sm"));
        Assert.IsFalse(css.Contains("bit-ttp-md"));
        Assert.IsFalse(css.Contains("bit-ttp-lg"));
    }

    [TestMethod]
    public void BitTooltipShouldRespectInteractiveAndNoAnimation()
    {
        var component = RenderComponent<BitTooltip>(parameters => parameters.Add(p => p.Text, "Tip"));

        // Hoverable by default, which is what WCAG 1.4.13 asks of content shown on hover.
        Assert.IsTrue(component.Find(".bit-ttp").ClassList.Contains("bit-ttp-itr"));
        Assert.IsFalse(component.Find(".bit-ttp").ClassList.Contains("bit-ttp-nan"));

        component.Render(parameters =>
        {
            parameters.Add(p => p.Interactive, false);
            parameters.Add(p => p.NoAnimation, true);
        });

        Assert.IsFalse(component.Find(".bit-ttp").ClassList.Contains("bit-ttp-itr"));
        Assert.IsTrue(component.Find(".bit-ttp").ClassList.Contains("bit-ttp-nan"));
    }

    [TestMethod]
    public void BitTooltipShouldRenderTheMeasurementsAsCustomProperties()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.Offset, 24);
            parameters.Add(p => p.ArrowSize, 18);
            parameters.Add(p => p.MaxWidth, "10rem");
        });

        var style = component.Find(".bit-ttp").GetAttribute("style");

        StringAssert.Contains(style, "--bit-ttp-offset:24px");
        StringAssert.Contains(style, "--bit-ttp-arrow-size:18px");
        StringAssert.Contains(style, "--bit-ttp-max-width:10rem");
    }

    [TestMethod]
    public void BitTooltipShouldRebuildTheMeasurementsWhenTheyChange()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.MaxWidth, "10rem");
        });

        StringAssert.Contains(component.Find(".bit-ttp").GetAttribute("style"), "--bit-ttp-max-width:10rem");

        component.Render(parameters => parameters.Add(p => p.MaxWidth, "none"));

        StringAssert.Contains(component.Find(".bit-ttp").GetAttribute("style"), "--bit-ttp-max-width:none");
    }

    [TestMethod]
    public void BitTooltipShouldNotRenderTheMeasurementsWhenNotAsked()
    {
        var component = RenderComponent<BitTooltip>(parameters => parameters.Add(p => p.Text, "Tip"));

        var style = component.Find(".bit-ttp").GetAttribute("style") ?? string.Empty;

        Assert.IsFalse(style.Contains("--bit-ttp-offset"));
        Assert.IsFalse(style.Contains("--bit-ttp-arrow-size"));
        Assert.IsFalse(style.Contains("--bit-ttp-max-width"));
    }



    [TestMethod]
    public void BitTooltipShouldCarryTheTooltipRoleAndDescribeItsAnchor()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
        });

        var root = component.Find(".bit-ttp");
        var tooltip = component.Find(".bit-ttp-ctn");

        Assert.AreEqual("tooltip", tooltip.GetAttribute("role"));
        Assert.IsFalse(string.IsNullOrEmpty(tooltip.Id));

        // The description is there before the tooltip is, so a screen reader has the text the moment the
        // anchor is reached rather than racing the render that shows it.
        Assert.AreEqual(tooltip.Id, root.GetAttribute("aria-describedby"));

        component.Find(".bit-ttp").TriggerEvent("onpointerenter", Mouse());

        Assert.AreEqual(component.Find(".bit-ttp-ctn").Id, component.Find(".bit-ttp").GetAttribute("aria-describedby"));
    }

    [TestMethod]
    public void BitTooltipWithoutContentShouldDescribeNothing()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.DefaultShown, true);
        });

        Assert.IsNull(component.Find(".bit-ttp").GetAttribute("aria-describedby"));
    }

    [TestMethod]
    public void BitTooltipShouldRespectId()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Id, "the-tip");
            parameters.Add(p => p.Text, "Tip");
        });

        Assert.AreEqual("the-tip-ttp", component.Find(".bit-ttp-ctn").Id);
    }

    [TestMethod]
    public void BitTooltipShouldRespectTabIndex()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.TabIndex, "0");
        });

        Assert.AreEqual("0", component.Find(".bit-ttp").GetAttribute("tabindex"));
    }



    [TestMethod]
    public void BitTooltipShouldShowOnPointerEnterAndHideOnPointerLeave()
    {
        var component = RenderComponent<BitTooltip>(parameters => parameters.Add(p => p.Text, "Tip"));

        var root = component.Find(".bit-ttp");

        root.TriggerEvent("onpointerenter", Mouse());
        Assert.IsTrue(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));

        component.Find(".bit-ttp").TriggerEvent("onpointerleave", Mouse());
        Assert.IsFalse(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
    }

    [TestMethod]
    public void BitTooltipShowOnHoverFalseShouldIgnoreThePointer()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.ShowOnHover, false);
        });

        component.Find(".bit-ttp").TriggerEvent("onpointerenter", Mouse());

        Assert.IsFalse(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
    }

    [TestMethod]
    public void BitTooltipShouldShowOnFocusByDefault()
    {
        var component = RenderComponent<BitTooltip>(parameters => parameters.Add(p => p.Text, "Tip"));

        component.Find(".bit-ttp").TriggerEvent("onfocusin", new FocusEventArgs());
        Assert.IsTrue(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));

        component.Find(".bit-ttp").TriggerEvent("onfocusout", new FocusEventArgs());
        Assert.IsFalse(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
    }

    [TestMethod]
    public void BitTooltipShowOnFocusFalseShouldIgnoreTheKeyboard()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.ShowOnFocus, false);
        });

        component.Find(".bit-ttp").TriggerEvent("onfocusin", new FocusEventArgs());

        Assert.IsFalse(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
    }

    [TestMethod]
    public void BitTooltipShowOnClickShouldToggleVisibilityOnPointerUp()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Click tooltip");
            parameters.Add(p => p.ShowOnClick, true);
        });

        var root = component.Find(".bit-ttp");
        var wrapper = component.Find(".bit-ttp-wrp");

        // initial hidden
        Assert.IsFalse(wrapper.ClassList.Contains("bit-ttp-vis"));

        // trigger pointer up (click)
        root.TriggerEvent("onpointerup", new PointerEventArgs());

        // after click it should be visible
        wrapper = component.Find(".bit-ttp-wrp");
        Assert.IsTrue(wrapper.ClassList.Contains("bit-ttp-vis"));

        // trigger again to hide
        component.Find(".bit-ttp").TriggerEvent("onpointerup", new PointerEventArgs());

        wrapper = component.Find(".bit-ttp-wrp");
        Assert.IsFalse(wrapper.ClassList.Contains("bit-ttp-vis"));
    }

    [TestMethod]
    public void BitTooltipShouldIgnoreTheSecondaryButton()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.ShowOnClick, true);
        });

        component.Find(".bit-ttp").TriggerEvent("onpointerup", new PointerEventArgs { Button = 2 });

        Assert.IsFalse(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
    }

    [TestMethod]
    public void BitTooltipShowOnClickFalseShouldIgnoreThePointerUp()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.ShowOnHover, false);
            parameters.Add(p => p.ShowOnFocus, false);
        });

        component.Find(".bit-ttp").TriggerEvent("onpointerup", new PointerEventArgs());

        Assert.IsFalse(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
    }



    [TestMethod]
    public void BitTooltipShownByATouchShouldSurviveTheLeaveThatFollowsIt()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            // The timer that hides a tooltip shown by a touch is turned off, so this test is about
            // the leave alone.
            parameters.Add(p => p.TouchHideDelay, 0);
        });

        component.Find(".bit-ttp").TriggerEvent("onpointerenter", Touch());
        Assert.IsTrue(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));

        component.Find(".bit-ttp").TriggerEvent("onpointerleave", Touch());
        Assert.IsTrue(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
    }

    [TestMethod]
    public void BitTooltipShownByATouchShouldHideItselfAfterTheTouchHideDelay()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.TouchHideDelay, 50);
        });

        component.Find(".bit-ttp").TriggerEvent("onpointerenter", Touch());

        component.WaitForAssertion(() =>
            Assert.IsFalse(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis")));
    }



    [TestMethod]
    public void BitTooltipShouldWaitOutTheShowDelay()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            // Long enough that the assertion below is not racing the delay it is there to prove: a
            // very short one could elapse between the trigger and the read on a loaded machine.
            parameters.Add(p => p.ShowDelay, 200);
        });

        component.Find(".bit-ttp").TriggerEvent("onpointerenter", Mouse());

        Assert.IsFalse(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));

        component.WaitForAssertion(
            () => Assert.IsTrue(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis")),
            TimeSpan.FromSeconds(5));
    }

    [TestMethod]
    public async Task BitTooltipShouldCancelAPendingShowWhenThePointerLeavesFirst()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            // Long enough that the leave lands well inside it on a loaded machine too: a delay that runs out between
            // the two events has its show either land before the leave (which proves nothing) or, already past its
            // wait when the leave cancels it, land after it.
            parameters.Add(p => p.ShowDelay, 200);
        });

        component.Find(".bit-ttp").TriggerEvent("onpointerenter", Mouse());
        component.Find(".bit-ttp").TriggerEvent("onpointerleave", Mouse());

        // Well past the delay: a show that was not cancelled would have landed by now.
        await Task.Delay(500);

        Assert.IsFalse(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
    }

    [TestMethod]
    public async Task BitTooltipShouldCancelAPendingHideWhenThePointerComesBack()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            // Long enough that the pointer comes back well inside it on a loaded machine too (see the pending show
            // above).
            parameters.Add(p => p.HideDelay, 200);
        });

        component.Find(".bit-ttp").TriggerEvent("onpointerenter", Mouse());
        component.Find(".bit-ttp").TriggerEvent("onpointerleave", Mouse());
        component.Find(".bit-ttp").TriggerEvent("onpointerenter", Mouse());

        // Well past the delay: a hide that was not cancelled would have landed by now.
        await Task.Delay(500);

        Assert.IsTrue(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
    }

    [TestMethod]
    public async Task BitTooltipShouldNotShowWhenThePointerLeftOnceTheShowDelayHadRunOut()
    {
        // A delay can run out while its continuation still waits for the dispatcher - behind the very handler of the
        // leave, here - and the leave then cancels a delay that is already over, which no longer stops it: the show it
        // called off must not land anyway.
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.ShowDelay, 1);
        });

        await component.InvokeAsync(() =>
        {
            component.Find(".bit-ttp").TriggerEvent("onpointerenter", Mouse());
            System.Threading.Thread.Sleep(100);
            component.Find(".bit-ttp").TriggerEvent("onpointerleave", Mouse());
        });

        // Queued behind the continuation, so it has run by now.
        await component.InvokeAsync(() => { });

        Assert.IsFalse(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
    }

    [TestMethod]
    public async Task BitTooltipShouldNotHideWhenThePointerCameBackOnceTheHideDelayHadRunOut()
    {
        // The same as the show's: a hide whose delay ran out behind the handler of the enter that called it off.
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.HideDelay, 1);
        });

        component.Find(".bit-ttp").TriggerEvent("onpointerenter", Mouse());

        await component.InvokeAsync(() =>
        {
            component.Find(".bit-ttp").TriggerEvent("onpointerleave", Mouse());
            System.Threading.Thread.Sleep(100);
            component.Find(".bit-ttp").TriggerEvent("onpointerenter", Mouse());
        });

        await component.InvokeAsync(() => { });

        Assert.IsTrue(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
    }

    [TestMethod]
    public void BitTooltipShouldWaitOutTheHideDelay()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.HideDelay, 200);
        });

        component.Find(".bit-ttp").TriggerEvent("onpointerenter", Mouse());
        component.Find(".bit-ttp").TriggerEvent("onpointerleave", Mouse());

        // The grace the pointer gets to cross the gap into an interactive tooltip.
        Assert.IsTrue(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));

        component.WaitForAssertion(
            () => Assert.IsFalse(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis")),
            TimeSpan.FromSeconds(5));
    }

    // The Hide method is the way to take the tooltip away at once, whatever delay it was configured with.
    [TestMethod]
    public async Task BitTooltipTheHideMethodShouldNotWaitOutTheHideDelay()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.DefaultShown, true);
            parameters.Add(p => p.HideDelay, 5000);
        });

        await component.InvokeAsync(() => component.Instance.Hide());

        Assert.IsFalse(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
    }

    [TestMethod]
    public void BitTooltipShouldNotDelayAShowThatTheKeyboardAsksFor()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.ShowDelay, 5000);
        });

        component.Find(".bit-ttp").TriggerEvent("onfocusin", new FocusEventArgs());

        Assert.IsTrue(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
    }



    [TestMethod]
    public void BitTooltipShouldBeDismissedByEscape()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.DefaultShown, true);
        });

        component.Find(".bit-ttp").TriggerEvent("onkeydown", new KeyboardEventArgs { Key = "Escape" });

        Assert.IsFalse(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
    }

    [TestMethod,
        DataRow(true, false, false, false),
        DataRow(false, true, false, false),
        DataRow(false, false, true, false),
        DataRow(false, false, false, true)]
    public void BitTooltipShouldNotBeDismissedByAModifiedEscape(bool shift, bool ctrl, bool alt, bool meta)
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.DefaultShown, true);
        });

        // An Escape with a modifier goes on to the surface around the tooltip, as the JS side leaves it.
        component.Find(".bit-ttp").TriggerEvent("onkeydown", new KeyboardEventArgs { Key = "Escape", ShiftKey = shift, CtrlKey = ctrl, AltKey = alt, MetaKey = meta });

        Assert.IsTrue(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));

        component.Find(".bit-ttp").TriggerEvent("onkeydown", new KeyboardEventArgs { Key = "Escape" });

        Assert.IsFalse(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
    }

    [TestMethod]
    public void BitTooltipShouldIgnoreOtherKeys()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.DefaultShown, true);
        });

        component.Find(".bit-ttp").TriggerEvent("onkeydown", new KeyboardEventArgs { Key = "Enter" });

        Assert.IsTrue(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
    }

    [TestMethod]
    public void BitTooltipNoDismissOnEscapeShouldKeepTheTooltip()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.DefaultShown, true);
            parameters.Add(p => p.NoDismissOnEscape, true);
        });

        component.Find(".bit-ttp").TriggerEvent("onkeydown", new KeyboardEventArgs { Key = "Escape" });

        Assert.IsTrue(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
    }



    [TestMethod]
    public void BitTooltipDisabledShouldNotShow()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.Disabled, true);
        });

        Assert.IsTrue(component.Find(".bit-ttp").ClassList.Contains("bit-dis"));

        component.Find(".bit-ttp").TriggerEvent("onpointerenter", Mouse());
        Assert.IsFalse(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));

        component.Find(".bit-ttp").TriggerEvent("onfocusin", new FocusEventArgs());
        Assert.IsFalse(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
    }

    [TestMethod]
    public void BitTooltipDisabledWhileShownShouldHide()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.DefaultShown, true);
        });

        Assert.IsTrue(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));

        component.Render(parameters => parameters.Add(p => p.Disabled, true));

        Assert.IsFalse(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
    }

    [TestMethod]
    public void BitTooltipDisabledShouldOverrideDefaultShown()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.DefaultShown, true);
            parameters.Add(p => p.Disabled, true);
        });

        Assert.IsFalse(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
    }

    [TestMethod]
    public async Task BitTooltipDisabledShouldRefuseTheShowMethod()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.Disabled, true);
        });

        await component.InvokeAsync(() => component.Instance.Show());

        Assert.IsFalse(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
    }



    [TestMethod]
    public void BitTooltipShouldReportTheStateBack()
    {
        var isShown = false;

        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.Shown, isShown);
            parameters.Add(p => p.ShownChanged, EventCallback.Factory.Create<bool>(this, v => isShown = v));
        });

        component.Find(".bit-ttp").TriggerEvent("onpointerenter", Mouse());

        Assert.IsTrue(isShown);

        component.Find(".bit-ttp").TriggerEvent("onpointerleave", Mouse());

        Assert.IsFalse(isShown);
    }

    [TestMethod]
    public void BitTooltipBoundOneWayShouldLeaveTheTriggersAlone()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.Shown, false);
        });

        component.Find(".bit-ttp").AssertDoesNotHear("onpointerenter", "onpointerleave", "onpointerdown", "onpointerup", "onfocusin", "onfocusout", "onkeydown");
        Assert.IsFalse(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));

        component.Render(parameters => parameters.Add(p => p.Shown, true));
        Assert.IsTrue(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));

        component.Find(".bit-ttp").AssertDoesNotHear("onpointerenter", "onpointerleave", "onpointerdown", "onpointerup", "onfocusin", "onfocusout", "onkeydown");
        Assert.IsTrue(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
    }

    [TestMethod]
    public void BitTooltipDefaultShownShouldBeIgnoredWhenShownIsGiven()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.DefaultShown, true);
            parameters.Add(p => p.Shown, false);
        });

        Assert.IsFalse(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
    }



    [TestMethod]
    public async Task BitTooltipShouldExposeShowHideAndToggle()
    {
        var component = RenderComponent<BitTooltip>(parameters => parameters.Add(p => p.Text, "Tip"));

        await component.InvokeAsync(() => component.Instance.Show());
        Assert.IsTrue(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));

        await component.InvokeAsync(() => component.Instance.Hide());
        Assert.IsFalse(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));

        await component.InvokeAsync(() => component.Instance.Toggle());
        Assert.IsTrue(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));

        await component.InvokeAsync(() => component.Instance.Toggle());
        Assert.IsFalse(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
    }

    [TestMethod]
    public async Task BitTooltipTheShowMethodShouldNotWaitOutTheShowDelay()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.ShowDelay, 5000);
        });

        await component.InvokeAsync(() => component.Instance.Show());

        Assert.IsTrue(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
    }



    [TestMethod]
    public void BitTooltipShouldRaiseItsEvents()
    {
        var shown = 0;
        var hidden = 0;
        bool? toggled = null;

        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.OnShow, EventCallback.Factory.Create(this, () => shown++));
            parameters.Add(p => p.OnHide, EventCallback.Factory.Create(this, () => hidden++));
            parameters.Add(p => p.OnToggle, EventCallback.Factory.Create<bool>(this, v => toggled = v));
        });

        component.Find(".bit-ttp").TriggerEvent("onpointerenter", Mouse());

        Assert.AreEqual(1, shown);
        Assert.AreEqual(0, hidden);
        Assert.AreEqual(true, toggled);

        component.Find(".bit-ttp").TriggerEvent("onpointerleave", Mouse());

        Assert.AreEqual(1, shown);
        Assert.AreEqual(1, hidden);
        Assert.AreEqual(false, toggled);
    }

    [TestMethod]
    public void BitTooltipShouldNotRaiseItsEventsForAStateThatDidNotChange()
    {
        var shown = 0;

        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.DefaultShown, true);
            parameters.Add(p => p.OnShow, EventCallback.Factory.Create(this, () => shown++));
        });

        component.Find(".bit-ttp").TriggerEvent("onpointerenter", Mouse());

        Assert.AreEqual(0, shown);
    }



    [TestMethod]
    public void BitTooltipLazyRenderShouldHoldTheContentBackUntilItIsShown()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.LazyRender, true);
            parameters.Add(p => p.Template, Markup("<span class=\"tpl\">TemplateContent</span>"));
        });

        Assert.AreEqual(0, component.FindAll(".tpl").Count);

        component.Find(".bit-ttp").TriggerEvent("onpointerenter", Mouse());
        Assert.AreEqual(1, component.FindAll(".tpl").Count);

        // What has been rendered once stays rendered.
        component.Find(".bit-ttp").TriggerEvent("onpointerleave", Mouse());
        Assert.AreEqual(1, component.FindAll(".tpl").Count);
    }

    [TestMethod]
    public void BitTooltipLazyRenderShouldRenderAContentThatStartsShown()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.LazyRender, true);
            parameters.Add(p => p.DefaultShown, true);
            parameters.Add(p => p.Template, Markup("<span class=\"tpl\">TemplateContent</span>"));
        });

        Assert.AreEqual(1, component.FindAll(".tpl").Count);
    }



    [TestMethod]
    public void BitTooltipShouldRespectStylesAndClasses()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.Classes, new BitTooltipClassStyles
            {
                Root = "custom-root",
                TooltipWrapper = "custom-wrapper",
                Tooltip = "custom-tooltip",
                Arrow = "custom-arrow"
            });
            parameters.Add(p => p.Styles, new BitTooltipClassStyles
            {
                Root = "color:red",
                TooltipWrapper = "color:green",
                Tooltip = "color:blue",
                Arrow = "color:yellow"
            });
        });

        Assert.IsTrue(component.Find(".bit-ttp").ClassList.Contains("custom-root"));
        Assert.IsTrue(component.Find(".bit-ttp-wrp").ClassList.Contains("custom-wrapper"));
        Assert.IsTrue(component.Find(".bit-ttp-ctn").ClassList.Contains("custom-tooltip"));
        Assert.IsTrue(component.Find(".bit-ttp-arw").ClassList.Contains("custom-arrow"));

        StringAssert.Contains(component.Find(".bit-ttp").GetAttribute("style"), "color:red");
        StringAssert.Contains(component.Find(".bit-ttp-wrp").GetAttribute("style"), "color:green");
        StringAssert.Contains(component.Find(".bit-ttp-ctn").GetAttribute("style"), "color:blue");
        StringAssert.Contains(component.Find(".bit-ttp-arw").GetAttribute("style"), "color:yellow");
    }

    [TestMethod]
    public void BitTooltipShouldRespectStyleAndClass()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.Style, "padding:1rem");
            parameters.Add(p => p.Class, "the-class");
        });

        var root = component.Find(".bit-ttp");

        Assert.IsTrue(root.ClassList.Contains("the-class"));
        StringAssert.Contains(root.GetAttribute("style"), "padding:1rem");
    }

    [TestMethod]
    public void BitTooltipShouldRespectDirAndVisibility()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.Dir, BitDir.Rtl);
            parameters.Add(p => p.Visibility, BitVisibility.Collapsed);
        });

        var root = component.Find(".bit-ttp");

        Assert.AreEqual("rtl", root.GetAttribute("dir"));
        Assert.IsTrue(root.ClassList.Contains("bit-rtl"));
        StringAssert.Contains(root.GetAttribute("style"), "display:none");
    }

    [TestMethod]
    public void BitTooltipShouldRespectHtmlAttributes()
    {
        // The splat only reaches the tooltip through the render tree: HtmlAttributes is a plain parameter
        // on BitComponentBase rather than a CaptureUnmatchedValues one, so bUnit's AddUnmatched cannot
        // feed it.
        var component = RenderComponent<BitTooltipHtmlAttributesTest>();

        Assert.AreEqual("bit", component.Find(".bit-ttp").GetAttribute("data-val-test"));
    }



    [TestMethod]
    public async Task BitTooltipDisposeShouldNotThrow()
    {
        var component = RenderComponent<BitTooltip>(p =>
        {
            p.Add(x => x.Text, "Tip");
            p.Add(x => x.ShowDelay, 500);
            p.Add(x => x.HideDelay, 500);
        });

        await component.Instance.DisposeAsync();
    }

    [TestMethod]
    public async Task BitTooltipDisposeDuringShowDelayShouldNotThrow()
    {
        var component = RenderComponent<BitTooltip>(p =>
        {
            p.Add(x => x.Text, "Tip");
            p.Add(x => x.ShowDelay, 5000);
            p.Add(x => x.ShowOnHover, true);
            p.AddChildContent("<button>Hover me</button>");
        });

        var root = component.Find(".bit-ttp");
        await component.InvokeAsync(() => root.TriggerEvent("onpointerenter", Mouse()));

        await component.Instance.DisposeAsync();
    }

    [TestMethod]
    public async Task BitTooltipDisposeDuringHideDelayShouldNotThrow()
    {
        var component = RenderComponent<BitTooltip>(p =>
        {
            p.Add(x => x.Text, "Tip");
            p.Add(x => x.DefaultShown, true);
            p.Add(x => x.HideDelay, 5000);
            p.Add(x => x.ShowOnHover, true);
            p.AddChildContent("<button>Hover me</button>");
        });

        // The pointer has to have arrived for the leave to be the one that starts the pending hide this
        // test is about.
        component.Find(".bit-ttp").TriggerEvent("onpointerenter", Mouse());

        var root = component.Find(".bit-ttp");
        await component.InvokeAsync(() => root.TriggerEvent("onpointerleave", Mouse()));

        await component.Instance.DisposeAsync();
    }

    [TestMethod]
    public void BitTooltipRepeatedTriggersDuringADelayShouldNotThrow()
    {
        var component = RenderComponent<BitTooltip>(p =>
        {
            p.Add(x => x.Text, "Tip");
            p.Add(x => x.ShowDelay, 30);
            p.Add(x => x.HideDelay, 30);
        });

        for (var i = 0; i < 20; i++)
        {
            component.Find(".bit-ttp").TriggerEvent("onpointerenter", Mouse());
            component.Find(".bit-ttp").TriggerEvent("onpointerleave", Mouse());
        }

        component.Find(".bit-ttp").TriggerEvent("onpointerenter", Mouse());

        component.WaitForAssertion(() =>
            Assert.IsTrue(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis")));
    }

    // A callback from the JS side that was on its way as the tooltip went lands on nothing.
    [TestMethod]
    public async Task BitTooltipCallbacksAfterDisposeShouldNotThrow()
    {
        var component = RenderComponent<BitTooltip>(p =>
        {
            p.Add(x => x.Text, "Tip");
            p.Add(x => x.DefaultShown, true);
            p.Add(x => x.ShowOnClick, true);
        });

        await component.Instance.DisposeAsync();

        await component.Instance._OnEscape();
        await component.Instance._OnOutsidePress();
    }



    [TestMethod]
    public void BitTooltipWithoutContentShouldRenderNoSurfaceAtAll()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.DefaultShown, true);
            parameters.AddChildContent("<button>Anchor</button>");
        });

        Assert.AreEqual(0, component.FindAll(".bit-ttp-wrp").Count);
        Assert.AreEqual(0, component.FindAll(".bit-ttp-ctn").Count);
        Assert.AreEqual(0, component.FindAll(".bit-ttp-arw").Count);

        component.Render(parameters => parameters.Add(p => p.Text, "Tip"));

        Assert.AreEqual(1, component.FindAll(".bit-ttp-wrp").Count);
    }

    [TestMethod]
    public void BitTooltipShouldRenderItsIdAndAriaLabelOnTheRoot()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Id, "the-tip");
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.AriaLabel, "The label");
        });

        var root = component.Find(".bit-ttp");

        Assert.AreEqual("the-tip", root.Id);
        Assert.AreEqual("The label", root.GetAttribute("aria-label"));
    }

    [TestMethod]
    public void BitTooltipShouldExposeTheIdOfTheElementItsTextLandsIn()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Id, "the-tip");
            parameters.Add(p => p.Text, "Tip");
        });

        Assert.AreEqual("the-tip-ttp", component.Instance.TooltipId);
        Assert.AreEqual(component.Instance.TooltipId, component.Find(".bit-ttp-ctn").Id);
    }



    [TestMethod]
    public void BitTooltipShouldDescribeItsAnchorByDefault()
    {
        var component = RenderComponent<BitTooltip>(parameters => parameters.Add(p => p.Text, "Tip"));

        var root = component.Find(".bit-ttp");

        Assert.AreEqual(component.Find(".bit-ttp-ctn").Id, root.GetAttribute("aria-describedby"));
        Assert.IsNull(root.GetAttribute("aria-labelledby"));
    }

    [TestMethod]
    public void BitTooltipRelationshipLabelShouldNameItsAnchorInstead()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Save");
            parameters.Add(p => p.Relationship, BitTooltipRelationship.Label);
        });

        var root = component.Find(".bit-ttp");

        Assert.AreEqual(component.Find(".bit-ttp-ctn").Id, root.GetAttribute("aria-labelledby"));
        Assert.IsNull(root.GetAttribute("aria-describedby"));
    }

    [TestMethod]
    public void BitTooltipRelationshipNoneShouldDeclareNothing()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.Relationship, BitTooltipRelationship.None);
        });

        var root = component.Find(".bit-ttp");

        Assert.IsNull(root.GetAttribute("aria-describedby"));
        Assert.IsNull(root.GetAttribute("aria-labelledby"));

        // The surface is still there: the relationship is about the accessibility tree, not about what
        // is drawn on the screen.
        Assert.AreEqual(1, component.FindAll(".bit-ttp-ctn").Count);
    }

    [TestMethod]
    public void BitTooltipDisabledShouldDescribeNothing()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.Disabled, true);
        });

        Assert.IsNull(component.Find(".bit-ttp").GetAttribute("aria-describedby"));
    }



    [TestMethod]
    public void BitTooltipShouldRenderTheZIndexAsACustomProperty()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.ZIndex, 9999);
        });

        StringAssert.Contains(component.Find(".bit-ttp").GetAttribute("style"), "--bit-ttp-zindex:9999");

        component.Render(parameters => parameters.Add(p => p.ZIndex, (int?)null));

        var style = component.Find(".bit-ttp").GetAttribute("style") ?? string.Empty;

        Assert.IsFalse(style.Contains("--bit-ttp-zindex"));
    }



    [TestMethod]
    public void BitTooltipShouldStayWhileTheKeyboardIsStillOnTheAnchor()
    {
        var component = RenderComponent<BitTooltip>(parameters => parameters.Add(p => p.Text, "Tip"));

        component.Find(".bit-ttp").TriggerEvent("onfocusin", new FocusEventArgs());
        component.Find(".bit-ttp").TriggerEvent("onpointerenter", Mouse());

        Assert.IsTrue(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));

        // The pointer leaving does not take away the tooltip the keyboard is still asking for.
        component.Find(".bit-ttp").TriggerEvent("onpointerleave", Mouse());
        Assert.IsTrue(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));

        component.Find(".bit-ttp").TriggerEvent("onfocusout", new FocusEventArgs());
        Assert.IsFalse(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
    }

    [TestMethod]
    public void BitTooltipShouldStayWhileThePointerIsStillOnTheAnchor()
    {
        var component = RenderComponent<BitTooltip>(parameters => parameters.Add(p => p.Text, "Tip"));

        component.Find(".bit-ttp").TriggerEvent("onpointerenter", Mouse());
        component.Find(".bit-ttp").TriggerEvent("onfocusin", new FocusEventArgs());

        Assert.IsTrue(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));

        // The focus leaving does not take away the tooltip the pointer is still hovering.
        component.Find(".bit-ttp").TriggerEvent("onfocusout", new FocusEventArgs());
        Assert.IsTrue(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));

        component.Find(".bit-ttp").TriggerEvent("onpointerleave", Mouse());
        Assert.IsFalse(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
    }

    [TestMethod]
    public void BitTooltipShouldNotAnswerTheFocusThatFollowsAPress()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.ShowOnHover, false);
        });

        component.Find(".bit-ttp").TriggerEvent("onpointerdown", new PointerEventArgs());
        component.Find(".bit-ttp").TriggerEvent("onfocusin", new FocusEventArgs());

        Assert.IsFalse(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));

        // What the press left behind is given up once the pointer has gone, so the keyboard reaching the
        // same anchor afterwards is answered as the keyboard.
        component.Find(".bit-ttp").TriggerEvent("onfocusout", new FocusEventArgs());
        component.Find(".bit-ttp").TriggerEvent("onfocusin", new FocusEventArgs());

        Assert.IsTrue(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
    }



    [TestMethod]
    public async Task BitTooltipShouldAnswerTheKeyboardAfterAPressThatBroughtNoFocus()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.ShowOnHover, false);
        });

        // WebKit focuses no button a pointer presses.
        component.Find(".bit-ttp").TriggerEvent("onpointerdown", new PointerEventArgs());
        component.Find(".bit-ttp").TriggerEvent("onpointerup", new PointerEventArgs());

        await component.InvokeAsync(component.Instance._OnPressOver);
        component.Find(".bit-ttp").TriggerEvent("onfocusin", new FocusEventArgs());

        Assert.IsTrue(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
    }

    [TestMethod]
    public async Task BitTooltipShouldLeaveAFocusAPressBroughtToThePress()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.ShowOnHover, false);
        });

        component.Find(".bit-ttp").TriggerEvent("onpointerdown", new PointerEventArgs());
        component.Find(".bit-ttp").TriggerEvent("onfocusin", new FocusEventArgs());

        await component.InvokeAsync(component.Instance._OnPressOver);
        component.Find(".bit-ttp").TriggerEvent("onpointerenter", Mouse());

        Assert.IsFalse(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
    }

    [TestMethod]
    public void BitTooltipHideOnClickShouldTakeAHoverTooltipAway()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.HideOnClick, true);
        });

        component.Find(".bit-ttp").TriggerEvent("onpointerenter", Mouse());
        Assert.IsTrue(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));

        component.Find(".bit-ttp").TriggerEvent("onpointerup", new PointerEventArgs());
        Assert.IsFalse(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
    }

    [TestMethod]
    public void BitTooltipHideOnClickShouldLeaveTheSecondaryButtonAlone()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.HideOnClick, true);
        });

        component.Find(".bit-ttp").TriggerEvent("onpointerenter", Mouse());

        component.Find(".bit-ttp").TriggerEvent("onpointerup", new PointerEventArgs { Button = 2 });

        Assert.IsTrue(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
    }

    [TestMethod]
    public void BitTooltipShowOnClickShouldWinOverHideOnClick()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.ShowOnClick, true);
            parameters.Add(p => p.HideOnClick, true);
            parameters.Add(p => p.ShowOnHover, false);
            parameters.Add(p => p.ShowOnFocus, false);
        });

        component.Find(".bit-ttp").TriggerEvent("onpointerup", new PointerEventArgs());

        Assert.IsTrue(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
    }

    [TestMethod]
    public void BitTooltipAPointerUpInsideTheTooltipShouldNotToggleIt()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.Interactive, true);
            parameters.Add(p => p.ShowOnClick, true);
            parameters.Add(p => p.DefaultShown, true);
        });

        component.Find(".bit-ttp-ctn").TriggerEvent("onpointerup", new PointerEventArgs());

        Assert.IsTrue(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
    }



    [TestMethod]
    public void BitTooltipNoTouchShouldIgnoreATap()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.NoTouch, true);
        });

        component.Find(".bit-ttp").TriggerEvent("onpointerenter", Touch());

        Assert.IsFalse(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
    }

    [TestMethod]
    public void BitTooltipNoTouchShouldStillAnswerThePointer()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.NoTouch, true);
        });

        component.Find(".bit-ttp").TriggerEvent("onpointerenter", Mouse());

        Assert.IsTrue(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
    }



    [TestMethod]
    public void BitTooltipEscapeShouldOutliveThePointerThatIsStillOnTheAnchor()
    {
        var component = RenderComponent<BitTooltip>(parameters => parameters.Add(p => p.Text, "Tip"));

        component.Find(".bit-ttp").TriggerEvent("onpointerenter", Mouse());
        component.Find(".bit-ttp").TriggerEvent("onfocusin", new FocusEventArgs());

        component.Find(".bit-ttp").TriggerEvent("onkeydown", new KeyboardEventArgs { Key = "Escape" });
        Assert.IsFalse(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));

        // Neither the pointer nor the keyboard leaving brings back what was dismissed.
        component.Find(".bit-ttp").TriggerEvent("onpointerleave", Mouse());
        component.Find(".bit-ttp").TriggerEvent("onfocusout", new FocusEventArgs());

        Assert.IsFalse(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
    }

    [TestMethod]
    public void BitTooltipDisabledShouldForgetTheTriggersItWasHeldBy()
    {
        var component = RenderComponent<BitTooltip>(parameters => parameters.Add(p => p.Text, "Tip"));

        component.Find(".bit-ttp").TriggerEvent("onpointerenter", Mouse());
        Assert.IsTrue(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));

        component.Render(parameters => parameters.Add(p => p.Disabled, true));
        Assert.IsFalse(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));

        component.Render(parameters => parameters.Add(p => p.Disabled, false));
        Assert.IsFalse(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));

        // The pointer that was over the anchor is no longer counted, so the leave that follows it hides
        // nothing and the next enter shows the tooltip again from a clean state.
        component.Find(".bit-ttp").TriggerEvent("onpointerleave", Mouse());
        component.Find(".bit-ttp").TriggerEvent("onpointerenter", Mouse());

        Assert.IsTrue(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
    }



    [TestMethod]
    public void BitTooltipGroupShouldHandItsDelaysToTheTooltipsThatHaveNone()
    {
        var component = RenderComponent<BitTooltipGroupTest>(parameters =>
        {
            // Long enough that the assertion below is not racing the delay it is there to prove (see
            // BitTooltipShouldWaitOutTheShowDelay).
            parameters.Add(p => p.ShowDelay, 200);
            parameters.Add(p => p.HideDelay, 0);
        });

        component.Find("#first").TriggerEvent("onpointerenter", Mouse());

        Assert.IsFalse(component.Find("#first .bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));

        component.WaitForAssertion(
            () => Assert.IsTrue(component.Find("#first .bit-ttp-wrp").ClassList.Contains("bit-ttp-vis")),
            TimeSpan.FromSeconds(5));
    }

    [TestMethod]
    public void BitTooltipGroupShouldLeaveADelayOfItsOwnAlone()
    {
        var component = RenderComponent<BitTooltipGroupTest>(parameters =>
        {
            parameters.Add(p => p.ShowDelay, 5000);
            parameters.Add(p => p.HideDelay, 0);
        });

        // The third tooltip names a show delay of zero, which the group does not fill in over.
        component.Find("#third").TriggerEvent("onpointerenter", Mouse());

        Assert.IsTrue(component.Find("#third .bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
    }

    [TestMethod]
    public void BitTooltipGroupShouldSkipTheShowDelayWhileTheLastTooltipIsFresh()
    {
        var component = RenderComponent<BitTooltipGroupTest>(parameters =>
        {
            parameters.Add(p => p.ShowDelay, 5000);
            parameters.Add(p => p.HideDelay, 0);
            parameters.Add(p => p.SkipDelay, 5000);
        });

        // The first of a row waits, so it is shown by hand rather than waited out.
        component.Find("#third").TriggerEvent("onpointerenter", Mouse());
        component.Find("#third").TriggerEvent("onpointerleave", Mouse());

        Assert.IsFalse(component.Find("#third .bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));

        component.Find("#first").TriggerEvent("onpointerenter", Mouse());

        Assert.IsTrue(component.Find("#first .bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
    }

    [TestMethod]
    public void BitTooltipGroupWithoutASkipWindowShouldMakeEveryTooltipWait()
    {
        var component = RenderComponent<BitTooltipGroupTest>(parameters =>
        {
            parameters.Add(p => p.ShowDelay, 5000);
            parameters.Add(p => p.HideDelay, 0);
            parameters.Add(p => p.SkipDelay, 0);
        });

        component.Find("#third").TriggerEvent("onpointerenter", Mouse());
        component.Find("#third").TriggerEvent("onpointerleave", Mouse());

        component.Find("#first").TriggerEvent("onpointerenter", Mouse());

        Assert.IsFalse(component.Find("#first .bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
    }

    [TestMethod]
    public void BitTooltipGroupShouldShowOneTooltipAtATime()
    {
        var component = RenderComponent<BitTooltipGroupTest>(parameters =>
        {
            parameters.Add(p => p.ShowDelay, 0);
            parameters.Add(p => p.HideDelay, 0);
        });

        component.Find("#first").TriggerEvent("onpointerenter", Mouse());
        Assert.IsTrue(component.Find("#first .bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));

        component.Find("#second").TriggerEvent("onpointerenter", Mouse());

        Assert.IsTrue(component.Find("#second .bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
        Assert.IsFalse(component.Find("#first .bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
    }

    [TestMethod]
    public void BitTooltipShouldRespectFullWidth()
    {
        var component = RenderComponent<BitTooltip>(parameters => parameters.Add(p => p.Text, "Tip"));

        Assert.IsFalse(component.Find(".bit-ttp").ClassList.Contains("bit-ttp-flw"));

        component.Render(parameters => parameters.Add(p => p.FullWidth, true));

        Assert.IsTrue(component.Find(".bit-ttp").ClassList.Contains("bit-ttp-flw"));
    }

    [TestMethod]
    public void BitTooltipShouldTreatAWhitespaceTextAsNoContent()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "   ");
            parameters.Add(p => p.DefaultShown, true);
        });

        Assert.AreEqual(0, component.FindAll(".bit-ttp-wrp").Count);
        Assert.IsNull(component.Find(".bit-ttp").GetAttribute("aria-describedby"));
    }

    [TestMethod]
    public void BitTooltipShownByATapShouldNotBeClosedByTheSameTap()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.TouchHideDelay, 0);
            parameters.Add(p => p.ShowOnClick, true);
        });

        // The enter, the down and the up of one tap arrive one after another; only the enter acts.
        component.Find(".bit-ttp").TriggerEvent("onpointerenter", Touch());
        component.Find(".bit-ttp").TriggerEvent("onpointerup", Touch());

        Assert.IsTrue(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));

        // A second tap, whose enter did nothing because the pointer never left, does toggle it.
        component.Find(".bit-ttp").TriggerEvent("onpointerup", Touch());

        Assert.IsFalse(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
    }

    // Every tap of a finger is a whole sequence of its own - the enter, the down, the up and the leave - so the
    // second one enters an anchor whose tooltip is already on the screen.
    [TestMethod]
    [DataRow(0)]
    [DataRow(60_000)]
    public void BitTooltipShowOnClickShouldBeToggledByEachTap(int touchHideDelay)
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.ShowOnClick, true);
            parameters.Add(p => p.TouchHideDelay, touchHideDelay);
        });

        foreach (var shown in new[] { true, false, true, false })
        {
            Tap(component);

            Assert.AreEqual(shown, component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
        }
    }

    [TestMethod]
    public async Task BitTooltipShowOnClickShownByATapShouldBeDismissedByAPressOutside()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.ShowOnClick, true);
            parameters.Add(p => p.TouchHideDelay, 0);
        });

        Tap(component);

        // The mark the JS side looks for to report a press outside the component.
        Assert.IsTrue(component.Find(".bit-ttp-wrp").HasAttribute("data-bit-ttp-clk"));

        await component.InvokeAsync(() => component.Instance._OnOutsidePress());

        Assert.IsFalse(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
        Assert.IsFalse(component.Find(".bit-ttp-wrp").HasAttribute("data-bit-ttp-clk"));
    }

    // Without ShowOnClick a press outside is not one of the things that hide the tooltip.
    [TestMethod]
    public async Task BitTooltipShownByATapWithoutShowOnClickShouldSurviveAPressOutside()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.TouchHideDelay, 0);
        });

        Tap(component);

        Assert.IsFalse(component.Find(".bit-ttp-wrp").HasAttribute("data-bit-ttp-clk"));

        await component.InvokeAsync(() => component.Instance._OnOutsidePress());

        Assert.IsTrue(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
    }

    [TestMethod]
    public async Task BitTooltipShowOnClickShownByALongPressShouldBeHiddenByTheNextTap()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.ShowOnClick, true);
            parameters.Add(p => p.TouchShowDelay, 50);
            parameters.Add(p => p.TouchHideDelay, 0);
        });

        component.Find(".bit-ttp").TriggerEvent("onpointerenter", Touch());
        component.Find(".bit-ttp").TriggerEvent("onpointerdown", Touch());

        component.WaitForAssertion(() =>
            Assert.IsTrue(component.Find(".bit-ttp-wrp").HasAttribute("data-bit-ttp-clk")));

        await SettleAsync(component);

        // The up of the press that showed it does not take it away again.
        component.Find(".bit-ttp").TriggerEvent("onpointerup", Touch());
        component.Find(".bit-ttp").TriggerEvent("onpointerleave", Touch());

        Assert.IsTrue(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));

        Tap(component);

        Assert.IsFalse(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
    }

    [TestMethod]
    public async Task BitTooltipTakenOverByThePageDuringALongPressShouldNotBeNotedAsShownByIt()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.ShowOnClick, true);
            parameters.Add(p => p.TouchShowDelay, 1000);
            parameters.Add(p => p.TouchHideDelay, 0);
        });

        // The handler runs until the delay is over.
        var press = component.Find(".bit-ttp").TriggerEventAsync("onpointerenter", Touch());

        component.Render(parameters => parameters.Add(p => p.Shown, false));

        await press;

        Assert.IsFalse(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));

        // The tooltip the page shows is the page's, not one a press outside dismisses.
        component.Render(parameters => parameters.Add(p => p.Shown, true));

        Assert.IsTrue(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
        Assert.IsFalse(component.Find(".bit-ttp-wrp").HasAttribute("data-bit-ttp-clk"));
    }

    // The browser moves the focus of a tap with the mouse events that follow the touch ones, so the focus leaves
    // the anchor only after the up and the leave of the tap on the text.
    [TestMethod]
    public void BitTooltipShowOnClickShownByATapShouldStayWhenItsOwnTextIsTapped()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.ShowOnClick, true);
            parameters.Add(p => p.TouchHideDelay, 0);
        });

        Tap(component);
        component.Find(".bit-ttp").TriggerEvent("onfocusin", new FocusEventArgs());

        component.Find(".bit-ttp").TriggerEvent("onpointerenter", Touch());
        component.Find(".bit-ttp-wrp").TriggerEvent("onpointerdown", Touch());
        component.Find(".bit-ttp-wrp").TriggerEvent("onpointerup", Touch());
        component.Find(".bit-ttp").TriggerEvent("onpointerleave", Touch());
        component.Find(".bit-ttp").TriggerEvent("onfocusout", new FocusEventArgs());

        Assert.IsTrue(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
        Assert.IsTrue(component.Find(".bit-ttp-wrp").HasAttribute("data-bit-ttp-clk"));
    }

    // The focus is already on one control of the anchor when the tap that shows the tooltip lands on another.
    [TestMethod]
    public void BitTooltipShowOnClickShouldSurviveATapMovingTheFocusInsideTheAnchor()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.ShowOnClick, true);
            parameters.Add(p => p.ShowOnFocus, false);
            parameters.Add(p => p.TouchHideDelay, 0);
        });

        component.Find(".bit-ttp").TriggerEvent("onfocusin", new FocusEventArgs());

        Tap(component);
        component.Find(".bit-ttp").TriggerEvent("onfocusout", new FocusEventArgs());
        component.Find(".bit-ttp").TriggerEvent("onfocusin", new FocusEventArgs());

        Assert.IsTrue(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void BitTooltipShowOnClickShownByATapShouldBeDismissedByATabAway(bool tapMovesTheFocus)
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.ShowOnClick, true);
            parameters.Add(p => p.TouchHideDelay, 0);
        });

        Tap(component);

        // A tap on a control that has the focus already moves none, so nothing but the key ends it.
        if (tapMovesTheFocus)
        {
            component.Find(".bit-ttp").TriggerEvent("onfocusin", new FocusEventArgs());
        }

        component.Find(".bit-ttp").KeyDown(Key.Tab);
        component.Find(".bit-ttp").TriggerEvent("onfocusout", new FocusEventArgs());

        Assert.IsFalse(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
    }

    [TestMethod]
    public async Task BitTooltipShowOnClickHiddenDuringAPressShouldNotBeShownAgainByItsUp()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.ShowOnClick, true);
            parameters.Add(p => p.TouchHideDelay, 300);
        });

        Tap(component);

        component.Find(".bit-ttp").TriggerEvent("onpointerenter", Touch());
        component.Find(".bit-ttp").TriggerEvent("onpointerdown", Touch());

        Assert.IsTrue(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));

        // TouchHideDelay runs out with the finger still down.
        component.WaitForAssertion(() =>
            Assert.IsFalse(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis")), TimeSpan.FromSeconds(10));

        await SettleAsync(component);

        component.Find(".bit-ttp").TriggerEvent("onpointerup", Touch());
        component.Find(".bit-ttp").TriggerEvent("onpointerleave", Touch());

        Assert.IsFalse(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));

        // The next tap is a press of its own.
        Tap(component);

        Assert.IsTrue(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
    }

    [TestMethod]
    public void BitTooltipHideOnClickShouldHideATooltipAnEarlierTapShowed()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.HideOnClick, true);
            parameters.Add(p => p.TouchHideDelay, 0);
        });

        Tap(component);

        Assert.IsTrue(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));

        Tap(component);

        Assert.IsFalse(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
    }

    [TestMethod]
    public void BitTooltipHideOnClickShouldNotUndoTheTapThatShowedIt()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.TouchHideDelay, 0);
            parameters.Add(p => p.HideOnClick, true);
        });

        component.Find(".bit-ttp").TriggerEvent("onpointerenter", Touch());
        component.Find(".bit-ttp").TriggerEvent("onpointerup", Touch());

        Assert.IsTrue(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
    }



    // The direction is the stylesheet's to read (off :dir(), so a tooltip given none reads the way the page
    // around it does), never resolved into a side of the screen here: a right-to-left tooltip, a left-to-right
    // one and one given no direction at all carry the very same classes, logical values and physical ones alike.
    [TestMethod]
    [DataRow(BitPlacement.Start, BitPlacement.Center)]
    [DataRow(BitPlacement.End, BitPlacement.Top)]
    [DataRow(BitPlacement.Top, BitPlacement.Start)]
    [DataRow(BitPlacement.Bottom, BitPlacement.End)]
    [DataRow(BitPlacement.Left, BitPlacement.Start)]
    [DataRow(BitPlacement.Top, BitPlacement.Left)]
    [DataRow(BitPlacement.Right, BitPlacement.Bottom)]
    public void BitTooltipShouldLeaveTheDirectionToTheStylesheet(BitPlacement side, BitPlacement alignment)
    {
        string Classes(BitDir? dir)
        {
            var component = RenderComponent<BitTooltip>(parameters =>
            {
                parameters.Add(p => p.Text, "Tip");
                parameters.Add(p => p.Placement, side);
                parameters.Add(p => p.Alignment, alignment);
                parameters.Add(p => p.Dir, dir);
            });

            return component.Find(".bit-ttp-wrp").ClassName;
        }

        var unset = Classes(null);

        Assert.AreEqual(unset, Classes(BitDir.Ltr));
        Assert.AreEqual(unset, Classes(BitDir.Rtl));
        Assert.AreEqual(unset, Classes(BitDir.Auto));
    }



    [TestMethod]
    public void BitTooltipGroupAllowMultipleShouldLetThemStandTogether()
    {
        var component = RenderComponent<BitTooltipGroupTest>(parameters =>
        {
            parameters.Add(p => p.ShowDelay, 0);
            parameters.Add(p => p.HideDelay, 0);
            parameters.Add(p => p.AllowMultiple, true);
        });

        component.Find("#first").TriggerEvent("onpointerenter", Mouse());
        component.Find("#second").TriggerEvent("onpointerenter", Mouse());

        Assert.IsTrue(component.Find("#first .bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
        Assert.IsTrue(component.Find("#second .bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
    }

    [TestMethod]
    public void BitTooltipGroupShouldLetGoOfATooltipThatLeavesThePage()
    {
        var component = RenderComponent<BitTooltipGroupTest>(parameters =>
        {
            parameters.Add(p => p.ShowDelay, 0);
            parameters.Add(p => p.HideDelay, 0);
        });

        component.Find("#third").TriggerEvent("onpointerenter", Mouse());
        Assert.IsTrue(component.Find("#third .bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));

        // The tooltip that was on the screen is taken off the page while it is still shown; the group
        // must not go on holding it, or showing another one would reach a component that is gone.
        component.Render(parameters => parameters.Add(p => p.RenderThird, false));

        component.Find("#first").TriggerEvent("onpointerenter", Mouse());

        Assert.IsTrue(component.Find("#first .bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
        Assert.AreEqual(0, component.FindAll("#third").Count);
    }

    [TestMethod]
    public void BitTooltipShowOnClickShouldBeToggledByTheKeyboardAsWell()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.ShowOnClick, true);
            parameters.Add(p => p.ShowOnHover, false);
            parameters.Add(p => p.ShowOnFocus, false);
        });

        // Enter and Space are how a keyboard presses the anchor, so a tooltip only the click shows is one
        // the keyboard can open as well - without it there would be no way to reach it at all.
        component.Find(".bit-ttp").TriggerEvent("onkeydown", new KeyboardEventArgs { Key = "Enter" });

        Assert.IsTrue(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));

        component.Find(".bit-ttp").TriggerEvent("onkeydown", new KeyboardEventArgs { Key = " " });

        Assert.IsFalse(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
    }

    [TestMethod]
    public void BitTooltipShowOnClickShouldIgnoreAnAutoRepeatedKey()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.ShowOnClick, true);
            parameters.Add(p => p.ShowOnHover, false);
            parameters.Add(p => p.ShowOnFocus, false);
        });

        component.Find(".bit-ttp").TriggerEvent("onkeydown", new KeyboardEventArgs { Key = "Enter" });

        // A key held down is still the one press that opened it, not a second one that closes it again.
        component.Find(".bit-ttp").TriggerEvent("onkeydown", new KeyboardEventArgs { Key = "Enter", Repeat = true });

        Assert.IsTrue(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
    }

    [TestMethod]
    public void BitTooltipHideOnClickShouldAnswerTheKeyboardPressToo()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.HideOnClick, true);
        });

        component.Find(".bit-ttp").TriggerEvent("onfocusin", new FocusEventArgs());

        Assert.IsTrue(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));

        component.Find(".bit-ttp").TriggerEvent("onkeydown", new KeyboardEventArgs { Key = " " });

        Assert.IsFalse(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
    }

    [TestMethod]
    public void BitTooltipShouldLeaveTheKeyboardPressAloneWithoutAClickTrigger()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
        });

        component.Find(".bit-ttp").TriggerEvent("onfocusin", new FocusEventArgs());
        component.Find(".bit-ttp").TriggerEvent("onkeydown", new KeyboardEventArgs { Key = "Enter" });

        // Neither trigger asked for the press to mean anything, so the tooltip the focus is holding stays.
        Assert.IsTrue(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
    }

    [TestMethod]
    public void BitTooltipOpenedByAClickShouldBeDismissedByTheFocusLeavingTheAnchor()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.ShowOnClick, true);
            parameters.Add(p => p.ShowOnHover, false);
            parameters.Add(p => p.ShowOnFocus, false);
        });

        component.Find(".bit-ttp").TriggerEvent("onpointerup", Mouse());

        Assert.IsTrue(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));

        // A click elsewhere on the page and a Tab away from the anchor both come down to the focus
        // leaving it, which is what dismisses a tooltip nothing else is holding.
        component.Find(".bit-ttp").TriggerEvent("onfocusout", new FocusEventArgs());

        Assert.IsFalse(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
    }

    [TestMethod]
    public void BitTooltipOpenedByAClickShouldStayWhileThePointerIsStillOnTheAnchor()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.ShowOnClick, true);
            parameters.Add(p => p.ShowOnFocus, false);
        });

        component.Find(".bit-ttp").TriggerEvent("onpointerenter", Mouse());
        component.Find(".bit-ttp").TriggerEvent("onfocusout", new FocusEventArgs());

        // The pointer resting on the anchor is asking for the tooltip in its own right, so the focus
        // leaving takes nothing away.
        Assert.IsTrue(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
    }

    [TestMethod]
    public void BitTooltipOpenedByAClickShouldStayWhenItsOwnTextIsPressed()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.ShowOnClick, true);
            parameters.Add(p => p.ShowOnHover, false);
            parameters.Add(p => p.ShowOnFocus, false);
        });

        component.Find(".bit-ttp").TriggerEvent("onpointerenter", Mouse());
        component.Find(".bit-ttp").TriggerEvent("onpointerup", Mouse());

        // Pressing the text of the tooltip takes the focus off the anchor to the body, with the pointer
        // still on the component: that is not a click elsewhere.
        component.Find(".bit-ttp-wrp").TriggerEvent("onpointerdown", Mouse());
        component.Find(".bit-ttp").TriggerEvent("onfocusout", new FocusEventArgs());
        component.Find(".bit-ttp-wrp").TriggerEvent("onpointerup", Mouse());

        Assert.IsTrue(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
        Assert.IsTrue(component.Find(".bit-ttp-wrp").HasAttribute("data-bit-ttp-clk"));
    }

    [TestMethod]
    public void BitTooltipOpenedByAClickShouldBeDismissedByATabAwayWhileThePointerRestsOnIt()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.ShowOnClick, true);
            parameters.Add(p => p.ShowOnHover, false);
            parameters.Add(p => p.ShowOnFocus, false);
        });

        component.Find(".bit-ttp").TriggerEvent("onpointerenter", Mouse());
        component.Find(".bit-ttp").TriggerEvent("onpointerdown", Mouse());
        component.Find(".bit-ttp").TriggerEvent("onpointerup", Mouse());

        Assert.IsTrue(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));

        // No press is under way, so the focus leaving is a Tab away: with ShowOnHover off, the pointer
        // resting on the anchor holds nothing, and nothing else could dismiss the tooltip afterwards.
        component.Find(".bit-ttp").TriggerEvent("onfocusout", new FocusEventArgs());

        Assert.IsFalse(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
    }

    [TestMethod]
    public async Task BitTooltipOpenedByAClickShouldBeDismissedByAPressOutside()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.ShowOnClick, true);
            parameters.Add(p => p.ShowOnHover, false);
            parameters.Add(p => p.ShowOnFocus, false);
        });

        Assert.IsFalse(component.Find(".bit-ttp-wrp").HasAttribute("data-bit-ttp-clk"));

        component.Find(".bit-ttp").TriggerEvent("onpointerup", Mouse());

        // Only a tooltip a press opened is marked for the JS side to watch the presses outside it.
        Assert.IsTrue(component.Find(".bit-ttp-wrp").HasAttribute("data-bit-ttp-clk"));

        // Safari leaves a pressed button unfocused, so no focusout comes: the press outside is what the JS
        // side reports instead.
        await component.InvokeAsync(() => component.Instance._OnOutsidePress());

        Assert.IsFalse(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
        Assert.IsFalse(component.Find(".bit-ttp-wrp").HasAttribute("data-bit-ttp-clk"));
    }

    [TestMethod]
    public async Task BitTooltipPressOutsideShouldLeaveAHoverTooltipAlone()
    {
        var component = RenderComponent<BitTooltip>(parameters => parameters.Add(p => p.Text, "Tip"));

        component.Find(".bit-ttp").TriggerEvent("onpointerenter", Mouse());

        Assert.IsFalse(component.Find(".bit-ttp-wrp").HasAttribute("data-bit-ttp-clk"));

        await component.InvokeAsync(() => component.Instance._OnOutsidePress());

        Assert.IsTrue(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
    }

    // The page owns a state that was handed over and never handed back, so a press outside changes nothing.
    [TestMethod]
    public async Task BitTooltipPressOutsideShouldLeaveAnExternallyControlledTooltipAlone()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.Shown, true);
            parameters.Add(p => p.ShowOnClick, true);
        });

        await component.InvokeAsync(() => component.Instance._OnOutsidePress());

        Assert.IsTrue(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
    }

    [TestMethod]
    public void BitTooltipEscapeShouldNotBeUndoneByTheFocusLeavingAfterAClick()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.ShowOnClick, true);
            parameters.Add(p => p.ShowOnHover, false);
            parameters.Add(p => p.ShowOnFocus, false);
        });

        component.Find(".bit-ttp").TriggerEvent("onpointerup", Mouse());
        component.Find(".bit-ttp").TriggerEvent("onkeydown", new KeyboardEventArgs { Key = "Escape" });

        Assert.IsFalse(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));

        component.Find(".bit-ttp").TriggerEvent("onfocusout", new FocusEventArgs());

        Assert.IsFalse(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
    }



    [TestMethod]
    public void BitTooltipTouchShowDelayShouldLeaveAQuickTapAlone()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.TouchShowDelay, 5000);
        });

        // The enter, the up and the leave of one tap arrive one after another, all of them long before a
        // press that lasts would have asked for the tooltip.
        component.Find(".bit-ttp").TriggerEvent("onpointerenter", Touch());
        component.Find(".bit-ttp").TriggerEvent("onpointerup", Touch());
        component.Find(".bit-ttp").TriggerEvent("onpointerleave", Touch());

        Assert.IsFalse(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
    }

    [TestMethod]
    public void BitTooltipTouchShowDelayShouldShowTheTooltipOnceThePressHasLasted()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.TouchShowDelay, 50);
            parameters.Add(p => p.TouchHideDelay, 0);
        });

        component.Find(".bit-ttp").TriggerEvent("onpointerenter", Touch());

        component.WaitForAssertion(() =>
            Assert.IsTrue(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis")));
    }

    [TestMethod]
    public void BitTooltipTouchWithoutAShowDelayShouldStillShowOnTheTap()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.TouchHideDelay, 0);
        });

        component.Find(".bit-ttp").TriggerEvent("onpointerenter", Touch());

        Assert.IsTrue(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
    }



    [TestMethod]
    public void BitTooltipShouldMirrorTheRelationshipOntoTheAnchor()
    {
        RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Id, "tip");
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.ChildContent, Markup("<button>Anchor</button>"));
        });

        // A describedby on the container the anchor is wrapped in is read by nothing, so the same one is
        // written onto the control the reader actually lands on - on the first render as part of the one
        // call that also sets up the Escape listeners.
        var invocation = Context.JSInterop.Invocations
                                .Single(i => i.Identifier == "BitBlazorUI.Utils.setupTooltip");

        Assert.AreEqual("tip", invocation.Arguments[0]);
        Assert.AreEqual("tip-ttp", invocation.Arguments[1]);
        Assert.AreEqual("aria-describedby", invocation.Arguments[2]);
        Assert.IsFalse(Context.JSInterop.Invocations.Any(i => i.Identifier == "BitBlazorUI.Utils.syncAriaDescription"));
    }

    [TestMethod]
    public async Task BitTooltipShouldDisposeItsListenersUnderTheIdTheyWereSetUpWith()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Id, "tip");
            parameters.Add(p => p.Text, "Tip");
        });

        component.Render(parameters => parameters.Add(p => p.Id, "renamed"));

        await component.Instance.DisposeAsync();

        // The JS side registered the listeners under the first id, so that is the one that takes them down.
        var invocation = Context.JSInterop.Invocations
                                .Single(i => i.Identifier == "BitBlazorUI.Utils.disposeTooltip");

        Assert.AreEqual("tip", invocation.Arguments[0]);
    }

    [TestMethod]
    public void BitTooltipRelationshipLabelShouldMirrorTheLabelledByInstead()
    {
        RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.Relationship, BitTooltipRelationship.Label);
        });

        var invocation = Context.JSInterop.Invocations
                                .Single(i => i.Identifier == "BitBlazorUI.Utils.setupTooltip");

        Assert.AreEqual("aria-labelledby", invocation.Arguments[2]);
    }

    [TestMethod]
    public void BitTooltipRelationshipNoneShouldMirrorNothing()
    {
        RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.Relationship, BitTooltipRelationship.None);
        });

        // Nothing is written, and nothing is taken away later either: no second round trip is made.
        Assert.AreEqual(string.Empty, Context.JSInterop.Invocations
                                             .Single(i => i.Identifier == "BitBlazorUI.Utils.setupTooltip").Arguments[2]);
        Assert.IsFalse(Context.JSInterop.Invocations
                              .Any(i => i.Identifier == "BitBlazorUI.Utils.syncAriaDescription"));
    }

    [TestMethod]
    public void BitTooltipShouldTakeTheMirroredRelationshipAwayWhenItIsGivenUp()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
        });

        component.Render(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.Relationship, BitTooltipRelationship.None);
        });

        Assert.AreEqual("aria-describedby", Context.JSInterop.Invocations
                                                   .Single(i => i.Identifier == "BitBlazorUI.Utils.setupTooltip").Arguments[2]);

        var invocation = Context.JSInterop.Invocations
                                .Single(i => i.Identifier == "BitBlazorUI.Utils.syncAriaDescription");

        Assert.AreEqual(string.Empty, invocation.Arguments[2]);
    }

    [TestMethod]
    public void BitTooltipShouldMirrorTheRelationshipOnlyWhenItChanges()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
        });

        component.Render(parameters => parameters.Add(p => p.Text, "Another tip"));

        // The attribute is written from JavaScript, so a call per render would be a round trip per render
        // for something that changes with the relationship alone.
        Assert.AreEqual(1, Context.JSInterop.Invocations
                                 .Count(i => i.Identifier == "BitBlazorUI.Utils.setupTooltip"));
        Assert.AreEqual(0, Context.JSInterop.Invocations
                                 .Count(i => i.Identifier == "BitBlazorUI.Utils.syncAriaDescription"));
    }

    [TestMethod]
    public void BitTooltipAPointerDownInsideTheTooltipShouldNotCountAsTheOneThatFocusesTheAnchor()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.Interactive, true);
        });

        // Selecting the text of an interactive tooltip is a press inside the tooltip, not the press that
        // focuses the anchor, so the keyboard arriving afterwards is still answered as the keyboard.
        component.Find(".bit-ttp-wrp").TriggerEvent("onpointerdown", Mouse());
        component.Find(".bit-ttp").TriggerEvent("onfocusin", new FocusEventArgs());

        Assert.IsTrue(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
    }

    [TestMethod]
    public void BitTooltipBoundOneWayShouldLeaveTheKeyboardPressAlone()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.Shown, false);
            parameters.Add(p => p.ShowOnClick, true);
        });

        component.Find(".bit-ttp").AssertDoesNotHear("onkeydown");

        // The page owns the state, so nothing that happens on the anchor changes it.
        Assert.IsFalse(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
    }

    [TestMethod]
    public void BitTooltipDisabledShouldRefuseTheKeyboardPress()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.ShowOnClick, true);
            parameters.Add(p => p.Disabled, true);
        });

        component.Find(".bit-ttp").TriggerEvent("onkeydown", new KeyboardEventArgs { Key = "Enter" });

        Assert.IsFalse(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
    }



    [TestMethod]
    public async Task BitTooltipTheEscapeTheJsSideTakesShouldDismissIt()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.DefaultShown, true);
        });

        // Shown and dismissible is what the JS side reads to take the key on the spot, before it travels on.
        Assert.IsTrue(component.Find(".bit-ttp-wrp").HasAttribute("data-bit-ttp-esc"));

        await component.InvokeAsync(component.Instance._OnEscape);

        Assert.IsFalse(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
    }

    [TestMethod]
    public async Task BitTooltipNoDismissOnEscapeShouldLeaveTheKeyToOthers()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.DefaultShown, true);
            parameters.Add(p => p.NoDismissOnEscape, true);
        });

        // Not marked, so the JS side lets the key travel on to a dialog around the tooltip.
        Assert.IsFalse(component.Find(".bit-ttp-wrp").HasAttribute("data-bit-ttp-esc"));

        await component.InvokeAsync(component.Instance._OnEscape);

        Assert.IsTrue(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
    }

    [TestMethod]
    public async Task BitTooltipControlledExternallyShouldLeaveTheKeyToOthers()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.Shown, true);
        });

        Assert.IsFalse(component.Find(".bit-ttp-wrp").HasAttribute("data-bit-ttp-esc"));

        await component.InvokeAsync(component.Instance._OnEscape);

        Assert.IsTrue(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
    }

    [TestMethod]
    public async Task BitTooltipEscapeWhileHoveredShouldStayDismissedUntilThePointerComesBack()
    {
        var component = RenderComponent<BitTooltip>(parameters => parameters.Add(p => p.Text, "Tip"));

        component.Find(".bit-ttp").TriggerEvent("onpointerenter", Mouse());

        Assert.IsTrue(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));

        // The focus is elsewhere on the page, so the key reaches the tooltip through the document listener.
        await component.InvokeAsync(component.Instance._OnEscape);

        Assert.IsFalse(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));

        // The pointer leaving and coming back is asking for it again.
        component.Find(".bit-ttp").TriggerEvent("onpointerleave", Mouse());
        component.Find(".bit-ttp").TriggerEvent("onpointerenter", Mouse());

        Assert.IsTrue(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
    }

    [TestMethod]
    public void BitTooltipShouldDisposeItsJsRegistration()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Id, "tip");
            parameters.Add(p => p.Text, "Tip");
        });

        Context.DisposeComponentsAsync().GetAwaiter().GetResult();

        var invocation = Context.JSInterop.Invocations.Single(i => i.Identifier == "BitBlazorUI.Utils.disposeTooltip");

        Assert.AreEqual("tip", invocation.Arguments[0]);
    }



    [TestMethod]
    public void BitTooltipGroupShouldHandItsHideDelayToTheTooltipsThatHaveNone()
    {
        var component = RenderComponent<BitTooltipGroupTest>(parameters =>
        {
            parameters.Add(p => p.ShowDelay, 0);
            // Long enough that the assertion right after the leave is not racing the delay it is there to prove.
            parameters.Add(p => p.HideDelay, 200);
        });

        component.Find("#first").TriggerEvent("onpointerenter", Mouse());
        component.Find("#first").TriggerEvent("onpointerleave", Mouse());

        // The group's grace holds the tooltip while the pointer crosses into it.
        Assert.IsTrue(component.Find("#first .bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));

        component.WaitForAssertion(
            () => Assert.IsFalse(component.Find("#first .bit-ttp-wrp").ClassList.Contains("bit-ttp-vis")),
            TimeSpan.FromSeconds(5));

        // The third names a hide delay of zero, which the group does not fill in over.
        component.Find("#third").TriggerEvent("onpointerenter", Mouse());
        component.Find("#third").TriggerEvent("onpointerleave", Mouse());

        Assert.IsFalse(component.Find("#third .bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
    }

    // Only the primary button focuses what it presses; the focus after any other one is the keyboard's.
    [TestMethod]
    public void BitTooltipShouldAnswerTheFocusThatFollowsASecondaryButtonPress()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.ShowOnHover, false);
        });

        component.Find(".bit-ttp").TriggerEvent("onpointerdown", new PointerEventArgs { Button = 2 });
        component.Find(".bit-ttp").TriggerEvent("onfocusin", new FocusEventArgs());

        Assert.IsTrue(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
    }

    // DefaultShown seeds a state the page only listens to, and the page hears about it.
    [TestMethod]
    public void BitTooltipDefaultShownShouldBeReportedThroughShownChanged()
    {
        bool? reported = null;

        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.DefaultShown, true);
            parameters.Add(p => p.ShownChanged, EventCallback.Factory.Create<bool>(this, v => reported = v));
        });

        Assert.AreEqual(true, reported);
        Assert.IsTrue(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));

        // Bound through the callback, the triggers still drive it.
        component.Find(".bit-ttp").TriggerEvent("onkeydown", new KeyboardEventArgs { Key = "Escape" });

        Assert.AreEqual(false, reported);
    }

    // A state bound both ways is the tooltip's to change, so the Hide method takes it away and reports it.
    [TestMethod]
    public async Task BitTooltipTheHideMethodShouldWorkOnATwoWayBoundTooltip()
    {
        var component = RenderComponent<BitTooltip>(parameters =>
        {
            parameters.Add(p => p.Text, "Tip");
            parameters.Add(p => p.Shown, true);
            parameters.Add(p => p.ShownChanged, EventCallback.Factory.Create<bool>(this, _ => { }));
        });

        Assert.IsTrue(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));

        await component.InvokeAsync(() => component.Instance.Hide());

        Assert.IsFalse(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
    }

    [TestMethod]
    public void BitTooltipShouldTakeWhatItDidNotSetFromTheCascadingParameters()
    {
        var component = RenderComponent<BitTooltipCascadingParamsTest>();

        var root = component.Find("#cascaded");

        foreach (var cls in new[] { "bit-ttp-pri", "bit-ttp-lg", "bit-ttp-flw", "bit-ttp-nan", "cascaded-root" })
        {
            Assert.IsTrue(root.ClassList.Contains(cls), cls);
        }

        Assert.IsFalse(root.ClassList.Contains("bit-ttp-itr"));

        var style = root.GetAttribute("style")!;

        foreach (var declaration in new[] { "margin: 1px;", "--bit-ttp-offset:16px", "--bit-ttp-arrow-size:20px", "--bit-ttp-max-width:12rem", "--bit-ttp-zindex:50" })
        {
            StringAssert.Contains(style, declaration);
        }

        Assert.AreEqual("cascaded-ttp", root.GetAttribute("aria-labelledby"));

        var wrapper = root.QuerySelector(".bit-ttp-wrp")!;

        Assert.IsTrue(wrapper.ClassList.Contains("bit-ttp-btm"));
        Assert.IsFalse(wrapper.HasAttribute("data-bit-ttp-esc"));
        Assert.IsNull(wrapper.QuerySelector(".bit-ttp-arw"));
        Assert.IsTrue(root.QuerySelector(".bit-ttp-ctn")!.ClassList.Contains("cascaded-tooltip"));

        // LazyRender came from the cascade before the content was first decided on.
        Assert.AreEqual(string.Empty, root.QuerySelector(".bit-ttp-ctn")!.TextContent);
    }

    [TestMethod]
    public void BitTooltipShouldKeepWhatItSetItselfOverTheCascadingParameters()
    {
        var component = RenderComponent<BitTooltipCascadingParamsTest>();

        var root = component.Find("#own");

        Assert.IsTrue(root.ClassList.Contains("bit-ttp-err"));
        Assert.IsTrue(root.ClassList.Contains("bit-ttp-sm"));
        Assert.IsTrue(root.ClassList.Contains("bit-ttp-itr"));
        Assert.IsFalse(root.ClassList.Contains("bit-ttp-pri"));
        Assert.IsFalse(root.ClassList.Contains("bit-ttp-lg"));

        var style = root.GetAttribute("style")!;

        StringAssert.Contains(style, "--bit-ttp-offset:4px");
        Assert.IsFalse(style.Contains("--bit-ttp-offset:16px"));

        Assert.AreEqual("own-ttp", root.GetAttribute("aria-describedby"));
        Assert.IsNull(root.GetAttribute("aria-labelledby"));

        var wrapper = root.QuerySelector(".bit-ttp-wrp")!;

        Assert.IsTrue(wrapper.ClassList.Contains("bit-ttp-lft"));
        Assert.IsNotNull(wrapper.QuerySelector(".bit-ttp-arw"));
        Assert.AreEqual("Own", root.QuerySelector(".bit-ttp-ctn")!.TextContent);
    }

    [TestMethod]
    public void BitTooltipShouldTakeTheCascadedDelayUnlessAGroupSetsOne()
    {
        var component = RenderComponent<BitTooltipCascadingParamsTest>();

        // The cascade's five seconds hold the first tooltip back.
        component.Find("#cascaded").TriggerEvent("onpointerenter", Mouse());

        Assert.IsFalse(component.Find("#cascaded .bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));

        // The group around the third is nearer, so its fifth of a second is the one waited out - long enough that
        // the read right after the enter is not racing it on a loaded machine.
        component.Find("#grouped").TriggerEvent("onpointerenter", Mouse());

        Assert.IsFalse(component.Find("#grouped .bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));

        component.WaitForAssertion(
            () => Assert.IsTrue(component.Find("#grouped .bit-ttp-wrp").ClassList.Contains("bit-ttp-vis")),
            TimeSpan.FromSeconds(3));

        Assert.IsFalse(component.Find("#cascaded .bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
    }
}
