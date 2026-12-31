using System.Collections.Generic;
using System.Threading.Tasks;
using Bunit;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras;

/// <summary>
/// Covers what is the code, Markdown and block editors' own of the rejection BitInputErrorContractTests holds every input
/// to: the message ahead of what already describes the editor, and the many texts of a block document.
/// </summary>
[TestClass]
public class BitEditorErrorMessageTests : BunitTestContext
{
    [TestMethod]
    public void TheCodeEditorShouldBeDescribedByTheMessageFirst()
    {
        var component = RenderComponent<BitCodeEditor>(parameters => parameters.Add(p => p.Language, "sql"));

        var before = component.Find("textarea").GetAttribute("aria-describedby")!;

        component.Render(parameters => parameters.Add(p => p.ErrorMessage, "Only SELECT queries run here."));

        Assert.HasCount(1, component.FindAll(".bit-cde-bdy + .bit-cde-erm"));
        Assert.AreEqual($"{component.Find(".bit-cde-erm").Id} {before}", component.Find("textarea").GetAttribute("aria-describedby"));
    }

    [TestMethod]
    public void TheMarkdownEditorShouldBeDescribedByTheMessageFirst()
    {
        var component = RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Add(p => p.Description, "Markdown is supported.");
            parameters.Add(p => p.MaxLength, 100);
            parameters.Add(p => p.ErrorMessage, "It reads like spam.");
        });

        var ids = component.Find(".bit-mde-txa").GetAttribute("aria-describedby")!.Split(' ');

        Assert.HasCount(1, component.FindAll(".bit-mde-bdy + .bit-mde-erm + .bit-mde-des"));
        Assert.HasCount(3, ids);
        Assert.AreEqual(component.Find(".bit-mde-erm").Id, ids[0]);
        Assert.AreEqual(component.Find(".bit-mde-des").Id, ids[1]);
    }

    [TestMethod]
    public void TheTextEditorsShouldKeepTheAriaInvalidOfThePage()
    {
        var attributes = new Dictionary<string, object> { ["aria-invalid"] = "spelling" };

        var code = RenderComponent<BitCodeEditor>(parameters => parameters.Add(p => p.InputHtmlAttributes, attributes));
        var markdown = RenderComponent<BitMarkdownEditor>(parameters => parameters.Add(p => p.InputHtmlAttributes, attributes));

        Assert.AreEqual("spelling", code.Find("textarea").GetAttribute("aria-invalid"));
        Assert.AreEqual("spelling", markdown.Find("textarea").GetAttribute("aria-invalid"));
    }

    [TestMethod]
    public void TheBlockEditorShouldMarkEveryTextAndDescribeTheGroupOnce()
    {
        var component = RenderComponent<BitBlockEditor>(parameters =>
        {
            parameters.Add(p => p.Value, BitBlockDocument.FromMarkdown("one\n\ntwo"));
            parameters.Add(p => p.HtmlAttributes, new Dictionary<string, object> { ["aria-describedby"] = "my-hint" });
        });

        Assert.AreEqual("my-hint", component.Find(".bit-bke").GetAttribute("aria-describedby"));
        Assert.IsEmpty(component.FindAll("[aria-invalid]"));

        // The blocks are drawn again for it, though nothing in the document changed.
        component.Render(parameters => parameters.Add(p => p.ErrorMessage, "It reads like spam."));

        Assert.HasCount(2, component.FindAll(".bit-bke-txt[role=textbox][aria-invalid=true]"));
        Assert.IsFalse(component.Find(".bit-bke").HasAttribute("aria-invalid"), "A group takes no aria-invalid.");
        Assert.AreEqual($"{component.Find(".bit-bke-erm").Id} my-hint", component.Find(".bit-bke").GetAttribute("aria-describedby"));
        Assert.IsEmpty(component.FindAll(".bit-bke-txt[aria-describedby]"), "Read at every block, the message would bury the document.");

        component.Render(parameters => parameters.Add(p => p.ErrorMessage, (string?)null));

        Assert.IsEmpty(component.FindAll("[aria-invalid]"));
    }

    [TestMethod]
    public async Task TheBlockEditorShouldMarkTheTreeWhileBlocksAreSelected()
    {
        var component = RenderComponent<BitBlockEditor>(parameters =>
        {
            parameters.Add(p => p.Value, BitBlockDocument.FromMarkdown("one\n\ntwo"));
            parameters.Add(p => p.Invalid, true);
        });

        Assert.IsFalse(component.Find(".bit-bke-doc").HasAttribute("aria-invalid"));

        var id = component.Instance.Document.Blocks[0].Id;
        await component.InvokeAsync(() => component.Instance._OnSelectBlocks(null, null, 0, id, id));

        Assert.AreEqual("tree", component.Find(".bit-bke-doc").GetAttribute("role"));
        Assert.AreEqual("true", component.Find(".bit-bke-doc").GetAttribute("aria-invalid"));
        Assert.IsEmpty(component.FindAll(".bit-bke-txt[aria-invalid]"), "While blocks are selected their texts are no textboxes.");
    }
}
