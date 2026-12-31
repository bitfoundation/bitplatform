namespace Bit.BlazorUI.Tests.E2E.Extras;

/// <summary>
/// Drives BitNotificationCenter at /e2e/notification-center in a real browser: the bell counting the notifications of
/// the page's snack bar, the panel opened from the keyboard with the focus moved into it and checked by axe, Escape
/// handing the focus back to the bell, and Clear all.
/// </summary>
[TestClass]
[E2ERetry]
public class BitNotificationCenterE2ETests : E2ETestBase
{
    private const string Route = "/e2e/notification-center";

    private ILocator Bell => Page.Locator("#ntc .bit-drm-btn");

    private ILocator Panel => Page.Locator(".bit-ntc-cal");

    [TestMethod]
    public async Task Bell_CountsWhatIsUnread_AndOpeningItFromTheKeyboard_ReadsItWithTheFocusInThePanel()
    {
        await OpenAsync(Route);
        await Expect(Bell).ToHaveAttributeAsync("aria-label", "Notifications");

        await Page.Locator("#btn-info").ClickAsync();
        await Page.Locator("#btn-error").ClickAsync();

        await Expect(Bell.Locator(".bit-ntc-bdg")).ToHaveTextAsync("2");
        await Expect(Bell).ToHaveAttributeAsync("aria-label", "Notifications, 2 unread");

        await Bell.FocusAsync();
        await Page.Keyboard.PressAsync("Enter");

        await Expect(Panel).ToBeVisibleAsync();
        await Expect(Panel).ToHaveAttributeAsync("role", "dialog");
        await Expect(Bell).ToHaveAttributeAsync("aria-expanded", "true");
        // The first control of the panel takes the focus as it opens.
        await Expect(Panel.Locator(".bit-ntc-clr")).ToBeFocusedAsync();
        await Expect(Panel.Locator(".bit-ntc-itt")).ToHaveTextAsync(["Unread: Upload failed", "Unread: New comment"]);
        await Expect(Panel.Locator(".bit-ntc-itm.bit-ntc-new")).ToHaveCountAsync(2);
        await Expect(Panel.Locator("time.bit-ntc-tim")).ToHaveCountAsync(2);
        await Expect(Bell.Locator(".bit-ntc-bdg")).ToHaveCountAsync(0);
        await Expect(Bell).ToHaveAttributeAsync("aria-label", "Notifications");
        await AssertNoAxeViolationsAsync(".bit-ntc-cal");

        await Page.Keyboard.PressAsync("Escape");

        await Expect(Panel).Not.ToBeVisibleAsync();
        await Expect(Bell).ToBeFocusedAsync();
    }

    // A tall viewport has room for the whole panel, where only the list scrolls and the unread items it holds below its
    // fold must not stretch the callout; a short one is too short for the panel, the list at the full height it caps
    // itself to, so the panel is capped to the room under the bell and the list has to give up the rest - forced
    // colors included, where the callout draws a border around that cap, and a callout padding wider than the margin
    // the positioning code keeps from the edge of the screen.
    [TestMethod]
    [DataRow(900, false, 0)]
    [DataRow(420, false, 0)]
    [DataRow(420, true, 0)]
    [DataRow(420, false, 12)]
    [DataRow(420, true, 12)]
    public async Task ALongList_ScrollsInTheListAlone(int viewportHeight, bool forcedColors, int calloutPadding)
    {
        await Page.SetViewportSizeAsync(800, viewportHeight);
        if (forcedColors)
        {
            await Page.EmulateMediaAsync(new() { ForcedColors = ForcedColors.Active });
        }
        await OpenAsync(Route);
        if (calloutPadding > 0)
        {
            await Page.EvaluateAsync("p => document.documentElement.style.setProperty('--bit-DropMenu-callout-padding', p + 'px')", calloutPadding);
        }
        await Page.Locator("#btn-many").ClickAsync();
        await Expect(Bell.Locator(".bit-ntc-bdg")).ToHaveTextAsync("12");

        // From the keyboard: in a viewport this short the stack of snack bars covers the bell.
        await Bell.FocusAsync();
        await Page.Keyboard.PressAsync("Enter");
        await Expect(Panel).ToBeVisibleAsync();

        await Expect(Panel.Locator(".bit-ntc-itm")).ToHaveCountAsync(12);
        // The list is what scrolls, and the panel around it does not: one scrollbar, never two.
        await Page.WaitForFunctionAsync("() => { const l = document.querySelector('.bit-ntc-cal .bit-ntc-lst'); return l && l.scrollHeight > l.clientHeight; }");
        Assert.IsFalse(await Panel.EvaluateAsync<bool>("e => e.scrollHeight > e.clientHeight + 1"),
                       "The callout around the list scrolls as well.");
        Assert.IsFalse(await Panel.Locator(".bit-ntc-frm").EvaluateAsync<bool>("e => e.scrollHeight > e.clientHeight + 1"),
                       "The frame around the list scrolls as well.");

        // And the whole panel, the header and the end of the list included, is still on the screen.
        var box = await Panel.BoundingBoxAsync();
        Assert.IsNotNull(box);
        Assert.IsTrue(box.Y >= 0 && box.Y + box.Height <= viewportHeight, $"The panel runs from {box.Y} to {box.Y + box.Height}.");
        await Expect(Panel.Locator(".bit-ntc-clr")).ToBeInViewportAsync();
        // Kept on the screen by the room it was capped to, not by being slid back over the bell it hangs from.
        await Page.WaitForFunctionAsync("() => { const c = document.querySelector('.bit-ntc-cal').getBoundingClientRect(); const b = document.querySelector('#ntc .bit-drm-btn').getBoundingClientRect(); return c.top >= b.bottom - 1 || c.bottom <= b.top + 1; }",
                                        null, new() { Timeout = 5000 });
    }

    [TestMethod]
    public async Task ClearAll_FromTheKeyboard_KeepsTheFocusInThePanel()
    {
        await OpenAsync(Route);
        await Page.Locator("#btn-info").ClickAsync();
        await Expect(Bell.Locator(".bit-ntc-bdg")).ToHaveTextAsync("1");

        await Bell.FocusAsync();
        await Page.Keyboard.PressAsync("Enter");
        await Expect(Panel.Locator(".bit-ntc-clr")).ToBeFocusedAsync();

        await Page.Keyboard.PressAsync("Enter");

        // The button goes away with the notifications, so the focus goes on to what the panel says in their place.
        await Expect(Panel.Locator(".bit-ntc-emp")).ToBeFocusedAsync();

        await Page.Keyboard.PressAsync("Escape");

        await Expect(Panel).Not.ToBeVisibleAsync();
        await Expect(Bell).ToBeFocusedAsync();
    }

    [TestMethod]
    public async Task ClearAll_EmptiesTheList()
    {
        await OpenAsync(Route);
        await Page.Locator("#btn-info").ClickAsync();
        await Expect(Bell.Locator(".bit-ntc-bdg")).ToHaveTextAsync("1");

        await Bell.ClickAsync();
        await Panel.Locator(".bit-ntc-clr").ClickAsync();

        await Expect(Panel.Locator(".bit-ntc-emp")).ToHaveTextAsync("No items found");
        await Expect(Panel.Locator(".bit-ntc-itm")).ToHaveCountAsync(0);
        await Expect(Panel.Locator(".bit-ntc-clr")).ToHaveCountAsync(0);
    }
}
