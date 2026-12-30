using System.Text.Json;

namespace Bit.BlazorUI.Tests.E2E.Extras;

/// <summary>
/// The accessibility pass of BitTransferList (BL-58 §8). axe scans one with every part of it drawn - icons, descriptions, disabled
/// and selected items, the search boxes, the footers, the order buttons and what is wrong with it - one with virtualized lists, an
/// empty one, a read-only one and a disabled one, in each packaged design system and both schemes, for the contrast of each text
/// over its background (<c>/e2e/transferlist-themes</c>). Then what a screen reader is told, read from Chromium's own accessibility
/// tree through the DevTools protocol: the whole is a group named by its label; each list is named by its title and described by
/// its count, and the chosen one by what is wrong as well; every control is named; an item says whether it is selected; a
/// virtualized list says which item the keyboard is on and where it is among all of them.
/// </summary>
/// <remarks>
/// The tree is closer to a screen reader than any rule engine, and still not one: how NVDA, JAWS, VoiceOver or TalkBack
/// phrase and time what they read is theirs, and only testing with them settles it.
/// </remarks>
[TestClass]
[E2ERetry]
public class BitTransferListAccessibilityE2ETests : E2ETestBase
{
    private const string Route = "/e2e/transferlist-themes";

    private static readonly string[] Ids = ["tsl-th", "tsl-th-virtual", "tsl-th-empty", "tsl-th-readonly", "tsl-th-disabled"];

    private sealed record AxNode(string Role, string Name, string Description, IReadOnlyDictionary<string, JsonElement> Properties, IReadOnlyList<string> Children, int Dom, bool Ignored)
    {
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

    // The accessibility node of the element the selector finds, in a tree read now, and that tree.
    private async Task<(Dictionary<string, AxNode> Tree, AxNode Node)> NodeAsync(string selector)
    {
        var cdp = _cdp ??= await Page.Context.NewCDPSessionAsync(Page);
        await cdp.SendAsync("DOM.getDocument");
        var eval = await cdp.SendAsync("Runtime.evaluate", new Dictionary<string, object> { ["expression"] = $"document.querySelector({JsonSerializer.Serialize(selector)})" });
        var objectId = eval!.Value.GetProperty("result").GetProperty("objectId").GetString()!;
        var described = await cdp.SendAsync("DOM.describeNode", new Dictionary<string, object> { ["objectId"] = objectId });
        var dom = described!.Value.GetProperty("node").GetProperty("backendNodeId").GetInt32();

        var result = await cdp.SendAsync("Accessibility.getFullAXTree");
        var tree = new Dictionary<string, AxNode>(StringComparer.Ordinal);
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

            string Text(string name) => node.TryGetProperty(name, out var p) && p.TryGetProperty("value", out var v) ? v.ToString() : "";

            tree[node.GetProperty("nodeId").GetString()!] = new AxNode(
                Text("role"), Text("name"), Text("description"), properties,
                node.TryGetProperty("childIds", out var children) ? [.. children.EnumerateArray().Select(c => c.GetString()!)] : [],
                node.TryGetProperty("backendDOMNodeId", out var id) ? id.GetInt32() : 0,
                node.TryGetProperty("ignored", out var ignored) && ignored.GetBoolean());
        }

        return (tree, tree.Values.Single(n => n.Dom == dom));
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

    // The page with an item marked in each list of the ones that can be used.
    private async Task OpenWithMarksAsync()
    {
        await OpenAsync(Route);
        foreach (var id in new[] { "tsl-th", "tsl-th-virtual" })
        {
            await Page.Locator($"#{id} [role=listbox]").Nth(0).Locator("[role=option]").Nth(1).ClickAsync();
            await Page.Locator($"#{id} [role=listbox]").Nth(1).Locator("[role=option]").Nth(2).ClickAsync();
            await Expect(Page.Locator($"#{id} [aria-selected=true]")).ToHaveCountAsync(2);
        }
    }

    [TestMethod]
    [DataRow("light")]
    [DataRow("dark")]
    [DataRow("fluent2-light")]
    [DataRow("fluent2-dark")]
    [DataRow("material-light")]
    [DataRow("material-dark")]
    [DataRow("cupertino-light")]
    [DataRow("cupertino-dark")]
    public async Task EveryTextOfATransferList_KeepsItsContrast_InEveryDesignSystemAndScheme(string theme)
    {
        await OpenWithMarksAsync();
        if (theme.EndsWith("dark", StringComparison.Ordinal))
        {
            await Page.EmulateMediaAsync(new() { ColorScheme = ColorScheme.Dark });
        }
        await Page.EvaluateAsync("theme => document.documentElement.setAttribute('bit-theme', theme)", theme);
        await NextFramesAsync();

        foreach (var id in Ids)
        {
            await AssertNoAxeViolationsAsync($"#{id}");
        }
    }

    [TestMethod]
    public async Task EachList_IsNamedByItsTitle_AndDescribedByItsCountAndWhatIsWrong()
    {
        RequireChromium();
        await OpenWithMarksAsync();

        var (tree, whole) = await NodeAsync("#tsl-th");
        Assert.AreEqual("group", whole.Role);
        // The label of a required one ends with a mark, as that of every input does.
        Assert.IsTrue(whole.Name.StartsWith("Report columns", StringComparison.Ordinal), whole.Name);

        var lists = Under(tree, whole, "listbox");
        CollectionAssert.AreEqual(new[] { "Available", "Chosen" }, lists.Select(l => l.Name).ToArray());
        CollectionAssert.AreEqual(new[] { "1 of 4 selected", "1 of 3 selected Choose at least five columns" }, lists.Select(l => l.Description).ToArray());
        CollectionAssert.AreEqual(new[] { false, true }, lists.Select(l => l.Is("invalid")).ToArray());
        CollectionAssert.AreEqual(new[] { false, true }, lists.Select(l => l.Is("required")).ToArray());
        Assert.IsTrue(lists.TrueForAll(l => l.Is("multiselectable")));

        var chosen = Under(tree, lists[1], "option");
        CollectionAssert.AreEqual(new[] { "Total With the tax", "Name", "City Where it is sent to" }, chosen.Select(o => o.Name).ToArray());
        CollectionAssert.AreEqual(new[] { false, false, true }, chosen.Select(o => o.Is("selected")).ToArray());
        CollectionAssert.AreEqual(new[] { true, false, false }, chosen.Select(o => o.Is("disabled")).ToArray());
    }

    [TestMethod]
    public async Task EveryControl_IsNamedByWhatItDoes()
    {
        RequireChromium();
        await OpenWithMarksAsync();

        var (tree, whole) = await NodeAsync("#tsl-th");
        CollectionAssert.AreEqual(
            new[]
            {
                "checkbox Select all in Available", "searchbox Search in Available",
                "button Move all to Chosen", "button Move to Chosen", "button Move to Available", "button Move all to Available",
                "checkbox Select all in Chosen", "searchbox Search in Chosen",
                "button Move to top", "button Move up", "button Move down", "button Move to bottom"
            },
            Under(tree, whole, "button", "checkbox", "searchbox").Select(c => $"{c.Role} {c.Name}").ToArray());
    }

    [TestMethod]
    public async Task AVirtualizedList_SaysWhichItemTheKeyboardIsOn_AndWhereItIs()
    {
        RequireChromium();
        await OpenAsync("/e2e/listbox-virtualize");

        await Page.Locator("#before-multi").FocusAsync();
        await Page.Keyboard.PressAsync("Tab");
        await Page.Keyboard.PressAsync("End");
        var last = Page.Locator("#lbx-v-multi [aria-posinset='10000']");
        await Expect(last).ToBeInViewportAsync();
        var id = await last.GetAttributeAsync("id");
        await Expect(Page.Locator("#lbx-v-multi [role=listbox]")).ToHaveAttributeAsync("aria-activedescendant", id!);

        var (tree, list) = await NodeAsync("#lbx-v-multi [role=listbox]");
        Assert.AreEqual("Items", list.Name);
        Assert.IsTrue(list.Is("focusable") && list.Is("focused"), "the list has the focus.");
        Assert.IsTrue(list.Properties.TryGetValue("activedescendant", out _), "the list names the item the keyboard is on.");

        // Only what is drawn is there, with nothing between the items but the room of the others, which says nothing.
        var options = Under(tree, list, "option");
        Assert.IsTrue(options.Count is > 5 and < 25);
        Assert.AreEqual("Item-10000", options[^1].Name);
        Assert.AreEqual(0, Under(tree, list, "listitem", "generic", "StaticText").Count(n => n.Role is "listitem"));
    }

    [TestMethod]
    public async Task AReadOnlyTransferList_SaysSo_AndADisabledOneToo()
    {
        RequireChromium();
        await OpenAsync(Route);

        var (tree, whole) = await NodeAsync("#tsl-th-readonly");
        Assert.AreEqual(0, Under(tree, whole, "button", "checkbox", "searchbox").Count, "there is nothing to use in it.");
        await Expect(Page.Locator("#tsl-th-readonly [role=listbox][aria-readonly=true]")).ToHaveCountAsync(2);

        (tree, whole) = await NodeAsync("#tsl-th-disabled");
        var parts = Under(tree, whole, "button", "checkbox", "listbox", "option");
        Assert.IsTrue(parts.Count > 0 && parts.TrueForAll(c => c.Is("disabled")), $"A part does not say it is disabled: {string.Join(", ", parts.Where(c => c.Is("disabled") is false).Select(c => $"{c.Role} {c.Name}"))}");
    }
}
