using System.Text.Json;

namespace Bit.BlazorUI.Tests.E2E.Extras;

/// <summary>
/// The accessibility pass of BitSortable (BL-51 §7, PR 1). What a screen reader is told about it, read from Chromium's own
/// accessibility tree through the DevTools protocol: a named list of sortable items, each described by the keyboard
/// instructions; an item of a MultiDrag selection and one Filter locks described by their state before them; an item
/// picked up from the keyboard still the focused item of the list; and the one live region of the page, polite. Then axe
/// scans of the states the other suites do not scan: a keyboard drag in progress and a selection.
/// </summary>
/// <remarks>
/// The tree is closer to a screen reader than any rule engine, and still not one: how NVDA, JAWS, VoiceOver or TalkBack
/// phrase and time what they read is theirs, and only testing with them settles it.
/// </remarks>
[TestClass]
[E2ERetry]
[DoNotParallelize]
public class BitSortableAccessibilityTreeE2ETests : BitSortableE2ETestBase
{
    private const string Instructions = "To pick up the item, press Space or Enter.";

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

    // The item of a list whose text is the label.
    private Task<(Dictionary<string, AxNode> Tree, AxNode Node)> ItemNodeAsync(string listId, string label) =>
        NodeAsync($"[...document.querySelectorAll('#{listId} > [data-bit-srt-item]')].find(e => e.textContent.trim() === {JsonSerializer.Serialize(label)})");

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

    [TestMethod]
    public async Task AList_IsANamedListOfSortableItems_DescribedByTheInstructions()
    {
        RequireChromium();
        await OpenAsync("/e2e/sortable/multi-drag");

        var (tree, list) = await NodeOfAsync("#multi-list");
        Assert.AreEqual("list", list.Role);
        Assert.AreEqual("Single list", list.Name);

        // A list item takes no name from its content: a screen reader reads its text, which is under it.
        var items = Under(tree, list, "listitem");
        CollectionAssert.AreEqual(
            new[] { "Item 1", "Item 2", "Item 3", "Item 4", "Item 5", "Item 6" },
            items.Select(i => string.Concat(Under(tree, i, "StaticText").Select(t => t.Name))).ToArray());
        foreach (var item in items)
        {
            Assert.AreEqual("sortable item", item.Value("roledescription"));
            StringAssert.StartsWith(item.Description, Instructions);
            StringAssert.Contains(item.Description, "Shift and Space select or deselect the item");
        }
    }

    [TestMethod]
    public async Task ASelectedItem_IsDescribedAsSelected_BeforeTheInstructions()
    {
        RequireChromium();
        await OpenAsync("/e2e/sortable/multi-drag");

        await Item("multi-list", "Item 2").FocusAsync();
        await PressKeyAsync("Shift+Space");
        await Expect(Item("multi-list", "Item 2")).ToHaveClassAsync(HasClass("bit-srt-sel"));

        var (_, selected) = await ItemNodeAsync("multi-list", "Item 2");
        StringAssert.StartsWith(selected.Description, "Selected. " + Instructions);
        var (_, other) = await ItemNodeAsync("multi-list", "Item 3");
        StringAssert.StartsWith(other.Description, Instructions);

        // Deselected, it says so no more.
        await PressKeyAsync("Shift+Space");
        await Expect(Item("multi-list", "Item 2")).Not.ToHaveClassAsync(HasClass("bit-srt-sel"));
        (_, selected) = await ItemNodeAsync("multi-list", "Item 2");
        StringAssert.StartsWith(selected.Description, Instructions);
    }

    [TestMethod]
    public async Task ALockedItem_IsDescribedAsLocked_BeforeTheInstructions()
    {
        RequireChromium();
        await OpenAsync("/e2e/sortable/handle");

        var (_, locked) = await ItemNodeAsync("filter-list", "Filtered (locked)");
        StringAssert.StartsWith(locked.Description, "Locked: it cannot be moved. " + Instructions);
        var (_, free) = await ItemNodeAsync("filter-list", "Item 1");
        StringAssert.StartsWith(free.Description, Instructions);
    }

    [TestMethod]
    public async Task AnItemPickedUpFromTheKeyboard_StaysTheFocusedItem_AndTheLiveRegionIsPolite()
    {
        RequireChromium();
        await OpenAsync("/e2e/sortable/multi-drag");

        await Item("multi-list", "Item 2").FocusAsync();
        await PressKeyAsync(" ");
        await PressKeyAsync("ArrowDown");
        StringAssert.StartsWith(await AnnouncedAsync(), "Item 2 moved to position 3 of 6");

        var (_, item) = await ItemNodeAsync("multi-list", "Item 2");
        Assert.AreEqual("listitem", item.Role);
        Assert.IsTrue(item.Is("focused"), "The picked-up item keeps the focus.");

        // One region for the page, polite: a keyboard drag's steps wait for what the screen reader is saying.
        var (_, live) = await NodeOfAsync("[data-bit-srt-live]");
        Assert.AreEqual("polite", live.Value("live"));
        Assert.IsTrue(live.Is("atomic"), "Each announcement is read whole.");
        await PressKeyAsync("Escape");
    }

    [TestMethod]
    public async Task Axe_AKeyboardDragInProgress_HasNoWcagAOrAAViolation()
    {
        await OpenAsync("/e2e/sortable/multi-drag");

        await Item("multi-list", "Item 2").FocusAsync();
        await PressKeyAsync(" ");
        await PressKeyAsync("ArrowDown");
        await Expect(Item("multi-list", "Item 2")).ToHaveClassAsync(HasClass("bit-srt-chs"));

        await AssertNoAxeViolationsAsync("#multi");
        await PressKeyAsync("Escape");
    }

    [TestMethod]
    public async Task Axe_ASelection_HasNoWcagAOrAAViolation()
    {
        await OpenAsync("/e2e/sortable/multi-drag");

        await Item("multi-list", "Item 2").FocusAsync();
        await PressKeyAsync("Shift+Space");
        await PressKeyAsync("ArrowDown");
        await PressKeyAsync("Shift+Space");
        await Expect(Page.Locator("#multi-list > .bit-srt-sel")).ToHaveCountAsync(2);

        await AssertNoAxeViolationsAsync("#multi");
    }
}
