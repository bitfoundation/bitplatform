using System.Text.RegularExpressions;

namespace Bit.BlazorUI.Tests.E2E.Extras;

/// <summary>
/// BitDashboard (BL-54 PR 1) on /e2e/dashboard, in every engine: a still dashboard whose widgets' own controls stay live;
/// the edit toggle switching customizing on; a widget dragged by its header with the mouse, and moved from the keyboard,
/// the widget not shown keeping its place in the app's list; a widget resized from the keyboard within its kind's limits
/// and said; the widgets' titles headings; and axe scans still, customizing, and with a widget picked up.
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
    public async Task Axe_ADashboard_StillCustomizingAndWithAWidgetPickedUp_HasNoWcagAOrAAViolation()
    {
        await OpenAsync(Url);

        await AssertNoAxeViolationsAsync("#dashboard");

        await CustomizeAsync();
        await AssertNoAxeViolationsAsync("#dashboard");

        await Widget("Orders").FocusAsync();
        await PressKeyAsync(" ");
        await AssertNoAxeViolationsAsync("#dashboard");
        await PressKeyAsync("Escape");
    }
}