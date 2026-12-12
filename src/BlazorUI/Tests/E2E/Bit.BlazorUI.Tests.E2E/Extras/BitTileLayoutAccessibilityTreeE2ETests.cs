using System.Text.Json;

namespace Bit.BlazorUI.Tests.E2E.Extras;

/// <summary>
/// The accessibility pass of BitTileLayout (BL-53 PR 3). What a screen reader is told about a layout, read from Chromium's
/// own accessibility tree through the DevTools protocol: a named list of sortable items, each a tile described by the
/// keyboard instructions; a tile picked up from the keyboard still the focused item; a resize handle a named button
/// described by its instructions, which keeps the focus while its arrows resize the tile and the layout's polite live
/// region says the size; and an empty layout's message the one item of its list. Then axe scans of the states the other
/// suites do not scan: a grid of one column (with a handle focused and a tile resized), a dense grid and an empty layout.
/// </summary>
/// <remarks>
/// The tree is closer to a screen reader than any rule engine, and still not one: how NVDA, JAWS, VoiceOver or TalkBack
/// phrase and time what they read is theirs, and only testing with them settles it.
/// </remarks>
[TestClass]
[E2ERetry]
[DoNotParallelize]
public class BitTileLayoutAccessibilityTreeE2ETests : BitSortableE2ETestBase
{
    private const string Url = "/e2e/tilelayout";
    private sealed record AxNode(string Id, string Role, string Name, string Description, IReadOnlyDictionary<string, JsonElement> Properties, IReadOnlyList<string> Children, int Dom, bool Ignored)
    {
        public string? Value(string property) => Properties.TryGetValue(property, out var value) ? value.ToString() : null;

        public bool Is(string property) => Properties.TryGetValue(property, out var value)
            && (value.ValueKind == JsonValueKind.True || (value.ValueKind == JsonValueKind.String && value.GetString() is "true"));
    }

    private ICDPSession? _cdp;

    private static void RequireChromium()
    {
        // Firefox and WebKit hand their accessibility trees to no protocol Playwright exposes.
        if (IsChromium is false)
        {
            Assert.Inconclusive($"The accessibility tree is read through the DevTools protocol, which {BrowserName} does not have.");
        }
    }

    private async Task<ICDPSession> CdpAsync() => _cdp ??= await Page.Context.NewCDPSessionAsync(Page);

    // The accessibility node of the element a script finds (an expression evaluating to an element), and the tree.
    private async Task<(Dictionary<string, AxNode> Tree, AxNode Node)> NodeAsync(string expression)
    {
        var cdp = await CdpAsync();
        await cdp.SendAsync("DOM.getDocument");
        var eval = await cdp.SendAsync("Runtime.evaluate", new Dictionary<string, object> { ["expression"] = expression });
        var objectId = eval!.Value.GetProperty("result").GetProperty("objectId").GetString()!;
        var described = await cdp.SendAsync("DOM.describeNode", new Dictionary<string, object> { ["objectId"] = objectId });
        var dom = described!.Value.GetProperty("node").GetProperty("backendNodeId").GetInt32();

        var tree = await TreeAsync();
        var node = tree.Values.SingleOrDefault(n => n.Dom == dom);
        return (tree, node ?? new AxNode("", "", "", "", new Dictionary<string, JsonElement>(), [], dom, true));
    }

    private Task<(Dictionary<string, AxNode> Tree, AxNode Node)> NodeOfAsync(string selector) =>
        NodeAsync($"document.querySelector({JsonSerializer.Serialize(selector)})");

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

            static string Text(JsonElement node, string name) => node.TryGetProperty(name, out var p) && p.TryGetProperty("value", out var v) ? v.GetString() ?? "" : "";

            var id = node.GetProperty("nodeId").GetString()!;
            nodes[id] = new AxNode(
                id,
                Text(node, "role"),
                Text(node, "name"),
                Text(node, "description"),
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

    private static string TextOf(Dictionary<string, AxNode> tree, AxNode node) => string.Concat(Under(tree, node, "StaticText").Select(t => t.Name)).Trim();


    // The element of a tile of a list, found by its title, as an expression for NodeAsync.
    private static string TileExpression(string list, string title, string? inner = null) =>
        $"[...document.querySelectorAll('#{list} > [data-bit-srt-item]')].find(e => e.querySelector('.bit-tly-ttl')?.textContent === {JsonSerializer.Serialize(title)})" + (inner is null ? "" : $".querySelector({JsonSerializer.Serialize(inner)})");

    private ILocator Tile(string list, string title) => Page.Locator($"#{list} > [data-bit-srt-item]")
        .Filter(new() { Has = Page.Locator(".bit-tly-ttl", new() { HasTextRegex = new System.Text.RegularExpressions.Regex("^" + System.Text.RegularExpressions.Regex.Escape(title) + "$") }) });

    [TestMethod]
    public async Task TheTiles_AreANamedListOfSortableItems_DescribedByTheInstructions()
    {
        RequireChromium();
        await OpenAsync(Url);

        var (tree, list) = await NodeOfAsync("#tly-list");
        Assert.AreEqual("list", list.Role);
        Assert.AreEqual("Tiles", list.Name);

        var items = Under(tree, list, "listitem");
        Assert.HasCount(6, items);
        foreach (var item in items)
        {
            Assert.AreEqual("sortable item", item.Value("roledescription"));
            StringAssert.StartsWith(item.Description, "To pick up the item, press Space or Enter.");
        }
        // A tile is read by its title and content.
        StringAssert.StartsWith(TextOf(tree, items[0]), "AOpen A");
    }

    [TestMethod]
    public async Task ATilePickedUpFromTheKeyboard_StaysTheFocusedItem()
    {
        RequireChromium();
        await OpenAsync(Url);

        await Tile("tly-list", "B").FocusAsync();
        await PressKeyAsync(" ");
        await PressKeyAsync("ArrowRight");
        StringAssert.EndsWith(await AnnouncedAsync(), "Row 1, column 4.");

        var (_, focused) = await NodeAsync("document.activeElement");
        Assert.AreEqual("listitem", focused.Role);
        Assert.IsTrue(focused.Is("focused"), "The picked-up tile keeps the focus.");
        await PressKeyAsync("Escape");
    }

    [TestMethod]
    public async Task AResizeHandle_IsANamedButton_DescribedByItsInstructions()
    {
        RequireChromium();
        await OpenAsync(Url);

        var (_, handle) = await NodeAsync(TileExpression("tly-list", "A", ".bit-tly-rsz"));
        Assert.AreEqual("button", handle.Role);
        Assert.AreEqual("Resize A", handle.Name);
        Assert.AreEqual("Use the arrow keys to change the size.", handle.Description);
    }

    [TestMethod]
    public async Task AKeyboardResize_IsSaidByAPoliteRegion_AndTheHandleKeepsTheFocus()
    {
        RequireChromium();
        await OpenAsync(Url);

        await Tile("tly-list", "B").Locator(".bit-tly-rsz").FocusAsync();
        await Page.Keyboard.PressAsync("ArrowRight");
        await Expect(Page.Locator("#tly-size")).ToHaveTextAsync("B 1x1>2x1 Keyboard");

        var (tree, live) = await NodeOfAsync("#layout .bit-tly-liv");
        Assert.AreEqual("polite", live.Value("live"));
        Assert.IsTrue(live.Is("atomic"), "The size is read whole.");
        StringAssert.StartsWith(TextOf(tree, live), "B: 2 columns by 1 row.");

        var (_, focused) = await NodeAsync("document.activeElement");
        Assert.AreEqual("button", focused.Role);
        Assert.AreEqual("Resize B", focused.Name);
        Assert.IsTrue(focused.Is("focused"));
    }

    [TestMethod]
    public async Task AnEmptyLayout_SaysSo_AsTheOneItemOfItsList()
    {
        RequireChromium();
        await OpenAsync(Url);

        var (tree, list) = await NodeOfAsync("#tly-empty-list");
        Assert.AreEqual("list", list.Role);
        var items = Under(tree, list, "listitem");
        Assert.HasCount(1, items);
        Assert.AreEqual("No tiles yet", TextOf(tree, items[0]));
    }

    [TestMethod]
    public async Task Axe_AGridOfOneColumn_WithAHandleFocusedAndATileResized_HasNoWcagAOrAAViolation()
    {
        await OpenAsync(Url);

        // N1 asks for two columns of a grid of one: it takes the one.
        var n1 = await BoxAsync(Tile("tly-narrow-list", "N1"));
        var n2 = await BoxAsync(Tile("tly-narrow-list", "N2"));
        Assert.AreEqual(n2.Width, n1.Width, 1);
        await AssertNoAxeViolationsAsync("#narrow");

        await Tile("tly-narrow-list", "N2").Locator(".bit-tly-rsz").FocusAsync();
        await Page.Keyboard.PressAsync("ArrowDown");
        await Expect(Page.Locator("#narrow .bit-tly-liv")).ToContainTextAsync("N2: 1 column by 2 rows.");
        await AssertNoAxeViolationsAsync("#narrow");
    }

    [TestMethod]
    public async Task Axe_ADenseGrid_AndAnEmptyLayout_HaveNoWcagAOrAAViolation()
    {
        await OpenAsync(Url);

        // Dense: Y fills the hole beside W, ahead of X on screen.
        var w = await BoxAsync(Tile("tly-dense-list", "W"));
        var y = await BoxAsync(Tile("tly-dense-list", "Y"));
        Assert.AreEqual(w.Y, y.Y, 1);
        await AssertNoAxeViolationsAsync("#dense");
        await AssertNoAxeViolationsAsync("#empty");
    }
}