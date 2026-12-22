using System.Text.Json;

namespace Bit.BlazorUI.Tests.E2E.Extras;

/// <summary>
/// The accessibility pass of BitDiffViewer (BL-55 §9). axe scans every section of <c>/e2e/diffviewer</c> - a highlighted
/// comparison, a long one, folded lines, the buttons of the changes, wrapped lines, the no-changes and empty states and one
/// read right to left - and a comparison with every part of it in each packaged design system and both schemes, for the
/// contrast of each text over its tint (<c>/e2e/diffviewer-themes</c>). Then what a screen reader is told, read from
/// Chromium's own accessibility tree through the DevTools protocol: the grid named, described, read-only and counting
/// every row; the rows of a change saying added and removed in words, the + and - left out; the buttons of the changes and
/// of the folds named; the scroll bars named horizontal scroll bars; the live region a status; and the counts of the
/// summary read in words.
/// </summary>
/// <remarks>
/// The tree is closer to a screen reader than any rule engine, and still not one: how NVDA, JAWS, VoiceOver or TalkBack
/// phrase and time what they read is theirs, and only testing with them settles it.
/// </remarks>
[TestClass]
[E2ERetry]
public class BitDiffViewerAccessibilityE2ETests : E2ETestBase
{
    private const string Route = "/e2e/diffviewer";

    private sealed record AxNode(string Id, string Role, string Name, string Description, IReadOnlyDictionary<string, JsonElement> Properties, IReadOnlyList<string> Children, int Dom, bool Ignored)
    {
        public bool Is(string property) => Properties.TryGetValue(property, out var value)
            && (value.ValueKind == JsonValueKind.True || (value.ValueKind == JsonValueKind.String && value.GetString() is "true"));

        public string? Value(string property) => Properties.TryGetValue(property, out var value) ? value.ToString() : null;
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
        var node = tree.Values.SingleOrDefault(n => n.Dom == dom);
        // An element the tree leaves out entirely (aria-hidden) has no node: it reads as an ignored one.
        return (tree, node ?? new AxNode("", "", "", "", new Dictionary<string, JsonElement>(), [], dom, true));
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
    [DataRow("code")]
    [DataRow("long")]
    [DataRow("fold")]
    [DataRow("actions")]
    [DataRow("wrap")]
    [DataRow("states")]
    [DataRow("rtl")]
    public async Task Axe_EverySectionHasNoWcagAOrAAViolation(string section)
    {
        await OpenAsync(Route);

        // The long comparison is made away from the render: its rows are drawn once it is done.
        if (section == "long")
        {
            await Expect(Page.Locator("#dfv-long [role=grid]")).ToHaveAttributeAsync("aria-rowcount", "10001");
        }

        await Expect(Page.Locator($"#{section} .bit-dfv").First).ToBeVisibleAsync();
        await AssertNoAxeViolationsAsync($"#{section}");
    }

    [TestMethod]
    public async Task Axe_ALongComparisonScrolledFarDown_AndMovedToAChange_HasNoWcagAOrAAViolation()
    {
        await OpenAsync(Route);
        await Expect(Page.Locator("#dfv-long [role=grid]")).ToHaveAttributeAsync("aria-rowcount", "10001");

        await Page.Locator("#dfv-long .bit-dfv-row[aria-rowindex='1']").FocusAsync();
        await Page.Keyboard.PressAsync("F7");
        await Page.Keyboard.PressAsync("F7");
        await Expect(Page.Locator("#dfv-long .bit-dfv-row[aria-rowindex='5000']")).ToBeFocusedAsync();
        await AssertNoAxeViolationsAsync("#long");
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
    public async Task EveryTextOfAComparison_KeepsItsContrast_InEveryDesignSystemAndScheme(string theme)
    {
        await OpenAsync("/e2e/diffviewer-themes");
        if (theme.EndsWith("dark", StringComparison.Ordinal))
        {
            await Page.EmulateMediaAsync(new() { ColorScheme = ColorScheme.Dark });
        }
        await Page.EvaluateAsync("theme => document.documentElement.setAttribute('bit-theme', theme)", theme);

        // Every part drawn: the fold, the buttons of a change, the note of the missing line break, the changed words.
        await Expect(Page.Locator("#dfv-sbs .bit-dfv-fal")).ToBeVisibleAsync();
        await Expect(Page.Locator("#dfv-sbs .bit-dfv-arv").First).ToBeVisibleAsync();
        await Expect(Page.Locator("#dfv-sbs .bit-dfv-eof")).ToBeVisibleAsync();
        await Expect(Page.Locator("#dfv-inl ins.bit-dfv-wrd").First).ToBeVisibleAsync();

        // The viewers alone: the test page around them has no dark theme.
        await AssertNoAxeViolationsAsync("#dfv-sbs");
        await AssertNoAxeViolationsAsync("#dfv-inl");
    }

    [TestMethod]
    public async Task TheGrid_IsANamedDescribedReadOnlyGrid_CountingEveryRow()
    {
        RequireChromium();
        await OpenAsync(Route);
        await Expect(Page.Locator("#dfv-long [role=grid]")).ToHaveAttributeAsync("aria-rowcount", "10001");

        var (tree, grid) = await NodeAsync("#dfv-long [role=grid]");
        Assert.AreEqual("grid", grid.Role);
        Assert.AreEqual("Comparison of original and modified", grid.Name);
        Assert.AreEqual("3 changes, 2 added, 2 removed. F7 and Shift+F7 go to the next and the previous change.", grid.Description);
        Assert.IsTrue(grid.Is("readonly"), "The grid says it cannot be edited.");

        // Only a window of the rows is in the tree; the grid counts them all and each says where it is among them (the
        // protocol hands neither count over, so the attributes are read).
        var rows = Under(tree, grid, "row");
        Assert.IsTrue(rows.Count is > 0 and < 120, $"{rows.Count} rows in the tree.");
        await Expect(Page.Locator("#dfv-long [role=row]").First).ToHaveAttributeAsync("aria-rowindex", "1");
        Assert.IsFalse(await Page.Locator("#dfv-long [role=row]").First.EvaluateAsync<bool>("e => e.hasAttribute('aria-setsize') || e.hasAttribute('aria-posinset')"),
                       "A grid's row says where it is by its aria-rowindex alone.");
    }

    [TestMethod]
    public async Task TheRowsOfAChange_SayAddedAndRemovedInWords_AndTheMarkersAreNotRead()
    {
        RequireChromium();
        await OpenAsync(Route);

        // Line 5 of each: the signature, changed.
        var (tree, row) = await NodeAsync("#dfv-code .bit-dfv-row[aria-rowindex='5']");
        var cells = Under(tree, row, "gridcell");
        Assert.HasCount(4, cells);
        Assert.AreEqual("removed 5", cells[0].Name);
        StringAssert.Contains(cells[1].Name, "public string Greet(string name)");
        Assert.AreEqual("added 5", cells[2].Name);
        StringAssert.Contains(cells[3].Name, "bool shout = false");

        var (_, marker) = await NodeAsync("#dfv-code .bit-dfv-row[aria-rowindex='5'] .bit-dfv-mrk");
        Assert.IsTrue(marker.Ignored, "The - is drawn for the eye; the word is what is read.");

        // An unchanged line is said once, before its original side.
        var (unchangedTree, unchanged) = await NodeAsync("#dfv-code .bit-dfv-row[aria-rowindex='3']");
        var unchangedCells = Under(unchangedTree, unchanged, "gridcell");
        Assert.AreEqual("unchanged 3", unchangedCells[0].Name);
        Assert.AreEqual("3", unchangedCells[2].Name);
    }

    [TestMethod]
    public async Task TheButtonsOfTheChangesAndOfTheFolds_AreNamed()
    {
        RequireChromium();
        await OpenAsync(Route);

        var (tree, row) = await NodeAsync("#dfv-act .bit-dfv-row[aria-rowindex='2']");
        CollectionAssert.AreEqual(new[] { "Take change 1 into the original", "Revert change 1" },
                                  Under(tree, row, "button").Select(b => b.Name).ToArray());

        var (foldTree, fold) = await NodeAsync("#dfv-fold .bit-dfv-row[aria-rowindex='9']");
        CollectionAssert.AreEqual(new[] { "Show 20 more lines down", "Show 20 more lines up", "Show the 93 unchanged lines" },
                                  Under(foldTree, fold, "button").Select(b => b.Name).ToArray());
    }

    [TestMethod]
    public async Task TheScrollBars_AreNamedHorizontalScrollBars_AndTheLiveRegionIsAStatus()
    {
        RequireChromium();
        await OpenAsync(Route);
        await Expect(Page.Locator("#dfv-long [role=grid]")).ToHaveAttributeAsync("aria-rowcount", "10001");

        var (_, bar) = await NodeAsync("#dfv-long .bit-dfv-hso");
        Assert.AreEqual("scrollbar", bar.Role);
        Assert.AreEqual("Scroll original sideways", bar.Name);
        Assert.AreEqual("horizontal", bar.Value("orientation"));
        Assert.AreEqual("0", bar.Value("valuemin"));
        Assert.AreEqual("100", bar.Value("valuemax"));
        Assert.IsTrue(bar.Is("focusable"), "The keyboard reaches the bar.");

        var (_, live) = await NodeAsync("#dfv-long .bit-dfv-liv");
        Assert.AreEqual("status", live.Role);

        // The + and - counts of the summary are drawn for the eye, and said in words.
        var (_, added) = await NodeAsync("#dfv-long .bit-dfv-sad");
        Assert.IsTrue(added.Ignored, "The +2 is not read.");
        var (summaryTree, summary) = await NodeAsync("#dfv-long .bit-dfv-sum");
        var words = string.Join(" ", Under(summaryTree, summary, "StaticText").Select(t => t.Name));
        StringAssert.Contains(words, "2 added, 2 removed");
    }
}
