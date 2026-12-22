using System;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace Bit.BlazorUI.Tests.Performance;

/// <summary>
/// What a user's gestures over one component cost (/perf/interactions/{part}): the frames of the Blazor circuit on the
/// server (most of what phases 2 and 3 of docs/plans/Performance remove is a round trip per gesture) and how busy the
/// browser's main thread was. Every number goes to the run's results file; only what cannot be measured fails a test.
/// </summary>
[TestClass]
[TestCategory("Performance")]
[TestCategory("Browser")]
[TestCategory("Interactions")]
[RequiresBrowser] // opt-in: RUN_BROWSER_TESTS=1 dotnet test --filter FullyQualifiedName~BitInteractionsBrowserTests
public class BitInteractionsBrowserTests : PerformanceTestBase
{
    [TestMethod]
    public async Task BitTextField_FocusType10Blur()
    {
        await OpenPerformancePageAsync("/perf/interactions/text-field");
        var input = Page.Locator("#perf-target input");

        await MeasureGestureAsync("textField.focus", () => input.ClickAsync());
        await MeasureGestureAsync("textField.type10", () => Page.Keyboard.TypeAsync("abcdefghij"), 10);
        await MeasureGestureAsync("textField.blur", () => Page.Locator("#perf-elsewhere").ClickAsync());

        await Expect(Page.Locator("#perf-value")).ToHaveTextAsync("abcdefghij");
    }

    [TestMethod]
    public async Task BitNumberField_Wheel20TicksWithoutFocus()
    {
        await OpenPerformancePageAsync("/perf/interactions/number-field");
        var first = await Page.Locator("#perf-target input").First.BoundingBoxAsync();
        Assert.IsNotNull(first);
        await Page.Mouse.MoveAsync(first.X + first.Width / 2, first.Y + first.Height / 2);

        // The page scrolls over the form: the pointer passes over one field after another, none of them focused.
        await MeasureGestureAsync("numberField.wheel20", async () =>
        {
            for (var i = 0; i < 20; i++) await Page.Mouse.WheelAsync(0, 40);
        }, 20);

        Assert.AreEqual(0, await Page.Locator("#perf-target input:focus").CountAsync(), "A number field took the focus.");
    }

    [TestMethod]
    public async Task BitNumberField_ShiftWheelSpinsTheFocusedField()
    {
        // The wheel is listened to only while the field has the focus (R1.2): once the focus has reached it, Shift+wheel
        // spins its value, and the page does not scroll sideways.
        await OpenPerformancePageAsync("/perf/interactions/number-field");
        var input = Page.Locator("#perf-target input").First;
        await input.ClickAsync();
        await Expect(input).ToBeFocusedAsync();

        // The focus render that binds the wheel follows the click by a round trip on the server, so the wheel is tried
        // until it takes, for up to ten seconds.
        await Page.Keyboard.DownAsync("Shift");
        for (var attempt = 0; attempt < 20 && await input.InputValueAsync() == "0"; attempt++)
        {
            await Page.Mouse.WheelAsync(0, -100);
            await Page.WaitForTimeoutAsync(500);
        }
        await Page.Keyboard.UpAsync("Shift");

        Assert.IsTrue(int.Parse(await input.InputValueAsync(), System.Globalization.CultureInfo.InvariantCulture) > 0, "Shift+wheel up did not raise the value.");
    }

    [TestMethod]
    public async Task BitCarousel_PointerSweepWithoutDrag()
    {
        await OpenPerformancePageAsync("/perf/interactions/carousel");
        var box = await Page.Locator("#perf-target").BoundingBoxAsync();
        Assert.IsNotNull(box);
        var y = box.Y + box.Height / 2;
        await Page.Mouse.MoveAsync(box.X - 20, y);

        // Into the carousel, across it in 40 moves and out again, no button pressed.
        await MeasureGestureAsync("carousel.sweep40", async () =>
        {
            await Page.Mouse.MoveAsync(box.X + box.Width - 5, y, new() { Steps = 40 });
            await Page.Mouse.MoveAsync(box.X + box.Width + 40, y);
        }, 40);
    }

    [TestMethod]
    public async Task BitCarousel_DragAndFlickFlipASlide()
    {
        // The moves of a press are listened to only once its render has reached the browser (R1.1): a slow drag is
        // decided by a move, a flick quicker than the round trip by its release. Both flip a slide.
        await OpenPerformancePageAsync("/perf/interactions/carousel");
        var box = await Page.Locator("#perf-target .bit-csl-cnt").BoundingBoxAsync();
        Assert.IsNotNull(box);
        var y = box.Y + box.Height / 2;
        var dots = Page.Locator("#perf-target .bit-csl-dts button");

        await Page.Mouse.MoveAsync(box.X + box.Width - 50, y);
        await Page.Mouse.DownAsync();
        for (var i = 1; i <= 10; i++)
        {
            await Page.Mouse.MoveAsync(box.X + box.Width - 50 - i * 20, y);
            await Page.WaitForTimeoutAsync(30);
        }
        await Page.Mouse.UpAsync();
        await Expect(dots.Nth(1)).ToHaveAttributeAsync("aria-current", "true");

        await Page.Mouse.MoveAsync(box.X + box.Width - 50, y);
        await Page.Mouse.DownAsync();
        await Page.Mouse.MoveAsync(box.X + 50, y);
        await Page.Mouse.UpAsync();
        await Expect(dots.Nth(2)).ToHaveAttributeAsync("aria-current", "true");
    }

    [TestMethod]
    public async Task BitDateRangePicker_PointerSweepAcrossTheGrid()
    {
        await OpenPerformancePageAsync("/perf/interactions/date-range-picker");
        await Page.Locator("#perf-target").ClickAsync();
        var days = Page.Locator(".bit-dtrp-dbt");
        await Expect(days.First).ToBeVisibleAsync();

        var count = Math.Min(35, await days.CountAsync());
        await MeasureGestureAsync("dateRangePicker.sweep", async () =>
        {
            for (var i = 0; i < count; i++) await days.Nth(i).HoverAsync();
        }, count);
    }

    [TestMethod]
    public async Task BitModal_OpenAndClose()
    {
        await OpenPerformancePageAsync("/perf/interactions/modal");

        // From the click on the opener to the focus landing inside the modal, timed in the browser.
        await Page.EvaluateAsync("""
            () => {
                window.__bitPerfFocus = new Promise(resolve => {
                    let start = 0;
                    document.addEventListener('click', () => start = performance.now(), { capture: true, once: true });
                    document.addEventListener('focusin', function inside(e) {
                        if (e.target.closest?.('#perf-target') === null) return;
                        document.removeEventListener('focusin', inside, true);
                        resolve(performance.now() - start);
                    }, true);
                });
            }
            """);

        await MeasureGestureAsync("modal.open", async () =>
        {
            await Page.Locator("#btn-open-modal").ClickAsync();
            await Expect(Page.Locator("#btn-close-modal")).ToBeVisibleAsync();
        });

        var toFocus = await Page.EvaluateAsync<double>("() => window.__bitPerfFocus").WaitAsync(TimeSpan.FromSeconds(10));
        Record("modal.msToFocus", toFocus, "ms");
        Console.WriteLine($"modal.msToFocus: {toFocus:F1} ms");

        await MeasureGestureAsync("modal.close", async () =>
        {
            await Page.Locator("#btn-close-modal").ClickAsync();
            await Expect(Page.Locator("#btn-close-modal")).ToBeHiddenAsync();
        });
    }

    [TestMethod]
    public async Task BitDropdown1000Items_ParentRenderWhileClosed()
    {
        await OpenPerformancePageAsync("/perf/interactions/dropdown");

        BrowserTiming browser = null!;
        var frames = await CountFramesAsync(async () => browser = await MeasureInBrowserAsync(Page.Locator("#btn-parent-render"), "Re-rendered"));
        var server = await GetReRenderTime();

        RecordInteraction("dropdown1000.parentRender", 1000, server, browser);
        RecordFrames("dropdown1000.parentRender", frames, 1000);
        Console.WriteLine($"dropdown1000.parentRender: {server:F2} ms (browser {browser.Duration:F2} ms), {frames.Received} frames received ({frames.ReceivedBytes:N0} B)");
    }

    [TestMethod]
    public async Task BitDropdown1000Items_Open()
    {
        await OpenPerformancePageAsync("/perf/interactions/dropdown");

        BrowserTiming browser = null!;
        var frames = await CountFramesAsync(async () => browser = await MeasureInBrowserAsync(Page.Locator("#perf-target"), "Opened"));

        RecordBrowserTiming("dropdown1000.open", 1000, browser);
        RecordFrames("dropdown1000.open", frames, 1000);
        Console.WriteLine($"dropdown1000.open: browser {browser.Duration:F2} ms, {browser.DomNodes} elements, {frames.Received} frames received ({frames.ReceivedBytes:N0} B)");
    }

    [TestMethod]
    public async Task BitRichTextEditor_Type20()
    {
        await OpenPerformancePageAsync("/perf/interactions/rich-text-editor");
        var editor = Page.Locator("#perf-target [contenteditable=true]");
        await editor.ClickAsync();

        await MeasureGestureAsync("richTextEditor.type20", () => Page.Keyboard.TypeAsync("abcdefghijklmnopqrst"), 20);

        await Expect(editor).ToContainTextAsync("abcdefghijklmnopqrst");
    }

    [TestMethod]
    public async Task BitVirtualKeyboard_20KeysInValueMode()
    {
        await OpenPerformancePageAsync("/perf/interactions/virtual-keyboard");
        var letters = Page.Locator("#perf-target .bit-vkb-lyb button").Filter(new() { HasTextRegex = new Regex("^[a-z]$") });
        await Expect(letters.First).ToBeVisibleAsync();
        var count = await letters.CountAsync();
        Assert.IsTrue(count >= 10, $"The keyboard shows {count} letter keys.");

        await MeasureGestureAsync("virtualKeyboard.keys20", async () =>
        {
            for (var i = 0; i < 20; i++) await letters.Nth(i % count).ClickAsync();
        }, 20);

        var value = await Page.Locator("#perf-value").TextContentAsync();
        Assert.AreEqual(20, value?.Length, $"The keyboard's value is '{value}'.");
    }
}
