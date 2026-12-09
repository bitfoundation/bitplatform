using System.Text.Json;

namespace Bit.BlazorUI.Tests.E2E.Extras;

/// <summary>
/// The accessibility pass of BitKanban (BL-52 PR 6). What a screen reader is told about a board, read from Chromium's own
/// accessibility tree through the DevTools protocol: a column a named group holding a list of sortable items named by
/// it; a column over its WIP limit saying so in its name; the collapse buttons named by what they do, with their expanded
/// state; the columns' own list, when they can be reordered; a swimlane a named group of cells named by their column and
/// lane; the search box a named search box; and Show more a button named by what it shows and where, which hands the
/// focus to the first card it drew.
/// </summary>
/// <remarks>
/// The tree is closer to a screen reader than any rule engine, and still not one: how NVDA, JAWS, VoiceOver or TalkBack
/// phrase and time what they read is theirs, and only testing with them settles it.
/// </remarks>
[TestClass]
[E2ERetry]
[DoNotParallelize]
public class BitKanbanAccessibilityTreeE2ETests : BitSortableE2ETestBase
{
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

    [TestMethod]
    public async Task AColumn_IsANamedGroup_HoldingAListOfSortableItems_NamedByIt()
    {
        RequireChromium();
        await OpenAsync("/e2e/kanban");

        var (tree, board) = await NodeOfAsync("#kbn");
        Assert.AreEqual("group", board.Role);
        var columns = Under(tree, board, "group");
        CollectionAssert.AreEqual(new[] { "To do", "Doing", "Done" }, columns.Select(c => c.Name).ToArray());

        var (_, list) = await NodeOfAsync("#kbn-c1");
        Assert.AreEqual("list", list.Role);
        Assert.AreEqual("Doing", list.Name);
        var items = Under(tree, list, "listitem");
        Assert.IsNotEmpty(items);
        foreach (var item in items)
        {
            Assert.AreEqual("sortable item", item.Value("roledescription"));
            StringAssert.StartsWith(item.Description, "To pick up the item, press Space or Enter.");
        }
    }

    [TestMethod]
    public async Task AColumnOverItsLimit_SaysSoInItsName()
    {
        RequireChromium();
        await OpenAsync("/e2e/kanban/selection");

        // A third card into In progress, which holds two at most.
        await Item("soft-c0", "A").FocusAsync();
        await PressKeyAsync(" ");
        await PressKeyAsync("ArrowRight");
        await PressKeyAsync(" ");
        await Expect(Page.Locator("#soft [data-bit-kbn-column='doing']")).ToHaveClassAsync(HasClass("bit-kbn-ovl"));

        var (_, column) = await NodeOfAsync("#soft [data-bit-kbn-column='doing']");
        Assert.AreEqual("group", column.Role);
        Assert.AreEqual("In progress. In progress is over its limit of 2 cards.", column.Name);
    }

    [TestMethod]
    public async Task TheCollapseButtons_AreNamedByWhatTheyDo_WithTheirExpandedState_AndTheColumnsAreAListOfTheirOwn()
    {
        RequireChromium();
        await OpenAsync("/e2e/kanban/columns");

        var (_, columns) = await NodeOfAsync("#cols-cols");
        Assert.AreEqual("list", columns.Role);
        Assert.AreEqual("Columns", columns.Name);

        var (_, toggle) = await NodeOfAsync("#cols [data-bit-kbn-column='todo'] .bit-kbn-tgl");
        Assert.AreEqual("button", toggle.Role);
        Assert.AreEqual("Collapse To do", toggle.Name);
        Assert.IsTrue(toggle.Is("expanded"), "An expanded column's button says it is.");

        await Page.Locator("#cols [data-bit-kbn-column='todo'] .bit-kbn-tgl").ClickAsync();
        await Expect(Page.Locator("#cols-toggled")).ToHaveTextAsync("todo:True");
        (_, toggle) = await NodeOfAsync("#cols [data-bit-kbn-column='todo'] .bit-kbn-tgl");
        Assert.AreEqual("Expand To do", toggle.Name);
        Assert.IsFalse(toggle.Is("expanded"), "A collapsed column's button says it is not expanded.");
    }

    [TestMethod]
    public async Task ASwimlane_IsANamedGroupOfCells_NamedByTheirColumnAndLane()
    {
        RequireChromium();
        await OpenAsync("/e2e/kanban/swimlanes");

        var (tree, lane) = await NodeOfAsync("#sl [data-bit-kbn-swimlane='b']");
        Assert.AreEqual("group", lane.Role);
        Assert.AreEqual("Team B", lane.Name);
        CollectionAssert.AreEqual(new[] { "To do, Team B", "Doing, Team B", "Done, Team B" }, Under(tree, lane, "group").Select(g => g.Name).ToArray());
        CollectionAssert.AreEqual(new[] { "To do, Team B", "Doing, Team B", "Done, Team B" }, Under(tree, lane, "list").Select(l => l.Name).ToArray());

        var (_, toggle) = await NodeOfAsync("#sl [data-bit-kbn-swimlane='b'] .bit-kbn-lhd .bit-kbn-tgl");
        Assert.AreEqual("button", toggle.Role);
        Assert.AreEqual("Collapse Team B", toggle.Name);
    }

    [TestMethod]
    public async Task TheSearchBox_IsANamedSearchBox()
    {
        RequireChromium();
        await OpenAsync("/e2e/kanban/filtering");

        var (_, search) = await NodeOfAsync("#flt .bit-kbn-sch input");
        Assert.AreEqual("searchbox", search.Role);
        Assert.AreEqual("Search cards", search.Name);
    }

    [TestMethod]
    public async Task ShowMore_IsAButtonNamedByWhatItShowsAndWhere_AndHandsTheFocusToTheFirstCardItDrew()
    {
        RequireChromium();
        await OpenAsync("/e2e/kanban/large");

        var (_, more) = await NodeOfAsync("#big [data-bit-kbn-column='c2'] .bit-kbn-mor");
        Assert.AreEqual("button", more.Role);
        Assert.AreEqual("Show 25 more in Column 2", more.Name);

        await Page.Locator("#big [data-bit-kbn-column='c2'] .bit-kbn-mor").ClickAsync();
        await Expect(Page.Locator(":focus")).ToHaveTextAsync("Card 0127");
        var (tree, focused) = await NodeAsync("document.activeElement");
        Assert.AreEqual("listitem", focused.Role);
        Assert.IsTrue(focused.Is("focused"));
        Assert.AreEqual("Card 0127", TextOf(tree, focused));
    }
}
