namespace Bit.BlazorUI.Tests.E2E.Surfaces;

/// <summary>
/// End-to-end tests of the stacking of BitPanel, BitDialog and BitModal beyond the plain opening of one from another
/// (/e2e/surface-stacking-cases): a surface nested in one that is covered, one taken out of the page or hidden while it is
/// open, two opened sooner than a round trip, a popup of a covered surface, and what else is stacked on their layers - a
/// contained panel, a full-screen editor.
/// </summary>
[TestClass]
[E2ERetry]
public class SurfaceStackingCasesE2ETests : E2ETestBase
{
    private const string PagePath = "/e2e/surface-stacking-cases";

    private const string OrderPart = "#order > .bit-pnl-cnt";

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
        await ArrivedAsync(surface);
    }

    private async Task ArrivedAsync(string surface)
    {
        await Expect(Page.Locator($"#{surface}")).Not.ToHaveAttributeAsync("inert", "");
        await Page.Locator($"#{surface}").EvaluateAsync("el => Promise.all(el.getAnimations({ subtree: true }).map(a => a.finished.catch(() => null)))");
    }

    // Presses a button that another surface may cover at its center, the way the keyboard would.
    private Task PressAsync(string selector) => Page.Locator(selector).EvaluateAsync("el => el.click()");

    private async Task ExpectOrderOnItsOwnLayerAsync()
    {
        await Expect(Page.Locator(OrderPart)).ToHaveCSSAsync("z-index", "1300");
        Assert.AreEqual("", await Page.Locator("#order").EvaluateAsync<string>("el => el.style.getPropertyValue('--bit-zin-modal')"));
    }

    // Holds every message the page and the circuit send each other back by the given time in each direction, in the order
    // they were sent. (WebAssembly has no circuit.) The delay is made in the page, since a socket routed through
    // Playwright gets its messages in no set order once they are held back.
    private Task DelayCircuitAsync(int milliseconds)
    {
        return Page.AddInitScriptAsync(
            $$"""
            (() => {
                const Native = window.WebSocket;
                window.WebSocket = class extends Native {
                    send(data) {
                        setTimeout(() => { if (this.readyState === Native.OPEN) super.send(data); }, {{milliseconds}});
                    }
                    set onmessage(handler) {
                        super.onmessage = e => setTimeout(() => handler.call(this, e), {{milliseconds}});
                    }
                    get onmessage() { return super.onmessage; }
                };
            })();
            """);
    }

    [TestMethod]
    public async Task DialogOfACoveredPanel_OpenedLast_IsOnTop()
    {
        await OpenAsync(PagePath);

        await OpenFromAsync("btn-order", "order");
        await OpenFromAsync("order-customer", "customer");
        await OpenFromAsync("customer-delete", "delete");

        await WaitOnTopAsync("#delete .bit-dlg-okb");
        await Page.Locator("#delete .bit-dlg-okb").ClickAsync();

        // And the panel that covered its host is back over it.
        await Expect(Page.Locator("#delete")).ToHaveCountAsync(0);
        await WaitOnTopAsync("#customer-delete");
    }

    [TestMethod]
    public async Task PanelsNestedInACoveredPanel_KeepTheirOrder()
    {
        await OpenAsync(PagePath);

        await OpenFromAsync("btn-order", "order");
        await OpenFromAsync("order-line", "line");
        await OpenFromAsync("line-product", "product");
        await OpenFromAsync("product-notes", "notes");

        await WaitOnTopAsync("#notes .bit-dlg-okb");
        await WaitOnTopAsync("#product-notes");
    }

    [TestMethod]
    public async Task DialogRemovedWhileOpen_GivesThePanelItsLayerBack()
    {
        await OpenAsync(PagePath);

        await OpenFromAsync("btn-order", "order");
        await OpenFromAsync("order-if", "if-dialog");
        await Page.Locator("#if-dialog .bit-dlg-okb").ClickAsync();

        await Expect(Page.Locator("#if-dialog")).ToHaveCountAsync(0);
        await ExpectOrderOnItsOwnLayerAsync();
    }

    [TestMethod]
    public async Task PanelWithNothingToTakeBack_GivesTheCoveredOneItsLayerBack()
    {
        await OpenAsync(PagePath);

        await OpenFromAsync("btn-order", "order");
        await OpenFromAsync("order-silent", "silent");
        await Expect(Page.Locator("#order")).ToHaveAttributeAsync("style", new System.Text.RegularExpressions.Regex("--bit-zin-modal"));
        await Page.Locator("#silent-close").ClickAsync();

        await ExpectOrderOnItsOwnLayerAsync();
    }

    [TestMethod]
    public async Task DialogOpenInAClosedPanel_CoversNothing()
    {
        await OpenAsync(PagePath);

        await OpenFromAsync("btn-order", "order");
        await OpenFromAsync("order-customer", "customer");
        await OpenFromAsync("customer-help", "help");
        await PressAsync("#customer-close");

        await ExpectOrderOnItsOwnLayerAsync();
    }

    [TestMethod]
    public async Task DropdownOfAPanelBesideAModelessDialog_OpensOverBoth()
    {
        await OpenAsync(PagePath);

        await OpenFromAsync("btn-order", "order");
        await OpenFromAsync("order-notes", "notes");
        await PressAsync("#order-fruit [role=combobox]");
        var option = await Page.GetByRole(AriaRole.Option, new() { Name = "Banana" }).EvaluateAsync<int>("el => parseInt(getComputedStyle(el.closest('[data-bit-callout-holder] > *')).zIndex)");
        var notes = await Page.Locator("#notes").EvaluateAsync<int>("el => parseInt(getComputedStyle(el).zIndex)");
        Assert.IsGreaterThan(notes, option);
        await Page.GetByRole(AriaRole.Option, new() { Name = "Banana" }).ClickAsync();

        await Expect(Page.Locator("#fruit-value")).ToHaveTextAsync("banana");
    }

    [TestMethod]
    public async Task DropdownOfANestedPanelBesideAModelessDialog_IsNotUnderItsHost()
    {
        await OpenAsync(PagePath);

        await OpenFromAsync("btn-order", "order");
        await OpenFromAsync("order-edit", "edit");
        await OpenFromAsync("edit-memo", "memo");
        await PressAsync("#edit-fruit [role=combobox]");
        await Page.GetByRole(AriaRole.Option, new() { Name = "Banana" }).ClickAsync();

        await Expect(Page.Locator("#fruit-value")).ToHaveTextAsync("banana");
    }

    [TestMethod]
    public async Task DialogOpenedFromAPopupOfAnother_CoversThePopup()
    {
        await OpenAsync(PagePath);

        await OpenFromAsync("btn-late", "late");
        await Page.Locator("#late-fruit [role=combobox]").ClickAsync();
        await WaitOnTopAsync("#late-new");
        await PressAsync("#late-new");
        await ArrivedAsync("new");

        await WaitOnTopAsync("#new .bit-dlg-okb");
        await Page.Locator("#new .bit-dlg-okb").ClickAsync();
        await Expect(Page.Locator("#new")).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task ContainedPanel_StaysUnderACoveredPanel()
    {
        await OpenAsync(PagePath);

        await OpenFromAsync("btn-docked", "docked");
        await OpenFromAsync("btn-order", "order");
        await OpenFromAsync("order-if", "if-dialog");

        // The covered panel is lowered by the time the dialog is on top of it.
        await WaitOnTopAsync("#if-dialog .bit-dlg-okb");
        var docked = await Page.Locator("#docked").EvaluateAsync<int>("el => parseInt(getComputedStyle(el).zIndex)");
        var order = await Page.Locator("#order > .bit-pnl-ovl").EvaluateAsync<int>("el => parseInt(getComputedStyle(el).zIndex)");
        Assert.IsGreaterThan(docked, order);
    }

    [TestMethod]
    public async Task PanelOverAFullScreenEditor_StaysOverItUnderADialog()
    {
        await OpenAsync(PagePath);

        await PressAsync("#btn-editor");
        await Expect(Page.Locator("#editor")).ToHaveAttributeAsync("data-bit-surface", "");
        await OpenFromAsync("editor-order", "order");
        await OpenFromAsync("order-if", "if-dialog");
        await WaitOnTopAsync("#if-dialog .bit-dlg-okb");

        var editor = await Page.Locator("#editor").EvaluateAsync<int>("el => parseInt(getComputedStyle(el).zIndex)");
        var order = await Page.Locator("#order > .bit-pnl-ovl").EvaluateAsync<int>("el => parseInt(getComputedStyle(el).zIndex)");
        Assert.IsGreaterThan(editor, order);
    }

    [TestMethod]
    public async Task PanelsOfAThemeProviderInAFlexBox_AreStackedAsOpened()
    {
        await OpenAsync(PagePath);

        await OpenFromAsync("btn-themed", "themed");
        Assert.AreEqual("contents", await Page.Locator("#themed").EvaluateAsync<string>("el => getComputedStyle(el.parentElement).display"));
        await OpenFromAsync("themed-next", "themed-next-panel");

        await WaitOnTopAsync("#themed-next-close");
    }

    [TestMethod]
    public async Task DialogOpenedWhileLayersTransition_IsOnTop()
    {
        await OpenAsync(PagePath);
        await Page.AddStyleTagAsync(new() { Content = "* { transition-duration: 0.01ms !important; }" });

        await OpenFromAsync("btn-late", "late");
        await OpenFromAsync("late-early", "early");

        await WaitOnTopAsync("#early .bit-dlg-okb");
    }

    [TestMethod]
    public async Task BaseLayerThatIsACalc_StillStacks()
    {
        await OpenAsync(PagePath);
        await Page.AddStyleTagAsync(new() { Content = ":root { --bit-zin-base: calc(900 + 100); }" });

        await OpenFromAsync("btn-order", "order");
        await OpenFromAsync("order-if", "if-dialog");

        await WaitOnTopAsync("#if-dialog .bit-dlg-okb");
    }

    [TestMethod]
    public async Task PanelThatLosesItsZIndexWhileOpen_IsCovered()
    {
        await OpenAsync(PagePath);

        await OpenFromAsync("btn-order", "order");
        await Page.Locator("#order-lift").ClickAsync();
        await Expect(Page.Locator(OrderPart)).ToHaveCSSAsync("z-index", "1311");
        await OpenFromAsync("order-notes", "notes");
        await PressAsync("#order-drop");

        await WaitOnTopAsync("#notes .bit-dlg-okb");
    }

    [TestMethod]
    public async Task PanelOpenedWithinTheRoundTripOfAModal_IsOnTop()
    {
        await DelayCircuitAsync(100);
        await OpenAsync(PagePath);

        await Page.Locator("#btn-together").ClickAsync();
        await ArrivedAsync("early-panel");

        await WaitOnTopAsync("#early-panel-close");
        // The openings are reported a round trip later, and moving the focus is the last step of each.
        await Expect(Page.Locator("#early-panel:focus-within, #modal:focus-within")).ToHaveCountAsync(1);
        await WaitOnTopAsync("#early-panel-close");
    }

    [TestMethod]
    public async Task DialogReopenedWithinARoundTrip_IsOnTopWithTheFocusAndTheEscape()
    {
        await DelayCircuitAsync(60);
        await OpenAsync(PagePath);

        await OpenFromAsync("btn-order", "order");
        await OpenFromAsync("order-step", "step-dialog");
        await Expect(Page.Locator("#step-dialog:focus-within")).ToHaveCountAsync(1);
        await Page.Locator("#step-next").ClickAsync();

        await Expect(Page.Locator("#step")).ToHaveTextAsync("2");
        await Expect(Page.Locator("#step-opened")).ToHaveTextAsync("2");
        await Expect(Page.Locator("#step-dialog:focus-within")).ToHaveCountAsync(1);
        await WaitOnTopAsync("#step-next");

        await Page.Keyboard.PressAsync("Escape");
        await Expect(Page.Locator("#step-dialog")).ToHaveCountAsync(0);
        await ExpectOrderOnItsOwnLayerAsync();
    }
}
