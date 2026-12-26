namespace Bit.BlazorUI.Tests.E2E.Surfaces;

/// <summary>
/// End-to-end tests of how BitPanel, BitDialog and BitModal are stacked over one another in a real browser
/// (/e2e/surface-stacking): whichever is opened last is on top wherever it is declared, what is opened from inside it (a
/// dropdown) is over it, the ones underneath take their own layer back once it closes, and a ZIndex of the app's stays.
/// </summary>
[TestClass]
[E2ERetry]
public class SurfaceStackingE2ETests : E2ETestBase
{
    private const string PagePath = "/e2e/surface-stacking";

    // What is on the screen at the center of the element is the element itself (or a part of it).
    private Task WaitOnTopAsync(string selector)
    {
        return Page.WaitForFunctionAsync(
            """
            selector => {
                const element = document.querySelector(selector);
                if (!element) return false;
                const rect = element.getBoundingClientRect();
                const hit = document.elementFromPoint(rect.left + rect.width / 2, rect.top + rect.height / 2);
                return !!hit && element.contains(hit);
            }
            """, selector, new() { Timeout = 5000 });
    }

    // Opens a surface from a button and waits for it to have arrived.
    private async Task OpenFromAsync(string button, string surface)
    {
        await WaitOnTopAsync($"#{button}");
        await Page.Locator($"#{button}").ClickAsync();
        await Expect(Page.Locator($"#{surface}")).Not.ToHaveAttributeAsync("inert", "");
        await Page.Locator($"#{surface}").EvaluateAsync("el => Promise.all(el.getAnimations({ subtree: true }).map(a => a.finished.catch(() => null)))");
    }

    [TestMethod]
    public async Task Dialog_OpenedFromAPanel_IsOnTopAndTakesTheClicks()
    {
        await OpenAsync(PagePath);

        await OpenFromAsync("btn-panel", "panel");
        await OpenFromAsync("panel-dialog", "dialog");

        await WaitOnTopAsync("#dialog .bit-dlg-okb");
        await Page.Locator("#dialog .bit-dlg-okb").ClickAsync();

        await Expect(Page.Locator("#dialog-result")).ToHaveTextAsync("ok");
        await Expect(Page.Locator("#panel-open")).ToHaveTextAsync("True");

        // The panel takes its own layer back once nothing covers it.
        await Expect(Page.Locator("#panel > .bit-pnl-cnt")).ToHaveCSSAsync("z-index", "1300");
    }

    [TestMethod]
    public async Task Modal_OpenedFromAPanel_IsOnTop()
    {
        await OpenAsync(PagePath);

        await OpenFromAsync("btn-panel", "panel");
        await OpenFromAsync("panel-modal", "modal");

        await WaitOnTopAsync("#modal-close");
        await Page.Locator("#modal-close").ClickAsync();

        await Expect(Page.Locator("#panel > .bit-pnl-cnt")).ToHaveCSSAsync("z-index", "1300");
        await WaitOnTopAsync("#panel-close");
    }

    [TestMethod]
    public async Task ServiceModal_ShownFromAPanel_IsOnTop()
    {
        await OpenAsync(PagePath);

        await OpenFromAsync("btn-panel", "panel");
        await Page.Locator("#panel-service").ClickAsync();

        await WaitOnTopAsync("#service-content");
    }

    [TestMethod]
    public async Task Dropdown_InADialogOpenedFromAPanel_OpensOverTheDialog()
    {
        await OpenAsync(PagePath);

        await OpenFromAsync("btn-panel", "panel");
        await OpenFromAsync("panel-dialog", "dialog");

        await Page.Locator("#fruit [role=combobox]").ClickAsync();
        var option = Page.GetByRole(AriaRole.Option, new() { Name = "Banana" });
        await option.ClickAsync();

        await Expect(Page.Locator("#dropdown-value")).ToHaveTextAsync("banana");
    }

    [TestMethod]
    public async Task Panel_OpenedFromADialog_IsOnTop()
    {
        await OpenAsync(PagePath);

        await OpenFromAsync("btn-dialog", "dialog");
        await OpenFromAsync("dialog-panel", "panel");

        await WaitOnTopAsync("#panel-close");
        await Page.Locator("#panel-close").ClickAsync();

        await WaitOnTopAsync("#dialog .bit-dlg-okb");
    }

    [TestMethod]
    public async Task EverySurface_InAChain_CoversTheOnesOpenedBeforeIt()
    {
        await OpenAsync(PagePath);

        // Panel, dialog, panel, and a dialog declared ahead of them all.
        await OpenFromAsync("btn-panel", "panel");
        await OpenFromAsync("panel-dialog", "dialog");
        await OpenFromAsync("dialog-sibling", "sibling");
        await OpenFromAsync("sibling-early", "early-dialog");

        // And back, one at a time.
        await WaitOnTopAsync("#early-dialog .bit-dlg-okb");
        await Page.Locator("#early-dialog .bit-dlg-okb").ClickAsync();
        await WaitOnTopAsync("#sibling-close");
        await Page.Locator("#sibling-close").ClickAsync();
        await WaitOnTopAsync("#dialog .bit-dlg-okb");
        await Page.Locator("#dialog .bit-dlg-okb").ClickAsync();
        await WaitOnTopAsync("#panel-close");
    }

    [TestMethod]
    public async Task Dialog_OpenedFromOneDeclaredAfterIt_IsOnTop()
    {
        await OpenAsync(PagePath);

        await OpenFromAsync("btn-dialog", "dialog");
        await OpenFromAsync("dialog-early", "early-dialog");

        await WaitOnTopAsync("#early-dialog .bit-dlg-okb");
    }

    [TestMethod]
    public async Task SiblingPanel_OpenedFromAPanel_CoversItWithItsOverlay()
    {
        await OpenAsync(PagePath);

        await OpenFromAsync("btn-panel", "panel");
        await OpenFromAsync("panel-sibling", "sibling");

        await Page.WaitForFunctionAsync(
            """
            () => {
                const layer = selector => parseInt(getComputedStyle(document.querySelector(selector)).zIndex);
                return layer('#sibling > .bit-pnl-ovl') > layer('#panel > .bit-pnl-cnt');
            }
            """, null, new() { Timeout = 5000 });
    }

    [TestMethod]
    public async Task Panel_RestyledUnderADialog_StaysUnderIt()
    {
        await OpenAsync(PagePath);

        await OpenFromAsync("btn-panel", "panel");
        await OpenFromAsync("panel-dialog", "dialog");

        await WaitOnTopAsync("#dialog-restyle");
        await Page.Locator("#dialog-restyle").ClickAsync();
        await Expect(Page.Locator("#panel")).ToHaveAttributeAsync("style", new System.Text.RegularExpressions.Regex("--e2e-restyled"));

        await WaitOnTopAsync("#dialog .bit-dlg-okb");
    }

    [TestMethod]
    public async Task Panel_WithAZIndex_KeepsIt()
    {
        await OpenAsync(PagePath);

        await OpenFromAsync("btn-fixed-panel", "fixed-panel");
        await Page.Locator("#fixed-dialog").ClickAsync();
        await Expect(Page.Locator("#dialog")).ToBeAttachedAsync();
        await Expect(Page.Locator("#dialog .bit-dlg-okb")).ToBeVisibleAsync();
        // The focus is the last step of the opening, so the surfaces have been stacked by now.
        await Expect(Page.Locator("#dialog:focus-within")).ToHaveCountAsync(1);

        await Expect(Page.Locator("#fixed-panel > .bit-pnl-cnt")).ToHaveCSSAsync("z-index", "1311");
        Assert.AreEqual("", await Page.Locator("#fixed-panel").EvaluateAsync<string>("el => el.style.getPropertyValue('--bit-zin-modal')"));
    }
}
