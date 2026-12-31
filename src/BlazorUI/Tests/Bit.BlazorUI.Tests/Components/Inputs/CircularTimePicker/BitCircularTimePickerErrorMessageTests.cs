using System.Collections.Generic;
using Bunit;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Inputs.CircularTimePicker;

/// <summary>
/// Covers what is the circular time picker's own of the rejection BitInputErrorContractTests holds every input to: the
/// message sits under the field, or under the dial of a Standalone picker, which is what carries the state then.
/// </summary>
[TestClass]
public class BitCircularTimePickerErrorMessageTests : BunitTestContext
{
    [TestMethod]
    public void BitCircularTimePickerErrorMessageShouldDescribeTheInputOfTheField()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.ErrorMessage, "That slot is taken.");
            parameters.Add(p => p.InputHtmlAttributes, new Dictionary<string, object> { ["aria-describedby"] = "my-hint" });
        });

        var input = component.Find("input.bit-ctp-inp");

        Assert.HasCount(1, component.FindAll(".bit-ctp > .bit-ctp-erm"));
        Assert.AreEqual("true", input.GetAttribute("aria-invalid"));
        Assert.AreEqual($"{component.Find(".bit-ctp-erm").Id} my-hint", input.GetAttribute("aria-describedby"));

        // The dial of a field is a popup of it: the input has said all of that already.
        Assert.IsFalse(component.Find("[role=listbox], .bit-ctp-clo").HasAttribute("aria-invalid"));
    }

    [TestMethod]
    public void BitCircularTimePickerShouldKeepTheAriaInvalidOfThePage()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.InputHtmlAttributes, new Dictionary<string, object> { ["aria-invalid"] = "grammar" });
        });

        Assert.AreEqual("grammar", component.Find("input.bit-ctp-inp").GetAttribute("aria-invalid"));
        Assert.IsFalse(component.Find("input.bit-ctp-inp").HasAttribute("aria-describedby"));
    }

    [TestMethod]
    public void BitCircularTimePickerStandaloneErrorMessageShouldFollowTheDial()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.Dir, BitDir.Rtl);
            parameters.Add(p => p.ErrorMessage, "That slot is taken.");
            parameters.Add(p => p.Style, "--bit-CircularTimePicker-invalid-color: purple; margin: 1px");
        });

        var error = component.Find(".bit-ctp-erm");
        var dial = component.Find("[aria-invalid=true]");

        // Between the label and the dial it would split the two.
        Assert.IsEmpty(component.FindAll(".bit-ctp .bit-ctp-erm"));
        Assert.HasCount(1, component.FindAll(".bit-inv + .bit-ctp-erm"));
        Assert.AreEqual(error.Id, dial.GetAttribute("aria-describedby"));

        // Beside the root rather than inside it, it is handed what it would have inherited.
        Assert.AreEqual("rtl", error.GetAttribute("dir"));
        StringAssert.Contains(error.GetAttribute("style"), "--bit-CircularTimePicker-invalid-color: purple");
        Assert.IsFalse(error.GetAttribute("style")!.Contains("margin"));

        // The region stays in the root, which is on the page all along.
        Assert.AreEqual("That slot is taken.", component.Find(".bit-ctp > [role=status]").TextContent.Trim());
    }
}
