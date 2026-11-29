using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.BlockEditor;

/// <summary>
/// Dragging blocks with the pointer in BitBlockEditor (BL-49 §11) as bUnit renders it: the markup BitSortable's browser
/// layer reads, and the calls it makes as a block is picked up by its handle, moved over the document's lists and dropped
/// or put back - what each answers, what the document holds meanwhile, what the history and the binding get, and what is
/// announced.
/// </summary>
[TestClass]
public class BitBlockEditorDragTests : BunitTestContext
{
    private const string Markdown = "# Title\n\n- one\n  - one.a\n- two\n\nlast";

    [TestInitialize]
    public void SetupJsInterop()
    {
        Context.JSInterop.SetupVoid("BitBlazorUI.BlockEditor.setup");
        Context.JSInterop.SetupVoid("BitBlazorUI.BlockEditor.sync");
        Context.JSInterop.SetupVoid("BitBlazorUI.BlockEditor.focus");
        Context.JSInterop.SetupVoid("BitBlazorUI.BlockEditor.dispose");
    }

    private readonly List<BitBlockDocument?> _published = [];

    private IRenderedComponent<BitBlockEditor> Render(System.Action<ComponentParameterCollectionBuilder<BitBlockEditor>>? more = null)
        => RenderComponent<BitBlockEditor>(parameters =>
        {
            parameters.Add(p => p.Value, BitBlockDocument.FromMarkdown(Markdown));
            parameters.Add(p => p.ValueChanged, (BitBlockDocument? value) => _published.Add(value));
            more?.Invoke(parameters);
        });

    private static string Id(IRenderedComponent<BitBlockEditor> component, string text)
        => BitBlockEditing.Flatten(component.Instance.Document.Blocks).First(b => b.Text == text).Id;

    private static string Shape(IReadOnlyList<BitBlock> blocks)
        => string.Join(" | ", blocks.Select(b => b.Text + (b.Children.Count > 0 ? $" [{Shape(b.Children)}]" : "")));

    private static string Shape(IRenderedComponent<BitBlockEditor> component) => Shape(component.Instance.Document.Blocks);

    private static string Announced(IRenderedComponent<BitBlockEditor> component) => component.Find(".bit-bke-ann").TextContent.TrimEnd(' ', ' ');

    private static string RootList(IRenderedComponent<BitBlockEditor> component) => component.Find(".bit-bke-doc").GetAttribute("data-bit-srt-list")!;

    private static BitSortableStartResult? Start(IRenderedComponent<BitBlockEditor> component, string text, string? list = null)
        => component.InvokeAsync(() => component.Instance._OnBlockDragStart(list, Id(component, text), "mouse")).Result as BitSortableStartResult;

    private static int Over(IRenderedComponent<BitBlockEditor> component, string? list, int index, int drag)
        => component.InvokeAsync(() => component.Instance._OnBlockDragOver(list, index, drag)).Result;

    private static Task End(IRenderedComponent<BitBlockEditor> component, string how, int drag)
        => component.InvokeAsync(() => component.Instance._OnBlockDragEnd(null, how, drag));

    [TestMethod]
    public void TheDocumentAndItsListsOfChildrenShouldBeListsOfBlocksForTheBrowserLayer()
    {
        var component = Render();

        var doc = component.Find(".bit-bke-doc");
        var root = doc.GetAttribute("data-bit-srt-list");
        Assert.IsFalse(string.IsNullOrEmpty(root));
        Assert.AreEqual(component.Find(".bit-bke").GetAttribute("id") + "-srt", root, "Named after the editor, so it is unique on the page.");

        foreach (var shell in component.FindAll(".bit-bke-blk"))
        {
            Assert.AreEqual("true", shell.GetAttribute("data-bit-srt-item"));
            Assert.AreEqual(shell.GetAttribute("data-block-id"), shell.GetAttribute("data-bit-srt-key"));
            Assert.IsNull(shell.GetAttribute("draggable"), "The script makes a block draggable while its handle is pressed.");
        }

        var children = component.Find(".bit-bke-chd");
        var one = Id(component, "one");
        Assert.AreEqual($"{root}-{one}", children.GetAttribute("data-bit-srt-list"));
        Assert.AreEqual(one, children.GetAttribute("data-bke-parent"));

        Assert.IsTrue(component.FindAll(".bit-bke-hdl").All(h => h.GetAttribute("title") == "Drag to move, click for actions"));
    }

    [TestMethod]
    public void PickingUpABlockShouldAnswerTheListsOutsideItAndFadeIt()
    {
        var component = Render();
        var root = RootList(component);

        var top = Start(component, "Title")!;
        Assert.IsTrue(top.Drag > 0);
        CollectionAssert.AreEqual(new[] { root, $"{root}-{Id(component, "one")}" }, top.Lists);
        Assert.IsFalse(top.Clone);
        Assert.AreEqual("Picked up Heading 1", Announced(component));

        var shell = component.Find($"[data-block-id='{Id(component, "Title")}']");
        Assert.IsTrue(shell.ClassList.Contains("bit-bke-drg"));
        Assert.AreEqual(1, component.FindAll(".bit-bke-drg").Count);

        var parent = Start(component, "one")!;
        CollectionAssert.AreEqual(new[] { root }, parent.Lists, "The list of the block's own children is not a place it can go.");
        Assert.AreNotEqual(top.Drag, parent.Drag);
    }

    [TestMethod]
    public void ABlockMovedOverTheListsShouldMoveInTheDocumentWithoutAStepOrAReport()
    {
        var component = Render();
        var drag = Start(component, "last")!.Drag;
        var steps = component.Instance.CanUndo;

        Assert.AreEqual(1, Over(component, null, 0, drag));
        Assert.AreEqual("last | Title | one [one.a] | two", Shape(component));

        Assert.AreEqual(1, Over(component, Id(component, "one"), 1, drag));
        Assert.AreEqual("Title | one [one.a | last] | two", Shape(component), "Into the list of one's children.");
        Assert.IsTrue(component.Find($"[data-block-id='{Id(component, "last")}']").ClassList.Contains("bit-bke-drg"), "Faded in its new place too.");

        Assert.AreEqual(0, Over(component, Id(component, "one"), 1, drag), "Already there.");

        Assert.AreEqual(0, _published.Count, "Nothing is reported while the block is dragged.");
        Assert.AreEqual(steps, component.Instance.CanUndo);
    }

    [TestMethod]
    public async Task DroppingABlockShouldMakeTheMoveOneStepReportItAndSelectTheBlock()
    {
        var component = Render();
        var drag = Start(component, "two")!.Drag;
        Over(component, null, 0, drag);
        Over(component, null, 2, drag);

        await End(component, "drop", drag);

        Assert.AreEqual("Title | two | one [one.a] | last", Shape(component));
        Assert.AreEqual(1, _published.Count, "The drop is reported once.");
        Assert.AreEqual("Title | two | one [one.a] | last", Shape(_published[0]!.Blocks));
        Assert.AreEqual("Moved Bulleted list item to position 2 of 5", Announced(component));
        Assert.AreEqual(0, component.FindAll(".bit-bke-drg").Count);

        var selected = component.FindAll(".bit-bke-blk[aria-selected='true']");
        Assert.AreEqual(1, selected.Count);
        Assert.AreEqual(Id(component, "two"), selected[0].GetAttribute("data-block-id"));

        await component.InvokeAsync(() => component.Instance.UndoAsync());
        Assert.AreEqual("Title | one [one.a] | two | last", Shape(component), "One undo takes the whole move back.");
    }

    [TestMethod]
    public async Task CancellingADragShouldPutTheDocumentBackAsItWas()
    {
        foreach (var how in new[] { "cancel", "release", "abandon" })
        {
            _published.Clear();
            var component = Render();
            var before = component.Instance.Document;
            var drag = Start(component, "Title")!.Drag;
            Over(component, null, 3, drag);
            Assert.AreNotEqual(Shape(before.Blocks), Shape(component), how);

            await End(component, how, drag);

            Assert.AreSame(before, component.Instance.Document, how);
            Assert.AreEqual(0, _published.Count, how);
            Assert.AreEqual("Heading 1 put back", Announced(component), how);
            Assert.AreEqual(0, component.FindAll(".bit-bke-drg").Count, how);
            Assert.AreEqual(0, component.FindAll(".bit-bke-blk[aria-selected]").Count, $"{how}: nothing is selected.");
        }
    }

    [TestMethod]
    public async Task ADropWhereTheBlockStartedShouldChangeNothing()
    {
        var component = Render();
        var steps = component.Instance.CanUndo;
        var drag = Start(component, "Title")!.Drag;

        await End(component, "drop", drag);

        Assert.AreEqual(0, _published.Count);
        Assert.AreEqual(steps, component.Instance.CanUndo);
        Assert.AreEqual("Heading 1 put back", Announced(component));
    }

    [TestMethod]
    public void AListInsideTheBlockOrAnotherDragShouldBeRefused()
    {
        var component = Render();
        var drag = Start(component, "one")!.Drag;

        Assert.AreEqual(-1, Over(component, Id(component, "one"), 0, drag), "The list of the block's own children.");
        Assert.AreEqual(-1, Over(component, null, 0, drag + 1), "A call about another drag.");
        Assert.AreEqual("Title | one [one.a] | two | last", Shape(component));
    }

    [TestMethod]
    public async Task AnotherStartShouldPutBackTheDragWhoseEndNeverCame()
    {
        var component = Render();
        var before = component.Instance.Document;
        var first = Start(component, "Title")!.Drag;
        Over(component, null, 3, first);

        var second = Start(component, "last")!.Drag;

        Assert.AreEqual(Shape(before.Blocks), Shape(component));
        Assert.AreEqual(-1, Over(component, null, 0, first), "The first drag is over.");
        await End(component, "drop", first);
        Assert.AreEqual(0, _published.Count);
        Assert.AreEqual(1, Over(component, null, 0, second));
    }

    [TestMethod]
    public void AnEditorThatTakesNoEditsShouldPickNothingUp()
    {
        foreach (var locked in new System.Action<ComponentParameterCollectionBuilder<BitBlockEditor>>[] { p => p.Add(x => x.ReadOnly, true), p => p.Add(x => x.Disabled, true) })
        {
            var component = Render(locked);

            Assert.IsNull(Start(component, "Title"));
            Assert.AreEqual(0, component.FindAll(".bit-bke-hdl").Count);
        }

        var unknown = Render();
        Assert.IsNull(unknown.InvokeAsync(() => unknown.Instance._OnBlockDragStart(null, "gone", "mouse")).Result);
    }

    [TestMethod]
    public async Task ADocumentReplacedFromOutsideShouldEndTheDrag()
    {
        var component = Render();
        var drag = Start(component, "Title")!.Drag;
        Over(component, null, 3, drag);

        component.Render(p => p.Add(x => x.Value, BitBlockDocument.FromMarkdown("new")));

        Assert.AreEqual(-1, Over(component, null, 0, drag));
        await End(component, "drop", drag);
        Assert.AreEqual("new", Shape(component));
        Assert.AreEqual(0, _published.Count);
        Assert.AreEqual(0, component.FindAll(".bit-bke-drg").Count);
    }

    [TestMethod]
    public void TheDraggedBlockShouldTakeTheAppsClassAndStyle()
    {
        var component = Render(p =>
        {
            p.Add(x => x.Classes, new() { Block = "blk", DraggedBlock = "drg" });
            p.Add(x => x.Styles, new() { Block = "color:red;", DraggedBlock = "outline:1px solid;" });
        });

        Start(component, "two");

        var shell = component.Find($"[data-block-id='{Id(component, "two")}']");
        Assert.IsTrue(shell.ClassList.Contains("blk") && shell.ClassList.Contains("drg"));
        Assert.AreEqual("color:red;outline:1px solid;", shell.GetAttribute("style"));
        Assert.IsFalse(component.Find($"[data-block-id='{Id(component, "last")}']").ClassList.Contains("drg"));
    }
}
