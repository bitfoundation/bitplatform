using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Bunit;
using static Bit.BlazorUI.Tests.JsJson;

namespace Bit.BlazorUI.Tests.Components.Navs.Breadcrumb;

[TestClass]
public class BitBreadcrumbTests : BunitTestContext
{
    [TestMethod,
      DataRow("Separator")
    ]
    public void BitBreadcrumbShouldTakeDividerIcon(string icon)
    {
        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, GetBreadcrumbItems());
            parameters.Add(p => p.DividerIconName, icon);
        });

        var breadcrumbDividerIcon = component.Find(".bit-brc ol i");

        Assert.IsTrue(breadcrumbDividerIcon.ClassList.Contains($"bit-icon--{icon}"));
    }

    [TestMethod,
      DataRow((uint)0),
      DataRow((uint)3)
    ]
    public void BitBreadcrumbShouldRespectMaxDisplayItems(uint maxDisplayedItems)
    {
        var breadcrumbItems = GetBreadcrumbItems();

        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, breadcrumbItems);
            parameters.Add(p => p.MaxDisplayedItems, maxDisplayedItems);
        });

        var breadcrumbElements = component.FindAll(".bit-brc ol.bit-brc-icn li a");

        if (maxDisplayedItems > 0)
        {
            Assert.AreEqual(maxDisplayedItems, (uint)breadcrumbElements.Count);
        }
        else
        {
            Assert.AreEqual(breadcrumbItems.Count, breadcrumbElements.Count);
        }
    }

    [TestMethod,
      DataRow("ChevronDown", (uint)2, (uint)0),
      DataRow("ChevronDown", (uint)3, (uint)1)
    ]
    public void BitBreadcrumbShouldRespectOverflowChanges(string icon, uint maxDisplayedItems, uint overflowIndex)
    {
        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, GetBreadcrumbItems());
            parameters.Add(p => p.OverflowIndex, overflowIndex);
            parameters.Add(p => p.OverflowIconName, icon);
            parameters.Add(p => p.MaxDisplayedItems, maxDisplayedItems);
        });

        var breadcrumbOverflowIcon = component.Find(".bit-brc ol.bit-brc-icn li button i");

        Assert.IsTrue(breadcrumbOverflowIcon.ClassList.Contains($"bit-icon--{icon}"));

        var breadcrumbElements = component.FindAll(".bit-brc ol.bit-brc-icn li a");

        Assert.AreEqual(maxDisplayedItems, (uint)breadcrumbElements.Count);

        // The items that did not fit are the ones rendered in the overflow callout.
        var overflowElements = component.FindAll(".bit-brc-cal .bit-brc-ofi");

        Assert.AreEqual(GetBreadcrumbItems().Count - (int)maxDisplayedItems, overflowElements.Count);
    }

    [TestMethod]
    public void BitBreadcrumbShouldClampOverflowIndexOutOfTheDisplayedRange()
    {
        // An overflow index that is not inside the displayed items has no place to render the
        // overflow button, so it falls back to the first position.
        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, GetBreadcrumbItems());
            parameters.Add(p => p.MaxDisplayedItems, (uint)2);
            parameters.Add(p => p.OverflowIndex, (uint)5);
        });

        var firstItem = component.Find(".bit-brc-icn > li:first-child > *");

        Assert.IsTrue(firstItem.ClassList.Contains("bit-brc-obt"));
    }

    [TestMethod]
    public void BitBreadcrumbShouldNotRenderTheOverflowButtonWhenEverythingFits()
    {
        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, GetBreadcrumbItems());
            parameters.Add(p => p.MaxDisplayedItems, (uint)10);
        });

        Assert.AreEqual(0, component.FindAll(".bit-brc-obt").Count);
        Assert.AreEqual(0, component.FindAll(".bit-brc-cal .bit-brc-ofi").Count);
    }

    [TestMethod]
    public void BitBreadcrumbShouldAlternateItemAndDividerListItemsWhileOverflowing()
    {
        // The automatic collapsing reads the widths of the list items in DOM order and assumes they
        // alternate between an item wrapper and the divider that goes with it, the overflow button
        // taking the place of an item wrapper, so the order has to hold in the overflow state too.
        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, GetBreadcrumbItems());
            parameters.Add(p => p.MaxDisplayedItems, (uint)3);
            parameters.Add(p => p.OverflowIndex, (uint)1);
        });

        var listItems = component.FindAll(".bit-brc-icn > li");

        Assert.AreEqual(1, component.FindAll(".bit-brc-obt").Count);

        for (var i = 0; i < listItems.Count; i++)
        {
            var isDivider = listItems[i].GetAttribute("aria-hidden") == "true";

            Assert.AreEqual(i % 2 == 1, isDivider);
        }

        // The button sits at the overflow index, which is an item position of that alternation.
        Assert.IsNotNull(listItems[2].QuerySelector(".bit-brc-obt"));
    }

    [TestMethod]
    public void BitBreadcrumbShouldTakeCorrectAriaCurrent()
    {
        var breadcrumbItems = GetBreadcrumbItems();

        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, breadcrumbItems);
        });

        var breadcrumbElements = component.FindAll(".bit-brc ol li a");

        var lastIndex = breadcrumbItems.Count - 1;

        Assert.AreEqual("page", breadcrumbElements[lastIndex].GetAttribute("aria-current"));

        // Only the selected item carries aria-current.
        Assert.AreEqual(1, breadcrumbElements.Count(e => e.HasAttribute("aria-current")));
    }

    [TestMethod]
    public void BitBreadcrumbShouldRenderTheNavigationLandmarkOfTheBreadcrumbPattern()
    {
        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, GetBreadcrumbItems());
        });

        var root = component.Find(".bit-brc");

        Assert.AreEqual("NAV", root.TagName);
        Assert.AreEqual("Breadcrumb", root.GetAttribute("aria-label"));

        var list = component.Find(".bit-brc-icn");

        Assert.AreEqual("OL", list.TagName);
        Assert.AreEqual("list", list.GetAttribute("role"));
    }

    [TestMethod,
      DataRow("Site navigation")
    ]
    public void BitBreadcrumbShouldTakeCustomAriaLabel(string ariaLabel)
    {
        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, GetBreadcrumbItems());
            parameters.Add(p => p.AriaLabel, ariaLabel);
        });

        Assert.AreEqual(ariaLabel, component.Find(".bit-brc").GetAttribute("aria-label"));
    }

    [TestMethod]
    public void BitBreadcrumbShouldHideTheDividersFromAssistiveTechnologies()
    {
        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, GetBreadcrumbItems());
        });

        var dividers = component.FindAll(".bit-brc-icn > li").Where(li => li.QuerySelector(".bit-brc-div") is not null).ToList();

        Assert.AreEqual(GetBreadcrumbItems().Count - 1, dividers.Count);
        Assert.IsTrue(dividers.All(d => d.GetAttribute("aria-hidden") == "true"));
    }

    [TestMethod,
      DataRow("/"),
      DataRow("›")
    ]
    public void BitBreadcrumbShouldRenderTheTextDividerInPlaceOfTheIcon(string dividerText)
    {
        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, GetBreadcrumbItems());
            parameters.Add(p => p.DividerText, dividerText);
        });

        var dividers = component.FindAll(".bit-brc-dtx");

        Assert.AreEqual(GetBreadcrumbItems().Count - 1, dividers.Count);
        Assert.AreEqual(dividerText, dividers[0].TextContent);
        Assert.AreEqual(0, component.FindAll(".bit-brc-div").Count);
    }

    [TestMethod]
    public void BitBreadcrumbDividerIconTemplateShouldWinOverTheTextDivider()
    {
        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, GetBreadcrumbItems());
            parameters.Add(p => p.DividerText, "/");
            parameters.Add(p => p.DividerIconTemplate, (RenderFragment)(builder =>
            {
                builder.OpenElement(0, "span");
                builder.AddAttribute(1, "class", "custom-divider");
                builder.CloseElement();
            }));
        });

        Assert.AreEqual(GetBreadcrumbItems().Count - 1, component.FindAll(".custom-divider").Count);
        Assert.AreEqual(0, component.FindAll(".bit-brc-dtx").Count);
    }

    [TestMethod,
      DataRow("Detailed label", (uint)3)
    ]
    public void BitBreadcrumbShouldTakeOverflowAriaLabel(string overflowAriaLabel, uint maxDisplayedItems)
    {
        var breadcrumbItems = GetBreadcrumbItems();

        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, breadcrumbItems);
            parameters.Add(p => p.OverflowAriaLabel, overflowAriaLabel);
            parameters.Add(p => p.MaxDisplayedItems, maxDisplayedItems);
        });

        var breadcrumbButton = component.Find(".bit-brc ol li button");

        Assert.AreEqual(overflowAriaLabel, breadcrumbButton.GetAttribute("aria-label"));
        // The label is the tooltip of the icon-only button too.
        Assert.AreEqual(overflowAriaLabel, breadcrumbButton.GetAttribute("title"));
    }

    [TestMethod]
    public void BitBreadcrumbOverflowButtonShouldExposeTheMenuItHas()
    {
        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, GetBreadcrumbItems());
            parameters.Add(p => p.MaxDisplayedItems, (uint)3);
        });

        var button = component.Find(".bit-brc-obt");

        Assert.AreEqual("More items", button.GetAttribute("aria-label"));
        Assert.AreEqual("menu", button.GetAttribute("aria-haspopup"));
        Assert.AreEqual("false", button.GetAttribute("aria-expanded"));
        Assert.AreEqual(component.Find(".bit-brc-cal").Id, button.GetAttribute("aria-controls"));

        button.Click();

        Assert.AreEqual("true", component.Find(".bit-brc-obt").GetAttribute("aria-expanded"));

        // The overlay dismisses the menu.
        component.Find(".bit-brc-ovl").Click();

        Assert.AreEqual("false", component.Find(".bit-brc-obt").GetAttribute("aria-expanded"));
    }

    [TestMethod]
    public void BitBreadcrumbShouldMakeTheOverflowMenuASheetInTheResponsiveMode()
    {
        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, GetBreadcrumbItems());
            parameters.Add(p => p.MaxDisplayedItems, (uint)3);
        });

        Assert.IsFalse(component.Find(".bit-brc-cal").ClassList.Contains("bit-brc-res"));

        component.Render(parameters =>
        {
            parameters.Add(p => p.Items, GetBreadcrumbItems());
            parameters.Add(p => p.MaxDisplayedItems, (uint)3);
            parameters.Add(p => p.Responsive, true);
        });

        Assert.IsTrue(component.Find(".bit-brc-cal").ClassList.Contains("bit-brc-res"));
    }

    [TestMethod,
        DataRow(false, BitResponsiveMode.None),
        DataRow(true, BitResponsiveMode.Bottom)]
    public void BitBreadcrumbShouldAskForASheetFromTheBottomEdgeInTheResponsiveMode(bool responsive, BitResponsiveMode expected)
    {
        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, GetBreadcrumbItems());
            parameters.Add(p => p.MaxDisplayedItems, (uint)3);
            parameters.Add(p => p.Responsive, responsive);
        });

        component.Find(".bit-brc-obt").Click();

        var toggle = Context.JSInterop.Invocations.Last(i => i.Identifier == "BitBlazorUI.Callouts.toggle");

        // The arguments of Callouts.toggle, in order: dotnetObj, componentId, component, calloutId, callout,
        // overlayId, isCalloutOpen, responsiveMode, ...
        Assert.AreEqual((int)expected, toggle.Arguments[7]);
    }

    [TestMethod]
    public void BitBreadcrumbParamsShouldCascadeResponsive()
    {
        var component = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, [new BitBreadcrumbParams { Responsive = true }]);
            parameters.AddChildContent<BitBreadcrumb<BitBreadcrumbItem>>(breadcrumb =>
            {
                breadcrumb.Add(p => p.Items, GetBreadcrumbItems());
                breadcrumb.Add(p => p.MaxDisplayedItems, (uint)3);
            });
        });

        Assert.IsTrue(component.FindComponent<BitBreadcrumb<BitBreadcrumbItem>>().Instance.Responsive);
        Assert.IsTrue(component.Find(".bit-brc-cal").ClassList.Contains("bit-brc-res"));
    }

    [TestMethod]
    public void BitBreadcrumbOverflowButtonShouldCloseTheMenuOnEscape()
    {
        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, GetBreadcrumbItems());
            parameters.Add(p => p.MaxDisplayedItems, (uint)3);
        });

        component.Find(".bit-brc-obt").Click();

        Assert.AreEqual("true", component.Find(".bit-brc-obt").GetAttribute("aria-expanded"));

        component.Find(".bit-brc-cal").KeyDown(Key.Escape);

        Assert.AreEqual("false", component.Find(".bit-brc-obt").GetAttribute("aria-expanded"));
    }

    [TestMethod]
    public void BitBreadcrumbShouldCloseTheMenuWhenAnOverflowItemIsClicked()
    {
        var clicked = new List<BitBreadcrumbItem>();

        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, GetBreadcrumbItems(withHref: false));
            parameters.Add(p => p.MaxDisplayedItems, (uint)3);
            parameters.Add(p => p.OnItemClick, (BitBreadcrumbItem item) => { clicked.Add(item); });
        });

        component.Find(".bit-brc-obt").Click();

        var focusCallsBefore = FocusCalls();

        component.Find(".bit-brc-cal .bit-brc-ofi").Click();

        // The collapsed step is the root of the trail (the overflow index is 0), and it is the one reported.
        Assert.AreEqual(1, clicked.Count);
        Assert.AreEqual("Folder 1", clicked[0].Text);
        Assert.AreEqual("false", component.Find(".bit-brc-obt").GetAttribute("aria-expanded"));

        // The element the focus was on is gone with the menu, so it goes back onto the button the menu belongs to,
        // scrolled into view when it has to be (unlike the focus a click puts on it).
        Assert.AreEqual(1, FocusCalls() - focusCallsBefore);
        Assert.AreEqual(false, Context.JSInterop.Invocations.Last(i => i.Identifier == "Blazor._internal.domWrapper.focus").Arguments[1]);
    }

    [TestMethod,
      DataRow("color:red;")
    ]
    public void BitBreadcrumbShouldTakeCustomStyle(string customStyle)
    {
        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, GetBreadcrumbItems());
            parameters.Add(p => p.Style, customStyle);
        });

        var breadcrumb = component.Find(".bit-brc");

        Assert.IsTrue(breadcrumb?.GetAttribute("style")?.Contains(customStyle));
    }

    [TestMethod,
      DataRow("custom-class")
    ]
    public void BitBreadcrumbShouldTakeCustomClass(string customClass)
    {
        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, GetBreadcrumbItems());
            parameters.Add(p => p.Class, customClass);
        });

        var breadcrumb = component.Find($".bit-brc");

        Assert.IsTrue(breadcrumb.ClassList.Contains($"{customClass}"));
    }

    [TestMethod,
      DataRow(BitVisibility.Visible),
      DataRow(BitVisibility.Hidden),
      DataRow(BitVisibility.Collapsed),
    ]
    public void BitBreadcrumbShouldTakeCustomVisibility(BitVisibility visibility)
    {
        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, GetBreadcrumbItems());
            parameters.Add(p => p.Visibility, visibility);
        });

        var breadcrumb = component.Find($".bit-brc");

        switch (visibility)
        {
            case BitVisibility.Visible:
                Assert.IsFalse(breadcrumb.HasAttribute("style"));
                break;
            case BitVisibility.Hidden:
                Assert.IsTrue(breadcrumb?.GetAttribute("style")?.Contains("visibility:hidden"));
                break;
            case BitVisibility.Collapsed:
                Assert.IsTrue(breadcrumb?.GetAttribute("style")?.Contains("display:none"));
                break;
        }
    }

    [TestMethod,
      DataRow(BitColor.Primary, "bit-brc-pri"),
      DataRow(BitColor.Secondary, "bit-brc-sec"),
      DataRow(BitColor.Tertiary, "bit-brc-ter"),
      DataRow(BitColor.Info, "bit-brc-inf"),
      DataRow(BitColor.Success, "bit-brc-suc"),
      DataRow(BitColor.Warning, "bit-brc-wrn"),
      DataRow(BitColor.SevereWarning, "bit-brc-swr"),
      DataRow(BitColor.Error, "bit-brc-err"),
      DataRow(BitColor.PrimaryBackground, "bit-brc-pbg"),
      DataRow(BitColor.SecondaryBackground, "bit-brc-sbg"),
      DataRow(BitColor.TertiaryBackground, "bit-brc-tbg"),
      DataRow(BitColor.PrimaryForeground, "bit-brc-pfg"),
      DataRow(BitColor.SecondaryForeground, "bit-brc-sfg"),
      DataRow(BitColor.TertiaryForeground, "bit-brc-tfg"),
      DataRow(BitColor.PrimaryBorder, "bit-brc-pbr"),
      DataRow(BitColor.SecondaryBorder, "bit-brc-sbr"),
      DataRow(BitColor.TertiaryBorder, "bit-brc-tbr")
    ]
    public void BitBreadcrumbShouldTakeColor(BitColor color, string cssClass)
    {
        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, GetBreadcrumbItems());
            parameters.Add(p => p.MaxDisplayedItems, (uint)3);
            parameters.Add(p => p.Color, color);
        });

        Assert.IsTrue(component.Find(".bit-brc").ClassList.Contains(cssClass));
        // The callout is moved out of the root element, so it repeats the look-and-feel classes.
        Assert.IsTrue(component.Find(".bit-brc-cal").ClassList.Contains(cssClass));
    }

    [TestMethod,
      DataRow(BitSize.Small, "bit-brc-sm"),
      DataRow(BitSize.Medium, "bit-brc-md"),
      DataRow(BitSize.Large, "bit-brc-lg")
    ]
    public void BitBreadcrumbShouldTakeSize(BitSize size, string cssClass)
    {
        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, GetBreadcrumbItems());
            parameters.Add(p => p.MaxDisplayedItems, (uint)3);
            parameters.Add(p => p.Size, size);
        });

        Assert.IsTrue(component.Find(".bit-brc").ClassList.Contains(cssClass));
        Assert.IsTrue(component.Find(".bit-brc-cal").ClassList.Contains(cssClass));
    }

    [TestMethod]
    public void BitBreadcrumbShouldNotAddAnyColorOrSizeClassByDefault()
    {
        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, GetBreadcrumbItems());
            parameters.Add(p => p.MaxDisplayedItems, (uint)3);
        });

        string[] classes = ["bit-brc-pri", "bit-brc-err", "bit-brc-sm", "bit-brc-md", "bit-brc-lg"];

        Assert.IsFalse(classes.Any(component.Find(".bit-brc").ClassList.Contains));
        Assert.IsFalse(classes.Any(component.Find(".bit-brc-cal").ClassList.Contains));
    }

    [TestMethod,
      DataRow(true),
      DataRow(false)
    ]
    public void BitBreadcrumbShouldTakeWrap(bool wrap)
    {
        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, GetBreadcrumbItems());
            parameters.Add(p => p.Wrap, wrap);
        });

        Assert.AreEqual(wrap, component.Find(".bit-brc").ClassList.Contains("bit-brc-wrp"));
    }

    [TestMethod,
      DataRow(true),
      DataRow(false)
    ]
    public void BitBreadcrumbShouldTakeScrollable(bool scrollable)
    {
        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, GetBreadcrumbItems());
            parameters.Add(p => p.Scrollable, scrollable);
        });

        Assert.AreEqual(scrollable, component.Find(".bit-brc").ClassList.Contains("bit-brc-scr"));
    }

    [TestMethod]
    public void BitBreadcrumbShouldNotScrollATrailThatWraps()
    {
        // A trail that may flow onto another line never runs out of room on one, so there is nothing
        // for the sideways scrolling to do while the wrapping is on.
        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, GetBreadcrumbItems());
            parameters.Add(p => p.Scrollable, true);
            parameters.Add(p => p.Wrap, true);
        });

        Assert.IsFalse(component.Find(".bit-brc").ClassList.Contains("bit-brc-scr"));
        Assert.IsTrue(component.Find(".bit-brc").ClassList.Contains("bit-brc-wrp"));

        component.Render(parameters => parameters.Add(p => p.Wrap, false));

        Assert.IsTrue(component.Find(".bit-brc").ClassList.Contains("bit-brc-scr"));
    }

    [TestMethod]
    public void BitBreadcrumbShouldScrollAScrollableTrailToItsEnd()
    {
        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, GetBreadcrumbItems());
            parameters.Add(p => p.Scrollable, true);
        });

        // The current page is the last step, so a scrolling trail opens on its end rather than on its root.
        Assert.AreEqual(1, ScrollToEndCalls());

        // A render that changes nothing of the trail leaves the scroll position to the user.
        component.Render(parameters => parameters.Add(p => p.Class, "custom"));

        Assert.AreEqual(1, ScrollToEndCalls());

        // New items are a new trail, which opens on its end again.
        component.Render(parameters => parameters.Add(p => p.Items, GetBreadcrumbItems().Take(3).ToList()));

        Assert.AreEqual(2, ScrollToEndCalls());
    }

    [TestMethod]
    public void BitBreadcrumbShouldScrollToTheEndOnlyWhileTheTrailScrolls()
    {
        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, GetBreadcrumbItems());
            parameters.Add(p => p.Scrollable, true);
            parameters.Add(p => p.Wrap, true);
        });

        Assert.AreEqual(0, ScrollToEndCalls());

        // The trail that stops wrapping starts to scroll, and starts at its end.
        component.Render(parameters => parameters.Add(p => p.Wrap, false));

        Assert.AreEqual(1, ScrollToEndCalls());

        component.Render(parameters => parameters.Add(p => p.Scrollable, false));
        component.Render(parameters => parameters.Add(p => p.Items, GetBreadcrumbItems().Take(2).ToList()));

        Assert.AreEqual(1, ScrollToEndCalls());
    }

    [TestMethod]
    public void BitBreadcrumbShouldRenderADisabledLinkAsALinkThatIsUnavailable()
    {
        var items = new List<BitBreadcrumbItem>
        {
            new() { Text = "Folder 1", Href = "/folder-1", IsDisabled = true },
            new() { Text = "Folder 2", Href = "/folder-2" }
        };

        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, items);
            parameters.Add(p => p.OnItemClick, (BitBreadcrumbItem _) => { });
        });

        var disabled = component.Find(".bit-brc-icn a.bit-brc-nii");

        // Still a link, not a button (despite the click handler) and not plain text, but one that goes nowhere.
        Assert.AreEqual("link", disabled.GetAttribute("role"));
        Assert.AreEqual("true", disabled.GetAttribute("aria-disabled"));
        Assert.IsFalse(disabled.HasAttribute("href"));
        Assert.AreEqual(0, component.FindAll(".bit-brc-icn button").Count);
    }

    [TestMethod]
    public void BitBreadcrumbShouldDisableADisabledButtonNativelyAndThroughAriaDisabled()
    {
        var items = new List<BitBreadcrumbItem>
        {
            new() { Text = "Folder 1", OnClick = _ => { }, IsDisabled = true },
            new() { Text = "Folder 2", OnClick = _ => { } }
        };

        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, items);
        });

        var button = component.Find(".bit-brc-icn button.bit-brc-dis");

        Assert.IsTrue(button.HasAttribute("disabled"));
        Assert.AreEqual("true", button.GetAttribute("aria-disabled"));
    }

    [TestMethod]
    public void BitBreadcrumbShouldWriteTheLabelOfATextOnlyStepAsHiddenText()
    {
        var items = new List<BitBreadcrumbItem>
        {
            new() { Text = "Folder 1", Href = "/folder-1" },
            new() { IconName = "Home", AriaLabel = "Home", IsSelected = true }
        };

        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, items);
        });

        var current = component.Find(".bit-brc-nii");

        // ARIA prohibits naming a generic element, so the label is text the screen readers read instead,
        // and what is drawn on the screen is hidden from them.
        Assert.IsFalse(current.HasAttribute("aria-label"));
        Assert.AreEqual("page", current.GetAttribute("aria-current"));
        Assert.AreEqual("Home", current.QuerySelector(".bit-brc-vhd")!.TextContent);
        Assert.AreEqual("true", current.QuerySelector(".bit-brc-nic")!.GetAttribute("aria-hidden"));
        Assert.IsNotNull(current.QuerySelector(".bit-brc-nic i.bit-icon--Home"));

        // A step without a label of its own is read by its text, which stays visible to everyone.
        items[1].AriaLabel = null;
        items[1].Text = "Home";
        component.Render(parameters => parameters.Add(p => p.Items, items.ToList()));

        current = component.Find(".bit-brc-nii");

        Assert.IsNull(current.QuerySelector(".bit-brc-vhd"));
        Assert.IsFalse(current.QuerySelector(".bit-brc-nic")!.HasAttribute("aria-hidden"));
    }

    [TestMethod,
      DataRow("10rem")
    ]
    public void BitBreadcrumbShouldTakeMaxItemWidth(string maxItemWidth)
    {
        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, GetBreadcrumbItems());
            parameters.Add(p => p.MaxDisplayedItems, (uint)3);
            parameters.Add(p => p.MaxItemWidth, maxItemWidth);
        });

        Assert.IsTrue(component.Find(".bit-brc").GetAttribute("style")!.Contains($"--bit-brc-itm-max-width:{maxItemWidth}"));
        Assert.IsTrue(component.Find(".bit-brc-cal").GetAttribute("style")!.Contains($"--bit-brc-itm-max-width:{maxItemWidth}"));
        Assert.IsTrue(component.Find(".bit-brc-itm > span").ClassList.Contains("bit-brc-itx"));
    }

    [TestMethod]
    public void BitBreadcrumbShouldTakeItemTitleAndTargetAndAriaLabel()
    {
        var items = new List<BitBreadcrumbItem>
        {
            new() { Text = "Folder 1", Href = "/folder-1", Title = "The first folder", Target = "_blank", AriaLabel = "Go to the first folder" },
            new() { Text = "Folder 2", IsSelected = true }
        };

        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, items);
        });

        var link = component.Find(".bit-brc-itm");

        Assert.AreEqual("The first folder", link.GetAttribute("title"));
        Assert.AreEqual("_blank", link.GetAttribute("target"));
        Assert.AreEqual("Go to the first folder (opens in a new tab)", link.GetAttribute("aria-label"));
    }

    [TestMethod]
    public void BitBreadcrumbShouldRenderIconsAndRespectTheIconPositionOfAnItem()
    {
        var items = new List<BitBreadcrumbItem>
        {
            new() { Text = "Folder 1", IconName = "Home" },
            new() { Text = "Folder 2", IconName = "Folder", IconPlacement = BitPlacement.End }
        };

        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, items);
        });

        var renderedItems = component.FindAll(".bit-brc-nii");

        Assert.IsTrue(renderedItems[0].QuerySelector("i")!.ClassList.Contains("bit-icon--Home"));
        Assert.IsFalse(renderedItems[0].ClassList.Contains("bit-brc-eni"));
        Assert.IsTrue(renderedItems[1].ClassList.Contains("bit-brc-eni"));
    }

    [TestMethod]
    public void BitBreadcrumbShouldRenderAnItemWithOnlyAnItemLevelClickHandlerAsAButton()
    {
        var clicked = 0;
        var items = new List<BitBreadcrumbItem>
        {
            new() { Text = "Folder 1", OnClick = _ => clicked++ },
            new() { Text = "Folder 2" }
        };

        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, items);
        });

        var button = component.Find("button.bit-brc-itm");

        button.Click();

        Assert.AreEqual(1, clicked);
    }

    [TestMethod]
    public void BitBreadcrumbShouldInvokeOnItemClickForALinkItemToo()
    {
        BitBreadcrumbItem? clickedItem = null;

        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, GetBreadcrumbItems());
            parameters.Add(p => p.OnItemClick, (BitBreadcrumbItem item) => { clickedItem = item; });
        });

        component.FindAll("a.bit-brc-itm")[1].Click();

        Assert.IsNotNull(clickedItem);
        Assert.AreEqual("Folder 2", clickedItem.Text);
    }

    [TestMethod]
    public void BitBreadcrumbShouldNotInvokeTheClickHandlersOfADisabledItem()
    {
        var clicked = 0;
        var items = new List<BitBreadcrumbItem>
        {
            new() { Text = "Folder 1", IsDisabled = true, OnClick = _ => clicked++ },
            new() { Text = "Folder 2" }
        };

        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, items);
            parameters.Add(p => p.OnItemClick, (BitBreadcrumbItem _) => { clicked++; });
        });

        var button = component.Find("button.bit-brc-itm");

        Assert.IsTrue(button.ClassList.Contains("bit-brc-dis"));
        Assert.IsTrue(button.HasAttribute("disabled"));

        button.Click();

        Assert.AreEqual(0, clicked);
    }

    [TestMethod]
    public void BitBreadcrumbShouldNotRenderTheHrefOfADisabledItem()
    {
        var items = new List<BitBreadcrumbItem>
        {
            new() { Text = "Folder 1", Href = "/folder-1", IsDisabled = true },
            new() { Text = "Folder 2", Href = "/folder-2" }
        };

        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, items);
        });

        Assert.AreEqual(1, component.FindAll("a.bit-brc-itm").Count);
        Assert.IsTrue(component.Find(".bit-brc-nii").ClassList.Contains("bit-brc-dis"));
    }

    [TestMethod]
    public void BitBreadcrumbShouldDisableEverythingWhenTheComponentIsDisabled()
    {
        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, GetBreadcrumbItems());
            parameters.Add(p => p.MaxDisplayedItems, (uint)3);
            parameters.Add(p => p.Disabled, true);
        });

        Assert.IsTrue(component.Find(".bit-brc").ClassList.Contains("bit-dis"));
        Assert.IsTrue(component.Find(".bit-brc-obt").HasAttribute("disabled"));
        // A disabled breadcrumb has no navigable links.
        Assert.AreEqual(0, component.FindAll("a.bit-brc-itm").Count);
    }

    [TestMethod]
    public void BitBreadcrumbShouldClearTheRenderedItemsWhenTheItemsAreCleared()
    {
        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, GetBreadcrumbItems());
        });

        Assert.AreEqual(4, component.FindAll(".bit-brc-icn > li a").Count);

        component.Render(parameters => parameters.Add(p => p.Items, new List<BitBreadcrumbItem>()));

        Assert.AreEqual(0, component.FindAll(".bit-brc-icn > li").Count);
    }

    [TestMethod]
    public void BitBreadcrumbShouldFollowTheOrderOfTheItemsCollection()
    {
        var items = GetBreadcrumbItems();

        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, items);
        });

        CollectionAssert.AreEqual(new[] { "Folder 1", "Folder 2", "Folder 3", "Folder 4" }, GetItemTexts(component));

        component.Render(parameters => parameters.Add(p => p.Items, items.AsEnumerable().Reverse().ToList()));

        CollectionAssert.AreEqual(new[] { "Folder 4", "Folder 3", "Folder 2", "Folder 1" }, GetItemTexts(component));
    }

    [TestMethod]
    public void BitBreadcrumbShouldRespectTheItemTemplates()
    {
        var items = new List<BitBreadcrumbItem>
        {
            new() { Text = "Folder 1" },
            new() { Text = "Folder 2", Template = item => (RenderFragment)(builder => builder.AddMarkupContent(0, $"<span class='item-template'>{item.Text}</span>")) },
            new() { Text = "Folder 3" },
            new() { Text = "Folder 4" }
        };

        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, items);
            parameters.Add(p => p.MaxDisplayedItems, (uint)3);
            parameters.Add(p => p.OverflowIndex, (uint)2);
            parameters.Add(p => p.ItemTemplate, item => (RenderFragment)(builder =>
                builder.AddMarkupContent(0, $"<span class='default-template'>{item.Text}</span>")));
            parameters.Add(p => p.OverflowTemplate, item => (RenderFragment)(builder =>
                builder.AddMarkupContent(0, $"<span class='overflow-template'>{item.Text}</span>")));
        });

        // The template of an item wins over the ItemTemplate of the component.
        Assert.AreEqual(1, component.FindAll(".bit-brc-icn .item-template").Count);
        Assert.AreEqual(2, component.FindAll(".bit-brc-icn .default-template").Count);
        Assert.AreEqual(1, component.FindAll(".bit-brc-cal .overflow-template").Count);
    }

    [TestMethod]
    public void BitBreadcrumbShouldNotSelectAnyCustomItemWithoutNameSelectors()
    {
        // Without NameSelectors there is no way to tell which custom item is the current one, so
        // none of them may claim the aria-current of the pattern.
        var component = RenderComponent<BitBreadcrumb<CustomItem>>(parameters =>
        {
            parameters.Add(p => p.Items, GetCustomItems());
        });

        Assert.AreEqual(0, component.FindAll("[aria-current]").Count);
        Assert.AreEqual(0, component.FindAll(".bit-brc-sel").Count);
    }

    [TestMethod,
      DataRow(true),
      DataRow(false)
    ]
    public void BitBreadcrumbShouldRespectIconPositionForCustomItemsWithoutNameSelectors(bool atEnd)
    {
        var component = RenderComponent<BitBreadcrumb<CustomItem>>(parameters =>
        {
            parameters.Add(p => p.Items, GetCustomItems());
            parameters.Add(p => p.IconPlacement, atEnd ? BitPlacement.End : BitPlacement.Start);
        });

        Assert.AreEqual(atEnd, component.FindAll(".bit-brc-nii")[0].ClassList.Contains("bit-brc-eni"));
    }

    [TestMethod]
    public void BitBreadcrumbShouldReadTheCustomItemsThroughTheNameSelectors()
    {
        var component = RenderComponent<BitBreadcrumb<CustomItem>>(parameters =>
        {
            parameters.Add(p => p.Items, GetCustomItems());
            parameters.Add(p => p.NameSelectors, new BitBreadcrumbNameSelectors<CustomItem>()
            {
                Text = { Selector = i => i.Name },
                Href = { Selector = i => i.Address },
                Title = { Selector = i => i.Tooltip },
                Target = { Selector = i => i.Window },
                IsSelected = { Selector = i => i.IsCurrent },
                IsDisabled = { Selector = i => i.Active is false },
            });
        });

        var links = component.FindAll("a.bit-brc-itm");

        Assert.AreEqual(2, links.Count);
        Assert.AreEqual("Custom 1", links[0].QuerySelector(".bit-brc-itx")!.TextContent.Trim());
        Assert.AreEqual("(opens in a new tab)", links[0].QuerySelector(".bit-brc-vhd")?.TextContent);
        Assert.AreEqual("/custom-1", links[0].GetAttribute("href"));
        Assert.AreEqual("The first one", links[0].GetAttribute("title"));
        Assert.AreEqual("_blank", links[0].GetAttribute("target"));
        Assert.AreEqual("page", component.Find(".bit-brc-sel").GetAttribute("aria-current"));
        // The third item is disabled through the Disabled selector, so it is not a link.
        Assert.AreEqual(1, component.FindAll(".bit-brc-nii.bit-brc-dis").Count);
    }

    [TestMethod]
    public void BitBreadcrumbShouldReadTheCustomItemsThroughTheNameSelectorPropertyNames()
    {
        var component = RenderComponent<BitBreadcrumb<CustomItem>>(parameters =>
        {
            parameters.Add(p => p.Items, GetCustomItems());
            parameters.Add(p => p.NameSelectors, new BitBreadcrumbNameSelectors<CustomItem>()
            {
                Text = { Name = nameof(CustomItem.Name) },
                Href = { Name = nameof(CustomItem.Address) },
                IsSelected = { Name = nameof(CustomItem.IsCurrent) },
            });
        });

        var links = component.FindAll("a.bit-brc-itm");

        Assert.AreEqual(3, links.Count);
        Assert.AreEqual("Custom 1", links[0].TextContent.Trim());
        Assert.AreEqual("page", component.Find(".bit-brc-sel").GetAttribute("aria-current"));
    }

    [TestMethod]
    public void BitBreadcrumbShouldReadEveryRemainingPartOfACustomItemThroughTheNameSelectors()
    {
        // The parts of an item the trail is not built out of are read through their selectors too: the
        // key it is rendered under, the look of it, the icon next to its text and the templates that
        // replace its content in the trail and in the overflow menu.
        var items = new List<CustomItem>
        {
            new()
            {
                Id = "the-first-one", Label = "Custom 1", Look = "custom-look", Paint = "color:red",
                Glyph = "Home", IconLast = true
            },
            new()
            {
                Label = "Custom 2", GlyphInfo = BitIconInfo.Css("fa-solid fa-folder"),
                Fragment = item => builder => builder.AddMarkupContent(0, $"<span class='custom-fragment'>{item.Label}</span>"),
                OverflowFragment = item => builder => builder.AddMarkupContent(0, $"<span class='custom-overflow-fragment'>{item.Label}</span>")
            },
            new() { Label = "Custom 3" }
        };

        var component = RenderComponent<BitBreadcrumb<CustomItem>>(parameters =>
        {
            parameters.Add(p => p.Items, items);
            parameters.Add(p => p.MaxDisplayedItems, (uint)2);
            parameters.Add(p => p.OverflowIndex, (uint)1);
            parameters.Add(p => p.NameSelectors, new BitBreadcrumbNameSelectors<CustomItem>()
            {
                Key = { Selector = i => i.Id },
                Text = { Selector = i => i.Label },
                Class = { Selector = i => i.Look },
                Style = { Selector = i => i.Paint },
                Icon = { Selector = i => i.GlyphInfo },
                IconName = { Selector = i => i.Glyph },
                AriaLabel = { Selector = i => i.Label },
                IconPlacement = { Selector = i => i.IconLast == true ? BitPlacement.End : null },
                Template = { Selector = i => i.Fragment },
                OverflowTemplate = { Selector = i => i.OverflowFragment },
            });
        });

        var first = component.Find(".bit-brc-icn .bit-brc-nii");

        Assert.IsTrue(first.ClassList.Contains("custom-look"));
        Assert.IsTrue(first.ClassList.Contains("bit-brc-eni"));
        Assert.IsTrue(first.GetAttribute("style")!.Contains("color:red"));
        // A text-only step cannot carry an aria-label, so the label is written out as hidden text instead.
        Assert.IsFalse(first.HasAttribute("aria-label"));
        Assert.AreEqual("Custom 1", first.QuerySelector(".bit-brc-vhd")!.TextContent);
        Assert.IsTrue(first.QuerySelector("i")!.ClassList.Contains("bit-icon--Home"));

        // The templates of the collapsed step replace its content in the overflow menu, not in the trail.
        Assert.AreEqual(0, component.FindAll(".bit-brc-icn .custom-fragment").Count);
        Assert.AreEqual(1, component.FindAll(".bit-brc-scn .custom-overflow-fragment").Count);

        // The whole trail, the keys of its items included, is rebuilt when the collapsing goes away.
        component.Render(parameters => parameters.Add(p => p.MaxDisplayedItems, (uint)0));

        Assert.AreEqual(1, component.FindAll(".bit-brc-icn .custom-fragment").Count);
        Assert.IsTrue(component.FindAll(".bit-brc-icn i")[0].ClassList.Contains("bit-icon--Home"));
        Assert.IsTrue(component.FindAll(".bit-brc-icn .bit-brc-nii")[1].QuerySelector("i") is null);
    }

    [TestMethod]
    public void BitBreadcrumbShouldInvokeTheNameSelectorsOnClickOfACustomItem()
    {
        CustomItem? clicked = null;

        var component = RenderComponent<BitBreadcrumb<CustomItem>>(parameters =>
        {
            parameters.Add(p => p.Items, GetCustomItems());
            parameters.Add(p => p.NameSelectors, new BitBreadcrumbNameSelectors<CustomItem>()
            {
                Text = { Selector = i => i.Name },
                OnClick = item => clicked = item,
            });
        });

        component.FindAll("button.bit-brc-itm")[0].Click();

        Assert.IsNotNull(clicked);
        Assert.AreEqual("Custom 1", clicked.Name);
    }

    [TestMethod]
    public void BitBreadcrumbShouldTakeCustomClassesAndStyles()
    {
        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, GetBreadcrumbItems());
            parameters.Add(p => p.MaxDisplayedItems, (uint)3);
            parameters.Add(p => p.OverflowIndex, (uint)2);
            parameters.Add(p => p.Classes, new BitBreadcrumbClassStyles
            {
                Root = "custom-root",
                ItemContainer = "custom-container",
                ItemWrapper = "custom-wrapper",
                Item = "custom-item",
                SelectedItem = "custom-selected",
                Divider = "custom-divider",
                OverflowButton = "custom-overflow-button",
                OverflowItem = "custom-overflow-item",
                Callout = "custom-callout",
            });
            parameters.Add(p => p.Styles, new BitBreadcrumbClassStyles
            {
                Item = "color:red",
                SelectedItem = "font-style:italic",
            });
        });

        Assert.IsTrue(component.Find(".bit-brc").ClassList.Contains("custom-root"));
        Assert.IsTrue(component.Find(".bit-brc-icn").ClassList.Contains("custom-container"));
        Assert.IsTrue(component.Find(".bit-brc-icn > li").ClassList.Contains("custom-wrapper"));
        Assert.IsTrue(component.Find(".bit-brc-itm").ClassList.Contains("custom-item"));
        Assert.IsTrue(component.Find(".bit-brc-obt").ClassList.Contains("custom-overflow-button"));
        Assert.IsTrue(component.Find(".bit-brc-cal").ClassList.Contains("custom-callout"));
        Assert.IsTrue(component.Find(".bit-brc-ofi").ClassList.Contains("custom-overflow-item"));

        var selected = component.Find(".bit-brc-sel");

        Assert.IsTrue(selected.ClassList.Contains("custom-selected"));
        Assert.IsTrue(selected.GetAttribute("style")!.Contains("color:red"));
        Assert.IsTrue(selected.GetAttribute("style")!.Contains("font-style:italic"));
    }

    [TestMethod]
    public void BitBreadcrumbShouldTakeTheDirOfTheComponentOnTheCalloutToo()
    {
        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, GetBreadcrumbItems());
            parameters.Add(p => p.MaxDisplayedItems, (uint)3);
            parameters.Add(p => p.Dir, BitDir.Rtl);
        });

        Assert.AreEqual("rtl", component.Find(".bit-brc").GetAttribute("dir"));
        Assert.AreEqual("rtl", component.Find(".bit-brc-cal").GetAttribute("dir"));
    }

    [TestMethod]
    public void BitBreadcrumbShouldNotOverrideAnAriaLabelOfTheHtmlAttributes()
    {
        var component = RenderComponent<BitBreadcrumbHtmlAttributesTest>(
            parameters => parameters.Add(p => p.Items, GetBreadcrumbItems()));

        Assert.AreEqual("Where you are", component.Find(".bit-brc").GetAttribute("aria-label"));
    }

    [TestMethod]
    public void BitBreadcrumbShouldRenderTheExternalIconsOfTheItems()
    {
        var items = new List<BitBreadcrumbItem>
        {
            new() { Text = "Home", Icon = BitIconInfo.Css("fa-solid fa-house") },
            new() { Text = "Laptops", Icon = "fa-solid fa-laptop", IsSelected = true }
        };

        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, items);
        });

        var icons = component.FindAll(".bit-brc-nii i");

        Assert.AreEqual(2, icons.Count);
        Assert.IsTrue(icons[0].ClassList.Contains("fa-house"));
        Assert.IsTrue(icons[1].ClassList.Contains("fa-laptop"));
        // The icons carry no information of their own next to the text of their item.
        Assert.IsTrue(icons.All(i => i.GetAttribute("aria-hidden") == "true"));
    }

    [TestMethod]
    public void BitBreadcrumbShouldTakeTheDividerIconOfTheIconInfo()
    {
        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, GetBreadcrumbItems());
            parameters.Add(p => p.DividerIcon, BitIconInfo.Css("fa-solid fa-angle-right"));
            parameters.Add(p => p.OverflowIcon, BitIconInfo.Css("fa-solid fa-ellipsis"));
            parameters.Add(p => p.MaxDisplayedItems, (uint)3);
        });

        Assert.IsTrue(component.Find(".bit-brc-div").ClassList.Contains("fa-angle-right"));
        Assert.IsTrue(component.Find(".bit-brc-obt i").ClassList.Contains("fa-ellipsis"));
    }

    [TestMethod]
    public void BitBreadcrumbShouldRenderTheOverflowIconTemplate()
    {
        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, GetBreadcrumbItems());
            parameters.Add(p => p.MaxDisplayedItems, (uint)3);
            parameters.Add(p => p.OverflowIconTemplate, (RenderFragment)(builder =>
            {
                builder.OpenElement(0, "span");
                builder.AddAttribute(1, "class", "custom-overflow-icon");
                builder.CloseElement();
            }));
        });

        Assert.AreEqual(1, component.FindAll(".bit-brc-obt .custom-overflow-icon").Count);
        Assert.AreEqual(0, component.FindAll(".bit-brc-obt i").Count);
    }

    [TestMethod]
    public void BitBreadcrumbShouldRenderEveryDividerIconWithTheClassThatMirrorsItInRtl()
    {
        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, GetBreadcrumbItems());
        });

        var divider = component.Find(".bit-brc-icn i");

        // The mirroring hangs on the class of the divider, so a custom icon is turned around in a RTL
        // layout the same way the default chevron is.
        Assert.IsTrue(divider.ClassList.Contains("bit-brc-div"));
        Assert.IsTrue(divider.ClassList.Contains("bit-icon--ChevronRight"));

        component.Render(parameters => parameters.Add(p => p.DividerIconName, "CaretRightSolid8"));

        divider = component.Find(".bit-brc-icn i");

        Assert.IsTrue(divider.ClassList.Contains("bit-brc-div"));
        Assert.IsTrue(divider.ClassList.Contains("bit-icon--CaretRightSolid8"));
    }

    [TestMethod]
    public void BitBreadcrumbShouldNotRenderAnOptionsContainerWithoutOptions()
    {
        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, GetBreadcrumbItems());
        });

        Assert.AreEqual(0, component.FindAll("div[id$='-options-container']").Count);
    }

    [TestMethod]
    public void BitBreadcrumbOverflowCalloutShouldCarryTheRolesOfAMenu()
    {
        var items = new List<BitBreadcrumbItem>
        {
            new() { Text = "Folder 1", Href = "/folder-1" },
            new() { Text = "Folder 2" },
            new() { Text = "Folder 3", Href = "/folder-3", IsDisabled = true },
            new() { Text = "Folder 4", Href = "/folder-4", IsSelected = true }
        };

        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, items);
            parameters.Add(p => p.MaxDisplayedItems, (uint)1);
        });

        var menu = component.Find(".bit-brc-scn");

        Assert.AreEqual("UL", menu.TagName);
        Assert.AreEqual("menu", menu.GetAttribute("role"));
        // The menu is labelled by the button that owns it rather than by a label of its own.
        Assert.AreEqual(component.Find(".bit-brc-obt").Id, menu.GetAttribute("aria-labelledby"));
        Assert.IsFalse(menu.HasAttribute("aria-label"));

        var wrappers = component.FindAll(".bit-brc-scn > li");

        Assert.AreEqual(3, wrappers.Count);
        Assert.IsTrue(wrappers.All(w => w.GetAttribute("role") == "presentation"));

        // Every step of the collapsed trail is a menu item, whether it is actionable or not.
        var menuItems = component.FindAll(".bit-brc-scn .bit-brc-ofi, .bit-brc-scn .bit-brc-ofn");

        Assert.AreEqual(3, menuItems.Count);
        Assert.IsTrue(menuItems.All(i => i.GetAttribute("role") == "menuitem"));
        Assert.AreEqual("-1", menuItems.First(i => i.ClassList.Contains("bit-brc-ofn")).GetAttribute("tabindex"));
    }

    [TestMethod]
    public void BitBreadcrumbShouldMarkTheDisabledItemsWithAriaDisabled()
    {
        var items = new List<BitBreadcrumbItem>
        {
            new() { Text = "Folder 1", Href = "/folder-1", IsDisabled = true },
            new() { Text = "Folder 2", Href = "/folder-2" },
            new() { Text = "Folder 3", Href = "/folder-3", IsDisabled = true },
            new() { Text = "Folder 4", Href = "/folder-4", IsSelected = true }
        };

        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, items);
            parameters.Add(p => p.MaxDisplayedItems, (uint)2);
            parameters.Add(p => p.OverflowIndex, (uint)1);
        });

        Assert.AreEqual("true", component.Find(".bit-brc-icn .bit-brc-nii").GetAttribute("aria-disabled"));
        Assert.AreEqual("true", component.Find(".bit-brc-scn .bit-brc-ofn").GetAttribute("aria-disabled"));
        // The items that are enabled say nothing about it.
        Assert.AreEqual(0, component.FindAll(".bit-brc-itm[aria-disabled], .bit-brc-ofi[aria-disabled]").Count);
    }

    [TestMethod]
    public void BitBreadcrumbShouldTurnDownTheOpenerOfALinkOpenedInAnotherContext()
    {
        var items = new List<BitBreadcrumbItem>
        {
            new() { Text = "Folder 1", Href = "/folder-1", Target = "_blank" },
            new() { Text = "Folder 2", Href = "/folder-2", Target = "_self" },
            new() { Text = "Folder 3", Href = "/folder-3", Target = "_blank" },
            new() { Text = "Folder 4", Href = "/folder-4", IsSelected = true }
        };

        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, items);
            parameters.Add(p => p.MaxDisplayedItems, (uint)2);
            parameters.Add(p => p.OverflowIndex, (uint)1);
        });

        var links = component.FindAll(".bit-brc-icn a.bit-brc-itm");

        Assert.AreEqual("noopener", links[0].GetAttribute("rel"));
        Assert.IsFalse(links[1].HasAttribute("rel"));
        // Folder 2 and Folder 3 are the collapsed ones, only the second of them opens in a new context.
        var overflowLinks = component.FindAll(".bit-brc-scn a.bit-brc-ofi");

        Assert.IsFalse(overflowLinks[0].HasAttribute("rel"));
        Assert.AreEqual("noopener", overflowLinks[1].GetAttribute("rel"));
    }

    [TestMethod]
    public void BitBreadcrumbShouldTurnDownTheOpenerForAnyCaseOfTheBlankTarget()
    {
        // The browser matches the target keyword case-insensitively, so "_BLANK" opens a new context too.
        var items = new List<BitBreadcrumbItem>
        {
            new() { Text = "Folder 1", Href = "/folder-1", Target = "_BLANK" },
            new() { Text = "Folder 2", Href = "/folder-2", IsSelected = true }
        };

        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, items);
        });

        Assert.AreEqual("noopener", component.Find("a.bit-brc-itm").GetAttribute("rel"));
    }

    [TestMethod,
        DataRow(BitLinkRels.NoFollow, "_blank", "nofollow noopener"),
        DataRow(BitLinkRels.NoReferrer, "_blank", "noreferrer"),
        DataRow(BitLinkRels.Opener, "_blank", "opener"),
        DataRow(BitLinkRels.NoFollow, null, "nofollow")]
    public void BitBreadcrumbShouldRenderTheRelOfAnItem(BitLinkRels rel, string? target, string expectedRel)
    {
        var items = new List<BitBreadcrumbItem>
        {
            new() { Text = "Folder 1", Href = "/folder-1", Target = target, Rel = rel },
            new() { Text = "Folder 2", Href = "/folder-2", IsSelected = true }
        };

        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, items);
        });

        Assert.AreEqual(expectedRel, component.Find("a.bit-brc-itm").GetAttribute("rel"));
    }

    [TestMethod]
    public void BitBreadcrumbShouldAnnounceTheLinksOpeningANewTabOverflowedOnesIncluded()
    {
        var items = new List<BitBreadcrumbItem>
        {
            new() { Text = "Folder 1", Href = "/folder-1", Target = "_blank" },
            new() { Text = "Folder 2", Href = "/folder-2" },
            new() { Text = "Folder 3", Href = "/folder-3", Target = "_blank" },
            new() { Text = "Folder 4", Href = "/folder-4", IsSelected = true }
        };

        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, items);
            parameters.Add(p => p.MaxDisplayedItems, (uint)2);
            parameters.Add(p => p.OverflowIndex, (uint)1);
        });

        var links = component.FindAll(".bit-brc-icn a.bit-brc-itm");
        Assert.AreEqual("(opens in a new tab)", links[0].QuerySelector(".bit-brc-vhd")?.TextContent);

        var overflowLinks = component.FindAll(".bit-brc-scn a.bit-brc-ofi");
        Assert.IsNull(overflowLinks[0].QuerySelector(".bit-brc-vhd"));
        Assert.AreEqual("(opens in a new tab)", overflowLinks[1].QuerySelector(".bit-brc-vhd")?.TextContent);
    }

    [TestMethod]
    public void BitBreadcrumbNewTabHintShouldRewordOrRemoveTheAnnouncement()
    {
        var items = new List<BitBreadcrumbItem>
        {
            new() { Text = "Folder 1", Href = "/folder-1", Target = "_blank" },
            new() { Text = "Folder 2", Href = "/folder-2", IsSelected = true }
        };

        var reworded = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, items);
            parameters.Add(p => p.NewTabHint, "(new window)");
        });
        Assert.AreEqual("(new window)", reworded.Find("a.bit-brc-itm .bit-brc-vhd").TextContent);

        var suppressed = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, items);
            parameters.Add(p => p.NoNewTabHint, true);
        });
        Assert.IsNull(suppressed.Find("a.bit-brc-itm").QuerySelector(".bit-brc-vhd"));
        Assert.AreEqual("noopener", suppressed.Find("a.bit-brc-itm").GetAttribute("rel"));

        // An empty hint is a value of its own: the one that takes the announcement off.
        var emptied = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, items);
            parameters.Add(p => p.NewTabHint, string.Empty);
        });
        Assert.IsNull(emptied.Find("a.bit-brc-itm").QuerySelector(".bit-brc-vhd"));
        Assert.AreEqual("noopener", emptied.Find("a.bit-brc-itm").GetAttribute("rel"));
    }

    [TestMethod]
    public void BitBreadcrumbParamsShouldCascadeTheNewTabHint()
    {
        var component = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, [new BitBreadcrumbParams { NoNewTabHint = true }]);
            parameters.AddChildContent<BitBreadcrumb<BitBreadcrumbItem>>(breadcrumb =>
            {
                breadcrumb.Add(p => p.Items,
                [
                    new() { Text = "Folder 1", Href = "/folder-1", Target = "_blank" },
                    new() { Text = "Folder 2", Href = "/folder-2", IsSelected = true }
                ]);
            });
        });

        Assert.IsNull(component.Find("a.bit-brc-itm").QuerySelector(".bit-brc-vhd"));
    }

    [TestMethod]
    public void BitBreadcrumbShouldCloseTheMenuWhenTheOverflowItemsAreGone()
    {
        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, GetBreadcrumbItems());
            parameters.Add(p => p.MaxDisplayedItems, (uint)3);
        });

        component.Find(".bit-brc-obt").Click();

        Assert.IsTrue(component.Find(".bit-brc-ovl").GetAttribute("style")!.Contains("display:block"));

        // Everything fits again: the button the menu belongs to is gone, so the menu and the overlay that
        // catches the clicks outside of it may not stay behind.
        component.Render(parameters => parameters.Add(p => p.MaxDisplayedItems, (uint)0));

        component.WaitForAssertion(() =>
            Assert.IsTrue(component.Find(".bit-brc-ovl").GetAttribute("style")!.Contains("display:none")));
    }

    [TestMethod]
    public void BitBreadcrumbShouldCloseTheMenuWhenTheComponentGetsDisabled()
    {
        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, GetBreadcrumbItems());
            parameters.Add(p => p.MaxDisplayedItems, (uint)3);
        });

        component.Find(".bit-brc-obt").Click();

        component.Render(parameters => parameters.Add(p => p.Disabled, true));

        component.WaitForAssertion(() =>
            Assert.AreEqual("false", component.Find(".bit-brc-obt").GetAttribute("aria-expanded")));

        Assert.IsTrue(component.Find(".bit-brc-ovl").GetAttribute("style")!.Contains("display:none"));
    }

    [TestMethod]
    public void BitBreadcrumbShouldMoveTheFocusInsideTheOverflowMenuWithTheKeyboard()
    {
        var handler = Context.JSInterop.SetupVoid("BitBlazorUI.Utils.focusItem", _ => true);

        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, GetBreadcrumbItems());
            parameters.Add(p => p.MaxDisplayedItems, (uint)3);
        });

        component.Find(".bit-brc-obt").KeyDown(Key.Down);

        var callout = component.Find(".bit-brc-cal");

        callout.KeyDown(Key.Down);
        callout.KeyDown(Key.Up);
        callout.KeyDown(Key.Home);
        callout.KeyDown(Key.End);
        // A printable character is the typeahead of the menu pattern.
        callout.KeyDown("f");
        // A space activates the focused item instead of jumping anywhere.
        callout.KeyDown(Key.Space);

        var modes = handler.Invocations.Select(i => (string)i.Arguments[2]!).ToArray();

        CollectionAssert.AreEqual(new[] { "first", "next", "prev", "first", "last", "char" }, modes);
        Assert.AreEqual("f", handler.Invocations.Last().Arguments[3]);
        // The items that are not actionable are part of the rotation too.
        Assert.AreEqual(".bit-brc-ofi, .bit-brc-ofn", handler.Invocations.Last().Arguments[1]);
    }

    // What each key typed into the overflow menu handed the script: the search string, whether the focused item is
    // searched too, and the culture it is matched in.
    private static List<(string? Text, bool FromCurrent, string? Culture)> OverflowSearches(JSRuntimeInvocationHandler handler)
    {
        return handler.Invocations
                      .Where(i => (string?)i.Arguments[2] == "char")
                      .Select(i => ((string?)i.Arguments[3], (bool)i.Arguments[5]!, (string?)i.Arguments[6]))
                      .ToList();
    }

    private IRenderedComponent<BitBreadcrumb<BitBreadcrumbItem>> RenderWithTheOverflowMenuOpen()
    {
        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, GetBreadcrumbItems());
            parameters.Add(p => p.MaxDisplayedItems, (uint)3);
        });

        component.Find(".bit-brc-obt").KeyDown(Key.Down);

        return component;
    }

    [TestMethod]
    public void BitBreadcrumbShouldSearchTheKeysTypedTogetherInTheOverflowMenuAsOneString()
    {
        var culture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");

        try
        {
            var handler = Context.JSInterop.SetupVoid("BitBlazorUI.Utils.focusItem", _ => true);
            var component = RenderWithTheOverflowMenuOpen();

            var callout = component.Find(".bit-brc-cal");
            callout.KeyDown("f");
            callout.KeyDown("o");

            // A string typed further is searched from the focused item, which it may still match.
            CollectionAssert.AreEqual(new[] { ("f", false, "en-US"), ("fo", true, "en-US") }, OverflowSearches(handler));
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    [TestMethod]
    public void BitBreadcrumbShouldCycleWhenTheSameLetterIsTypedAgainInTheOverflowMenuInTheOtherCase()
    {
        var handler = Context.JSInterop.SetupVoid("BitBlazorUI.Utils.focusItem", _ => true);
        var component = RenderWithTheOverflowMenuOpen();

        var callout = component.Find(".bit-brc-cal");
        callout.KeyDown("f");
        callout.KeyDown("F");

        CollectionAssert.AreEqual(new[] { ("f", false), ("f", false) },
                                  OverflowSearches(handler).Select(s => (s.Text, s.FromCurrent)).ToList());
    }

    [TestMethod]
    [DataRow("en-US")]
    [DataRow("sv-SE")]
    public void BitBreadcrumbShouldMatchTheOverflowSearchInTheCurrentCulture(string name)
    {
        var culture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(name);

        try
        {
            var handler = Context.JSInterop.SetupVoid("BitBlazorUI.Utils.focusItem", _ => true);
            var component = RenderWithTheOverflowMenuOpen();

            component.Find(".bit-brc-cal").KeyDown("f");

            Assert.AreEqual(name, OverflowSearches(handler).Single().Culture);
            // The moves that are no search are matched in no culture.
            Assert.IsNull(handler.Invocations.First(i => (string?)i.Arguments[2] == "first").Arguments[6]);
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    [TestMethod]
    public void BitBreadcrumbShouldStartTheOverflowSearchOverWhenTheMenuIsOpenedAgain()
    {
        var handler = Context.JSInterop.SetupVoid("BitBlazorUI.Utils.focusItem", _ => true);
        var component = RenderWithTheOverflowMenuOpen();

        component.Find(".bit-brc-cal").KeyDown("f");
        component.Find(".bit-brc-cal").KeyDown(Key.Escape);
        component.Find(".bit-brc-obt").KeyDown(Key.Down);
        component.Find(".bit-brc-cal").KeyDown("o");

        CollectionAssert.AreEqual(new[] { ("f", false), ("o", false) },
                                  OverflowSearches(handler).Select(s => (s.Text, s.FromCurrent)).ToList());
    }

    [TestMethod]
    public void BitBreadcrumbShouldFocusTheOverflowButtonWhenAClickOpensTheMenu()
    {
        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, GetBreadcrumbItems());
            parameters.Add(p => p.MaxDisplayedItems, (uint)3);
        });

        var before = Context.JSInterop.Invocations.Count(i => i.Identifier == "Blazor._internal.domWrapper.focus");

        component.Find(".bit-brc-obt").Click();

        // WebKit leaves the focus where it was on a click, and Escape is answered on the button.
        Assert.AreEqual("true", component.Find(".bit-brc-obt").GetAttribute("aria-expanded"));
        Assert.AreEqual(1, Context.JSInterop.Invocations.Count(i => i.Identifier == "Blazor._internal.domWrapper.focus") - before);

        // A focus that scrolled the button into view would scroll a sticky header's container, and the
        // scroll dismisses the menu the click just opened.
        Assert.AreEqual(true, Context.JSInterop.Invocations.Last(i => i.Identifier == "Blazor._internal.domWrapper.focus").Arguments[1]);
    }

    [TestMethod]
    public void BitBreadcrumbShouldLeaveTheFocusOnTheFirstItemWhenAKeyOpensTheMenu()
    {
        var handler = Context.JSInterop.SetupVoid("BitBlazorUI.Utils.focusItem", _ => true);

        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, GetBreadcrumbItems());
            parameters.Add(p => p.MaxDisplayedItems, (uint)3);
        });

        var before = Context.JSInterop.Invocations.Count(i => i.Identifier == "Blazor._internal.domWrapper.focus");

        var button = component.Find(".bit-brc-obt");
        button.KeyDown(Key.Enter);
        button.Click();

        Assert.AreEqual("first", handler.Invocations.Single().Arguments[2]);
        Assert.AreEqual(0, Context.JSInterop.Invocations.Count(i => i.Identifier == "Blazor._internal.domWrapper.focus") - before);
    }

    [TestMethod]
    public void BitBreadcrumbShouldRenderTheStructuredDataOfTheWholeHierarchy()
    {
        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, GetBreadcrumbItems());
            // The collapsed items are part of the hierarchy the search engines are told about.
            parameters.Add(p => p.MaxDisplayedItems, (uint)2);
            parameters.Add(p => p.StructuredData, true);
        });

        var script = component.Find("script[type='application/ld+json']");

        using var json = JsonDocument.Parse(script.TextContent);

        var root = json.RootElement;

        Assert.AreEqual("https://schema.org", root.GetProperty("@context").GetString());
        Assert.AreEqual("BreadcrumbList", root.GetProperty("@type").GetString());

        var elements = root.GetProperty("itemListElement").EnumerateArray().ToList();

        Assert.AreEqual(4, elements.Count);
        Assert.AreEqual("ListItem", elements[0].GetProperty("@type").GetString());
        Assert.AreEqual(1, elements[0].GetProperty("position").GetInt32());
        Assert.AreEqual("Folder 1", elements[0].GetProperty("name").GetString());
        Assert.AreEqual(4, elements[3].GetProperty("position").GetInt32());
        Assert.AreEqual("Folder 4", elements[3].GetProperty("name").GetString());
        // The relative addresses of the items become absolute ones.
        Assert.IsTrue(elements[0].GetProperty("item").GetString()!.StartsWith("http"));
    }

    [TestMethod]
    public void BitBreadcrumbShouldNotRenderAnyStructuredDataByDefault()
    {
        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, GetBreadcrumbItems());
        });

        Assert.AreEqual(0, component.FindAll("script[type='application/ld+json']").Count);
    }

    [TestMethod]
    public void BitBreadcrumbShouldEscapeTheStructuredDataOfTheItems()
    {
        var items = new List<BitBreadcrumbItem>
        {
            new() { Text = "Tom & \"Jerry\" </script><script>alert(1)</script>", Href = "/a?x=1&y=2" },
            new() { Text = "Folder 2", IsSelected = true }
        };

        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, items);
            parameters.Add(p => p.StructuredData, true);
        });

        var script = component.Find("script[type='application/ld+json']");

        // Nothing in the values may close the script element or be read back as markup.
        Assert.IsFalse(script.InnerHtml.Contains('<'));
        Assert.IsFalse(script.InnerHtml.Contains('&'));

        using var json = JsonDocument.Parse(script.TextContent);

        var elements = json.RootElement.GetProperty("itemListElement").EnumerateArray().ToList();

        Assert.AreEqual(items[0].Text, elements[0].GetProperty("name").GetString());
        Assert.IsTrue(elements[0].GetProperty("item").GetString()!.EndsWith("/a?x=1&y=2"));
    }

    [TestMethod]
    public void BitBreadcrumbShouldLeaveTheNamelessItemsOutOfTheStructuredData()
    {
        var items = new List<BitBreadcrumbItem>
        {
            new() { Text = "Folder 1", Href = "/folder-1" },
            new() { Text = null, Href = "/nameless" },
            new() { Text = "Folder 3", IsSelected = true }
        };

        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, items);
            parameters.Add(p => p.StructuredData, true);
        });

        using var json = JsonDocument.Parse(component.Find("script[type='application/ld+json']").TextContent);

        var elements = json.RootElement.GetProperty("itemListElement").EnumerateArray().ToList();

        // An item without a name is nothing to write, and the current page carries no address of its own.
        Assert.AreEqual(2, elements.Count);
        Assert.AreEqual("Folder 3", elements[1].GetProperty("name").GetString());
        Assert.AreEqual(2, elements[1].GetProperty("position").GetInt32());
        Assert.IsFalse(elements[1].TryGetProperty("item", out _));
    }

    [TestMethod]
    public void BitBreadcrumbShouldRenderTheSelectedItemAsPlainTextWhenAsked()
    {
        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, GetBreadcrumbItems());
            parameters.Add(p => p.SelectedItemAsText, true);
        });

        // Every step but the page the user is already on is still a link to follow.
        Assert.AreEqual(3, component.FindAll("a.bit-brc-itm").Count);

        var current = component.Find(".bit-brc-nii");

        Assert.AreEqual("SPAN", current.TagName);
        Assert.AreEqual("Folder 4", current.TextContent.Trim());
        Assert.IsFalse(current.HasAttribute("href"));
        // The current page is still the one the pattern points assistive technologies at.
        Assert.AreEqual("page", current.GetAttribute("aria-current"));
        Assert.IsTrue(current.ClassList.Contains("bit-brc-sel"));
    }

    [TestMethod]
    public void BitBreadcrumbShouldNotMakeTheSelectedItemActionableWhenItIsRenderedAsText()
    {
        var clicked = 0;
        var items = new List<BitBreadcrumbItem>
        {
            new() { Text = "Folder 1", OnClick = _ => clicked++ },
            new() { Text = "Folder 2", IsSelected = true, OnClick = _ => clicked++ }
        };

        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, items);
            parameters.Add(p => p.SelectedItemAsText, true);
            parameters.Add(p => p.OnItemClick, (BitBreadcrumbItem _) => { clicked++; });
        });

        // Neither the handler of the item nor the one of the component turns the current page into a button.
        Assert.AreEqual(1, component.FindAll("button.bit-brc-itm").Count);
        Assert.AreEqual("Folder 2", component.Find(".bit-brc-nii").TextContent.Trim());

        component.Find("button.bit-brc-itm").Click();

        Assert.AreEqual(2, clicked);
    }

    [TestMethod]
    public void BitBreadcrumbShouldRenderTheSelectedOverflowItemAsPlainTextToo()
    {
        var items = new List<BitBreadcrumbItem>
        {
            new() { Text = "Folder 1", Href = "/folder-1" },
            new() { Text = "Folder 2", Href = "/folder-2", IsSelected = true },
            new() { Text = "Folder 3", Href = "/folder-3" },
            new() { Text = "Folder 4", Href = "/folder-4" }
        };

        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, items);
            parameters.Add(p => p.MaxDisplayedItems, (uint)2);
            parameters.Add(p => p.OverflowIndex, (uint)1);
            parameters.Add(p => p.SelectedItemAsText, true);
        });

        // The collapsed steps are Folder 2 and Folder 3, and the current page among them is a menu item
        // to read rather than one to follow.
        var current = component.Find(".bit-brc-scn .bit-brc-ofn");

        Assert.AreEqual("Folder 2", current.TextContent.Trim());
        Assert.AreEqual("page", current.GetAttribute("aria-current"));
        Assert.AreEqual("menuitem", current.GetAttribute("role"));
        Assert.AreEqual(1, component.FindAll(".bit-brc-scn a.bit-brc-ofi").Count);
    }

    [TestMethod]
    public void BitBreadcrumbShouldExpandTheCollapsedItemsInPlaceWithExpandOverflow()
    {
        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, GetBreadcrumbItems());
            parameters.Add(p => p.MaxDisplayedItems, (uint)2);
            parameters.Add(p => p.OverflowIndex, (uint)1);
            parameters.Add(p => p.ExpandOverflow, true);
        });

        var button = component.Find(".bit-brc-obt");

        // The button reveals the collapsed steps rather than opening a menu, so it claims none of the
        // properties of a popup that never opens.
        Assert.IsFalse(button.HasAttribute("aria-haspopup"));
        Assert.IsFalse(button.HasAttribute("aria-controls"));
        Assert.IsFalse(button.HasAttribute("aria-expanded"));

        CollectionAssert.AreEqual(new[] { "Folder 1", "Folder 4" }, GetItemTexts(component));

        button.Click();

        CollectionAssert.AreEqual(new[] { "Folder 1", "Folder 2", "Folder 3", "Folder 4" }, GetItemTexts(component));
        // The button is gone with the collapsing it undid, and no menu was opened on the way.
        Assert.AreEqual(0, component.FindAll(".bit-brc-obt").Count);
        Assert.IsTrue(component.Find(".bit-brc-ovl").GetAttribute("style")!.Contains("display:none"));
    }

    [TestMethod]
    public void BitBreadcrumbShouldHandTheFocusOverToTheRevealedItemsWithExpandOverflow()
    {
        var handler = Context.JSInterop.SetupVoid("BitBlazorUI.Utils.focusItem", _ => true);

        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, GetBreadcrumbItems());
            parameters.Add(p => p.MaxDisplayedItems, (uint)2);
            parameters.Add(p => p.OverflowIndex, (uint)1);
            parameters.Add(p => p.ExpandOverflow, true);
        });

        Assert.AreEqual(0, handler.Invocations.Count);

        component.Find(".bit-brc-obt").Click();

        // The button is gone with the collapsing it undid, so the focus it held goes to the first of the
        // steps it revealed: the list items alternate between an item and a divider, so the ones that were
        // revealed start at the list item of the position the button held.
        component.WaitForAssertion(() => Assert.AreEqual(1, handler.Invocations.Count));

        var invocation = handler.Invocations.Single();

        Assert.AreEqual(component.Find(".bit-brc").Id, invocation.Arguments[0]);
        Assert.AreEqual(".bit-brc-icn > li:nth-child(n+3) .bit-brc-itm", invocation.Arguments[1]);
        Assert.AreEqual("first", invocation.Arguments[2]);
        Assert.IsNull(invocation.Arguments[3]);
    }

    [TestMethod]
    public void BitBreadcrumbShouldCollapseTheExpandedTrailAgainWhenTheItemsOrTheSettingsChange()
    {
        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, GetBreadcrumbItems());
            parameters.Add(p => p.MaxDisplayedItems, (uint)2);
            parameters.Add(p => p.ExpandOverflow, true);
        });

        component.Find(".bit-brc-obt").Click();

        Assert.AreEqual(0, component.FindAll(".bit-brc-obt").Count);

        // A trail of other items is another trail, which starts collapsed the way this one did.
        component.Render(parameters => parameters.Add(p => p.Items, GetBreadcrumbItems().Take(3).ToList()));

        Assert.AreEqual(1, component.FindAll(".bit-brc-obt").Count);

        component.Find(".bit-brc-obt").Click();

        Assert.AreEqual(0, component.FindAll(".bit-brc-obt").Count);

        // So is the same trail collapsed at another count.
        component.Render(parameters => parameters.Add(p => p.MaxDisplayedItems, (uint)1));

        Assert.AreEqual(1, component.FindAll(".bit-brc-obt").Count);

        component.Find(".bit-brc-obt").Click();

        Assert.AreEqual(0, component.FindAll(".bit-brc-obt").Count);

        // And giving the button its menu back takes the expansion it no longer offers with it.
        component.Render(parameters => parameters.Add(p => p.ExpandOverflow, false));

        Assert.AreEqual(1, component.FindAll(".bit-brc-obt").Count);
        Assert.AreEqual("menu", component.Find(".bit-brc-obt").GetAttribute("aria-haspopup"));
    }

    [TestMethod]
    public void BitBreadcrumbShouldNotDriveAnyMenuFromTheKeyboardWithExpandOverflow()
    {
        var handler = Context.JSInterop.SetupVoid("BitBlazorUI.Utils.focusItem", _ => true);

        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, GetBreadcrumbItems());
            parameters.Add(p => p.MaxDisplayedItems, (uint)2);
            parameters.Add(p => p.ExpandOverflow, true);
        });

        component.Find(".bit-brc-obt").KeyDown(Key.Down);

        // There is no menu to open, to move around in or to close: the button is activated like any other.
        Assert.AreEqual(0, handler.Invocations.Count);
        Assert.IsTrue(component.Find(".bit-brc-ovl").GetAttribute("style")!.Contains("display:none"));
        Assert.AreEqual(1, component.FindAll(".bit-brc-obt").Count);
    }

    [TestMethod]
    public void BitBreadcrumbOverflowButtonShouldToggleTheMenuItOwns()
    {
        var handler = Context.JSInterop.SetupVoid("BitBlazorUI.Utils.focusItem", _ => true);

        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, GetBreadcrumbItems());
            parameters.Add(p => p.MaxDisplayedItems, (uint)3);
        });

        component.Find(".bit-brc-obt").Click();

        Assert.AreEqual("true", component.Find(".bit-brc-obt").GetAttribute("aria-expanded"));

        // Activating the button again closes what it opened. A mouse click on an open menu is caught by
        // the overlay, but a keyboard activation reaches the button itself and has to close it.
        component.Find(".bit-brc-obt").KeyDown(Key.Enter);
        component.Find(".bit-brc-obt").Click();

        Assert.AreEqual("false", component.Find(".bit-brc-obt").GetAttribute("aria-expanded"));

        // The move onto the first item that the Enter marked went with the menu it was meant for, so the
        // next opening leaves the focus where the user put it.
        component.Find(".bit-brc-obt").Click();

        Assert.AreEqual("true", component.Find(".bit-brc-obt").GetAttribute("aria-expanded"));
        Assert.AreEqual(0, handler.Invocations.Count);
    }

    [TestMethod]
    public void BitBreadcrumbShouldCloseTheMenuWhenTheOverflowButtonStartsExpandingInPlace()
    {
        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, GetBreadcrumbItems());
            parameters.Add(p => p.MaxDisplayedItems, (uint)3);
        });

        component.Find(".bit-brc-obt").Click();

        Assert.IsTrue(component.Find(".bit-brc-ovl").GetAttribute("style")!.Contains("display:block"));

        // The button no longer owns a menu, so the one it opened may not stay behind with its overlay.
        component.Render(parameters => parameters.Add(p => p.ExpandOverflow, true));

        component.WaitForAssertion(() =>
            Assert.IsTrue(component.Find(".bit-brc-ovl").GetAttribute("style")!.Contains("display:none")));
    }

    [TestMethod]
    public void BitBreadcrumbShouldFollowTheClassesAndStylesThatChangeAtRuntime()
    {
        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, GetBreadcrumbItems());
            parameters.Add(p => p.Classes, new BitBreadcrumbClassStyles { Root = "first-root" });
            parameters.Add(p => p.Styles, new BitBreadcrumbClassStyles { Root = "color:red" });
        });

        Assert.IsTrue(component.Find(".bit-brc").ClassList.Contains("first-root"));
        Assert.IsTrue(component.Find(".bit-brc").GetAttribute("style")!.Contains("color:red"));

        component.Render(parameters =>
        {
            parameters.Add(p => p.Classes, new BitBreadcrumbClassStyles { Root = "second-root" });
            parameters.Add(p => p.Styles, new BitBreadcrumbClassStyles { Root = "color:blue" });
        });

        var root = component.Find(".bit-brc");

        Assert.IsTrue(root.ClassList.Contains("second-root"));
        Assert.IsFalse(root.ClassList.Contains("first-root"));
        Assert.IsTrue(root.GetAttribute("style")!.Contains("color:blue"));
        Assert.IsFalse(root.GetAttribute("style")!.Contains("color:red"));
    }

    [TestMethod]
    public void BitBreadcrumbShouldFallBackToTheTextAsTheTooltipOfATruncatedItem()
    {
        var items = new List<BitBreadcrumbItem>
        {
            new() { Text = "A very long folder name", Href = "/folder-1" },
            new() { Text = "Folder 2", Href = "/folder-2", Title = "The second folder" },
            new() { Text = "Folder 3", IsSelected = true }
        };

        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, items);
        });

        // Nothing is cut off without a max width, so nothing invents a tooltip either.
        Assert.IsFalse(component.FindAll(".bit-brc-icn .bit-brc-itm")[0].HasAttribute("title"));

        component.Render(parameters => parameters.Add(p => p.MaxItemWidth, "6rem"));

        var rendered = component.FindAll(".bit-brc-icn .bit-brc-itm, .bit-brc-icn .bit-brc-nii");

        Assert.AreEqual("A very long folder name", rendered[0].GetAttribute("title"));
        // A title of its own is the one that stays.
        Assert.AreEqual("The second folder", rendered[1].GetAttribute("title"));
        Assert.AreEqual("Folder 3", rendered[2].GetAttribute("title"));
    }

    [TestMethod]
    public void BitBreadcrumbShouldLeaveItsPublicCssVariablesOnTheRootAndNameTheRootToTheCallout()
    {
        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, GetBreadcrumbItems());
            parameters.Add(p => p.MaxDisplayedItems, (uint)2);
            parameters.Add(p => p.Style, "color:red; --bit-Breadcrumb-color: green; --bit-brc-internal: 1px");
            parameters.Add(p => p.Styles, new BitBreadcrumbClassStyles
            {
                Root = "--bit-Breadcrumb-callout-background: navy; margin: 0",
                Callout = "padding: 4px"
            });
        });

        // The root keeps all of what was written for it, the public variables included.
        var rootStyle = component.Find(".bit-brc").GetAttribute("style")!;

        Assert.IsTrue(rootStyle.Contains("color:red"));
        Assert.IsTrue(rootStyle.Contains("--bit-Breadcrumb-color: green"));
        Assert.IsTrue(rootStyle.Contains("--bit-Breadcrumb-callout-background: navy"));
        Assert.IsTrue(rootStyle.Contains("margin: 0"));

        // Nothing of it is copied onto the menu, which writes only what is meant for it: the variables reach
        // the menu through the root once it is relocated, rather than through its own inline style.
        Assert.AreEqual("padding: 4px", component.Find(".bit-brc-cal").GetAttribute("style"));

        component.Find(".bit-brc-obt").Click();

        // The menu is anchored to the overflow button, but the element carried into it while it is relocated
        // is the root, which is the last argument of Callouts.toggle.
        var toggle = Context.JSInterop.Invocations.Last(i => i.Identifier == "BitBlazorUI.Callouts.toggle");
        var rootId = component.Find(".bit-brc").Id;

        Assert.AreEqual(rootId, toggle.Arguments[^2]);
        Assert.AreNotEqual(rootId, component.Find(".bit-brc-obt").Id);
        Assert.IsFalse((component.Find(".bit-brc-cal").GetAttribute("style") ?? "").Contains("--bit-Breadcrumb-"));
    }

    [TestMethod]
    public void BitBreadcrumbShouldMarkTheDividers()
    {
        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, GetBreadcrumbItems());
            parameters.Add(p => p.Classes, new BitBreadcrumbClassStyles { Divider = "custom-divider" });
        });

        var dividers = component.FindAll(".bit-brc-icn > li[aria-hidden='true']");

        Assert.AreEqual(3, dividers.Count);
        Assert.IsTrue(dividers.All(d => d.ClassList.Contains("bit-brc-dvw") && d.ClassList.Contains("custom-divider")));
    }

    [TestMethod]
    public void BitBreadcrumbParamsShouldHaveCorrectParamName()
    {
        Assert.AreEqual($"{nameof(BitParams)}.BitBreadcrumb", BitBreadcrumbParams.ParamName);
    }

    [TestMethod]
    public void BitBreadcrumbParamsShouldImplementIBitComponentParams()
    {
        var @params = new BitBreadcrumbParams();

        Assert.IsInstanceOfType<IBitComponentParams>(@params);
        Assert.AreEqual(BitBreadcrumbParams.ParamName, @params.Name);
    }

    [TestMethod]
    public void BitBreadcrumbShouldApplyCascadingParametersFromBitParams()
    {
        var @params = new BitBreadcrumbParams
        {
            Color = BitColor.Success,
            Size = BitSize.Large,
            Wrap = true,
            DividerText = "/",
            MaxDisplayedItems = 2,
            OverflowIndex = 1,
            OverflowAriaLabel = "Show the rest",
        };

        var component = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, new List<IBitComponentParams> { @params });
            parameters.AddChildContent(RenderBreadcrumb());
        });

        var root = component.Find(".bit-brc");

        Assert.IsTrue(root.ClassList.Contains("bit-brc-suc"));
        Assert.IsTrue(root.ClassList.Contains("bit-brc-lg"));
        Assert.IsTrue(root.ClassList.Contains("bit-brc-wrp"));
        Assert.AreEqual("/", component.Find(".bit-brc-dtx").TextContent);

        // The collapsing settings reach the split of the trail, which is computed after the cascade is applied.
        Assert.AreEqual(2, component.FindAll(".bit-brc-icn .bit-brc-itm, .bit-brc-icn .bit-brc-nii").Count);
        Assert.AreEqual(2, component.FindAll(".bit-brc-cal .bit-brc-ofi").Count);
        Assert.AreEqual("Show the rest", component.Find(".bit-brc-obt").GetAttribute("aria-label"));
    }

    [TestMethod]
    public void BitBreadcrumbDirectParametersShouldOverrideCascadingParameters()
    {
        var @params = new BitBreadcrumbParams
        {
            Color = BitColor.Success,
            Size = BitSize.Large,
            MaxDisplayedItems = 2,
        };

        var component = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, new List<IBitComponentParams> { @params });
            parameters.AddChildContent(RenderBreadcrumb(builder =>
            {
                builder.AddAttribute(10, nameof(BitBreadcrumb<BitBreadcrumbItem>.Color), (BitColor?)BitColor.Error);
                builder.AddAttribute(11, nameof(BitBreadcrumb<BitBreadcrumbItem>.MaxDisplayedItems), (uint)0);
            }));
        });

        var root = component.Find(".bit-brc");

        // Direct parameters win over the cascaded ones, a zero MaxDisplayedItems included.
        Assert.IsTrue(root.ClassList.Contains("bit-brc-err"));
        Assert.IsFalse(root.ClassList.Contains("bit-brc-suc"));
        Assert.AreEqual(0, component.FindAll(".bit-brc-obt").Count);

        // What the breadcrumb left unset is still filled in from the cascade.
        Assert.IsTrue(root.ClassList.Contains("bit-brc-lg"));
    }

    [TestMethod]
    public void BitBreadcrumbParamsUpdateParametersShouldSetAllProperties()
    {
        var classes = new BitBreadcrumbClassStyles { Root = "custom-root" };
        var styles = new BitBreadcrumbClassStyles { Root = "color: red;" };
        var dividerIcon = BitIconInfo.Css("fa-solid fa-slash");
        var overflowIcon = BitIconInfo.Css("fa-solid fa-ellipsis");
        RenderFragment dividerTemplate = builder => builder.AddContent(0, "|");
        RenderFragment overflowTemplate = builder => builder.AddContent(0, "...");

        var @params = new BitBreadcrumbParams
        {
            AutoCollapse = true,
            AutoReorderOptions = true,
            Classes = classes,
            Color = BitColor.Warning,
            DividerIcon = dividerIcon,
            DividerIconName = "Separator",
            DividerIconTemplate = dividerTemplate,
            DividerText = "/",
            ExpandOverflow = true,
            MaxDisplayedItems = 3,
            MaxItemWidth = "8rem",
            OverflowAriaLabel = "More",
            OverflowIcon = overflowIcon,
            OverflowIconName = "ChevronDown",
            OverflowIconTemplate = overflowTemplate,
            OverflowIndex = 1,
            IconPlacement = BitPlacement.End,
            Scrollable = true,
            SelectedItemAsText = true,
            Size = BitSize.Small,
            StructuredData = true,
            Styles = styles,
            Wrap = true,
            AriaLabel = "Trail",
            Disabled = true,
        };

        var component = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, new List<IBitComponentParams> { @params });
            parameters.AddChildContent(RenderBreadcrumb());
        });

        var instance = component.FindComponent<BitBreadcrumb<BitBreadcrumbItem>>().Instance;

        Assert.IsTrue(instance.AutoCollapse);
        Assert.IsTrue(instance.AutoReorderOptions);
        Assert.AreEqual(classes, instance.Classes);
        Assert.AreEqual(BitColor.Warning, instance.Color);
        Assert.AreEqual(dividerIcon, instance.DividerIcon);
        Assert.AreEqual("Separator", instance.DividerIconName);
        Assert.AreEqual(dividerTemplate, instance.DividerIconTemplate);
        Assert.AreEqual("/", instance.DividerText);
        Assert.IsTrue(instance.ExpandOverflow);
        Assert.AreEqual(3u, instance.MaxDisplayedItems);
        Assert.AreEqual("8rem", instance.MaxItemWidth);
        Assert.AreEqual("More", instance.OverflowAriaLabel);
        Assert.AreEqual(overflowIcon, instance.OverflowIcon);
        Assert.AreEqual("ChevronDown", instance.OverflowIconName);
        Assert.AreEqual(overflowTemplate, instance.OverflowIconTemplate);
        Assert.AreEqual(1u, instance.OverflowIndex);
        Assert.AreEqual(BitPlacement.End, instance.IconPlacement);
        Assert.IsTrue(instance.Scrollable);
        Assert.IsTrue(instance.SelectedItemAsText);
        Assert.AreEqual(BitSize.Small, instance.Size);
        Assert.IsTrue(instance.StructuredData);
        Assert.AreEqual(styles, instance.Styles);
        Assert.IsTrue(instance.Wrap);
        Assert.AreEqual("Trail", instance.AriaLabel);
        Assert.IsTrue(instance.Disabled);
    }

    [TestMethod]
    public void BitBreadcrumbParamsUpdateParametersShouldNotOverwriteExistingValues()
    {
        var @params = new BitBreadcrumbParams
        {
            Color = BitColor.Success,
            Size = BitSize.Large,
            DividerText = "/",
        };

        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, GetBreadcrumbItems());
            parameters.Add(p => p.Color, BitColor.Error);
            parameters.Add(p => p.Size, BitSize.Small);
            parameters.Add(p => p.DividerText, ">");
        });

        var instance = component.Instance;

        @params.UpdateParameters(instance);

        Assert.AreEqual(BitColor.Error, instance.Color);
        Assert.AreEqual(BitSize.Small, instance.Size);
        Assert.AreEqual(">", instance.DividerText);
    }

    [TestMethod]
    public void BitBreadcrumbParamsShouldReachBreadcrumbsOfAnyItemType()
    {
        var @params = new BitBreadcrumbParams { Size = BitSize.Small };

        var component = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, new List<IBitComponentParams> { @params });
            parameters.AddChildContent(builder =>
            {
                builder.OpenComponent<BitBreadcrumb<CustomItem>>(0);
                builder.AddAttribute(1, nameof(BitBreadcrumb<CustomItem>.Items), GetCustomItems());
                builder.AddAttribute(2, nameof(BitBreadcrumb<CustomItem>.NameSelectors), new BitBreadcrumbNameSelectors<CustomItem>
                {
                    Text = { Name = nameof(CustomItem.Name) },
                    Href = { Name = nameof(CustomItem.Address) },
                });
                builder.CloseComponent();
            });
        });

        Assert.IsTrue(component.Find(".bit-brc").ClassList.Contains("bit-brc-sm"));
    }

    // What depends on the item type - the items, the selectors that read them, the templates that render them and
    // the handler that receives one - and the options a breadcrumb holds are written per breadcrumb, so they have no
    // place on the params object, which is what lets one object fit every breadcrumb whatever it is generic over.
    private static readonly string[] _notCascaded =
    [
        nameof(BitBreadcrumb<BitBreadcrumbItem>.CascadingParameters),
        nameof(BitBreadcrumb<BitBreadcrumbItem>.ChildContent),
        nameof(BitBreadcrumb<BitBreadcrumbItem>.Items),
        nameof(BitBreadcrumb<BitBreadcrumbItem>.ItemTemplate),
        nameof(BitBreadcrumb<BitBreadcrumbItem>.NameSelectors),
        nameof(BitBreadcrumb<BitBreadcrumbItem>.OnItemClick),
        nameof(BitBreadcrumb<BitBreadcrumbItem>.Options),
        nameof(BitBreadcrumb<BitBreadcrumbItem>.OverflowTemplate),
    ];

    [TestMethod]
    public void BitBreadcrumbParamsShouldCarryEveryParameterThatIsNotPerBreadcrumb()
    {
        var baseParameters = typeof(BitComponentBase).GetProperties().Select(p => p.Name).ToHashSet();

        var parameters = typeof(BitBreadcrumb<BitBreadcrumbItem>).GetProperties(BindingFlags.Public | BindingFlags.Instance)
                                                                 .Where(p => p.GetCustomAttribute<ParameterAttribute>() is not null)
                                                                 .Select(p => p.Name)
                                                                 .Where(n => baseParameters.Contains(n) is false && _notCascaded.Contains(n) is false)
                                                                 .ToList();

        Assert.IsTrue(parameters.Count > 0);

        foreach (var name in parameters)
        {
            Assert.IsNotNull(typeof(BitBreadcrumbParams).GetProperty(name), $"BitBreadcrumbParams has no {name}.");
        }
    }

    [TestMethod]
    public void BitBreadcrumbShouldNotBeAffectedByAnEmptyParamsObject()
    {
        var alone = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, GetBreadcrumbItems());
            parameters.Add(p => p.MaxDisplayedItems, (uint)3);
        });

        var cascaded = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, new List<IBitComponentParams> { new BitBreadcrumbParams() });
            parameters.AddChildContent(RenderBreadcrumb(builder =>
            {
                builder.AddAttribute(10, nameof(BitBreadcrumb<BitBreadcrumbItem>.MaxDisplayedItems), (uint)3);
            }));
        }).FindComponent<BitBreadcrumb<BitBreadcrumbItem>>();

        // The ids of the two instances are the only thing that may tell their markup apart.
        var expected = WithoutRenderIds(alone.Markup.Replace(alone.Instance.UniqueId, "{id}"));
        var actual = WithoutRenderIds(cascaded.Markup.Replace(cascaded.Instance.UniqueId, "{id}"));

        Assert.AreEqual(expected, actual);
    }

    [TestMethod]
    public void BitBreadcrumbShouldApplyCascadedClassesAndStyles()
    {
        var component = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, new List<IBitComponentParams>
            {
                new BitBreadcrumbParams
                {
                    MaxDisplayedItems = 3,
                    Classes = new() { Root = "cascaded-root", Item = "cascaded-item", OverflowButton = "cascaded-button", Callout = "cascaded-callout", OverflowItem = "cascaded-overflow-item" },
                    Styles = new() { Root = "margin: 1px;", Item = "color: red;", Callout = "padding: 4px;" },
                }
            });
            parameters.AddChildContent(RenderBreadcrumb());
        });

        var root = component.Find(".bit-brc");

        Assert.IsTrue(root.ClassList.Contains("cascaded-root"));
        StringAssert.Contains(root.GetAttribute("style"), "margin: 1px");
        Assert.IsTrue(component.Find(".bit-brc-itm").ClassList.Contains("cascaded-item"));
        StringAssert.Contains(component.Find(".bit-brc-itm").GetAttribute("style"), "color: red");
        Assert.IsTrue(component.Find(".bit-brc-obt").ClassList.Contains("cascaded-button"));
        Assert.IsTrue(component.Find(".bit-brc-cal").ClassList.Contains("cascaded-callout"));
        StringAssert.Contains(component.Find(".bit-brc-cal").GetAttribute("style"), "padding: 4px");
        Assert.IsTrue(component.Find(".bit-brc-ofi").ClassList.Contains("cascaded-overflow-item"));
    }

    [TestMethod]
    public void BitBreadcrumbShouldApplyCascadedBaseParameters()
    {
        var component = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, new List<IBitComponentParams>
            {
                new BitBreadcrumbParams
                {
                    MaxDisplayedItems = 3,
                    Id = "cascaded-id",
                    Class = "cascaded",
                    Style = "margin: 2px;",
                    Dir = BitDir.Rtl,
                    AriaLabel = "Where you are",
                    Disabled = true,
                }
            });
            parameters.AddChildContent(RenderBreadcrumb());
        });

        var root = component.Find(".bit-brc");

        Assert.AreEqual("cascaded-id", root.Id);
        Assert.IsTrue(root.ClassList.Contains("cascaded"));
        StringAssert.Contains(root.GetAttribute("style"), "margin: 2px");
        Assert.AreEqual("rtl", root.GetAttribute("dir"));
        Assert.AreEqual("Where you are", root.GetAttribute("aria-label"));
        Assert.IsTrue(root.ClassList.Contains("bit-dis"));
        // The direction reaches the menu rendered beside the root, and the disabled state its button.
        Assert.AreEqual("rtl", component.Find(".bit-brc-cal").GetAttribute("dir"));
        Assert.AreEqual("true", component.Find(".bit-brc-obt").GetAttribute("aria-disabled"));
        Assert.AreEqual(0, component.FindAll("a.bit-brc-itm").Count);
    }

    [TestMethod]
    public void BitBreadcrumbShouldApplyCascadedIcons()
    {
        var component = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, new List<IBitComponentParams>
            {
                new BitBreadcrumbParams
                {
                    MaxDisplayedItems = 3,
                    DividerIconName = "Separator",
                    OverflowIconName = "ChevronDown",
                }
            });
            parameters.AddChildContent(RenderBreadcrumb());
        });

        Assert.IsTrue(component.Find(".bit-brc-div").ClassList.Contains("bit-icon--Separator"));
        Assert.IsTrue(component.Find(".bit-brc-obt i").ClassList.Contains("bit-icon--ChevronDown"));

        var infos = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, new List<IBitComponentParams>
            {
                new BitBreadcrumbParams
                {
                    MaxDisplayedItems = 3,
                    DividerIcon = BitIconInfo.Css("fa-solid fa-angle-right"),
                    OverflowIcon = BitIconInfo.Css("fa-solid fa-ellipsis"),
                }
            });
            parameters.AddChildContent(RenderBreadcrumb());
        });

        Assert.IsTrue(infos.Find(".bit-brc-div").ClassList.Contains("fa-angle-right"));
        Assert.IsTrue(infos.Find(".bit-brc-obt i").ClassList.Contains("fa-ellipsis"));
    }

    [TestMethod]
    public void BitBreadcrumbShouldApplyCascadedTemplates()
    {
        var component = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, new List<IBitComponentParams>
            {
                new BitBreadcrumbParams
                {
                    MaxDisplayedItems = 3,
                    DividerText = "/",
                    DividerIconTemplate = builder =>
                    {
                        builder.OpenElement(0, "span");
                        builder.AddAttribute(1, "class", "cascaded-divider");
                        builder.CloseElement();
                    },
                    OverflowIconTemplate = builder =>
                    {
                        builder.OpenElement(0, "span");
                        builder.AddAttribute(1, "class", "cascaded-overflow-icon");
                        builder.CloseElement();
                    },
                }
            });
            parameters.AddChildContent(RenderBreadcrumb());
        });

        // The template outranks the text divider cascaded beside it, exactly as it does on the breadcrumb itself.
        // Every divider - between the shown steps and beside the overflow button - draws the template.
        var dividers = component.FindAll(".bit-brc-dvw");
        Assert.IsTrue(dividers.Count > 1);
        Assert.AreEqual(dividers.Count, component.FindAll(".bit-brc-dvw .cascaded-divider").Count);
        Assert.AreEqual(0, component.FindAll(".bit-brc-dtx").Count);
        Assert.AreEqual(1, component.FindAll(".bit-brc-obt .cascaded-overflow-icon").Count);
        Assert.AreEqual(0, component.FindAll(".bit-brc-obt i").Count);
    }

    [TestMethod]
    public void BitBreadcrumbShouldApplyCascadedExpandOverflow()
    {
        var component = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, new List<IBitComponentParams>
            {
                new BitBreadcrumbParams { MaxDisplayedItems = 2, OverflowIndex = 1, ExpandOverflow = true }
            });
            parameters.AddChildContent(RenderBreadcrumb());
        });

        var breadcrumb = component.FindComponent<BitBreadcrumb<BitBreadcrumbItem>>();
        var button = component.Find(".bit-brc-obt");

        Assert.IsFalse(button.HasAttribute("aria-haspopup"));
        CollectionAssert.AreEqual(new[] { "Folder 1", "Folder 4" }, GetItemTexts(breadcrumb));

        button.Click();

        CollectionAssert.AreEqual(new[] { "Folder 1", "Folder 2", "Folder 3", "Folder 4" }, GetItemTexts(breadcrumb));
        Assert.AreEqual(0, component.FindAll(".bit-brc-obt").Count);
        Assert.AreEqual(0, ToggleCalls());
    }

    [TestMethod]
    public void BitBreadcrumbShouldApplyCascadedSelectedItemAsTextAndIconPlacement()
    {
        var items = new List<BitBreadcrumbItem>
        {
            new() { Text = "Folder 1", Href = "/folder-1", IconName = "Home" },
            new() { Text = "Folder 2", Href = "/folder-2", IconName = "Folder", IsSelected = true }
        };

        var component = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, new List<IBitComponentParams>
            {
                new BitBreadcrumbParams { SelectedItemAsText = true, IconPlacement = BitPlacement.End }
            });
            parameters.AddChildContent(builder =>
            {
                builder.OpenComponent<BitBreadcrumb<BitBreadcrumbItem>>(0);
                builder.AddAttribute(1, nameof(BitBreadcrumb<BitBreadcrumbItem>.Items), items);
                builder.CloseComponent();
            });
        });

        Assert.AreEqual(1, component.FindAll("a.bit-brc-itm").Count);

        var current = component.Find(".bit-brc-nii");

        Assert.AreEqual("SPAN", current.TagName);
        Assert.AreEqual("page", current.GetAttribute("aria-current"));
        Assert.IsTrue(current.ClassList.Contains("bit-brc-eni"));
        Assert.IsTrue(component.Find("a.bit-brc-itm").ClassList.Contains("bit-brc-eni"));
    }

    [TestMethod]
    public void BitBreadcrumbShouldApplyCascadedStructuredDataAndMaxItemWidth()
    {
        var component = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, new List<IBitComponentParams>
            {
                new BitBreadcrumbParams { MaxDisplayedItems = 3, StructuredData = true, MaxItemWidth = "8rem" }
            });
            parameters.AddChildContent(RenderBreadcrumb());
        });

        using var json = JsonDocument.Parse(component.Find("script[type='application/ld+json']").TextContent);

        Assert.AreEqual(4, json.RootElement.GetProperty("itemListElement").GetArrayLength());

        // The width is written on the root and on the menu, and the text of a step that may be cut off by it
        // becomes the tooltip of that step.
        StringAssert.Contains(component.Find(".bit-brc").GetAttribute("style"), "--bit-brc-itm-max-width:8rem");
        StringAssert.Contains(component.Find(".bit-brc-cal").GetAttribute("style"), "--bit-brc-itm-max-width:8rem");
        Assert.AreEqual("Folder 2", component.Find(".bit-brc-icn .bit-brc-itm").GetAttribute("title"));
    }

    [TestMethod]
    public void BitBreadcrumbShouldApplyCascadedScrollable()
    {
        var component = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, new List<IBitComponentParams> { new BitBreadcrumbParams { Scrollable = true } });
            parameters.AddChildContent(RenderBreadcrumb());
        });

        Assert.IsTrue(component.Find(".bit-brc").ClassList.Contains("bit-brc-scr"));
        // A trail that scrolls opens on its end, the cascade having told it to before its first render.
        Assert.AreEqual(1, ScrollToEndCalls());
    }

    [TestMethod]
    public void BitBreadcrumbShouldApplyCascadedAutoCollapse()
    {
        var handler = Context.JSInterop.Setup<JsonElement>("BitBlazorUI.Utils.getOverflowMetrics", _ => true);
        handler.SetResult(Json(new BitOverflowMetrics { Available = 150, Content = 460, Widths = [100, 20, 100, 20, 100, 20, 100] }));

        var component = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, new List<IBitComponentParams> { new BitBreadcrumbParams { AutoCollapse = true } });
            parameters.AddChildContent(RenderBreadcrumb());
        });

        var breadcrumb = component.FindComponent<BitBreadcrumb<BitBreadcrumbItem>>();

        // The measurements run, and the trail shrinks down to the single item it may not drop.
        component.WaitForAssertion(() => Assert.AreEqual(1, GetItemTexts(breadcrumb).Length));
        Assert.AreEqual(1, component.FindAll(".bit-brc-obt").Count);
        Assert.AreEqual(1, Context.JSInterop.Invocations.Count(i => i.Identifier == "BitBlazorUI.Observers.registerResize"));
    }

    [TestMethod]
    public void BitBreadcrumbShouldApplyCascadedAutoReorderOptions()
    {
        var component = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, new List<IBitComponentParams> { new BitBreadcrumbParams { AutoReorderOptions = true } });
            parameters.AddChildContent(builder =>
            {
                builder.OpenComponent<BitBreadcrumb<BitBreadcrumbOption>>(0);
                builder.AddAttribute(1, nameof(BitBreadcrumb<BitBreadcrumbOption>.ChildContent), (RenderFragment)(options =>
                {
                    options.OpenComponent<BitBreadcrumbOption>(0);
                    options.AddAttribute(1, nameof(BitBreadcrumbOption.Text), "First");
                    options.CloseComponent();
                    options.OpenComponent<BitBreadcrumbOption>(2);
                    options.AddAttribute(3, nameof(BitBreadcrumbOption.Text), "Last");
                    options.CloseComponent();
                }));
                builder.CloseComponent();
            });
        });

        // The registration of the options reads their order once, whatever the flag says.
        component.WaitForAssertion(() => Assert.AreEqual(1, OrderReads()));

        // With the flag on, every later render of the breadcrumb reads the order of the options again.
        component.Render();

        component.WaitForAssertion(() => Assert.AreEqual(2, OrderReads()));

        int OrderReads() => Context.JSInterop.Invocations.Count(i => i.Identifier == "BitBlazorUI.Utils.getChildrenAttributes");
    }

    [TestMethod]
    public void BitBreadcrumbShouldApplyCascadedNewTabHint()
    {
        List<BitBreadcrumbItem> items =
        [
            new() { Text = "Folder 1", Href = "/folder-1", Target = "_blank" },
            new() { Text = "Folder 2", Href = "/folder-2", IsSelected = true }
        ];

        var reworded = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, new List<IBitComponentParams> { new BitBreadcrumbParams { NewTabHint = "(new window)" } });
            parameters.AddChildContent<BitBreadcrumb<BitBreadcrumbItem>>(breadcrumb => breadcrumb.Add(p => p.Items, items));
        });

        Assert.AreEqual("(new window)", reworded.Find("a.bit-brc-itm .bit-brc-vhd").TextContent);

        // An empty hint is a value of its own - the one that takes the announcement off - so the cascade carries it.
        var emptied = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, new List<IBitComponentParams> { new BitBreadcrumbParams { NewTabHint = string.Empty } });
            parameters.AddChildContent<BitBreadcrumb<BitBreadcrumbItem>>(breadcrumb => breadcrumb.Add(p => p.Items, items));
        });

        Assert.IsNull(emptied.Find("a.bit-brc-itm").QuerySelector(".bit-brc-vhd"));
    }

    [TestMethod]
    public void BitBreadcrumbShouldKeepAnExplicitFalseOverACascadedTrue()
    {
        var component = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, new List<IBitComponentParams>
            {
                new BitBreadcrumbParams { Wrap = true, SelectedItemAsText = true, Scrollable = true }
            });
            parameters.AddChildContent(RenderBreadcrumb(builder =>
            {
                builder.AddAttribute(10, nameof(BitBreadcrumb<BitBreadcrumbItem>.Wrap), false);
                builder.AddAttribute(11, nameof(BitBreadcrumb<BitBreadcrumbItem>.SelectedItemAsText), false);
            }));
        });

        var root = component.Find(".bit-brc");

        // A false the breadcrumb wrote for itself is a choice, not an absence the cascade may fill in.
        Assert.IsFalse(root.ClassList.Contains("bit-brc-wrp"));
        Assert.AreEqual(4, component.FindAll("a.bit-brc-itm").Count);
        // What it left unset still comes from the cascade.
        Assert.IsTrue(root.ClassList.Contains("bit-brc-scr"));
    }

    [TestMethod,
      DataRow("custom-id")
    ]
    public void BitBreadcrumbShouldTakeCustomId(string id)
    {
        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, GetBreadcrumbItems());
            parameters.Add(p => p.MaxDisplayedItems, (uint)3);
            parameters.Add(p => p.Id, id);
        });

        Assert.AreEqual(id, component.Find(".bit-brc").Id);
        // The parts the scripts find by id keep ids of the component's own.
        Assert.AreNotEqual(id, component.Find(".bit-brc-cal").Id);
        Assert.AreNotEqual(id, component.Find(".bit-brc-obt").Id);
        Assert.AreNotEqual(id, component.Find(".bit-brc-ovl").Id);
    }

    [TestMethod]
    public void BitBreadcrumbShouldSplatTheHtmlAttributesOnTheNav()
    {
        var component = Context.Render(builder =>
        {
            builder.OpenComponent<BitBreadcrumb<BitBreadcrumbItem>>(0);
            builder.AddAttribute(1, nameof(BitBreadcrumb<BitBreadcrumbItem>.Items), GetBreadcrumbItems());
            builder.AddAttribute(2, nameof(BitBreadcrumb<BitBreadcrumbItem>.MaxDisplayedItems), (uint)3);
            builder.AddAttribute(3, "data-test", "written");
            builder.AddAttribute(4, "title", "The trail");
            builder.CloseComponent();
        });

        var root = component.Find(".bit-brc");

        Assert.AreEqual("written", root.GetAttribute("data-test"));
        Assert.AreEqual("The trail", root.GetAttribute("title"));
        // The attributes land on the landmark alone, never on the menu rendered beside it.
        Assert.IsFalse(component.Find(".bit-brc-cal").HasAttribute("data-test"));
    }

    [TestMethod]
    public void BitBreadcrumbShouldRenderAnEmptyTrailForNullItems()
    {
        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, (IList<BitBreadcrumbItem>)null!);
        });

        Assert.AreEqual(0, component.FindAll(".bit-brc-icn > li").Count);
        Assert.AreEqual(0, component.FindAll(".bit-brc-obt").Count);
    }

    [TestMethod]
    public void BitBreadcrumbShouldPlaceTheIconsWhereTheComponentSaysUnlessAnItemSaysOtherwise()
    {
        var items = new List<BitBreadcrumbItem>
        {
            new() { Text = "Folder 1", Href = "/folder-1", IconName = "Home" },
            new() { Text = "Folder 2", Href = "/folder-2", IconName = "Folder", IconPlacement = BitPlacement.Start },
            new() { Text = "Folder 3", Href = "/folder-3", IconName = "Folder" },
            new() { Text = "Folder 4", IconName = "Folder", IsSelected = true }
        };

        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, items);
            parameters.Add(p => p.MaxDisplayedItems, (uint)2);
            parameters.Add(p => p.OverflowIndex, (uint)1);
            parameters.Add(p => p.IconPlacement, BitPlacement.End);
        });

        // Folder 1 and Folder 4 are in the trail, Folder 2 and Folder 3 in the menu.
        Assert.IsTrue(component.FindAll(".bit-brc-icn .bit-brc-itm, .bit-brc-icn .bit-brc-nii").All(i => i.ClassList.Contains("bit-brc-eni")));

        var overflow = component.FindAll(".bit-brc-scn .bit-brc-ofi");

        // An item that sets its own placement keeps it, in the menu as in the trail.
        Assert.IsFalse(overflow[0].ClassList.Contains("bit-brc-eni"));
        Assert.IsTrue(overflow[1].ClassList.Contains("bit-brc-eni"));
    }

    [TestMethod]
    public void BitBreadcrumbShouldTakeTheClassesAndStylesOfTheRemainingParts()
    {
        var items = new List<BitBreadcrumbItem>
        {
            new() { Text = "Folder 1", Href = "/folder-1", IconName = "Home" },
            new() { Text = "Folder 2", Href = "/folder-2", IconName = "Folder", IsSelected = true },
            new() { Text = "Folder 3", Href = "/folder-3", IconName = "Folder" }
        };

        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, items);
            parameters.Add(p => p.MaxDisplayedItems, (uint)2);
            parameters.Add(p => p.OverflowIndex, (uint)1);
            parameters.Add(p => p.Classes, new BitBreadcrumbClassStyles
            {
                Overlay = "custom-overlay",
                OverflowButtonIcon = "custom-overflow-button-icon",
                ItemIcon = "custom-item-icon",
                ItemText = "custom-item-text",
                DividerIcon = "custom-divider-icon",
                CalloutContainer = "custom-callout-container",
                OverflowItemWrapper = "custom-overflow-wrapper",
                OverflowItemIcon = "custom-overflow-icon",
                OverflowItemText = "custom-overflow-text",
                OverflowSelectedItem = "custom-overflow-selected",
            });
            parameters.Add(p => p.Styles, new BitBreadcrumbClassStyles
            {
                Overlay = "opacity:0.5",
                OverflowButtonIcon = "color:red",
                ItemIcon = "color:green",
                ItemText = "color:blue",
                DividerIcon = "color:gray",
                CalloutContainer = "padding:1px",
                OverflowItemWrapper = "padding:2px",
                OverflowItemIcon = "color:purple",
                OverflowItemText = "color:orange",
                OverflowSelectedItem = "font-style:italic",
            });
        });

        var overlay = component.Find(".bit-brc-ovl");
        Assert.IsTrue(overlay.ClassList.Contains("custom-overlay"));
        StringAssert.Contains(overlay.GetAttribute("style"), "opacity:0.5");

        var overflowButtonIcon = component.Find(".bit-brc-obt i");
        Assert.IsTrue(overflowButtonIcon.ClassList.Contains("custom-overflow-button-icon"));
        Assert.AreEqual("color:red", overflowButtonIcon.GetAttribute("style"));

        var itemIcon = component.Find(".bit-brc-icn .bit-brc-itm i");
        Assert.IsTrue(itemIcon.ClassList.Contains("custom-item-icon"));
        Assert.AreEqual("color:green", itemIcon.GetAttribute("style"));

        var itemText = component.Find(".bit-brc-icn .bit-brc-itx");
        Assert.IsTrue(itemText.ClassList.Contains("custom-item-text"));
        Assert.AreEqual("color:blue", itemText.GetAttribute("style"));

        var dividerIcon = component.Find(".bit-brc-div");
        Assert.IsTrue(dividerIcon.ClassList.Contains("custom-divider-icon"));
        Assert.AreEqual("color:gray", dividerIcon.GetAttribute("style"));

        var container = component.Find(".bit-brc-scn");
        Assert.IsTrue(container.ClassList.Contains("custom-callout-container"));
        Assert.AreEqual("padding:1px", container.GetAttribute("style"));

        var wrapper = component.Find(".bit-brc-scn > li");
        Assert.IsTrue(wrapper.ClassList.Contains("custom-overflow-wrapper"));
        Assert.AreEqual("padding:2px", wrapper.GetAttribute("style"));

        var overflowIcon = component.Find(".bit-brc-ofi i");
        Assert.IsTrue(overflowIcon.ClassList.Contains("custom-overflow-icon"));
        Assert.AreEqual("color:purple", overflowIcon.GetAttribute("style"));

        var overflowText = component.Find(".bit-brc-ofi .bit-brc-itx");
        Assert.IsTrue(overflowText.ClassList.Contains("custom-overflow-text"));
        Assert.AreEqual("color:orange", overflowText.GetAttribute("style"));

        // The one collapsed step is the current page, so the menu row of it carries the selected look.
        var overflowSelected = component.Find(".bit-brc-ofi");
        Assert.IsTrue(overflowSelected.ClassList.Contains("bit-brc-sel"));
        Assert.IsTrue(overflowSelected.ClassList.Contains("custom-overflow-selected"));
        StringAssert.Contains(overflowSelected.GetAttribute("style"), "font-style:italic");
    }

    [TestMethod]
    public void BitBreadcrumbShouldMarkEveryStepUnavailableWhenTheComponentIsDisabled()
    {
        var clicked = 0;
        var items = new List<BitBreadcrumbItem>
        {
            new() { Text = "Folder 1", Href = "/folder-1" },
            new() { Text = "Folder 2", OnClick = _ => clicked++ },
            new() { Text = "Folder 3" },
            new() { Text = "Folder 4", Href = "/folder-4", IsSelected = true }
        };

        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, items);
            parameters.Add(p => p.MaxDisplayedItems, (uint)3);
            parameters.Add(p => p.OverflowIndex, (uint)1);
            parameters.Add(p => p.Disabled, true);
        });

        // The links keep their role and lose their address, the text-only step (a step is only text without a
        // handler of its own or of the breadcrumb's) says it is unavailable, and the current page is still the
        // current page.
        var links = component.FindAll(".bit-brc-icn a.bit-brc-nii");

        Assert.AreEqual(2, links.Count);
        Assert.IsTrue(links.All(l => l.GetAttribute("role") == "link" && l.GetAttribute("aria-disabled") == "true" && l.HasAttribute("href") is false));
        Assert.AreEqual("page", links[1].GetAttribute("aria-current"));
        Assert.AreEqual("true", component.Find(".bit-brc-icn span.bit-brc-nii").GetAttribute("aria-disabled"));
        Assert.AreEqual(0, component.FindAll(".bit-brc-icn a.bit-brc-itm, .bit-brc-icn button.bit-brc-itm").Count);

        // The overflow button is a native control, so it is disabled natively and through aria-disabled alike.
        var button = component.Find(".bit-brc-obt");

        Assert.IsTrue(button.HasAttribute("disabled"));
        Assert.AreEqual("true", button.GetAttribute("aria-disabled"));

        // The collapsed step is the one with the click handler, a menu item that is out of the tab order as well.
        var row = component.Find(".bit-brc-scn button.bit-brc-ofi");

        Assert.IsTrue(row.HasAttribute("disabled"));
        Assert.AreEqual("true", row.GetAttribute("aria-disabled"));
        Assert.AreEqual("-1", row.GetAttribute("tabindex"));
        Assert.IsTrue(row.ClassList.Contains("bit-brc-dis"));

        // A click a script still delivers runs none of the handlers.
        row.Click();
        button.Click();

        Assert.AreEqual(0, clicked);
        Assert.AreEqual(0, ToggleCalls());
    }

    [TestMethod]
    public void BitBreadcrumbOverflowButtonShouldAnswerEscapeOnlyWhileItsMenuIsOpen()
    {
        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, GetBreadcrumbItems());
            parameters.Add(p => p.MaxDisplayedItems, (uint)3);
        });

        // A closed menu has nothing to answer, so the key is left to whatever surface is around the breadcrumb.
        component.Find(".bit-brc-obt").KeyDown(Key.Escape);

        Assert.AreEqual(0, ToggleCalls());
        Assert.AreEqual("false", component.Find(".bit-brc-obt").GetAttribute("aria-expanded"));

        component.Find(".bit-brc-obt").Click();

        Assert.AreEqual(1, ToggleCalls());
        Assert.AreEqual("true", component.Find(".bit-brc-obt").GetAttribute("aria-expanded"));

        // Escape is answered on the button the menu belongs to, which is where the focus is after a click opened it.
        component.Find(".bit-brc-obt").KeyDown(Key.Escape);

        Assert.AreEqual(2, ToggleCalls());
        Assert.AreEqual("false", component.Find(".bit-brc-obt").GetAttribute("aria-expanded"));

        // The menu is a popup opened through Callouts, which the surfaces ask about on their own, so the key is
        // never claimed in the markup.
        Assert.AreEqual(0, component.FindAll("[data-bit-esc]").Count);
    }

    [TestMethod]
    public void BitBreadcrumbShouldCloseTheMenuAndHandTheFocusBackToTheButtonOnTab()
    {
        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, GetBreadcrumbItems());
            parameters.Add(p => p.MaxDisplayedItems, (uint)3);
        });

        component.Find(".bit-brc-obt").Click();

        var focusCallsBefore = FocusCalls();

        component.Find(".bit-brc-cal").KeyDown(Key.Tab);

        Assert.AreEqual("false", component.Find(".bit-brc-obt").GetAttribute("aria-expanded"));
        // The focus goes back onto the button, so that the Tab the script stopped moves on from there next time.
        Assert.AreEqual(1, FocusCalls() - focusCallsBefore);
        Assert.AreEqual(false, Context.JSInterop.Invocations.Last(i => i.Identifier == "Blazor._internal.domWrapper.focus").Arguments[1]);
    }

    [TestMethod]
    public void BitBreadcrumbShouldKeepTheNavigationKeysOfTheMenuFromScrollingThePage()
    {
        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, GetBreadcrumbItems());
        });

        // Nothing to register while the whole trail fits: there is no menu and no button.
        Assert.AreEqual(0, PreventKeysRegistrations().Count);

        component.Render(parameters => parameters.Add(p => p.MaxDisplayedItems, (uint)3));

        var registrations = PreventKeysRegistrations();

        // The menu stops its navigation keys, the button the two arrows that open it.
        Assert.AreEqual(2, registrations.Count);
        CollectionAssert.AreEqual(new[] { "ArrowUp", "ArrowDown", "Home", "End", "Tab" }, (string[])registrations[0].Arguments[1]!);
        CollectionAssert.AreEqual(new[] { "ArrowUp", "ArrowDown" }, (string[])registrations[1].Arguments[1]!);

        // A render that keeps the menu registers nothing again.
        component.Render(parameters => parameters.Add(p => p.Class, "custom"));

        Assert.AreEqual(2, PreventKeysRegistrations().Count);

        // The registration follows the lifetime of the button: gone with it, back with it.
        component.Render(parameters => parameters.Add(p => p.MaxDisplayedItems, (uint)0));

        Assert.AreEqual(2, PreventKeysRegistrations().Count);

        component.Render(parameters => parameters.Add(p => p.MaxDisplayedItems, (uint)3));

        Assert.AreEqual(4, PreventKeysRegistrations().Count);

        List<JSRuntimeInvocation> PreventKeysRegistrations() =>
            Context.JSInterop.Invocations.Where(i => i.Identifier == "BitBlazorUI.Utils.registerPreventKeys").ToList();
    }

    [TestMethod,
      DataRow(BitDir.Rtl, true),
      DataRow(BitDir.Ltr, false),
      DataRow(null, null)
    ]
    public void BitBreadcrumbShouldHandTheDirectionItWasGivenToTheCallout(BitDir? dir, bool? isRtl)
    {
        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, GetBreadcrumbItems());
            parameters.Add(p => p.MaxDisplayedItems, (uint)3);
            parameters.Add(p => p.Dir, dir);
        });

        component.Find(".bit-brc-obt").Click();

        // A named direction is handed over as it is; one that is not named (unset or Auto) is left for the script
        // to read off the element, rather than assumed to be left to right.
        var toggle = Context.JSInterop.Invocations.Single(i => i.Identifier == "BitBlazorUI.Callouts.toggle");

        Assert.AreEqual(isRtl, (bool?)toggle.Arguments[9]);
        Assert.AreEqual(component.Find(".bit-brc-obt").Id, toggle.Arguments[1]);
        Assert.AreEqual(component.Find(".bit-brc-cal").Id, toggle.Arguments[3]);
        Assert.AreEqual(component.Find(".bit-brc-ovl").Id, toggle.Arguments[5]);
        Assert.AreEqual(true, toggle.Arguments[6]);
    }

    [TestMethod]
    public async Task BitBreadcrumbShouldReleaseWhatItRegisteredOnTheJsSideWhenItIsDisposed()
    {
        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, GetBreadcrumbItems());
            parameters.Add(p => p.MaxDisplayedItems, (uint)3);
            parameters.Add(p => p.AutoCollapse, true);
        });

        var calloutId = component.Find(".bit-brc-cal").Id;
        var rootId = component.Find(".bit-brc").Id;

        component.WaitForAssertion(() => Assert.AreEqual(1, Context.JSInterop.Invocations.Count(i => i.Identifier == "BitBlazorUI.Observers.registerResize")));

        await component.Instance.DisposeAsync();

        // The callout lives at the end of the body while it is open and the resize observer watches the root, both
        // keyed by their ids, so a breadcrumb that goes away without unwinding them leaves both behind.
        Assert.AreEqual(1, Context.JSInterop.Invocations.Count(i => i.Identifier == "BitBlazorUI.Callouts.clear" && (string)i.Arguments[0]! == calloutId));
        Assert.AreEqual(1, Context.JSInterop.Invocations.Count(i => i.Identifier == "BitBlazorUI.Observers.unregisterResize" && (string)i.Arguments[0]! == rootId));

        // Disposing it again is harmless.
        await component.Instance.DisposeAsync();

        Assert.AreEqual(1, Context.JSInterop.Invocations.Count(i => i.Identifier == "BitBlazorUI.Callouts.clear"));
    }

    [TestMethod]
    public void BitBreadcrumbShouldNameAStepByItsAriaLabelInTheStructuredDataWhenItHasNoText()
    {
        var items = new List<BitBreadcrumbItem>
        {
            new() { IconName = "Home", AriaLabel = "Home", Href = "/" },
            new() { Text = "Folder 2", IsSelected = true }
        };

        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, items);
            parameters.Add(p => p.StructuredData, true);
        });

        using var json = JsonDocument.Parse(component.Find("script[type='application/ld+json']").TextContent);

        var elements = json.RootElement.GetProperty("itemListElement").EnumerateArray().ToList();

        // An icon-only step is named the way assistive technologies name it.
        Assert.AreEqual(2, elements.Count);
        Assert.AreEqual("Home", elements[0].GetProperty("name").GetString());
        Assert.IsTrue(elements[0].GetProperty("item").GetString()!.EndsWith("/"));
    }

    private static RenderFragment RenderBreadcrumb(Action<RenderTreeBuilder>? extraAttributes = null) => builder =>
    {
        builder.OpenComponent<BitBreadcrumb<BitBreadcrumbItem>>(0);
        builder.AddAttribute(1, nameof(BitBreadcrumb<BitBreadcrumbItem>.Items), GetBreadcrumbItems());
        extraAttributes?.Invoke(builder);
        builder.CloseComponent();
    };

    private static string[] GetItemTexts(IRenderedComponent<BitBreadcrumb<BitBreadcrumbItem>> component)
    {
        return component.FindAll(".bit-brc-icn .bit-brc-itm, .bit-brc-icn .bit-brc-nii")
                        .Select(e => e.TextContent.Trim()).ToArray();
    }

    private static List<BitBreadcrumbItem> GetBreadcrumbItems(bool withHref = true)
    {
        return
        [
            new() { Text = "Folder 1", Href = withHref ? "/components/breadcrumb" : null },
            new() { Text = "Folder 2", Href = withHref ? "/components/breadcrumb" : null },
            new() { Text = "Folder 3", Href = withHref ? "/components/breadcrumb" : null },
            new() { Text = "Folder 4", Href = withHref ? "/components/breadcrumb" : null, IsSelected = true }
        ];
    }

    private static List<CustomItem> GetCustomItems()
    {
        return
        [
            new() { Name = "Custom 1", Address = "/custom-1", Tooltip = "The first one", Window = "_blank" },
            new() { Name = "Custom 2", Address = "/custom-2", IsCurrent = true },
            new() { Name = "Custom 3", Address = "/custom-3", Active = false }
        ];
    }

    private class CustomItem
    {
        public string? Name { get; set; }
        public string? Address { get; set; }
        public string? Tooltip { get; set; }
        public string? Window { get; set; }
        public bool IsCurrent { get; set; }
        public bool Active { get; set; } = true;
        public string? Id { get; set; }
        public string? Label { get; set; }
        public string? Look { get; set; }
        public string? Paint { get; set; }
        public string? Glyph { get; set; }
        public BitIconInfo? GlyphInfo { get; set; }
        public bool? IconLast { get; set; }
        public RenderFragment<CustomItem>? Fragment { get; set; }
        public RenderFragment<CustomItem>? OverflowFragment { get; set; }
    }

    private int ScrollToEndCalls()
    {
        return Context.JSInterop.Invocations.Count(i => i.Identifier == "BitBlazorUI.Utils.scrollToEnd");
    }

    private int ToggleCalls()
    {
        return Context.JSInterop.Invocations.Count(i => i.Identifier == "BitBlazorUI.Callouts.toggle");
    }

    private int FocusCalls()
    {
        return Context.JSInterop.Invocations.Count(i => i.Identifier == "Blazor._internal.domWrapper.focus");
    }

    // bUnit writes every element reference and event handler as a blazor:* attribute holding an id numbered per
    // render, so two renders of the very same markup only compare equal without them.
    private static string WithoutRenderIds(string markup) => Regex.Replace(markup, @"\s+blazor:[^=\s>]+=""[^""]*""", string.Empty);
}
