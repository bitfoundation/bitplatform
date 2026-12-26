using System.Text.Json;
using System.Text.RegularExpressions;

namespace Bit.BlazorUI.Tests.E2E.Extras;

/// <summary>
/// The accessibility pass of BitFileManager (BL-56 §11). axe scans a file manager with every part of it drawn - its tree, a
/// selected row, a cut one, the details pane, the search box, a search that found nothing, a folder that could not be read and
/// a delete that failed - in each packaged design system and both schemes, for the contrast of each text over its background
/// (<c>/e2e/filemanager-themes</c>); the sections of <c>/e2e/filemanager</c> are scanned by
/// <see cref="BitFileManagerE2ETests"/>. Then what a screen reader is told, read from Chromium's own accessibility tree
/// through the DevTools protocol: the root a named region; the toolbar and its buttons named; the search box a named searchbox;
/// the list a grid named by its folder, its headers and its rows' cells read in words, the selection said; the tree a tree of
/// treeitems with their levels and their expansion; the tiles a listbox of options named by their names and described by
/// their types and sizes; the handles named separators with their widths; the live region a status; and a search's results
/// saying where each is.
/// </summary>
/// <remarks>
/// The tree is closer to a screen reader than any rule engine, and still not one: how NVDA, JAWS, VoiceOver or TalkBack
/// phrase and time what they read is theirs, and only testing with them settles it.
/// </remarks>
[TestClass]
[E2ERetry]
public class BitFileManagerAccessibilityE2ETests : E2ETestBase
{
    private const string Route = "/e2e/filemanager";

    private sealed record AxNode(string Id, string Role, string Name, string Description, IReadOnlyDictionary<string, JsonElement> Properties, IReadOnlyList<string> Children, int Dom, bool Ignored)
    {
        public bool Is(string property) => Properties.TryGetValue(property, out var value)
            && (value.ValueKind == JsonValueKind.True || (value.ValueKind == JsonValueKind.String && value.GetString() is "true"));

        public string? Value(string property) => Properties.TryGetValue(property, out var value) ? value.ToString() : null;
    }

    private ICDPSession? _cdp;

    private ILocator Rows(string id) => Page.Locator($"#{id} .bit-flm-row");

    private ILocator Row(string id, string name) =>
        Rows(id).Filter(new() { Has = Page.Locator(".bit-flm-nam", new() { HasTextRegex = new Regex($"^{Regex.Escape(name)}$") }) });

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
    [DataRow("light")]
    [DataRow("dark")]
    [DataRow("fluent2-light")]
    [DataRow("fluent2-dark")]
    [DataRow("material-light")]
    [DataRow("material-dark")]
    [DataRow("cupertino-light")]
    [DataRow("cupertino-dark")]
    public async Task EveryTextOfAFileManager_KeepsItsContrast_InEveryDesignSystemAndScheme(string theme)
    {
        await OpenAsync("/e2e/filemanager-themes");
        if (theme.EndsWith("dark", StringComparison.Ordinal))
        {
            await Page.EmulateMediaAsync(new() { ColorScheme = ColorScheme.Dark });
        }
        await Page.EvaluateAsync("theme => document.documentElement.setAttribute('bit-theme', theme)", theme);

        // A row selected, another one cut, the tree's current folder and the details pane of the current item.
        await Expect(Row("flm-th", "readme.md")).ToBeVisibleAsync();
        await Row("flm-th", "budget.xlsx").ClickAsync();
        await Page.Keyboard.PressAsync("Control+X");
        await Row("flm-th", "readme.md").ClickAsync();
        await Expect(Row("flm-th", "budget.xlsx")).ToHaveClassAsync(new Regex("bit-flm-cut"));
        await Expect(Row("flm-th", "readme.md")).ToHaveAttributeAsync("aria-selected", "true");
        await Expect(Page.Locator("#flm-th .bit-flm-pnm")).ToHaveTextAsync("readme.md");

        // Nothing found, a folder that could not be read, and a delete that failed, with why.
        await Expect(Page.Locator("#flm-th-nor .bit-flm-nor")).ToBeVisibleAsync();
        await Expect(Page.Locator("#flm-th-err .bit-flm-erm")).ToBeVisibleAsync();
        await Row("flm-th-job", "kept.txt").ClickAsync();
        await Page.Keyboard.PressAsync("Delete");
        await Expect(Page.Locator("#flm-th-job .bit-flm-jfl")).ToContainTextAsync("permission");

        // The file managers alone: the test page around them has no dark theme.
        foreach (var id in new[] { "flm-th", "flm-th-nor", "flm-th-err", "flm-th-job" })
        {
            await AssertNoAxeViolationsAsync($"#{id}");
        }
    }

    [TestMethod]
    public async Task TheRootIsANamedRegion_ItsToolbarAndButtonsAreNamed_AndTheSearchBoxIsANamedSearchbox()
    {
        RequireChromium();
        await OpenAsync(Route);
        await Expect(Rows("flm-basic")).ToHaveCountAsync(4);

        var (tree, root) = await NodeAsync("#flm-basic");
        Assert.AreEqual("region", root.Role);
        Assert.AreEqual("File manager", root.Name);

        var (toolbarTree, toolbar) = await NodeAsync("#flm-basic [role=toolbar]");
        Assert.AreEqual("Folders", toolbar.Name);
        var buttons = Under(toolbarTree, toolbar, "button").Select(b => b.Name).ToList();
        CollectionAssert.IsSubsetOf(new[] { "Back", "Forward", "Up", "Refresh", "New folder", "Upload", "Cut", "Copy", "Paste", "Rename", "Delete", "Download", "Details", "Tiles", "Details pane" }, buttons);
        Assert.IsTrue(buttons.TrueForAll(b => b.Length > 0), "Every button of the toolbar is named.");

        var (_, search) = await NodeAsync("#flm-basic .bit-flm-sch input");
        Assert.AreEqual("searchbox", search.Role);
        Assert.AreEqual("Search Files", search.Name);

        var (_, path) = await NodeAsync("#flm-basic .bit-flm-adr nav, #flm-basic .bit-flm-adr [aria-label='Path']");
        Assert.AreEqual("Path", path.Name);

        Assert.IsNotNull(tree);
    }

    [TestMethod]
    public async Task TheListIsAGridNamedByItsFolder_ItsHeadersAndCellsReadInWords_AndTheSelectionSaid()
    {
        RequireChromium();
        await OpenAsync(Route);
        await Expect(Rows("flm-basic")).ToHaveCountAsync(4);
        await Row("flm-basic", "readme.md").ClickAsync();
        await Expect(Row("flm-basic", "readme.md")).ToHaveAttributeAsync("aria-selected", "true");

        var (tree, grid) = await NodeAsync("#flm-basic [role=grid]");
        Assert.AreEqual("grid", grid.Role);
        Assert.AreEqual("Files", grid.Name);
        Assert.IsTrue(grid.Is("multiselectable"), "The grid says more than one item can be selected.");
        await Expect(Page.Locator("#flm-basic [role=grid]")).ToHaveAttributeAsync("aria-rowcount", "5");

        var headers = Under(tree, grid, "columnheader").Select(h => h.Name).ToList();
        CollectionAssert.AreEqual(new[] { "Select all", "Name", "Date modified", "Type", "Size" }, headers);
        await Expect(Page.Locator("#flm-basic .bit-flm-hdr .bit-flm-cnm")).ToHaveAttributeAsync("aria-sort", "ascending");

        var (rowTree, row) = await NodeAsync("#flm-basic .bit-flm-row.bit-flm-sel");
        Assert.AreEqual("row", row.Role);
        Assert.IsTrue(row.Is("selected"), "The selected row says so.");
        var cells = Under(rowTree, row, "gridcell").Select(c => c.Name).ToList();
        Assert.AreEqual("", cells[0], "The checkbox is drawn for the pointer; the row's selection speaks for it.");
        StringAssert.StartsWith(cells[1], "readme.md");
        Assert.AreEqual("Text document", cells[3]);
        Assert.AreEqual("100 bytes", cells[4]);

        var (_, other) = await NodeAsync("#flm-basic .bit-flm-row:not(.bit-flm-sel)");
        Assert.IsFalse(other.Is("selected"), "A row not selected says so too.");
    }

    [TestMethod]
    public async Task TheTreeIsATreeOfTreeitems_SayingTheirLevelsAndWhetherTheyAreExpanded()
    {
        RequireChromium();
        await OpenAsync(Route);
        await Expect(Page.Locator("#flm-basic [role=treeitem]")).ToHaveCountAsync(3);

        var (tree, folders) = await NodeAsync("#flm-basic [role=tree]");
        Assert.AreEqual("Folder tree", folders.Name);

        var items = Under(tree, folders, "treeitem");
        CollectionAssert.AreEqual(new[] { "Files", "Documents", "Pictures" }, items.Select(i => i.Name).ToArray());
        Assert.AreEqual("1", items[0].Value("level"));
        Assert.IsTrue(items[0].Is("expanded"), "The root is expanded.");
        Assert.IsTrue(items[0].Is("selected"), "The folder shown is the tree's current one.");
        Assert.AreEqual("2", items[1].Value("level"));
        Assert.IsTrue(items[1].Properties.ContainsKey("expanded") && items[1].Is("expanded") is false, "A folder with folders in it says it is collapsed.");
        Assert.IsFalse(items[2].Properties.ContainsKey("expanded"), "A folder with none says nothing of it.");

        // Where each is among its siblings (the protocol hands these over as attributes alone).
        var documents = Page.Locator("#flm-basic [role=treeitem]").Nth(1);
        await Expect(documents).ToHaveAttributeAsync("aria-setsize", "2");
        await Expect(documents).ToHaveAttributeAsync("aria-posinset", "1");
    }

    [TestMethod]
    public async Task TheTilesAreAListboxOfOptions_NamedByTheirNames_AndDescribedByTheirTypesAndSizes()
    {
        RequireChromium();
        await OpenAsync(Route);
        await Expect(Page.Locator("#flm-views .bit-flm-til").First).ToBeVisibleAsync();

        var (tree, list) = await NodeAsync("#flm-views [role=listbox]");
        Assert.AreEqual("Media", list.Name);
        Assert.IsTrue(list.Is("multiselectable"));

        var options = Under(tree, list, "option");
        var photo = options.Single(o => o.Name == "photo.png");
        Assert.AreEqual("Image, 2 KB", photo.Description);
        var album = options.Single(o => o.Name == "Albums");
        Assert.AreEqual("Folder", album.Description);
    }

    [TestMethod]
    public async Task TheHandlesAreNamedSeparatorsWithTheirWidths_AndTheLiveRegionIsAStatus()
    {
        RequireChromium();
        await OpenAsync(Route);
        await Expect(Rows("flm-basic")).ToHaveCountAsync(4);

        var (_, handle) = await NodeAsync("#flm-basic .bit-flm-spl");
        Assert.AreEqual("separator", handle.Role);
        Assert.AreEqual("Resize the folder tree", handle.Name);
        Assert.AreEqual("128", handle.Value("valuemin"));
        Assert.AreEqual("480", handle.Value("valuemax"));
        // The protocol hands the width it is at over outside the properties: the attribute is read.
        await Expect(Page.Locator("#flm-basic .bit-flm-spl")).ToHaveAttributeAsync("aria-valuenow", "224");
        Assert.IsTrue(handle.Is("focusable"), "The keyboard reaches the handle.");

        var (_, live) = await NodeAsync("#flm-basic .bit-flm-liv");
        Assert.AreEqual("status", live.Role);

        // The check of a row is drawn for the pointer, out of the tree.
        var (_, check) = await NodeAsync("#flm-basic .bit-flm-row .bit-flm-chk");
        Assert.IsTrue(check.Ignored, "The row's checkbox is not read; aria-selected is.");
    }

    [TestMethod]
    public async Task ASearchsResultsSayWhereEachIs_AndTheLiveRegionHowManyWereFound()
    {
        RequireChromium();
        await OpenAsync(Route);
        await Expect(Rows("flm-search")).ToHaveCountAsync(4);

        await Page.Locator("#flm-search .bit-flm-sch input").FillAsync("report");
        await Expect(Rows("flm-search")).ToHaveCountAsync(3);
        await Expect(Page.Locator("#flm-search .bit-flm-liv")).ToHaveTextAsync("3 items found in Files");

        var (tree, grid) = await NodeAsync("#flm-search [role=grid]");
        var headers = Under(tree, grid, "columnheader").Select(h => h.Name).ToList();
        CollectionAssert.AreEqual(new[] { "Select all", "Name", "Location", "Date modified", "Type", "Size" }, headers);

        var (rowTree, row) = await NodeAsync("#flm-search .bit-flm-row[aria-rowindex='3']");
        var cells = Under(rowTree, row, "gridcell").Select(c => c.Name).ToList();
        StringAssert.StartsWith(cells[1], "report2.pdf");
        Assert.AreEqual("Files / Documents", cells[2]);
    }
}
