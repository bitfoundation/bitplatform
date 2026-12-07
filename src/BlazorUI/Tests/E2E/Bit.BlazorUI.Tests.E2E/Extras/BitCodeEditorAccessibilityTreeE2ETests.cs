using System.Text.Json;

namespace Bit.BlazorUI.Tests.E2E.Extras;

/// <summary>
/// The accessibility pass of BitCodeEditor (BL-50 §12). What a screen reader is told about it, read from Chromium's own
/// accessibility tree through the DevTools protocol: the text area as a named, described, multi-line text box (read-only
/// with no Tab hint when it cannot be edited), the gutter and the layer left out of the tree, the live region, the
/// diagnostic at the caret in the description, the open completions as a named list box the text box points at, and the
/// search panel as a named search of named controls. Then axe scans of the states the other suites do not scan: a large
/// file scrolled far down, and an editor with its own key bindings.
/// </summary>
/// <remarks>
/// The tree is closer to a screen reader than any rule engine, and still not one: how NVDA, JAWS, VoiceOver or TalkBack
/// phrase and time what they read is theirs, and only testing with them settles it.
/// </remarks>
[TestClass]
[E2ERetry]
public class BitCodeEditorAccessibilityTreeE2ETests : E2ETestBase
{
    private const string Route = "/e2e/code-editor";
    private const string TabHint = "Tab indents. Press Escape, then Tab, to move on.";

    private sealed record AxNode(string Id, string Role, string Name, string Description, IReadOnlyDictionary<string, JsonElement> Properties, IReadOnlyList<string> Children, int Dom, bool Ignored)
    {
        public bool Is(string property) => Properties.TryGetValue(property, out var value)
            && (value.ValueKind == JsonValueKind.True || (value.ValueKind == JsonValueKind.String && value.GetString() is "true"));

        public string? Value(string property) => Properties.TryGetValue(property, out var value) ? value.ToString() : null;
    }

    private ICDPSession? _cdp;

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
    public async Task TheTextArea_IsANamedDescribedMultiLineTextBox()
    {
        RequireChromium();
        await OpenAsync(Route);

        var (_, input) = await NodeAsync("#cde-basic .bit-cde-inp");
        Assert.AreEqual("textbox", input.Role);
        Assert.AreEqual("Code", input.Name);
        Assert.IsTrue(input.Is("multiline"), "The text box says it holds several lines.");
        Assert.IsFalse(input.Is("readonly"));
        StringAssert.Contains(input.Description, "C# code");
        StringAssert.Contains(input.Description, TabHint);
        Assert.AreEqual("list", input.Value("autocomplete"));
    }

    [TestMethod]
    public async Task AReadOnlyEditor_IsAReadOnlyTextBox_WithNoTabHint()
    {
        RequireChromium();
        await OpenAsync(Route);

        var (_, input) = await NodeAsync("#cde-readonly .bit-cde-inp");
        Assert.AreEqual("textbox", input.Role);
        Assert.IsTrue(input.Is("readonly"), "A read-only editor says so.");
        Assert.IsFalse(input.Description.Contains(TabHint), "Tab moves on in a read-only editor, so it is not described.");
        StringAssert.Contains(input.Description, "YAML code");
    }

    [TestMethod]
    public async Task TheGutterAndTheLayer_AreLeftOutOfTheTree_AndTheLiveRegionIsAStatus()
    {
        RequireChromium();
        await OpenAsync(Route);

        var (_, layer) = await NodeAsync("#cde-basic .bit-cde-lay");
        Assert.IsTrue(layer.Ignored, "The layer is the text area's text drawn again, which a screen reader reads once.");
        var (_, gutter) = await NodeAsync("#cde-basic .bit-cde-gut");
        Assert.IsTrue(gutter.Ignored, "The line numbers are not read.");

        var (_, live) = await NodeAsync("#cde-basic .bit-cde-ann");
        Assert.AreEqual("status", live.Role);
    }

    [TestMethod]
    public async Task TheDiagnosticAtTheCaret_IsInTheDescription()
    {
        RequireChromium();
        await OpenAsync(Route);

        // The error of line 2 starts at its ninth column, offset 19.
        await Page.Locator("#cde-dgn .bit-cde-inp").EvaluateAsync(@"t => {
            t.focus();
            t.setSelectionRange(19, 19);
            document.dispatchEvent(new Event('selectionchange'));
        }");
        await Expect(Page.Locator("#cde-dgn .bit-cde-dgd")).ToContainTextAsync("line 2");

        var (_, input) = await NodeAsync("#cde-dgn .bit-cde-inp");
        StringAssert.Contains(input.Description, "Error on line 2: The name 'c' does not exist (CS0103)");
        StringAssert.Contains(input.Description, "1 error");
        StringAssert.Contains(input.Description, "1 warning");
    }

    [TestMethod]
    public async Task TheOpenCompletions_AreANamedListBoxTheTextBoxPointsAt()
    {
        RequireChromium();
        await OpenAsync(Route);

        var input = Page.Locator("#cde-cmp .bit-cde-inp");
        await input.EvaluateAsync(@"t => {
            t.focus();
            t.setSelectionRange(t.value.length, t.value.length);
            document.dispatchEvent(new Event('selectionchange'));
        }");
        await Page.Keyboard.TypeAsync("mess");
        await Expect(Page.Locator("#cde-cmp .bit-cde-cmp")).ToBeVisibleAsync();

        var (_, textbox) = await NodeAsync("#cde-cmp .bit-cde-inp");
        // The list and its options are read from the one tree: node ids are not stable from one read to the next.
        var (tree, list) = await NodeAsync("#cde-cmp .bit-cde-cml");
        Assert.AreEqual("listbox", list.Role);
        Assert.AreEqual("Suggestions", list.Name);
        var options = Under(tree, list, "option");
        CollectionAssert.AreEqual(new[] { "message", "messageLength" }, options.Select(o => o.Name).ToArray());
        Assert.IsTrue(options[0].Is("selected"), "The active suggestion is the selected option.");

        // The focus stays in the text box, which names the active option.
        var active = await input.GetAttributeAsync("aria-activedescendant");
        Assert.AreEqual(await Page.Locator("#cde-cmp .bit-cde-cop").First.GetAttributeAsync("id"), active);
        Assert.IsNotNull(textbox.Value("activedescendant"), "The text box points at the active option.");
    }

    [TestMethod]
    public async Task TheSearchPanel_IsANamedSearchOfNamedControls()
    {
        RequireChromium();
        await OpenAsync(Route);

        await Page.Locator("#cde-srch .bit-cde-inp").FocusAsync();
        await Page.Keyboard.PressAsync($"{Mod}+h");
        await Page.Keyboard.TypeAsync("item");
        await Expect(Page.Locator("#cde-srch .bit-cde-scn")).ToHaveTextAsync("1 of 7");

        var (tree, panel) = await NodeAsync("#cde-srch .bit-cde-srp");
        Assert.AreEqual("search", panel.Role);
        Assert.AreEqual("Find and replace", panel.Name);
        CollectionAssert.AreEqual(new[] { "Find", "Replace" }, Under(tree, panel, "textbox").Select(t => t.Name).ToArray());

        var buttons = Under(tree, panel, "button");
        var names = buttons.Select(b => b.Name).ToArray();
        foreach (var name in new[] { "Toggle replace", "Match case", "Match whole word", "Use regular expression", "Previous match", "Next match", "Close", "Replace", "Replace all" })
        {
            CollectionAssert.Contains(names, name);
        }
        Assert.AreEqual("false", buttons.Single(b => b.Name == "Match case").Value("pressed"));
        Assert.IsTrue(buttons.Single(b => b.Name == "Toggle replace").Is("expanded"), "The replace row is shown.");
    }

    [TestMethod]
    public async Task Axe_ALargeFileScrolledFarDownHasNoWcagAOrAAViolation()
    {
        await OpenAsync("/e2e/code-editor-large");

        await Page.Locator("#cde-huge .bit-cde-inp").EvaluateAsync("t => { t.scrollTop = t.scrollHeight / 2; t.dispatchEvent(new Event('scroll')); }");
        await Expect(Page.Locator("#cde-huge .bit-cde-lno").First).Not.ToHaveTextAsync("1");
        await AssertNoAxeViolationsAsync("#hundred-thousand");
    }

    [TestMethod]
    public async Task Axe_AnEditorWithItsOwnKeyBindingsHasNoWcagAOrAAViolation()
    {
        await OpenAsync(Route);

        await AssertNoAxeViolationsAsync("#keys");
    }
}
