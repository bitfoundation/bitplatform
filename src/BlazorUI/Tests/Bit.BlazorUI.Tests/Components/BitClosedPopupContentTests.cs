using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Bunit;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components;

/// <summary>
/// The popups of the pickers and menus leave their content out of the markup while they are closed (through the
/// internal BitPopupContent): a parent re-render of a closed one would otherwise rebuild and diff every cell or item of
/// it. The popup element stays with its id; an opening shows and places it only once the render that puts the content
/// back is in; a closed one keeps its content for a moment, for an exit transition, and drops it with the first render
/// after that.
/// </summary>
[TestClass]
public class BitClosedPopupContentTests : BunitTestContext
{
    // The argument of Callouts.toggle saying whether it opens or closes the callout.
    private const int IsCalloutOpenArgument = 6;

    private static readonly int GraceMilliseconds = 1000;

    [TestInitialize]
    public void SetupViewportWidth()
    {
        Context.JSInterop.Setup<decimal>("BitBlazorUI.Utils.getBodyWidth").SetResult(1920m);
    }

    [TestMethod]
    public void AClosedDatePickerShouldLeaveItsGridsOutAndKeepItsCallout()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.ShowTimePicker, true);
        });

        Assert.IsEmpty(component.FindAll(".bit-dtp-grp"));
        Assert.IsEmpty(component.FindAll(".bit-dtp-dbt"));
        Assert.IsEmpty(component.FindAll(".bit-dtp-twp"));

        Assert.HasCount(1, component.FindAll(".bit-dtp-cal[id]"));
        Assert.HasCount(1, component.FindAll(".bit-dtp-cac[id][role=dialog]"));
    }

    [TestMethod]
    public void AStandaloneDatePickerShouldKeepItsGrids()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
        });

        Assert.IsGreaterThanOrEqualTo(28, component.FindAll(".bit-dtp-dbt").Count);
    }

    [TestMethod]
    public void OpeningADatePickerShouldShowItsCalloutOnlyOnceTheGridsAreIn()
    {
        IRenderedComponent<BitDatePicker>? component = null;
        int? daysWhenShown = null;
        Context.JSInterop.Setup<bool>("BitBlazorUI.Callouts.toggle", invocation =>
        {
            if (invocation.Arguments[IsCalloutOpenArgument] is true)
            {
                daysWhenShown = component!.FindAll(".bit-dtp-dbt").Count;
            }
            return true;
        }).SetResult(true);

        component = RenderComponent<BitDatePicker>();

        component.Find(".bit-dtp-wrp").Click();

        Assert.IsTrue(component.Instance.IsOpen);
        Assert.IsNotNull(daysWhenShown, "The callout was never shown.");
        Assert.IsGreaterThanOrEqualTo(28, daysWhenShown.Value, "The callout was shown before the render that puts its days back.");
    }

    [TestMethod]
    public void AClosedDatePickerShouldKeepItsGridsForAMomentAndDropThemWithTheNextRender()
    {
        var isOpen = false;
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
        });

        component.Find(".bit-dtp-wrp").Click();
        Assert.IsTrue(isOpen);
        Assert.IsGreaterThanOrEqualTo(28, component.FindAll(".bit-dtp-dbt").Count);

        component.Render(parameters => parameters.Add(p => p.IsOpen, false));

        // The callout may still be sliding out (a responsive panel), so the render that closes it keeps the days.
        Assert.IsGreaterThanOrEqualTo(28, component.FindAll(".bit-dtp-dbt").Count);

        Thread.Sleep(GraceMilliseconds + 100);
        component.Render();

        Assert.IsEmpty(component.FindAll(".bit-dtp-dbt"));
        Assert.HasCount(1, component.FindAll(".bit-dtp-cal[id]"));

        // Opened again, the days come back before the callout is shown.
        component.Find(".bit-dtp-wrp").Click();
        Assert.IsGreaterThanOrEqualTo(28, component.FindAll(".bit-dtp-dbt").Count);
    }

    [TestMethod]
    public void AClosedDateRangePickerShouldLeaveItsGridsOutAndKeepItsCallout()
    {
        var component = RenderComponent<BitDateRangePicker>(parameters =>
        {
            parameters.Add(p => p.ShowTimePicker, true);
        });

        Assert.IsEmpty(component.FindAll(".bit-dtrp-grp"));
        Assert.IsEmpty(component.FindAll(".bit-dtrp-dbt"));

        Assert.HasCount(1, component.FindAll(".bit-dtrp-cal[id]"));
        Assert.HasCount(1, component.FindAll(".bit-dtrp-cac[role=dialog]"));
    }

    [TestMethod]
    public void OpeningADateRangePickerShouldShowItsCalloutOnlyOnceTheGridsAreIn()
    {
        IRenderedComponent<BitDateRangePicker>? component = null;
        int? daysWhenShown = null;
        Context.JSInterop.Setup<bool>("BitBlazorUI.Callouts.toggle", invocation =>
        {
            if (invocation.Arguments[IsCalloutOpenArgument] is true)
            {
                daysWhenShown = component!.FindAll(".bit-dtrp-dbt").Count;
            }
            return true;
        }).SetResult(true);

        component = RenderComponent<BitDateRangePicker>();

        component.Find(".bit-dtrp-wrp").Click();

        Assert.IsTrue(component.Instance.IsOpen);
        Assert.IsNotNull(daysWhenShown, "The callout was never shown.");
        Assert.IsGreaterThanOrEqualTo(28, daysWhenShown.Value, "The callout was shown before the render that puts its days back.");
    }

    [TestMethod]
    public void AClosedTimePickerShouldLeaveItsTimeInputsOutAndKeepItsCallout()
    {
        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.ShowNowButton, true);
        });

        Assert.IsEmpty(component.FindAll(".bit-tpc-tin"));
        Assert.IsEmpty(component.FindAll(".bit-tpc-act"));

        Assert.HasCount(1, component.FindAll(".bit-tpc-cal[id]"));
        Assert.HasCount(1, component.FindAll(".bit-tpc-cac[role=dialog]"));
    }

    [TestMethod]
    public void OpeningATimePickerShouldShowItsCalloutOnlyOnceTheTimeInputsAreIn()
    {
        IRenderedComponent<BitTimePicker>? component = null;
        int? inputsWhenShown = null;
        Context.JSInterop.Setup<bool>("BitBlazorUI.Callouts.toggle", invocation =>
        {
            if (invocation.Arguments[IsCalloutOpenArgument] is true)
            {
                inputsWhenShown = component!.FindAll(".bit-tpc-tin").Count;
            }
            return true;
        }).SetResult(true);

        component = RenderComponent<BitTimePicker>();

        component.Find(".bit-tpc-wrp").Click();

        Assert.IsTrue(component.Instance.IsOpen);
        Assert.AreEqual(2, inputsWhenShown, "The callout was shown before the render that puts its time inputs back.");
    }

    [TestMethod]
    public void AClosedCircularTimePickerShouldLeaveItsDialEmptyAndKeepTheDialItself()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.ShowNowButton, true);
            parameters.Add(p => p.Value, new TimeSpan(10, 30, 0));
        });

        Assert.IsEmpty(component.FindAll(".bit-ctp-num"));
        Assert.IsEmpty(component.FindAll(".bit-ctp-tlb"));
        Assert.IsEmpty(component.FindAll(".bit-ctp-act"));

        // The script set up on the first render listens on the dial, so the dial stays - empty, and pointing at no
        // number that is not there.
        var dial = component.Find(".bit-ctp-clf[role=listbox]");
        Assert.IsFalse(string.IsNullOrEmpty(dial.Id));
        Assert.IsNull(dial.GetAttribute("aria-activedescendant"));
        Assert.HasCount(1, component.FindAll(".bit-ctp-cal[id]"));
    }

    [TestMethod]
    public void OpeningACircularTimePickerShouldShowItsCalloutOnlyOnceTheDialIsFilled()
    {
        IRenderedComponent<BitCircularTimePicker>? component = null;
        int? numbersWhenShown = null;
        Context.JSInterop.Setup<bool>("BitBlazorUI.Callouts.toggle", invocation =>
        {
            if (invocation.Arguments[IsCalloutOpenArgument] is true)
            {
                numbersWhenShown = component!.FindAll(".bit-ctp-num").Count;
            }
            return true;
        }).SetResult(true);

        component = RenderComponent<BitCircularTimePicker>();
        var dial = component.Find(".bit-ctp-clf");

        component.Find(".bit-ctp-wrp").Click();

        Assert.IsTrue(component.Instance.IsOpen);
        Assert.IsGreaterThanOrEqualTo(12, numbersWhenShown ?? 0, "The callout was shown before the render that puts the numbers of its dial back.");
        Assert.AreEqual(dial.Id, component.Find(".bit-ctp-clf").Id);
    }

    [TestMethod]
    public void AClosedMenuButtonShouldLeaveItsItemsOutAndKeepItsMenu()
    {
        var component = RenderComponent<BitMenuButton<BitMenuButtonItem>>(parameters =>
        {
            parameters.Add(p => p.Text, "Menu");
            parameters.Add(p => p.Items, MenuItems());
        });

        Assert.IsEmpty(component.FindAll(".bit-mnb-itm"));
        Assert.HasCount(1, component.FindAll(".bit-mnb-cal[id] > ul[role=menu][id]"));
    }

    [TestMethod]
    public void AClosedMenuButtonOfOptionsShouldKeepItsOptions()
    {
        // The options register themselves with the menu from its content, so that content cannot be left out.
        var component = RenderComponent<BitMenuButton<BitMenuButtonOption>>(parameters =>
        {
            parameters.Add(p => p.Text, "Menu");
            parameters.Add(p => p.Options, builder =>
            {
                builder.OpenComponent<BitMenuButtonOption>(0);
                builder.AddComponentParameter(1, nameof(BitMenuButtonOption.Text), "A");
                builder.AddComponentParameter(2, nameof(BitMenuButtonOption.Key), "a");
                builder.CloseComponent();
            });
        });

        Assert.HasCount(1, component.FindAll(".bit-mnb-itm"));
    }

    [TestMethod]
    public void OpeningAMenuButtonShouldShowItsMenuOnlyOnceTheItemsAreIn()
    {
        IRenderedComponent<BitMenuButton<BitMenuButtonItem>>? component = null;
        int? itemsWhenShown = null;
        Context.JSInterop.Setup<bool>("BitBlazorUI.Callouts.toggle", invocation =>
        {
            if (invocation.Arguments[IsCalloutOpenArgument] is true)
            {
                itemsWhenShown = component!.FindAll(".bit-mnb-cal:not(.bit-mnb-sub) > ul > li > .bit-mnb-itm").Count;
            }
            return true;
        }).SetResult(true);

        component = RenderComponent<BitMenuButton<BitMenuButtonItem>>(parameters =>
        {
            parameters.Add(p => p.Text, "Menu");
            parameters.Add(p => p.Items, MenuItems());
        });

        component.Find(".bit-mnb-opb").Click();

        Assert.IsTrue(component.Instance.IsOpen);
        Assert.AreEqual(3, itemsWhenShown, "The menu was shown before the render that puts its items back.");
    }

    [TestMethod]
    public void AClosedDropdownShouldLeaveItsItemsOutAndKeepItsCalloutAndItsSelection()
    {
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, DropdownItems());
            parameters.Add(p => p.DefaultValue, "b");
        });

        Assert.IsEmpty(component.FindAll(".bit-drp-itm"));
        Assert.HasCount(1, component.FindAll(".bit-drp-cal[id]"));
        Assert.HasCount(1, component.FindAll("[id][role=listbox]"));
        Assert.AreEqual("B", component.Find(".bit-drp-tdp").TextContent.Trim());
    }

    [TestMethod]
    public void AClosedDropdownOfOptionsShouldKeepItsOptions()
    {
        // The options register themselves with the dropdown from its content, so that content cannot be left out.
        var component = RenderComponent<BitDropdown<BitDropdownOption<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Options, builder =>
            {
                builder.OpenComponent<BitDropdownOption<string>>(0);
                builder.AddComponentParameter(1, nameof(BitDropdownOption<string>.Text), "A");
                builder.AddComponentParameter(2, nameof(BitDropdownOption<string>.Value), "a");
                builder.CloseComponent();
            });
        });

        Assert.HasCount(1, component.FindAll(".bit-drp-itm"));
    }

    [TestMethod]
    public void OpeningADropdownShouldShowItsCalloutOnlyOnceTheItemsAreIn()
    {
        IRenderedComponent<BitDropdown<BitDropdownItem<string>, string>>? component = null;
        int? itemsWhenShown = null;
        Context.JSInterop.Setup<bool>("BitBlazorUI.Callouts.toggle", invocation =>
        {
            if (invocation.Arguments[IsCalloutOpenArgument] is true)
            {
                itemsWhenShown = component!.FindAll(".bit-drp-itm").Count;
            }
            return true;
        }).SetResult(true);

        component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, DropdownItems());
        });

        component.Find(".bit-drp-wrp").Click();

        Assert.IsTrue(component.Instance.IsOpen);
        Assert.AreEqual(3, itemsWhenShown, "The callout was shown before the render that puts its items back.");
    }

    [TestMethod]
    public void AClosedDropdownShouldFollowItsValueWithNoItemInThePage()
    {
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, DropdownItems());
            parameters.Bind(p => p.Value, "a", _ => { });
        });

        component.Render(parameters => parameters.Bind(p => p.Value, "c", _ => { }));

        Assert.AreEqual("C", component.Find(".bit-drp-tdp").TextContent.Trim());
        Assert.IsEmpty(component.FindAll(".bit-drp-itm"));
    }

    [TestMethod]
    public void OpeningALongDropdownShouldShowItsCalloutWithTheFirstItemsAndThenDrawTheRest()
    {
        var afterPaint = Context.JSInterop.SetupVoid("BitBlazorUI.Dropdowns.afterPaint");
        var component = RenderLongDropdown();

        component.Find(".bit-drp-wrp").Click();

        Context.JSInterop.VerifyInvoke("BitBlazorUI.Callouts.toggle");
        Assert.HasCount(100, component.FindAll(".bit-drp-itm"));
        Assert.AreEqual("1000", component.Find(".bit-drp-itm").GetAttribute("aria-setsize"));

        afterPaint.SetVoidResult();

        component.WaitForAssertion(() => Assert.HasCount(LongDropdownCount, component.FindAll(".bit-drp-itm")));
    }

    [TestMethod]
    public void OpeningALongDropdownShouldDrawItsItemsUpToTheSelectedOne()
    {
        Context.JSInterop.SetupVoid("BitBlazorUI.Dropdowns.afterPaint");
        var component = RenderLongDropdown(parameters => parameters.Add(p => p.DefaultValue, "v500"));

        component.Find(".bit-drp-wrp").Click();

        Assert.HasCount(500, component.FindAll(".bit-drp-itm"));
        Assert.HasCount(1, component.FindAll(".bit-drp-itm.bit-drp-sel"));
    }

    [TestMethod]
    [DataRow("End")]
    [DataRow("o")]
    public void AKeyReachingForAnyItemOfALongDropdownShouldFindAllOfThem(string key)
    {
        Context.JSInterop.SetupVoid("BitBlazorUI.Dropdowns.afterPaint");
        IRenderedComponent<BitDropdown<BitDropdownItem<string>, string>>? component = null;
        int? itemsWhenFocused = null;
        Context.JSInterop.SetupVoid("BitBlazorUI.Dropdowns.focusItem", _ =>
        {
            itemsWhenFocused = component!.FindAll(".bit-drp-itm").Count;
            return true;
        }).SetVoidResult();
        component = RenderLongDropdown();

        component.Find(".bit-drp-wrp").KeyDown(key);

        component.WaitForAssertion(() => Assert.AreEqual(LongDropdownCount, itemsWhenFocused));
    }

    [TestMethod]
    public void KeysTypedWhileALongDropdownOpensShouldBeSearchedInTheirOrder()
    {
        var toggle = Context.JSInterop.Setup<bool>("BitBlazorUI.Callouts.toggle", _ => true);
        var focusItem = Context.JSInterop.SetupVoid("BitBlazorUI.Dropdowns.focusItem", _ => true).SetVoidResult();
        var component = RenderLongDropdown();

        component.Find(".bit-drp-wrp").KeyDown("o");
        component.Find(".bit-drp-wrp").KeyDown("p");
        Assert.IsEmpty(focusItem.Invocations);

        toggle.SetResult(true);

        component.WaitForAssertion(() => Assert.HasCount(2, focusItem.Invocations));
        Assert.AreEqual("o", focusItem.Invocations.ElementAt(0).Arguments[2]);
        Assert.AreEqual("op", focusItem.Invocations.ElementAt(1).Arguments[2]);
    }

    [TestMethod]
    public void ALongDropdownClosedBeforeItsRestIsDrawnShouldDrawItOnTheNextOpening()
    {
        var afterPaint = Context.JSInterop.SetupVoid("BitBlazorUI.Dropdowns.afterPaint");
        var component = RenderLongDropdown();

        component.Find(".bit-drp-wrp").Click();
        component.Find(".bit-drp-wrp").KeyDown("Escape");
        Assert.IsFalse(component.Instance.IsOpen);

        afterPaint.SetVoidResult();
        Assert.IsLessThan(LongDropdownCount, component.FindAll(".bit-drp-itm").Count);

        component.Find(".bit-drp-wrp").Click();

        component.WaitForAssertion(() => Assert.HasCount(LongDropdownCount, component.FindAll(".bit-drp-itm")));
    }

    [TestMethod]
    public void ALongDropdownShouldDrawItsRestWhenTheWaitForThePaintFails()
    {
        Context.JSInterop.SetupVoid("BitBlazorUI.Dropdowns.afterPaint").SetException(new InvalidOperationException());
        var component = RenderLongDropdown();

        component.Find(".bit-drp-wrp").Click();

        component.WaitForAssertion(() => Assert.HasCount(LongDropdownCount, component.FindAll(".bit-drp-itm")));
    }

    [TestMethod]
    public void ALongDropdownAsWideAsItsItemsShouldShowItsCalloutWithAllOfThem()
    {
        Context.JSInterop.SetupVoid("BitBlazorUI.Dropdowns.afterPaint");
        var component = RenderLongDropdown(parameters => parameters.Add(p => p.PreserveCalloutWidth, true));

        component.Find(".bit-drp-wrp").Click();

        Assert.HasCount(LongDropdownCount, component.FindAll(".bit-drp-itm"));
    }

    [TestMethod]
    public void ALongDropdownThatStartsOutOpenShouldRenderAllOfItsItems()
    {
        Context.JSInterop.SetupVoid("BitBlazorUI.Dropdowns.afterPaint");
        var component = RenderLongDropdown(parameters => parameters.Add(p => p.IsOpen, true));

        Assert.HasCount(LongDropdownCount, component.FindAll(".bit-drp-itm"));
    }

    private const int LongDropdownCount = 1000;

    private IRenderedComponent<BitDropdown<BitDropdownItem<string>, string>> RenderLongDropdown(
        Action<ComponentParameterCollectionBuilder<BitDropdown<BitDropdownItem<string>, string>>>? configure = null)
    {
        var items = Enumerable.Range(1, LongDropdownCount)
                              .Select(i => new BitDropdownItem<string> { Text = $"Option {i}", Value = $"v{i}" })
                              .ToList();

        return RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, items);
            configure?.Invoke(parameters);
        });
    }

    private static List<BitDropdownItem<string>> DropdownItems() =>
    [
        new() { Text = "A", Value = "a" },
        new() { Text = "B", Value = "b" },
        new() { Text = "C", Value = "c" },
    ];

    private static List<BitMenuButtonItem> MenuItems() =>
    [
        new() { Text = "A", Key = "a" },
        new() { Text = "B", Key = "b", ChildItems = [new() { Text = "B1", Key = "b1" }] },
        new() { Text = "C", Key = "c" },
    ];
}
