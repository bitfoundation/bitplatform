using System.Text.Json;
using System.Text.RegularExpressions;

namespace Bit.BlazorUI.Tests.E2E.Extras;

/// <summary>
/// The accessibility pass of BitDashboard (BL-54 PR 4). What a screen reader is told about a dashboard, read from Chromium's
/// own accessibility tree through the DevTools protocol: a still dashboard is a named list of widgets, each a heading of its
/// title over its content, with no sortable items and no actions; its edit toggle a button named by what it does, with no
/// pressed state its name already says; customized, each widget a sortable item described by the keyboard instructions,
/// its heading followed by its named hide and remove buttons, its content and its named resize handle, and the catalog's
/// button one that opens a dialog; a widget hidden said by the dashboard's polite live region, the focus on the next
/// widget's hide button; the catalog a modal dialog of two lists named by their headings, of named buttons, which says
/// what it did in a live region of its own; and an empty dashboard's message the one item of its list, its catalog saying
/// there is nothing to add. Then axe scans of the states the other suites do not scan, in every engine: a dashboard of one
/// column, customized, with a widget hidden; and an empty dashboard, still, customized and with its catalog open.
/// </summary>
/// <remarks>
/// The tree is closer to a screen reader than any rule engine, and still not one: how NVDA, JAWS, VoiceOver or TalkBack
/// phrase and time what they read is theirs, and only testing with them settles it.
/// </remarks>
[TestClass]
[E2ERetry]
[DoNotParallelize]
public class BitDashboardAccessibilityTreeE2ETests : BitSortableE2ETestBase
{
    private const string Url = "/e2e/dashboard";

    private sealed record AxNode(string Id, string Role, string Name, string Description, IReadOnlyDictionary<string, JsonElement> Properties, IReadOnlyList<string> Children, int Dom, bool Ignored)
    {
        public string? Value(string property) => Properties.TryGetValue(property, out var value) ? value.ToString() : null;

        public bool Is(string property) => Properties.TryGetValue(property, out var value)
            && (value.ValueKind == JsonValueKind.True || (value.ValueKind == JsonValueKind.String && value.GetString() is "true"));

        public override string ToString() => $"{Role} \"{Name}\"";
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

    private static string[] Names(IEnumerable<AxNode> nodes) => [.. nodes.Select(n => n.ToString())];

    private ILocator Widget(string title) => Page.Locator("#dsb-layout-list > [data-bit-srt-item]")
        .Filter(new() { Has = Page.Locator(".bit-dsb-ttl", new() { HasTextRegex = new Regex("^" + Regex.Escape(title) + "$") }) });

    private async Task CustomizeAsync(string dashboard = "dsb", int handles = 4)
    {
        await Page.Locator($"#{dashboard} .bit-dsb-edt").ClickAsync();
        await Expect(Page.Locator($"#{dashboard} .bit-dsb-ctb")).ToBeVisibleAsync();
        await Expect(Page.Locator($"#{dashboard} .bit-tly-rsz")).ToHaveCountAsync(handles);
        // The layout's sortable, enabled by that render, is set up on the page after it (see BitDashboardE2ETests).
        await WaitForQuietAsync();
    }

    [TestMethod]
    public async Task Still_TheWidgetsAreANamedListOfHeadings_AndTheToggleIsAButtonNamedByWhatItDoes()
    {
        RequireChromium();
        await OpenAsync(Url);

        var (tree, list) = await NodeOfAsync("#dsb-layout-list");
        Assert.AreEqual("list", list.Role);
        Assert.AreEqual("Widgets", list.Name);

        var items = Under(tree, list, "listitem");
        Assert.HasCount(4, items);
        foreach (var item in items)
        {
            // Nothing moves while it is still: no sortable items, nothing to tab through but the widgets' own controls.
            Assert.IsNull(item.Value("roledescription"), $"{item}: no sortable item while still.");
            Assert.IsFalse(item.Is("focusable"), $"{item}: not a stop of the tab order while still.");
        }
        // Each widget is its title, a heading of level 3, over its content: no action, no resize handle.
        CollectionAssert.AreEqual(
            new[] { "heading \"Revenue\"", "button \"Open w1\"", "heading \"Orders\"", "button \"Open w2\"", "heading \"Visitors\"", "button \"Open w3\"", "heading \"Tasks\"", "button \"Open w4\"" },
            Names(Under(tree, list, "heading", "button")));
        foreach (var heading in Under(tree, list, "heading")) Assert.AreEqual("3", heading.Value("level"), $"{heading}");

        // The toggle is named by what it does, and its name changing is what says its state: no aria-pressed beside it.
        var (_, toggle) = await NodeOfAsync("#dsb .bit-dsb-edt");
        Assert.AreEqual("button", toggle.Role);
        Assert.AreEqual("Customize", toggle.Name);
        Assert.IsNull(toggle.Value("pressed"), "The toggle has no pressed state.");
    }

    [TestMethod]
    public async Task Customizing_EachWidgetIsASortableItem_ItsHeadingFollowedByItsNamedActions()
    {
        RequireChromium();
        await OpenAsync(Url);
        await CustomizeAsync();

        var (_, toggle) = await NodeOfAsync("#dsb .bit-dsb-edt");
        Assert.AreEqual("Done", toggle.Name);
        Assert.IsNull(toggle.Value("pressed"), "The toggle has no pressed state.");

        var (_, catalog) = await NodeOfAsync("#dsb .bit-dsb-ctb");
        Assert.AreEqual("button", catalog.Role);
        Assert.AreEqual("Add widgets", catalog.Name);
        Assert.AreEqual("dialog", catalog.Value("hasPopup"));

        var (tree, list) = await NodeOfAsync("#dsb-layout-list");
        var items = Under(tree, list, "listitem");
        Assert.HasCount(4, items);
        foreach (var item in items)
        {
            Assert.AreEqual("sortable item", item.Value("roledescription"), $"{item}");
            StringAssert.StartsWith(item.Description, "To pick up the item, press Space or Enter.");
        }

        // A widget's heading first, then its actions, its content and its resize handle, each named for the widget.
        CollectionAssert.AreEqual(
            new[] { "heading \"Orders\"", "button \"Hide Orders\"", "button \"Remove Orders\"", "button \"Open w2\"", "button \"Resize Orders\"" },
            Names(Under(tree, items[1], "heading", "button")));

        var (_, resize) = await NodeAsync("document.querySelector('#dsb .bit-tly-rsz')");
        Assert.AreEqual("Use the arrow keys to change the size.", resize.Description);
    }

    [TestMethod]
    public async Task AWidgetHidden_IsSaidByAPoliteRegion_AndTheFocusIsOnTheNextWidgetsHideButton()
    {
        RequireChromium();
        await OpenAsync(Url);
        await CustomizeAsync();

        await Page.GetByRole(AriaRole.Button, new() { Name = "Hide Orders" }).FocusAsync();
        await Page.Keyboard.PressAsync("Enter");
        await Expect(Page.Locator("#dsb > .bit-dsb-liv")).ToContainTextAsync("Orders hidden.");

        var (tree, live) = await NodeOfAsync("#dsb > .bit-dsb-liv");
        Assert.AreEqual("polite", live.Value("live"));
        Assert.IsTrue(live.Is("atomic"), "What happened is read whole.");
        StringAssert.StartsWith(TextOf(tree, live), "Orders hidden.");

        // The focus is moved after the render that says so: the snapshot waits for it.
        await Expect(Page.GetByRole(AriaRole.Button, new() { Name = "Hide Visitors" })).ToBeFocusedAsync();
        var (_, focused) = await NodeAsync("document.activeElement");
        Assert.AreEqual("button", focused.Role);
        Assert.AreEqual("Hide Visitors", focused.Name);
        Assert.IsTrue(focused.Is("focused"));
    }

    [TestMethod]
    public async Task TheCatalog_IsAModalDialogOfTwoNamedLists_AndSaysWhatItDid()
    {
        RequireChromium();
        await OpenAsync(Url);
        await CustomizeAsync();
        await Page.GetByRole(AriaRole.Button, new() { Name = "Hide Orders" }).ClickAsync();
        await Expect(Page.Locator("#dsb-hidden")).ToHaveTextAsync("w2");

        await Page.Locator("#dsb .bit-dsb-ctb").ClickAsync();
        var catalog = Page.Locator("#dsb .bit-dsb-ctl");
        await Expect(catalog).ToBeVisibleAsync();

        var (tree, dialog) = await NodeAsync("document.querySelector('#dsb .bit-dsb-ctl').closest('[role=dialog]')");
        Assert.AreEqual("dialog", dialog.Role);
        Assert.AreEqual("Add widgets", dialog.Name);
        Assert.IsTrue(dialog.Is("modal"), "The catalog is a modal dialog.");

        // The hidden widgets, then the kinds, each a list named by the heading above it, of buttons named for their widget.
        var lists = Under(tree, dialog, "list");
        CollectionAssert.AreEqual(new[] { "list \"Hidden widgets\"", "list \"Widgets to add\"" }, Names(lists));
        CollectionAssert.AreEqual(new[] { "button \"Show Orders\"" }, Names(Under(tree, lists[0], "button")));
        CollectionAssert.AreEqual(
            new[] { "button \"Add Revenue\"", "button \"Add Orders\"", "button \"Add Visitors\"", "button \"Add Tasks\"" },
            Names(Under(tree, lists[1], "button")));

        // The catalog's own live region says what it did: the dashboard's is outside the modal dialog.
        await Page.GetByRole(AriaRole.Button, new() { Name = "Show Orders" }).ClickAsync();
        await Expect(catalog.Locator(".bit-dsb-liv")).ToContainTextAsync("Orders shown.");
        var (liveTree, live) = await NodeOfAsync("#dsb .bit-dsb-ctl > .bit-dsb-liv");
        Assert.AreEqual("polite", live.Value("live"));
        Assert.IsTrue(live.Is("atomic"));
        StringAssert.StartsWith(TextOf(liveTree, live), "Orders shown.");

        await Expect(catalog.GetByRole(AriaRole.Button, new() { Name = "Add Revenue" })).ToBeFocusedAsync();
        var (_, focused) = await NodeAsync("document.activeElement");
        Assert.AreEqual("Add Revenue", focused.Name);
        Assert.IsTrue(focused.Is("focused"));
    }

    [TestMethod]
    public async Task AnEmptyDashboard_SaysSo_AsTheOneItemOfItsList_AndItsCatalogThatThereIsNothingToAdd()
    {
        RequireChromium();
        await OpenAsync(Url);

        var (tree, list) = await NodeOfAsync("#dsb-empty-layout-list");
        Assert.AreEqual("list", list.Role);
        Assert.AreEqual("Widgets", list.Name);
        var items = Under(tree, list, "listitem");
        Assert.HasCount(1, items);
        Assert.AreEqual("No widgets yet", TextOf(tree, items[0]));

        await CustomizeAsync("dsb-empty", handles: 0);
        await Page.Locator("#dsb-empty .bit-dsb-ctb").ClickAsync();
        await Expect(Page.Locator("#dsb-empty .bit-dsb-cem")).ToBeVisibleAsync();

        var (catalogTree, dialog) = await NodeAsync("document.querySelector('#dsb-empty .bit-dsb-ctl').closest('[role=dialog]')");
        Assert.AreEqual("Add widgets", dialog.Name);
        Assert.IsEmpty(Under(catalogTree, dialog, "list"));
        StringAssert.Contains(TextOf(catalogTree, dialog), "There are no widgets to add.");
    }

    [TestMethod]
    public async Task Axe_ADashboardOfOneColumn_CustomizedWithAWidgetHidden_HasNoWcagAOrAAViolation()
    {
        await OpenAsync(Url);

        // Below 600px of its own width, one column: Revenue's two take the one.
        await Page.Locator("#dsb-pane").EvaluateAsync("pane => pane.style.width = '500px'");
        await Expect(Page.Locator("#dsb-layout-list")).ToHaveCSSAsync("grid-template-columns", new Regex(@"^\S+$"));
        await AssertNoAxeViolationsAsync("#dashboard");

        await CustomizeAsync();
        await Page.GetByRole(AriaRole.Button, new() { Name = "Hide Orders" }).FocusAsync();
        await Page.Keyboard.PressAsync("Enter");
        await Expect(Page.Locator("#dsb > .bit-dsb-liv")).ToContainTextAsync("Orders hidden.");
        await AssertNoAxeViolationsAsync("#dashboard");

        await Widget("Visitors").Locator(".bit-tly-rsz").FocusAsync();
        await Page.Keyboard.PressAsync("ArrowDown");
        await Expect(Page.Locator("#dsb .bit-tly-liv")).ToContainTextAsync("Visitors: 1 column by 3 rows.");
        await AssertNoAxeViolationsAsync("#dashboard");
    }

    [TestMethod]
    public async Task Axe_AnEmptyDashboard_StillCustomizedAndWithItsCatalogOpen_HasNoWcagAOrAAViolation()
    {
        await OpenAsync(Url);
        await AssertNoAxeViolationsAsync("#empty");

        await CustomizeAsync("dsb-empty", handles: 0);
        await AssertNoAxeViolationsAsync("#empty");

        await Page.Locator("#dsb-empty .bit-dsb-ctb").ClickAsync();
        await Expect(Page.Locator("#dsb-empty .bit-dsb-cem")).ToBeVisibleAsync();
        await AssertNoAxeViolationsAsync("#dsb-empty .bit-dsb-pnl");
    }
}