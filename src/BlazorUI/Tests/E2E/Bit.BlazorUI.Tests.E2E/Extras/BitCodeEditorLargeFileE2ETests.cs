namespace Bit.BlazorUI.Tests.E2E.Extras;

/// <summary>
/// End-to-end tests of BitCodeEditor with large files (BL-50 §13) on <c>/e2e/code-editor-large</c>: only the lines in view
/// and a screen around them drawn, at their place in the text, wherever the scroll goes; the measured targets - a
/// keystroke in a 10,000-line C# file repainting within a frame (16 ms), the first screen of a 1 MB file highlighted
/// within 100 ms, and scrolling a 100,000-line file with no task over 50 ms; F8-like jumps far down the text drawing
/// their line; the lines tokenized in slices after a jump; and 500 wrapped lines, each number as tall as its line through
/// a resize and a line growing as it is typed, measured within a frame - or, on a machine where laying their text out once
/// in plain elements takes more than a tenth of a frame, within ten times that.
/// </summary>
/// <remarks>
/// The times are the script's own work, measured in the page around the events or the call that do it, so neither the
/// test's round trips, Blazor's, nor the browser's own insertion of a character into the text area are counted. The 10,000-line file is 1,000 methods of 10 lines: line 10k + 4 (from 1)
/// is "    var total = k;". The 100,000 lines read "n{i % 100} = {i % 10};". The class is not run beside others
/// (<c>[DoNotParallelize]</c>): a page booting in the next context over takes the same cores, and its time would be counted with the editor's.
/// </remarks>
[TestClass]
[E2ERetry]
[DoNotParallelize]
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

    [TestMethod]
    public async Task FiveHundredWrappedLines_ResizedNarrowAndBack_KeepEachNumberAsTallAsItsLine_WithinAFrame()
    {
        await OpenAsync(Route);
        await Expect(Numbers("cde-wrapped").Last).ToHaveTextAsync("501");

        // The editor's measure of every line after each resize, timed around the call its resize observer makes; the
        // browser's own layout of the rewrapped text before it is left out. Reading each line's height between writes of
        // the gutter's laid the page out again per line (76 ms a resize, against 3.5 ms).
        //
        // The measure rewraps the drawn lines itself, once, and on a slow machine that layout alone takes more than a frame.
        // So what the machine takes to lay such lines out is timed as well, after each measure: the same text at the same
        // width in plain elements of its own, not the editor's, whose lines getting slower would raise their own limit.
        var times = await Page.Locator("#cde-wrapped").EvaluateAsync<double[][]>(@"async root => {
            const editor = window.BitBlazorUI.CodeEditor;
            const measure = editor.measure;
            const times = [];
            const layouts = [];
            const layer = root.querySelector('.bit-cde-lay');
            const { fontFamily, fontSize, lineHeight, tabSize } = getComputedStyle(layer);
            const plain = document.createElement('div');
            Object.assign(plain.style, {
                position: 'absolute', top: '0', left: '0', visibility: 'hidden', whiteSpace: 'pre-wrap', overflowWrap: 'anywhere',
                fontFamily, fontSize, lineHeight, tabSize
            });
            for (const line of layer.children) plain.appendChild(document.createElement('div')).textContent = line.textContent;
            document.body.appendChild(plain);
            const layout = width => {
                plain.style.width = (width + 40) + 'px';
                plain.lastElementChild.offsetHeight;
                const start = performance.now();
                plain.style.width = width + 'px';
                plain.lastElementChild.offsetHeight;
                return performance.now() - start;
            };
            editor.measure = function (...args) {
                const start = performance.now();
                const result = measure.apply(this, args);
                times.push(performance.now() - start);
                layouts.push(layout(parseFloat(args[0].layer.style.width)));
                return result;
            };
            try {
                for (let k = 0; k < 10; k++) {
                    root.style.width = (k % 2 ? 24 : 9) + 'rem';
                    await new Promise(r => requestAnimationFrame(() => requestAnimationFrame(r)));
                }
            } finally {
                editor.measure = measure;
                plain.remove();
            }
            return [times, layouts];
        }");
        Assert.AreEqual(10, times[0].Length, string.Join(", ", times[0]));
        var sorted = times[0].OrderBy(t => t).ToArray();
        var median = sorted[sorted.Length / 2];
        var layout = times[1].OrderBy(t => t).ElementAt(times[1].Length / 2);

        // A frame, or on a slow machine ten of the plain layouts: a resize takes 2 to 6 of them, and laying the page out per
        // line from about 15 (Firefox) to about 100 (WebKit).
        var target = Math.Max(16, 10 * layout);
        Assert.IsTrue(median < target, $"A resize took {median:0.0} ms (median of {string.Join(", ", sorted.Select(t => t.ToString("0.0")))}; the target is {target:0.0} ms, and one layout of the same text in plain elements took {layout:0.0} ms).");

        // Back at 24rem, and once more at 9rem: every number as tall as its line, the wrapped ones too.
        Assert.AreEqual("", await WrappedMismatchAsync());
        // The width alone changes no line yet: the resize observer hears of it in the next frame, and until then the numbers
        // still match the lines of before.
        await Page.Locator("#cde-wrapped").EvaluateAsync("root => root.style.width = '9rem'");
        await NextFramesAsync();
        Assert.AreEqual("", await WrappedMismatchAsync());
    }

    [TestMethod]
    public async Task AWrappedLineGrowingAsItIsTyped_TakesItsNumberWithIt()
    {
        await OpenAsync(Route);
        await Expect(Numbers("cde-wrapped").Last).ToHaveTextAsync("501");

        // The end of line 254, "        var total = k;" in method 25, which fits on one row until it is typed past the edge.
        var before = await Input("cde-wrapped").EvaluateAsync<double>(@"t => {
            const at = t.value.indexOf('var total = k;', t.value.indexOf('Method25(')) + 'var total = k'.length;
            t.focus();
            t.setSelectionRange(at, at);
            document.dispatchEvent(new Event('selectionchange'));
            return t.closest('.bit-cde').querySelectorAll('.bit-cde-lno')[253].offsetHeight;
        }");
        await Page.Keyboard.TypeAsync(" + 1 + 2 + 3 + 4 + 5 + 6 + 7 + 8 + 9 + 10 + 11 + 12 + 13 + 14");

        await Expect(Numbers("cde-wrapped").Nth(253)).ToHaveTextAsync("254");
        await Page.WaitForFunctionAsync("before => document.querySelectorAll('#cde-wrapped .bit-cde-lno')[253].offsetHeight > before", before);
        Assert.AreEqual("", await WrappedMismatchAsync());
    }

    // The lines of the wrapped editor whose number is not as tall as the line, as "line: number px / line px".
    private Task<string> WrappedMismatchAsync() => Page.Locator("#cde-wrapped").EvaluateAsync<string>(WrappedMismatch);

    private const string WrappedMismatch = @"root => {
        const lines = root.querySelectorAll('.bit-cde-ln');
        const numbers = root.querySelectorAll('.bit-cde-lno');
        if (lines.length !== numbers.length) return `${numbers.length} numbers for ${lines.length} lines`;
        const wrong = [];
        lines.forEach((line, k) => { if (line.offsetHeight !== numbers[k].offsetHeight) wrong.push(`${k + 1}: ${numbers[k].offsetHeight} / ${line.offsetHeight}`); });
        return wrong.join(', ');
    }";
}
