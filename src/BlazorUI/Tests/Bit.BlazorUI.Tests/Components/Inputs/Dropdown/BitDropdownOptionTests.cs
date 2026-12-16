using System;
using System.Linq;
using Bunit;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Inputs.Dropdown;

/// <summary>
/// The BitDropdownOption on its own: what each of its parameters puts into the item the dropdown renders for it (its text,
/// value, id, tooltip, name, icon, class and style), its item types, its hidden and disabled states, the IsSelected the
/// dropdown writes back onto it, and how the dropdown follows an option that is renamed or taken away at run time.
/// </summary>
[TestClass]
public class BitDropdownOptionTests : BunitTestContext
{
    [TestMethod]
    public void BitDropdownOptionShouldRenderItsTextIdTitleAndAriaLabelOnItsOption()
    {
        var component = RenderDropdown(dropdown =>
        {
            dropdown.AddChildContent<BitDropdownOption<string>>(o => o
                .Add(p => p.Text, "Apple")
                .Add(p => p.Value, "a")
                .Add(p => p.Id, "apple")
                .Add(p => p.Title, "A red fruit")
                .Add(p => p.AriaLabel, "Fresh apple"));
            dropdown.AddChildContent<BitDropdownOption<string>>(o => o.Add(p => p.Text, "Banana").Add(p => p.Value, "b"));
        });

        var options = component.FindAll("[role=option]");

        Assert.AreEqual(2, options.Count);
        Assert.AreEqual("apple", options[0].Id);
        Assert.AreEqual("A red fruit", options[0].GetAttribute("title"));
        Assert.AreEqual("Fresh apple", options[0].GetAttribute("aria-label"));
        Assert.AreEqual("Apple", options[0].QuerySelector(".bit-drp-itx")!.TextContent.Trim());

        Assert.IsFalse(options[1].HasAttribute("id"));
        Assert.IsNull(options[1].GetAttribute("title"));
        Assert.IsNull(options[1].GetAttribute("aria-label"));
        Assert.AreEqual("Banana", options[1].QuerySelector(".bit-drp-itx")!.TextContent.Trim());
    }

    [TestMethod]
    public void BitDropdownOptionShouldPutItsClassAndStyleOnTheWrapperOfItsOption()
    {
        var component = RenderDropdown(dropdown =>
        {
            dropdown.AddChildContent<BitDropdownOption<string>>(o => o
                .Add(p => p.Text, "Apple")
                .Add(p => p.Value, "a")
                .Add(p => p.Class, "own-option")
                .Add(p => p.Style, "color:red"));
            dropdown.AddChildContent<BitDropdownOption<string>>(o => o.Add(p => p.Text, "Banana").Add(p => p.Value, "b"));
        });

        var wrappers = component.FindAll("[role=option]").Select(o => o.ParentElement!).ToArray();

        Assert.AreEqual("presentation", wrappers[0].GetAttribute("role"));
        Assert.IsTrue(wrappers[0].ClassList.Contains("own-option"));
        Assert.AreEqual("color:red", wrappers[0].GetAttribute("style"));

        Assert.IsFalse(wrappers[1].ClassList.Contains("own-option"));
        Assert.IsTrue(string.IsNullOrEmpty(wrappers[1].GetAttribute("style")));
    }

    [TestMethod]
    public void BitDropdownOptionShouldRenderItsIconPreferringTheIconInfoOverTheIconName()
    {
        var component = RenderDropdown(dropdown =>
        {
            dropdown.AddChildContent<BitDropdownOption<string>>(o => o.Add(p => p.Text, "A").Add(p => p.Value, "a").Add(p => p.IconName, "Calendar"));
            dropdown.AddChildContent<BitDropdownOption<string>>(o => o
                .Add(p => p.Text, "B")
                .Add(p => p.Value, "b")
                .Add(p => p.IconName, "Calendar")
                .Add(p => p.Icon, BitIconInfo.Css("my-icon")));
            dropdown.AddChildContent<BitDropdownOption<string>>(o => o.Add(p => p.Text, "C").Add(p => p.Value, "c"));
        });

        var options = component.FindAll("[role=option]");

        var named = options[0].QuerySelector(".bit-drp-iic")!;
        Assert.IsTrue(named.ClassList.Contains("bit-icon--Calendar"));
        Assert.AreEqual("true", named.GetAttribute("aria-hidden"));

        var info = options[1].QuerySelector(".bit-drp-iic")!;
        Assert.IsTrue(info.ClassList.Contains("my-icon"));
        Assert.IsFalse(info.ClassList.Contains("bit-icon--Calendar"));

        Assert.IsNull(options[2].QuerySelector(".bit-drp-iic"));
    }

    [TestMethod]
    public void BitDropdownOptionShouldBeSelectedByAClickAndBeToldItIsSelected()
    {
        string? value = null;

        var component = RenderDropdown(dropdown =>
        {
            dropdown.Bind(p => p.Value, value, v => value = v);
            dropdown.AddChildContent<BitDropdownOption<string>>(o => o.Add(p => p.Text, "Apple").Add(p => p.Value, "a"));
            dropdown.AddChildContent<BitDropdownOption<string>>(o => o.Add(p => p.Text, "Banana").Add(p => p.Value, "b"));
        });

        var options = component.FindComponents<BitDropdownOption<string>>().Select(o => o.Instance).ToArray();

        Assert.IsFalse(options.Any(o => o.IsSelected));

        component.FindAll("[role=option]")[1].Click();

        Assert.AreEqual("b", value);
        Assert.IsFalse(options[0].IsSelected);
        Assert.IsTrue(options[1].IsSelected);

        var rendered = component.FindAll("[role=option]");

        Assert.AreEqual("false", rendered[0].GetAttribute("aria-selected"));
        Assert.AreEqual("true", rendered[1].GetAttribute("aria-selected"));
        Assert.IsTrue(rendered[1].ClassList.Contains("bit-drp-sel"));
        StringAssert.Contains(component.Find(".bit-drp-tdp").TextContent, "Banana");
    }

    [TestMethod]
    public void BitDropdownOptionDisabledShouldSaySoAndNotBeSelected()
    {
        string? value = null;

        var component = RenderDropdown(dropdown =>
        {
            dropdown.Bind(p => p.Value, value, v => value = v);
            dropdown.AddChildContent<BitDropdownOption<string>>(o => o.Add(p => p.Text, "Apple").Add(p => p.Value, "a"));
            dropdown.AddChildContent<BitDropdownOption<string>>(o => o.Add(p => p.Text, "Banana").Add(p => p.Value, "b").Add(p => p.IsDisabled, true));
        });

        var options = component.FindAll("[role=option]");

        Assert.IsTrue(options[1].HasAttribute("disabled"));
        Assert.AreEqual("true", options[1].GetAttribute("aria-disabled"));
        Assert.IsFalse(options[0].HasAttribute("disabled"));
        Assert.IsNull(options[0].GetAttribute("aria-disabled"));

        options[1].Click();

        Assert.IsNull(value);
        Assert.IsFalse(component.FindComponents<BitDropdownOption<string>>()[1].Instance.IsSelected);
    }

    [TestMethod]
    public void BitDropdownOptionHiddenShouldStayInTheListButOutOfSight()
    {
        var component = RenderDropdown(dropdown =>
        {
            dropdown.AddChildContent<BitDropdownOption<string>>(o => o.Add(p => p.Text, "Apple").Add(p => p.Value, "a"));
            dropdown.AddChildContent<BitDropdownOption<string>>(o => o.Add(p => p.Text, "Banana").Add(p => p.Value, "b").Add(p => p.IsHidden, true));
        });

        var options = component.FindAll("[role=option]");

        Assert.AreEqual(2, options.Count);
        Assert.IsFalse((options[0].GetAttribute("style") ?? string.Empty).Contains("display:none"));
        StringAssert.StartsWith(options[1].GetAttribute("style"), "display:none;");
    }

    [TestMethod]
    public void BitDropdownOptionShouldRenderAsAHeaderOrADividerByItsItemType()
    {
        var component = RenderDropdown(dropdown =>
        {
            dropdown.AddChildContent<BitDropdownOption<string>>(o => o.Add(p => p.Text, "Fruits").Add(p => p.ItemType, BitDropdownItemType.Header));
            dropdown.AddChildContent<BitDropdownOption<string>>(o => o.Add(p => p.Text, "Apple").Add(p => p.Value, "a"));
            dropdown.AddChildContent<BitDropdownOption<string>>(o => o.Add(p => p.ItemType, BitDropdownItemType.Divider));
            dropdown.AddChildContent<BitDropdownOption<string>>(o => o.Add(p => p.Text, "Carrot").Add(p => p.Value, "c"));
        });

        var header = component.Find(".bit-drp-ihd");
        var options = component.FindAll("[role=option]");

        Assert.AreEqual("Fruits", header.TextContent.Trim());
        Assert.AreEqual(1, component.FindAll(".bit-drp-sep").Count);
        Assert.AreEqual("true", component.Find(".bit-drp-sep").GetAttribute("aria-hidden"));

        // Only the normal options are options of the listbox, and the one under the header is described by it.
        Assert.AreEqual(2, options.Count);
        Assert.IsFalse(string.IsNullOrEmpty(header.Id));
        Assert.AreEqual(header.Id, options[0].GetAttribute("aria-describedby"));
    }

    [TestMethod]
    public void BitDropdownOptionShouldShowItsNewTextInTheSelectionWhenItIsRenamed()
    {
        var component = RenderComponent<BitDropdownOptionTest>(parameters => parameters.Add(p => p.InitialValue, "2"));

        StringAssert.Contains(component.Find(".bit-drp-tdp").TextContent, "Second");

        component.Render(parameters => parameters.Add(p => p.SecondText, "Renamed"));

        StringAssert.Contains(component.Find(".bit-drp-tdp").TextContent, "Renamed");
        Assert.IsFalse(component.Find(".bit-drp-tdp").TextContent.Contains("Second"));
        Assert.AreEqual("Renamed", component.FindAll("[role=option]")[1].QuerySelector(".bit-drp-itx")!.TextContent.Trim());
    }

    [TestMethod]
    public void BitDropdownOptionShouldLeaveTheDropdownAndItsSelectionWhenItIsRemoved()
    {
        var component = RenderComponent<BitDropdownOptionTest>(parameters => parameters.Add(p => p.InitialValue, "2"));

        var dropdown = component.FindComponent<BitDropdown<BitDropdownOption<string>, string>>();

        Assert.AreEqual(2, dropdown.Instance.Items!.Count);

        component.Render(parameters => parameters.Add(p => p.ShowSecond, false));

        Assert.AreEqual(1, dropdown.Instance.Items!.Count);
        Assert.AreEqual(1, component.FindAll("[role=option]").Count);
        Assert.IsFalse(component.Find(".bit-drp-tdp").TextContent.Contains("Second"));

        component.Render(parameters => parameters.Add(p => p.ShowSecond, true));

        Assert.AreEqual(2, dropdown.Instance.Items!.Count);
        CollectionAssert.AreEqual(new[] { "First", "Second" },
                                  component.FindAll("[role=option] .bit-drp-itx").Select(t => t.TextContent.Trim()).ToArray());
    }

    [TestMethod]
    public void BitDropdownOptionOutsideADropdownShouldRenderNothing()
    {
        var component = RenderComponent<BitDropdownOption<string>>(parameters =>
        {
            parameters.Add(p => p.Text, "Alone");
            parameters.Add(p => p.Value, "alone");
        });

        Assert.AreEqual(string.Empty, component.Markup.Trim());
    }

    private IRenderedComponent<BitDropdown<BitDropdownOption<string>, string>> RenderDropdown(
        Action<ComponentParameterCollectionBuilder<BitDropdown<BitDropdownOption<string>, string>>> build)
    {
        return RenderComponent(build);
    }
}
