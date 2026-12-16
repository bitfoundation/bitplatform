using System;
using System.Linq;
using Bunit;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Navs.Stepper;

/// <summary>
/// The BitStepperOption on its own: the marker it renders in place of a step (which the stepper draws for it), the icon it
/// gives its step and what the state of the step puts over it, its own click with itself and its key, and its disabled
/// state.
/// </summary>
[TestClass]
public class BitStepperOptionTests : BunitTestContext
{
    [TestMethod]
    public void BitStepperOptionShouldRenderOneHiddenMarkerOfItsOwnAndLeaveTheStepToTheStepper()
    {
        var component = RenderStepper(stepper =>
        {
            stepper.AddChildContent<BitStepperOption>(o => o.Add(p => p.Text, "First"));
            stepper.AddChildContent<BitStepperOption>(o => o.Add(p => p.Text, "Second"));
        });

        var markers = component.FindAll("[data-bit-str-opt]");

        Assert.AreEqual(2, markers.Count);
        Assert.AreEqual("SPAN", markers[0].TagName);
        Assert.IsFalse(string.IsNullOrEmpty(markers[0].GetAttribute("data-bit-str-opt")));
        Assert.AreNotEqual(markers[0].GetAttribute("data-bit-str-opt"), markers[1].GetAttribute("data-bit-str-opt"));
        Assert.AreEqual(string.Empty, markers[0].TextContent);

        // The marker sits in the hidden holder, never inside a step.
        Assert.IsTrue(markers.All(m => m.Closest("li.bit-str-stp") is null));
        Assert.AreEqual(2, component.FindAll("li.bit-str-stp").Count);
    }

    [TestMethod]
    public void BitStepperOptionShouldGiveItsStepItsIconPreferringTheIconInfoOverTheIconName()
    {
        var component = RenderStepper(stepper =>
        {
            stepper.AddChildContent<BitStepperOption>(o => o.Add(p => p.Text, "Current"));
            stepper.AddChildContent<BitStepperOption>(o => o.Add(p => p.Text, "Named").Add(p => p.IconName, "Contact"));
            stepper.AddChildContent<BitStepperOption>(o => o.Add(p => p.Text, "Info").Add(p => p.IconName, "Contact").Add(p => p.Icon, BitIconInfo.Css("my-icon")));
        });

        var steps = component.FindAll("li.bit-str-stp");

        // A step given no icon shows its number.
        Assert.IsNull(steps[0].QuerySelector(".bit-str-ico"));
        Assert.AreEqual("1", steps[0].QuerySelector(".bit-str-num")!.TextContent);

        Assert.IsTrue(steps[1].QuerySelector(".bit-str-ico")!.ClassList.Contains("bit-icon--Contact"));
        Assert.IsNull(steps[1].QuerySelector(".bit-str-num"));

        var info = steps[2].QuerySelector(".bit-str-ico")!;
        Assert.IsTrue(info.ClassList.Contains("my-icon"));
        Assert.IsFalse(info.ClassList.Contains("bit-icon--Contact"));
    }

    [TestMethod]
    public void BitStepperOptionShouldGiveWayToTheIconOfTheStateOfItsStep()
    {
        var component = RenderStepper(stepper =>
        {
            stepper.Add(p => p.CurrentIndex, 1);
            stepper.AddChildContent<BitStepperOption>(o => o.Add(p => p.Text, "Done").Add(p => p.IconName, "Contact"));
            stepper.AddChildContent<BitStepperOption>(o => o.Add(p => p.Text, "Failed").Add(p => p.IconName, "Contact").Add(p => p.IsError, true));
        });

        var steps = component.FindAll("li.bit-str-stp");

        // A completed step and a failed one show what they are rather than the icon of the option.
        Assert.IsTrue(steps[0].ClassList.Contains("bit-str-cmp"));
        Assert.IsFalse(steps[0].QuerySelector(".bit-str-ico")!.ClassList.Contains("bit-icon--Contact"));

        Assert.IsTrue(steps[1].ClassList.Contains("bit-str-err"));
        Assert.IsFalse(steps[1].QuerySelector(".bit-str-ico")!.ClassList.Contains("bit-icon--Contact"));
    }

    [TestMethod]
    public void BitStepperOptionShouldRaiseItsOwnClickWithItselfAndItsKey()
    {
        BitStepperOption? clicked = null;

        var component = RenderStepper(stepper =>
        {
            stepper.AddChildContent<BitStepperOption>(o => o.Add(p => p.Text, "First").Add(p => p.Key, "first"));
            stepper.AddChildContent<BitStepperOption>(o => o.Add(p => p.Text, "Second").Add(p => p.Key, "second").Add(p => p.OnClick, (BitStepperOption o) => clicked = o));
        });

        component.FindAll(".bit-str-btn")[1].Click();

        Assert.IsNotNull(clicked);
        Assert.AreSame(component.FindComponents<BitStepperOption>()[1].Instance, clicked);
        Assert.AreEqual("second", clicked.Key);
        Assert.IsTrue(component.FindAll("li.bit-str-stp")[1].ClassList.Contains("bit-str-cur"));

        // The click of one option is its own: the other one runs nothing of it.
        clicked = null;
        component.FindAll(".bit-str-btn")[0].Click();

        Assert.IsNull(clicked);
    }

    [TestMethod]
    public void BitStepperOptionDisabledShouldSaySoAndNeitherRunItsClickNorBecomeTheCurrentStep()
    {
        var clicks = 0;
        var currentIndex = 0;

        var component = RenderStepper(stepper =>
        {
            stepper.Bind(p => p.CurrentIndex, currentIndex, v => currentIndex = v);
            stepper.AddChildContent<BitStepperOption>(o => o.Add(p => p.Text, "First"));
            stepper.AddChildContent<BitStepperOption>(o => o.Add(p => p.Text, "Second").Add(p => p.IsDisabled, true).Add(p => p.OnClick, (BitStepperOption _) => clicks++));
        });

        var step = component.FindAll("li.bit-str-stp")[1];
        var button = step.QuerySelector(".bit-str-btn")!;

        Assert.IsTrue(step.ClassList.Contains("bit-str-sdi"));
        Assert.IsTrue(button.HasAttribute("disabled"));
        Assert.AreEqual("true", button.GetAttribute("aria-disabled"));

        button.Click();

        Assert.AreEqual(0, clicks);
        Assert.AreEqual(0, currentIndex);
    }

    [TestMethod]
    public void BitStepperOptionOutsideAStepperShouldRenderItsMarkerAlone()
    {
        var component = RenderComponent<BitStepperOption>(parameters => parameters.Add(p => p.Text, "Alone"));

        var marker = component.Find("[data-bit-str-opt]");

        Assert.AreEqual("SPAN", marker.TagName);
        Assert.AreEqual(string.Empty, marker.TextContent);
        Assert.AreEqual(0, component.FindAll(".bit-str-stp").Count);
    }

    private IRenderedComponent<BitStepper<BitStepperOption>> RenderStepper(Action<ComponentParameterCollectionBuilder<BitStepper<BitStepperOption>>> build)
    {
        return RenderComponent(build);
    }
}
