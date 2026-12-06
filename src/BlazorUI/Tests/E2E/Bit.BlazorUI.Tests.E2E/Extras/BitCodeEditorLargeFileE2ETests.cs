namespace Bit.BlazorUI.Tests.E2E.Extras;

/// <summary>
/// End-to-end tests of BitCodeEditor with large files (BL-50 §13) on <c>/e2e/code-editor-large</c>: only the lines in view
/// and a screen around them drawn, at their place in the text, wherever the scroll goes; the measured targets - a
/// keystroke in a 10,000-line C# file repainting within a frame (16 ms), the first screen of a 1 MB file highlighted
/// within 100 ms, and scrolling a 100,000-line file with no task over 50 ms; F8-like jumps far down the text drawing
/// their line; and the lines tokenized in slices after a jump.
/// </summary>
/// <remarks>
/// The times are the script's own work, measured in the page around the events or the call that do it, so neither the
/// test's round trips, Blazor's, nor the browser's own insertion of a character into the text area are counted. The 10,000-line file is 1,000 methods of 10 lines: line 10k + 4 (from 1)
/// is "    var total = k;". The 100,000 lines read "n{i % 100} = {i % 10};".
/// </remarks>
[TestClass]
[E2ERetry]
public class BitCodeEditorLargeFileE2ETests : E2ETestBase
{
    private const string Route = "/e2e/code-editor-large";

    private ILocator Input(string id) => Page.Locator($"#{id} .bit-cde-inp");

    private ILocator Lines(string id) => Page.Locator($"#{id} .bit-cde-ln");

    private ILocator Numbers(string id) => Page.Locator($"#{id} .bit-cde-lno");

    [TestMethod]
    public async Task TheWindow_DrawsOnlyTheLinesAroundTheScroll_AtTheirPlace()
    {
        await OpenAsync(Route);

        await Expect(Numbers("cde-huge").First).ToHaveTextAsync("1");
        Assert.IsTrue(await Lines("cde-huge").CountAsync() < 400, "Only the lines around the view are drawn.");
        Assert.AreEqual(await Lines("cde-huge").CountAsync(), await Numbers("cde-huge").CountAsync());

        // Scrolled to the end: the last line is drawn, numbered 100000, where the text area shows it.
        await Input("cde-huge").EvaluateAsync("t => { t.scrollTop = t.scrollHeight; t.dispatchEvent(new Event('scroll')); }");
        await Expect(Numbers("cde-huge").Last).ToHaveTextAsync("100000");
        await Expect(Lines("cde-huge").Last).ToHaveTextAsync("n99 = 9;");
        Assert.IsTrue(await Lines("cde-huge").CountAsync() < 400, "Only the lines around the view are drawn.");

        var offset = await Input("cde-huge").EvaluateAsync<double>(@"t => {
            const root = t.closest('.bit-cde');
            const line = root.querySelector('.bit-cde-lay').lastElementChild.getBoundingClientRect();
            const box = t.getBoundingClientRect();
            const style = getComputedStyle(t);
            // The last line's top, against where the text area lays its last line out.
            const expected = box.top + t.clientTop + parseFloat(style.paddingTop) + 99999 * parseFloat(style.lineHeight) - t.scrollTop;
            return Math.abs(line.top - expected);
        }");
        Assert.IsTrue(offset < 1, $"The last line is drawn {offset}px off its place.");
    }

    [TestMethod]
    public async Task ScrollingAHundredThousandLines_RunsNoTaskOver50Ms_AndHighlightsWhereItStops()
    {
        await OpenAsync(Route);

        // Each jump's scroll handler, timed as it runs, with a frame between jumps for the slices of tokenizing.
        var longest = await Input("cde-huge").EvaluateAsync<double>(@"async t => {
            let longest = 0;
            for (let i = 1; i <= 40; i++) {
                t.scrollTop = t.scrollHeight * i / 40;
                const start = performance.now();
                t.dispatchEvent(new Event('scroll'));
                longest = Math.max(longest, performance.now() - start);
                await new Promise(r => requestAnimationFrame(() => r()));
            }
            return longest;
        }");
        Assert.IsTrue(longest < 50, $"A scroll took {longest:0.0} ms.");

        // Where the scroll stops, the lines come out highlighted.
        await Expect(Page.Locator("#cde-huge .bit-cde-num").Last).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task AKeystrokeInTenThousandLinesOfCSharp_RepaintsWithinAFrame()
    {
        await OpenAsync(Route);

        // The end of "    var total = k;" on line 5004, in the middle of the file.
        var at = await Input("cde-big").EvaluateAsync<int>(@"t => {
            const lines = t.value.split('\n');
            let at = 0;
            for (let k = 0; k < 5003; k++) at += lines[k].length + 1;
            at += lines[5003].length - 1;
            t.focus();
            t.setSelectionRange(at, at);
            document.dispatchEvent(new Event('selectionchange'));
            // The editor's own handling of each key - its keydown, its beforeinput and its input, the last of which
            // repaints - timed from the document's capture of each event to a listener after the editor's; the browser's
            // own insertion into the text area between the events is left out.
            window.__cdeTimes = [];
            for (const type of ['keydown', 'beforeinput', 'input']) {
                document.addEventListener(type, () => {
                    window.__cdeStart = performance.now();
                    if (type === 'keydown') window.__cdeTimes.push(0);
                }, true);
                t.addEventListener(type, () => { window.__cdeTimes[window.__cdeTimes.length - 1] += performance.now() - window.__cdeStart; });
            }
            return at;
        }");

        await Page.Keyboard.TypeAsync("+ 1 + 2 + 3 + 4 + 5");
        var times = await Page.EvaluateAsync<double[]>("() => window.__cdeTimes");
        Assert.AreEqual(19, times.Length);
        var sorted = times.OrderBy(t => t).ToArray();
        var median = sorted[sorted.Length / 2];
        Assert.IsTrue(median < 16, $"A keystroke took {median:0.0} ms (median of {string.Join(", ", sorted.Select(t => t.ToString("0.0")))}).");

        await Expect(Input("cde-big")).ToHaveJSPropertyAsync("selectionStart", at + 19);
        await Expect(Page.Locator("#cde-big .bit-cde-lay .bit-cde-cur")).ToContainTextAsync("var total = k+ 1 + 2 + 3 + 4 + 5;");
    }

    [TestMethod]
    public async Task TheFirstScreenOfAMegabyte_IsHighlightedWithin100Ms()
    {
        await OpenAsync(Route);

        // The script's own work as the value arrives, timed around the call .NET makes.
        await Page.EvaluateAsync(@"() => {
            const editor = window.BitBlazorUI.CodeEditor;
            const setValue = editor.setValue;
            editor.setValue = function (...args) {
                const start = performance.now();
                const result = setValue.apply(this, args);
                if (args[1] && args[1].length > 500000) window.__cdeLoad = performance.now() - start;
                return result;
            };
        }");
        await Page.Locator("#cde-mb-load").ClickAsync();
        await Page.WaitForFunctionAsync("() => window.__cdeLoad !== undefined");

        var time = await Page.EvaluateAsync<double>("() => window.__cdeLoad");
        Assert.IsTrue(time < 100, $"Loading 1 MB took {time:0.0} ms.");
        await Expect(Page.Locator("#cde-mb .bit-cde-ln").First.Locator(".bit-cde-kwd").First).ToHaveTextAsync("public");
        Assert.IsTrue(await Lines("cde-mb").CountAsync() < 400, "Only the lines around the view are drawn.");
    }

    [TestMethod]
    public async Task ASearchMatchFarDown_IsScrolledToAndDrawn()
    {
        await OpenAsync(Route);

        await Input("cde-big").FocusAsync();
        await Page.Keyboard.PressAsync($"{(OperatingSystem.IsMacOS() ? "Meta" : "Control")}+f");
        await Page.Keyboard.TypeAsync("Method987(");

        // The match is two tokens, each marked.
        await Expect(Page.Locator("#cde-big .bit-cde-scn")).ToHaveTextAsync("1 of 1");
        await Expect(Page.Locator("#cde-big .bit-cde-scm")).ToHaveTextAsync(["Method987", "("]);
        await Expect(Page.Locator("#cde-big .bit-cde-scm").First).ToBeInViewportAsync();
    }
}
