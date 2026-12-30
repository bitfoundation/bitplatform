namespace Bit.BlazorUI.Tests.E2E.Inputs;

/// <summary>
/// A Standalone BitDatePicker in containers of any width (/e2e/date-picker/standalone-width): its panes stand side by side
/// wherever they fit, whatever makes them wider, and fold into overlays wherever they do not.
/// </summary>
[TestClass]
[E2ERetry]
public class BitDatePickerStandaloneWidthE2ETests : BitDatePickersE2ETestBase
{
    private const string Route = "/e2e/date-picker/standalone-width";

    protected override BrowserNewContextOptions? ContextOptions => new() { ViewportSize = new() { Width = 1300, Height = 900 } };

    // On screen, since WebKit reports the resize of what is off it only once something on the page is painted again.
    private async Task ResizeAsync(string box, double width)
    {
        var container = Page.Locator($"#box-{box}");

        await container.ScrollIntoViewIfNeededAsync();
        await container.EvaluateAsync("(box, width) => box.style.width = width + 'px'", width);
    }

    // The width of the picker with its panes side by side, which it has in the 900px every container starts with.
    private async Task<double> PanesWidthAsync(string pid, string sidePane)
    {
        await Expect(Callout(pid).Locator(sidePane)).ToHaveCountAsync(1);

        return await Callout(pid).EvaluateAsync<double>("callout => callout.getBoundingClientRect().width");
    }

    private async Task AssertBesideTheDaysAsync(string pid, string sidePane)
    {
        await Expect(Callout(pid).Locator(sidePane)).ToHaveCountAsync(1);

        var days = await BoxAsync(Callout(pid).Locator(".bit-dtp-dwp").Last);
        var side = await BoxAsync(Callout(pid).Locator(sidePane));

        Assert.AreEqual(days.Y, side.Y, 1, "The pane is not on the line of the days.");
        Assert.IsTrue(side.X >= days.X + days.Width - 1, "The pane is not beside the days.");
    }

    [TestMethod]
    [DataRow("plain", ".bit-dtp-mwp")]
    [DataRow("weeks", ".bit-dtp-mwp")]
    [DataRow("size", ".bit-dtp-mwp")]
    [DataRow("time", ".bit-dtp-twp")]
    [DataRow("two", ".bit-dtp-mwp")]
    [DataRow("fit", ".bit-dtp-mwp")]
    public async Task ThePanesStandSideBySideDownToTheWidthTheyNeedAndFoldBelowIt(string box, string sidePane)
    {
        await OpenAsync(Route);

        var pid = await PickerIdAsync($"dp-w-{box}");
        var needed = await PanesWidthAsync(pid, sidePane);
        await AssertBesideTheDaysAsync(pid, sidePane);

        // The room is checked in the frame after the one the resize is laid out in, and the panes fold only once .NET has
        // answered what the check reports.
        await ResizeAsync(box, needed + 2);
        await NextFramesAsync();
        await PingAsync();
        await AssertBesideTheDaysAsync(pid, sidePane);

        await ResizeAsync(box, needed - 2);
        await Expect(Callout(pid).Locator(sidePane)).ToHaveCountAsync(0);

        // The window never changes here: the room comes back as a side panel closes, or a splitter moves.
        await ResizeAsync(box, needed + 2);
        await AssertBesideTheDaysAsync(pid, sidePane);
    }

    [TestMethod]
    public async Task AFoldedTimePickerStaysOpenWhileTheTimeIsSet()
    {
        await OpenAsync(Route);

        var pid = await PickerIdAsync("dp-w-time");
        await ResizeAsync("time", 300);
        await Expect(Callout(pid).Locator(".bit-dtp-twp")).ToHaveCountAsync(0);

        await Callout(pid).Locator(".bit-dtp-nbt[title='Show time picker']").ClickAsync();

        var hour = Callout(pid).Locator(".bit-dtp-tin").First;
        var up = Callout(pid).Locator(".bit-dtp-tbt").First;
        await Expect(hour).ToHaveValueAsync("10");
        await up.ClickAsync();
        await Expect(hour).ToHaveValueAsync("11");
        await up.ClickAsync();
        await Expect(hour).ToHaveValueAsync("12");
        await Expect(Callout(pid).Locator(".bit-dtp-dwp")).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task WithoutAMonthPicker_AFoldedTimePickerTakesThePlaceOfTheDays()
    {
        await OpenAsync(Route);

        var pid = await PickerIdAsync("dp-w-time-only");
        await AssertBesideTheDaysAsync(pid, ".bit-dtp-twp");

        await ResizeAsync("time-only", 300);
        await Expect(Callout(pid).Locator(".bit-dtp-twp")).ToHaveCountAsync(0);

        await Callout(pid).Locator(".bit-dtp-nbt[title='Show time picker']").ClickAsync();
        await Expect(Callout(pid).Locator(".bit-dtp-twp")).ToBeVisibleAsync();
        await Expect(Callout(pid).Locator(".bit-dtp-dwp")).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task TheMonthsOfAStripLineUpWhereTheyWrap()
    {
        await OpenAsync(Route);

        var pid = await PickerIdAsync("dp-w-two");
        await ResizeAsync("two", 366);
        await Expect(Callout(pid).Locator(".bit-dtp-mwp")).ToHaveCountAsync(0);

        var first = await BoxAsync(Callout(pid).Locator(".bit-dtp-grd").First);
        var second = await BoxAsync(Callout(pid).Locator(".bit-dtp-grd").Last);

        Assert.IsTrue(second.Y > first.Y + first.Height - 1, "The months are on one line.");
        Assert.AreEqual(first.X, second.X, 0.5, "The month on the second line is out of line with the first.");
    }

    [TestMethod]
    public async Task TheFocusMovesToTheDaysWhenThePaneItIsInFolds()
    {
        await OpenAsync(Route);

        var pid = await PickerIdAsync("dp-w-plain");
        await MonthCell(pid, 6).FocusAsync();
        await ResizeAsync("plain", 300);
        await Expect(Day(pid, Today)).ToBeFocusedAsync();

        // A focus that is elsewhere on the page is left alone.
        await ResizeAsync("plain", 900);
        await Expect(Callout(pid).Locator(".bit-dtp-mwp")).ToHaveCountAsync(1);
        var other = Day(await PickerIdAsync("dp-w-weeks"), Today);
        await other.FocusAsync();
        await ResizeAsync("plain", 300);
        await Expect(Callout(pid).Locator(".bit-dtp-mwp")).ToHaveCountAsync(0);
        // A focus .NET moves after the fold arrives after its render, and before the render that brings the pane back.
        await ResizeAsync("plain", 900);
        await Expect(Callout(pid).Locator(".bit-dtp-mwp")).ToHaveCountAsync(1);
        await Expect(other).ToBeFocusedAsync();
    }

    [TestMethod]
    public async Task AReportOfTheWidthThatIsLostIsMadeAgain()
    {
        await OpenAsync(Route);

        var pid = await PickerIdAsync("dp-w-plain");

        // Another watch on the same calendar, whose first report fails the way one does with the connection down.
        await Page.EvaluateAsync(@"id => {
            window.widthReports = [];
            BitBlazorUI.Calendars.watchWidth(id, {
                invokeMethodAsync: (name, isNarrow) => {
                    window.widthReports.push(isNarrow);
                    return window.widthReports.length === 1 ? Promise.reject(new Error('offline')) : Promise.resolve();
                }
            }, true);
        }", $"{pid}-callout");

        await ResizeAsync("plain", 300);
        await Page.WaitForFunctionAsync("() => window.widthReports.length === 2");
        Assert.AreEqual("true,true", await Page.EvaluateAsync<string>("() => window.widthReports.join()"));
    }

    [TestMethod]
    public async Task TheWatchOfAPickerThatLeftThePageWithoutBeingDisposedEnds()
    {
        await OpenAsync(Route);

        // A calendar of the test's own, since one Blazor renders cannot be taken away from under it.
        await Page.EvaluateAsync(@"() => {
            window.endedListeners = [];
            const remove = window.removeEventListener;
            window.removeEventListener = function (type, ...rest) {
                window.endedListeners.push(type);
                return remove.call(this, type, ...rest);
            };

            const calendar = document.createElement('div');
            calendar.id = 'left-calendar';
            calendar.innerHTML = '<div class=""bit-dtp-grp"" style=""width:200px;height:20px""></div>';
            document.body.prepend(calendar);
            BitBlazorUI.Calendars.watchWidth(calendar.id, { invokeMethodAsync: () => Promise.resolve() }, true);
        }");
        await NextFramesAsync();
        await CatchUpWithThePageAsync();
        Assert.IsFalse(await Page.EvaluateAsync<bool>("() => window.endedListeners.includes('resize')"));

        await Page.EvaluateAsync("() => document.getElementById('left-calendar').remove()");
        await Page.WaitForFunctionAsync("() => window.endedListeners.includes('resize')");
    }
}
