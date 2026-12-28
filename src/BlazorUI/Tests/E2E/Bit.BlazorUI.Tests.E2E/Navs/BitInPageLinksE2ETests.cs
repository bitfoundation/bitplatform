using System.Text.RegularExpressions;

namespace Bit.BlazorUI.Tests.E2E.Navs;

/// <summary>
/// End-to-end tests of the links to a place in the page (/e2e/in-page-links, on a narrow screen), which Blazor follows
/// without raising a LocationChanged: a menu, an overflow menu and a drawer close and hand the focus back without
/// scrolling the page away from where the link led, a drawer whose items a template replaces closes on such a link and on
/// no other click, and BitNav marks the item clicked, and the one gone back to.
/// </summary>
[TestClass]
[E2ERetry]
public class BitInPageLinksE2ETests : E2ETestBase
{
    private const string PAGE = "/e2e/in-page-links";

    protected override BrowserNewContextOptions? ContextOptions => new() { ViewportSize = new() { Width = 500, Height = 700 } };

    // The page is given the time a focus handed back late would take to scroll it.
    private async Task ExpectAtAsync(string id)
    {
        await Expect(Page).ToHaveURLAsync(new Regex($"{Regex.Escape(PAGE)}#{id}$"));
        await Expect(Page.Locator($"#{id}")).ToBeInViewportAsync();
        await Page.WaitForTimeoutAsync(700);
        await Expect(Page.Locator($"#{id}")).ToBeInViewportAsync();
    }

    [TestMethod]
    public async Task Menu_AnInPageItem_StaysWhereItLed_WithTheFocusBackOnTheButton()
    {
        await OpenAsync(PAGE);

        await Page.Locator("#menu button").First.ClickAsync();
        await Page.Locator(".bit-mnb-itm").First.ClickAsync();

        await ExpectAtAsync("far");
        await Expect(Page.Locator("#menu button").First).ToBeFocusedAsync();
    }

    [TestMethod]
    public async Task Breadcrumb_AnInPageOverflowItem_StaysWhereItLed()
    {
        await OpenAsync(PAGE);

        await Page.Locator("#crumbs button").First.ClickAsync();
        await Page.Locator("a[href$='#far']").Filter(new() { Visible = true }).First.ClickAsync();

        await ExpectAtAsync("far");
    }

    [TestMethod]
    public async Task NavBarDrawer_AnInPageItem_ClosesIt_AndStaysWhereItLed()
    {
        await OpenAsync(PAGE);

        await Page.Locator("#bar .bit-nbr-tgl").ClickAsync();
        await Expect(Page.Locator("#bar")).ToHaveClassAsync(HasClass("bit-nbr-dop"));

        await Page.Locator("#bar .bit-nbr-itm").ClickAsync();

        await Expect(Page.Locator("#bar")).Not.ToHaveClassAsync(HasClass("bit-nbr-dop"));
        await ExpectAtAsync("far");
    }

    [TestMethod]
    public async Task NavBarDrawer_OfReplacedItems_ClosesOnTheInPageLinkAlone()
    {
        await OpenAsync(PAGE);

        await Page.Locator("#bar-replaced .bit-nbr-tgl").ClickAsync();
        await Expect(Page.Locator("#bar-replaced")).ToHaveClassAsync(HasClass("bit-nbr-dop"));

        await Page.Locator("#toggle-far").ClickAsync();
        await Expect(Page.Locator("#toggles")).ToHaveTextAsync("1");
        await Page.WaitForTimeoutAsync(300);
        await Expect(Page.Locator("#bar-replaced")).ToHaveClassAsync(HasClass("bit-nbr-dop"));

        await Page.Locator("#replaced-far").ClickAsync();

        await Expect(Page.Locator("#bar-replaced")).Not.ToHaveClassAsync(HasClass("bit-nbr-dop"));
        await ExpectAtAsync("far");
    }

    [TestMethod]
    public async Task Nav_AnInPageItem_IsTheCurrentOneOnceClicked_AndOnceGoneBackTo()
    {
        await OpenAsync(PAGE);

        var current = Page.Locator("#nav [aria-current]");

        await Expect(current).ToHaveTextAsync("Overview");

        await Page.Locator("#nav a[href$='#far']").ClickAsync();
        await Expect(current).ToHaveTextAsync("Far");
        await ExpectAtAsync("far");

        await Page.Locator("#nav a[href$='#farther']").ClickAsync();
        await Expect(current).ToHaveTextAsync("Farther");
        await ExpectAtAsync("farther");
        await Expect(Page.Locator("#selected")).ToHaveTextAsync("OverviewFarFarther");

        await Page.GoBackAsync();
        await Expect(current).ToHaveTextAsync("Far");
    }
}
