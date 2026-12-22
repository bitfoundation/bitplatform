using System.Collections.Generic;
using System.Threading.Tasks;
using Bunit;
using Bunit.TestDoubles;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.MarkdownViewer;

/// <summary>
/// When BitMarkdownViewer renders: a page rendering with every parameter as it was draws nothing again (the
/// MarkdownEditor's preview, on every move of its caret), while every input of the root and the document - the source,
/// the pipeline, a class, a style, the direction, the name, the tab stop, inline, a splatted attribute, the task
/// handler - draws it, a template draws on every pass, the tree an OnParsed handler rewrites after an await is drawn, and
/// so is a new address for its in-page links.
/// </summary>
[TestClass]
public class BitMarkdownViewerRenderTests : BunitTestContext
{
    private const string Source = "# Title\n\nSee [the end](#end).\n\n- [ ] task";

    private string _label = "first";

    private void NavigateTo(string uri) => Services.GetRequiredService<BunitNavigationManager>().NavigateTo(uri);

    private IRenderedComponent<BitMarkdownViewer> Render(System.Action<ComponentParameterCollectionBuilder<BitMarkdownViewer>>? more = null)
        => RenderComponent<BitMarkdownViewer>(parameters =>
        {
            parameters.Add(p => p.Markdown, Source);
            parameters.Add(p => p.Pipeline, BitMarkdownPipelines.GitHub);
            parameters.Add(p => p.HtmlAttributes, new Dictionary<string, object> { ["data-x"] = "1" });
            more?.Invoke(parameters);
        });

    // The parameters a page renders the viewer with, as at first, and then the change.
    // The source is built anew, as a page building it would, and the attributes are a dictionary of their own.
    private static void Again(IRenderedComponent<BitMarkdownViewer> component, System.Action<ComponentParameterCollectionBuilder<BitMarkdownViewer>>? change = null,
                              Dictionary<string, object>? attributes = null, string? markdown = null, BitMarkdownPipeline? pipeline = null)
        => component.Render(parameters =>
        {
            parameters.Add(p => p.Markdown, markdown ?? string.Concat("# Title\n\nSee [the end](#end).", "\n\n- [ ] task"));
            parameters.Add(p => p.Pipeline, pipeline ?? BitMarkdownPipelines.GitHub);
            parameters.Add(p => p.HtmlAttributes, attributes ?? new Dictionary<string, object> { ["data-x"] = "1" });
            change?.Invoke(parameters);
        });

    [TestMethod]
    public void APageRenderingWithTheSameParametersShouldDrawNothingAgain()
    {
        var component = Render();
        var renders = component.RenderCount;

        Again(component);
        Again(component);

        Assert.AreEqual(renders, component.RenderCount);
    }

    [TestMethod]
    [DataRow("Markdown")]
    [DataRow("Pipeline")]
    [DataRow("Class")]
    [DataRow("Style")]
    [DataRow("Dir")]
    [DataRow("AriaLabel")]
    [DataRow("TabIndex")]
    [DataRow("Inline")]
    [DataRow("AttributeValue")]
    [DataRow("AttributeAdded")]
    [DataRow("OnTaskChanged")]
    [DataRow("Id")]
    public void EachInputOfTheRootAndTheDocumentShouldDrawItAgain(string change)
    {
        var component = Render();
        var renders = component.RenderCount;

        var attributes = change switch
        {
            "AttributeValue" => new Dictionary<string, object> { ["data-x"] = "2" },
            "AttributeAdded" => new Dictionary<string, object> { ["data-x"] = "1", ["data-y"] = "1" },
            _ => null
        };
        Again(component, parameters =>
        {
            switch (change)
            {
                case "Class": parameters.Add(p => p.Class, "mine"); break;
                case "Style": parameters.Add(p => p.Style, "color: red"); break;
                case "Dir": parameters.Add(p => p.Dir, BitDir.Auto); break;
                case "AriaLabel": parameters.Add(p => p.AriaLabel, "Notes"); break;
                case "TabIndex": parameters.Add(p => p.TabIndex, "0"); break;
                case "Inline": parameters.Add(p => p.Inline, true); break;
                case "OnTaskChanged": parameters.Add(p => p.OnTaskChanged, (BitMarkdownViewerTaskChangedEventArgs _) => { }); break;
                case "Id": parameters.Add(p => p.Id, "notes"); break;
            }
        }, attributes, change == "Markdown" ? "# Other" : null, change == "Pipeline" ? BitMarkdownPipelines.Basic : null);

        Assert.AreEqual(renders + 1, component.RenderCount);
        var root = component.Find(".bit-mdv");
        switch (change)
        {
            case "Markdown": Assert.AreEqual("Other", component.Find("h1").TextContent); break;
            case "Class": Assert.IsTrue(root.ClassList.Contains("mine")); break;
            case "AttributeValue": Assert.AreEqual("2", root.GetAttribute("data-x")); break;
            case "AttributeAdded": Assert.AreEqual("1", root.GetAttribute("data-y")); break;
            case "OnTaskChanged": Assert.IsFalse(component.Find("input[type=checkbox]").HasAttribute("disabled")); break;
            case "Id": Assert.AreEqual("notes", root.Id); break;
            case "Dir": Assert.AreEqual("auto", root.GetAttribute("dir")); break;
        }
    }

    [TestMethod]
    public void ATemplateShouldDrawOnEveryPassOfThePage()
    {
        var component = Render(parameters => parameters.Add(p => p.LinkTemplate, link => builder => builder.AddContent(0, _label)));
        StringAssert.Contains(component.Find(".bit-mdv").TextContent, "first");

        _label = "second";
        Again(component, parameters => parameters.Add(p => p.LinkTemplate, link => builder => builder.AddContent(0, _label)));

        StringAssert.Contains(component.Find(".bit-mdv").TextContent, "second", "A template may draw what its page holds.");
    }

    [TestMethod]
    public void ATemplateTakenAwayShouldLeaveWhatTheViewerDrawsItself()
    {
        var component = Render(parameters => parameters.Add(p => p.LinkTemplate, link => builder => builder.AddContent(0, _label)));

        Again(component, parameters => parameters.Add(p => p.LinkTemplate, (RenderFragment<BitMarkdownLinkNode>?)null));

        Assert.AreEqual("the end", component.Find(".bit-mdv a").TextContent);
    }

    [TestMethod]
    public void ATreeAnOnParsedHandlerRewritesAfterAnAwaitShouldBeDrawn()
    {
        var component = Render(parameters => parameters.Add(p => p.OnParsed, async (BitMarkdownDocumentNode document) =>
        {
            await Task.Yield();
            var paragraph = new BitMarkdownParagraphNode();
            paragraph.Inlines.Add(new BitMarkdownTextNode("added"));
            document.Children.Add(paragraph);
        }));

        component.WaitForAssertion(() => StringAssert.Contains(component.Find(".bit-mdv").TextContent, "added"));
    }

    [TestMethod]
    public void ANewAddressShouldDrawTheInPageLinksAgainstIt()
    {
        NavigateTo("/a");
        var component = Render();
        StringAssert.EndsWith(component.Find("a[href*='#end']").GetAttribute("href"), "/a#end");

        NavigateTo("/b?tab=2");

        component.WaitForAssertion(() => StringAssert.EndsWith(component.Find("a[href*='#end']").GetAttribute("href"), "/b?tab=2#end"));
    }
}
