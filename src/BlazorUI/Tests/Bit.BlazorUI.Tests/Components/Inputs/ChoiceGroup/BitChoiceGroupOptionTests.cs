using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using System.Linq;
using Bunit;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Inputs.ChoiceGroup;

/// <summary>
/// The BitChoiceGroupOption on its own: what each of its parameters puts into the item the group renders for it (its text,
/// value, id, name, tooltip, description, icon, image, prefix and suffix, template, class and style), the disabled state it
/// carries, and the Index and IsSelected the group writes back onto it.
/// </summary>
[TestClass]
public class BitChoiceGroupOptionTests : BunitTestContext
{
    [TestMethod]
    public void BitChoiceGroupOptionShouldRenderItsTextAndValueIntoItsItem()
    {
        var component = RenderGroup(group =>
        {
            group.AddChildContent<BitChoiceGroupOption<string>>(o => o.Add(p => p.Text, "Apple").Add(p => p.Value, "a"));
            group.AddChildContent<BitChoiceGroupOption<string>>(o => o.Add(p => p.Text, "Banana").Add(p => p.Value, "b"));
        });

        var inputs = component.FindAll(".bit-chg-inp");

        Assert.AreEqual(2, inputs.Count);
        Assert.AreEqual("a", inputs[0].GetAttribute("value"));
        Assert.AreEqual("b", inputs[1].GetAttribute("value"));
        CollectionAssert.AreEqual(new[] { "Apple", "Banana" }, component.FindAll(".bit-chg-itx").Select(t => t.TextContent).ToArray());
    }

    [TestMethod]
    public void BitChoiceGroupOptionShouldGiveItsIdToItsInputAndTheLabelThatNamesIt()
    {
        var component = RenderGroup(group =>
        {
            group.AddChildContent<BitChoiceGroupOption<string>>(o => o.Add(p => p.Text, "Apple").Add(p => p.Value, "a").Add(p => p.Id, "apple-input"));
            group.AddChildContent<BitChoiceGroupOption<string>>(o => o.Add(p => p.Text, "Banana").Add(p => p.Value, "b"));
        });

        var inputs = component.FindAll(".bit-chg-inp");
        var labels = component.FindAll(".bit-chg-itl");

        Assert.AreEqual("apple-input", inputs[0].Id);
        Assert.AreEqual("apple-input", labels[0].GetAttribute("for"));

        // An option given no id still gets one, for its label to point at.
        Assert.IsFalse(string.IsNullOrEmpty(inputs[1].Id));
        Assert.AreEqual(inputs[1].Id, labels[1].GetAttribute("for"));
    }

    [TestMethod]
    public void BitChoiceGroupOptionShouldPutItsClassStyleAndTitleOnItsItemContainer()
    {
        var component = RenderGroup(group =>
        {
            group.Add(p => p.Classes, new BitChoiceGroupClassStyles { ItemContainer = "group-item" });
            group.AddChildContent<BitChoiceGroupOption<string>>(o => o
                .Add(p => p.Text, "Apple")
                .Add(p => p.Value, "a")
                .Add(p => p.Class, "own-item")
                .Add(p => p.Style, "color:red")
                .Add(p => p.Title, "A red fruit"));
            group.AddChildContent<BitChoiceGroupOption<string>>(o => o.Add(p => p.Text, "Banana").Add(p => p.Value, "b"));
        });

        var containers = component.FindAll(".bit-chg-icn");

        Assert.IsTrue(containers[0].ClassList.Contains("own-item"));
        Assert.IsTrue(containers[0].ClassList.Contains("group-item"));
        StringAssert.Contains(containers[0].GetAttribute("style"), "color:red");
        Assert.AreEqual("A red fruit", containers[0].GetAttribute("title"));

        Assert.IsFalse(containers[1].ClassList.Contains("own-item"));
        Assert.IsTrue(containers[1].ClassList.Contains("group-item"));
        Assert.IsNull(containers[1].GetAttribute("title"));
    }

    [TestMethod]
    public void BitChoiceGroupOptionShouldNameItsInputWithItsAriaLabel()
    {
        var component = RenderGroup(group =>
        {
            group.AddChildContent<BitChoiceGroupOption<string>>(o => o.Add(p => p.Text, "A").Add(p => p.Value, "a").Add(p => p.AriaLabel, "Option A"));
            group.AddChildContent<BitChoiceGroupOption<string>>(o => o.Add(p => p.Text, "B").Add(p => p.Value, "b"));
        });

        var inputs = component.FindAll(".bit-chg-inp");

        Assert.AreEqual("Option A", inputs[0].GetAttribute("aria-label"));
        Assert.IsNull(inputs[1].GetAttribute("aria-label"));
    }

    [TestMethod]
    public void BitChoiceGroupOptionShouldRenderItsDescriptionAndDescribeItsInputWithIt()
    {
        var component = RenderGroup(group =>
        {
            group.AddChildContent<BitChoiceGroupOption<string>>(o => o.Add(p => p.Text, "Express").Add(p => p.Value, "x").Add(p => p.Description, "Arrives tomorrow"));
            group.AddChildContent<BitChoiceGroupOption<string>>(o => o.Add(p => p.Text, "Standard").Add(p => p.Value, "s"));
        });

        var description = component.Find(".bit-chg-dsc");
        var inputs = component.FindAll(".bit-chg-inp");

        Assert.AreEqual("Arrives tomorrow", description.TextContent);
        Assert.AreEqual(description.Id, inputs[0].GetAttribute("aria-describedby"));

        // Named after its own text alone, so the description is not read out twice.
        Assert.AreEqual("Express", inputs[0].GetAttribute("aria-label"));
        Assert.IsNull(inputs[1].GetAttribute("aria-describedby"));
    }

    [TestMethod]
    public void BitChoiceGroupOptionShouldRenderItsIconPreferringTheIconInfoOverTheIconName()
    {
        var component = RenderGroup(group =>
        {
            group.AddChildContent<BitChoiceGroupOption<string>>(o => o.Add(p => p.Text, "A").Add(p => p.Value, "a").Add(p => p.IconName, "Calendar"));
            group.AddChildContent<BitChoiceGroupOption<string>>(o => o
                .Add(p => p.Text, "B")
                .Add(p => p.Value, "b")
                .Add(p => p.IconName, "Calendar")
                .Add(p => p.Icon, BitIconInfo.Css("my-icon")));
            group.AddChildContent<BitChoiceGroupOption<string>>(o => o.Add(p => p.Text, "C").Add(p => p.Value, "c"));
        });

        var labels = component.FindAll(".bit-chg-itl");

        Assert.IsTrue(labels[0].QuerySelector(".bit-chg-ico")!.ClassList.Contains("bit-icon--Calendar"));

        var iconInfo = labels[1].QuerySelector(".bit-chg-ico")!;
        Assert.IsTrue(iconInfo.ClassList.Contains("my-icon"));
        Assert.IsFalse(iconInfo.ClassList.Contains("bit-icon--Calendar"));

        Assert.IsNull(labels[2].QuerySelector(".bit-chg-ico"));

        // The icon is decoration beside the text.
        Assert.AreEqual("true", labels[0].QuerySelector(".bit-chg-ico")!.GetAttribute("aria-hidden"));
    }

    [TestMethod]
    public void BitChoiceGroupOptionShouldSwapItsImageForTheSelectedOneOnceItIsChecked()
    {
        string? value = null;

        var component = RenderGroup(group =>
        {
            group.Bind(p => p.Value, value, v => value = v);
            group.AddChildContent<BitChoiceGroupOption<string>>(o => o
                .Add(p => p.Text, "Bar")
                .Add(p => p.Value, "bar")
                .Add(p => p.ImageSrc, "bar.png")
                .Add(p => p.SelectedImageSrc, "bar-selected.png")
                .Add(p => p.ImageAlt, "Bar chart")
                .Add(p => p.ImageSize, new BitImageSize(40, 30)));
            group.AddChildContent<BitChoiceGroupOption<string>>(o => o.Add(p => p.Text, "Pie").Add(p => p.Value, "pie"));
        });

        var image = component.Find(".bit-chg-iiw img");

        Assert.AreEqual("bar.png", image.GetAttribute("src"));
        Assert.AreEqual("Bar chart", image.GetAttribute("alt"));
        StringAssert.Contains(component.Find(".bit-chg-iiw").GetAttribute("style"), "width:40px;height:30px");

        component.FindAll(".bit-chg-inp")[0].Change(true);

        Assert.AreEqual("bar", value);
        Assert.AreEqual("bar-selected.png", component.Find(".bit-chg-iiw img").GetAttribute("src"));
    }

    [TestMethod]
    public void BitChoiceGroupOptionShouldRenderItsPrefixBeforeAndItsSuffixAfterItsText()
    {
        var component = RenderGroup(group =>
        {
            group.AddChildContent<BitChoiceGroupOption<string>>(o => o
                .Add(p => p.Text, "Monthly")
                .Add(p => p.Value, "m")
                .Add(p => p.Prefix, "$9")
                .Add(p => p.Suffix, "per month"));
        });

        var label = component.Find(".bit-chg-itl");
        var text = label.TextContent;

        Assert.IsTrue(text.IndexOf("$9") >= 0);
        Assert.IsTrue(text.IndexOf("$9") < text.IndexOf("Monthly"));
        Assert.IsTrue(text.IndexOf("Monthly") < text.IndexOf("per month"));
    }

    [TestMethod]
    public void BitChoiceGroupOptionShouldRenderItsTemplateWithItselfAsTheContext()
    {
        string? value = null;

        var component = RenderGroup(group =>
        {
            group.Bind(p => p.Value, value, v => value = v);
            group.AddChildContent<BitChoiceGroupOption<string>>(o => o
                .Add(p => p.Text, "Custom")
                .Add(p => p.Value, "c")
                .Add(p => p.Description, "Never rendered by the template")
                .Add(p => p.Template, option => $"<span class=\"tpl\">{option.Text}:{option.Index}:{option.IsSelected}</span>"));
            group.AddChildContent<BitChoiceGroupOption<string>>(o => o.Add(p => p.Text, "Plain").Add(p => p.Value, "p"));
        });

        var label = component.FindAll(".bit-chg-itl")[0];

        Assert.AreEqual("Custom:0:False", label.QuerySelector(".tpl")!.TextContent);
        Assert.IsNull(label.QuerySelector(".bit-chg-itx"));
        Assert.IsNull(label.QuerySelector(".bit-chg-dsc"));

        // A description the template took over is not pointed at either.
        Assert.IsNull(component.FindAll(".bit-chg-inp")[0].GetAttribute("aria-describedby"));

        // The option next to it keeps the built-in content.
        Assert.AreEqual("Plain", component.FindAll(".bit-chg-itl")[1].QuerySelector(".bit-chg-itx")!.TextContent);

        component.FindAll(".bit-chg-inp")[0].Change(true);

        Assert.AreEqual("Custom:0:True", component.Find(".tpl").TextContent);
    }

    [TestMethod]
    public void BitChoiceGroupOptionDisabledShouldNotBeCheckedAndSaySoOnItsInputAndItem()
    {
        string? value = null;

        var component = RenderGroup(group =>
        {
            group.Bind(p => p.Value, value, v => value = v);
            group.AddChildContent<BitChoiceGroupOption<string>>(o => o.Add(p => p.Text, "A").Add(p => p.Value, "a"));
            group.AddChildContent<BitChoiceGroupOption<string>>(o => o.Add(p => p.Text, "B").Add(p => p.Value, "b").Add(p => p.IsDisabled, true));
        });

        var inputs = component.FindAll(".bit-chg-inp");
        var containers = component.FindAll(".bit-chg-icn");

        Assert.IsTrue(inputs[1].HasAttribute("disabled"));
        Assert.AreEqual("true", inputs[1].GetAttribute("aria-disabled"));
        Assert.IsTrue(containers[1].ClassList.Contains("bit-chg-ids"));

        Assert.IsFalse(inputs[0].HasAttribute("disabled"));
        Assert.IsNull(inputs[0].GetAttribute("aria-disabled"));
        Assert.IsFalse(containers[0].ClassList.Contains("bit-chg-ids"));

        inputs[1].Change(true);

        Assert.IsNull(value);
        Assert.IsFalse(component.FindComponents<BitChoiceGroupOption<string>>()[1].Instance.IsSelected);
    }

    [TestMethod]
    public void BitChoiceGroupOptionShouldBeToldItsIndexAndWhetherItIsSelected()
    {
        string? value = "b";

        var component = RenderGroup(group =>
        {
            group.Bind(p => p.Value, value, v => value = v);
            group.AddChildContent<BitChoiceGroupOption<string>>(o => o.Add(p => p.Text, "A").Add(p => p.Value, "a"));
            group.AddChildContent<BitChoiceGroupOption<string>>(o => o.Add(p => p.Text, "B").Add(p => p.Value, "b"));
            group.AddChildContent<BitChoiceGroupOption<string>>(o => o.Add(p => p.Text, "C").Add(p => p.Value, "c"));
        });

        var options = component.FindComponents<BitChoiceGroupOption<string>>().Select(o => o.Instance).ToArray();

        CollectionAssert.AreEqual(new[] { 0, 1, 2 }, options.Select(o => o.Index).ToArray());
        CollectionAssert.AreEqual(new[] { false, true, false }, options.Select(o => o.IsSelected).ToArray());
        Assert.IsTrue(component.FindAll(".bit-chg-icn")[1].ClassList.Contains("bit-chg-ich"));

        component.FindAll(".bit-chg-inp")[2].Change(true);

        Assert.AreEqual("c", value);
        CollectionAssert.AreEqual(new[] { false, false, true }, options.Select(o => o.IsSelected).ToArray());
        Assert.IsFalse(component.FindAll(".bit-chg-icn")[1].ClassList.Contains("bit-chg-ich"));
        Assert.IsTrue(component.FindAll(".bit-chg-icn")[2].ClassList.Contains("bit-chg-ich"));
    }

    [TestMethod]
    public void BitChoiceGroupOptionOutsideAChoiceGroupShouldRenderNothing()
    {
        var component = RenderComponent<BitChoiceGroupOption<string>>(parameters =>
        {
            parameters.Add(p => p.Text, "Alone");
            parameters.Add(p => p.Value, "alone");
        });

        Assert.AreEqual(string.Empty, component.Markup.Trim());
    }

    private IRenderedComponent<BitChoiceGroup<BitChoiceGroupOption<string>, string>> RenderGroup(
        System.Action<ComponentParameterCollectionBuilder<BitChoiceGroup<BitChoiceGroupOption<string>, string>>> build)
    {
        return RenderComponent(build);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task APickThePageHoldsBackIsDrawnOnceItIsAccepted(bool useOptions)
    {
        var component = RenderComponent<BitChoiceGroupHeldPickTest>(p => p.Add(x => x.UseOptions, useOptions));
        bool[] Checked() => [.. component.FindAll(".bit-chg-icn input").Select(i => i.HasAttribute("checked"))];

        var pick = component.FindAll(".bit-chg-icn input")[1].ChangeAsync(new ChangeEventArgs { Value = true });
        CollectionAssert.AreEqual(new[] { true, false }, Checked());

        await component.InvokeAsync(component.Instance.Accept);
        await pick;

        CollectionAssert.AreEqual(new[] { false, true }, Checked());
    }

    [TestMethod]
    public async Task TheRadiosOfOptionsFollowAValidationStateThatChangesOnItsOwn()
    {
        var component = RenderComponent<BitChoiceGroupValidatedOptionsTest>();
        int Invalid() => component.FindAll(".bit-chg-icn input[aria-invalid=true]").Count;

        await component.InvokeAsync(component.Instance.Reject);
        Assert.AreEqual("true", component.Find(".bit-chg").GetAttribute("aria-invalid"));
        Assert.AreEqual(2, Invalid());

        await component.InvokeAsync(component.Instance.Clear);
        Assert.IsFalse(component.Find(".bit-chg").HasAttribute("aria-invalid"));
        Assert.AreEqual(0, Invalid());
    }
}
