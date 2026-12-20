using System.Text.RegularExpressions;

namespace Bit.BlazorUI.Tests.E2E.Extras;

/// <summary>
/// BitDashboard (BL-54 PRs 1 to 3) on /e2e/dashboard, in every engine: a still dashboard whose widgets' own controls stay
/// live; the edit toggle switching customizing on; a widget dragged by its header with the mouse, and moved from the
/// keyboard, the widget not shown keeping its place in the app's list; a widget resized from the keyboard within its kind's
/// limits and said; the hide and remove buttons inside the header (which drags) pressed from the keyboard and the mouse,
/// the focus moving on to the next widget's; the catalog showing a hidden widget again and adding one; the widgets'
/// titles headings; the layout saved and restored, exported and imported; the columns following the width of the pane the
/// dashboard is in; and axe scans still, customizing, with a widget picked up and with the catalog open.
/// </summary>
/// <remarks>
/// The widgets are the list dsb-layout-list: Revenue (w1, 2 columns), Orders (w2), Visitors (w3, 2 rows), Tasks (w4, 2
/// columns and a row at most); "gone", of a kind the registry no longer has, is not shown and sits between w2 and w3.
/// </remarks>
[TestClass]
[E2ERetry]
[DoNotParallelize]
public class BitDashboardE2ETests : BitSortableE2ETestBase
{
    private const string Url = "/e2e/dashboard";

    private ILocator Widget(string title) => Page.Locator("#dsb-layout-list > [data-bit-srt-item]")
        .Filter(new() { Has = Page.Locator(".bit-dsb-ttl", new() { HasTextRegex = new Regex("^" + Regex.Escape(title) + "$") }) });

    private ILocator Header(string title) => Widget(title).Locator(".bit-tly-hdr");

    private ILocator Toggle => Page.Locator("#dsb .bit-dsb-edt");

    private ILocator Order => Page.Locator("#dsb-order");

    private ILocator Hidden => Page.Locator("#dsb-hidden");

    private ILocator Catalog => Page.Locator("#dsb .bit-dsb-ctl");

    private async Task CustomizeAsync()
    {
        await Toggle.ClickAsync();
        await Expect(Page.Locator("#dsb-editing")).ToHaveTextAsync("True");
        await Expect(Page.Locator("#dsb .bit-tly-rsz")).ToHaveCountAsync(4);
        // The layout's sortable, enabled by that render, is set up on the page after it: a key pressed in the same moment
        // (no person's hand is that fast) would reach a list not yet listening.
        await WaitForQuietAsync();
    }

    [TestMethod]
    public async Task Still_NothingMoves_AndTheWidgetsControlsStayLive()
    {
        await OpenAsync(Url);

        await Expect(Page.Locator("#dsb .bit-dsb-ttl")).ToHaveTextAsync(["Revenue", "Orders", "Visitors", "Tasks"]);
        await Expect(Page.Locator("#dsb h3.bit-dsb-ttl")).ToHaveCountAsync(4);
        await Expect(Page.Locator("#dsb .bit-tly-rsz")).ToHaveCountAsync(0);
        await Expect(Toggle).ToHaveTextAsync("Customize");

        await DragAsync((await BoxAsync(Header("Orders"))).Centre, (await BoxAsync(Header("Revenue"))).Centre);
        await Expect(Order).ToHaveTextAsync("w1,w2,gone,w3,w4");

        await Widget("Visitors").Locator(".widget-button").ClickAsync();
        await Expect(Page.Locator("#dsb-pressed")).ToHaveTextAsync("w3");
    }

    [TestMethod]
    public async Task Customizing_TheMouseMovesAWidgetByItsHeader_AroundTheOneNotShown()
    {
        await OpenAsync(Url);
        await CustomizeAsync();
        await Expect(Toggle).ToHaveTextAsync("Done");

        // Tasks onto Revenue: it takes the first place, and "gone" keeps its place after Orders.
        await DragAsync((await BoxAsync(Header("Tasks"))).Centre, (await BoxAsync(Header("Revenue"))).Centre);

        await Expect(Order).ToHaveTextAsync("w4,w1,w2,gone,w3");
        await Expect(Page.Locator("#dsb-change")).ToHaveTextAsync("w4 3>0 Mouse");
    }

    [TestMethod]
    public async Task Customizing_TheKeyboardMovesAWidget_AndResizesOneWithinItsLimits()
    {
        await OpenAsync(Url);
        await CustomizeAsync();

        await Widget("Revenue").FocusAsync();
        await PressKeyAsync(" ");
        await PressKeyAsync("ArrowRight");
        await PressKeyAsync(" ");
        // Revenue goes before Visitors, the widget shown after it: "gone" stays after Orders.
        await Expect(Order).ToHaveTextAsync("w2,gone,w1,w3,w4");
        await Expect(Page.Locator("#dsb-change")).ToHaveTextAsync("w1 0>1 Keyboard");

        // Tasks is two columns and a row at most.
        await Widget("Tasks").Locator(".bit-tly-rsz").FocusAsync();
        await Page.Keyboard.PressAsync("ArrowRight");
        await Expect(Page.Locator("#dsb-change")).ToHaveTextAsync("w4 2x1 Keyboard");
        await Page.Keyboard.PressAsync("ArrowRight");
        await Page.Keyboard.PressAsync("ArrowDown");
        await Expect(Page.Locator("#dsb .bit-tly-liv")).ToContainTextAsync("Tasks: 2 columns by 1 row.");
        await Expect(Page.Locator("#dsb-change")).ToHaveTextAsync("w4 2x1 Keyboard");
    }

    [TestMethod]
    public async Task Customizing_TheKeysOnTheHeadersButtons_HideAndRemove_AndTheFocusMovesOn()
    {
        await OpenAsync(Url);
        await CustomizeAsync();

        // Enter on a button inside the header, which drags: the button's, not a pick-up.
        await Page.GetByRole(AriaRole.Button, new() { Name = "Hide Orders" }).FocusAsync();
        await Page.Keyboard.PressAsync("Enter");
        await Expect(Hidden).ToHaveTextAsync("w2");
        await Expect(Order).ToHaveTextAsync("w1,w2,gone,w3,w4");
        await Expect(Page.Locator("#dsb .bit-dsb-ttl")).ToHaveTextAsync(["Revenue", "Visitors", "Tasks"]);
        await Expect(Page.Locator("#dsb > .bit-dsb-liv")).ToContainTextAsync("Orders hidden.");
        await Expect(Page.GetByRole(AriaRole.Button, new() { Name = "Hide Visitors" })).ToBeFocusedAsync();
        await Expect(Page.Locator("#dsb-change")).ToHaveTextAsync("");

        // Space on a remove button; Revenue's removal is canceled.
        await Page.GetByRole(AriaRole.Button, new() { Name = "Remove Visitors" }).FocusAsync();
        await Page.Keyboard.PressAsync(" ");
        await Expect(Order).ToHaveTextAsync("w1,w2,gone,w4");
        await Expect(Page.Locator("#dsb-change")).ToHaveTextAsync("removed w3");
        await Expect(Page.GetByRole(AriaRole.Button, new() { Name = "Hide Tasks" })).ToBeFocusedAsync();

        await Page.GetByRole(AriaRole.Button, new() { Name = "Remove Revenue" }).ClickAsync();
        await Expect(Page.Locator("#dsb-change")).ToHaveTextAsync("kept w1");
        await Expect(Order).ToHaveTextAsync("w1,w2,gone,w4");

        // The mouse: a click on a button inside the header hides, nothing is dragged.
        await Page.GetByRole(AriaRole.Button, new() { Name = "Hide Tasks" }).ClickAsync();
        await Expect(Hidden).ToHaveTextAsync("w2,w4");
        await Expect(Order).ToHaveTextAsync("w1,w2,gone,w4");
    }

    [TestMethod]
    public async Task TheCatalog_ShowsAHiddenWidgetAgain_AndAddsOne()
    {
        await OpenAsync(Url);
        await CustomizeAsync();
        await Page.GetByRole(AriaRole.Button, new() { Name = "Hide Orders" }).ClickAsync();
        await Expect(Hidden).ToHaveTextAsync("w2");

        var open = Page.Locator("#dsb .bit-dsb-ctb");
        await open.ClickAsync();
        var dialog = Page.Locator("#dsb").GetByRole(AriaRole.Dialog, new() { Name = "Add widgets" });
        await Expect(dialog).ToBeVisibleAsync();
        await Expect(Catalog.Locator(".bit-dsb-cnm")).ToHaveTextAsync(["Orders", "Revenue", "Orders", "Visitors", "Tasks"]);

        // Shown again where it was; the focus goes to the first kind's button, the show button being gone.
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Show Orders" }).ClickAsync();
        await Expect(Hidden).ToHaveTextAsync("");
        await Expect(Page.Locator("#dsb .bit-dsb-ttl")).ToHaveTextAsync(["Revenue", "Orders", "Visitors", "Tasks"]);
        await Expect(Catalog.Locator(".bit-dsb-liv")).ToContainTextAsync("Orders shown.");
        await Expect(dialog.GetByRole(AriaRole.Button, new() { Name = "Add Revenue" })).ToBeFocusedAsync();

        // Added at the end, from the keyboard.
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Add Tasks" }).FocusAsync();
        await Page.Keyboard.PressAsync("Enter");
        await Expect(Order).ToHaveTextAsync("w1,w2,gone,w3,w4,new-tasks");
        await Expect(Page.Locator("#dsb-change")).ToHaveTextAsync("added new-tasks");
        await Expect(Catalog.Locator(".bit-dsb-liv")).ToContainTextAsync("Tasks added.");

        // Escape closes it, and the focus goes back to its button.
        await Page.Keyboard.PressAsync("Escape");
        await Expect(dialog).ToBeHiddenAsync();
        await Expect(open).ToBeFocusedAsync();
        await Expect(Page.Locator("#dsb .bit-dsb-ttl")).ToHaveTextAsync(["Revenue", "Orders", "Visitors", "Tasks", "Tasks"]);
    }

    [TestMethod]
    public async Task TheLayout_IsSavedAndRestored_AndExportedAndImported()
    {
        await OpenAsync(Url);
        await Page.Locator("#dsb-save").ClickAsync();
        await Page.Locator("#dsb-export").ClickAsync();
        await Expect(Page.Locator("#dsb-json")).ToHaveValueAsync("""{"v":1,"widgets":[{"id":"w1","kind":"revenue"},{"id":"w2","kind":"orders"},{"id":"gone","kind":"weather"},{"id":"w3","kind":"visitors"},{"id":"w4","kind":"tasks"}]}""");

        await CustomizeAsync();
        // Hidden from the keyboard, and the page left to settle: the drag then starts on the list as the render that hid
        // Orders left it (in WebKit a drag begun on the heels of that render was lost).
        await Page.GetByRole(AriaRole.Button, new() { Name = "Hide Orders" }).FocusAsync();
        await Page.Keyboard.PressAsync("Enter");
        await Expect(Hidden).ToHaveTextAsync("w2");
        await WaitForQuietAsync();
        await DragAsync((await BoxAsync(Header("Tasks"))).Centre, (await BoxAsync(Header("Revenue"))).Centre);
        await Expect(Order).ToHaveTextAsync("w4,w1,w2,gone,w3");
        await Expect(Hidden).ToHaveTextAsync("w2");

        // Restored; "gone", of a kind the registry no longer has and no UnknownTemplate draws, is skipped as it is.
        await Page.Locator("#dsb-restore").ClickAsync();
        await Expect(Order).ToHaveTextAsync("w1,w2,w3,w4");
        await Expect(Hidden).ToHaveTextAsync("");
        await Expect(Page.Locator("#dsb .bit-dsb-ttl")).ToHaveTextAsync(["Revenue", "Orders", "Visitors", "Tasks"]);

        // Imported from JSON a person changed: Tasks first and hidden.
        await Page.Locator("#dsb-json").FillAsync("""{"v":1,"widgets":[{"id":"w4","kind":"tasks","hidden":true},{"id":"w3","kind":"visitors"},{"id":"w1","kind":"revenue"}]}""");
        await Page.Locator("#dsb-import").ClickAsync();
        await Expect(Order).ToHaveTextAsync("w4,w3,w1");
        await Expect(Hidden).ToHaveTextAsync("w4");
        await Expect(Page.Locator("#dsb .bit-dsb-ttl")).ToHaveTextAsync(["Visitors", "Revenue"]);
    }

    [TestMethod]
    public async Task TheColumns_FollowTheWidthOfThePaneTheDashboardIsIn()
    {
        await OpenAsync(Url);
        var revenue = Widget("Revenue");
        await Expect(revenue).ToHaveAttributeAsync("style", new Regex("grid-column:\\s*span 2"));

        // Below 600px of its own width one column, whatever the window's: Revenue spans it.
        await Page.Locator("#dsb-pane").EvaluateAsync("pane => pane.style.width = '500px'");
        await Expect(revenue).ToHaveAttributeAsync("style", new Regex("grid-column:\\s*span 1"));
        await Expect(Page.Locator("#dsb-layout-list")).ToHaveCSSAsync("grid-template-columns", new Regex(@"^\S+$"));

        // Below 900px two; wider, every column again.
        await Page.Locator("#dsb-pane").EvaluateAsync("pane => pane.style.width = '750px'");
        await Expect(revenue).ToHaveAttributeAsync("style", new Regex("grid-column:\\s*span 2"));
        await Expect(Page.Locator("#dsb-layout-list")).ToHaveCSSAsync("grid-template-columns", new Regex(@"^\S+ \S+$"));
        await Page.Locator("#dsb-pane").EvaluateAsync("pane => pane.style.width = '1000px'");
        await Expect(Page.Locator("#dsb-layout-list")).ToHaveCSSAsync("grid-template-columns", new Regex(@"^(\S+ ){3}\S+$"));
    }

    [TestMethod]
    public async Task Done_TheDashboardIsStillAgain()
    {
        await OpenAsync(Url);
        await CustomizeAsync();

        await Toggle.ClickAsync();

        await Expect(Page.Locator("#dsb-editing")).ToHaveTextAsync("False");
        await Expect(Page.Locator("#dsb .bit-tly-rsz")).ToHaveCountAsync(0);
        await Expect(Toggle).ToHaveTextAsync("Customize");
    }

    [TestMethod]
    public async Task Axe_ADashboard_StillCustomizingWithAWidgetPickedUpAndItsCatalog_HasNoWcagAOrAAViolation()
    {
        await OpenAsync(Url);

        await AssertNoAxeViolationsAsync("#dashboard");

        await CustomizeAsync();
        await AssertNoAxeViolationsAsync("#dashboard");

        await Widget("Orders").FocusAsync();
        await PressKeyAsync(" ");
        await AssertNoAxeViolationsAsync("#dashboard");
        await PressKeyAsync("Escape");

        await Page.Locator("#dsb .bit-dsb-ctb").ClickAsync();
        await Expect(Catalog).ToBeVisibleAsync();
        await AssertNoAxeViolationsAsync("#dsb .bit-dsb-pnl");
    }
}