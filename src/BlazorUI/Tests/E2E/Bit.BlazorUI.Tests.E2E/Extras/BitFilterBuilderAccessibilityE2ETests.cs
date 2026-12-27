using System.Text.Json;
using System.Text.RegularExpressions;

namespace Bit.BlazorUI.Tests.E2E.Extras;

/// <summary>
/// The accessibility pass of BitFilterBuilder (BL-57 §10). axe scans a builder with every part of it drawn - presets, groups three
/// levels deep, an editor of every kind, the sentence under it and what is wrong with its parts - an empty one, a read-only one,
/// a disabled one and the panel of a grid's builder, in each packaged design system and both schemes, for the contrast of each
/// text over its background (<c>/e2e/filterbuilder-themes</c>); the sections of <c>/e2e/filterbuilder</c> are scanned by
/// <see cref="BitFilterBuilderE2ETests"/>. Then what a screen reader is told, read from Chromium's own accessibility tree
/// through the DevTools protocol: every group and condition a group named by what it matches and by its place, the whole
/// described by the sentence; every control named, in every editor; a problem said by the control it is about, or by the group;
/// what cannot be changed said to be read-only; and the changes said politely.
/// </summary>
/// <remarks>
/// The tree is closer to a screen reader than any rule engine, and still not one: how NVDA, JAWS, VoiceOver or TalkBack
/// phrase and time what they read is theirs, and only testing with them settles it.
/// </remarks>
[TestClass]
[E2ERetry]
public class BitFilterBuilderAccessibilityE2ETests : E2ETestBase
{
    private const string Route = "/e2e/filterbuilder";
    private const string ThemesRoute = "/e2e/filterbuilder-themes";

    // What a person acts on, by the roles of the parts of a builder.
    private static readonly string[] Controls = ["button", "combobox", "textbox", "spinbutton", "searchbox", "checkbox"];

    private sealed record AxNode(string Id, string Role, string Name, string Description, string Content, IReadOnlyDictionary<string, JsonElement> Properties, IReadOnlyList<string> Children, int Dom, bool Ignored)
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
        return (tree, node ?? new AxNode("", "", "", "", "", new Dictionary<string, JsonElement>(), [], dom, true));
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

            static string Text(JsonElement node, string name) => node.TryGetProperty(name, out var p) && p.TryGetProperty("value", out var v) ? v.ToString() : "";

            var id = node.GetProperty("nodeId").GetString()!;
            nodes[id] = new AxNode(
                id,
                Text(node, "role"),
                Text(node, "name"),
                Text(node, "description"),
                Text(node, "value"),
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

    // The themes page with what is wrong with its filter shown.
    private async Task OpenWithProblemsAsync()
    {
        await OpenAsync(ThemesRoute);
        await Page.Locator("#flb-th-validate").ClickAsync();
        await Expect(Page.Locator("#flb-th .bit-flb-iss")).ToHaveCountAsync(4);
        await Expect(Page.Locator("#flb-th .bit-flb-liv")).ToContainTextAsync("4 problems");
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
    public async Task EveryTextOfABuilder_KeepsItsContrast_InEveryDesignSystemAndScheme(string theme)
    {
        await OpenWithProblemsAsync();
        if (theme.EndsWith("dark", StringComparison.Ordinal))
        {
            await Page.EmulateMediaAsync(new() { ColorScheme = ColorScheme.Dark });
        }
        await Page.EvaluateAsync("theme => document.documentElement.setAttribute('bit-theme', theme)", theme);

        // The builders alone: the plain controls of the test page around them have no dark theme.
        foreach (var id in new[] { "flb-th", "flb-th-empty", "flb-th-readonly", "flb-th-disabled", "flb-th-grid" })
        {
            await AssertNoAxeViolationsAsync($"#{id}");
        }

        // The panel of the grid's builder is a dialog at the end of the page, over the rest of it.
        await Page.Locator("#flb-th-grid").GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Filter builder") }).ClickAsync();
        await Expect(Page.Locator(".flb-th-panel .bit-flb-cnd")).ToHaveCountAsync(2);
        await AssertNoAxeViolationsAsync(".flb-th-panel");
    }

    [TestMethod]
    public async Task EveryGroupAndCondition_IsAGroupNamedByWhatItMatchesAndItsPlace_AndTheSentenceDescribesTheWhole()
    {
        RequireChromium();
        await OpenAsync(Route);
        await Expect(Page.Locator("#flb .bit-flb-cnd")).ToHaveCountAsync(3);

        var (tree, whole) = await NodeAsync("#flb .bit-flb-otm");
        Assert.AreEqual("group", whole.Role);
        Assert.AreEqual("All of the following conditions", whole.Name);
        Assert.AreEqual(await Page.Locator("#flb-said").TextContentAsync(), whole.Description);

        CollectionAssert.AreEqual(
            new[] { "Condition 1 of 2", "Condition 2 of 2", "Group at level 2: Any of the following conditions", "Condition 1 of 1" },
            Under(tree, whole, "group").Select(g => g.Name).ToArray());
    }

    [TestMethod]
    public async Task EveryControl_IsNamed_AndSaysWhatItHolds()
    {
        RequireChromium();
        await OpenAsync(ThemesRoute);
        await Expect(Page.Locator("#flb-th .bit-flb-cnd")).ToHaveCountAsync(11);

        var (tree, whole) = await NodeAsync("#flb-th .bit-flb-otm");
        var controls = Under(tree, whole, Controls);
        Assert.IsTrue(controls.TrueForAll(c => c.Name.Length > 0), $"A control has no name: {string.Join(", ", controls.Where(c => c.Name.Length == 0).Select(c => c.Role))}");

        // The controls of each condition of the outermost group, in the order Tab goes through them.
        var conditions = Under(tree, whole, "group").Where(g => g.Name.EndsWith(" of 5", StringComparison.Ordinal)).ToList();
        string[] Read(int index) => [.. Under(tree, conditions[index], Controls).Select(c => $"{c.Role} {c.Name}{(c.Content.Length > 0 ? $" = {c.Content}" : "")}")];
        CollectionAssert.AreEqual(new[] { "combobox Field = Name", "combobox Operator = is any of", "button Remove Desk", "button Remove Stool", "textbox Value", "button Remove condition" }, Read(0));
        CollectionAssert.AreEqual(new[] { "combobox Field = Quantity", "combobox Operator = is between", "spinbutton From = 1", "spinbutton To = 20", "button Remove condition" }, Read(1));
        CollectionAssert.AreEqual(new[] { "combobox Field = Created", "combobox Operator = is after", "combobox Value = 1/15/2026", "button Remove condition" }, Read(2));
        CollectionAssert.AreEqual(new[] { "combobox Field = Placed", "combobox Operator = is before", "combobox Value = 2/3/2026", "combobox Value, time = 10:30", "button Clear the selected time", "button Remove condition" }, Read(3));

        // The header of a group: how it matches, and what is done to it. The words around the picker are for the eye.
        var (_, header) = await NodeAsync("#flb-th .bit-flb-nst .bit-flb-lgc > span");
        Assert.IsTrue(header.Ignored, "The words around the picker are not read: the group is named by the whole sentence.");
        var (nestedTree, nested) = await NodeAsync("#flb-th .bit-flb-nst");
        CollectionAssert.AreEqual(new[] { "Match", "Add condition", "Add group", "Remove group" }, Under(nestedTree, nested, Controls).Take(4).Select(c => c.Name).ToArray());
    }

    [TestMethod]
    public async Task AProblem_IsSaidByTheControlItIsAbout_OrByTheGroup_AndHowManyByTheLiveRegion()
    {
        RequireChromium();
        await OpenWithProblemsAsync();

        var (tree, whole) = await NodeAsync("#flb-th .bit-flb-otm");
        CollectionAssert.AreEqual(
            new[] { "textbox Value: Enter a value.", "combobox Field: Choose a field.", "textbox Value: Add at least one value." },
            Under(tree, whole, Controls).Where(c => c.Is("invalid")).Select(c => $"{c.Role} {c.Name}: {c.Description}").ToArray());

        // A group with nothing in it has no control to say so.
        var empty = Under(tree, whole, "group").Last();
        Assert.AreEqual("Group at level 3: All of the following conditions", empty.Name);
        Assert.AreEqual("Add a condition to this group, or remove it.", empty.Description);

        var live = Page.Locator("#flb-th .bit-flb-liv");
        await Expect(live).ToHaveAttributeAsync("aria-live", "polite");
        await Expect(live).ToHaveAttributeAsync("aria-atomic", "true");
    }

    [TestMethod]
    public async Task AReadOnlyBuilder_SaysSo_AndADisabledOneToo()
    {
        RequireChromium();
        await OpenAsync(ThemesRoute);

        var (tree, whole) = await NodeAsync("#flb-th-readonly .bit-flb-otm");
        var controls = Under(tree, whole, Controls);
        CollectionAssert.AreEqual(new[] { "Match", "Field", "Operator", "Value", "Match", "Field", "Operator", "Value" }, controls.Select(c => c.Name).ToArray());
        // Read from the elements: the protocol reports the state of a text box alone, not of a combobox or a spin button.
        var editable = await Page.Locator("#flb-th-readonly").EvaluateAsync<int>(
            "e => [...e.querySelectorAll('[role=combobox], input')].filter(c => c.getAttribute('aria-readonly') !== 'true' && !c.readOnly).length");
        Assert.AreEqual(0, editable, "A control does not say it is read-only.");

        (tree, whole) = await NodeAsync("#flb-th-disabled .bit-flb-otm");
        controls = Under(tree, whole, Controls);
        Assert.IsTrue(controls.TrueForAll(c => c.Is("disabled")), $"A control does not say it is disabled: {string.Join(", ", controls.Where(c => c.Is("disabled") is false).Select(c => $"{c.Role} {c.Name}"))}");
    }

    [TestMethod]
    public async Task ForcedColors_TheGroupsKeepTheirBorders_AndAProblemItsText()
    {
        if (IsWebKit) Assert.Inconclusive("WebKit has no forced colors.");

        await OpenWithProblemsAsync();
        await Page.EmulateMediaAsync(new() { ForcedColors = ForcedColors.Active });

        // CanvasText as the browser has it, read off an element of its own.
        var canvasText = await Page.EvaluateAsync<string>("() => { const e = document.body.appendChild(document.createElement('i')); e.style.color = 'CanvasText'; const c = getComputedStyle(e).color; e.remove(); return c; }");
        foreach (var group in new[] { "#flb-th .bit-flb-otm", "#flb-th .bit-flb-nst" })
        {
            foreach (var side in new[] { "top", "right", "bottom", "left" })
            {
                Assert.AreEqual(canvasText, await ComputedStyleAsync(group, $"border-{side}-color"), $"{group}, {side}");
                Assert.AreEqual("solid", await ComputedStyleAsync(group, $"border-{side}-style"), $"{group}, {side}");
            }
        }

        // The line at the start of a nested group is still told from the rest of its border.
        Assert.AreNotEqual(await ComputedStyleAsync("#flb-th .bit-flb-nst", "border-right-width"), await ComputedStyleAsync("#flb-th .bit-flb-nst", "border-left-width"));
        Assert.AreEqual(canvasText, await ComputedStyleAsync("#flb-th .bit-flb-iss", "color"));
    }
}
