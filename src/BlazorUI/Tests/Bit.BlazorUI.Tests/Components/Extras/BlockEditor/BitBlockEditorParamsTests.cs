using System.Collections.Generic;
using Bunit;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.BlockEditor;

/// <summary>
/// The BitParams cascade of the block editor: its document, its label and what is wrong with it stay on each editor, and the
/// app's block types are in place for the first document.
/// </summary>
[TestClass]
public class BitBlockEditorParamsTests : BitParamsTestsBase<BitBlockEditor, BitBlockEditorParams>
{
    protected override string[] NotCascaded =>
    [
        nameof(BitBlockEditor.ErrorMessage),
        nameof(BitBlockEditor.Invalid),
        nameof(BitBlockEditor.Label),
    ];

    [TestMethod]
    public void TheCascadedValuesShouldShow()
    {
        var component = RenderCascaded(new BitBlockEditorParams
        {
            Placeholder = "Write something",
            Strings = new() { Document = "Page" },
            Classes = new() { Document = "cascaded" },
            Styles = new() { Document = "margin:1px" },
        });

        Assert.AreEqual("Page", component.Find(".bit-bke").GetAttribute("aria-label"));
        Assert.IsNotNull(component.Find("[data-placeholder='Write something']"));
        Assert.AreEqual("margin:1px", component.Find(".bit-bke-doc.cascaded").GetAttribute("style"));
    }

    [TestMethod]
    public void TheCascadedBlockTypesShouldDrawTheFirstDocument()
    {
        var status = new BitBlockType
        {
            Name = "status",
            Kind = BitBlockKind.Atom,
            View = context => builder => builder.AddMarkupContent(0, $"<b class=\"status\">{context.Block.GetProp("value")}</b>"),
        };

        var component = RenderCascaded(new BitBlockEditorParams { BlockTypes = [status] }, new()
        {
            [nameof(BitBlockEditor.DefaultValue)] = new BitBlockDocument([new BitBlock { Type = "status", Props = new Dictionary<string, string> { ["value"] = "Done" } }]),
        });

        Assert.AreEqual("Done", component.Find(".status").TextContent);
    }

    [TestMethod]
    public void ABlockTypeAddedToTheCascadedListInPlaceShouldDrawItsBlocks()
    {
        var types = new List<BitBlockType>();
        var cascaded = new BitBlockEditorParams { BlockTypes = types };

        var component = RenderCascaded(cascaded, new()
        {
            [nameof(BitBlockEditor.DefaultValue)] = new BitBlockDocument([new BitBlock { Type = "status" }]),
        });
        Assert.AreEqual(0, component.FindAll(".status").Count);

        types.Add(new()
        {
            Name = "status",
            Kind = BitBlockKind.Atom,
            View = _ => builder => builder.AddMarkupContent(0, "<b class=\"status\">Done</b>"),
        });
        component.Render(parameters => parameters.Add(p => p.Parameters, new List<IBitComponentParams> { cascaded }));

        Assert.AreEqual("Done", component.Find(".status").TextContent);
    }
}
