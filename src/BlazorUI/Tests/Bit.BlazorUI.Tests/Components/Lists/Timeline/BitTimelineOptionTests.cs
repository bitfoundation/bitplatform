using System;
using Bunit;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Lists.Timeline;

/// <summary>
/// The BitTimelineOption on its own: what its parameters put into the item the timeline renders for it (its texts and the
/// templates that take their place, its dot and icon, its own color, size, variant, line style and direction, its class
/// and style, its name and tooltip), its click, which is what turns its item into a control, and its disabled state.
/// </summary>
[TestClass]
public class BitTimelineOptionTests : BunitTestContext
{
    [TestMethod]
    public void BitTimelineOptionShouldRenderItsTextsInTheirOwnParts()
    {
        var component = RenderTimeline(timeline =>
        {
            timeline.AddChildContent<BitTimelineOption>(o => o.Add(p => p.PrimaryText, "2024").Add(p => p.SecondaryText, "Founded"));
            timeline.AddChildContent<BitTimelineOption>(o => o.Add(p => p.PrimaryText, "2025"));
        });

        var items = component.FindAll(".bit-tln-itm");

        Assert.AreEqual("2024", items[0].QuerySelector(".bit-tln-pcn .bit-tln-ttx")!.TextContent);
        Assert.AreEqual("Founded", items[0].QuerySelector(".bit-tln-scn .bit-tln-ttx")!.TextContent);

        Assert.AreEqual("2025", items[1].QuerySelector(".bit-tln-pcn .bit-tln-ttx")!.TextContent);
        Assert.IsNull(items[1].QuerySelector(".bit-tln-scn .bit-tln-ttx"));
    }

    [TestMethod]
    public void BitTimelineOptionShouldRenderItsContentTemplatesInPlaceOfItsTextsWithItselfAsTheContext()
    {
        var component = RenderTimeline(timeline =>
        {
            timeline.AddChildContent<BitTimelineOption>(o => o
                .Add(p => p.Key, "first")
                .Add(p => p.PrimaryText, "Plain primary")
                .Add(p => p.SecondaryText, "Plain secondary")
                .Add(p => p.PrimaryContent, option => $"<b class=\"pc\">{option.Key}</b>")
                .Add(p => p.SecondaryContent, option => $"<i class=\"sc\">{option.PrimaryText}</i>"));
        });

        var item = component.Find(".bit-tln-itm");

        Assert.AreEqual("first", item.QuerySelector(".bit-tln-pcn .pc")!.TextContent);
        Assert.AreEqual("Plain primary", item.QuerySelector(".bit-tln-scn .sc")!.TextContent);
        Assert.IsNull(item.QuerySelector(".bit-tln-ttx"));
    }

    [TestMethod]
    public void BitTimelineOptionShouldRenderItsTemplateInPlaceOfAllOfItsParts()
    {
        var component = RenderTimeline(timeline =>
        {
            timeline.AddChildContent<BitTimelineOption>(o => o
                .Add(p => p.PrimaryText, "Ignored")
                .Add(p => p.Template, option => $"<div class=\"tpl\">{option.PrimaryText}!</div>"));
            timeline.AddChildContent<BitTimelineOption>(o => o.Add(p => p.PrimaryText, "Plain"));
        });

        var items = component.FindAll(".bit-tln-itm");

        Assert.AreEqual("Ignored!", items[0].QuerySelector(".tpl")!.TextContent);
        Assert.IsNull(items[0].QuerySelector(".bit-tln-pcn"));
        Assert.IsNull(items[0].QuerySelector(".bit-tln-dot"));
        Assert.IsFalse(items[0].ClassList.Contains("bit-tln-prt"));

        Assert.IsNotNull(items[1].QuerySelector(".bit-tln-pcn"));
        Assert.IsTrue(items[1].ClassList.Contains("bit-tln-prt"));
    }

    [TestMethod]
    public void BitTimelineOptionShouldDrawItsDotWithItsIconPreferringTheIconInfoOverTheIconName()
    {
        var component = RenderTimeline(timeline =>
        {
            timeline.AddChildContent<BitTimelineOption>(o => o.Add(p => p.PrimaryText, "A").Add(p => p.IconName, "Airplane"));
            timeline.AddChildContent<BitTimelineOption>(o => o.Add(p => p.PrimaryText, "B").Add(p => p.IconName, "Airplane").Add(p => p.Icon, BitIconInfo.Css("my-icon")));
            timeline.AddChildContent<BitTimelineOption>(o => o.Add(p => p.PrimaryText, "C"));
        });

        var items = component.FindAll(".bit-tln-itm");

        Assert.IsTrue(items[0].QuerySelector(".bit-tln-dot .bit-tln-ico")!.ClassList.Contains("bit-icon--Airplane"));

        var info = items[1].QuerySelector(".bit-tln-dot .bit-tln-ico")!;
        Assert.IsTrue(info.ClassList.Contains("my-icon"));
        Assert.IsFalse(info.ClassList.Contains("bit-icon--Airplane"));

        Assert.IsNotNull(items[2].QuerySelector(".bit-tln-dot"));
        Assert.IsNull(items[2].QuerySelector(".bit-tln-ico"));
    }

    [TestMethod]
    public void BitTimelineOptionShouldHideItsDotOrDrawItWithItsDotTemplate()
    {
        var component = RenderTimeline(timeline =>
        {
            timeline.AddChildContent<BitTimelineOption>(o => o.Add(p => p.PrimaryText, "Hidden").Add(p => p.HideDot, true).Add(p => p.IconName, "Airplane"));
            timeline.AddChildContent<BitTimelineOption>(o => o
                .Add(p => p.PrimaryText, "Custom")
                .Add(p => p.DotTemplate, option => $"<span class=\"own-dot\">{option.PrimaryText}</span>"));
        });

        var items = component.FindAll(".bit-tln-itm");

        // A hidden dot keeps its place on the axis without drawing anything.
        Assert.IsNull(items[0].QuerySelector(".bit-tln-dot"));
        Assert.IsNull(items[0].QuerySelector(".bit-tln-ico"));
        Assert.IsNotNull(items[0].QuerySelector(".bit-tln-hdd"));
        Assert.IsTrue(items[0].QuerySelector(".bit-tln-dvd")!.ClassList.Contains("bit-tln-dvh"));

        Assert.AreEqual("Custom", items[1].QuerySelector(".bit-tln-dvd .own-dot")!.TextContent);
        Assert.IsNull(items[1].QuerySelector(".bit-tln-dot"));
    }

    [TestMethod]
    public void BitTimelineOptionShouldStyleItsOwnItemOverTheLookOfTheTimeline()
    {
        var component = RenderTimeline(timeline =>
        {
            timeline.AddChildContent<BitTimelineOption>(o => o
                .Add(p => p.PrimaryText, "Own")
                .Add(p => p.Color, BitColor.Error)
                .Add(p => p.Size, BitSize.Large)
                .Add(p => p.Variant, BitVariant.Outline)
                .Add(p => p.LineStyle, BitLineStyle.Dashed)
                .Add(p => p.Reversed, true));
            timeline.AddChildContent<BitTimelineOption>(o => o.Add(p => p.PrimaryText, "Plain"));
        });

        var items = component.FindAll(".bit-tln-itm");

        foreach (var cls in new[] { "bit-tln-ier", "bit-tln-ilg", "bit-tln-ivo", "bit-tln-ild", "bit-tln-irv" })
        {
            Assert.IsTrue(items[0].ClassList.Contains(cls), cls);
            Assert.IsFalse(items[1].ClassList.Contains(cls), cls);
        }
    }

    [TestMethod]
    public void BitTimelineOptionShouldPutItsClassStyleAndTitleOnItsItem()
    {
        var component = RenderTimeline(timeline =>
        {
            timeline.Add(p => p.Styles, new BitTimelineClassStyles { Item = "margin:1px" });
            timeline.AddChildContent<BitTimelineOption>(o => o
                .Add(p => p.PrimaryText, "Own")
                .Add(p => p.Class, "own-item")
                .Add(p => p.Style, "color:red")
                .Add(p => p.Title, "The first one"));
            timeline.AddChildContent<BitTimelineOption>(o => o.Add(p => p.PrimaryText, "Plain"));
        });

        var items = component.FindAll(".bit-tln-itm");

        Assert.IsTrue(items[0].ClassList.Contains("own-item"));
        Assert.AreEqual("color:red;margin:1px", items[0].GetAttribute("style"));
        Assert.AreEqual("The first one", items[0].GetAttribute("title"));

        Assert.IsFalse(items[1].ClassList.Contains("own-item"));
        Assert.AreEqual("margin:1px", items[1].GetAttribute("style"));
        Assert.IsNull(items[1].GetAttribute("title"));
    }

    [TestMethod]
    public void BitTimelineOptionShouldTurnItsItemIntoAControlOnlyWhenItListensToItsClick()
    {
        BitTimelineOption? clicked = null;

        var component = RenderTimeline(timeline =>
        {
            timeline.AddChildContent<BitTimelineOption>(o => o
                .Add(p => p.PrimaryText, "Clickable")
                .Add(p => p.AriaLabel, "Open the first")
                .Add(p => p.OnClick, (BitTimelineOption o) => clicked = o));
            timeline.AddChildContent<BitTimelineOption>(o => o.Add(p => p.PrimaryText, "Static").Add(p => p.AriaLabel, "The second"));
        });

        var items = component.FindAll(".bit-tln-itm");
        var button = items[0].QuerySelector("[role=button]")!;

        // The control is named, not the list item around it.
        Assert.IsTrue(items[0].ClassList.Contains("bit-tln-int"));
        Assert.AreEqual("0", button.GetAttribute("tabindex"));
        Assert.AreEqual("Open the first", button.GetAttribute("aria-label"));
        Assert.IsNull(items[0].GetAttribute("aria-label"));

        // A presentational item is no control, and is named itself.
        Assert.IsNull(items[1].QuerySelector("[role=button]"));
        Assert.IsFalse(items[1].ClassList.Contains("bit-tln-int"));
        Assert.AreEqual("The second", items[1].GetAttribute("aria-label"));

        button.Click();

        Assert.AreSame(component.FindComponents<BitTimelineOption>()[0].Instance, clicked);
    }

    [TestMethod]
    public void BitTimelineOptionDisabledShouldSaySoOnceAndNotRaiseItsClick()
    {
        var clicks = 0;

        var component = RenderTimeline(timeline =>
        {
            timeline.AddChildContent<BitTimelineOption>(o => o.Add(p => p.PrimaryText, "Clickable").Add(p => p.IsDisabled, true).Add(p => p.OnClick, (BitTimelineOption _) => clicks++));
            timeline.AddChildContent<BitTimelineOption>(o => o.Add(p => p.PrimaryText, "Static").Add(p => p.IsDisabled, true));
        });

        var items = component.FindAll(".bit-tln-itm");
        var button = items[0].QuerySelector("[role=button]")!;

        Assert.IsTrue(items[0].ClassList.Contains("bit-tln-ids"));
        Assert.AreEqual("true", button.GetAttribute("aria-disabled"));
        Assert.IsNull(button.GetAttribute("tabindex"));
        Assert.IsNull(items[0].GetAttribute("aria-disabled"));

        // With no control to carry it, the item itself says so.
        Assert.IsTrue(items[1].ClassList.Contains("bit-tln-ids"));
        Assert.AreEqual("true", items[1].GetAttribute("aria-disabled"));

        button.Click();

        Assert.AreEqual(0, clicks);
    }

    [TestMethod]
    public void BitTimelineOptionShouldRenderItsNewParametersWhenTheyChange()
    {
        var component = RenderTimeline(timeline =>
        {
            timeline.AddChildContent<BitTimelineOption>(o => o.Add(p => p.PrimaryText, "Draft"));
        });

        component.FindComponent<BitTimelineOption>().Render(p => p.Add(o => o.PrimaryText, "Published").Add(o => o.Color, BitColor.Success));

        var item = component.Find(".bit-tln-itm");

        Assert.AreEqual("Published", item.QuerySelector(".bit-tln-ttx")!.TextContent);
        Assert.IsTrue(item.ClassList.Contains("bit-tln-isu"));
    }

    [TestMethod]
    public void BitTimelineOptionOutsideATimelineShouldRenderNothing()
    {
        var component = RenderComponent<BitTimelineOption>(parameters => parameters.Add(p => p.PrimaryText, "Alone"));

        Assert.AreEqual(string.Empty, component.Markup.Trim());
    }

    private IRenderedComponent<BitTimeline<BitTimelineOption>> RenderTimeline(Action<ComponentParameterCollectionBuilder<BitTimeline<BitTimelineOption>>> build)
    {
        return RenderComponent(build);
    }
}
