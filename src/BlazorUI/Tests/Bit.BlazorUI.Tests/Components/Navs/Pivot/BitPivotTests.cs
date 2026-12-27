using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Text.Json;
using AngleSharp.Dom;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.JSInterop;
using static Bit.BlazorUI.Tests.JsJson;

namespace Bit.BlazorUI.Tests.Components.Navs.Pivot;

[TestClass]
public class BitPivotTests : BunitTestContext
{
    [TestInitialize]
    public void SetupJsInteropMode()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [TestMethod,
         DataRow(BitPivotHeaderType.Link, BitSize.Large, BitPivotOverflowBehavior.None),
         DataRow(BitPivotHeaderType.Tab, BitSize.Medium, BitPivotOverflowBehavior.Scroll),
         DataRow(BitPivotHeaderType.Tab, BitSize.Small, BitPivotOverflowBehavior.Menu),
         DataRow(BitPivotHeaderType.Link, BitSize.Small, BitPivotOverflowBehavior.Slide),
         DataRow(BitPivotHeaderType.Outline, BitSize.Large, BitPivotOverflowBehavior.Wrap)
     ]
    public void BitPivotShouldRespectParameterRelatedCssClasses(BitPivotHeaderType headerType, BitSize size, BitPivotOverflowBehavior overflowBehavior)
    {
        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.Size, size);
            parameters.Add(p => p.HeaderType, headerType);
            parameters.Add(p => p.OverflowBehavior, overflowBehavior);
        });

        var sizeClass = $"bit-pvt-{size switch { BitSize.Small => "sm", BitSize.Medium => "md", BitSize.Large => "lg", _ => "md" }}";
        var headerTypeClass = $"bit-pvt-{headerType switch { BitPivotHeaderType.Link => "lnk", BitPivotHeaderType.Tab => "tab", BitPivotHeaderType.Outline => "oln", _ => "lnk" }}";
        var overflowBehaviorClass = $"bit-pvt-{overflowBehavior switch { BitPivotOverflowBehavior.Menu => "mnu", BitPivotOverflowBehavior.Scroll => "scr", BitPivotOverflowBehavior.Slide => "sld", BitPivotOverflowBehavior.Wrap => "wrp", BitPivotOverflowBehavior.None => "non", _ => "non" }}";

        var bitPivot = component.Find(".bit-pvt");

        Assert.IsTrue(bitPivot.ClassList.Contains(sizeClass));
        Assert.IsTrue(bitPivot.ClassList.Contains(headerTypeClass));
        Assert.IsTrue(bitPivot.ClassList.Contains(overflowBehaviorClass));
    }

    [TestMethod,
         DataRow(BitPlacement.Top),
         DataRow(BitPlacement.Bottom),
         DataRow(BitPlacement.Start),
         DataRow(BitPlacement.End)
    ]
    public void BitPivotShouldRespectPosition(BitPlacement position)
    {
        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.Placement, position);
        });

        var positionClass = position switch
        {
            BitPlacement.Top => "bit-pvt-top",
            BitPlacement.Bottom => "bit-pvt-btm",
            BitPlacement.Start => "bit-pvt-sta",
            BitPlacement.End => "bit-pvt-end",
            _ => string.Empty
        };

        var bitPivot = component.Find(".bit-pvt");

        Assert.IsTrue(bitPivot.ClassList.Contains(positionClass));
    }

    [TestMethod,
         DataRow(BitColor.Primary, "bit-pvt-pri"),
         DataRow(BitColor.Secondary, "bit-pvt-sec"),
         DataRow(BitColor.Tertiary, "bit-pvt-ter"),
         DataRow(BitColor.Info, "bit-pvt-inf"),
         DataRow(BitColor.Success, "bit-pvt-suc"),
         DataRow(BitColor.Warning, "bit-pvt-wrn"),
         DataRow(BitColor.SevereWarning, "bit-pvt-swr"),
         DataRow(BitColor.Error, "bit-pvt-err"),
         DataRow(BitColor.PrimaryBackground, "bit-pvt-pbg"),
         DataRow(BitColor.SecondaryBackground, "bit-pvt-sbg"),
         DataRow(BitColor.TertiaryBackground, "bit-pvt-tbg"),
         DataRow(BitColor.PrimaryForeground, "bit-pvt-pfg"),
         DataRow(BitColor.SecondaryForeground, "bit-pvt-sfg"),
         DataRow(BitColor.TertiaryForeground, "bit-pvt-tfg"),
         DataRow(BitColor.PrimaryBorder, "bit-pvt-pbr"),
         DataRow(BitColor.SecondaryBorder, "bit-pvt-sbr"),
         DataRow(BitColor.TertiaryBorder, "bit-pvt-tbr")
    ]
    public void BitPivotShouldRespectColor(BitColor color, string expectedClass)
    {
        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.Color, color);
        });

        Assert.IsTrue(component.Find(".bit-pvt").ClassList.Contains(expectedClass));
    }

    [TestMethod]
    public void BitPivotShouldPublishNoColorOrSizeWhileTheyAreUnset()
    {
        var component = RenderComponent<BitPivot>();

        // An unset Color or Size publishes nothing, so the public --bit-Pivot-* variables restyle the default while
        // an explicit value - which does publish its class - wins over them.
        var root = component.Find(".bit-pvt");
        var published = new[]
        {
            "bit-pvt-pri", "bit-pvt-sec", "bit-pvt-ter", "bit-pvt-inf", "bit-pvt-suc", "bit-pvt-wrn", "bit-pvt-swr", "bit-pvt-err",
            "bit-pvt-pbg", "bit-pvt-sbg", "bit-pvt-tbg", "bit-pvt-pfg", "bit-pvt-sfg", "bit-pvt-tfg", "bit-pvt-pbr", "bit-pvt-sbr", "bit-pvt-tbr",
            "bit-pvt-sm", "bit-pvt-md", "bit-pvt-lg",
        };

        foreach (var cssClass in published)
        {
            Assert.IsFalse(root.ClassList.Contains(cssClass), $"An unset parameter published {cssClass}.");
        }
    }

    [TestMethod]
    public void BitPivotShouldRespectFullWidthAndStackedAndDismissible()
    {
        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.FullWidth, true);
            parameters.Add(p => p.Stacked, true);
            parameters.Add(p => p.Dismissible, true);
        });

        var bitPivot = component.Find(".bit-pvt");

        Assert.IsTrue(bitPivot.ClassList.Contains("bit-pvt-fwd"));
        Assert.IsTrue(bitPivot.ClassList.Contains("bit-pvt-stk"));
        Assert.IsTrue(bitPivot.ClassList.Contains("bit-pvt-dsm"));
    }

    [TestMethod,
         DataRow(BitAlignment.Start, "flex-start"),
         DataRow(BitAlignment.Center, "center"),
         DataRow(BitAlignment.End, "flex-end"),
         DataRow(BitAlignment.SpaceBetween, "space-between"),
         DataRow(BitAlignment.SpaceAround, "space-around"),
         DataRow(BitAlignment.SpaceEvenly, "space-evenly"),
    ]
    public void BitPivotShouldRespectAlignment(BitAlignment alignment, string expectedValue)
    {
        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.Alignment, alignment);
        });

        var style = component.Find(".bit-pvt").GetAttribute("style")!;

        Assert.IsTrue(style.Contains($"--bit-pvt-hal:{expectedValue}"));
        Assert.IsFalse(style.Contains("--bit-pvt-hai"));
    }

    [TestMethod,
         DataRow(BitAlignment.Baseline, "baseline"),
         DataRow(BitAlignment.Stretch, "stretch")
    ]
    public void BitPivotShouldAlignTheTabsAcrossTheHeaderForBaselineAndStretch(BitAlignment alignment, string expectedValue)
    {
        // justify-content has no baseline and lays a stretch out as flex-start, so the two keep the tabs at the start
        // of the header and align them across it instead.
        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.Alignment, alignment);
        });

        var style = component.Find(".bit-pvt").GetAttribute("style")!;

        Assert.IsTrue(style.Contains("--bit-pvt-hal:flex-start"));
        Assert.IsTrue(style.Contains($"--bit-pvt-hai:{expectedValue}"));
    }



    [TestMethod]
    public void BitPivotShouldFollowTheAriaTabsPattern()
    {
        var component = RenderPivot(3);

        // The tablist is the header, not the root: a role in between would break the association
        // between the tabs and the panel they control.
        var tablist = component.Find(".bit-pvt-hct");
        Assert.AreEqual("tablist", tablist.GetAttribute("role"));
        Assert.AreEqual("horizontal", tablist.GetAttribute("aria-orientation"));
        Assert.IsNull(component.Find(".bit-pvt").GetAttribute("role"));

        var tabs = component.FindAll("[role=tab]");
        Assert.AreEqual(3, tabs.Count);
        Assert.AreEqual("true", tabs[0].GetAttribute("aria-selected"));
        Assert.AreEqual("false", tabs[1].GetAttribute("aria-selected"));

        var panel = component.Find("[role=tabpanel]");
        Assert.AreEqual("0", panel.GetAttribute("tabindex"));
        Assert.AreEqual(tabs[0].Id, panel.GetAttribute("aria-labelledby"));
        Assert.AreEqual(panel.Id, tabs[0].GetAttribute("aria-controls"));

        // Only the selected tab has a panel to point at while the others are not rendered at all.
        Assert.IsNull(tabs[1].GetAttribute("aria-controls"));
    }

    [TestMethod]
    public void BitPivotShouldReportAVerticalOrientationForAVerticalPosition()
    {
        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.Placement, BitPlacement.Start);
        });

        Assert.AreEqual("vertical", component.Find(".bit-pvt-hct").GetAttribute("aria-orientation"));
    }

    [TestMethod]
    public void BitPivotShouldPutItsAriaLabelOnTheTablist()
    {
        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.AriaLabel, "Workspace sections");
        });

        Assert.AreEqual("Workspace sections", component.Find(".bit-pvt-hct").GetAttribute("aria-label"));
    }

    [TestMethod]
    public void BitPivotShouldPutItsAriaLabelledByOnTheTablist()
    {
        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.AriaLabelledBy, "sections-heading");
        });

        Assert.AreEqual("sections-heading", component.Find(".bit-pvt-hct").GetAttribute("aria-labelledby"));
    }

    [TestMethod, DataRow("Detailed label")]
    public void BitPivotAriaLabelTest(string ariaLabel)
    {
        var com = RenderComponent<BitPivot>(parameters =>
        {
            parameters.AddChildContent<BitPivotItem>();
            parameters.AddChildContent<BitPivotItem>(parameters => parameters.Add(p => p.AriaLabel, ariaLabel));
        });

        var items = com.FindAll("[role=tab]");

        Assert.AreEqual(ariaLabel, items[1].GetAttribute("aria-label"));
    }

    [TestMethod, DataRow("More options"), DataRow(null)]
    public void BitPivotOverflowAriaLabelTest(string? overflowAriaLabel)
    {
        var com = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.OverflowBehavior, BitPivotOverflowBehavior.Menu);
            parameters.Add(p => p.OverflowAriaLabel, overflowAriaLabel);
            parameters.AddChildContent<BitPivotItem>();
        });

        var overflowButton = com.Find(".bit-pvt-mor");

        Assert.AreEqual(overflowAriaLabel ?? "More", overflowButton.GetAttribute("aria-label"));
    }

    [TestMethod, DataRow("Next label"), DataRow(null)]
    public void BitPivotSlideAriaLabelsTest(string? label)
    {
        var com = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.OverflowBehavior, BitPivotOverflowBehavior.Slide);
            parameters.Add(p => p.NextAriaLabel, label);
            parameters.Add(p => p.PreviousAriaLabel, label);
            parameters.AddChildContent<BitPivotItem>();
        });

        Assert.AreEqual(label ?? "Previous", com.Find(".bit-pvt-spv").GetAttribute("aria-label"));
        Assert.AreEqual(label ?? "Next", com.Find(".bit-pvt-snx").GetAttribute("aria-label"));
    }



    [TestMethod]
    public void BitPivotShouldSelectTheFirstItemByDefault()
    {
        var component = RenderPivot(3);

        Assert.AreEqual("true", component.FindAll("[role=tab]")[0].GetAttribute("aria-selected"));
        Assert.IsTrue(component.FindAll("[role=tab]")[0].ClassList.Contains("bit-pvti-sel"));
    }

    [TestMethod]
    public void BitPivotShouldNotRenderAnUnnamedTabStopWhenNothingCanBeSelected()
    {
        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.Disabled, true).Add(i => i.HeaderText, "A"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.Disabled, true).Add(i => i.HeaderText, "B"));
        });

        var panel = component.Find(".bit-pvt-cct");

        Assert.IsNull(panel.GetAttribute("role"));
        Assert.IsNull(panel.GetAttribute("tabindex"));
        Assert.IsNull(component.Instance.SelectedItem);
    }

    [TestMethod]
    public void BitPivotShouldSkipADisabledFirstItemWhenPickingTheInitialSelection()
    {
        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.Disabled, true).Add(i => i.HeaderText, "A"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "B"));
        });

        var tabs = component.FindAll("[role=tab]");

        Assert.AreEqual("false", tabs[0].GetAttribute("aria-selected"));
        Assert.AreEqual("true", tabs[1].GetAttribute("aria-selected"));
    }

    [TestMethod]
    public void BitPivotShouldSelectTheItemOfTheDefaultSelectedKey()
    {
        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.DefaultSelectedKey, "b");
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.Key, "a"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.Key, "b"));
        });

        Assert.AreEqual("true", component.FindAll("[role=tab]")[1].GetAttribute("aria-selected"));
    }

    [TestMethod]
    public void BitPivotShouldFallBackToTheFirstItemWhenTheKeyMatchesNothing()
    {
        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.DefaultSelectedKey, "nothing");
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.Key, "a"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.Key, "b"));
        });

        // A key nobody answers to would otherwise leave the pivot showing an empty panel.
        Assert.AreEqual("true", component.FindAll("[role=tab]")[0].GetAttribute("aria-selected"));
    }

    [TestMethod]
    public void BitPivotShouldSelectTheItemThatDeclaresItselfSelected()
    {
        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.Key, "a"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.Key, "b").Add(i => i.IsSelected, true));
        });

        var tabs = component.FindAll("[role=tab]");

        Assert.AreEqual("false", tabs[0].GetAttribute("aria-selected"));
        Assert.AreEqual("true", tabs[1].GetAttribute("aria-selected"));
    }

    [TestMethod]
    public void BitPivotShouldSelectTheClickedItemAndRaiseItsCallbacks()
    {
        BitPivotItem? changed = null;
        BitPivotItem? clicked = null;

        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.OnChange, (BitPivotItem i) => changed = i);
            parameters.Add(p => p.OnItemClick, (BitPivotItem i) => clicked = i);
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "A"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "B"));
        });

        component.FindAll("[role=tab]")[1].Click();

        Assert.AreEqual("true", component.FindAll("[role=tab]")[1].GetAttribute("aria-selected"));
        Assert.AreEqual("B", changed?.HeaderText);
        Assert.AreEqual("B", clicked?.HeaderText);
    }

    [TestMethod]
    public void BitPivotShouldNotRaiseOnChangeForTheItemThatIsAlreadySelected()
    {
        var changeCount = 0;
        var clickCount = 0;

        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.OnChange, (BitPivotItem _) => changeCount++);
            parameters.Add(p => p.OnItemClick, (BitPivotItem _) => clickCount++);
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "A"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "B"));
        });

        component.FindAll("[role=tab]")[0].Click();

        // Clicking the selected tab is still a click, but nothing about the selection changed.
        Assert.AreEqual(0, changeCount);
        Assert.AreEqual(1, clickCount);
    }

    [TestMethod]
    public void BitPivotShouldRaiseTheOnClickOfTheItemItself()
    {
        var count = 0;

        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "A"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "B").Add(i => i.OnClick, () => count++));
        });

        component.FindAll("[role=tab]")[1].Click();

        Assert.AreEqual(1, count);
    }

    [TestMethod]
    public void BitPivotShouldNotSelectADisabledItem()
    {
        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "A"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "B").Add(i => i.Disabled, true));
        });

        var tabs = component.FindAll("[role=tab]");

        Assert.AreEqual("true", tabs[1].GetAttribute("aria-disabled"));
        Assert.IsNull(tabs[0].GetAttribute("aria-disabled"));

        tabs[1].Click();

        Assert.AreEqual("true", component.FindAll("[role=tab]")[0].GetAttribute("aria-selected"));
    }

    [TestMethod]
    public void BitPivotShouldNotSelectAnythingWhenTheWholePivotIsDisabled()
    {
        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.Disabled, true);
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "A"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "B"));
        });

        component.FindAll("[role=tab]")[1].Click();

        Assert.AreEqual("true", component.FindAll("[role=tab]")[0].GetAttribute("aria-selected"));
    }

    [TestMethod]
    public void BitPivotShouldFollowTheBoundSelectedKeyInBothDirections()
    {
        var key = "a";

        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Bind(p => p.SelectedKey, key, v => key = v!);
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.Key, "a"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.Key, "b"));
        });

        component.FindAll("[role=tab]")[1].Click();

        Assert.AreEqual("b", key);

        component.Render(parameters => parameters.Bind(p => p.SelectedKey, "a", v => key = v!));

        Assert.AreEqual("true", component.FindAll("[role=tab]")[0].GetAttribute("aria-selected"));
    }

    [TestMethod]
    public void BitPivotShouldFollowASelectedKeyBoundOneWay()
    {
        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.SelectedKey, "a");
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.Key, "a"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.Key, "b"));
        });

        // A key bound one way is not the user's to move...
        component.FindAll("[role=tab]")[1].Click();

        Assert.AreEqual("true", component.FindAll("[role=tab]")[0].GetAttribute("aria-selected"));

        // ...but the parent that holds it moves the selection with it.
        component.Render(parameters => parameters.Add(p => p.SelectedKey, "b"));

        Assert.AreEqual("true", component.FindAll("[role=tab]")[1].GetAttribute("aria-selected"));
        Assert.AreEqual("false", component.FindAll("[role=tab]")[0].GetAttribute("aria-selected"));
    }

    [TestMethod]
    public void BitPivotShouldRevertABoundKeyThatCannotBeHonored()
    {
        var key = "a";

        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Bind(p => p.SelectedKey, key, v => key = v!);
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.Key, "a"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.Key, "b").Add(i => i.Disabled, true));
        });

        key = "b";
        component.Render(parameters => parameters.Bind(p => p.SelectedKey, key, v => key = v!));

        // The disabled tab refuses the selection, so the bound value goes back to the tab that holds it.
        Assert.AreEqual("a", key);
        Assert.AreEqual("true", component.FindAll("[role=tab]")[0].GetAttribute("aria-selected"));
    }



    [TestMethod]
    public void BitPivotShouldHoldASingleTabStopWithTheSelectedItemOwningIt()
    {
        var component = RenderPivot(3);

        var tabs = component.FindAll("[role=tab]");

        Assert.AreEqual("0", tabs[0].GetAttribute("tabindex"));
        Assert.AreEqual("-1", tabs[1].GetAttribute("tabindex"));
        Assert.AreEqual("-1", tabs[2].GetAttribute("tabindex"));
    }

    [TestMethod]
    public void BitPivotNotNavigableShouldGiveEveryItemItsOwnTabStop()
    {
        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.Navigable, false);
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "A"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "B"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "C").Add(i => i.Disabled, true));
        });

        var tabs = component.FindAll("[role=tab]");

        Assert.AreEqual("0", tabs[0].GetAttribute("tabindex"));
        Assert.AreEqual("0", tabs[1].GetAttribute("tabindex"));
        Assert.AreEqual("-1", tabs[2].GetAttribute("tabindex"));
    }

    [TestMethod]
    public void BitPivotShouldKeepNavigatingWhenTheFocusFailsOnTheJsSide()
    {
        // A tab taken out of the document before the focus call reaches it fails in the browser, which
        // reaches .NET as a JSException: the roving tabindex still moves, and nothing is thrown.
        Context.JSInterop.SetupVoid("Blazor._internal.domWrapper.focus", _ => true).SetException(new JSException("Unable to focus an invalid element."));

        var component = RenderPivot(3);

        component.Find(".bit-pvt-hct").KeyDown("ArrowRight");

        Assert.AreEqual("0", component.FindAll("[role=tab]")[1].GetAttribute("tabindex"));
        Assert.AreEqual(1, Context.JSInterop.Invocations["Blazor._internal.domWrapper.focus"].Count);
    }

    [TestMethod]
    public void BitPivotShouldMoveTheFocusWithTheArrowHomeAndEndKeys()
    {
        var component = RenderPivot(3);

        var tablist = component.Find(".bit-pvt-hct");

        // The focused item owns the tabindex, so the roving tabindex is what the navigation is observed through.
        tablist.KeyDown("ArrowRight");
        Assert.AreEqual("0", component.FindAll("[role=tab]")[1].GetAttribute("tabindex"));

        tablist.KeyDown("ArrowRight");
        Assert.AreEqual("0", component.FindAll("[role=tab]")[2].GetAttribute("tabindex"));

        // The navigation wraps around at both ends.
        tablist.KeyDown("ArrowRight");
        Assert.AreEqual("0", component.FindAll("[role=tab]")[0].GetAttribute("tabindex"));

        tablist.KeyDown("ArrowLeft");
        Assert.AreEqual("0", component.FindAll("[role=tab]")[2].GetAttribute("tabindex"));

        tablist.KeyDown("Home");
        Assert.AreEqual("0", component.FindAll("[role=tab]")[0].GetAttribute("tabindex"));

        tablist.KeyDown("End");
        Assert.AreEqual("0", component.FindAll("[role=tab]")[2].GetAttribute("tabindex"));

        // The vertical arrows belong to a vertical header only.
        tablist.KeyDown("ArrowUp");
        Assert.AreEqual("0", component.FindAll("[role=tab]")[2].GetAttribute("tabindex"));
    }

    [TestMethod]
    public void BitPivotShouldNavigateAVerticalHeaderWithTheVerticalArrows()
    {
        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.Placement, BitPlacement.Start);
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "A"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "B"));
        });

        var tablist = component.Find(".bit-pvt-hct");

        tablist.KeyDown("ArrowRight");
        Assert.AreEqual("0", component.FindAll("[role=tab]")[0].GetAttribute("tabindex"));

        tablist.KeyDown("ArrowDown");
        Assert.AreEqual("0", component.FindAll("[role=tab]")[1].GetAttribute("tabindex"));
    }

    [TestMethod]
    public void BitPivotShouldMirrorTheHorizontalArrowsInARightToLeftHeader()
    {
        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.Dir, BitDir.Rtl);
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "A"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "B"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "C"));
        });

        var tablist = component.Find(".bit-pvt-hct");

        tablist.KeyDown("ArrowLeft");
        Assert.AreEqual("0", component.FindAll("[role=tab]")[1].GetAttribute("tabindex"));

        tablist.KeyDown("ArrowRight");
        Assert.AreEqual("0", component.FindAll("[role=tab]")[0].GetAttribute("tabindex"));
    }

    // A Dir that names no direction leaves it to the page (unset) or to the content (Auto), which is read off the
    // element: the keys follow the direction the component is actually laid out in.
    [TestMethod,
        DataRow(null),
        DataRow(BitDir.Auto)
    ]
    public void BitPivotShouldMirrorTheHorizontalArrowsInAResolvedRightToLeftHeader(BitDir? dir)
    {
        Context.JSInterop.UseRtl();
        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.Dir, dir);
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "A"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "B"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "C"));
        });

        var tablist = component.Find(".bit-pvt-hct");

        tablist.KeyDown("ArrowLeft");
        Assert.AreEqual("0", component.FindAll("[role=tab]")[1].GetAttribute("tabindex"));

        tablist.KeyDown("ArrowRight");
        Assert.AreEqual("0", component.FindAll("[role=tab]")[0].GetAttribute("tabindex"));
    }

    // The slide and the wheel scroll the header along its inline axis. A direction Dir names is handed to the script as
    // it is; one it leaves to the page or the content is handed over as unknown, and read off the header when needed.
    [TestMethod,
        DataRow(null, null),
        DataRow(BitDir.Auto, null),
        DataRow(BitDir.Rtl, true),
        DataRow(BitDir.Ltr, false)
    ]
    public void BitPivotShouldHandTheDirectionItsDirNamesToTheScript(BitDir? dir, bool? expected)
    {
        RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.Dir, dir);
            parameters.Add(p => p.OverflowBehavior, BitPivotOverflowBehavior.Slide);
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "A"));
        });

        Assert.AreEqual(expected, Context.JSInterop.Invocations["BitBlazorUI.Pivot.setup"][^1].Arguments[6]);
    }

    [TestMethod]
    public void BitPivotShouldStepOverTheItemsThatCannotTakeTheFocus()
    {
        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "A"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "B").Add(i => i.Disabled, true));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "C").Add(i => i.Visibility, BitVisibility.Collapsed));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "D"));
        });

        component.Find(".bit-pvt-hct").KeyDown("ArrowRight");

        Assert.AreEqual("0", component.FindAll("[role=tab]")[3].GetAttribute("tabindex"));
    }

    [TestMethod]
    public void BitPivotShouldSelectTheFocusedItemWithEnterAndSpace()
    {
        var component = RenderPivot(3);

        var tablist = component.Find(".bit-pvt-hct");

        tablist.KeyDown("ArrowRight");

        // Manual activation: the navigation moved the focus, nothing is selected until a key says so.
        Assert.AreEqual("false", component.FindAll("[role=tab]")[1].GetAttribute("aria-selected"));

        tablist.KeyDown("Enter");
        Assert.AreEqual("true", component.FindAll("[role=tab]")[1].GetAttribute("aria-selected"));

        tablist.KeyDown("End");
        tablist.KeyDown(" ");
        Assert.AreEqual("true", component.FindAll("[role=tab]")[2].GetAttribute("aria-selected"));
    }

    [TestMethod]
    public void BitPivotSelectOnFocusShouldSelectTheItemTheNavigationLandsOn()
    {
        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.SelectOnFocus, true);
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "A"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "B"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "C"));
        });

        var tablist = component.Find(".bit-pvt-hct");

        tablist.KeyDown("ArrowRight");
        Assert.AreEqual("true", component.FindAll("[role=tab]")[1].GetAttribute("aria-selected"));

        tablist.KeyDown("End");
        Assert.AreEqual("true", component.FindAll("[role=tab]")[2].GetAttribute("aria-selected"));
    }



    [TestMethod]
    public void BitPivotShouldRenderADismissButtonOnlyWhereItIsAskedFor()
    {
        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.Dismissible, true);
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "A"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "B").Add(i => i.Dismissible, false));
        });

        Assert.AreEqual(1, component.FindAll(".bit-pvti-dbt").Count);
        Assert.AreEqual("Remove A", DismissHint(component, component.FindAll("[role=tab]")[0]));
        Assert.IsNull(DismissHint(component, component.FindAll("[role=tab]")[1]));
    }

    [TestMethod]
    public void BitPivotShouldNotNestAControlInsideATab()
    {
        // A tab is one control whose content is presentational, so the dismiss affordance is drawn for the pointer
        // alone - no button, nothing focusable, hidden from assistive technologies - and what it does describes the
        // tab instead, beside the Delete of its aria-keyshortcuts (axe: nested-interactive).
        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.Dismissible, true);
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "A").Add(i => i.HtmlAttributes, new Dictionary<string, object> { ["aria-describedby"] = "page-note" }));
        });

        var tab = component.Find("[role=tab]");
        var dismiss = component.Find(".bit-pvti-dbt");

        Assert.AreEqual(0, tab.QuerySelectorAll("button, [tabindex]").Length);
        // A div, as the hint is: the stylesheet lays out every span child of a tab as its content row, which would
        // restyle the affordance and show the hidden hint.
        Assert.AreEqual("DIV", dismiss.TagName);
        Assert.AreEqual("true", dismiss.GetAttribute("aria-hidden"));
        Assert.IsNull(dismiss.GetAttribute("aria-label"));

        // An aria-describedby the page wrote is kept ahead of the hint.
        var ids = tab.GetAttribute("aria-describedby")!.Split(' ');
        Assert.AreEqual("page-note", ids[0]);
        var hint = component.Find($"[id='{ids[1]}']");
        Assert.IsTrue(hint.HasAttribute("hidden"));
        Assert.AreEqual("DIV", hint.TagName);
        Assert.AreEqual("Remove A", hint.TextContent);
    }

    // The text the dismiss affordance of a tab describes the tab with, read off the hidden element its
    // aria-describedby points at last.
    private static string? DismissHint<TComponent>(IRenderedComponent<TComponent> component, AngleSharp.Dom.IElement tab)
        where TComponent : IComponent
    {
        var describedBy = tab.GetAttribute("aria-describedby");
        if (describedBy is null) return null;

        return component.Find($"[id='{describedBy.Split(' ')[^1]}']").TextContent;
    }

    [TestMethod]
    public void BitPivotShouldRaiseOnItemDismissFromTheButtonAndFromTheDeleteKey()
    {
        var dismissed = new List<string?>();

        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.Dismissible, true);
            parameters.Add(p => p.OnItemDismiss, (BitPivotItem i) => dismissed.Add(i.HeaderText));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "A"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "B"));
        });

        component.FindAll(".bit-pvti-dbt")[1].Click();

        // The dismiss button never changes the selection along the way.
        Assert.AreEqual(1, dismissed.Count);
        Assert.AreEqual("B", dismissed[0]);
        Assert.AreEqual("true", component.FindAll("[role=tab]")[0].GetAttribute("aria-selected"));

        component.Find(".bit-pvt-hct").KeyDown("Delete");

        Assert.AreEqual(2, dismissed.Count);
        Assert.AreEqual("A", dismissed[1]);
    }

    [TestMethod]
    public void BitPivotShouldOfferTheSelectedTabsDismissAsAButtonBesideTheTablist()
    {
        // A screen reader on a phone or a tablet has no Delete key and never lands on the dismiss affordance, which is
        // hidden from it, so the selected tab's dismiss is a real button beside the tablist that swiping reaches.
        var dismissed = new List<string?>();

        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.Dismissible, true);
            parameters.Add(p => p.OnItemDismiss, (BitPivotItem i) => dismissed.Add(i.HeaderText));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "A"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "B"));
        });

        var button = component.Find(".bit-pvt-sdb");
        var tab = component.FindAll("[role=tab]")[0];

        Assert.AreEqual("BUTTON", button.TagName);
        Assert.AreEqual("button", button.GetAttribute("type"));
        Assert.AreEqual("Remove A", button.GetAttribute("aria-label"));
        Assert.AreEqual(tab.Id, button.GetAttribute("aria-controls"));
        // The keyboard has the Delete key, so the button takes no stop of its own in the tab order.
        Assert.AreEqual("-1", button.GetAttribute("tabindex"));
        // A tablist owns tabs and nothing else.
        Assert.IsNull(button.Closest("[role=tablist]"));
        Assert.IsNull(button.Closest("[role=tab]"));

        button.Click();

        Assert.AreEqual(1, dismissed.Count);
        Assert.AreEqual("A", dismissed[0]);

        // It follows the selection.
        component.FindAll("[role=tab]")[1].Click();

        Assert.AreEqual("Remove B", component.Find(".bit-pvt-sdb").GetAttribute("aria-label"));
    }

    [TestMethod]
    public void BitPivotShouldNotOfferTheDismissButtonWhereDismissingDoesNothing()
    {
        // Not dismissible.
        var plain = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.OnItemDismiss, (BitPivotItem _) => { });
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "A"));
        });

        Assert.AreEqual(0, plain.FindAll(".bit-pvt-sdb").Count);

        // Nothing handles the dismiss.
        var unhandled = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.Dismissible, true);
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "A"));
        });

        Assert.AreEqual(0, unhandled.FindAll(".bit-pvt-sdb").Count);

        // The selected tab opts out on its own.
        var optedOut = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.Dismissible, true);
            parameters.Add(p => p.OnItemDismiss, (BitPivotItem _) => { });
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "A").Add(i => i.Dismissible, false));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "B"));
        });

        Assert.AreEqual(0, optedOut.FindAll(".bit-pvt-sdb").Count);

        // The pivot is disabled.
        var disabled = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.Disabled, true);
            parameters.Add(p => p.Dismissible, true);
            parameters.Add(p => p.OnItemDismiss, (BitPivotItem _) => { });
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "A"));
        });

        Assert.AreEqual(0, disabled.FindAll(".bit-pvt-sdb").Count);
    }

    [TestMethod]
    public void BitPivotShouldNotDismissAnItemThatIsNotDismissible()
    {
        var count = 0;

        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.OnItemDismiss, (BitPivotItem _) => count++);
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "A"));
        });

        component.Find(".bit-pvt-hct").KeyDown("Delete");

        Assert.AreEqual(0, count);
        Assert.AreEqual(0, component.FindAll(".bit-pvti-dbt").Count);
    }

    [TestMethod]
    public void BitPivotShouldMoveTheSelectionOffAnItemThatIsRemoved()
    {
        var tabs = new List<string> { "a", "b", "c" };

        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.AddChildContent(builder =>
            {
                foreach (var tab in tabs)
                {
                    AddItem(builder, 0, tab);
                }
            });
        });

        component.FindAll("[role=tab]")[1].Click();
        Assert.AreEqual("true", component.FindAll("[role=tab]")[1].GetAttribute("aria-selected"));

        tabs.Remove("b");
        component.Render();

        // The selected tab left, so the selection moved to the one that took its place.
        var remaining = component.FindAll("[role=tab]");
        Assert.AreEqual(2, remaining.Count);
        Assert.AreEqual("true", remaining[1].GetAttribute("aria-selected"));
    }



    [TestMethod]
    public void BitPivotHeaderOnlyShouldNotRenderAPanel()
    {
        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.HeaderOnly, true);
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "A"));
        });

        Assert.AreEqual(0, component.FindAll("[role=tabpanel]").Count);
        Assert.IsNull(component.Find("[role=tab]").GetAttribute("aria-controls"));
    }

    [TestMethod]
    public void BitPivotMountAllShouldRenderEveryPanelAndHideTheOnesThatAreNotSelected()
    {
        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.MountAll, true);
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "A").AddChildContent("first"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "B").AddChildContent("second"));
        });

        var panels = component.FindAll("[role=tabpanel]");

        Assert.AreEqual(2, panels.Count);
        Assert.IsFalse(panels[0].HasAttribute("hidden"));
        Assert.IsNull(panels[0].GetAttribute("aria-hidden"));
        Assert.IsTrue(panels[1].HasAttribute("hidden"));
        Assert.AreEqual("true", panels[1].GetAttribute("aria-hidden"));
    }

    [TestMethod]
    public void BitPivotShouldMarkThePanelOfADisabledTabBesideItsOwnClasses()
    {
        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.MountAll, true);
            parameters.Add(p => p.Classes, new BitPivotClassStyles { Body = "all-bodies" });
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "A").Add(i => i.BodyClass, "own-a"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "B").Add(i => i.BodyClass, "own-b").Add(i => i.Disabled, true));
        });

        var panels = component.FindAll("[role=tabpanel]");

        Assert.AreEqual("bit-pvt-cct all-bodies own-a", panels[0].GetAttribute("class"));
        Assert.AreEqual("bit-pvt-cct disabled all-bodies own-b", panels[1].GetAttribute("class"));
    }

    [TestMethod]
    public void BitPivotShouldRenderTheHeaderStartAndHeaderEndContent()
    {
        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.HeaderStart, (RenderFragment)(builder => builder.AddMarkupContent(0, "<span id=\"hs\"></span>")));
            parameters.Add(p => p.HeaderEnd, (RenderFragment)(builder => builder.AddMarkupContent(0, "<span id=\"he\"></span>")));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "A"));
        });

        Assert.AreEqual(1, component.FindAll(".bit-pvt-hst #hs").Count);
        Assert.AreEqual(1, component.FindAll(".bit-pvt-hnd #he").Count);
    }

    [TestMethod]
    public void BitPivotItemShouldRenderItsIconCountAndTitle()
    {
        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.AddChildContent<BitPivotItem>(p => p
                .Add(i => i.HeaderText, "A")
                .Add(i => i.IconName, "Info")
                .Add(i => i.ItemCount, 12)
                .Add(i => i.Title, "The first tab"));
        });

        var tab = component.Find("[role=tab]");

        Assert.AreEqual("The first tab", tab.GetAttribute("title"));
        Assert.AreEqual("(12)", component.Find(".bit-pvti-cnr").TextContent);
        Assert.AreEqual(1, component.FindAll(".bit-icon--Info").Count);

        // The invisible bold copy that keeps the tab from changing width when it becomes selected.
        Assert.AreEqual("A", component.Find(".bit-pvti-txt").GetAttribute("data-content"));
    }

    [TestMethod]
    public void BitPivotShouldApplyItsClassesAndStyles()
    {
        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.Classes, new BitPivotClassStyles
            {
                Root = "custom-root",
                Header = "custom-header",
                HeaderItem = "custom-item",
                SelectedItem = "custom-selected",
                Body = "custom-body"
            });
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "A"));
        });

        Assert.IsTrue(component.Find(".bit-pvt").ClassList.Contains("custom-root"));
        Assert.IsTrue(component.Find(".bit-pvt-hct").ClassList.Contains("custom-header"));
        Assert.IsTrue(component.Find("[role=tab]").ClassList.Contains("custom-item"));
        Assert.IsTrue(component.Find("[role=tab]").ClassList.Contains("custom-selected"));
        Assert.IsTrue(component.Find("[role=tabpanel]").ClassList.Contains("custom-body"));
    }



    [TestMethod]
    public void BitPivotShouldRespectTheWrapOverflowBehavior()
    {
        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.OverflowBehavior, BitPivotOverflowBehavior.Wrap);
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "A"));
        });

        Assert.IsTrue(component.Find(".bit-pvt").ClassList.Contains("bit-pvt-wrp"));
    }

    [TestMethod]
    public void BitPivotLoopOffShouldStopTheNavigationAtBothEndsOfTheHeader()
    {
        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.Loop, false);
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "A"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "B"));
        });

        var tablist = component.Find(".bit-pvt-hct");

        tablist.KeyDown("ArrowLeft");
        Assert.AreEqual("0", component.FindAll("[role=tab]")[0].GetAttribute("tabindex"));

        tablist.KeyDown("ArrowRight");
        Assert.AreEqual("0", component.FindAll("[role=tab]")[1].GetAttribute("tabindex"));

        tablist.KeyDown("ArrowRight");
        Assert.AreEqual("0", component.FindAll("[role=tab]")[1].GetAttribute("tabindex"));
    }

    [TestMethod]
    public void BitPivotKeepMountedShouldKeepThePanelOfEveryTabThatHasBeenShown()
    {
        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.KeepMounted, true);
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "A").AddChildContent("first"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "B").AddChildContent("second"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "C").AddChildContent("third"));
        });

        // Only the tab that has been shown so far has a panel of its own.
        Assert.AreEqual(1, component.FindAll("[role=tabpanel]").Count);

        component.FindAll("[role=tab]")[1].Click();

        var panels = component.FindAll("[role=tabpanel]");

        Assert.AreEqual(2, panels.Count);
        Assert.IsTrue(panels[0].HasAttribute("hidden"));
        Assert.AreEqual("true", panels[0].GetAttribute("aria-hidden"));
        Assert.IsFalse(panels[1].HasAttribute("hidden"));
        Assert.IsTrue(panels[0].TextContent.Contains("first"));
        Assert.IsTrue(panels[1].TextContent.Contains("second"));
    }

    [TestMethod]
    public void BitPivotKeepMountedShouldKeepWhatAPanelHoldsWithItsTabWhenATabBeforeItGoes()
    {
        var component = RenderComponent<BitPivotKeepMountedTest>();
        component.FindAll("[role=tab]")[1].Click();
        component.FindAll(".counter")[1].Click();
        component.FindAll(".counter")[1].Click();
        Assert.AreEqual("two:2", component.FindAll(".counter")[1].TextContent);

        // The first tab's panel goes with it, and the one left is the second tab's, with its count: rendered by position, it
        // would have been the first one's, its count with it.
        component.Render(parameters => parameters.Add(p => p.ShowFirst, false));

        Assert.AreEqual(1, component.FindAll("[role=tabpanel]").Count);
        Assert.AreEqual("two:2", component.Find("[role=tabpanel] .counter").TextContent);
    }

    [TestMethod,
         DataRow(true),
         DataRow(false)]
    public void BitPivotKeepMountedShouldKeepWhatAPanelHoldsWhenATabBeforeItIsFirstShown(bool bound)
    {
        var key = "two";

        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.KeepMounted, true);

            if (bound)
            {
                parameters.Bind(p => p.SelectedKey, key, v => key = v!);
            }
            else
            {
                parameters.Add(p => p.DefaultSelectedKey, key);
            }

            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.Key, "one").AddChildContent("first"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.Key, "two").AddChildContent<BitPivotPanelCounter>(c => c.Add(x => x.Name, "two")));
        });

        // A tab that has never been shown has no panel yet.
        Assert.AreEqual(1, component.FindAll("[role=tabpanel]").Count);

        component.Find(".counter").Click();
        Assert.AreEqual("two:1", component.Find(".counter").TextContent);

        // The pivot started on the second tab, so the first one's panel now goes in ahead of a panel already there:
        // rendered by position, it would have taken that panel over and the second tab's content been built anew.
        component.FindAll("[role=tab]")[0].Click();

        Assert.AreEqual(2, component.FindAll("[role=tabpanel]").Count);
        Assert.AreEqual("two:1", component.Find("[role=tabpanel][hidden] .counter").TextContent);

        component.FindAll("[role=tab]")[1].Click();

        Assert.AreEqual("two:1", component.Find("[role=tabpanel]:not([hidden]) .counter").TextContent);
    }

    [TestMethod]
    public void BitPivotSelectedItemStyleShouldFollowTheSelection()
    {
        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.Styles, new BitPivotClassStyles { SelectedItem = "color:red" });
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "One"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "Two"));
        });

        component.FindAll("[role=tab]")[1].Click();

        var tabs = component.FindAll("[role=tab]");
        Assert.IsFalse((tabs[0].GetAttribute("style") ?? "").Contains("color:red"));
        Assert.IsTrue((tabs[1].GetAttribute("style") ?? "").Contains("color:red"));
    }

    [TestMethod]
    public void BitPivotItemWithAnAwaitingIsSelectedChangedShouldLookSelected()
    {
        var gate = new TaskCompletionSource();
        var component = RenderComponent<BitPivotIsSelectedAsyncTest>(parameters => parameters.Add(p => p.Gate, gate.Task));

        component.FindAll("[role=tab]")[1].Click();

        Assert.IsTrue(component.FindAll("[role=tab]")[1].ClassList.Contains("bit-pvti-sel"));

        gate.SetResult();
    }

    [TestMethod]
    public void BitPivotShouldOpenTheClickedTabWhenItHasNoKey()
    {
        var changes = new List<string?>();

        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.DefaultSelectedKey, "details");
            parameters.Add(p => p.OnChange, (BitPivotItem i) => changes.Add(i.HeaderText));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "Overview"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "Details").Add(i => i.Key, "details"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "History"));
        });

        component.FindAll("[role=tab]")[2].Click();

        Assert.AreEqual("History", component.Find("[role=tab][aria-selected=true]").TextContent.Trim());
        CollectionAssert.AreEqual(new[] { "History" }, changes);
    }

    [TestMethod,
         DataRow(true),
         DataRow(false)]
    public async Task BitPivotShouldNotSelectATabRemovedWhileOnChangingAwaits(bool keepMounted)
    {
        var gate = new TaskCompletionSource();
        var component = RenderComponent<BitPivotChangingTest>(parameters =>
        {
            parameters.Add(p => p.KeepMounted, keepMounted);
            parameters.Add(p => p.Gate, gate.Task);
        });

        var click = component.FindAll("[role=tab]")[1].ClickAsync(new());
        component.Render(parameters => parameters.Add(p => p.ShowB, false));
        gate.SetResult();
        await click;

        Assert.AreEqual("A", component.Find("[role=tab][aria-selected=true]").TextContent.Trim());
        Assert.AreEqual("first", component.Find("[role=tabpanel]:not([hidden])").TextContent.Trim());
    }

    [TestMethod,
         DataRow(false),
         DataRow(true)]
    public void BitPivotShouldNotHandWhatAPanelHoldsToTheNextTab(bool keepMounted)
    {
        var component = RenderComponent<BitPivotLoopTest>(parameters => parameters.Add(p => p.KeepMounted, keepMounted));

        component.Find(".counter").Click();
        component.FindAll("[role=tab]")[1].Click();

        Assert.AreEqual("b:0", component.Find("[role=tabpanel]:not([hidden]) .counter").TextContent);
        Assert.AreEqual(keepMounted ? 2 : 1, component.FindAll("[role=tabpanel]").Count);

        component.Find("[role=tabpanel]:not([hidden]) .counter").Click();
        component.Render(parameters => parameters.Add(p => p.Keys, ["a"]));

        Assert.AreEqual(keepMounted ? "a:1" : "a:0", component.Find("[role=tabpanel]:not([hidden]) .counter").TextContent);
    }

    [TestMethod,
         DataRow(true, false),
         DataRow(false, true)]
    public void BitPivotShouldKeepTheOpenPanelWhenItStartsToKeepOrMountTheOthers(bool keepMounted, bool mountAll)
    {
        var component = RenderComponent<BitPivotLoopTest>();

        component.Find(".counter").Click();
        component.Render(parameters => parameters.Add(p => p.KeepMounted, keepMounted).Add(p => p.MountAll, mountAll));

        Assert.AreEqual("a:1", component.Find("[role=tabpanel]:not([hidden]) .counter").TextContent);
    }

    [TestMethod,
         DataRow(true, false),
         DataRow(false, true)]
    public void BitPivotShouldNotMoveThePanelsWhenItsTabsAreReordered(bool keepMounted, bool mountAll)
    {
        var order = Context.JSInterop.Setup<string[]>("BitBlazorUI.Pivot.getItemsOrder", _ => true);
        var component = RenderComponent<BitPivotLoopTest>(parameters => parameters.Add(p => p.KeepMounted, keepMounted).Add(p => p.MountAll, mountAll));

        component.FindAll("[role=tab]")[1].Click();

        var pivot = component.FindComponent<BitPivot>();
        var ids = component.FindAll("[role=tab]").Select(t => t.Id!).ToArray();

        pivot.Render(parameters => parameters.Add(p => p.Reorderable, true).Add(p => p.OnItemReorder, () => { }));
        order.SetResult([ids[1], ids[0]]);
        component.Find(".bit-pvt-hct").KeyDown(Key.Left + Key.Control);

        // The tabs trade places while the elements of their panels, and the iframes in them, stay where they are.
        CollectionAssert.AreEqual(new[] { "b", "a" }, pivot.Instance.Items.Select(i => i.Key).ToArray());
        CollectionAssert.AreEqual(ids, component.FindAll("[role=tabpanel]").Select(p => p.GetAttribute("aria-labelledby")).ToArray());
    }

    [TestMethod,
         DataRow(false),
         DataRow(true)]
    public void BitPivotShouldDrawTheNewContentOfAnOpenTab(bool keepMounted)
    {
        var component = RenderComponent<BitPivotRecordsTest>(parameters => parameters.Add(p => p.KeepMounted, keepMounted));

        component.Render(parameters => parameters.Add(p => p.Texts, ["v2"]));
        Assert.AreEqual("v2", component.Find("[role=tabpanel] .text").TextContent);

        component.Render(parameters => parameters.Add(p => p.Texts, ["v3"]));
        Assert.AreEqual("v3", component.Find("[role=tabpanel] .text").TextContent);
    }

    [TestMethod,
         DataRow(false),
         DataRow(true)]
    public void BitPivotShouldDrawTheNewBodyClassAndStyleOfAnOpenTab(bool keepMounted)
    {
        var component = RenderComponent<BitPivotLoopTest>(parameters => parameters.Add(p => p.KeepMounted, keepMounted));

        component.Render(parameters => parameters.Add(p => p.BodyClass, "wide").Add(p => p.BodyStyle, "width:9px"));

        Assert.IsTrue(component.Find("[role=tabpanel]").ClassList.Contains("wide"));
        StringAssert.Contains(component.Find("[role=tabpanel]").GetAttribute("style"), "width:9px");

        component.Render(parameters => parameters.Add(p => p.BodyClass, null).Add(p => p.BodyStyle, null));

        Assert.IsFalse(component.Find("[role=tabpanel]").ClassList.Contains("wide"));
        Assert.IsFalse((component.Find("[role=tabpanel]").GetAttribute("style") ?? "").Contains("width:9px"));
    }

    [TestMethod,
         DataRow(true),
         DataRow(false)]
    public void BitPivotShouldPlaceATabInsideAnotherComponentWhereItIsDrawn(bool wrapped)
    {
        Context.JSInterop.Setup<string[]>("BitBlazorUI.Pivot.getItemsOrder", _ => true).SetResult(["home", "users", "about"]);

        var component = RenderComponent<BitPivotWrappedItemTest>(parameters => parameters.Add(p => p.Wrapped, wrapped));

        CollectionAssert.AreEqual(new[] { "Home", "Users", "About" },
                                  component.FindComponent<BitPivot>().Instance.Items.Select(i => i.HeaderText).ToArray());
        Assert.AreEqual("2", component.Find("#users").GetAttribute("aria-posinset"));

        // Tabs written straight into the pivot register in their order, so nothing is read back for them.
        Assert.AreEqual(wrapped ? 1 : 0, Context.JSInterop.Invocations["BitBlazorUI.Pivot.getItemsOrder"].Count);
    }

    [TestMethod,
         DataRow(true, true),
         DataRow(true, false),
         DataRow(false, true),
         DataRow(false, false)]
    public void BitPivotShouldFollowAKeyToATabThatTheSameRenderMakesSelectable(bool twoWay, bool byDisabled)
    {
        var component = RenderComponent<BitPivotReadyTest>(parameters => parameters.Add(p => p.TwoWay, twoWay).Add(p => p.ByDisabled, byDisabled));

        component.Find(".go").Click();

        Assert.AreEqual("one", component.Find(".key").TextContent);
        Assert.AreEqual("One", component.Find("[role=tab][aria-selected=true]").TextContent.Trim());
        Assert.AreEqual("first", component.Find("[role=tabpanel]").TextContent.Trim());
    }

    [TestMethod]
    public void BitPivotShouldSendBackABoundKeyThatStartsOnATabThatCannotBeSelected()
    {
        var key = "b";

        RenderComponent<BitPivot>(parameters =>
        {
            parameters.Bind(p => p.SelectedKey, key, v => key = v!);
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.Key, "a"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.Key, "b").Add(i => i.Disabled, true));
        });

        Assert.AreEqual("a", key);
    }

    [TestMethod]
    public void BitPivotShouldKeepATabStopWhenAFoldedTabIsPicked()
    {
        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.OverflowBehavior, BitPivotOverflowBehavior.Menu);
            foreach (var text in new[] { "A", "B", "C", "D" })
            {
                parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, text));
            }
        });

        component.InvokeAsync(() => component.Instance.OnSetOverflowItems(Json(new[] { 2, 3 })));
        component.FindAll("[role=tab]")[1].Click();
        component.FindAll("[role=menuitemradio]")[1].Click();

        Assert.AreEqual("D", component.Find("[role=tab][aria-selected=true]").TextContent.Trim());
        Assert.AreEqual("A", component.Find("[role=tab][tabindex='0']").TextContent.Trim());
    }

    [TestMethod]
    public void BitPivotShouldReportEverySelectionChangeOnce()
    {
        var component = RenderComponent<BitPivotOnChangeTest>();

        // The tab the pivot starts on is no change.
        Assert.AreEqual(0, component.Instance.Changes.Count);

        component.Find(".remove").Click();
        component.Find(".add").Click();
        component.Find(".move").Click();
        component.FindAll("[role=tab]")[1].Click();

        CollectionAssert.AreEqual(new[] { "c", "new", "a", "c" }, component.Instance.Changes);
    }

    [TestMethod]
    public void BitPivotShouldMarkOneTabWhenAnotherOneDeclaresItselfSelected()
    {
        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "One"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "Two").Add(i => i.IsSelected, true));
        });

        Assert.AreEqual("Two", component.Find("[role=tab][aria-selected=true]").TextContent.Trim());

        component.FindAll("[role=tab]")[0].Click();

        var tabs = component.FindAll("[role=tab]");
        Assert.AreEqual("true", tabs[0].GetAttribute("aria-selected"));
        Assert.AreEqual("false", tabs[1].GetAttribute("aria-selected"));
        Assert.IsTrue(tabs[0].ClassList.Contains("bit-pvti-sel"));
        Assert.IsFalse(tabs[1].ClassList.Contains("bit-pvti-sel"));
    }

    [TestMethod,
         DataRow(false),
         DataRow(true)]
    public void BitPivotShouldOpenATabWhoseIsSelectedThePageTurnsOn(bool cancel)
    {
        var component = RenderComponent<BitPivotIsSelectedTest>(parameters => parameters.Add(p => p.Cancel, cancel));

        component.Find(".go").Click();

        Assert.AreEqual(cancel ? "One" : "Two", component.Find("[role=tab][aria-selected=true]").TextContent.Trim());
        Assert.AreEqual(cancel ? "first" : "second", component.Find("[role=tabpanel]").TextContent.Trim());
        // A change that is called off sends the bound value back.
        StringAssert.EndsWith(component.Find(".state").TextContent, cancel ? "False" : "two True");
    }

    [TestMethod]
    public void BitPivotShouldSelectTheTabThatTakesThePlaceOfTheOpenOne()
    {
        var component = RenderComponent<BitPivotReplaceTest>();

        component.FindAll("[role=tab]")[1].Click();

        Context.JSInterop.Setup<string[]>("BitBlazorUI.Pivot.getItemsOrder", _ => true).SetResult(["home", "edit", "history"]);
        component.Render(parameters => parameters.Add(p => p.Editing, true));

        Assert.AreEqual("Edit", component.Find("[role=tab][aria-selected=true]").TextContent.Trim());
        Assert.AreEqual("edit", component.Find("[role=tabpanel]").TextContent.Trim());
        CollectionAssert.AreEqual(new[] { "Details", "Edit" }, component.Instance.Changes);
    }

    [TestMethod]
    public void BitPivotAutoHideSlideButtonsShouldOnlyRenderThemWithSomethingToSlideTo()
    {
        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.AutoHideSlideButtons, true);
            parameters.Add(p => p.OverflowBehavior, BitPivotOverflowBehavior.Slide);
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "A"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "B"));
        });

        Assert.AreEqual(0, component.FindAll(".bit-pvt-sbt").Count);

        component.InvokeAsync(() => component.Instance.OnSetSlideState(true, true, false));

        Assert.AreEqual(2, component.FindAll(".bit-pvt-sbt").Count);
    }

    [TestMethod]
    public void BitPivotShouldKeepTheItemsInTheOrderTheyAreDeclaredIn()
    {
        // The header is what says where a tab sits, so the order is read back off its own elements.
        Context.JSInterop.Setup<string[]>("BitBlazorUI.Pivot.getItemsOrder", _ => true).SetResult(["a", "b", "c"]);

        var showMiddle = false;

        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.AddChildContent(builder =>
            {
                AddItem(builder, 0, "a");

                if (showMiddle)
                {
                    AddItem(builder, 10, "b");
                }

                AddItem(builder, 20, "c");
            });
        });

        showMiddle = true;
        component.Render();

        // The item was created after the other two, but it is declared between them.
        Assert.AreEqual("a,b,c", string.Join(",", component.Instance.Items.Select(i => i.Key)));

        var tablist = component.Find(".bit-pvt-hct");
        tablist.KeyDown("ArrowRight");

        Assert.AreEqual("0", component.FindAll("[role=tab]")[1].GetAttribute("tabindex"));
    }



    [TestMethod]
    public void BitPivotReorderableShouldMakeEveryItemDraggableButThePinnedOnes()
    {
        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.Reorderable, true);
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "A"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "B").Add(i => i.Reorderable, false));
        });

        var tabs = component.FindAll("[role=tab]");

        Assert.AreEqual("true", tabs[0].GetAttribute("draggable"));
        Assert.IsNull(tabs[1].GetAttribute("draggable"));
    }

    [TestMethod]
    public void BitPivotShouldNotMakeTheItemsDraggableWithoutReorderable()
    {
        var component = RenderPivot(2);

        Assert.IsNull(component.Find("[role=tab]").GetAttribute("draggable"));
    }

    [TestMethod]
    public void BitPivotShouldRaiseOnItemReorderWhenAnItemIsDroppedOnAnother()
    {
        BitPivotReorderEventArgs? args = null;

        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.Reorderable, true);
            parameters.Add(p => p.OnItemReorder, (BitPivotReorderEventArgs a) => args = a);
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.Key, "a").Add(i => i.HeaderText, "A"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.Key, "b").Add(i => i.HeaderText, "B"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.Key, "c").Add(i => i.HeaderText, "C"));
        });

        var tabs = component.FindAll("[role=tab]");

        tabs[0].DragStart();
        tabs[2].DragEnter();

        // The tab the drag is over says where the drop would land, on the edge it would come to rest on.
        Assert.IsTrue(component.FindAll("[role=tab]")[2].ClassList.Contains("bit-pvti-dro"));
        Assert.IsTrue(component.FindAll("[role=tab]")[2].ClassList.Contains("bit-pvti-dro-end"));
        Assert.IsTrue(component.FindAll("[role=tab]")[0].ClassList.Contains("bit-pvti-drg"));

        // Only one tab at a time carries the indicator.
        component.FindAll("[role=tab]")[1].DragEnter();
        Assert.IsFalse(component.FindAll("[role=tab]")[2].ClassList.Contains("bit-pvti-dro"));

        component.FindAll("[role=tab]")[2].DragEnter();

        component.FindAll("[role=tab]")[2].Drop();

        Assert.IsNotNull(args);
        Assert.AreEqual("a", args.Item.Key);
        Assert.AreEqual(0, args.OldIndex);
        Assert.AreEqual(2, args.NewIndex);

        // The drag state is dropped along with the item.
        Assert.IsFalse(component.FindAll("[role=tab]")[0].ClassList.Contains("bit-pvti-drg"));
        Assert.IsFalse(component.FindAll("[role=tab]")[2].ClassList.Contains("bit-pvti-dro"));
    }

    [TestMethod]
    public void BitPivotShouldDrawTheDropIndicatorOnTheNearEdgeOfATabTheDragTravelsBackTo()
    {
        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.Reorderable, true);
            parameters.Add(p => p.OnItemReorder, (BitPivotReorderEventArgs _) => { });
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "A"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "B"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "C"));
        });

        var tabs = component.FindAll("[role=tab]");

        tabs[2].DragStart();
        tabs[0].DragEnter();

        Assert.IsTrue(component.FindAll("[role=tab]")[0].ClassList.Contains("bit-pvti-dro"));
        Assert.IsFalse(component.FindAll("[role=tab]")[0].ClassList.Contains("bit-pvti-dro-end"));
    }

    [TestMethod]
    public void BitPivotShouldRaiseOnItemReorderFromTheCtrlArrowKeys()
    {
        var moves = new List<(int, int)>();

        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.Reorderable, true);
            parameters.Add(p => p.OnItemReorder, (BitPivotReorderEventArgs a) => moves.Add((a.OldIndex, a.NewIndex)));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "A"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "B"));
        });

        var tablist = component.Find(".bit-pvt-hct");

        tablist.KeyDown(Key.Right + Key.Control);

        Assert.AreEqual(1, moves.Count);
        Assert.AreEqual((0, 1), moves[0]);

        // The focus stays on the item that is being moved rather than following the arrow.
        Assert.AreEqual("0", component.FindAll("[role=tab]")[0].GetAttribute("tabindex"));

        // There is nothing before the first item to move it to.
        tablist.KeyDown(Key.Left + Key.Control);

        Assert.AreEqual(1, moves.Count);
    }

    [TestMethod]
    public void BitPivotShouldReadTheHeaderOrderAgainOnceAReorderHasBeenHandled()
    {
        var moves = new List<(int, int)>();

        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.Reorderable, true);
            parameters.Add(p => p.OnItemReorder, (BitPivotReorderEventArgs a) => moves.Add((a.OldIndex, a.NewIndex)));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "A"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "B"));
        });

        var ids = component.FindAll("[role=tab]").Select(t => t.Id!).ToArray();

        // The handler moves A after B in the markup, which is the order the header reads back from then on.
        Context.JSInterop.Setup<string[]?>("BitBlazorUI.Pivot.getItemsOrder", _ => true).SetResult([ids[1], ids[0]]);

        component.Find(".bit-pvt-hct").KeyDown(Key.Right + Key.Control);

        Assert.AreEqual((0, 1), moves[0]);

        // A is the second tab now, so moving it back reports it from there rather than from where it started.
        component.Find(".bit-pvt-hct").KeyDown(Key.Left + Key.Control);

        Assert.AreEqual(2, moves.Count);
        Assert.AreEqual((1, 0), moves[1]);
    }

    [TestMethod]
    public void BitPivotShouldNotReorderOntoAnItemThatIsPinnedInPlace()
    {
        var count = 0;

        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.Reorderable, true);
            parameters.Add(p => p.OnItemReorder, (BitPivotReorderEventArgs _) => count++);
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "A"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "B").Add(i => i.Reorderable, false));
        });

        var tabs = component.FindAll("[role=tab]");

        tabs[0].DragStart();
        tabs[1].Drop();

        Assert.AreEqual(0, count);

        component.Find(".bit-pvt-hct").KeyDown(Key.Right + Key.Control);

        Assert.AreEqual(0, count);
    }



    [TestMethod]
    public void BitPivotOverflowMenuShouldRenderTheFoldedItemsAsASingleChoice()
    {
        var component = RenderOverflowPivot();

        Assert.AreEqual(2, component.FindAll(".bit-pvt-mni").Count);

        var items = component.FindAll(".bit-pvt-mni");

        Assert.AreEqual("menuitemradio", items[0].GetAttribute("role"));
        Assert.AreEqual("false", items[0].GetAttribute("aria-checked"));
        Assert.AreEqual("-1", items[0].GetAttribute("tabindex"));

        // The folded items are out of the header, so the arrow keys cannot reach them anymore.
        Assert.AreEqual("-1", component.FindAll("[role=tab]")[2].GetAttribute("tabindex"));

        Assert.AreEqual("menu", component.Find(".bit-pvt-mnc").GetAttribute("role"));
        Assert.AreEqual("A", component.Instance.SelectedItem?.HeaderText);
    }

    [TestMethod]
    public void BitPivotOverflowMenuShouldNavigateWithTheArrowHomeAndEndKeys()
    {
        var component = RenderOverflowPivot();

        component.Find(".bit-pvt-mor").Click();

        var menu = component.Find(".bit-pvt-mnc");
        var menuId = menu.GetAttribute("id");

        // The menu opens on its first item, since the selected tab is not one of the folded ones.
        Assert.AreEqual($"{menuId}-0", menu.GetAttribute("aria-activedescendant"));

        menu.KeyDown("ArrowDown");
        Assert.AreEqual($"{menuId}-1", component.Find(".bit-pvt-mnc").GetAttribute("aria-activedescendant"));

        // The navigation of the menu wraps around like the navigation of the header does.
        component.Find(".bit-pvt-mnc").KeyDown("ArrowDown");
        Assert.AreEqual($"{menuId}-0", component.Find(".bit-pvt-mnc").GetAttribute("aria-activedescendant"));

        component.Find(".bit-pvt-mnc").KeyDown("End");
        Assert.AreEqual($"{menuId}-1", component.Find(".bit-pvt-mnc").GetAttribute("aria-activedescendant"));

        component.Find(".bit-pvt-mnc").KeyDown("Home");
        Assert.AreEqual($"{menuId}-0", component.Find(".bit-pvt-mnc").GetAttribute("aria-activedescendant"));

        Assert.IsTrue(component.FindAll(".bit-pvt-mni")[0].ClassList.Contains("bit-pvt-mni-act"));
    }

    [TestMethod]
    public void BitPivotOverflowMenuShouldSelectTheItemItIsOnWithEnter()
    {
        var component = RenderOverflowPivot();

        component.Find(".bit-pvt-mor").Click();
        component.Find(".bit-pvt-mnc").KeyDown("ArrowDown");
        component.Find(".bit-pvt-mnc").KeyDown("Enter");

        Assert.AreEqual("true", component.FindAll("[role=tab]")[3].GetAttribute("aria-selected"));

        // Selecting from the menu closes it.
        Assert.IsTrue(component.Find(".bit-pvt-mnc").GetAttribute("style")!.Contains("display:none"));
    }

    [TestMethod]
    public void BitPivotOverflowMenuShouldCloseOnEscapeFromTheMenuAndFromTheButton()
    {
        var component = RenderOverflowPivot();

        component.Find(".bit-pvt-mor").Click();
        Assert.AreEqual("true", component.Find(".bit-pvt-mor").GetAttribute("aria-expanded"));

        component.Find(".bit-pvt-mnc").KeyDown("Escape");
        Assert.AreEqual("false", component.Find(".bit-pvt-mor").GetAttribute("aria-expanded"));

        // The button that opens the menu closes it as well, since it is where the focus goes back to.
        component.Find(".bit-pvt-mor").Click();
        component.Find(".bit-pvt-mor").KeyDown("Escape");
        Assert.AreEqual("false", component.Find(".bit-pvt-mor").GetAttribute("aria-expanded"));

        // The down arrow opens the menu from the button.
        component.Find(".bit-pvt-mor").KeyDown("ArrowDown");
        Assert.AreEqual("true", component.Find(".bit-pvt-mor").GetAttribute("aria-expanded"));
    }

    [TestMethod]
    public void BitPivotOverflowMenuShouldMoveToTheItemATypedCharacterStarts()
    {
        var component = RenderOverflowPivot();

        component.Find(".bit-pvt-mor").Click();

        var menuId = component.Find(".bit-pvt-mnc").GetAttribute("id");

        // The type-ahead of the menu pattern, case-insensitive like every other one.
        component.Find(".bit-pvt-mnc").KeyDown("d");
        Assert.AreEqual($"{menuId}-1", component.Find(".bit-pvt-mnc").GetAttribute("aria-activedescendant"));

        // The keys typed in quick succession are one search string, so the menu is opened afresh for a new one.
        component.Find(".bit-pvt-mnc").KeyDown("Escape");
        component.Find(".bit-pvt-mor").Click();

        component.Find(".bit-pvt-mnc").KeyDown("D");
        Assert.AreEqual($"{menuId}-1", component.Find(".bit-pvt-mnc").GetAttribute("aria-activedescendant"));

        // A string no item starts with ("dx") leaves the menu where it is.
        component.Find(".bit-pvt-mnc").KeyDown("x");
        Assert.AreEqual($"{menuId}-1", component.Find(".bit-pvt-mnc").GetAttribute("aria-activedescendant"));
    }

    // A menu of longer labels, folded behind the first tab.
    private IRenderedComponent<BitPivot> RenderDessertOverflowPivot()
    {
        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.OverflowBehavior, BitPivotOverflowBehavior.Menu);
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "Home"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "Apple"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "Banana"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "Blueberry"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "Éclair"));
        });

        component.InvokeAsync(() => component.Instance.OnSetOverflowItems(Json<int[]>([1, 2, 3, 4])));

        return component;
    }

    [TestMethod]
    public void BitPivotOverflowMenuShouldSearchTheKeysTypedTogetherAsOneString()
    {
        var component = RenderDessertOverflowPivot();

        component.Find(".bit-pvt-mor").Click();

        var menuId = component.Find(".bit-pvt-mnc").GetAttribute("id");

        component.Find(".bit-pvt-mnc").KeyDown("b");
        Assert.AreEqual($"{menuId}-1", component.Find(".bit-pvt-mnc").GetAttribute("aria-activedescendant"));

        // "bl", not a search for "l" of its own (which nothing starts with).
        component.Find(".bit-pvt-mnc").KeyDown("l");
        Assert.AreEqual($"{menuId}-2", component.Find(".bit-pvt-mnc").GetAttribute("aria-activedescendant"));
    }

    [TestMethod]
    public void BitPivotOverflowMenuShouldFindAnAccentedLabelByItsPlainLettersWhereTheCultureFoldsThem()
    {
        var culture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");

        try
        {
            var component = RenderDessertOverflowPivot();

            component.Find(".bit-pvt-mor").Click();

            var menuId = component.Find(".bit-pvt-mnc").GetAttribute("id");

            // The accent is a mark on the letter in English, so the plain letter finds the item.
            component.Find(".bit-pvt-mnc").KeyDown("e");
            Assert.AreEqual($"{menuId}-3", component.Find(".bit-pvt-mnc").GetAttribute("aria-activedescendant"));
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    [TestMethod]
    public void BitPivotOverflowMenuShouldStartTheSearchOverWhenTheMenuIsOpenedAgain()
    {
        var component = RenderDessertOverflowPivot();

        component.Find(".bit-pvt-mor").Click();

        var menuId = component.Find(".bit-pvt-mnc").GetAttribute("id");

        component.Find(".bit-pvt-mnc").KeyDown("b");
        component.Find(".bit-pvt-mnc").KeyDown("Escape");
        component.Find(".bit-pvt-mor").Click();
        Assert.AreEqual($"{menuId}-0", component.Find(".bit-pvt-mnc").GetAttribute("aria-activedescendant"));

        // "l" on its own, which nothing starts with, rather than "bl" carried over from before.
        component.Find(".bit-pvt-mnc").KeyDown("l");
        Assert.AreEqual($"{menuId}-0", component.Find(".bit-pvt-mnc").GetAttribute("aria-activedescendant"));
    }

    [TestMethod]
    public void BitPivotShouldMarkTheOverflowButtonWhenTheSelectedTabIsFoldedAway()
    {
        var component = RenderOverflowPivot();

        Assert.IsFalse(component.Find(".bit-pvt-mor").ClassList.Contains("bit-pvt-mor-sel"));

        component.Find(".bit-pvt-mor").Click();
        component.FindAll(".bit-pvt-mni")[0].Click();

        Assert.IsTrue(component.Find(".bit-pvt-mor").ClassList.Contains("bit-pvt-mor-sel"));
        Assert.AreEqual("true", component.FindAll(".bit-pvt-mni")[0].GetAttribute("aria-checked"));
    }



    [TestMethod]
    public void BitPivotAddableShouldRenderAnAddButtonThatRaisesOnAdd()
    {
        var count = 0;

        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.Addable, true);
            parameters.Add(p => p.OnAdd, () => count++);
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "A"));
        });

        var button = component.Find(".bit-pvt-abt");

        Assert.AreEqual("Add", button.GetAttribute("aria-label"));
        Assert.AreEqual("Add", button.GetAttribute("title"));

        // The add button asks for a tab rather than being one, so it stays out of the tablist.
        Assert.AreEqual(0, component.FindAll(".bit-pvt-hct .bit-pvt-abt").Count);

        button.Click();

        Assert.AreEqual(1, count);
    }

    [TestMethod]
    public void BitPivotShouldNotRenderAnAddButtonWithoutAddable()
    {
        Assert.AreEqual(0, RenderPivot(2).FindAll(".bit-pvt-abt").Count);
    }

    [TestMethod]
    public void BitPivotShouldNameTheAddButtonAsItIsAskedTo()
    {
        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.Addable, true);
            parameters.Add(p => p.AddTitle, "New tab");
            parameters.Add(p => p.AddAriaLabel, "Open a new tab");
            parameters.Add(p => p.AddIconName, "CircleAddition");
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "A"));
        });

        var button = component.Find(".bit-pvt-abt");

        Assert.AreEqual("Open a new tab", button.GetAttribute("aria-label"));
        Assert.AreEqual("New tab", button.GetAttribute("title"));
        Assert.AreEqual(1, component.FindAll(".bit-pvt-abt .bit-icon--CircleAddition").Count);
    }

    [TestMethod]
    public void BitPivotShouldRespectGap()
    {
        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.Gap, "2rem");
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "A"));
        });

        Assert.IsTrue(component.Find(".bit-pvt").GetAttribute("style")!.Contains("--bit-pvt-gap:2rem"));
    }

    [TestMethod]
    public void BitPivotOnChangingShouldBeAbleToCallTheChangeOff()
    {
        var changed = new List<string?>();

        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.OnChanging, (BitPivotChangeArgs args) => args.Cancel = args.Item.HeaderText == "B");
            parameters.Add(p => p.OnChange, (BitPivotItem i) => changed.Add(i.HeaderText));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "A"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "B"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "C"));
        });

        component.FindAll("[role=tab]")[1].Click();

        // A change that is called off never happens, so it never reaches OnChange either.
        Assert.AreEqual("true", component.FindAll("[role=tab]")[0].GetAttribute("aria-selected"));
        Assert.AreEqual(0, changed.Count);

        component.FindAll("[role=tab]")[2].Click();

        Assert.AreEqual("true", component.FindAll("[role=tab]")[2].GetAttribute("aria-selected"));
        Assert.AreEqual(1, changed.Count);
        Assert.AreEqual("C", changed[0]);
    }

    [TestMethod]
    public void BitPivotOnChangingShouldSendABoundKeyBackWhenItCallsTheChangeOff()
    {
        var key = "a";

        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Bind(p => p.SelectedKey, key, v => key = v!);
            parameters.Add(p => p.OnChanging, (BitPivotChangeArgs args) => args.Cancel = true);
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.Key, "a"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.Key, "b"));
        });

        key = "b";
        component.Render(parameters => parameters.Bind(p => p.SelectedKey, key, v => key = v!));

        Assert.AreEqual("a", key);
        Assert.AreEqual("true", component.FindAll("[role=tab]")[0].GetAttribute("aria-selected"));
    }

    [TestMethod]
    public void BitPivotShouldHonorAKeyPointingAtATabThatIsAddedInTheSameRender()
    {
        var tabs = new List<string> { "a", "b" };
        var key = "a";

        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Bind(p => p.SelectedKey, key, v => key = v!);
            parameters.AddChildContent(builder =>
            {
                foreach (var tab in tabs)
                {
                    AddItem(builder, 0, tab);
                }
            });
        });

        // Adding a tab and selecting it is one gesture, so the key reaches the pivot before the tab does.
        tabs.Add("c");
        key = "c";
        component.Render(parameters => parameters.Bind(p => p.SelectedKey, key, v => key = v!));

        // The key is left alone rather than being sent back to the tab that was selected before it.
        Assert.AreEqual("c", key);
        Assert.AreEqual(3, component.FindAll("[role=tab]").Count);
        Assert.AreEqual("true", component.FindAll("[role=tab]")[2].GetAttribute("aria-selected"));
    }

    [TestMethod]
    public void BitPivotShouldStillSendBackABoundKeyThatNoTabEverAnswersTo()
    {
        var key = "a";

        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Bind(p => p.SelectedKey, key, v => key = v!);
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.Key, "a"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.Key, "b"));
        });

        key = "nothing";
        component.Render(parameters => parameters.Bind(p => p.SelectedKey, key, v => key = v!));

        Assert.AreEqual("a", key);
        Assert.AreEqual("true", component.FindAll("[role=tab]")[0].GetAttribute("aria-selected"));
    }

    [TestMethod]
    public void BitPivotShouldNotLetAKeyPointAtATabThatIsNotShown()
    {
        var key = "a";

        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Bind(p => p.SelectedKey, key, v => key = v!);
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.Key, "a"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.Key, "b").Add(i => i.Visibility, BitVisibility.Collapsed));
        });

        key = "b";
        component.Render(parameters => parameters.Bind(p => p.SelectedKey, key, v => key = v!));

        Assert.AreEqual("a", key);
        Assert.AreEqual("true", component.FindAll("[role=tab]")[0].GetAttribute("aria-selected"));
    }

    [TestMethod]
    public async Task BitPivotSelectItemByKeyShouldSelectTheItemItCanAndRefuseTheOnesItCannot()
    {
        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.Key, "a"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.Key, "b"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.Key, "c").Add(i => i.Disabled, true));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.Key, "d").Add(i => i.Visibility, BitVisibility.Collapsed));
        });

        await component.InvokeAsync(() => component.Instance.SelectItemByKey("b"));
        Assert.AreEqual("b", component.Instance.SelectedItem?.Key);

        await component.InvokeAsync(() => component.Instance.SelectItemByKey("c"));
        Assert.AreEqual("b", component.Instance.SelectedItem?.Key);

        await component.InvokeAsync(() => component.Instance.SelectItemByKey("d"));
        Assert.AreEqual("b", component.Instance.SelectedItem?.Key);

        await component.InvokeAsync(() => component.Instance.SelectItemByKey("nothing"));
        Assert.AreEqual("b", component.Instance.SelectedItem?.Key);
    }

    [TestMethod]
    public void BitPivotDisabledShouldTurnOffTheAffordancesOfItsHeaderAsWell()
    {
        var slide = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.Disabled, true);
            parameters.Add(p => p.Addable, true);
            parameters.Add(p => p.OverflowBehavior, BitPivotOverflowBehavior.Slide);
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "A"));
        });

        Assert.IsTrue(slide.Find(".bit-pvt-spv").HasAttribute("disabled"));
        Assert.IsTrue(slide.Find(".bit-pvt-snx").HasAttribute("disabled"));
        Assert.IsTrue(slide.Find(".bit-pvt-abt").HasAttribute("disabled"));

        var menu = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.Disabled, true);
            parameters.Add(p => p.OverflowBehavior, BitPivotOverflowBehavior.Menu);
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "A"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "B"));
        });

        menu.InvokeAsync(() => menu.Instance.OnSetOverflowItems(Json<int[]>([1])));

        Assert.IsTrue(menu.Find(".bit-pvt-mor").HasAttribute("disabled"));

        // The menu of a disabled pivot stays shut whatever reaches the button that opens it.
        menu.Find(".bit-pvt-mor").Click();
        Assert.AreEqual("false", menu.Find(".bit-pvt-mor").GetAttribute("aria-expanded"));

        menu.Find(".bit-pvt-mor").KeyDown("ArrowDown");
        Assert.AreEqual("false", menu.Find(".bit-pvt-mor").GetAttribute("aria-expanded"));
    }

    [TestMethod]
    public void BitPivotOverflowMenuShouldCloseOnTabAndOnAClickAway()
    {
        var component = RenderOverflowPivot();

        component.Find(".bit-pvt-mor").Click();
        Assert.AreEqual("true", component.Find(".bit-pvt-mor").GetAttribute("aria-expanded"));

        // Closing the menu takes the element the focus is on out of the page, so Tab hands it back to
        // the button rather than letting it drop to the document body.
        component.Find(".bit-pvt-mnc").KeyDown("Tab");
        Assert.AreEqual("false", component.Find(".bit-pvt-mor").GetAttribute("aria-expanded"));

        component.Find(".bit-pvt-mor").Click();
        component.Find(".bit-pvt-ovl").Click();
        Assert.AreEqual("false", component.Find(".bit-pvt-mor").GetAttribute("aria-expanded"));
    }

    [TestMethod]
    public void BitPivotShouldNameTheDismissButtonOfATabThatHasNoHeaderTextOfItsOwn()
    {
        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.Dismissible, true);
            parameters.AddChildContent<BitPivotItem>(p => p
                .Add(i => i.AriaLabel, "The first tab")
                .Add(i => i.Header, (RenderFragment)(builder => builder.AddMarkupContent(0, "<span>A</span>"))));
            parameters.AddChildContent<BitPivotItem>(p => p
                .Add(i => i.Header, (RenderFragment)(builder => builder.AddMarkupContent(0, "<span>B</span>"))));
        });

        var tabs = component.FindAll("[role=tab]");

        Assert.AreEqual("Remove The first tab", DismissHint(component, tabs[0]));

        // Nothing names the second one, so the label falls back to the title of the button itself
        // rather than reading as a Remove with nothing after it.
        Assert.AreEqual("Remove", DismissHint(component, tabs[1]));
    }

    [TestMethod]
    public void BitPivotShouldStepOverATabThatIsNotShownWhileReorderingFromTheKeyboard()
    {
        var moves = new List<(int, int)>();

        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.Reorderable, true);
            parameters.Add(p => p.OnItemReorder, (BitPivotReorderEventArgs a) => moves.Add((a.OldIndex, a.NewIndex)));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "A"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "B").Add(i => i.Visibility, BitVisibility.Collapsed));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "C"));
        });

        component.Find(".bit-pvt-hct").KeyDown(Key.Right + Key.Control);

        // The hidden tab is not a place in the header, so the move lands on the one after it.
        Assert.AreEqual(1, moves.Count);
        Assert.AreEqual((0, 2), moves[0]);
    }

    [TestMethod]
    public void BitPivotShouldBringTheTabItStartsOnIntoView()
    {
        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.OverflowBehavior, BitPivotOverflowBehavior.Scroll);
            parameters.Add(p => p.DefaultSelectedKey, "c");
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.Key, "a"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.Key, "b"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.Key, "c"));
        });

        // The tab the pivot starts on can be one that is scrolled out of sight, so it is asked for.
        Assert.AreEqual("c", component.Instance.SelectedItem?.Key);
        Assert.IsTrue(Context.JSInterop.Invocations["BitBlazorUI.Pivot.scrollToItem"].Count > 0);
    }


    [TestMethod]
    public void BitPivotShouldSuppressTheDefaultOfTheKeysItNavigatesWithInTheBrowser()
    {
        // Blazor applies its preventDefault directive from the render that follows the key, so the first
        // press of each of them would scroll the page anyway and the flag it left standing would swallow
        // the Tab that leaves the header. A listener of the browser's own is what suppresses them, and
        // only the keys the header actually takes are handed to it.
        RenderPivot(2);

        CollectionAssert.AreEqual(new[] { " ", "Home", "End" }, LastPreventedKeys());

        RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.Placement, BitPlacement.Start);
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "A"));
        });

        // The vertical arrows are the ones a vertical header navigates with.
        CollectionAssert.AreEqual(new[] { " ", "Home", "End", "ArrowUp", "ArrowDown" }, LastPreventedKeys());

        RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.Navigable, false);
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "A"));
        });

        // Nothing navigates a header that is not navigable, so only the key that activates the focused
        // tab is left to suppress.
        CollectionAssert.AreEqual(new[] { " " }, LastPreventedKeys());
    }

    [TestMethod]
    public void BitPivotOverflowMenuShouldKeepTrackOfTheFoldedTabsAcrossAnItemGoingAway()
    {
        var showSecond = true;

        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.OverflowBehavior, BitPivotOverflowBehavior.Menu);
            parameters.AddChildContent(builder =>
            {
                AddItem(builder, 0, "a");

                if (showSecond)
                {
                    AddItem(builder, 10, "b");
                }

                AddItem(builder, 20, "c");
                AddItem(builder, 30, "d");
            });
        });

        // The header the JS half measured is the one that still holds the second tab.
        component.InvokeAsync(() => component.Instance.OnSetOverflowItems(Json<int[]>([2, 3])));

        Assert.AreEqual("c,d", string.Join(",", component.FindAll(".bit-pvt-mni").Select(b => b.TextContent.Trim())));

        showSecond = false;
        component.Render();

        // The item is unregistered as it is disposed, which lands after the render that dropped it, so
        // what the fold has become is what the render after that one draws.
        component.Render();

        // The indexes address whichever tab has taken that place in the list now, so the fold is kept on
        // the items themselves rather than on the places they happened to be measured in.
        Assert.AreEqual("c,d", string.Join(",", component.FindAll(".bit-pvt-mni").Select(b => b.TextContent.Trim())));

        var tabs = component.FindAll("[role=tab]");

        Assert.AreEqual(3, tabs.Count);
        Assert.AreEqual("0", tabs[0].GetAttribute("tabindex"));
        Assert.AreEqual("-1", tabs[1].GetAttribute("tabindex"));
        Assert.AreEqual("-1", tabs[2].GetAttribute("tabindex"));
    }

    [TestMethod]
    public void BitPivotOverflowMenuShouldRefuseATabThatIsNotShownAnymore()
    {
        var hideThird = false;

        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.OverflowBehavior, BitPivotOverflowBehavior.Menu);
            parameters.AddChildContent(builder =>
            {
                AddItem(builder, 0, "a");
                AddItem(builder, 10, "b");

                builder.OpenComponent<BitPivotItem>(20);
                builder.SetKey("c");
                builder.AddComponentParameter(21, nameof(BitPivotItem.Key), "c");
                builder.AddComponentParameter(22, nameof(BitPivotItem.HeaderText), "c");
                builder.AddComponentParameter(23, nameof(BitPivotItem.Visibility), hideThird ? BitVisibility.Hidden : BitVisibility.Visible);
                builder.CloseComponent();

                AddItem(builder, 30, "d");
            });
        });

        component.InvokeAsync(() => component.Instance.OnSetOverflowItems(Json<int[]>([2, 3])));

        hideThird = true;
        component.Render();

        component.FindAll(".bit-pvt-mni")[0].Click();

        // A tab that is not shown cannot take the selection from the menu any more than it can from the
        // bound key, which would otherwise leave the pivot showing the panel of a hidden tab.
        Assert.AreEqual("a", component.Instance.SelectedItem?.Key);
    }

    [TestMethod]
    public void BitPivotOverflowMenuShouldTakeTheNewFoldFromTheRefreshItAsksFor()
    {
        var component = RenderOverflowPivot();

        component.Find(".bit-pvt-mor").Click();

        Assert.AreEqual(2, component.FindAll(".bit-pvt-mni").Count);

        // Selecting a folded tab can leave the header with room for all of its tabs again, and the
        // refresh reports that on the call itself rather than a turn later on its callback: it is what
        // says whether the button that held the menu is still there to take the focus back.
        Context.JSInterop.Setup<JsonElement>("BitBlazorUI.Pivot.refresh", _ => true).SetResult(Json<int[]>([]));

        component.FindAll(".bit-pvt-mni")[0].Click();

        Assert.AreEqual(0, component.FindAll(".bit-pvt-mni").Count);
        Assert.AreEqual("C", component.Instance.SelectedItem?.HeaderText);
    }

    [TestMethod]
    public void BitPivotOverflowMenuShouldPointAtAnItemItHasActuallyRendered()
    {
        var showLast = true;

        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.OverflowBehavior, BitPivotOverflowBehavior.Menu);
            parameters.AddChildContent(builder =>
            {
                AddItem(builder, 0, "a");
                AddItem(builder, 10, "b");
                AddItem(builder, 20, "c");

                if (showLast)
                {
                    AddItem(builder, 30, "d");
                }
            });
        });

        component.InvokeAsync(() => component.Instance.OnSetOverflowItems(Json<int[]>([2, 3])));

        component.Find(".bit-pvt-mor").Click();
        component.Find(".bit-pvt-mnc").KeyDown("ArrowDown");

        Assert.AreEqual(component.FindAll(".bit-pvt-mni")[1].Id, component.Find(".bit-pvt-mnc").GetAttribute("aria-activedescendant"));

        showLast = false;
        component.Render();

        // The item is unregistered as it is disposed, which lands after the render that dropped it, so
        // what the menu has become is what the render after that one draws.
        component.Render();

        var active = component.Find(".bit-pvt-mnc").GetAttribute("aria-activedescendant");

        // The menu the last folded tab left is one item shorter, and an aria-activedescendant naming a
        // button that was never rendered points a screen reader at nothing at all.
        Assert.IsFalse(string.IsNullOrEmpty(active));
        Assert.IsTrue(component.FindAll(".bit-pvt-mni").Any(b => b.Id == active));
    }

    [TestMethod]
    public void BitPivotShouldEndTheWholeDragWhenTheTabItIsOverGoesAway()
    {
        var showLast = true;

        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.Reorderable, true);
            parameters.Add(p => p.OnItemReorder, (BitPivotReorderEventArgs a) => { });
            parameters.AddChildContent(builder =>
            {
                AddItem(builder, 0, "a");
                AddItem(builder, 10, "b");

                if (showLast)
                {
                    AddItem(builder, 20, "c");
                }
            });
        });

        var tabs = component.FindAll("[role=tab]");

        tabs[0].DragStart();
        tabs[2].DragEnter();

        Assert.IsTrue(component.FindAll("[role=tab]")[0].ClassList.Contains("bit-pvti-drg"));
        Assert.IsTrue(component.FindAll("[role=tab]")[2].ClassList.Contains("bit-pvti-dro"));

        showLast = false;
        component.Render();

        // The tab the drop was going to land on is gone, so the drag it was half of goes with it rather
        // than leaving the header painting the other half of one that cannot be finished.
        tabs = component.FindAll("[role=tab]");

        Assert.IsFalse(tabs[0].ClassList.Contains("bit-pvti-drg"));
        Assert.IsFalse(tabs[1].ClassList.Contains("bit-pvti-dro"));
    }


    [TestMethod]
    public void BitPivotOverflowButtonShouldSitBesideTheTablistRatherThanInIt()
    {
        var component = RenderOverflowPivot();

        // A tablist owns tabs and nothing else, so the menu button that holds the folded ones is its sibling.
        var tablist = component.Find("[role=tablist]");

        Assert.IsTrue(tablist.Children.All(c => c.GetAttribute("role") == "tab"));
        Assert.IsNull(tablist.QuerySelector(".bit-pvt-mor"));
        Assert.IsTrue(component.Find(".bit-pvt-mor").ParentElement!.ClassList.Contains("bit-pvt-hwr"));
    }

    [TestMethod]
    public void BitPivotDisabledShouldMarkEveryTabAsDisabled()
    {
        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.Disabled, true);
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "A"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "B"));
        });

        Assert.IsTrue(component.FindAll("[role=tab]").All(t => t.GetAttribute("aria-disabled") == "true"));

        // Turning the pivot back on reaches tabs whose own parameters have not changed at all.
        component.Render(parameters => parameters.Add(p => p.Disabled, false));

        Assert.IsTrue(component.FindAll("[role=tab]").All(t => t.HasAttribute("aria-disabled") is false));
    }

    [TestMethod]
    public void BitPivotItemsShouldCarryTheIconContainerClass()
    {
        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.AddChildContent<BitPivotItem>(p =>
            {
                p.Add(i => i.HeaderText, "A");
                p.Add(i => i.IconName, "Home");
            });
        });

        Assert.IsNotNull(component.Find(".bit-pvti-icn > i.bit-icon--Home"));
    }

    [TestMethod]
    public void BitPivotParamsShouldHaveCorrectParamName()
    {
        Assert.AreEqual($"{nameof(BitParams)}.{nameof(BitPivot)}", BitPivotParams.ParamName);

        var @params = new BitPivotParams();

        Assert.IsInstanceOfType<IBitComponentParams>(@params);
        Assert.AreEqual(BitPivotParams.ParamName, @params.Name);
    }

    [TestMethod]
    public void BitPivotShouldApplyCascadingParameters()
    {
        var @params = new BitPivotParams
        {
            Color = BitColor.Success,
            HeaderType = BitPivotHeaderType.Tab,
            Size = BitSize.Large,
            Placement = BitPlacement.Start,
            OverflowBehavior = BitPivotOverflowBehavior.Wrap,
            FullWidth = true,
            Stacked = true,
            Dismissible = true,
            Gap = "3px",
            Alignment = BitAlignment.Center,
            Class = "cascaded",
        };

        var component = RenderComponent<BitParams>(p =>
        {
            p.Add(x => x.Parameters, [@params]);
            p.AddChildContent(builder =>
            {
                builder.OpenComponent<BitPivot>(0);
                builder.AddComponentParameter(1, nameof(BitPivot.ChildContent), (RenderFragment)(b => AddItem(b, 0, "A")));
                builder.CloseComponent();
            });
        });

        var root = component.Find(".bit-pvt");

        foreach (var expected in new[] { "bit-pvt-suc", "bit-pvt-tab", "bit-pvt-lg", "bit-pvt-sta", "bit-pvt-wrp", "bit-pvt-fwd", "bit-pvt-stk", "bit-pvt-dsm", "cascaded" })
        {
            Assert.IsTrue(root.ClassList.Contains(expected), $"{expected} is missing.");
        }

        StringAssert.Contains(root.GetAttribute("style"), "--bit-pvt-gap:3px");
        StringAssert.Contains(root.GetAttribute("style"), "--bit-pvt-hal:center");
        Assert.AreEqual("vertical", component.Find("[role=tablist]").GetAttribute("aria-orientation"));
        Assert.IsNotNull(component.Find(".bit-pvti-dbt"));
    }

    [TestMethod]
    public void BitPivotDirectParametersShouldOverrideCascadingParameters()
    {
        var @params = new BitPivotParams
        {
            Color = BitColor.Error,
            HeaderType = BitPivotHeaderType.Tab,
            Navigable = false,
        };

        var component = RenderComponent<BitParams>(p =>
        {
            p.Add(x => x.Parameters, [@params]);
            p.AddChildContent(builder =>
            {
                builder.OpenComponent<BitPivot>(0);
                builder.AddComponentParameter(1, nameof(BitPivot.Color), (BitColor?)BitColor.Info);
                builder.AddComponentParameter(2, nameof(BitPivot.Navigable), true);
                builder.AddComponentParameter(3, nameof(BitPivot.ChildContent), (RenderFragment)(b =>
                {
                    AddItem(b, 0, "A");
                    AddItem(b, 10, "B");
                }));
                builder.CloseComponent();
            });
        });

        var root = component.Find(".bit-pvt");

        Assert.IsTrue(root.ClassList.Contains("bit-pvt-inf"));
        Assert.IsFalse(root.ClassList.Contains("bit-pvt-err"));
        Assert.IsTrue(root.ClassList.Contains("bit-pvt-tab"));

        // Navigable kept its own true, so the header is still a single tab stop.
        var tabs = component.FindAll("[role=tab]");
        Assert.AreEqual("0", tabs[0].GetAttribute("tabindex"));
        Assert.AreEqual("-1", tabs[1].GetAttribute("tabindex"));
    }

    [TestMethod]
    public void BitPivotParamsUpdateParametersShouldSetAllProperties()
    {
        var classes = new BitPivotClassStyles { Root = "custom-root" };
        var styles = new BitPivotClassStyles { Root = "color: red;" };
        var icon = BitIconInfo.Css("fa fa-x");

        var @params = new BitPivotParams
        {
            Addable = true,
            AddAriaLabel = "New",
            AddIcon = icon,
            AddIconName = "Add",
            AddTitle = "New tab",
            Alignment = BitAlignment.End,
            AutoHideSlideButtons = true,
            Classes = classes,
            Color = BitColor.Warning,
            Dismissible = true,
            DismissAriaLabelFormat = "Close {0}",
            DismissIcon = icon,
            DismissIconName = "Cancel",
            DismissTitle = "Close",
            FullWidth = true,
            Gap = "4px",
            HeaderOnly = true,
            HeaderType = BitPivotHeaderType.Tab,
            KeepMounted = true,
            Loop = false,
            MountAll = true,
            Navigable = false,
            NextAriaLabel = "Forward",
            NextIcon = icon,
            NextIconName = "Forward",
            OverflowAriaLabel = "Others",
            OverflowBehavior = BitPivotOverflowBehavior.Slide,
            OverflowIcon = icon,
            OverflowIconName = "More",
            Placement = BitPlacement.Bottom,
            PreviousAriaLabel = "Back",
            PreviousIcon = icon,
            PreviousIconName = "Back",
            Reorderable = true,
            SelectOnFocus = true,
            Size = BitSize.Small,
            Stacked = true,
            Styles = styles,
            AriaLabel = "Sections",
            Disabled = true,
        };

        var pivot = new BitPivot();

        @params.UpdateParameters(pivot);

        Assert.IsTrue(pivot.Addable);
        Assert.AreEqual("New", pivot.AddAriaLabel);
        Assert.AreSame(icon, pivot.AddIcon);
        Assert.AreEqual("Add", pivot.AddIconName);
        Assert.AreEqual("New tab", pivot.AddTitle);
        Assert.AreEqual(BitAlignment.End, pivot.Alignment);
        Assert.IsTrue(pivot.AutoHideSlideButtons);
        Assert.AreSame(classes, pivot.Classes);
        Assert.AreEqual(BitColor.Warning, pivot.Color);
        Assert.IsTrue(pivot.Dismissible);
        Assert.AreEqual("Close {0}", pivot.DismissAriaLabelFormat);
        Assert.AreSame(icon, pivot.DismissIcon);
        Assert.AreEqual("Cancel", pivot.DismissIconName);
        Assert.AreEqual("Close", pivot.DismissTitle);
        Assert.IsTrue(pivot.FullWidth);
        Assert.AreEqual("4px", pivot.Gap);
        Assert.IsTrue(pivot.HeaderOnly);
        Assert.AreEqual(BitPivotHeaderType.Tab, pivot.HeaderType);
        Assert.IsTrue(pivot.KeepMounted);
        Assert.IsFalse(pivot.Loop);
        Assert.IsTrue(pivot.MountAll);
        Assert.IsFalse(pivot.Navigable);
        Assert.AreEqual("Forward", pivot.NextAriaLabel);
        Assert.AreSame(icon, pivot.NextIcon);
        Assert.AreEqual("Forward", pivot.NextIconName);
        Assert.AreEqual("Others", pivot.OverflowAriaLabel);
        Assert.AreEqual(BitPivotOverflowBehavior.Slide, pivot.OverflowBehavior);
        Assert.AreSame(icon, pivot.OverflowIcon);
        Assert.AreEqual("More", pivot.OverflowIconName);
        Assert.AreEqual(BitPlacement.Bottom, pivot.Placement);
        Assert.AreEqual("Back", pivot.PreviousAriaLabel);
        Assert.AreSame(icon, pivot.PreviousIcon);
        Assert.AreEqual("Back", pivot.PreviousIconName);
        Assert.IsTrue(pivot.Reorderable);
        Assert.IsTrue(pivot.SelectOnFocus);
        Assert.AreEqual(BitSize.Small, pivot.Size);
        Assert.IsTrue(pivot.Stacked);
        Assert.AreSame(styles, pivot.Styles);
        Assert.AreEqual("Sections", pivot.AriaLabel);
        Assert.IsTrue(pivot.Disabled);
    }

    [TestMethod]
    public void BitPivotParamsShouldCoverEveryGroupParameterOfThePivot()
    {
        // Everything that belongs to a single pivot rather than to a group of them is left out on purpose.
        var excluded = new HashSet<string>
        {
            nameof(BitPivot.AriaLabelledBy),
            nameof(BitPivot.CascadingParameters),
            nameof(BitPivot.ChildContent),
            nameof(BitPivot.DefaultSelectedKey),
            nameof(BitPivot.HeaderEnd),
            nameof(BitPivot.HeaderStart),
            nameof(BitPivot.OnAdd),
            nameof(BitPivot.OnChange),
            nameof(BitPivot.OnChanging),
            nameof(BitPivot.OnItemClick),
            nameof(BitPivot.OnItemDismiss),
            nameof(BitPivot.OnItemReorder),
            nameof(BitPivot.SelectedKey),
            nameof(BitPivot.SelectedKeyChanged),
        };

        const System.Reflection.BindingFlags declaredPublic = System.Reflection.BindingFlags.Public
                                                            | System.Reflection.BindingFlags.Instance
                                                            | System.Reflection.BindingFlags.DeclaredOnly;

        var pivotParameters = typeof(BitPivot)
            .GetProperties(declaredPublic)
            .Where(p => p.IsDefined(typeof(ParameterAttribute), true) || p.IsDefined(typeof(CascadingParameterAttribute), true))
            .Select(p => p.Name)
            .Where(n => excluded.Contains(n) is false)
            .ToList();

        var paramsProperties = typeof(BitPivotParams)
            .GetProperties(declaredPublic)
            .Select(p => p.Name)
            .Where(n => n != nameof(BitPivotParams.Name))
            .ToList();

        CollectionAssert.AreEquivalent(pivotParameters, paramsProperties);
    }


    private string[] LastPreventedKeys()
    {
        return (string[])Context.JSInterop.Invocations["BitBlazorUI.Pivot.setupKeys"].Last().Arguments[1]!;
    }

    private static void AddItem(RenderTreeBuilder builder, int sequence, string key, string? id = null)
    {
        builder.OpenComponent<BitPivotItem>(sequence);
        builder.SetKey(key);
        builder.AddComponentParameter(sequence + 1, nameof(BitPivotItem.Id), id ?? key);
        builder.AddComponentParameter(sequence + 2, nameof(BitPivotItem.Key), key);
        builder.AddComponentParameter(sequence + 3, nameof(BitPivotItem.HeaderText), key);
        builder.CloseComponent();
    }

    [TestMethod]
    public void BitPivotItemsShouldAnnounceTheirPositionInTheSetOfShownTabs()
    {
        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "A"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "B").Add(i => i.Visibility, BitVisibility.Collapsed));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "C"));
        });

        var tabs = component.FindAll("[role=tab]");

        Assert.AreEqual("1", tabs[0].GetAttribute("aria-posinset"));
        Assert.AreEqual("2", tabs[0].GetAttribute("aria-setsize"));

        // A tab the pivot hides is not part of the set, and the ones after it close the gap.
        Assert.IsNull(tabs[1].GetAttribute("aria-posinset"));
        Assert.IsNull(tabs[1].GetAttribute("aria-setsize"));

        Assert.AreEqual("2", tabs[2].GetAttribute("aria-posinset"));
        Assert.AreEqual("2", tabs[2].GetAttribute("aria-setsize"));
    }

    [TestMethod]
    public void BitPivotItemsShouldKeepCountingTheTabsFoldedIntoTheOverflowMenu()
    {
        var component = RenderOverflowPivot();

        var tabs = component.FindAll("[role=tab]");

        // The folded tabs are out of the accessibility tree, so the count a screen reader works out from the
        // header alone would be two; the pivot states the four it actually has.
        Assert.AreEqual("4", tabs[0].GetAttribute("aria-setsize"));
        Assert.AreEqual("1", tabs[0].GetAttribute("aria-posinset"));
        Assert.AreEqual("4", tabs[3].GetAttribute("aria-posinset"));
    }

    [TestMethod]
    public void BitPivotItemsShouldRecountWhenATabIsHidden()
    {
        var component = RenderPivot(3);

        var second = component.FindComponents<BitPivotItem>()[1];
        second.Render(p => p.Add(i => i.Visibility, BitVisibility.Collapsed));

        var tabs = component.FindAll("[role=tab]");

        Assert.AreEqual("2", tabs[0].GetAttribute("aria-setsize"));
        Assert.AreEqual("2", tabs[2].GetAttribute("aria-posinset"));
    }

    [TestMethod]
    public void BitPivotItemsShouldAnnounceTheKeysThatDismissAndMoveThem()
    {
        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.Dismissible, true);
            parameters.Add(p => p.OnItemDismiss, (BitPivotItem _) => { });
            parameters.Add(p => p.Reorderable, true);
            parameters.Add(p => p.OnItemReorder, (BitPivotReorderEventArgs _) => { });
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "A"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "B").Add(i => i.Dismissible, false).Add(i => i.Reorderable, false));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "C").Add(i => i.Disabled, true));
        });

        var tabs = component.FindAll("[role=tab]");

        Assert.AreEqual("Delete Control+ArrowLeft Control+ArrowRight", tabs[0].GetAttribute("aria-keyshortcuts"));

        // Neither dismissible nor movable, and a disabled tab can do neither.
        Assert.IsNull(tabs[1].GetAttribute("aria-keyshortcuts"));
        Assert.IsNull(tabs[2].GetAttribute("aria-keyshortcuts"));
    }

    [TestMethod]
    public void BitPivotItemsShouldAnnounceTheVerticalArrowsOfAVerticalHeader()
    {
        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.Placement, BitPlacement.Start);
            parameters.Add(p => p.Reorderable, true);
            parameters.Add(p => p.OnItemReorder, (BitPivotReorderEventArgs _) => { });
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "A"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "B"));
        });

        Assert.AreEqual("Control+ArrowUp Control+ArrowDown", component.Find("[role=tab]").GetAttribute("aria-keyshortcuts"));
    }

    [TestMethod]
    public void BitPivotItemsShouldFollowThePivotParametersTheyRenderFrom()
    {
        // Items with nothing but simple parameters are not rendered again by the render of the pivot, so the
        // pivot has to ask them to when a parameter of its own that they render from changes.
        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.Reorderable, true);
            parameters.Add(p => p.OnItemReorder, (BitPivotReorderEventArgs _) => { });
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "A"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "B"));
        });

        Assert.AreEqual("Control+ArrowLeft Control+ArrowRight", component.Find("[role=tab]").GetAttribute("aria-keyshortcuts"));

        component.Render(p => p.Add(x => x.Placement, BitPlacement.Start));

        Assert.AreEqual("Control+ArrowUp Control+ArrowDown", component.Find("[role=tab]").GetAttribute("aria-keyshortcuts"));

        component.Render(p => p
            .Add(x => x.Dismissible, true)
            .Add(x => x.OnItemDismiss, (BitPivotItem _) => { }));

        Assert.AreEqual("Delete Control+ArrowUp Control+ArrowDown", component.Find("[role=tab]").GetAttribute("aria-keyshortcuts"));

        component.Render(p => p.Add(x => x.Reorderable, false));

        var tab = component.Find("[role=tab]");
        Assert.AreEqual("Delete", tab.GetAttribute("aria-keyshortcuts"));
        Assert.IsNull(tab.GetAttribute("draggable"));
    }

    [TestMethod]
    public void BitPivotItemsShouldAnnounceTheirPlaceAfterTheListChanges()
    {
        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "A"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "B"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "C"));
        });

        var first = component.FindComponents<BitPivotItem>()[0];
        first.Render(p => p.Add(i => i.Visibility, BitVisibility.Collapsed));

        var tabs = component.FindAll("[role=tab]");

        Assert.IsNull(tabs[0].GetAttribute("aria-posinset"));
        Assert.AreEqual("1", tabs[1].GetAttribute("aria-posinset"));
        Assert.AreEqual("2", tabs[2].GetAttribute("aria-posinset"));
        Assert.AreEqual("2", tabs[2].GetAttribute("aria-setsize"));

        first.Render(p => p.Add(i => i.Visibility, BitVisibility.Visible));

        tabs = component.FindAll("[role=tab]");

        Assert.AreEqual("1", tabs[0].GetAttribute("aria-posinset"));
        Assert.AreEqual("3", tabs[2].GetAttribute("aria-posinset"));
        Assert.AreEqual("3", tabs[2].GetAttribute("aria-setsize"));
    }

    [TestMethod,
         DataRow(BitPlacement.Top, true),
         DataRow(BitPlacement.Start, false)
    ]
    public void BitPivotSlideButtonsShouldMirrorTheirArrowsInARightToLeftLayout(BitPlacement position, bool mirrored)
    {
        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.Placement, position);
            parameters.Add(p => p.OverflowBehavior, BitPivotOverflowBehavior.Slide);
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "A"));
        });

        // The arrows are mirrored with exactly what BitIcon's FlipRtl adds to an icon, which is what its
        // stylesheet mirrors a glyph by.
        var plain = RenderComponent<BitIcon>(p => p.Add(i => i.IconName, "ChevronRight")).Find("i").ClassList;
        var flipped = RenderComponent<BitIcon>(p => p.Add(i => i.IconName, "ChevronRight").Add(i => i.FlipRtl, true)).Find("i").ClassList;
        var mirrorClasses = flipped.Except(plain).ToList();

        Assert.IsTrue(mirrorClasses.Count > 0);

        // A horizontal header runs the other way in RTL, a vertical one does not.
        foreach (var icon in component.FindAll(".bit-pvt-sbt i"))
        {
            foreach (var mirrorClass in mirrorClasses)
            {
                Assert.AreEqual(mirrored, icon.ClassList.Contains(mirrorClass));
            }
        }
    }

    [TestMethod]
    public void BitPivotItemsShouldNotAnnounceAMoveNothingHandles()
    {
        // Without an OnItemReorder / OnItemDismiss the keys do nothing, so they are not something to announce.
        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.Reorderable, true);
            parameters.Add(p => p.Dismissible, true);
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "A"));
        });

        Assert.IsNull(component.Find("[role=tab]").GetAttribute("aria-keyshortcuts"));
    }

    // A Menu pivot whose last two items the (unavailable) JS half of the overflow behavior reports as
    // the folded ones, which is the state every assertion about the overflow menu starts from.
    private IRenderedComponent<BitPivot> RenderOverflowPivot()
    {
        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.OverflowBehavior, BitPivotOverflowBehavior.Menu);
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "A"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "B"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "C"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "D"));
        });

        component.InvokeAsync(() => component.Instance.OnSetOverflowItems(Json<int[]>([2, 3])));

        return component;
    }

    private IRenderedComponent<BitPivot> RenderPivot(int count)
    {
        return RenderComponent<BitPivot>(parameters =>
        {
            for (var i = 0; i < count; i++)
            {
                var header = ((char)('A' + i)).ToString();
                parameters.AddChildContent<BitPivotItem>(p => p.Add(item => item.HeaderText, header));
            }
        });
    }

    [TestMethod]
    public void BitPivotItemShouldKeepTheAttributesThePageSplatsOn()
    {
        var component = Context.Render(builder =>
        {
            builder.OpenComponent<BitPivot>(0);
            builder.AddAttribute(1, nameof(BitPivot.ChildContent), (RenderFragment)(items =>
            {
                items.OpenComponent<BitPivotItem>(0);
                items.AddAttribute(1, nameof(BitPivotItem.HeaderText), "Files");
                items.AddAttribute(2, "aria-label", "All files");
                items.AddAttribute(3, "aria-disabled", "true");
                items.AddAttribute(4, "aria-keyshortcuts", "Alt+1");
                items.AddAttribute(5, "draggable", "false");
                items.CloseComponent();
            }));
            builder.CloseComponent();
        });

        var tab = component.Find(".bit-pvti");

        Assert.AreEqual("All files", tab.GetAttribute("aria-label"));
        Assert.AreEqual("true", tab.GetAttribute("aria-disabled"));
        Assert.AreEqual("Alt+1", tab.GetAttribute("aria-keyshortcuts"));
        Assert.AreEqual("false", tab.GetAttribute("draggable"));
    }

    [TestMethod]
    public void BitPivotItemShouldLetASplattedAriaKeyShortcutsReplaceItsOwn()
    {
        // The way it does on a BitButton: the page's shortcuts are the ones written, never joined to the tab's own.
        var component = Context.Render(builder =>
        {
            builder.OpenComponent<BitPivot>(0);
            builder.AddAttribute(1, nameof(BitPivot.OnItemDismiss), EventCallback.Factory.Create<BitPivotItem>(this, _ => { }));
            builder.AddAttribute(2, nameof(BitPivot.ChildContent), (RenderFragment)(items =>
            {
                items.OpenComponent<BitPivotItem>(0);
                items.AddAttribute(1, nameof(BitPivotItem.HeaderText), "Files");
                items.AddAttribute(2, nameof(BitPivotItem.Dismissible), true);
                items.AddAttribute(3, "aria-keyshortcuts", "Delete");
                items.CloseComponent();
            }));
            builder.CloseComponent();
        });

        Assert.AreEqual("Delete", component.Find(".bit-pvti").GetAttribute("aria-keyshortcuts"));
    }

    [TestMethod]
    public void BitPivotShouldLeaveItsSelectionAloneWhileItIsDisposedTogetherWithItsItems()
    {
        // The script answers later, the way it does in a browser: the renderer disposes the items while the pivot
        // is still awaiting its own teardown, before the base class has marked it disposed.
        var dispose = Context.JSInterop.SetupVoid("BitBlazorUI.Pivot.dispose", _ => true);

        var component = RenderComponent<BitPivotTeardownTest>();

        Assert.AreEqual(0, component.Instance.SelectedKeyChanges.Count);

        component.Render(parameters => parameters.Add(p => p.Show, false));

        Assert.AreEqual(1, dispose.Invocations.Count);
        Assert.AreEqual(0, component.Instance.SelectedKeyChanges.Count);
        Assert.AreEqual(0, component.Instance.OnChangeCount);
        Assert.AreEqual("one", component.Instance.SelectedKey);

        dispose.SetVoidResult();
    }

    [TestMethod]
    public void BitPivotShouldStillMoveItsSelectionWhenTheSelectedItemIsRemovedFromAPivotThatStays()
    {
        var component = RenderComponent<BitPivotTeardownTest>();

        component.Render(parameters => parameters.Add(p => p.ShowFirst, false));

        CollectionAssert.AreEqual(new[] { "two" }, component.Instance.SelectedKeyChanges);
        Assert.IsTrue(component.Find(".bit-pvti").ClassList.Contains("bit-pvti-sel"));
    }



    [TestMethod]
    public void BitPivotShouldRenderItsBaseParametersOnTheRoot()
    {
        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.Id, "sections");
            parameters.Add(p => p.Class, "custom");
            parameters.Add(p => p.Style, "margin:1px");
            parameters.Add(p => p.Dir, BitDir.Rtl);
            parameters.Add(p => p.Visibility, BitVisibility.Collapsed);
            parameters.Add(p => p.HtmlAttributes, new Dictionary<string, object> { ["data-test"] = "pivot" });
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "A"));
        });

        var root = component.Find(".bit-pvt");

        Assert.AreEqual("sections", root.Id);
        Assert.IsTrue(root.ClassList.Contains("custom"));
        Assert.IsTrue(root.ClassList.Contains("bit-rtl"));
        Assert.AreEqual("rtl", root.GetAttribute("dir"));
        StringAssert.Contains(root.GetAttribute("style"), "margin:1px");
        StringAssert.Contains(root.GetAttribute("style"), "display:none");
        Assert.AreEqual("pivot", root.GetAttribute("data-test"));
    }

    [TestMethod]
    public void BitPivotDisabledShouldSayItTheSameWayEverywhere()
    {
        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.Disabled, true);
            parameters.Add(p => p.Addable, true);
            parameters.Add(p => p.OverflowBehavior, BitPivotOverflowBehavior.Slide);
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "A"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "B").Add(i => i.Disabled, true));
        });

        // The root carries the one hook for a disabled component, and every native control the pivot renders says it
        // both ways: disabled for :disabled, aria-disabled for the selectors written against the state.
        Assert.IsTrue(component.Find(".bit-pvt").ClassList.Contains("bit-dis"));

        foreach (var selector in new[] { ".bit-pvt-spv", ".bit-pvt-snx", ".bit-pvt-abt" })
        {
            AssertDisabled(component.Find(selector), true);
        }

        // A tab is a div rather than a form control, so it says so through aria-disabled alone (never a disabled
        // attribute HTML does not define on a div); the one disabled on its own also carries its own root hook.
        var tabs = component.FindAll("[role=tab]");

        Assert.IsTrue(tabs.All(t => t.HasAttribute("disabled") is false));
        Assert.IsTrue(tabs.All(t => t.GetAttribute("aria-disabled") == "true"));
        Assert.IsTrue(tabs[1].ClassList.Contains("bit-dis"));

        component.Render(parameters => parameters.Add(p => p.Disabled, false));

        Assert.IsFalse(component.Find(".bit-pvt").ClassList.Contains("bit-dis"));
        AssertDisabled(component.Find(".bit-pvt-abt"), false);
        Assert.IsNull(component.FindAll("[role=tab]")[0].GetAttribute("aria-disabled"));
        Assert.AreEqual("true", component.FindAll("[role=tab]")[1].GetAttribute("aria-disabled"));
    }

    [TestMethod]
    public void BitPivotSlideButtonsShouldFollowTheSlideStateTheScriptReports()
    {
        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.Id, "pv");
            parameters.Add(p => p.OverflowBehavior, BitPivotOverflowBehavior.Slide);
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "A"));
        });

        // Before the script has measured anything there is nothing to slide to, so both buttons are out.
        AssertDisabled(component.Find(".bit-pvt-spv"), true);
        AssertDisabled(component.Find(".bit-pvt-snx"), true);

        component.InvokeAsync(() => component.Instance.OnSetSlideState(true, false, false));
        AssertDisabled(component.Find(".bit-pvt-spv"), false);
        AssertDisabled(component.Find(".bit-pvt-snx"), false);

        // Each button goes out at its own end of the header, both ways at once.
        component.InvokeAsync(() => component.Instance.OnSetSlideState(true, true, false));
        AssertDisabled(component.Find(".bit-pvt-spv"), true);
        AssertDisabled(component.Find(".bit-pvt-snx"), false);

        component.InvokeAsync(() => component.Instance.OnSetSlideState(true, false, true));
        AssertDisabled(component.Find(".bit-pvt-spv"), false);
        AssertDisabled(component.Find(".bit-pvt-snx"), true);

        component.InvokeAsync(() => component.Instance.OnSetSlideState(true, false, false));

        // The buttons ask the script to slide the header, forward and back.
        component.Find(".bit-pvt-snx").Click();
        component.Find(".bit-pvt-spv").Click();

        var slides = Context.JSInterop.Invocations.Where(i => i.Identifier == "BitBlazorUI.Pivot.slide").ToList();

        Assert.AreEqual(2, slides.Count);
        Assert.AreEqual(component.Instance.UniqueId, slides[0].Arguments[0]);
        Assert.AreEqual(true, slides[0].Arguments[1]);
        Assert.AreEqual(component.Instance.UniqueId, slides[1].Arguments[0]);
        Assert.AreEqual(false, slides[1].Arguments[1]);
    }

    [TestMethod]
    public void BitPivotOverflowMenuShouldPairDisabledAndAriaDisabledOnItsControls()
    {
        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.OverflowBehavior, BitPivotOverflowBehavior.Menu);
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "A"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "B").Add(i => i.Disabled, true));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "C"));
        });

        component.InvokeAsync(() => component.Instance.OnSetOverflowItems(Json<int[]>([1, 2])));

        AssertDisabled(component.Find(".bit-pvt-mor"), false);

        var items = component.FindAll(".bit-pvt-mni");

        AssertDisabled(items[0], true);
        AssertDisabled(items[1], false);

        // The menu opens on the first item that can be chosen, stepping over the disabled one.
        component.Find(".bit-pvt-mor").Click();

        Assert.AreEqual(items[1].Id, component.Find(".bit-pvt-mnc").GetAttribute("aria-activedescendant"));

        component.Render(parameters => parameters.Add(p => p.Disabled, true));

        AssertDisabled(component.Find(".bit-pvt-mor"), true);
    }

    [TestMethod]
    public void BitPivotShouldClaimTheEscapeOfItsOpenOverflowMenu()
    {
        var component = RenderOverflowPivot();

        // A closed menu leaves the key to the surface around the pivot.
        Assert.IsFalse(component.Find(".bit-pvt-mnc").HasAttribute("data-bit-esc"));
        Assert.IsFalse(component.Find(".bit-pvt-mor").HasAttribute("data-bit-esc"));

        component.Find(".bit-pvt-mor").Click();

        // Open, the menu and the button that opened it both close it on Escape in .NET, so both claim the press ahead
        // of the surface (see Utils.claimEscape): a dialog around the pivot waits for the next one.
        Assert.AreEqual("claim", component.Find(".bit-pvt-mnc").GetAttribute("data-bit-esc"));
        Assert.AreEqual("claim", component.Find(".bit-pvt-mor").GetAttribute("data-bit-esc"));

        component.Find(".bit-pvt-mnc").KeyDown("Escape");

        Assert.IsFalse(component.Find(".bit-pvt-mnc").HasAttribute("data-bit-esc"));
        Assert.IsFalse(component.Find(".bit-pvt-mor").HasAttribute("data-bit-esc"));
    }

    [TestMethod]
    public void BitPivotOverflowMenuShouldOpenOnTheFoldedTabThatIsSelected()
    {
        var component = RenderOverflowPivot();
        var menuId = component.Find(".bit-pvt-mnc").GetAttribute("id");

        // The up arrow opens the menu from the button on its last item, the way a menu button does.
        component.Find(".bit-pvt-mor").KeyDown("ArrowUp");

        Assert.AreEqual("true", component.Find(".bit-pvt-mor").GetAttribute("aria-expanded"));
        Assert.AreEqual($"{menuId}-1", component.Find(".bit-pvt-mnc").GetAttribute("aria-activedescendant"));

        component.Find(".bit-pvt-mnc").KeyDown("Escape");

        // Opened with nothing folded selected, the menu starts on its first item.
        component.Find(".bit-pvt-mor").Click();

        Assert.AreEqual($"{menuId}-0", component.Find(".bit-pvt-mnc").GetAttribute("aria-activedescendant"));

        component.Find(".bit-pvt-mnc").KeyDown("ArrowDown");
        component.Find(".bit-pvt-mnc").KeyDown("Enter");

        Assert.AreEqual("D", component.Instance.SelectedItem?.HeaderText);

        // Opened again, it starts where the user left it: on the folded tab that holds the selection.
        component.Find(".bit-pvt-mor").Click();

        Assert.AreEqual($"{menuId}-1", component.Find(".bit-pvt-mnc").GetAttribute("aria-activedescendant"));
        Assert.AreEqual("true", component.FindAll(".bit-pvt-mni")[1].GetAttribute("aria-checked"));
    }

    [TestMethod]
    public void BitPivotItemShouldRenderItsBodyOverItsChildContentWithItsOwnClassAndStyle()
    {
        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.Styles, new BitPivotClassStyles { Body = "padding:1px" });
            parameters.AddChildContent<BitPivotItem>(p => p
                .Add(i => i.HeaderText, "A")
                .Add(i => i.BodyClass, "own-body")
                .Add(i => i.BodyStyle, "color:red")
                .Add(i => i.Body, (RenderFragment)(builder => builder.AddMarkupContent(0, "<span id=\"body\">body</span>")))
                .AddChildContent("child"));
        });

        var panel = component.Find("[role=tabpanel]");

        // Body is the alias that wins when both are given.
        Assert.AreEqual(1, panel.QuerySelectorAll("#body").Length);
        Assert.IsFalse(panel.TextContent.Contains("child"));
        Assert.IsTrue(panel.ClassList.Contains("own-body"));
        StringAssert.Contains(panel.GetAttribute("style"), "padding:1px");
        StringAssert.Contains(panel.GetAttribute("style"), "color:red");
    }

    [TestMethod]
    public void BitPivotShouldApplyEveryClassAndStyleOfItsParts()
    {
        var classes = new BitPivotClassStyles
        {
            Root = "c-root",
            Header = "c-header",
            HeaderContainer = "c-container",
            SlideButton = "c-slide",
            OverflowButton = "c-more",
            OverflowCallout = "c-menu",
            OverflowItem = "c-menu-item",
            Body = "c-body",
            HeaderItem = "c-item",
            SelectedItem = "c-selected",
            HeaderItemContent = "c-content",
            HeaderIconContainer = "c-icon-container",
            HeaderIcon = "c-icon",
            HeaderText = "c-text",
            HeaderItemCount = "c-count",
            HeaderStart = "c-start",
            HeaderEnd = "c-end",
            DismissButton = "c-dismiss",
            DismissIcon = "c-dismiss-icon",
            AddButton = "c-add",
            AddIcon = "c-add-icon",
        };

        var styles = new BitPivotClassStyles
        {
            Root = "--s-root:1",
            Header = "--s-header:1",
            HeaderContainer = "--s-container:1",
            SlideButton = "--s-slide:1",
            OverflowButton = "--s-more:1",
            OverflowCallout = "--s-menu:1",
            OverflowItem = "--s-menu-item:1",
            Body = "--s-body:1",
            HeaderItem = "--s-item:1",
            SelectedItem = "--s-selected:1",
            HeaderItemContent = "--s-content:1",
            HeaderIconContainer = "--s-icon-container:1",
            HeaderIcon = "--s-icon:1",
            HeaderText = "--s-text:1",
            HeaderItemCount = "--s-count:1",
            HeaderStart = "--s-start:1",
            HeaderEnd = "--s-end:1",
            DismissButton = "--s-dismiss:1",
            DismissIcon = "--s-dismiss-icon:1",
            AddButton = "--s-add:1",
            AddIcon = "--s-add-icon:1",
        };

        var menu = RenderDressedPivot(BitPivotOverflowBehavior.Menu, classes, styles);
        menu.InvokeAsync(() => menu.Instance.OnSetOverflowItems(Json<int[]>([1])));

        var tabs = menu.FindAll("[role=tab]");

        var parts = new (string selector, string cssClass, string style)[]
        {
            (".bit-pvt", "c-root", "--s-root:1"),
            (".bit-pvt-hct", "c-header", "--s-header:1"),
            (".bit-pvt-hwr", "c-container", "--s-container:1"),
            (".bit-pvt-mor", "c-more", "--s-more:1"),
            (".bit-pvt-mnc", "c-menu", "--s-menu:1"),
            (".bit-pvt-mni", "c-menu-item", "--s-menu-item:1"),
            ("[role=tabpanel]", "c-body", "--s-body:1"),
            (".bit-pvti-cnt", "c-content", "--s-content:1"),
            (".bit-pvti-icn", "c-icon-container", "--s-icon-container:1"),
            (".bit-pvti-icn > i", "c-icon", "--s-icon:1"),
            (".bit-pvti-txt", "c-text", "--s-text:1"),
            (".bit-pvti-cnr", "c-count", "--s-count:1"),
            (".bit-pvt-hst", "c-start", "--s-start:1"),
            (".bit-pvt-hnd", "c-end", "--s-end:1"),
            (".bit-pvti-dbt", "c-dismiss", "--s-dismiss:1"),
            (".bit-pvti-dsi", "c-dismiss-icon", "--s-dismiss-icon:1"),
            (".bit-pvt-abt", "c-add", "--s-add:1"),
            (".bit-pvt-abt > i", "c-add-icon", "--s-add-icon:1"),
        };

        foreach (var (selector, cssClass, style) in parts)
        {
            var element = menu.Find(selector);

            Assert.IsTrue(element.ClassList.Contains(cssClass), $"{selector} does not carry {cssClass}.");
            StringAssert.Contains(element.GetAttribute("style"), style, $"{selector} does not carry {style}.");
        }

        // Every tab carries the item class and style, the selected one the selected pair on top of it.
        Assert.IsTrue(tabs.All(t => t.ClassList.Contains("c-item")));
        Assert.IsTrue(tabs.All(t => t.GetAttribute("style")!.Contains("--s-item:1")));
        Assert.IsTrue(tabs[0].ClassList.Contains("c-selected"));
        StringAssert.Contains(tabs[0].GetAttribute("style"), "--s-selected:1");
        Assert.IsFalse(tabs[1].ClassList.Contains("c-selected"));
        Assert.IsFalse(tabs[1].GetAttribute("style")!.Contains("--s-selected:1"));

        var slide = RenderDressedPivot(BitPivotOverflowBehavior.Slide, classes, styles);

        foreach (var button in slide.FindAll(".bit-pvt-sbt"))
        {
            Assert.IsTrue(button.ClassList.Contains("c-slide"));
            StringAssert.Contains(button.GetAttribute("style"), "--s-slide:1");
        }
    }

    [TestMethod]
    public void BitPivotShouldPreferEveryIconInfoOverTheIconNameBesideIt()
    {
        var icon = BitIconInfo.Css("ext ext-glyph");

        var menu = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.Addable, true);
            parameters.Add(p => p.AddIcon, icon);
            parameters.Add(p => p.AddIconName, "Add");
            parameters.Add(p => p.Dismissible, true);
            parameters.Add(p => p.DismissIcon, icon);
            parameters.Add(p => p.DismissIconName, "Cancel");
            parameters.Add(p => p.OverflowBehavior, BitPivotOverflowBehavior.Menu);
            parameters.Add(p => p.OverflowIcon, icon);
            parameters.Add(p => p.OverflowIconName, "More");
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "A").Add(i => i.Icon, icon).Add(i => i.IconName, "Home"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "B").Add(i => i.IconName, "Home"));
        });

        // The first tab, the one with the icon info, is folded so that the menu draws its copy of it as well.
        menu.InvokeAsync(() => menu.Instance.OnSetOverflowItems(Json<int[]>([0])));

        foreach (var selector in new[] { ".bit-pvt-abt > i", ".bit-pvti-dsi", ".bit-pvt-mor i", ".bit-pvti-icn > i", ".bit-pvt-mni > i" })
        {
            var glyph = menu.Find(selector);

            Assert.IsTrue(glyph.ClassList.Contains("ext-glyph"), $"{selector} does not draw the icon info.");
            Assert.IsFalse(glyph.ClassList.Any(c => c.StartsWith("bit-icon--")), $"{selector} still draws the icon name.");
        }

        // A name on its own draws the built-in glyph.
        Assert.AreEqual(1, menu.FindAll(".bit-pvti-icn > i.bit-icon--Home").Count);

        var slide = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.OverflowBehavior, BitPivotOverflowBehavior.Slide);
            parameters.Add(p => p.NextIcon, icon);
            parameters.Add(p => p.NextIconName, "ChevronRight");
            parameters.Add(p => p.PreviousIcon, icon);
            parameters.Add(p => p.PreviousIconName, "ChevronLeft");
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "A"));
        });

        Assert.IsTrue(slide.Find(".bit-pvt-spv i").ClassList.Contains("ext-glyph"));
        Assert.IsTrue(slide.Find(".bit-pvt-snx i").ClassList.Contains("ext-glyph"));
    }

    [TestMethod]
    public void BitPivotShouldNameTheDismissButtonsAsItIsAskedTo()
    {
        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.Dismissible, true);
            parameters.Add(p => p.DismissTitle, "Close");
            parameters.Add(p => p.DismissAriaLabelFormat, "Close the {0} tab");
            parameters.Add(p => p.DismissIconName, "ChromeClose");
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "A"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.Header, (RenderFragment)(builder => builder.AddMarkupContent(0, "<b>B</b>"))));
        });

        var buttons = component.FindAll(".bit-pvti-dbt");

        Assert.AreEqual("Close", buttons[0].GetAttribute("title"));
        Assert.AreEqual("Close the A tab", DismissHint(component, component.FindAll("[role=tab]")[0]));
        Assert.AreEqual(1, buttons[0].QuerySelectorAll("i.bit-icon--ChromeClose").Length);

        // With nothing to fill the format with, the title is what names the button.
        Assert.AreEqual("Close", DismissHint(component, component.FindAll("[role=tab]")[1]));
    }

    [TestMethod]
    public void BitPivotItemShouldRaiseItsOwnOnDismissBesideThePivots()
    {
        var own = 0;
        var pivot = 0;

        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.OnItemDismiss, (BitPivotItem _) => pivot++);
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "A").Add(i => i.Dismissible, true).Add(i => i.OnDismiss, () => own++));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "B"));
        });

        // An item that opts in on its own gets its button without the pivot's Dismissible, and announces the key.
        Assert.AreEqual(1, component.FindAll(".bit-pvti-dbt").Count);
        Assert.AreEqual("Delete", component.FindAll("[role=tab]")[0].GetAttribute("aria-keyshortcuts"));

        component.Find(".bit-pvt-hct").KeyDown("Delete");

        Assert.AreEqual(1, own);
        Assert.AreEqual(1, pivot);

        component.Find(".bit-pvti-dbt").Click();

        Assert.AreEqual(2, own);
        Assert.AreEqual(2, pivot);
    }

    [TestMethod]
    public void BitPivotItemShouldReportItsSelectionThroughItsBoundIsSelected()
    {
        var first = true;
        var second = false;

        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "A").Bind(i => i.IsSelected, first, v => first = v));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "B").Bind(i => i.IsSelected, second, v => second = v));
        });

        component.FindAll("[role=tab]")[1].Click();

        Assert.IsFalse(first);
        Assert.IsTrue(second);
        Assert.AreEqual("true", component.FindAll("[role=tab]")[1].GetAttribute("aria-selected"));
    }

    [TestMethod]
    public void BitPivotShouldLeaveTheKeysOfAHeaderTemplateToItsContent()
    {
        var dismissed = 0;

        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.Dismissible, true);
            parameters.Add(p => p.OnItemDismiss, (BitPivotItem _) => dismissed++);
            parameters.AddChildContent<BitPivotItem>(p => p
                .Add(i => i.HeaderText, "A")
                .Add(i => i.Header, (RenderFragment)(builder => builder.AddMarkupContent(0, "<input id=\"name\" />"))));
        });

        // A Delete typed into the input edits its text: the header wrapper stops its propagation, so it reaches no
        // handler at all (which bUnit reports as a missing one) - least of all the tab's; the same key on the tab
        // itself dismisses the tab.
        Assert.ThrowsExactly<MissingEventHandlerException>(() => component.Find("#name").KeyDown("Delete"));
        Assert.IsNotNull(component.Find(".bit-pvti-hdr").GetAttribute("blazor:onkeydown:stoppropagation"));

        Assert.AreEqual(0, dismissed);

        component.Find(".bit-pvt-hct").KeyDown("Delete");

        Assert.AreEqual(1, dismissed);
    }

    [TestMethod]
    public void BitPivotShouldPointATabAtItsPanelOnlyOnceThePanelIsRendered()
    {
        var mountAll = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.MountAll, true);
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "A"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "B"));
        });

        var tabs = mountAll.FindAll("[role=tab]");
        var panels = mountAll.FindAll("[role=tabpanel]");

        Assert.AreEqual(panels[0].Id, tabs[0].GetAttribute("aria-controls"));
        Assert.AreEqual(panels[1].Id, tabs[1].GetAttribute("aria-controls"));
        Assert.AreEqual(tabs[1].Id, panels[1].GetAttribute("aria-labelledby"));

        var keepMounted = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.KeepMounted, true);
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "A"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "B"));
        });

        Assert.IsNull(keepMounted.FindAll("[role=tab]")[1].GetAttribute("aria-controls"));

        keepMounted.FindAll("[role=tab]")[1].Click();
        keepMounted.FindAll("[role=tab]")[0].Click();

        // Shown once, the second tab keeps its panel and keeps pointing at it.
        Assert.AreEqual(2, keepMounted.FindAll("[role=tabpanel]").Count);
        Assert.AreEqual(keepMounted.FindAll("[role=tabpanel]")[1].Id, keepMounted.FindAll("[role=tab]")[1].GetAttribute("aria-controls"));
    }

    [TestMethod,
        DataRow(BitPivotOverflowBehavior.None, false),
        DataRow(BitPivotOverflowBehavior.Scroll, false),
        DataRow(BitPivotOverflowBehavior.Wrap, false),
        DataRow(BitPivotOverflowBehavior.Menu, true),
        DataRow(BitPivotOverflowBehavior.Slide, true)
    ]
    public void BitPivotShouldSetUpItsScriptOnlyWhereTheBehaviorNeedsIt(BitPivotOverflowBehavior behavior, bool needsJs)
    {
        var pivot = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.Id, "pv");
            parameters.Add(p => p.OverflowBehavior, behavior);
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "A"));
        });

        var setups = Context.JSInterop.Invocations.Where(i => i.Identifier == "BitBlazorUI.Pivot.setup").ToList();
        var prevented = Context.JSInterop.Invocations.Where(i => i.Identifier == "BitBlazorUI.Utils.preventDefaultKeys")
                                                     .Select(i => (string)i.Arguments[0]!)
                                                     .ToList();

        Assert.AreEqual(needsJs ? 1 : 0, setups.Count);

        if (needsJs is false)
        {
            Assert.AreEqual(0, prevented.Count);
            return;
        }

        var args = setups[0].Arguments;

        Assert.AreEqual(pivot.Instance.UniqueId, args[0]);
        Assert.AreEqual(behavior is BitPivotOverflowBehavior.Menu, args[3]);
        Assert.AreEqual(behavior is BitPivotOverflowBehavior.Slide, args[4]);
        Assert.AreEqual(false, args[5]);
        Assert.AreEqual(false, args[7]);

        // The keys the menu and the button that opens it navigate with are kept from scrolling the page by the browser.
        if (behavior is BitPivotOverflowBehavior.Menu)
        {
            CollectionAssert.AreEquivalent(new[] { "pv-mnu", "pv-mor" }, prevented);
        }
        else
        {
            Assert.AreEqual(0, prevented.Count);
        }
    }

    [TestMethod]
    public void BitPivotShouldSetUpItsScriptForTheDragOfASingleReorderableItem()
    {
        RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.Placement, BitPlacement.Start);
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "A").Add(i => i.Reorderable, true));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "B"));
        });

        // One item opting in is enough: a drag that carries nothing on its data transfer never starts in some browsers.
        var setup = Context.JSInterop.Invocations.Single(i => i.Identifier == "BitBlazorUI.Pivot.setup");

        Assert.AreEqual(true, setup.Arguments[5]);
        Assert.AreEqual(true, setup.Arguments[7]);
    }

    [TestMethod]
    public void BitPivotShouldTearDownItsScriptWhenItIsDisposed()
    {
        var pivot = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.Id, "pv");
            parameters.Add(p => p.OverflowBehavior, BitPivotOverflowBehavior.Menu);
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "A"));
        });

        // The script is keyed by the unique id, read while the pivot is still there to read it from.
        var key = pivot.Instance.UniqueId;

        Context.DisposeComponentsAsync().GetAwaiter().GetResult();

        Assert.AreEqual("pv-hdr", Context.JSInterop.Invocations.Single(i => i.Identifier == "BitBlazorUI.Pivot.disposeKeys").Arguments[0]);
        Assert.AreEqual(key, Context.JSInterop.Invocations.Single(i => i.Identifier == "BitBlazorUI.Pivot.dispose").Arguments[0]);

        var released = Context.JSInterop.Invocations.Where(i => i.Identifier == "BitBlazorUI.Utils.disposePreventDefaultKeys")
                                                    .Select(i => (string)i.Arguments[0]!)
                                                    .ToList();

        CollectionAssert.AreEquivalent(new[] { "pv-mnu", "pv-mor" }, released);
    }

    [TestMethod]
    public void BitPivotShouldSwallowADisconnectedCircuitWhileItIsDisposed()
    {
        Context.JSInterop.SetupVoid("BitBlazorUI.Pivot.disposeKeys", _ => true).SetException(new JSDisconnectedException("The circuit is gone."));

        RenderComponent<BitPivot>(parameters => parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "A")));

        // The circuit going away under the dispose is the usual way a page is left, and nothing is thrown for it.
        Context.DisposeComponentsAsync().GetAwaiter().GetResult();
    }

    [TestMethod]
    public void BitPivotShouldNotBeAffectedByAnEmptyParamsObject()
    {
        var plain = RenderPivot(2);
        var cascaded = RenderComponent<BitParams>(p =>
        {
            p.Add(x => x.Parameters, [new BitPivotParams()]);
            p.AddChildContent(builder =>
            {
                builder.OpenComponent<BitPivot>(0);
                builder.AddComponentParameter(1, nameof(BitPivot.ChildContent), (RenderFragment)(b =>
                {
                    AddItem(b, 0, "A");
                    AddItem(b, 10, "B");
                }));
                builder.CloseComponent();
            });
        });

        Assert.AreEqual(plain.Find(".bit-pvt").ClassName, cascaded.Find(".bit-pvt").ClassName);
        Assert.AreEqual(plain.Find(".bit-pvt").GetAttribute("style"), cascaded.Find(".bit-pvt").GetAttribute("style"));
        Assert.AreEqual(2, cascaded.FindAll("[role=tab]").Count);
        Assert.AreEqual(0, cascaded.FindAll(".bit-pvti-dbt").Count);
        Assert.AreEqual(0, cascaded.FindAll(".bit-pvt-abt").Count);
    }

    [TestMethod]
    public void BitPivotShouldApplyTheCascadedLabelsIconsAndStylesToItsParts()
    {
        var @params = new BitPivotParams
        {
            Addable = true,
            AddAriaLabel = "New section",
            AddTitle = "New",
            AddIconName = "CircleAddition",
            Dismissible = true,
            DismissAriaLabelFormat = "Drop {0}",
            DismissTitle = "Drop",
            DismissIconName = "ChromeClose",
            OverflowBehavior = BitPivotOverflowBehavior.Slide,
            NextAriaLabel = "Later",
            PreviousAriaLabel = "Earlier",
            NextIconName = "Forward",
            PreviousIconName = "Back",
            AutoHideSlideButtons = false,
            KeepMounted = true,
            Loop = false,
            Navigable = false,
            SelectOnFocus = true,
            Styles = new() { Root = "--cascaded:1", AddButton = "--cascaded-add:1" },
            Classes = new() { AddButton = "cascaded-add" },
        };

        var component = RenderComponent<BitParams>(p =>
        {
            p.Add(x => x.Parameters, [@params]);
            p.AddChildContent(builder =>
            {
                builder.OpenComponent<BitPivot>(0);
                builder.AddComponentParameter(1, nameof(BitPivot.ChildContent), (RenderFragment)(b =>
                {
                    AddItem(b, 0, "A");
                    AddItem(b, 10, "B");
                }));
                builder.CloseComponent();
            });
        });

        var add = component.Find(".bit-pvt-abt");

        Assert.AreEqual("New section", add.GetAttribute("aria-label"));
        Assert.AreEqual("New", add.GetAttribute("title"));
        Assert.AreEqual(1, add.QuerySelectorAll("i.bit-icon--CircleAddition").Length);
        Assert.IsTrue(add.ClassList.Contains("cascaded-add"));
        StringAssert.Contains(add.GetAttribute("style"), "--cascaded-add:1");
        StringAssert.Contains(component.Find(".bit-pvt").GetAttribute("style"), "--cascaded:1");

        var dismiss = component.Find(".bit-pvti-dbt");

        Assert.AreEqual("Drop A", DismissHint(component, component.Find("[role=tab]")));
        Assert.AreEqual("Drop", dismiss.GetAttribute("title"));
        Assert.AreEqual(1, dismiss.QuerySelectorAll("i.bit-icon--ChromeClose").Length);

        Assert.AreEqual("Earlier", component.Find(".bit-pvt-spv").GetAttribute("aria-label"));
        Assert.AreEqual("Later", component.Find(".bit-pvt-snx").GetAttribute("aria-label"));
        Assert.AreEqual(1, component.FindAll(".bit-pvt-spv i.bit-icon--Back").Count);
        Assert.AreEqual(1, component.FindAll(".bit-pvt-snx i.bit-icon--Forward").Count);

        // Navigable false gives every tab its own tab stop, which is the one thing the header shows of it.
        Assert.IsTrue(component.FindAll("[role=tab]").All(t => t.GetAttribute("tabindex") == "0"));

        // KeepMounted keeps the panel of a tab once it has been shown.
        component.FindAll("[role=tab]")[1].Click();
        component.FindAll("[role=tab]")[0].Click();

        Assert.AreEqual(2, component.FindAll("[role=tabpanel]").Count);
    }



    private static void AssertDisabled(IElement element, bool disabled)
    {
        Assert.AreEqual(disabled, element.HasAttribute("disabled"), $"{element.ClassName} {(disabled ? "has no" : "still has")} disabled.");
        Assert.AreEqual(disabled ? "true" : null, element.GetAttribute("aria-disabled"), $"{element.ClassName} {(disabled ? "has no" : "still has")} aria-disabled.");
    }

    // A pivot with every part it can draw: a start and an end, an icon and a count on its tabs, a dismiss button,
    // an add button and the affordances of the given overflow behavior.
    private IRenderedComponent<BitPivot> RenderDressedPivot(BitPivotOverflowBehavior behavior, BitPivotClassStyles classes, BitPivotClassStyles styles)
    {
        return RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.Classes, classes);
            parameters.Add(p => p.Styles, styles);
            parameters.Add(p => p.Addable, true);
            parameters.Add(p => p.Dismissible, true);
            parameters.Add(p => p.OverflowBehavior, behavior);
            parameters.Add(p => p.HeaderStart, (RenderFragment)(builder => builder.AddMarkupContent(0, "<span>start</span>")));
            parameters.Add(p => p.HeaderEnd, (RenderFragment)(builder => builder.AddMarkupContent(0, "<span>end</span>")));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "A").Add(i => i.IconName, "Home").Add(i => i.ItemCount, 3));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "B").Add(i => i.IconName, "Home").Add(i => i.ItemCount, 4));
        });
    }
}
