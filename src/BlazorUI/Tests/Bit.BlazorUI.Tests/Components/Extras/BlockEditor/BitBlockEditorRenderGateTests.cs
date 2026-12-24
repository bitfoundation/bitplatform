using System.Linq;
using System.Threading.Tasks;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.BlockEditor;

/// <summary>
/// The blocks of BitBlockEditor behind their render gate (_BitBlockEditorBlocksGate): a report of typed text, handed back
/// by a page bound to the value, and a report of the selection for the toolbar draw no block again, while an edit of the
/// blocks, the block menu closing, the page's own render, a parameter the page changes as it takes a report, and any
/// report while an app's type draws its blocks with a view, draw them all, with the text typed before.
/// </summary>
[TestClass]
public class BitBlockEditorRenderGateTests : BunitTestContext
{
    [TestInitialize]
    public void SetupJsInterop()
    {
        Context.JSInterop.SetupVoid("BitBlazorUI.BlockEditor.setup");
        Context.JSInterop.SetupVoid("BitBlazorUI.BlockEditor.sync");
        Context.JSInterop.SetupVoid("BitBlazorUI.BlockEditor.focus");
        Context.JSInterop.SetupVoid("BitBlazorUI.BlockEditor.dispose");
        Context.JSInterop.Setup<string[]?>("BitBlazorUI.BlockEditor.caret").SetResult(null);
    }

    // A page bound to the editor's value the way @bind-Value is, whose atoms show a count it keeps, and which changes one
    // of the editor's parameters (Change) as it takes a report.
    private sealed class Host : ComponentBase
    {
        [Parameter] public BitBlockDocument? Doc { get; set; }

        [Parameter] public string? Change { get; set; }

        // Whether the page registers its counter type, whose view draws the count.
        [Parameter] public bool WithView { get; set; }

        public int Count { get; set; }

        private BitBlockEditorClassStyles? _classes;
        private BitBlockEditorClassStyles? _styles;
        private bool _disabled;
        private bool _readOnly;
        private string? _placeholder = "Write here";
        private BitBlockEditorStrings? _strings;
        private BitBlockType[]? _types;

        private BitBlockType Counter(string? label) => new()
        {
            Name = "counter",
            Kind = BitBlockKind.Atom,
            View = context => builder =>
            {
                builder.OpenElement(0, "span");
                builder.AddAttribute(1, "class", "count");
                builder.AddContent(2, label ?? Count.ToString(System.Globalization.CultureInfo.InvariantCulture));
                builder.CloseElement();
            }
        };

        // A type of text with no view of its own, named in the label of its blocks.
        private static BitBlockType Note(string label) => new() { Name = "note", Kind = BitBlockKind.Text, SlashLabel = label };

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<BitBlockEditor>(0);
            builder.AddComponentParameter(1, nameof(BitBlockEditor.BlockTypes), _types ??= Change == "BlockTypes" ? [Note("Note")] : WithView ? [Counter(null)] : null);
            builder.AddComponentParameter(2, nameof(BitBlockEditor.Classes), _classes);
            builder.AddComponentParameter(3, nameof(BitBlockEditor.Disabled), _disabled);
            builder.AddComponentParameter(4, nameof(BitBlockEditor.Placeholder), _placeholder);
            builder.AddComponentParameter(5, nameof(BitBlockEditor.ReadOnly), _readOnly);
            builder.AddComponentParameter(6, nameof(BitBlockEditor.Strings), _strings);
            builder.AddComponentParameter(7, nameof(BitBlockEditor.Styles), _styles);
            builder.AddComponentParameter(8, nameof(BitBlockEditor.Value), Doc);
            builder.AddComponentParameter(9, nameof(BitBlockEditor.ValueChanged), EventCallback.Factory.Create<BitBlockDocument?>(this, OnValueChanged));
            builder.CloseComponent();
        }

        private void OnValueChanged(BitBlockDocument? value)
        {
            Doc = value;
            switch (Change)
            {
                case "Classes": _classes = new() { Block = "typed" }; break;
                case "Styles": _styles = new() { Block = "color:red;" }; break;
                case "Disabled": _disabled = true; break;
                case "ReadOnly": _readOnly = true; break;
                case "Placeholder": _placeholder = "Say something"; break;
                case "Strings": _strings = new() { BlockPosition = "{0} #{1}/{2}" }; break;
                case "BlockTypes": _types = [Note("Memo")]; break;
                case "Count": Count++; break;
            }
        }

        public void Rerender() => StateHasChanged();
    }

    private static BitBlock P(string id, string text = "") => new() { Id = id, Type = "paragraph", Text = text };

    private IRenderedComponent<Host> Render(string? change = null, BitBlockDocument? doc = null, bool withView = false)
        => RenderComponent<Host>(parameters =>
        {
            parameters.Add(p => p.WithView, withView);
            parameters.Add(p => p.Doc, doc ?? new BitBlockDocument([P("a", "one"), new BitBlock { Id = "c", Type = "counter" }, P("b", "two")]));
            parameters.Add(p => p.Change, change);
        });

    private static IRenderedComponent<BitBlockEditor> Editor(IRenderedComponent<Host> host) => host.FindComponent<BitBlockEditor>();

    private static int BlockRenders(IRenderedComponent<Host> host) => host.FindComponent<_BitBlockEditorBlocksGate>().RenderCount;

    [TestMethod]
    public async Task ATypedReportHandedBackThroughTheBindingShouldDrawNoBlockAgain()
    {
        var host = Render();
        var editor = Editor(host);
        var renders = BlockRenders(host);

        await editor.InvokeAsync(() => editor.Instance._OnText("a", "one more", 8, false));
        await editor.InvokeAsync(() => editor.Instance._OnText("a", "one more word", 13, true));

        Assert.AreEqual("one more word", host.Instance.Doc!.Blocks[0].Text, "The page holds what was typed.");
        Assert.AreEqual(renders, BlockRenders(host));
    }

    [TestMethod]
    public async Task ASelectionReportShouldDrawNoBlockAgain()
    {
        var host = Render();
        var editor = Editor(host);
        var renders = BlockRenders(host);

        await editor.InvokeAsync(() => editor.Instance._OnSelection(true, "bold", null, 10, 20, 30));

        Assert.AreEqual(1, editor.FindAll(".bit-bke-tbr").Count);
        Assert.AreEqual(renders, BlockRenders(host));
    }

    [TestMethod]
    public async Task AnEditOfTheBlocksShouldDrawThemWithTheTextTypedBefore()
    {
        var host = Render();
        var editor = Editor(host);
        var renders = BlockRenders(host);
        await editor.InvokeAsync(() => editor.Instance._OnText("b", "two and more", 12, true));

        await editor.InvokeAsync(() => editor.Instance._OnSelectBlocks(null, null, 0, "a", "a"));

        Assert.IsTrue(BlockRenders(host) > renders);
        var typed = editor.Find("[data-bke-host=b]");
        Assert.AreEqual("two and more", typed.GetAttribute("data-bke-text"));
        Assert.AreEqual("0.0", typed.GetAttribute("data-bke-rev"), "The host already shows what was typed.");
        Assert.AreEqual("true", editor.Find("[data-block-id=a]").GetAttribute("aria-selected"));
    }

    [TestMethod]
    public async Task TheBlockMenuClosingOnItsSelectionShouldTakeTheExpandedStateOffTheHandle()
    {
        var host = Render();
        var editor = Editor(host);

        await editor.Find("[data-block-id=a] .bit-bke-hdl").ClickAsync(new());
        Assert.AreEqual("true", editor.Find("[data-block-id=a] .bit-bke-hdl").GetAttribute("data-bke-expanded"));

        await editor.Find("[data-block-id=a] .bit-bke-hdl").ClickAsync(new());

        Assert.AreEqual("true", editor.Find("[data-block-id=a]").GetAttribute("aria-selected"), "The block stays selected.");
        Assert.IsNull(editor.Find("[data-block-id=a] .bit-bke-hdl").GetAttribute("data-bke-expanded"));
    }

    [TestMethod]
    public async Task APageRenderingOnItsOwnShouldDrawTheBlocksAgain()
    {
        var host = Render(withView: true);
        Assert.AreEqual("0", host.Find(".count").TextContent);

        host.Instance.Count = 5;
        await host.InvokeAsync(host.Instance.Rerender);

        Assert.AreEqual("5", host.Find(".count").TextContent, "An app's view may read what its page holds.");
    }

    [TestMethod]
    public async Task AReportShouldDrawAnAppsViewAgain_ForItMayReadWhatThePageChangedForIt()
    {
        var host = Render("Count", withView: true);
        var editor = Editor(host);
        Assert.AreEqual("0", host.Find(".count").TextContent);

        await editor.InvokeAsync(() => editor.Instance._OnText("a", "one!", 4, true));

        Assert.AreEqual("1", host.Find(".count").TextContent);
    }

    [TestMethod]
    [DataRow("Classes")]
    [DataRow("Styles")]
    [DataRow("Disabled")]
    [DataRow("ReadOnly")]
    [DataRow("Placeholder")]
    [DataRow("Strings")]
    [DataRow("BlockTypes")]
    public async Task AParameterThePageChangesAsItTakesAReportShouldReachTheBlocks(string change)
    {
        // The placeholder shows in the one empty paragraph of a document, which the report empties.
        var host = change switch
        {
            "Placeholder" => Render(change, new BitBlockDocument([P("a", "x")])),
            "BlockTypes" => Render(change, new BitBlockDocument([new BitBlock { Id = "a", Type = "note", Text = "x" }, P("b", "two")])),
            _ => Render(change)
        };
        var editor = Editor(host);

        await editor.InvokeAsync(() => editor.Instance._OnText("a", change == "Placeholder" ? "" : "one!", change == "Placeholder" ? 0 : 4, true));

        var block = editor.Find("[data-block-id=a]");
        var text = editor.Find("[data-bke-host=a]");
        switch (change)
        {
            case "Classes": Assert.IsTrue(block.ClassList.Contains("typed")); break;
            case "Styles": StringAssert.Contains(block.GetAttribute("style"), "color:red;"); break;
            case "Disabled": Assert.AreEqual("false", text.GetAttribute("contenteditable")); break;
            case "ReadOnly": Assert.AreEqual("true", text.GetAttribute("aria-readonly")); break;
            case "Placeholder": Assert.AreEqual("Say something", text.GetAttribute("data-placeholder")); break;
            case "Strings": Assert.AreEqual("Paragraph #1/3", text.GetAttribute("aria-label")); break;
            case "BlockTypes": Assert.AreEqual("Memo, block 1 of 2", text.GetAttribute("aria-label")); break;
        }
    }
}
