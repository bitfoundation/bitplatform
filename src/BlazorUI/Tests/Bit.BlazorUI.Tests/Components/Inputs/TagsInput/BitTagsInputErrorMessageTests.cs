using System.Collections.Generic;
using System.Threading.Tasks;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Inputs.TagsInput;

/// <summary>
/// Covers what is the tags input's own of the rejection BitInputErrorContractTests holds every input to: a message about
/// the tags as a whole, apart from the sentence saying why the last tag typed was refused.
/// </summary>
[TestClass]
public class BitTagsInputErrorMessageTests : BunitTestContext
{
    [TestMethod]
    public void BitTagsInputErrorMessageShouldBeHeardAheadOfTheDescriptionAndTheCount()
    {
        var component = RenderComponent<BitTagsInput>(parameters =>
        {
            parameters.Add(p => p.Description, "Three at most.");
            parameters.Add(p => p.MaxTags, 3);
            parameters.Add(p => p.DefaultValue, ["one"]);
            parameters.Add(p => p.ErrorMessage, "Pick another set.");
            parameters.Add(p => p.InputHtmlAttributes, new Dictionary<string, object> { ["aria-describedby"] = "my-hint" });
        });

        var ids = component.Find(".bit-tgi-inp").GetAttribute("aria-describedby")!.Split(' ');

        Assert.HasCount(1, component.FindAll(".bit-tgi-erm + .bit-tgi-dsr"));
        Assert.HasCount(4, ids);
        Assert.AreEqual("my-hint", ids[0]);
        Assert.AreEqual(component.Find(".bit-tgi-erm").Id, ids[1]);
        Assert.AreEqual(component.Find(".bit-tgi-dsc").Id, ids[2]);
        Assert.AreEqual(component.Find(".bit-tgi-cvs").Id, ids[3]);
    }

    [TestMethod]
    public async Task BitTagsInputErrorMessageShouldStandBesideTheRefusalOfATag()
    {
        var component = RenderComponent<BitTagsInput>(parameters =>
        {
            parameters.Add(p => p.MinLength, 3);
            parameters.Add(p => p.ShowInvalidMessage, true);
            parameters.Add(p => p.ErrorMessage, "Pick another set.");
        });

        await component.Find(".bit-tgi-inp").InputAsync(new ChangeEventArgs { Value = "ab" });
        await component.Find(".bit-tgi-inp").KeyDownAsync(Key.Enter);

        // Each is said out of a region of its own, so neither cuts the other short.
        Assert.AreEqual("Pick another set.", component.Find(".bit-tgi-erm").TextContent.Trim());
        Assert.AreEqual("ab was not added. A tag must be at least 3 characters.", component.Find(".bit-tgi-ivm").TextContent.Trim());
        Assert.AreEqual("ab was not added. A tag must be at least 3 characters.", component.Find(".bit-tgi-lvr").TextContent.Trim());
        Assert.AreEqual("Pick another set.", component.Find("[role=status].bit-tgi-vsh").TextContent.Trim());
    }
}
