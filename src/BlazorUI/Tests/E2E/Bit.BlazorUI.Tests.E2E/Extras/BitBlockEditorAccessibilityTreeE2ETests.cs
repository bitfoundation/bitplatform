using System.Text.Json;
using System.Text.RegularExpressions;

namespace Bit.BlazorUI.Tests.E2E.Extras;

/// <summary>
/// The accessibility pass of BitBlockEditor on <c>/e2e/block-editor</c> (BL-49 §13). What a screen reader is told about
/// it, read from Chromium's own accessibility tree through the DevTools protocol: the group of named texts it is while
/// they are edited, the multi-selectable tree of named blocks at their levels it is while blocks are selected, the block
/// menu, the announcements, and a read-only editor. Then the keys of that tree in every engine, right to left included,
/// and axe scans of the states the other suites do not scan: a nested selection, a drag in progress and RTL.
/// </summary>
/// <remarks>
/// The tree is closer to a screen reader than any rule engine, and still not one: how NVDA, JAWS, VoiceOver or TalkBack
/// phrase and time what they read is theirs, and only testing with them settles it.
/// </remarks>
[TestClass]
[E2ERetry]
public class BitBlockEditorAccessibilityTreeE2ETests : E2ETestBase
{
    private const string Route = "/e2e/block-editor";

    private sealed record AxNode(string Id, string? ParentId, string Role, string Name, IReadOnlyDictionary<string, JsonElement> Properties, IReadOnlyList<string> Children, int Dom, bool Ignored)
    {
        public bool Is(string property) => Properties.TryGetValue(property, out var value)
            && (value.ValueKind == JsonValueKind.True || (value.ValueKind == JsonValueKind.String && value.GetString() is "true" or "mixed"));

        public string? Value(string property) => Properties.TryGetValue(property, out var value) ? value.ToString() : null;
    }

    private ICDPSession? _cdp;

    private ILocator Hosts(string editor) => Page.Locator($"#{editor} .bit-bke-txt");

    private ILocator Blocks(string editor) => Page.Locator($"#{editor} .bit-bke-blk");

    private ILocator Selected(string editor) => Page.Locator($"#{editor} .bit-bke-blk[aria-selected='true']");

    private static string Mod => OperatingSystem.IsMacOS() ? "Meta" : "Control";

    private static void RequireChromium()
    {
        // Firefox and WebKit hand their accessibility trees to no protocol Playwright exposes.
        if (IsChromium is false)
        {
            Assert.Inconclusive($"The accessibility tree is read through the DevTools protocol, which {BrowserName} does not have.");
        }
    }

    private async Task<ICDPSession> CdpAsync() => _cdp ??= await Page.Context.NewCDPSessionAsync(Page);

    // The accessibility node of the element the selector finds, in a tree read now, and that tree.
    private async Task<(Dictionary<string, AxNode> Tree, AxNode Node)> NodeAsync(string selector)
    {
        var cdp = await CdpAsync();
        await cdp.SendAsync("DOM.getDocument");
        var eval = await cdp.SendAsync("Runtime.evaluate", new Dictionary<string, object> { ["expression"] = $"document.querySelector({JsonSerializer.Serialize(selector)})" });
        var objectId = eval!.Value.GetProperty("result").GetProperty("objectId").GetString()!;
        var described = await cdp.SendAsync("DOM.describeNode", new Dictionary<string, object> { ["objectId"] = objectId });
        var dom = described!.Value.GetProperty("node").GetProperty("backendNodeId").GetInt32();

        var tree = await TreeAsync();
        return (tree, tree.Values.Single(n => n.Dom == dom));
    }

    // The page's full accessibility tree, by node id, the nodes it ignores marked (a walk goes through them).
    private async Task<Dictionary<string, AxNode>> TreeAsync()
    {
        var cdp = await CdpAsync();
        var result = await cdp.SendAsync("Accessibility.getFullAXTree");
        var nodes = new Dictionary<string, AxNode>(StringComparer.Ordinal);
        foreach (var node in result!.Value.GetProperty("nodes").EnumerateArray())
        {
            var properties = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
            if (node.TryGetProperty("properties", out var list))
            {
                foreach (var property in list.EnumerateArray())
                {
                    var value = property.GetProperty("value");
                    properties[property.GetProperty("name").GetString()!] = value.TryGetProperty("value", out var v) ? v.Clone() : value.Clone();
                }
            }

            var id = node.GetProperty("nodeId").GetString()!;
            nodes[id] = new AxNode(
                id,
                node.TryGetProperty("parentId", out var parent) ? parent.GetString() : null,
                node.TryGetProperty("role", out var role) ? role.GetProperty("value").GetString() ?? "" : "",
                node.TryGetProperty("name", out var name) && name.TryGetProperty("value", out var nameValue) ? nameValue.GetString() ?? "" : "",
                properties,
                node.TryGetProperty("childIds", out var children) ? [.. children.EnumerateArray().Select(c => c.GetString()!)] : [],
                node.TryGetProperty("backendDOMNodeId", out var domId) ? domId.GetInt32() : 0,
                node.TryGetProperty("ignored", out var ignored) && ignored.GetBoolean());
        }

        return nodes;
    }

    // Every node under the given one with one of the roles, in tree order, through the ignored and generic ones between.
    private static List<AxNode> Under(Dictionary<string, AxNode> tree, AxNode node, params string[] roles)
    {
        var found = new List<AxNode>();
        Walk(node);
        return found;

        void Walk(AxNode at)
        {
            foreach (var id in at.Children)
            {
                if (tree.TryGetValue(id, out var child) is false) continue;

                if (child.Ignored is false && roles.Contains(child.Role)) found.Add(child);
                Walk(child);
            }
        }
    }

    // The nearest ancestor with one of the roles.
    private static AxNode? Ancestor(Dictionary<string, AxNode> tree, AxNode node, params string[] roles)
    {
        for (var id = node.ParentId; id is not null && tree.TryGetValue(id, out var parent); id = parent.ParentId)
        {
            if (parent.Ignored is false && roles.Contains(parent.Role)) return parent;
        }

        return null;
    }

    private static string Describe(IEnumerable<AxNode> nodes) => string.Join(" | ", nodes.Select(n => $"{n.Role} '{n.Name}'"));

    // Puts the caret at the start of a host.
    private static Task CaretAsync(ILocator host) => host.EvaluateAsync(@"h => {
        h.focus();
        const r = document.createRange();
        r.setStart(h, 0);
        getSelection().removeAllRanges();
        getSelection().addRange(r);
    }");

    // Selects the block of a host by Escape in its text.
    private async Task SelectAsync(string editor, int host)
    {
        await CaretAsync(Hosts(editor).Nth(host));
        await Page.Keyboard.PressAsync("Escape");
        await Expect(Page.Locator($"#{editor} .bit-bke-doc")).ToHaveAttributeAsync("role", "tree");
    }

    // The texts of the selected blocks, each behind a dash per level it is nested below the top.
    private Task<string> SelectedOutlineAsync(string editor) => Page.EvaluateAsync<string>(@"editor => Array.from(document.querySelectorAll(`#${editor} .bit-bke-blk[aria-selected='true']`))
        .map(b => '-'.repeat(Number(b.getAttribute('aria-level')) - 1) + b.querySelector(':scope > .bit-bke-row > .bit-bke-txt').textContent).join(' | ')", editor);

    private async Task ExpectSelectedAsync(string editor, string outline)
    {
        for (var i = 0; i < 50 && await SelectedOutlineAsync(editor) != outline; i++) await Page.WaitForTimeoutAsync(100);
        Assert.AreEqual(outline, await SelectedOutlineAsync(editor));
    }

    [TestMethod]
    public async Task WhileEditing_TheEditorIsANamedGroupOfTexts_EachNamedByItsTypeLevelAndPosition()
    {
        RequireChromium();
        await OpenAsync(Route);
        await CaretAsync(Hosts("bke-drg").Nth(2));

        var (tree, editor) = await NodeAsync("#bke-drg");
        Assert.AreEqual("group", editor.Role);
        Assert.AreEqual("Document", editor.Name);

        var texts = Under(tree, editor, "textbox");
        CollectionAssert.AreEqual(
            new[] { "Heading 1, block 1 of 5", "Bulleted list item, block 2 of 5", "Bulleted list item, level 2, block 3 of 5", "Bulleted list item, block 4 of 5", "Paragraph, block 5 of 5" },
            texts.Select(t => t.Name).ToArray(), Describe(texts));
        Assert.IsTrue(texts.All(t => t.Is("multiline") && t.Value("editable") == "richtext"), Describe(texts));
        Assert.IsTrue(texts[2].Is("focused"), "The text with the caret is the focused one.");

        // A grip per block: a named button that opens a menu, out of the tab order.
        var grips = Under(tree, editor, "button");
        Assert.AreEqual(5, grips.Count, Describe(grips));
        Assert.AreEqual("Actions for Bulleted list item, level 2, block 3 of 5", grips[2].Name);
        Assert.IsTrue(grips.All(g => g.Value("hasPopup") == "menu"), Describe(grips));

        Assert.AreEqual(0, Under(tree, editor, "tree", "treeitem", "listbox", "option").Count, "No selection, no tree.");
    }

    [TestMethod]
    public async Task ASelection_IsAMultiSelectableTreeOfBlocks_NamedByTheirTextAndSayingTheirTypeAndLevel()
    {
        RequireChromium();
        await OpenAsync(Route);
        await SelectAsync("bke-drg", 1);
        await Page.Keyboard.PressAsync("Shift+ArrowDown");
        await Page.Keyboard.PressAsync("Shift+ArrowDown");
        await Expect(Selected("bke-drg")).ToHaveCountAsync(3);

        var (tree, doc) = await NodeAsync("#bke-drg .bit-bke-doc");
        Assert.AreEqual("tree", doc.Role);
        Assert.AreEqual("Document", doc.Name);
        Assert.IsTrue(doc.Is("focused"));
        Assert.IsTrue(doc.Is("multiselectable"));

        var items = Under(tree, doc, "treeitem");
        // Named by its own text, not the text of the blocks nested in it, and saying its type as the kind of item it is.
        CollectionAssert.AreEqual(new[] { "Title", "one", "one.a", "two", "last" }, items.Select(i => i.Name).ToArray(), Describe(items));
        CollectionAssert.AreEqual(
            new[] { "Heading 1", "Bulleted list item", "Bulleted list item", "Bulleted list item", "Paragraph" },
            items.Select(i => i.Value("roledescription")).ToArray(), Describe(items));
        CollectionAssert.AreEqual(new[] { "1", "1", "2", "1", "1" }, items.Select(i => i.Value("level")).ToArray(), Describe(items));
        CollectionAssert.AreEqual(new[] { false, true, true, true, false }, items.Select(i => i.Is("selected")).ToArray(), Describe(items));

        // one.a is an item of the group one holds, as a tree nests; and nothing in it says it is a text to type into.
        Assert.AreEqual("one", Ancestor(tree, items[2], "treeitem")?.Name);
        Assert.AreEqual("group", Ancestor(tree, items[2], "group", "treeitem")?.Role);
        Assert.AreEqual(0, Under(tree, doc, "textbox", "button", "option").Count, Describe(Under(tree, doc, "textbox", "button", "option")));

        // The item the arrows are at is the active descendant: two, where the selection was extended to.
        StringAssert.Contains(doc.Value("activedescendant") ?? "", $"\"idref\":\"{await Blocks("bke-drg").Nth(3).GetAttributeAsync("id")}\"");
    }

    [TestMethod]
    public async Task ASelectedBlockWithNoTextOfItsOwn_IsNamedByItsPlaceholderOrAsEmpty()
    {
        RequireChromium();
        await OpenAsync(Route);

        // The one empty paragraph of an empty document shows the editor's placeholder, which names it.
        await SelectAsync("bke-basic", 0);
        var (tree, basic) = await NodeAsync("#bke-basic .bit-bke-doc");
        var only = Under(tree, basic, "treeitem");
        CollectionAssert.AreEqual(new[] { "Write something" }, only.Select(i => i.Name).ToArray(), Describe(only));
        Assert.AreEqual("Paragraph", only[0].Value("roledescription"));
        await AssertNoAxeViolationsAsync("#basic");
        await Page.Keyboard.PressAsync("Escape");

        // Every block is an item of the tree while any is selected, and every one is selected here: the captioned image too,
        // whose muted caption keeps its contrast on the selection's background.
        await SelectAsync("bke-empty", 0);
        for (var i = 0; i < 10; i++) await Page.Keyboard.PressAsync("Shift+ArrowDown");
        await Expect(Selected("bke-empty")).ToHaveCountAsync(11);

        var (emptyTree, doc) = await NodeAsync("#bke-empty .bit-bke-doc");
        var items = Under(emptyTree, doc, "treeitem");
        // A text with none is empty, or named by the placeholder it shows (an empty heading's type); a divider, and an image
        // with neither alternative text nor a caption, by their type - one with no address by the button it shows instead;
        // an image with either by it. The editor keeps an empty paragraph after the image that ends the document.
        CollectionAssert.AreEqual(
            new[] { "first", "Empty", "Heading 2", "Empty", "Empty", "Divider", "Image", "Add an image", "A photo", "Sunset", "Empty" },
            items.Select(i => i.Name).ToArray(), Describe(items));

        await AssertNoAxeViolationsAsync("#empty");
    }

    [TestMethod]
    public async Task ASelectedAppViewAndUnknownBlock_AreNamed()
    {
        RequireChromium();
        await OpenAsync(Route);

        await SelectAsync("bke-custom", 0);
        await Page.Keyboard.PressAsync("Shift+ArrowUp");
        await Page.Keyboard.PressAsync("Shift+ArrowUp");
        await Expect(Selected("bke-custom")).ToHaveCountAsync(3);

        // The view is inert while blocks are selected, so nothing in it names the item: its type's Label does. A block the
        // editor cannot show is named by what its note says, which a browser reads no name off.
        var (tree, doc) = await NodeAsync("#bke-custom .bit-bke-doc");
        var items = Under(tree, doc, "treeitem");
        CollectionAssert.AreEqual(new[] { "Todo", "Unsupported block: poll", "after" }, items.Select(i => i.Name).ToArray(), Describe(items));
        Assert.AreEqual("status", items[0].Value("roledescription"));

        await AssertNoAxeViolationsAsync("#custom");
    }

    [TestMethod]
    [DataRow("light")]
    [DataRow("dark")]
    public async Task SelectedBlocks_KeepTheContrastOfTheirText(string theme)
    {
        await OpenAsync(Route);
        if (theme == "dark") await Page.EmulateMediaAsync(new() { ColorScheme = ColorScheme.Dark });
        await Page.EvaluateAsync("theme => document.documentElement.setAttribute('bit-theme', theme)", theme);

        // The document's text and its muted text on the selection's background: a caption and a placeholder, the note of a
        // block the editor cannot show, list markers. Only the editors are audited: the test page around them has no dark theme.
        await SelectAsync("bke-empty", 0);
        for (var i = 0; i < 10; i++) await Page.Keyboard.PressAsync("Shift+ArrowDown");
        await Expect(Selected("bke-empty")).ToHaveCountAsync(11);
        await AssertNoAxeViolationsAsync("#bke-empty");

        await SelectAsync("bke-custom", 0);
        await Page.Keyboard.PressAsync("Shift+ArrowUp");
        await Page.Keyboard.PressAsync("Shift+ArrowUp");
        await Expect(Selected("bke-custom")).ToHaveCountAsync(3);
        await AssertNoAxeViolationsAsync("#bke-custom");

        await SelectAsync("bke-drg", 0);
        for (var i = 0; i < 4; i++) await Page.Keyboard.PressAsync("Shift+ArrowDown");
        await Expect(Selected("bke-drg")).ToHaveCountAsync(5);
        await AssertNoAxeViolationsAsync("#bke-drg");
    }

    [TestMethod]
    public async Task TheBlockMenu_IsANamedMenu_WhoseFirstItemHasTheFocus()
    {
        RequireChromium();
        await OpenAsync(Route);
        await CaretAsync(Hosts("bke-drg").First);
        await Page.Keyboard.PressAsync($"{Mod}+/");
        await Expect(Page.Locator("#bke-drg .bit-bke-mnu")).ToBeVisibleAsync();

        var (tree, menu) = await NodeAsync("#bke-drg .bit-bke-mnu");
        Assert.AreEqual("menu", menu.Role);
        Assert.AreEqual("Block actions", menu.Name);

        var items = Under(tree, menu, "menuitem");
        Assert.IsTrue(items.Count >= 12, Describe(items));
        Assert.IsTrue(items[0].Is("focused"), Describe(items));
        Assert.AreEqual("Turn into", Ancestor(tree, items[0], "group", "menu")?.Name);
        CollectionAssert.IsSubsetOf(new[] { "Duplicate", "Move up", "Move down", "Delete" }, items.Select(i => i.Name).ToArray(), Describe(items));
    }

    [TestMethod]
    public async Task AChange_IsAnnouncedInAPoliteStatus()
    {
        RequireChromium();
        await OpenAsync(Route);
        await SelectAsync("bke-drg", 4);
        await Page.Keyboard.PressAsync("Alt+Shift+ArrowUp");
        await Expect(Page.Locator("#bke-drg .bit-bke-ann")).ToHaveTextAsync(new Regex("^Moved Paragraph to position 4 of 5"));

        var (tree, status) = await NodeAsync("#bke-drg .bit-bke-ann");
        Assert.AreEqual("status", status.Role);
        Assert.AreEqual("polite", status.Value("live"));
        Assert.IsTrue(status.Is("atomic"));
        Assert.IsNotNull(Ancestor(tree, status, "group"), "In the editor's group, so it is read with it.");
    }

    [TestMethod]
    public async Task AReadOnlyEditor_IsAGroupOfReadOnlyTexts_WithNoGrips()
    {
        RequireChromium();
        await OpenAsync(Route);

        var (tree, editor) = await NodeAsync("#bke-readonly");
        Assert.AreEqual("group", editor.Role);

        var texts = Under(tree, editor, "textbox");
        Assert.AreEqual(2, texts.Count, Describe(texts));
        Assert.IsTrue(texts.All(t => t.Is("readonly")), Describe(texts));
        Assert.AreEqual(0, Under(tree, editor, "button").Count);
    }

    [TestMethod]
    public async Task HomeEndAndTheArrowsAcross_MoveThroughTheTreeOfBlocks()
    {
        await OpenAsync(Route);
        await SelectAsync("bke-drg", 1);
        await ExpectSelectedAsync("bke-drg", "one | -one.a");

        await Page.Keyboard.PressAsync("ArrowRight");
        await ExpectSelectedAsync("bke-drg", "-one.a");

        await Page.Keyboard.PressAsync("ArrowLeft");
        await ExpectSelectedAsync("bke-drg", "one | -one.a");

        await Page.Keyboard.PressAsync("End");
        await ExpectSelectedAsync("bke-drg", "last");

        await Page.Keyboard.PressAsync("Shift+Home");
        await ExpectSelectedAsync("bke-drg", "Title | one | -one.a | two | last");

        await Page.Keyboard.PressAsync("Home");
        await ExpectSelectedAsync("bke-drg", "Title");
        await Expect(Page.Locator("#bke-drg .bit-bke-doc")).ToBeFocusedAsync();
    }

    [TestMethod]
    public async Task Rtl_TheArrowThatReadsForwardGoesIntoTheFirstChild()
    {
        await OpenAsync(Route);
        await SelectAsync("bke-rtl", 0);
        await ExpectSelectedAsync("bke-rtl", "یک | -دو");

        await Page.Keyboard.PressAsync("ArrowLeft");
        await ExpectSelectedAsync("bke-rtl", "-دو");

        await Page.Keyboard.PressAsync("ArrowRight");
        await ExpectSelectedAsync("bke-rtl", "یک | -دو");
    }

    [TestMethod]
    public async Task Axe_ANestedSelectionADragInProgressAndRtlHaveNoWcagAOrAAViolation()
    {
        await OpenAsync(Route);

        await AssertNoAxeViolationsAsync("#rtl");

        await SelectAsync("bke-drg", 0);
        await Page.Keyboard.PressAsync($"{Mod}+a");
        await Expect(Selected("bke-drg")).ToHaveCountAsync(5);
        await AssertNoAxeViolationsAsync("#drag");
        await Page.Keyboard.PressAsync("Escape");
        await Expect(Selected("bke-drg")).ToHaveCountAsync(0);

        // Picked up by its grip and held over the document.
        var block = Blocks("bke-drg").Nth(3);
        await block.HoverAsync(new() { Position = new() { X = 20, Y = 4 } });
        var box = (await block.Locator("> .bit-bke-hdl").BoundingBoxAsync())!;
        await Page.Mouse.MoveAsync(box.X + box.Width / 2, box.Y + box.Height / 2);
        await Page.Mouse.DownAsync();
        await Page.Mouse.MoveAsync(box.X + box.Width / 2 + 2, box.Y + box.Height / 2 + 6, new() { Steps = 3 });
        await Expect(block).ToHaveClassAsync(new Regex(@"\bbit-bke-drg\b"));

        await AssertNoAxeViolationsAsync("#drag");

        await Page.Keyboard.PressAsync("Escape");
        await Page.Mouse.UpAsync();
        await Expect(Page.Locator("#bke-drg .bit-bke-drg")).ToHaveCountAsync(0);
    }
}
