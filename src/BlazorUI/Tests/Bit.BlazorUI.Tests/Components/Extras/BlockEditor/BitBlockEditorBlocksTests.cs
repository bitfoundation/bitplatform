using System.Linq;
using System.Threading.Tasks;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.BlockEditor;

/// <summary>
/// Whole blocks in BitBlockEditor (BL-49 §6, §8, §11) as bUnit renders them: the selection of blocks and how it is shown
/// and named, the keys the script sends for it, the block menu and its handle, nesting and moving from a text and on a
/// selection, the announcements, copy and paste of blocks, and the commands an app runs on them.
/// </summary>
[TestClass]
public class BitBlockEditorBlocksTests : BunitTestContext
{
    private const string Sync = "BitBlazorUI.BlockEditor.sync";
    private const string Format = "BitBlazorUI.BlockEditor.format";

    private const string Markdown = "# Title\n\n- one\n- two\n\nlast";

    [TestInitialize]
    public void SetupJsInterop()
    {
        Context.JSInterop.SetupVoid("BitBlazorUI.BlockEditor.setup");
        Context.JSInterop.SetupVoid(Sync);
        Context.JSInterop.SetupVoid("BitBlazorUI.BlockEditor.focus");
        Context.JSInterop.SetupVoid("BitBlazorUI.BlockEditor.dispose");
        Context.JSInterop.SetupVoid(Format);
        // No caret is set up here: a test that reads one sets its own, matching the call with its arguments (the loose mode
        // answers null otherwise).
    }

    private IRenderedComponent<BitBlockEditor> Render(string markdown = Markdown, System.Action<ComponentParameterCollectionBuilder<BitBlockEditor>>? more = null)
        => RenderComponent<BitBlockEditor>(parameters =>
        {
            parameters.Add(p => p.Value, BitBlockDocument.FromMarkdown(markdown));
            parameters.Add(p => p.ValueChanged, (BitBlockDocument? _) => { });
            more?.Invoke(parameters);
        });

    // The id of the block whose text starts with the given words.
    private static string Id(IRenderedComponent<BitBlockEditor> component, string text)
        => BitBlockEditing.Flatten(component.Instance.Document.Blocks).First(b => b.Text.StartsWith(text, System.StringComparison.Ordinal)).Id;

    private static Task Select(IRenderedComponent<BitBlockEditor> component, string anchor, string? cursor = null)
        => component.InvokeAsync(() => component.Instance._OnSelectBlocks(null, null, 0, Id(component, anchor), Id(component, cursor ?? anchor)));

    private static Task Press(IRenderedComponent<BitBlockEditor> component, string key)
        => component.InvokeAsync(() => component.Instance._OnBlockKey(key));

    private static string Announced(IRenderedComponent<BitBlockEditor> component) => component.Find(".bit-bke-ann").TextContent.TrimEnd(' ', ' ');

    private static string[] Selected(IRenderedComponent<BitBlockEditor> component)
        => component.FindAll(".bit-bke-blk[aria-selected='true']").Select(s => s.GetAttribute("data-type") + ":" + s.QuerySelector(".bit-bke-txt")?.TextContent).ToArray();

    private object?[] LastSync() => [.. Context.JSInterop.Invocations[Sync].Last().Arguments];

    [TestMethod]
    public void WithNothingSelectedTheTextsShouldBeEditableAndClaimEscape()
    {
        var component = Render();

        var doc = component.Find(".bit-bke-doc");
        Assert.IsNull(doc.GetAttribute("role"));
        Assert.AreEqual("-1", doc.GetAttribute("tabindex"), "The document takes the focus a cleared selection leaves it with, out of the tab order.");
        Assert.IsNull(doc.GetAttribute("data-bit-esc"));

        var hosts = component.FindAll(".bit-bke-txt");
        Assert.IsTrue(hosts.All(h => h.GetAttribute("contenteditable") == "true"));
        Assert.IsTrue(hosts.All(h => h.GetAttribute("data-bit-esc") == "claim"), "Escape in a text selects its block, so it is claimed.");
        Assert.IsTrue(component.FindAll(".bit-bke-blk").All(b => b.GetAttribute("role") is null && b.GetAttribute("aria-selected") is null));
    }

    [TestMethod]
    public void EachBlockShouldHaveAHandleOutOfTheTabOrderNamingIt()
    {
        var component = Render();

        var handles = component.FindAll(".bit-bke-hdl");
        Assert.AreEqual(4, handles.Count);
        Assert.AreEqual("Actions for Heading 1, block 1 of 4", handles[0].GetAttribute("aria-label"));
        Assert.IsTrue(handles.All(h => h.GetAttribute("tabindex") == "-1" && h.GetAttribute("aria-haspopup") == "menu" && h.GetAttribute("aria-expanded") == "false"));
        Assert.IsTrue(handles.All(h => h.GetAttribute("type") == "button"));
    }

    [TestMethod,
        DataRow(true),
        DataRow(false)
    ]
    public async Task ALockedEditorShouldHaveNoHandlesAndSelectNothing(bool readOnly)
    {
        var component = Render(more: p =>
        {
            if (readOnly) p.Add(x => x.ReadOnly, true);
            else p.Add(x => x.Disabled, true);
        });

        Assert.AreEqual(0, component.FindAll(".bit-bke-hdl").Count);
        Assert.IsNull(component.Find(".bit-bke-doc").GetAttribute("tabindex"));
        Assert.IsTrue(component.FindAll(".bit-bke-txt").All(h => h.GetAttribute("data-bit-esc") is null), "A text that acts on no Escape leaves it to the surface around the editor.");

        await Select(component, "one");

        Assert.AreEqual(0, component.FindAll("[aria-selected='true']").Count);
    }

    [TestMethod]
    public async Task ASelectionShouldMakeTheDocumentATreeOfTheBlocks()
    {
        var component = Render();

        await Select(component, "Title");

        var doc = component.Find(".bit-bke-doc");
        Assert.AreEqual("tree", doc.GetAttribute("role"));
        Assert.AreEqual("true", doc.GetAttribute("aria-multiselectable"));
        Assert.AreEqual("Document", doc.GetAttribute("aria-label"));
        Assert.AreEqual("0", doc.GetAttribute("tabindex"));
        Assert.AreEqual("claim", doc.GetAttribute("data-bit-esc"), "Escape on a selection clears it, so it is claimed.");
        Assert.IsNotNull(doc.GetAttribute("data-bke-selecting"));

        var blocks = component.FindAll(".bit-bke-blk");
        Assert.IsTrue(blocks.All(b => b.GetAttribute("role") == "treeitem"));
        CollectionAssert.AreEqual(new[] { "Heading 1", "Bulleted list item", "Bulleted list item", "Paragraph" }, blocks.Select(b => b.GetAttribute("aria-roledescription")).ToArray(), "Each item says its type as the kind of item it is.");
        Assert.IsTrue(blocks.All(b => b.GetAttribute("aria-label") is null), "An item is named by its own content.");
        Assert.IsTrue(blocks.All(b => b.GetAttribute("aria-level") == "1"));
        CollectionAssert.AreEqual(new[] { "true", "false", "false", "false" }, blocks.Select(b => b.GetAttribute("aria-selected")).ToArray());
        Assert.IsTrue(blocks[0].ClassList.Contains("bit-bke-sel"));
        Assert.AreEqual(blocks[0].Id, doc.GetAttribute("aria-activedescendant"));

        var hosts = component.FindAll(".bit-bke-txt");
        Assert.IsTrue(hosts.All(h => h.GetAttribute("contenteditable") == "false"), "The texts are not edited while blocks are selected.");
        Assert.IsTrue(hosts.All(h => h.GetAttribute("data-bit-esc") is null));
        Assert.IsTrue(hosts.All(h => h.GetAttribute("role") is null && h.GetAttribute("aria-label") is null && h.GetAttribute("aria-multiline") is null), "Nothing is typed into a text then: the item around it names the block.");

        Assert.AreEqual("Heading 1 selected", Announced(component));
        Assert.AreEqual("doc", LastSync()[3], "The document takes the focus.");
    }

    [TestMethod]
    public async Task EscapeInATextShouldTakeInItsTextAndSelectItsBlock()
    {
        var component = Render();
        var id = Id(component, "last");

        await component.InvokeAsync(() => component.Instance._OnSelectBlocks(id, "last word", 9, id, id));

        CollectionAssert.AreEqual(new[] { "paragraph:last" }, Selected(component), "The seed a host was rendered with stays; the script owns its text.");
        Assert.AreEqual("last word", component.Instance.Document.Blocks[^1].Text);
    }

    [TestMethod]
    public async Task ABlockShouldBeSelectedWithTheBlocksNestedInIt()
    {
        var component = Render("- a\n  - a1\n- b");

        await Select(component, "a");

        CollectionAssert.AreEqual(new[] { "listItem:a", "listItem:a1" }, Selected(component));
        Assert.AreEqual("group", component.Find(".bit-bke-chd").GetAttribute("role"), "A nested list is a group of the tree's items.");
        Assert.AreEqual("Bulleted list item selected", Announced(component), "A block is announced as itself, with what it holds.");
    }

    [TestMethod]
    public async Task TheArrowsShouldMoveTheSelectionAndShiftShouldExtendIt()
    {
        var component = Render();
        await Select(component, "Title");

        await Press(component, "down");
        CollectionAssert.AreEqual(new[] { "listItem:one" }, Selected(component));

        await Press(component, "extendDown");
        CollectionAssert.AreEqual(new[] { "listItem:one", "listItem:two" }, Selected(component));
        Assert.AreEqual("2 blocks selected", Announced(component));

        await Press(component, "up");
        CollectionAssert.AreEqual(new[] { "listItem:one" }, Selected(component), "Up goes on from the cursor, the end the selection was extended to.");

        await Press(component, "up");
        await Press(component, "up");
        CollectionAssert.AreEqual(new[] { "heading:Title" }, Selected(component), "The first block is as far as it goes.");
    }

    [TestMethod]
    public async Task HomeAndEndShouldGoToTheFirstAndLastBlockAndShiftShouldExtendTo()
    {
        var component = Render("# Title\n\n- one\n  - one.a\n- two\n\nlast");
        await Select(component, "one");

        await Press(component, "last");
        CollectionAssert.AreEqual(new[] { "paragraph:last" }, Selected(component));

        await Press(component, "first");
        CollectionAssert.AreEqual(new[] { "heading:Title" }, Selected(component));
        Assert.AreEqual("Heading 1 selected", Announced(component));

        await Press(component, "down");
        await Press(component, "extendLast");
        Assert.AreEqual(4, Selected(component).Length, "From one to the last block, one.a with it.");

        await Press(component, "extendFirst");
        CollectionAssert.AreEqual(new[] { "heading:Title", "listItem:one", "listItem:one.a" }, Selected(component), "The anchor stays where it was.");
    }

    [TestMethod]
    public async Task TheArrowsAcrossShouldGoIntoTheFirstChildAndOutToTheParent()
    {
        var component = Render("- one\n  - one.a\n  - one.b\n- two");
        await Select(component, "one");

        await Press(component, "child");
        CollectionAssert.AreEqual(new[] { "listItem:one.a" }, Selected(component));

        await Press(component, "child");
        CollectionAssert.AreEqual(new[] { "listItem:one.a" }, Selected(component), "A block holding nothing has no child to go to.");

        await Press(component, "down");
        await Press(component, "parent");
        CollectionAssert.AreEqual(new[] { "listItem:one", "listItem:one.a", "listItem:one.b" }, Selected(component), "one.b's parent, with what it holds.");

        await Press(component, "parent");
        CollectionAssert.AreEqual(new[] { "listItem:one", "listItem:one.a", "listItem:one.b" }, Selected(component), "A block at the top has no parent.");
    }

    [TestMethod]
    public async Task ANestedBlockShouldSayItsLevelInTheNameOfItsTextAndAsAnItemOfTheTree()
    {
        var component = Render("- one\n  - one.a\n    - deep\n- two");

        var hosts = component.FindAll(".bit-bke-txt");
        CollectionAssert.AreEqual(
            new[] { "Bulleted list item, block 1 of 4", "Bulleted list item, level 2, block 2 of 4", "Bulleted list item, level 3, block 3 of 4", "Bulleted list item, block 4 of 4" },
            hosts.Select(h => h.GetAttribute("aria-label")).ToArray());
        Assert.AreEqual("Actions for Bulleted list item, level 2, block 2 of 4", component.FindAll(".bit-bke-hdl")[1].GetAttribute("aria-label"));

        await Select(component, "deep");

        CollectionAssert.AreEqual(new[] { "1", "2", "3", "1" }, component.FindAll(".bit-bke-blk").Select(b => b.GetAttribute("aria-level")).ToArray());
    }

    [TestMethod]
    public async Task AnAtomShouldNameItsItemWhileBlocksAreSelected()
    {
        var component = Render("```js\nlet a;\n```\n\n![A cat](cat.png)\n\n---\n\nlast");

        Assert.AreEqual("Image, block 2 of 4", component.Find("figure.bit-bke-img").GetAttribute("aria-label"));
        Assert.AreEqual("Divider, block 3 of 4", component.Find("hr.bit-bke-hr").GetAttribute("aria-label"));

        await Select(component, "last");

        var blocks = component.FindAll(".bit-bke-blk");
        // A browser names no item by an image or a separator inside it, so the item is named by the image's alt text and by
        // the divider's type; a text names its own. The divider's type is its name, so it is not said again as its kind.
        CollectionAssert.AreEqual(new[] { null, "A cat", "Divider", null }, blocks.Select(b => b.GetAttribute("aria-label")).ToArray());
        CollectionAssert.AreEqual(new[] { "Code, js", "Image", null, "Paragraph" }, blocks.Select(b => b.GetAttribute("aria-roledescription")).ToArray());
        Assert.IsNull(component.Find("figure.bit-bke-img").GetAttribute("aria-label"));
        Assert.IsNull(component.Find("hr.bit-bke-hr").GetAttribute("aria-label"));
    }

    [TestMethod]
    public async Task AnImageShouldNameItsItemByWhatItShowsWhileBlocksAreSelected()
    {
        var component = RenderComponent<BitBlockEditor>(parameters =>
        {
            parameters.Add(p => p.Value, new BitBlockDocument(
            [
                new BitBlock { Type = "paragraph", Text = "first" },
                new BitBlock { Type = "image", Props = new System.Collections.Generic.Dictionary<string, string> { ["src"] = "cat.png" } },
                new BitBlock { Type = "image", Props = new System.Collections.Generic.Dictionary<string, string> { ["src"] = "cat.png", ["caption"] = "On the mat" } },
                new BitBlock { Type = "image", Props = new System.Collections.Generic.Dictionary<string, string> { ["src"] = "cat.png", ["alt"] = "A cat", ["caption"] = "On the mat" } },
                new BitBlock { Type = "image", Props = new System.Collections.Generic.Dictionary<string, string> { ["alt"] = "Not shown" } },
                new BitBlock { Type = "paragraph", Text = "last" },
            ]));
            parameters.Add(p => p.ValueChanged, (BitBlockDocument? _) => { });
        });

        await Select(component, "last");

        var blocks = component.FindAll(".bit-bke-blk");
        CollectionAssert.AreEqual(
            new[] { null, "Image", "On the mat", "A cat On the mat", "Add an image", null },
            blocks.Select(b => b.GetAttribute("aria-label")).ToArray(),
            "Neither alt text nor a caption leaves the type; an image with no address shows its button rather than its alt text.");
        CollectionAssert.AreEqual(
            new[] { "Paragraph", null, "Image", "Image", "Image", "Paragraph" },
            blocks.Select(b => b.GetAttribute("aria-roledescription")).ToArray(),
            "An image named by its type is not said to be an image twice.");
    }

    [TestMethod]
    public async Task ATextWithNoneShouldNameItsItemByItsPlaceholderOrAsEmptyWhileBlocksAreSelected()
    {
        var component = RenderComponent<BitBlockEditor>(parameters =>
        {
            parameters.Add(p => p.Value, new BitBlockDocument(
            [
                new BitBlock { Type = "paragraph", Text = "first" },
                new BitBlock { Type = "paragraph" },
                new BitBlock { Type = "paragraph", Text = "<b> </b>" },
                new BitBlock { Type = "heading", Props = new System.Collections.Generic.Dictionary<string, string> { ["level"] = "3" } },
                new BitBlock { Type = "listItem", Props = new System.Collections.Generic.Dictionary<string, string> { ["style"] = "task" } },
                new BitBlock { Type = "code", Text = "\n" },
                new BitBlock { Type = "code", Text = "<b>" },
                new BitBlock { Type = "paragraph", Text = "last" },
            ]));
            parameters.Add(p => p.ValueChanged, (BitBlockDocument? _) => { });
            parameters.Add(p => p.Strings, new BitBlockEditorStrings { EmptyBlock = "Blank" });
        });

        Assert.IsTrue(component.FindAll(".bit-bke-blk").All(b => b.GetAttribute("aria-label") is null), "Nothing is selected, so there is no tree.");

        await Select(component, "last");

        var blocks = component.FindAll(".bit-bke-blk");
        CollectionAssert.AreEqual(
            new[] { null, "Blank", "Blank", "Heading 3", "Blank", "Blank", null, null },
            blocks.Select(b => b.GetAttribute("aria-label")).ToArray(),
            "An empty heading shows its type as its placeholder; the text of code is its own, markup or not.");
        Assert.IsNull(blocks[3].GetAttribute("aria-roledescription"), "The heading's name is its type, which is not said again.");
        Assert.AreEqual("Paragraph", blocks[1].GetAttribute("aria-roledescription"));
    }

    [TestMethod]
    public async Task AnAppsViewShouldNameItsItemByItsTypesLabelWhileBlocksAreSelected()
    {
        var status = new BitBlockType
        {
            Name = "status",
            Kind = BitBlockKind.Atom,
            SlashLabel = "Status",
            Label = block => block.GetProp("value"),
            View = context => builder =>
            {
                builder.OpenElement(0, "button");
                builder.AddContent(1, context.Block.GetProp("value"));
                builder.CloseElement();
            }
        };
        var component = RenderComponent<BitBlockEditor>(parameters =>
        {
            parameters.Add(p => p.BlockTypes, [status]);
            parameters.Add(p => p.Value, new BitBlockDocument(
            [
                new BitBlock { Type = "status", Props = new System.Collections.Generic.Dictionary<string, string> { ["value"] = "Done" } },
                new BitBlock { Type = "status" },
                new BitBlock { Type = "poll", Text = "kept" },
                new BitBlock { Type = "paragraph", Text = "last" },
            ]));
            parameters.Add(p => p.ValueChanged, (BitBlockDocument? _) => { });
        });

        await Select(component, "last");

        var blocks = component.FindAll(".bit-bke-blk");
        Assert.IsTrue(blocks[0].QuerySelector(".bit-bke-atm")!.HasAttribute("inert"), "The view is inert, so nothing in it names the item.");
        CollectionAssert.AreEqual(
            new[] { "Done", "Status", "Unsupported block: poll", null },
            blocks.Select(b => b.GetAttribute("aria-label")).ToArray(),
            "A view is named by its type's Label, or by its type where that names nothing; a block the editor cannot show by its note.");
        CollectionAssert.AreEqual(new[] { "Status", null, null, "Paragraph" }, blocks.Select(b => b.GetAttribute("aria-roledescription")).ToArray());
    }

    [TestMethod]
    public async Task AnAppsViewShouldNameItsItemByItsTypeWithNoLabel()
    {
        var status = new BitBlockType
        {
            Name = "status",
            Kind = BitBlockKind.Atom,
            View = context => builder => builder.AddContent(0, context.Block.GetProp("value"))
        };
        var component = RenderComponent<BitBlockEditor>(parameters =>
        {
            parameters.Add(p => p.BlockTypes, [status]);
            parameters.Add(p => p.Value, new BitBlockDocument(
            [
                new BitBlock { Type = "status", Props = new System.Collections.Generic.Dictionary<string, string> { ["value"] = "Done" } },
                new BitBlock { Type = "paragraph", Text = "last" },
            ]));
            parameters.Add(p => p.ValueChanged, (BitBlockDocument? _) => { });
        });

        await Select(component, "last");

        var item = component.Find(".bit-bke-blk");
        Assert.AreEqual("status", item.GetAttribute("aria-label"));
        Assert.IsNull(item.GetAttribute("aria-roledescription"));
    }

    [TestMethod]
    public async Task TheOneEmptyParagraphShouldBeNamedByThePlaceholderItShowsWhileItIsSelected()
    {
        var component = RenderComponent<BitBlockEditor>(parameters =>
        {
            parameters.Add(p => p.Value, new BitBlockDocument([new BitBlock { Type = "paragraph" }]));
            parameters.Add(p => p.ValueChanged, (BitBlockDocument? _) => { });
            parameters.Add(p => p.Label, "Weekly update");
            parameters.Add(p => p.Placeholder, "Write the update in Markdown");
        });

        var id = component.Instance.Document.Blocks[0].Id;
        await component.InvokeAsync(() => component.Instance._OnSelectBlocks(null, null, 0, id, id));

        var item = component.Find(".bit-bke-blk");
        Assert.AreEqual("treeitem", item.GetAttribute("role"));
        Assert.AreEqual("Write the update in Markdown", item.GetAttribute("aria-label"));
        Assert.AreEqual("Paragraph", item.GetAttribute("aria-roledescription"));
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("   ")]
    public async Task TheOneEmptyParagraphShouldBeNamedAsEmptyWhenItsPlaceholderIsBlank(string placeholder)
    {
        var component = RenderComponent<BitBlockEditor>(parameters =>
        {
            parameters.Add(p => p.Value, new BitBlockDocument([new BitBlock { Type = "paragraph" }]));
            parameters.Add(p => p.ValueChanged, (BitBlockDocument? _) => { });
            parameters.Add(p => p.Placeholder, placeholder);
            parameters.Add(p => p.Strings, new BitBlockEditorStrings { EmptyBlock = "Blank" });
        });

        var id = component.Instance.Document.Blocks[0].Id;
        await component.InvokeAsync(() => component.Instance._OnSelectBlocks(null, null, 0, id, id));

        Assert.AreEqual("Blank", component.Find(".bit-bke-blk").GetAttribute("aria-label"));
    }

    [TestMethod]
    public async Task SelectAllShouldSelectEveryBlock()
    {
        var component = Render();
        var id = Id(component, "one");

        await component.InvokeAsync(() => component.Instance._OnBlockCommand(id, "one", 3, "all"));

        Assert.AreEqual(4, Selected(component).Length);
        Assert.AreEqual("4 blocks selected", Announced(component));
    }

    [TestMethod]
    public async Task EscapeOnASelectionShouldClearItAndKeepTheFocusOnTheDocument()
    {
        var component = Render();
        await Select(component, "one");

        await Press(component, "clear");

        Assert.IsNull(component.Find(".bit-bke-doc").GetAttribute("role"));
        Assert.IsTrue(component.FindAll(".bit-bke-txt").All(h => h.GetAttribute("contenteditable") == "true"));
        Assert.AreEqual("Selection cleared", Announced(component));
        Assert.AreEqual("doc", LastSync()[3], "A third Escape is left to the surface around the editor, so the focus stays on the document rather than going back into a text.");
    }

    [TestMethod]
    public async Task APressInATextShouldReleaseTheSelectionWithoutMovingTheFocus()
    {
        var component = Render();
        await Select(component, "one");

        await Press(component, "release");

        Assert.AreEqual(0, Selected(component).Length);
        Assert.IsNull(LastSync()[3]);
        Assert.IsNull(LastSync()[1]);
    }

    [TestMethod]
    public async Task EnterOnASelectionShouldPutTheCaretAtTheEndOfItsText()
    {
        var component = Render();
        await Select(component, "one");

        await Press(component, "edit");

        Assert.AreEqual(0, Selected(component).Length);
        Assert.AreEqual(Id(component, "one"), LastSync()[1]);
        Assert.AreEqual(3, LastSync()[2]);
    }

    [TestMethod]
    public async Task DeleteShouldRemoveTheSelectedBlocksAsOneStep()
    {
        var component = Render();
        var title = Id(component, "Title");
        await Select(component, "one", "two");

        await Press(component, "delete");

        Assert.AreEqual("# Title\n\nlast", component.Instance.Value!.ToMarkdown());
        Assert.AreEqual("Deleted 2 blocks", Announced(component));
        Assert.AreEqual(0, Selected(component).Length);
        Assert.AreEqual(title, LastSync()[1], "The caret goes to the end of the text before them.");
        Assert.AreEqual(5, LastSync()[2]);

        await component.InvokeAsync(() => component.Instance.UndoAsync());
        Assert.AreEqual(Markdown, component.Instance.Value!.ToMarkdown());
    }

    [TestMethod]
    public async Task DeletingEveryBlockShouldLeaveAParagraphToTypeIn()
    {
        var component = Render();
        await component.InvokeAsync(() => component.Instance._OnBlockCommand(Id(component, "one"), null, 0, "all"));

        await Press(component, "delete");

        Assert.AreEqual(1, component.Instance.Document.Blocks.Count);
        Assert.AreEqual("paragraph", component.Instance.Document.Blocks[0].Type);
        Assert.AreEqual(component.Instance.Document.Blocks[0].Id, LastSync()[1]);
    }

    [TestMethod]
    public async Task TabInATextShouldNestItsBlockAndShiftTabBringItOut()
    {
        var component = Render();
        var two = Id(component, "two");

        await component.InvokeAsync(() => component.Instance._OnBlockCommand(two, "two!", 4, "indent"));

        Assert.AreEqual("# Title\n\n- one\n  - two!\n\nlast", component.Instance.Value!.ToMarkdown(), "What the host held goes with the edit.");
        Assert.AreEqual("Indented Bulleted list item", Announced(component));
        Assert.AreEqual(two, LastSync()[1], "The caret stays in the text it was in.");
        Assert.AreEqual(4, LastSync()[2]);

        await component.InvokeAsync(() => component.Instance._OnBlockCommand(two, "two!", 4, "outdent"));

        Assert.AreEqual("# Title\n\n- one\n- two!\n\nlast", component.Instance.Value!.ToMarkdown());
        Assert.AreEqual("Outdented Bulleted list item", Announced(component));
    }

    [TestMethod]
    public async Task AltShiftAndAnArrowInATextShouldMoveItsBlockAndSayWhereTo()
    {
        var component = Render();
        var last = Id(component, "last");

        await component.InvokeAsync(() => component.Instance._OnBlockCommand(last, "last", 2, "moveUp"));

        Assert.AreEqual("# Title\n\n- one\n\nlast\n\n- two", component.Instance.Value!.ToMarkdown());
        Assert.AreEqual("Moved Paragraph to position 3 of 4", Announced(component));
        Assert.AreEqual(last, LastSync()[1]);
        Assert.AreEqual(2, LastSync()[2]);

        await component.InvokeAsync(() => component.Instance.UndoAsync());
        Assert.AreEqual(Markdown, component.Instance.Value!.ToMarkdown(), "A move is one step of the history.");
    }

    [TestMethod]
    public async Task AMoveThatCannotBeMadeShouldChangeNothing()
    {
        var component = Render();
        var title = Id(component, "Title");
        var steps = component.Instance.CanUndo;

        await component.InvokeAsync(() => component.Instance._OnBlockCommand(title, "Title", 0, "moveUp"));

        Assert.AreEqual(Markdown, component.Instance.Document.ToMarkdown());
        Assert.AreEqual(steps, component.Instance.CanUndo);
    }

    [TestMethod]
    public async Task KeysOnASelectionShouldMoveAndNestItAndKeepItSelected()
    {
        var component = Render();
        await Select(component, "two");

        await Press(component, "indent");
        Assert.AreEqual("# Title\n\n- one\n  - two\n\nlast", component.Instance.Value!.ToMarkdown());
        CollectionAssert.AreEqual(new[] { "listItem:two" }, Selected(component));

        await Press(component, "moveUp");
        Assert.AreEqual("# Title\n\n- two\n- one\n\nlast", component.Instance.Value!.ToMarkdown(), "The first child steps out before its parent.");
        CollectionAssert.AreEqual(new[] { "listItem:two" }, Selected(component));
        Assert.AreEqual("Moved Bulleted list item to position 2 of 4", Announced(component));
        Assert.AreEqual("doc", LastSync()[3]);
    }

    [TestMethod]
    public async Task TheHandleShouldSelectItsBlockAndOpenTheBlockMenu()
    {
        var component = Render();

        await component.FindAll(".bit-bke-hdl")[1].ClickAsync(new());

        CollectionAssert.AreEqual(new[] { "listItem:one" }, Selected(component));
        var menu = component.Find(".bit-bke-mnu");
        Assert.AreEqual("menu", menu.GetAttribute("role"));
        Assert.AreEqual("Block actions", menu.GetAttribute("aria-label"));
        Assert.AreEqual("claim", menu.GetAttribute("data-bit-esc"));
        Assert.AreEqual(Id(component, "one"), menu.GetAttribute("data-bke-for"));
        Assert.AreEqual("Turn into", component.Find(".bit-bke-mng").GetAttribute("aria-label"));

        CollectionAssert.AreEqual(new[] { "Paragraph", "Heading 1", "Heading 2", "Heading 3", "Bulleted list", "Numbered list", "Task list", "Quote", "Code", "Duplicate", "Move up", "Move down", "Delete" },
                                  component.FindAll(".bit-bke-mni").Select(i => i.TextContent).ToArray());
        Assert.IsTrue(component.FindAll(".bit-bke-mni").All(i => i.GetAttribute("role") == "menuitem" && i.GetAttribute("tabindex") == "-1"));
        // While blocks are selected the grip is the pointer's alone: an item of the tree holds nothing focusable.
        var grip = component.FindAll(".bit-bke-hdl")[1];
        Assert.AreEqual("SPAN", grip.TagName);
        Assert.AreEqual("true", grip.GetAttribute("aria-hidden"));
        Assert.IsNull(grip.GetAttribute("tabindex"));
        Assert.AreEqual("true", grip.GetAttribute("data-bke-expanded"));
        Assert.AreEqual("menu", LastSync()[3], "The menu takes the focus.");

        await component.FindAll(".bit-bke-hdl")[1].ClickAsync(new());
        Assert.AreEqual(0, component.FindAll(".bit-bke-mnu").Count, "The handle of the open menu closes it.");
    }

    [TestMethod]
    public async Task AMenuItemShouldTurnEverySelectedBlockAndKeepTheSelection()
    {
        var component = Render();
        await Select(component, "one", "two");
        await Press(component, "menu");

        await component.FindAll(".bit-bke-mni").First(i => i.TextContent == "Heading 2").ClickAsync(new());

        Assert.AreEqual("# Title\n\n## one\n\n## two\n\nlast", component.Instance.Value!.ToMarkdown());
        Assert.AreEqual("Turned into Heading 2", Announced(component));
        Assert.AreEqual(0, component.FindAll(".bit-bke-mnu").Count);
        CollectionAssert.AreEqual(new[] { "heading:one", "heading:two" }, Selected(component));
    }

    [TestMethod]
    public async Task TheMenuOpenedFromATextShouldGoBackToItOnEscape()
    {
        var component = Render();
        var one = Id(component, "one");

        await component.InvokeAsync(() => component.Instance._OnBlockCommand(one, "one", 2, "menu"));
        Assert.AreEqual(1, component.FindAll(".bit-bke-mnu").Count);
        CollectionAssert.AreEqual(new[] { "listItem:one" }, Selected(component));

        component.Find(".bit-bke-mnu").KeyDown(Key.Escape);

        Assert.AreEqual(0, component.FindAll(".bit-bke-mnu").Count);
        Assert.AreEqual(0, Selected(component).Length);
        Assert.AreEqual(one, LastSync()[1]);
        Assert.AreEqual(2, LastSync()[2]);
    }

    [TestMethod]
    public async Task TheMenuOpenedOnASelectionShouldGoBackToItOnEscape()
    {
        var component = Render();
        await Select(component, "one");
        await Press(component, "menu");

        component.Find(".bit-bke-mnu").KeyDown(Key.Escape);

        CollectionAssert.AreEqual(new[] { "listItem:one" }, Selected(component));
        Assert.AreEqual("doc", LastSync()[3]);
    }

    [TestMethod]
    public async Task AnActionOfTheMenuOpenedFromATextShouldGoBackToIt()
    {
        var component = Render();
        var one = Id(component, "one");
        await component.InvokeAsync(() => component.Instance._OnBlockCommand(one, "one", 1, "menu"));

        await component.FindAll(".bit-bke-mni").First(i => i.TextContent == "Move down").ClickAsync(new());

        Assert.AreEqual("# Title\n\n- two\n- one\n\nlast", component.Instance.Value!.ToMarkdown());
        Assert.AreEqual(0, Selected(component).Length);
        Assert.AreEqual(one, LastSync()[1]);
        Assert.AreEqual(1, LastSync()[2]);
    }

    [TestMethod]
    public async Task DuplicateShouldSelectTheCopies()
    {
        var component = Render();
        await Select(component, "one", "two");
        await Press(component, "menu");

        await component.FindAll(".bit-bke-mni").First(i => i.TextContent == "Duplicate").ClickAsync(new());

        Assert.AreEqual("# Title\n\n- one\n- two\n- one\n- two\n\nlast", component.Instance.Value!.ToMarkdown());
        Assert.AreEqual("Duplicated 2 blocks", Announced(component));
        var selected = component.FindAll(".bit-bke-blk[aria-selected='true']");
        CollectionAssert.AreEqual(new[] { "4", "5" }, selected.Select(s => s.Id.Split('-')[^1]).ToArray(), "The copies are the selection.");
    }

    [TestMethod]
    public async Task TheDocumentShouldCarryTheSelectedBlocksForACopy()
    {
        var component = Render();
        var doc = component.Find(".bit-bke-doc");
        Assert.IsNull(doc.GetAttribute("data-bke-clip-text"));

        await Select(component, "one", "two");

        // Rendered with the selection itself, so a copy right after it is shown never writes an older one.
        doc = component.Find(".bit-bke-doc");
        Assert.AreEqual("- one\n- two", doc.GetAttribute("data-bke-clip-text"));
        StringAssert.Contains(doc.GetAttribute("data-bke-clip-html"), "<ul>");
        StringAssert.Contains(doc.GetAttribute("data-bke-clip-html"), "two");

        await Press(component, "clear");
        Assert.IsNull(component.Find(".bit-bke-doc").GetAttribute("data-bke-clip-text"));
    }

    [TestMethod]
    public async Task APasteWhileSelectedShouldGoAfterTheSelectionAndBeSelected()
    {
        var component = Render();
        await Select(component, "Title");

        await component.InvokeAsync(() => component.Instance._OnPasteBlocks(null, "pasted\n\n> quoted"));

        Assert.AreEqual("# Title\n\npasted\n\n> quoted\n\n- one\n- two\n\nlast", component.Instance.Value!.ToMarkdown());
        CollectionAssert.AreEqual(new[] { "paragraph:pasted", "quote:quoted" }, Selected(component));
    }

    [TestMethod]
    public async Task CommandsShouldActOnTheSelection()
    {
        var component = Render();
        await Select(component, "Title");

        await component.InvokeAsync(() => component.Instance.ExecuteCommandAsync(BitBlockEditorCommand.MoveDown));
        Assert.AreEqual("- one\n\n# Title\n\n- two\n\nlast", component.Instance.Value!.ToMarkdown());

        await component.InvokeAsync(() => component.Instance.ExecuteCommandAsync(BitBlockEditorCommand.TurnInto, "quote"));
        Assert.AreEqual("- one\n\n> Title\n\n- two\n\nlast", component.Instance.Value!.ToMarkdown());

        await component.InvokeAsync(() => component.Instance.ExecuteCommandAsync(BitBlockEditorCommand.Bold));
        Context.JSInterop.VerifyNotInvoke(Format);

        await component.InvokeAsync(() => component.Instance.ExecuteCommandAsync(BitBlockEditorCommand.InsertBlock, "divider"));
        Assert.AreEqual("- one\n\n> Title\n\n---\n\n- two\n\nlast", component.Instance.Value!.ToMarkdown());
        Assert.AreEqual(0, Selected(component).Length, "An inserted block takes the caret.");
    }

    [TestMethod]
    public async Task CommandsShouldActOnTheCaretsBlockWithNothingSelected()
    {
        // The caret the script reports is set up before the editor first reads it.
        var doc = BitBlockDocument.FromMarkdown(Markdown);
        var one = doc.Blocks[1].Id;
        Context.JSInterop.Setup<string[]?>("BitBlazorUI.BlockEditor.caret", _ => true).SetResult([one, "1", "one"]);
        var component = RenderComponent<BitBlockEditor>(parameters =>
        {
            parameters.Add(p => p.Value, doc);
            parameters.Add(p => p.ValueChanged, (BitBlockDocument? _) => { });
        });

        await component.InvokeAsync(() => component.Instance.ExecuteCommandAsync(BitBlockEditorCommand.Duplicate));
        Assert.AreEqual("# Title\n\n- one\n- one\n- two\n\nlast", component.Instance.Value!.ToMarkdown());

        await component.InvokeAsync(() => component.Instance.ExecuteCommandAsync(BitBlockEditorCommand.Delete));
        Assert.AreEqual("# Title\n\n- one\n- two\n\nlast", component.Instance.Value!.ToMarkdown());
        Assert.AreEqual(Id(component, "Title"), LastSync()[1]);
    }

    [TestMethod]
    public async Task AValueFromOutsideShouldClearTheSelection()
    {
        var component = Render();
        await Select(component, "one");

        component.Render(p => p.Add(x => x.Value, BitBlockDocument.FromMarkdown("other")));

        Assert.AreEqual(0, Selected(component).Length);
        Assert.IsNull(component.Find(".bit-bke-doc").GetAttribute("role"));
    }

    [TestMethod]
    public async Task UndoOnASelectionShouldClearIt()
    {
        var component = Render();
        await Select(component, "two");
        await Press(component, "delete");
        await Select(component, "one");

        await Press(component, "undo");

        Assert.AreEqual(Markdown, component.Instance.Value!.ToMarkdown());
        Assert.AreEqual(0, Selected(component).Length);
    }

    [TestMethod]
    public async Task TheToolbarShouldHideWhileBlocksAreSelected()
    {
        var component = Render();
        await component.InvokeAsync(() => component.Instance._OnSelection(true, "", null, 100, 10, 120));
        Assert.AreEqual(1, component.FindAll(".bit-bke-tbr").Count);

        await Select(component, "one");

        Assert.AreEqual(0, component.FindAll(".bit-bke-tbr").Count);
    }

    [TestMethod]
    public async Task TheSelectedBlockShouldTakeItsClassesAndStyles()
    {
        var component = Render(more: p =>
        {
            p.Add(x => x.Classes, new() { Block = "blk", SelectedBlock = "sel", Handle = "hdl", Menu = "mnu", MenuItem = "mni" });
            p.Add(x => x.Styles, new() { Block = "color:red;", SelectedBlock = "color:blue;" });
        });

        await component.FindAll(".bit-bke-hdl")[0].ClickAsync(new());

        var blocks = component.FindAll(".bit-bke-blk");
        Assert.IsTrue(blocks[0].ClassList.Contains("sel") && blocks[0].ClassList.Contains("blk"));
        Assert.IsFalse(blocks[1].ClassList.Contains("sel"));
        Assert.AreEqual("color:red;color:blue;", blocks[0].GetAttribute("style"));
        Assert.AreEqual("color:red;", blocks[1].GetAttribute("style"));
        Assert.IsTrue(component.Find(".bit-bke-hdl").ClassList.Contains("hdl"));
        Assert.IsTrue(component.Find(".bit-bke-mnu").ClassList.Contains("mnu"));
        Assert.IsTrue(component.FindAll(".bit-bke-mni").All(i => i.ClassList.Contains("mni")));
    }

    [TestMethod]
    public async Task WhatIsFocusableInABlockShouldBeInertWhileBlocksAreSelected()
    {
        var component = Render("- [ ] task\n\nafter");
        Assert.IsFalse(component.Find("input.bit-bke-chk").HasAttribute("inert"));

        await Select(component, "task");

        Assert.IsTrue(component.Find("input.bit-bke-chk").HasAttribute("inert"), "An item of the tree holds nothing focusable.");
    }

    [TestMethod]
    public void TheBlocksShouldSayWhichOnesNest()
    {
        var component = Render();

        var blocks = component.FindAll(".bit-bke-blk");
        CollectionAssert.AreEqual(new[] { false, true, true, false }, blocks.Select(b => b.HasAttribute("data-nests")).ToArray(),
                                  "The script reads it to decide whether Tab nests a block or leaves the document.");
    }
}
