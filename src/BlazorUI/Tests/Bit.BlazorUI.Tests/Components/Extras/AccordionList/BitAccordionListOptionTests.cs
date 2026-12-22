using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.AccordionList;

/// <summary>
/// What a <see cref="BitAccordionListOption"/> declared in markup brings to its list: where it may be placed, the key it
/// registers under, the parameters and templates its own item is drawn from, and its registration as it is added to,
/// changed in and removed from a list that is already there.
/// </summary>
[TestClass]
public class BitAccordionListOptionTests : BunitTestContext
{
    [TestMethod]
    public void BitAccordionListOptionShouldRefuseToRenderOutsideOfAnAccordionList()
    {
        // Refused by rendering nothing and saying why, once, rather than by throwing out of the lifecycle.
        var log = TestMisuseLog.AddTo(Services);

        var component = RenderComponent<BitAccordionListOption>(parameters => parameters.Add(p => p.Title, "Lonely"));
        component.Render();

        Assert.AreEqual("", component.Markup.Trim());
        Assert.AreEqual(1, log.Warnings.Count(w => w.Contains(nameof(BitAccordionListOption), StringComparison.Ordinal)));
    }

    [TestMethod]
    public void BitAccordionListOptionShouldRefuseToRenderInAListOfAnotherItemType()
    {
        // A list closed over another item type cascades no parent an option can register with, so the option renders
        // nothing in it.
        var component = RenderComponent<BitAccordionList<BitAccordionListItem>>(parameters =>
            parameters.AddChildContent<BitAccordionListOption>(o => o.Add(p => p.Title, "Misplaced")));

        Assert.DoesNotContain("Misplaced", component.Markup);
    }

    [TestMethod]
    public void BitAccordionListOptionShouldRenderItsTitleAndDescriptionInItsHeader()
    {
        var component = RenderList(parameters =>
        {
            parameters.AddChildContent<BitAccordionListOption>(o =>
            {
                o.Add(p => p.Title, "Shipping");
                o.Add(p => p.Description, "Rates and times");
            });
        });

        component.WaitForAssertion(() =>
        {
            var header = component.Find(".bit-acd-hdr");
            Assert.AreEqual("Shipping", header.QuerySelector(".bit-acd-ttl")!.TextContent.Trim());
            Assert.AreEqual("Rates and times", header.QuerySelector(".bit-acd-des")!.TextContent.Trim());
        });
    }

    [TestMethod]
    public void BitAccordionListOptionShouldRenderItsChildContentAsItsBody()
    {
        var component = RenderList(parameters =>
        {
            parameters.AddChildContent<BitAccordionListOption>(o =>
            {
                o.Add(p => p.Title, "A");
                o.Add(p => p.IsExpanded, true);
                o.AddChildContent("<p class=\"inline\">Inline body</p>");
            });
        });

        component.WaitForAssertion(() => Assert.AreEqual("Inline body", component.Find(".bit-acd-con .bit-acl-bdy .inline").TextContent));
    }

    [TestMethod]
    public void BitAccordionListOptionShouldHandItselfToItsBodyTemplate()
    {
        RenderFragment<BitAccordionListOption> body = option => builder => builder.AddContent(0, $"Body of {option.Title}");

        var component = RenderList(parameters =>
        {
            parameters.AddChildContent<BitAccordionListOption>(o =>
            {
                o.Add(p => p.Title, "Billing");
                o.Add(p => p.IsExpanded, true);
                o.Add(p => p.Body, body);
            });
        });

        component.WaitForAssertion(() => Assert.AreEqual("Body of Billing", component.Find(".bit-acl-bdy").TextContent.Trim()));
    }

    [TestMethod]
    public void BitAccordionListOptionShouldPreferItsChildContentOverItsBodyTemplate()
    {
        RenderFragment<BitAccordionListOption> body = _ => builder => builder.AddContent(0, "From the template");

        var component = RenderList(parameters =>
        {
            parameters.AddChildContent<BitAccordionListOption>(o =>
            {
                o.Add(p => p.Title, "A");
                o.Add(p => p.IsExpanded, true);
                o.Add(p => p.Body, body);
                o.AddChildContent("From the child content");
            });
        });

        component.WaitForAssertion(() => Assert.AreEqual("From the child content", component.Find(".bit-acl-bdy").TextContent.Trim()));
    }

    [TestMethod]
    public void BitAccordionListOptionShouldHandItselfToItsHeaderTemplate()
    {
        RenderFragment<BitAccordionListOption> header = option => builder =>
        {
            builder.OpenElement(0, "span");
            builder.AddAttribute(1, "class", "custom-header");
            builder.AddContent(2, $"{option.Title} ({option.Key})");
            builder.CloseElement();
        };

        var component = RenderList(parameters =>
        {
            parameters.AddChildContent<BitAccordionListOption>(o =>
            {
                o.Add(p => p.Key, "faq");
                o.Add(p => p.Title, "Questions");
                o.Add(p => p.HeaderTemplate, header);
            });
        });

        component.WaitForAssertion(() =>
        {
            var button = component.Find(".bit-acd-hdr");
            Assert.AreEqual("Questions (faq)", button.QuerySelector(".custom-header")!.TextContent);
            // The template replaces the whole of the header's content: the built-in title and expander are gone.
            Assert.IsNull(button.QuerySelector(".bit-acd-ttl"));
            Assert.IsNull(button.QuerySelector(".bit-acd-eic"));
        });
    }

    [TestMethod]
    public void BitAccordionListOptionShouldReplaceOnlyItsTitleWithItsTitleTemplate()
    {
        RenderFragment<BitAccordionListOption> title = option => builder =>
        {
            builder.OpenElement(0, "b");
            builder.AddContent(1, option.Title!.ToUpperInvariant());
            builder.CloseElement();
        };

        var component = RenderList(parameters =>
        {
            parameters.AddChildContent<BitAccordionListOption>(o =>
            {
                o.Add(p => p.Title, "Returns");
                o.Add(p => p.Description, "Within 30 days");
                o.Add(p => p.TitleTemplate, title);
            });
        });

        component.WaitForAssertion(() =>
        {
            Assert.AreEqual("RETURNS", component.Find(".bit-acd-ttl b").TextContent);
            Assert.AreEqual("Within 30 days", component.Find(".bit-acd-des").TextContent.Trim());
            Assert.AreEqual(1, component.FindAll(".bit-acd-eic").Count);
        });
    }

    [TestMethod]
    public void BitAccordionListOptionShouldReplaceOnlyItsExpanderWithItsExpanderTemplate()
    {
        RenderFragment<BitAccordionListOption> expander = _ => builder =>
        {
            builder.OpenElement(0, "span");
            builder.AddAttribute(1, "class", "custom-expander");
            builder.AddContent(2, "+");
            builder.CloseElement();
        };

        var component = RenderList(parameters =>
        {
            parameters.AddChildContent<BitAccordionListOption>(o =>
            {
                o.Add(p => p.Title, "A");
                o.Add(p => p.ExpanderTemplate, expander);
            });
        });

        component.WaitForAssertion(() =>
        {
            Assert.AreEqual("+", component.Find(".bit-acd-eiw .custom-expander").TextContent);
            Assert.AreEqual(0, component.FindAll(".bit-acd-eic").Count);
            Assert.AreEqual("A", component.Find(".bit-acd-ttl").TextContent.Trim());
        });
    }

    [TestMethod]
    public void BitAccordionListOptionShouldSwapItsExpanderIconWhenItIsExpanded()
    {
        var component = RenderList(parameters =>
        {
            parameters.AddChildContent<BitAccordionListOption>(o =>
            {
                o.Add(p => p.Title, "A");
                o.Add(p => p.ExpanderIconName, "Add");
                o.Add(p => p.ExpandedExpanderIconName, "Remove");
            });
        });

        component.WaitForAssertion(() => Assert.IsTrue(component.Find(".bit-acd-eic").ClassList.Contains("bit-icon--Add")));

        component.Find(".bit-acd-hdr").Click();

        component.WaitForAssertion(() =>
        {
            var icon = component.Find(".bit-acd-eic");
            Assert.IsTrue(icon.ClassList.Contains("bit-icon--Remove"));
            Assert.IsFalse(icon.ClassList.Contains("bit-icon--Add"));
        });
    }

    [TestMethod]
    public void BitAccordionListOptionShouldPreferItsExternalIconsOverItsIconNames()
    {
        var component = RenderList(parameters =>
        {
            parameters.AddChildContent<BitAccordionListOption>(o =>
            {
                o.Add(p => p.Title, "A");
                o.Add(p => p.Icon, BitIconInfo.Css("fa fa-gear"));
                o.Add(p => p.IconName, "Settings");
                o.Add(p => p.ExpanderIcon, BitIconInfo.Css("fa fa-chevron-down"));
                o.Add(p => p.ExpanderIconName, "Add");
            });
        });

        component.WaitForAssertion(() =>
        {
            var icon = component.Find(".bit-acd-ico");
            Assert.IsTrue(icon.ClassList.Contains("fa-gear"));
            Assert.IsFalse(icon.ClassList.Contains("bit-icon--Settings"));

            var expander = component.Find(".bit-acd-eic");
            Assert.IsTrue(expander.ClassList.Contains("fa-chevron-down"));
            Assert.IsFalse(expander.ClassList.Contains("bit-icon--Add"));
        });
    }

    [TestMethod]
    public void BitAccordionListOptionShouldDecideOnItsExpanderIconOverTheList()
    {
        var component = RenderList(parameters =>
        {
            parameters.Add(p => p.HideExpanderIcon, true);
            parameters.AddChildContent<BitAccordionListOption>(o =>
            {
                o.Add(p => p.Title, "Shows it");
                o.Add(p => p.HideExpanderIcon, false);
            });
            parameters.AddChildContent<BitAccordionListOption>(o => o.Add(p => p.Title, "Follows the list"));
        });

        component.WaitForAssertion(() =>
        {
            var headers = component.FindAll(".bit-acd-hdr");
            Assert.AreEqual(2, headers.Count);
            Assert.IsNotNull(headers[0].QuerySelector(".bit-acd-eiw"));
            Assert.IsNull(headers[1].QuerySelector(".bit-acd-eiw"));
        });
    }

    [TestMethod]
    public void BitAccordionListOptionShouldHideItsOwnExpanderIcon()
    {
        var component = RenderList(parameters =>
        {
            parameters.AddChildContent<BitAccordionListOption>(o =>
            {
                o.Add(p => p.Title, "A");
                o.Add(p => p.HideExpanderIcon, true);
            });
        });

        component.WaitForAssertion(() =>
        {
            Assert.AreEqual(1, component.FindAll(".bit-acd-hdr").Count);
            Assert.AreEqual(0, component.FindAll(".bit-acd-eiw").Count);
        });
    }

    [TestMethod]
    public void BitAccordionListOptionShouldNameItsHeaderWithItsHeaderAriaLabel()
    {
        var component = RenderList(parameters =>
        {
            parameters.AddChildContent<BitAccordionListOption>(o =>
            {
                o.Add(p => p.IconName, "Ringer");
                o.Add(p => p.HeaderAriaLabel, "Notifications");
            });
            parameters.AddChildContent<BitAccordionListOption>(o => o.Add(p => p.Title, "Named by its title"));
        });

        component.WaitForAssertion(() =>
        {
            var headers = component.FindAll(".bit-acd-hdr");
            Assert.AreEqual("Notifications", headers[0].GetAttribute("aria-label"));
            Assert.IsNull(headers[1].GetAttribute("aria-label"));
        });
    }

    [TestMethod]
    public void BitAccordionListOptionShouldPutItsClassAndStyleOnItsOwnItem()
    {
        var component = RenderList(parameters =>
        {
            parameters.AddChildContent<BitAccordionListOption>(o =>
            {
                o.Add(p => p.Title, "A");
                o.Add(p => p.Class, "first-option");
                o.Add(p => p.Style, "margin-top:4px");
            });
            parameters.AddChildContent<BitAccordionListOption>(o => o.Add(p => p.Title, "B"));
        });

        component.WaitForAssertion(() =>
        {
            var items = component.FindAll(".bit-acd");
            Assert.AreEqual(2, items.Count);
            Assert.IsTrue(items[0].ClassList.Contains("first-option"));
            StringAssert.Contains(items[0].GetAttribute("style"), "margin-top:4px");
            Assert.IsFalse(items[1].ClassList.Contains("first-option"));
            Assert.IsFalse((items[1].GetAttribute("style") ?? "").Contains("margin-top"));
        });
    }

    [TestMethod]
    public void BitAccordionListOptionShouldHandItselfToItsActions()
    {
        RenderFragment<BitAccordionListOption> actions = option => builder =>
        {
            builder.OpenElement(0, "button");
            builder.AddAttribute(1, "type", "button");
            builder.AddContent(2, $"Delete {option.Key}");
            builder.CloseElement();
        };

        var component = RenderList(parameters =>
        {
            parameters.AddChildContent<BitAccordionListOption>(o =>
            {
                o.Add(p => p.Key, "invoices");
                o.Add(p => p.Title, "Invoices");
                o.Add(p => p.Actions, actions);
            });
        });

        component.WaitForAssertion(() =>
        {
            var button = component.Find(".bit-acd-act button");
            Assert.AreEqual("Delete invoices", button.TextContent);
            // Outside of the toggle button, so it can be a button of its own.
            Assert.IsNull(component.Find(".bit-acd-hdr").QuerySelector("button"));
        });
    }

    [TestMethod]
    public void BitAccordionListOptionShouldReportItsOwnHeaderClicks()
    {
        var clicked = new List<BitAccordionListOption>();

        var component = RenderList(parameters =>
        {
            parameters.AddChildContent<BitAccordionListOption>(o =>
            {
                o.Add(p => p.Key, "a");
                o.Add(p => p.Title, "A");
                o.Add(p => p.OnClick, (BitAccordionListOption option) => clicked.Add(option));
            });
            parameters.AddChildContent<BitAccordionListOption>(o => o.Add(p => p.Title, "B"));
        });

        component.WaitForAssertion(() => Assert.AreEqual(2, component.FindAll(".bit-acd-hdr").Count));

        component.FindAll(".bit-acd-hdr")[1].Click();
        Assert.AreEqual(0, clicked.Count);

        component.FindAll(".bit-acd-hdr")[0].Click();

        Assert.AreEqual(1, clicked.Count);
        Assert.AreEqual("a", clicked[0].Key);
        Assert.AreEqual("A", clicked[0].Title);
    }

    [TestMethod]
    public void BitAccordionListOptionShouldStillReportTheClicksOfAReadOnlyHeader()
    {
        var clicks = 0;

        var component = RenderList(parameters =>
        {
            parameters.AddChildContent<BitAccordionListOption>(o =>
            {
                o.Add(p => p.Title, "A");
                o.Add(p => p.ReadOnly, true);
                o.Add(p => p.OnClick, (BitAccordionListOption _) => clicks++);
            });
        });

        component.WaitForAssertion(() => Assert.AreEqual(1, component.FindAll(".bit-acd-hdr").Count));

        component.Find(".bit-acd-hdr").Click();

        Assert.AreEqual(1, clicks);
        Assert.AreEqual(0, component.FindAll(".bit-acd-con.bit-acd-cex").Count);
        Assert.AreEqual("true", component.Find(".bit-acd-hdr").GetAttribute("aria-disabled"));
    }

    [TestMethod]
    public void BitAccordionListOptionShouldOverrideTheReadOnlyOfTheList()
    {
        var component = RenderList(parameters =>
        {
            parameters.Add(p => p.ReadOnly, true);
            parameters.AddChildContent<BitAccordionListOption>(o =>
            {
                o.Add(p => p.Title, "Answers");
                o.Add(p => p.ReadOnly, false);
            });
            parameters.AddChildContent<BitAccordionListOption>(o => o.Add(p => p.Title, "Follows the list"));
        });

        component.WaitForAssertion(() => Assert.AreEqual(2, component.FindAll(".bit-acd-hdr").Count));

        component.FindAll(".bit-acd-hdr")[0].Click();
        component.FindAll(".bit-acd-hdr")[1].Click();

        component.WaitForAssertion(() =>
        {
            var contents = component.FindAll(".bit-acd-con");
            Assert.IsTrue(contents[0].ClassList.Contains("bit-acd-cex"));
            Assert.IsFalse(contents[1].ClassList.Contains("bit-acd-cex"));
        });
    }

    [TestMethod]
    public void BitAccordionListOptionShouldNeitherExpandNorReportAClickWhileItIsDisabled()
    {
        var clicks = 0;

        var component = RenderList(parameters =>
        {
            parameters.AddChildContent<BitAccordionListOption>(o =>
            {
                o.Add(p => p.Title, "A");
                o.Add(p => p.IsDisabled, true);
                o.Add(p => p.OnClick, (BitAccordionListOption _) => clicks++);
            });
            parameters.AddChildContent<BitAccordionListOption>(o => o.Add(p => p.Title, "B"));
        });

        component.WaitForAssertion(() => Assert.AreEqual(2, component.FindAll(".bit-acd-hdr").Count));

        var headers = component.FindAll(".bit-acd-hdr");
        Assert.AreEqual("true", headers[0].GetAttribute("aria-disabled"));
        Assert.AreEqual("-1", headers[0].GetAttribute("tabindex"));
        Assert.IsTrue(component.FindAll(".bit-acd")[0].ClassList.Contains("bit-dis"));
        Assert.IsNull(headers[1].GetAttribute("aria-disabled"));
        Assert.AreEqual("0", headers[1].GetAttribute("tabindex"));

        headers[0].Click();

        Assert.AreEqual(0, clicks);
        Assert.AreEqual(0, component.FindAll(".bit-acd-con.bit-acd-cex").Count);
    }

    [TestMethod]
    public void BitAccordionListOptionShouldExpandEveryOptionThatAsksForItInTheMultipleExpandMode()
    {
        var component = RenderList(parameters =>
        {
            parameters.Add(p => p.Multiple, true);
            parameters.AddChildContent<BitAccordionListOption>(o =>
            {
                o.Add(p => p.Key, "a");
                o.Add(p => p.Title, "A");
                o.Add(p => p.IsExpanded, true);
            });
            parameters.AddChildContent<BitAccordionListOption>(o =>
            {
                o.Add(p => p.Key, "b");
                o.Add(p => p.Title, "B");
            });
            parameters.AddChildContent<BitAccordionListOption>(o =>
            {
                o.Add(p => p.Key, "c");
                o.Add(p => p.Title, "C");
                o.Add(p => p.IsExpanded, true);
            });
        });

        component.WaitForAssertion(() =>
        {
            var contents = component.FindAll(".bit-acd-con");
            Assert.AreEqual(3, contents.Count);
            Assert.IsTrue(contents[0].ClassList.Contains("bit-acd-cex"));
            Assert.IsFalse(contents[1].ClassList.Contains("bit-acd-cex"));
            Assert.IsTrue(contents[2].ClassList.Contains("bit-acd-cex"));
            CollectionAssert.AreEqual(new[] { "a", "c" }, component.Instance.GetExpandedKeys().ToArray());
        });
    }

    [TestMethod]
    public void BitAccordionListOptionShouldExpandOnlyTheFirstOptionThatAsksForItInTheSingleExpandMode()
    {
        var component = RenderList(parameters =>
        {
            parameters.AddChildContent<BitAccordionListOption>(o =>
            {
                o.Add(p => p.Key, "a");
                o.Add(p => p.Title, "A");
            });
            parameters.AddChildContent<BitAccordionListOption>(o =>
            {
                o.Add(p => p.Key, "b");
                o.Add(p => p.Title, "B");
                o.Add(p => p.IsExpanded, true);
            });
            parameters.AddChildContent<BitAccordionListOption>(o =>
            {
                o.Add(p => p.Key, "c");
                o.Add(p => p.Title, "C");
                o.Add(p => p.IsExpanded, true);
            });
        });

        component.WaitForAssertion(() =>
        {
            Assert.AreEqual(3, component.FindAll(".bit-acd-con").Count);
            Assert.AreEqual(1, component.FindAll(".bit-acd-con.bit-acd-cex").Count);
            CollectionAssert.AreEqual(new[] { "b" }, component.Instance.GetExpandedKeys().ToArray());
        });
    }

    [TestMethod]
    public void BitAccordionListOptionShouldBeExpandedByTheListsDefaultsRatherThanItsOwn()
    {
        var component = RenderList(parameters =>
        {
            parameters.Add(p => p.DefaultExpandedKey, "b");
            parameters.AddChildContent<BitAccordionListOption>(o =>
            {
                o.Add(p => p.Key, "a");
                o.Add(p => p.Title, "A");
                o.Add(p => p.IsExpanded, true);
            });
            parameters.AddChildContent<BitAccordionListOption>(o =>
            {
                o.Add(p => p.Key, "b");
                o.Add(p => p.Title, "B");
            });
        });

        component.WaitForAssertion(() => CollectionAssert.AreEqual(new[] { "b" }, component.Instance.GetExpandedKeys().ToArray()));
    }

    [TestMethod]
    public void BitAccordionListOptionWithoutAKeyShouldBeGivenOneThatNoOtherOptionHas()
    {
        RenderFragment<BitAccordionListOption> title = option => builder => builder.AddContent(0, $"key:{option.Key}");

        var component = RenderList(parameters =>
        {
            parameters.Add(p => p.Multiple, true);
            // The explicit key takes the first key the list would generate.
            parameters.AddChildContent<BitAccordionListOption>(o =>
            {
                o.Add(p => p.Key, "0");
                o.Add(p => p.TitleTemplate, title);
            });
            parameters.AddChildContent<BitAccordionListOption>(o => o.Add(p => p.TitleTemplate, title));
            parameters.AddChildContent<BitAccordionListOption>(o => o.Add(p => p.TitleTemplate, title));
        });

        component.WaitForAssertion(() =>
        {
            var titles = component.FindAll(".bit-acd-ttl").Select(t => t.TextContent.Trim()).ToArray();
            Assert.AreEqual(3, titles.Length);
            Assert.AreEqual("key:0", titles[0]);
            Assert.AreEqual(3, titles.Distinct().Count(), string.Join(", ", titles));
        });

        foreach (var header in component.FindAll(".bit-acd-hdr").ToList())
        {
            header.Click();
        }

        component.WaitForAssertion(() =>
        {
            var keys = component.Instance.GetExpandedKeys();
            Assert.AreEqual(3, keys.Count);
            Assert.AreEqual(3, keys.Distinct().Count());
            Assert.AreEqual("0", keys[0]);
        });
    }

    [TestMethod]
    public void BitAccordionListOptionShouldRegisterWhenItIsAddedToAListThatIsAlreadyThere()
    {
        var showSecond = false;
        RenderFragment options = builder =>
        {
            builder.OpenComponent<BitAccordionListOption>(0);
            builder.AddComponentParameter(1, nameof(BitAccordionListOption.Key), "a");
            builder.AddComponentParameter(2, nameof(BitAccordionListOption.Title), "A");
            builder.CloseComponent();

            if (showSecond)
            {
                builder.OpenComponent<BitAccordionListOption>(3);
                builder.AddComponentParameter(4, nameof(BitAccordionListOption.Key), "b");
                builder.AddComponentParameter(5, nameof(BitAccordionListOption.Title), "B");
                builder.AddComponentParameter(6, nameof(BitAccordionListOption.IsExpanded), true);
                builder.CloseComponent();
            }
        };

        var component = RenderList(parameters => parameters.Add(p => p.ChildContent, options));

        component.WaitForAssertion(() => Assert.AreEqual(1, component.FindAll(".bit-acd").Count));

        showSecond = true;
        component.Render(parameters => parameters.Add(p => p.ChildContent, options));

        component.WaitForAssertion(() =>
        {
            Assert.AreEqual(2, component.FindAll(".bit-acd").Count);
            Assert.AreEqual("B", component.FindAll(".bit-acd-ttl")[1].TextContent.Trim());
            // The option that arrives expanded opens itself on registration, as one of the first render does.
            CollectionAssert.AreEqual(new[] { "b" }, component.Instance.GetExpandedKeys().ToArray());
            Assert.IsTrue(component.FindAll(".bit-acd-con")[1].ClassList.Contains("bit-acd-cex"));
        });
    }

    [TestMethod]
    public async Task BitAccordionListOptionShouldUnregisterAndTakeItsExpandedKeyAlongWhenItIsRemoved()
    {
        var component = RenderComponent<BitAccordionListOptionsOrderTest>(parameters =>
        {
            parameters.Add(p => p.Multiple, true);
            parameters.Add(p => p.ShowMiddle, true);
        });

        component.FindAll(".bit-acd-hdr")[0].Click();
        component.FindAll(".bit-acd-hdr")[1].Click();
        CollectionAssert.AreEqual(new[] { "first", "middle" }, component.Instance.List!.GetExpandedKeys().ToArray());

        component.Render(parameters => parameters.Add(p => p.ShowMiddle, false));

        component.WaitForAssertion(() =>
        {
            Assert.AreEqual(2, component.FindAll(".bit-acd").Count);
            CollectionAssert.AreEqual(new[] { "first" }, component.Instance.List!.GetExpandedKeys().ToArray());
        });

        // A key the list no longer holds an option for expands nothing.
        await component.InvokeAsync(() => component.Instance.List!.Expand("middle"));
        CollectionAssert.AreEqual(new[] { "first" }, component.Instance.List!.GetExpandedKeys().ToArray());
    }

    [TestMethod]
    public void BitAccordionListOptionShouldShowAParameterThatChangesAfterItRegistered()
    {
        var component = RenderList(parameters =>
        {
            parameters.AddChildContent<BitAccordionListOption>(o =>
            {
                o.Add(p => p.Key, "a");
                o.Add(p => p.Title, "Draft");
                o.Add(p => p.Description, "Not sent");
            });
        });

        component.WaitForAssertion(() => Assert.AreEqual("Draft", component.Find(".bit-acd-ttl").TextContent.Trim()));

        component.Render(parameters =>
        {
            parameters.AddChildContent<BitAccordionListOption>(o =>
            {
                o.Add(p => p.Key, "a");
                o.Add(p => p.Title, "Sent");
                o.Add(p => p.Description, "Delivered");
                o.Add(p => p.IsDisabled, true);
            });
        });

        component.WaitForAssertion(() =>
        {
            Assert.AreEqual(1, component.FindAll(".bit-acd").Count);
            Assert.AreEqual("Sent", component.Find(".bit-acd-ttl").TextContent.Trim());
            Assert.AreEqual("Delivered", component.Find(".bit-acd-des").TextContent.Trim());
            Assert.AreEqual("true", component.Find(".bit-acd-hdr").GetAttribute("aria-disabled"));
        });
    }

    private IRenderedComponent<BitAccordionList<BitAccordionListOption>> RenderList(
        Action<ComponentParameterCollectionBuilder<BitAccordionList<BitAccordionListOption>>> configure)
        => RenderComponent(configure);
}
