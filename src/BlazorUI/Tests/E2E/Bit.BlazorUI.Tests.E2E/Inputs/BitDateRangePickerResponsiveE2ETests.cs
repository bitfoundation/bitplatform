namespace Bit.BlazorUI.Tests.E2E.Inputs;

/// <summary>
/// BitDateRangePicker on a phone (/e2e/date-range-picker/responsive, a 390x844 touch viewport): the Responsive callout
/// is a full-width panel slid in at the top, a range is picked from it by two taps and a swipe up dismisses it; a
/// picker that is not Responsive still opens against its field, with its month picker, its time picker and its extra
/// months folded away to fit the narrow viewport.
/// </summary>
[TestClass]
[E2ERetry]
public class BitDateRangePickerResponsiveE2ETests : BitDatePickersE2ETestBase
{
    private const string Route = "/e2e/date-range-picker/responsive";

    protected override BrowserNewContextOptions? ContextOptions => new()
    {
        ViewportSize = new() { Width = 390, Height = 844 },
        HasTouch = true,
        IsMobile = IsChromium
    };

    private ILocator Input(string rootId) => Page.Locator($"#{rootId} .bit-dtrp-inp");

    private async Task<string> TapOpenAsync(string rootId)
    {
        await NoCalloutOpenAsync();

        var pid = await PickerIdAsync(rootId);

        await Input(rootId).TapAsync();
        await Expect(Input(rootId)).ToHaveAttributeAsync("aria-expanded", "true");
        // Its opacity says nothing yet: it is 1 before the callout shows too, and the entry animation moves it after.
        await SettleAsync(Callout(pid));
        await Expect(Callout(pid)).ToHaveCSSAsync("opacity", "1");

        return pid;
    }

    [TestMethod]
    public async Task Responsive_TheCalloutIsAFullWidthPanelAtTheTopPickedByTaps()
    {
        await OpenAsync(Route);

        var pid = await TapOpenAsync("drp-resp");

        await Expect(Callout(pid)).ToHaveClassAsync(HasClass("bit-dtrp-res"));
        await Expect(Callout(pid)).ToHaveCSSAsync("transform", "matrix(1, 0, 0, 1, 0, 0)");
        await SettleAsync(Callout(pid));
        var box = await BoxAsync(Callout(pid));
        Assert.AreEqual(0, box.X, 1);
        Assert.AreEqual(0, box.Y, 1);
        Assert.AreEqual(390, box.Width, 1);

        var day = await BoxAsync(Day(pid, Today));
        Assert.IsTrue(day.Width > 36, $"A day of the panel is a touch-sized cell ({day.Width}px).");

        await Day(pid, 2024, 6, 10).TapAsync();
        await Day(pid, 2024, 6, 13).TapAsync();
        await Expect(Page.Locator("#resp-value")).ToHaveTextAsync("2024-06-10 00:00 / 2024-06-13 23:59");
        await Expect(Input("drp-resp")).ToHaveAttributeAsync("aria-expanded", "false");
        await Expect(Callout(pid)).ToHaveCSSAsync("opacity", "0");
    }

    [TestMethod]
    public async Task Responsive_AClosedPanel_IsOutOfTheAccessibilityTree()
    {
        await OpenAsync(Route);

        var pid = await PickerIdAsync("drp-resp");

        // A closed panel is laid out above the screen for the slide that brings it in, and it is out of reach of a
        // screen reader and of the keyboard there, not only out of sight.
        await Expect(Callout(pid)).ToBeHiddenAsync();
        await Expect(Day(pid, 2024, 6, 10)).ToBeHiddenAsync();

        await TapOpenAsync("drp-resp");
        await Expect(Day(pid, 2024, 6, 10)).ToBeVisibleAsync();

        await Day(pid, 2024, 6, 10).TapAsync();
        await Day(pid, 2024, 6, 13).TapAsync();

        await Expect(Input("drp-resp")).ToHaveAttributeAsync("aria-expanded", "false");
        await Expect(Callout(pid)).ToBeHiddenAsync();
        await Expect(Day(pid, 2024, 6, 10)).ToBeHiddenAsync();
    }

    [TestMethod]
    public async Task Responsive_AStandaloneCalendar_StaysInThePageRatherThanBecomingAPanel()
    {
        await OpenAsync(Route);

        var pid = await PickerIdAsync("drp-resp-sa");

        // Nothing ever opens a standalone calendar, so a panel's closed state would hide it for good.
        await Expect(Callout(pid)).Not.ToHaveClassAsync(HasClass("bit-dtrp-res"));
        await Expect(Callout(pid)).ToBeVisibleAsync();
        await Expect(Callout(pid)).ToHaveCSSAsync("opacity", "1");
        await Expect(Day(pid, 2024, 6, 10)).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task Responsive_ASwipeUpDismissesThePanel()
    {
        if (IsFirefox || IsWebKit) Assert.Inconclusive("Firefox and WebKit have no Touch constructor to build the swipe's touch events with.");

        await OpenAsync(Route);

        var pid = await TapOpenAsync("drp-resp");

        await Page.EvaluateAsync(@"id => {
            const callout = document.getElementById(id);
            const target = callout.querySelector('.bit-dtrp-grp');
            const touch = (y) => new Touch({ identifier: 1, target, clientX: 195, clientY: y, screenX: 195, screenY: y, pageX: 195, pageY: y });
            const fire = (type, y) => target.dispatchEvent(new TouchEvent(type, {
                bubbles: true, cancelable: true,
                touches: type === 'touchend' ? [] : [touch(y)],
                targetTouches: type === 'touchend' ? [] : [touch(y)],
                changedTouches: [touch(y)]
            }));
            fire('touchstart', 400);
            fire('touchmove', 390);
            fire('touchmove', 40);
            fire('touchend', 40);
        }", $"{pid}-callout");

        await Expect(Input("drp-resp")).ToHaveAttributeAsync("aria-expanded", "false");
        await Expect(Page.Locator("#resp-closes")).ToHaveTextAsync("1");
        await Expect(Callout(pid)).ToHaveCSSAsync("opacity", "0");
    }

    [TestMethod]
    public async Task Narrow_TheMonthPickerTimePickerAndExtraMonthsFoldAway()
    {
        await OpenAsync(Route);

        var pid = await TapOpenAsync("drp-narrow");
        await Expect(Callout(pid)).Not.ToHaveClassAsync(HasClass("bit-dtrp-res"));
        await Expect(Callout(pid).Locator(".bit-dtrp-mwp")).ToHaveCountAsync(0);
        var field = await BoxAsync(Page.Locator("#drp-narrow .bit-dtrp-wrp"));
        var callout = await BoxAsync(Callout(pid));
        Assert.IsTrue(Math.Abs(callout.Y - (field.Y + field.Height + 1)) <= 2, "Not Responsive, the callout still drops from its field.");
        Assert.IsTrue(callout.X >= 0 && callout.X + callout.Width <= 390 + 1, "The callout fits the screen.");

        var title = Callout(pid).Locator(".bit-dtrp-dwp .bit-dtrp-ptb");
        await title.TapAsync();
        await Expect(Callout(pid).Locator(".bit-dtrp-mwp")).ToBeVisibleAsync();
        await MonthCell(pid, 9).TapAsync();
        await Expect(title).ToHaveTextAsync("September 2024");
        await Page.WaitForFunctionAsync("sel => document.querySelector(sel)?.contains(document.activeElement)", $"#{pid}-callout");
        await Page.Keyboard.PressAsync("Escape");
        await Expect(Input("drp-narrow")).ToHaveAttributeAsync("aria-expanded", "false");

        var time = await TapOpenAsync("drp-narrow-time");
        await Expect(Callout(time).Locator(".bit-dtrp-twp")).ToHaveCountAsync(0);
        await Callout(time).Locator(".bit-dtrp-nbt[title='Show time picker']").TapAsync();
        await Expect(Callout(time).Locator(".bit-dtrp-twp")).ToBeVisibleAsync();

        // The clock button went away with the picker it headed; Escape is pressed once the focus has been handed on.
        await Page.WaitForFunctionAsync("sel => document.querySelector(sel)?.contains(document.activeElement)", $"#{time}-callout");
        await Page.Keyboard.PressAsync("Escape");

        var two = await TapOpenAsync("drp-narrow-two");
        await Expect(Callout(two).Locator(".bit-dtrp-dwp")).ToHaveCountAsync(1);
    }

    [TestMethod]
    public async Task Standalone_InAContainerTooNarrow_TheMonthPickerFoldsAndComesBackWithTheRoom()
    {
        await OpenAsync(Route);

        foreach (var rootId in new[] { "drp-sa-block", "drp-sa-fit" })
        {
            var pid = await PickerIdAsync(rootId);

            await Expect(Callout(pid).Locator(".bit-dtrp-mwp")).ToHaveCountAsync(0);

            var calendar = await BoxAsync(Callout(pid));
            Assert.IsTrue(calendar.X >= 0 && calendar.X + calendar.Width <= 390, $"#{rootId} runs out of the screen ({calendar.X} + {calendar.Width}px).");

            var title = Callout(pid).Locator(".bit-dtrp-dwp .bit-dtrp-ptb");
            await title.TapAsync();
            await MonthCell(pid, 9).TapAsync();
            await Expect(title).ToHaveTextAsync("September 2024");
        }

        // The phone is turned: the container of the second one shrinks to fit the picker, so its own width never says that
        // there is more room around it now.
        await Page.SetViewportSizeAsync(844, 390);

        foreach (var rootId in new[] { "drp-sa-block", "drp-sa-fit" })
        {
            var pid = await PickerIdAsync(rootId);

            await Expect(Callout(pid).Locator(".bit-dtrp-mwp")).ToBeVisibleAsync();

            // Measured at once: the page moves as the other pickers of it unfold.
            var apart = await Callout(pid).EvaluateAsync<double>(
                "el => el.querySelector('.bit-dtrp-mwp').getBoundingClientRect().y - el.querySelector('.bit-dtrp-dwp').getBoundingClientRect().y");
            Assert.AreEqual(0, apart, 1, "The month picker is not beside the days.");
        }

        await Page.SetViewportSizeAsync(390, 844);
        await Expect(Page.Locator(".bit-dtrp-mwp")).ToHaveCountAsync(0);

        // The one in a container of its own width goes by the container, on any screen.
        await Page.SetViewportSizeAsync(1200, 800);
        await Expect(Callout(await PickerIdAsync("drp-sa-fit")).Locator(".bit-dtrp-mwp")).ToBeVisibleAsync();
        await Expect(Callout(await PickerIdAsync("drp-sa-20rem")).Locator(".bit-dtrp-mwp")).ToHaveCountAsync(0);
    }
}
