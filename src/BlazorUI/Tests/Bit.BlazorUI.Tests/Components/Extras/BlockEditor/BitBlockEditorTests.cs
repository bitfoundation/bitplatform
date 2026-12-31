using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.BlockEditor;

/// <summary>
/// BitBlockEditor as bUnit renders it: the blocks, their text hosts and what names them, the markers, the atoms and the
/// blocks it cannot show, the binding, and the edits its script reports (typing, Enter, Backspace, Delete, a shortcut, a
/// paste, undo and redo), called the way the script calls them.
/// </summary>
[TestClass]
public class BitBlockEditorTests : BunitTestContext
{
    private const string Sync = "BitBlazorUI.BlockEditor.sync";

    [TestInitialize]
    public void SetupJsInterop()
    {
        Context.JSInterop.SetupVoid("BitBlazorUI.BlockEditor.setup");
        Context.JSInterop.SetupVoid(Sync);
        Context.JSInterop.SetupVoid("BitBlazorUI.BlockEditor.focus");
        Context.JSInterop.SetupVoid("BitBlazorUI.BlockEditor.dispose");
        Context.JSInterop.Setup<string[]?>("BitBlazorUI.BlockEditor.caret").SetResult(null);
    }

    private static BitBlock P(string id, string text = "") => new() { Id = id, Type = "paragraph", Text = text };

    private static BitBlockDocument Doc(params BitBlock[] blocks) => new(blocks);

    private IRenderedComponent<BitBlockEditor> Render(BitBlockDocument? value, System.Action<ComponentParameterCollectionBuilder<BitBlockEditor>>? more = null)
        => RenderComponent<BitBlockEditor>(parameters =>
        {
            parameters.Add(p => p.Value, value);
            parameters.Add(p => p.ValueChanged, (BitBlockDocument? _) => { });
            more?.Invoke(parameters);
        });

    // The last caret the editor handed the script, by the id of its block.
    private string? LastCaretId() => (string?)Context.JSInterop.Invocations[Sync].Last().Arguments[1];

    [TestMethod]
    public void TheRootShouldBeANamedGroup()
    {
        var component = Render(null);

        var root = component.Find(".bit-bke");
        Assert.AreEqual("group", root.GetAttribute("role"));
        Assert.AreEqual("Document", root.GetAttribute("aria-label"));
        Assert.IsNull(root.GetAttribute("aria-labelledby"));
    }

    [TestMethod]
    public void ALabelShouldNameTheGroup()
    {
        var component = Render(null, p => p.Add(x => x.Label, "Notes"));

        var root = component.Find(".bit-bke");
        var label = component.Find(".bit-bke-lbl");
        Assert.AreEqual("Notes", label.TextContent);
        Assert.AreEqual(label.Id, root.GetAttribute("aria-labelledby"));
        Assert.IsNull(root.GetAttribute("aria-label"));
    }

    [TestMethod]
    public void AnEmptyDocumentShouldShowOneParagraphWithThePlaceholder()
    {
        var component = Render(null, p => p.Add(x => x.Placeholder, "Write here"));

        var hosts = component.FindAll(".bit-bke-txt");
        Assert.AreEqual(1, hosts.Count);
        Assert.AreEqual("Write here", hosts[0].GetAttribute("data-placeholder"));
        Assert.AreEqual("Paragraph, block 1 of 1", hosts[0].GetAttribute("aria-label"));
        Assert.IsNull(component.Instance.Value, "The paragraph to type in is not reported until something is typed.");
    }

    [TestMethod]
    public void EachTextBlockShouldBeATextboxNamedByItsTypeAndPosition()
    {
        var component = Render(BitBlockDocument.FromMarkdown("# Title\n\n> said\n\n```js\nx\n```"));

        var hosts = component.FindAll(".bit-bke-txt");
        CollectionAssert.AreEqual(new[] { "Heading 1, block 1 of 3", "Quote, block 2 of 3", "Code, js, block 3 of 3" },
                                  hosts.Select(h => h.GetAttribute("aria-label")).ToArray());
        Assert.IsTrue(hosts.All(h => h.GetAttribute("role") == "textbox" && h.GetAttribute("aria-multiline") == "true"));
        Assert.IsTrue(hosts.All(h => h.GetAttribute("contenteditable") == "true"));
        Assert.IsTrue(hosts[0].ClassList.Contains("bit-bke-h1"));
        Assert.AreEqual("false", hosts[2].GetAttribute("spellcheck"));
        Assert.AreEqual("code", hosts[2].GetAttribute("data-bke-kind"));
    }

    [TestMethod]
    public void AHostShouldBeSeededWithItsTextAndCarryItForTheScript()
    {
        var component = Render(Doc(P("a", "<b>bold</b> &amp; plain")));

        var host = component.Find(".bit-bke-txt");
        Assert.AreEqual("<b>bold</b> &amp; plain", host.InnerHtml);
        Assert.AreEqual("<b>bold</b> &amp; plain", host.GetAttribute("data-bke-text"));
        Assert.AreEqual("a", host.GetAttribute("data-bke-host"));
        Assert.AreEqual("0.0", host.GetAttribute("data-bke-rev"));
    }

    [TestMethod]
    public void TextOutsideTheVocabularyShouldBeSanitizedBeforeItIsRendered()
    {
        var component = Render(Doc(P("a", "<img src=x onerror=alert(1)><script>x()</script><span style=\"color:red\">red</span>")));

        var host = component.Find(".bit-bke-txt");
        Assert.AreEqual("red", host.InnerHtml);
        Assert.AreEqual("red", host.GetAttribute("data-bke-text"));
    }

    [TestMethod]
    public void ListItemsShouldBeNumberedPerRunAndMarked()
    {
        var component = Render(BitBlockDocument.FromMarkdown("1. one\n2. two\n\n- dot\n\n1. again\n\n- [x] done\n- [ ] open"));

        var markers = component.FindAll(".bit-bke-mrk");
        CollectionAssert.AreEqual(new[] { "1.", "2.", "", "1." }, markers.Take(4).Select(m => m.TextContent).ToArray());

        var checks = component.FindAll("input.bit-bke-chk");
        Assert.AreEqual(2, checks.Count);
        Assert.IsTrue(checks[0].HasAttribute("checked"));
        Assert.IsFalse(checks[1].HasAttribute("checked"));
        Assert.AreEqual(1, component.FindAll(".bit-bke-don").Count);
        Assert.AreEqual("Done", checks[0].GetAttribute("aria-label"));
    }

    [TestMethod]
    public void NestedChildrenShouldRenderInsideTheirParent()
    {
        var component = Render(BitBlockDocument.FromMarkdown("- one\n  - two\n    - three"));

        var nested = component.Find(".bit-bke-blk .bit-bke-chd .bit-bke-chd .bit-bke-txt");
        Assert.AreEqual("three", nested.TextContent);
        Assert.AreEqual("Bulleted list item, level 3, block 3 of 3", nested.GetAttribute("aria-label"));
    }

    [TestMethod]
    public void ADividerAndAnImageShouldRenderAsTheirOwnViews()
    {
        var image = new BitBlock { Type = "image", Props = new Dictionary<string, string> { ["src"] = "/a.png", ["alt"] = "A", ["caption"] = "Cap" } };
        var unsafeImage = new BitBlock { Type = "image", Props = new Dictionary<string, string> { ["src"] = "javascript:alert(1)" } };

        var component = Render(Doc(new BitBlock { Type = "divider" }, image, unsafeImage, P("p")));

        Assert.AreEqual(1, component.FindAll("hr.bit-bke-hr").Count);
        var images = component.FindAll(".bit-bke-img");
        Assert.AreEqual("/a.png", images[0].QuerySelector("img")!.GetAttribute("src"));
        Assert.AreEqual("Cap", images[0].QuerySelector("figcaption")!.TextContent);
        Assert.IsNull(images[1].QuerySelector("img"), "An image whose address the sanitizer refuses is not drawn.");
    }

    [TestMethod]
    public void ABlockOfAnUnknownTypeShouldBeKeptAndShownReadOnly()
    {
        var unknown = new BitBlock { Type = "callout", Text = "kept" };

        var component = Render(Doc(P("a", "one"), unknown, P("b", "two")));

        var note = component.Find(".bit-bke-unk");
        Assert.AreEqual("Unsupported block: callout", note.TextContent);
        Assert.AreEqual("note", note.GetAttribute("role"));
        Assert.AreEqual(2, component.FindAll(".bit-bke-txt").Count);
    }

    [TestMethod]
    public async Task AnAppAtomShouldRenderItsViewAndChangeItsBlockThroughTheContext()
    {
        BitBlockDocument? bound = null;
        var counter = new BitBlockType
        {
            Name = "counter",
            Kind = BitBlockKind.Atom,
            View = context => builder =>
            {
                builder.OpenElement(0, "button");
                builder.AddAttribute(1, "class", "counter");
                builder.AddAttribute(2, "onclick", EventCallback.Factory.Create(this, () =>
                    context.UpdateAsync(context.Block.WithProp("n", ((int.TryParse(context.Block.GetProp("n"), out var n) ? n : 0) + 1).ToString(System.Globalization.CultureInfo.InvariantCulture)))));
                builder.AddContent(3, context.Block.GetProp("n") ?? "0");
                builder.CloseElement();
            }
        };

        var component = RenderComponent<BitBlockEditor>(parameters =>
        {
            parameters.Add(p => p.BlockTypes, [counter]);
            parameters.Add(p => p.Value, Doc(new BitBlock { Id = "c", Type = "counter" }, P("p")));
            parameters.Add(p => p.ValueChanged, (BitBlockDocument? v) => bound = v);
        });

        await component.Find("button.counter").ClickAsync(new());

        Assert.AreEqual("1", component.Find("button.counter").TextContent);
        Assert.AreEqual("1", bound!.Blocks[0].GetProp("n"));
        Assert.IsTrue(component.Instance.CanUndo);

        await component.InvokeAsync(() => component.Instance.UndoAsync());

        Assert.AreEqual("0", component.Find("button.counter").TextContent);
    }

    [TestMethod]
    public void DisabledShouldLockEveryHostAndTheTaskBoxes()
    {
        var component = Render(BitBlockDocument.FromMarkdown("- [ ] task"), p => p.Add(x => x.Disabled, true));

        Assert.IsTrue(component.Find(".bit-bke").ClassList.Contains("bit-dis"));
        var host = component.Find(".bit-bke-txt");
        Assert.AreEqual("false", host.GetAttribute("contenteditable"));
        Assert.AreEqual("true", host.GetAttribute("aria-disabled"));
        var check = component.Find("input.bit-bke-chk");
        Assert.IsTrue(check.HasAttribute("disabled"));
        Assert.AreEqual("true", check.GetAttribute("aria-disabled"));
    }

    [TestMethod]
    public void ReadOnlyShouldLockEveryHostAndSaySo()
    {
        var component = Render(Doc(P("a", "x")), p => p.Add(x => x.ReadOnly, true));

        var host = component.Find(".bit-bke-txt");
        Assert.AreEqual("false", host.GetAttribute("contenteditable"));
        Assert.AreEqual("true", host.GetAttribute("aria-readonly"));
        Assert.IsNull(host.GetAttribute("aria-disabled"));
    }

    [TestMethod]
    public async Task TypingShouldUpdateTheValueAndRaiseOnChangeWithoutRewritingTheHost()
    {
        BitBlockDocument? changed = null;
        var component = Render(Doc(P("a", "")), p => p.Add(x => x.OnChange, (BitBlockDocument? v) => changed = v));

        await component.InvokeAsync(() => component.Instance._OnText("a", "hello <strong>world</strong>", 11, false));

        Assert.AreEqual("hello <b>world</b>", component.Instance.Value!.Blocks[0].Text);
        Assert.AreSame(component.Instance.Value, changed);
        Assert.AreEqual("0.0", component.Find(".bit-bke-txt").GetAttribute("data-bke-rev"), "The host already shows what was typed.");
    }

    [TestMethod]
    public async Task EnterShouldSplitTheBlockAndPutTheCaretInTheNewOne()
    {
        var component = Render(Doc(P("a", "helloworld")));

        await component.InvokeAsync(() => component.Instance._OnSplit("a", "helloworld", 5, "hello", "world"));

        var blocks = component.Instance.Value!.Blocks;
        Assert.AreEqual(2, blocks.Count);
        Assert.AreEqual("hello", blocks[0].Text);
        Assert.AreEqual("world", blocks[1].Text);
        Assert.AreEqual(blocks[1].Id, LastCaretId());
        Assert.AreEqual(2, component.FindAll(".bit-bke-txt").Count);
    }

    [TestMethod]
    public async Task AShortcutShouldTurnTheBlockAndAnnounceIt()
    {
        var component = Render(Doc(P("a", "")));

        await component.InvokeAsync(() => component.Instance._OnRule("a", "# Title", 2, "heading:1", "Title"));

        var block = component.Instance.Value!.Blocks[0];
        Assert.AreEqual("heading", block.Type);
        Assert.AreEqual("Title", block.Text);
        Assert.AreEqual("a", block.Id);
        Assert.AreEqual("Turned into Heading 1", component.Find(".bit-bke-ann").TextContent.TrimEnd(' '));
        Assert.AreEqual("0.0", component.Find(".bit-bke-txt").GetAttribute("data-bke-rev"), "The script already left the rest of the text in the host, and the user may be typing on in it.");
    }

    [TestMethod]
    public async Task UndoShouldGiveBackTheShortcutAsTypedAndRedoTheTurn()
    {
        var component = Render(Doc(P("a", "")));
        await component.InvokeAsync(() => component.Instance._OnRule("a", "- item", 2, "listItem", "item"));

        await component.InvokeAsync(() => component.Instance._OnUndo("a", "item", 4));

        var undone = component.Instance.Value!.Blocks[0];
        Assert.AreEqual("paragraph", undone.Type);
        Assert.AreEqual("- item", undone.Text);
        Assert.IsTrue(component.Instance.CanRedo);

        await component.InvokeAsync(() => component.Instance._OnRedo(null, null, 0));

        Assert.AreEqual("listItem", component.Instance.Value!.Blocks[0].Type);
    }

    [TestMethod]
    public async Task UndoShouldTakeBackTheTypingNotYetMadeAStep()
    {
        var component = Render(Doc(P("a", "")));
        await component.InvokeAsync(() => component.Instance._OnText("a", "one ", 4, true));
        await component.InvokeAsync(() => component.Instance._OnText("a", "one tw", 6, false));

        await component.InvokeAsync(() => component.Instance._OnUndo("a", "one two", 7));

        Assert.AreEqual("one", component.Instance.Value!.Blocks[0].Text);
        Assert.AreEqual("a", LastCaretId());
    }

    [TestMethod]
    public async Task BackspaceAndDeleteShouldJoinBlocks()
    {
        var component = Render(Doc(P("a", "one"), P("b", "two"), P("c", "three")));

        await component.InvokeAsync(() => component.Instance._OnMergeBackward("b", "two"));
        await component.InvokeAsync(() => component.Instance._OnMergeForward("a", "onetwo", 6));

        var blocks = component.Instance.Value!.Blocks;
        Assert.AreEqual(1, blocks.Count);
        Assert.AreEqual("onetwothree", blocks[0].Text);
    }

    [TestMethod]
    public async Task APasteOfMarkdownShouldBecomeBlocks()
    {
        var component = Render(Doc(P("a", "")));

        await component.InvokeAsync(() => component.Instance._OnPaste("a", "", 0, "", "", null, "## Heading\n\n- item"));

        var blocks = component.Instance.Value!.Blocks;
        CollectionAssert.AreEqual(new[] { "heading", "listItem" }, blocks.Select(b => b.Type).ToArray());
    }

    [TestMethod]
    public async Task UndoingAPasteShouldGiveBackTheSelectionItReplaced()
    {
        var component = Render(Doc(P("a", "one two three")));

        // "two" was selected and pasted over; the host held "one two three" as the paste came.
        await component.InvokeAsync(() => component.Instance._OnPaste("a", "one two three", 4, "one ", " three", null, "x\n\n## y"));
        await component.InvokeAsync(() => component.Instance._OnUndo(null, null, 0));

        var blocks = component.Instance.Value!.Blocks;
        Assert.AreEqual(1, blocks.Count);
        Assert.AreEqual("one two three", blocks[0].Text);
    }

    [TestMethod]
    public async Task UndoingASplitShouldGiveBackTheSelectionItReplaced()
    {
        var component = Render(Doc(P("a", "one two three")));

        await component.InvokeAsync(() => component.Instance._OnSplit("a", "one two three", 4, "one ", " three"));
        await component.InvokeAsync(() => component.Instance._OnUndo(null, null, 0));

        var blocks = component.Instance.Value!.Blocks;
        Assert.AreEqual(1, blocks.Count);
        Assert.AreEqual("one two three", blocks[0].Text);
    }

    [TestMethod]
    public async Task LeavingCodeShouldOpenAParagraph()
    {
        var component = Render(Doc(new BitBlock { Id = "c", Type = "code", Text = "x" }));

        await component.InvokeAsync(() => component.Instance._OnExitCode("c", "x\n"));

        var blocks = component.Instance.Value!.Blocks;
        Assert.AreEqual("x", blocks[0].Text);
        Assert.AreEqual("paragraph", blocks[1].Type);
        Assert.AreEqual(blocks[1].Id, LastCaretId());
    }

    [TestMethod]
    public async Task TickingATaskShouldSetItsProp()
    {
        var component = Render(BitBlockDocument.FromMarkdown("- [ ] task"));

        await component.Find("input.bit-bke-chk").ChangeAsync(new ChangeEventArgs { Value = true });

        Assert.AreEqual("true", component.Instance.Value!.Blocks[0].GetProp("checked"));
        Assert.AreEqual(1, component.FindAll(".bit-bke-don").Count);
    }

    [TestMethod]
    public void AValueSetFromOutsideShouldRewriteEveryHost()
    {
        var component = Render(Doc(P("a", "one")));

        component.Render(p => p.Add(x => x.Value, Doc(P("a", "two"))));

        var host = component.Find(".bit-bke-txt");
        Assert.AreEqual("1.0", host.GetAttribute("data-bke-rev"));
        Assert.AreEqual("two", host.GetAttribute("data-bke-text"));
        Assert.IsFalse(component.Instance.CanUndo, "A value set before anything was edited is the starting point.");
    }

    [TestMethod]
    public async Task AValueSetAfterAnEditShouldBeAStepToUndo()
    {
        var component = Render(Doc(P("a", "one")));
        await component.InvokeAsync(() => component.Instance._OnText("a", "one!", 4, true));

        component.Render(p => p.Add(x => x.Value, Doc(P("a", "two"))));
        await component.InvokeAsync(() => component.Instance.UndoAsync());

        Assert.AreEqual("one!", component.Instance.Document.Blocks[0].Text);
    }

    [TestMethod]
    public async Task ACommandShouldRunOnTheBlockOfTheCaret()
    {
        // Matched whatever the call's arguments: the caret is read off the document element.
        Context.JSInterop.Setup<string[]?>("BitBlazorUI.BlockEditor.caret", _ => true).SetResult(["b", "2", "two"]);
        var component = Render(Doc(P("a", "one"), P("b", "two"), P("c", "three")));

        await component.InvokeAsync(() => component.Instance.ExecuteCommandAsync(BitBlockEditorCommand.TurnInto, "heading:3"));
        await component.InvokeAsync(() => component.Instance.ExecuteCommandAsync(BitBlockEditorCommand.InsertBlock, "divider"));

        var blocks = component.Instance.Value!.Blocks;
        CollectionAssert.AreEqual(new[] { "paragraph", "heading", "divider", "paragraph", "paragraph" }, blocks.Select(b => b.Type).ToArray(),
                                  "The commands run on the caret's block, not the last one.");
        Assert.AreEqual("3", blocks[1].GetProp("level"));
        Assert.AreEqual(blocks[3].Id, LastCaretId());
    }

    [TestMethod]
    public void TheValueShouldReadAndWriteAsJson()
    {
        var component = Render(Doc(P("a", "x")), p => p.Add(x => x.Name, "doc"));

        var input = component.Instance;
        Assert.AreEqual(Doc(P("a", "x")).ToJson(), typeof(BitBlockEditor).GetProperty("CurrentValueAsString", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(input));
    }

    [TestMethod]
    public void ItShouldSetUpTheScriptAndSyncTheHostsOnTheFirstRender()
    {
        Render(Doc(P("a", "x")));

        Context.JSInterop.VerifyInvoke("BitBlazorUI.BlockEditor.setup");
        Context.JSInterop.VerifyInvoke(Sync);
    }

    [TestMethod]
    public void TheStringsShouldNameTheHostsAndTheDocument()
    {
        var component = Render(Doc(P("a", "x")), p => p.Add(x => x.Strings, new BitBlockEditorStrings { Document = "Dokument", Paragraph = "Absatz", BlockPosition = "{0} {1}/{2}" }));

        Assert.AreEqual("Dokument", component.Find(".bit-bke").GetAttribute("aria-label"));
        Assert.AreEqual("Absatz 1/1", component.Find(".bit-bke-txt").GetAttribute("aria-label"));
    }

    [TestMethod]
    public void ClassesAndStylesShouldReachTheParts()
    {
        var component = Render(BitBlockDocument.FromMarkdown("- one\n  - two"), p =>
        {
            p.Add(x => x.Classes, new BitBlockEditorClassStyles { Root = "r", Document = "d", Block = "b", Text = "t", Marker = "m", Children = "c" });
            p.Add(x => x.Styles, new BitBlockEditorClassStyles { Text = "color: red" });
        });

        Assert.IsTrue(component.Find(".bit-bke").ClassList.Contains("r"));
        Assert.IsTrue(component.Find(".bit-bke-doc").ClassList.Contains("d"));
        Assert.IsTrue(component.Find(".bit-bke-blk").ClassList.Contains("b"));
        Assert.IsTrue(component.Find(".bit-bke-txt").ClassList.Contains("t"));
        Assert.IsTrue(component.Find(".bit-bke-mrk").ClassList.Contains("m"));
        Assert.IsTrue(component.Find(".bit-bke-chd").ClassList.Contains("c"));
        Assert.AreEqual("color: red", component.Find(".bit-bke-txt").GetAttribute("style"));
    }

    [TestMethod]
    public async Task NameShouldPostTheDocumentAsJson_WithWhatIsTyped()
    {
        // Bound to nothing, so no render of the page's own brings the field up to date after a keystroke.
        var component = RenderComponent<BitBlockEditor>(parameters =>
        {
            parameters.Add(p => p.Name, "doc");
            parameters.Add(p => p.DefaultValue, Doc(P("a", "hello")));
        });

        string Posted() => component.Find("input[type=hidden][name=doc]").GetAttribute("value")!;

        Assert.AreEqual(Doc(P("a", "hello")), BitBlockDocument.FromJson(Posted()));

        await component.InvokeAsync(() => component.Instance._OnText("a", "hello world", 11, false));

        Assert.AreEqual(Doc(P("a", "hello world")), BitBlockDocument.FromJson(Posted()));

        component.Render(parameters => parameters.Add(p => p.Disabled, true));

        Assert.AreEqual(0, component.FindAll("input[type=hidden]").Count, "A disabled field posts nothing.");
    }

    [TestMethod]
    public async Task ASubmission_ShouldBeAnsweredWithTheDocument_WhileTheAppStillHandlesTheLastEdit()
    {
        var handling = new TaskCompletionSource();
        var component = RenderComponent<BitBlockEditor>(parameters =>
        {
            parameters.Add(p => p.Name, "doc");
            parameters.Add(p => p.DefaultValue, Doc(P("a", "hello")));
            parameters.Add(p => p.OnChange, () => handling.Task);
        });

        var typing = component.InvokeAsync(() => component.Instance._OnText("a", "hello world", 11, true));
        var posted = await component.InvokeAsync(component.Instance._OnSubmit);

        Assert.IsFalse(typing.IsCompleted);
        Assert.AreEqual(Doc(P("a", "hello world")), BitBlockDocument.FromJson(posted));
        Assert.AreEqual(posted, component.Find("input[type=hidden][name=doc]").GetAttribute("value"));

        handling.SetResult();
        await typing;
    }

    [TestMethod]
    public void TheInvalidLook_ShouldStayOffTheDocumentOfAnEditorNestedInIt()
    {
        var stylesheet = SourceFiles.ReadStylesheet("Bit.BlazorUI.Extras.Editors", "Components", "BlockEditor", "BitBlockEditor.scss");

        StringAssert.Contains(stylesheet, "\n.bit-bke.bit-inv > .bit-bke-doc {");
        Assert.IsFalse(stylesheet.Contains(".bit-inv .bit-bke-doc"));
    }
}
