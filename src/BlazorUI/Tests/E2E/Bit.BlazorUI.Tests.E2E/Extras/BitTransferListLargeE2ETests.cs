namespace Bit.BlazorUI.Tests.E2E.Extras;

/// <summary>
/// Long lists (BL-58 §8) on <c>/e2e/transferlist-large</c>, against the targets of the spec: two lists of 1,000 items, all of them
/// drawn, with one toggled; and 10,000 items of which only the ones in view are drawn (Virtualize): the first render, a toggle, an
/// arrow key, and all of them moved. Then that moving, searching and ordering work the same with items that are not drawn.
/// </summary>
/// <remarks>
/// It is timed in the page: from the event, heard in the capture phase before Blazor hears it, to the DOM that shows the result,
/// so the round trip to the server is counted and the frames that paint it are not; the median of a few is the one taken. The
/// targets are of a quiet machine, 50 ms on Blazor Server and 100 ms on WebAssembly, and 100 ms on Server to move everything.
/// They are let go to twice that here, and what the spec only asks to be measured on WebAssembly, whose code is interpreted,
/// to bounds of its own.
/// </remarks>
[TestClass]
[E2ERetry]
public class BitTransferListLargeE2ETests : E2ETestBase
{
    private const string Route = "/e2e/transferlist-large";

    private ILocator List(string id, int panel) => Page.Locator($"#{id} [role=listbox]").Nth(panel);

    private ILocator Options(string id, int panel) => List(id, panel).Locator("[role=option]");

    private ILocator Option(string id, int panel, int number) => List(id, panel).Locator($"[role=option][aria-posinset='{number}']");

    private ILocator Button(string id, string name) => Page.Locator($"#{id} [aria-label='{name}']");

    private ILocator Count(string id, int panel) => Page.Locator($"#{id} .bit-tsl-cnt").Nth(panel);

    // Times what an event starts until the condition holds in the page, in milliseconds: the event is heard in the capture phase,
    // and the condition is read on every change of the DOM under the root.
    private async Task<double> TimeAsync(string type, string root, string condition, Func<Task> act)
    {
        await Page.EvaluateAsync(@"([type, root, condition]) => {
            const host = document.querySelector(root);
            const done = new Function('root', 'return (' + condition + ')(root);');
            window.__tslStart = 0;
            window.__tslDone = 0;
            document.addEventListener(type, () => { window.__tslStart = performance.now(); }, { capture: true, once: true });
            new MutationObserver((_, observer) => {
                if (window.__tslStart && done(host)) {
                    window.__tslDone = performance.now();
                    observer.disconnect();
                }
            }).observe(host, { childList: true, subtree: true, attributes: true, characterData: true });
        }", new object[] { type, root, condition });

        await act();
        await Page.WaitForFunctionAsync("() => window.__tslDone > 0", null, new() { Timeout = 30_000 });

        return await Page.EvaluateAsync<double>("() => window.__tslDone - window.__tslStart");
    }

    private void Check(string what, IEnumerable<double> times, double server, double wasm)
    {
        var sorted = times.Order().ToList();
        var time = sorted[sorted.Count / 2];
        var bound = IsWasm ? wasm : server;
        Console.WriteLine(FormattableString.Invariant($"{what}: {time:0.#} ms, {sorted[0]:0.#} at best ({RenderMode}, {BrowserName})."));
        Assert.IsTrue(time < bound, FormattableString.Invariant($"{what} took {time:0.#} ms ({RenderMode}; it may take {bound} ms)."));
    }

    private async Task ShowAsync(string id, string count)
    {
        await Page.Locator($"#{id}-show").ClickAsync();
        await Expect(Count(id, 0)).ToHaveTextAsync(count, new() { Timeout = 30_000 });
        await NextFramesAsync();
    }

    [TestMethod]
    public async Task AnItemOfAThousandDrawnOnes_IsToggledInTime()
    {
        await OpenAsync(Route);
        await ShowAsync("tsl-1k", "1000 items");
        await Expect(Options("tsl-1k", 1)).ToHaveCountAsync(1_000);

        var times = new List<double>();
        for (var i = 0; i < 7; i++)
        {
            var option = Options("tsl-1k", 0).Nth(i);
            times.Add(await TimeAsync("click", "#tsl-1k-host", "root => root.querySelectorAll('[role=option]')[" + i + "].getAttribute('aria-selected') === 'true'", () => option.ClickAsync()));
            await NextFramesAsync();
        }

        Check("Toggling one of 1,000 drawn items", times, server: 100, wasm: 1_000);
    }

    [TestMethod]
    public async Task TenThousandItems_AreDrawnToggledAndMovedThroughInTime()
    {
        await OpenAsync(Route);

        var drawn = new List<double>();
        for (var i = 0; i < 5; i++)
        {
            drawn.Add(await TimeAsync("click", "#tsl-10k-host", "root => root.querySelectorAll('[role=option]').length > 5", () => Page.Locator("#tsl-10k-show").ClickAsync()));
            await Expect(Count("tsl-10k", 0)).ToHaveTextAsync("10000 items");
            await NextFramesAsync();
            await Page.Locator("#tsl-10k-show").ClickAsync();
            await Expect(Page.Locator("#tsl-10k")).ToHaveCountAsync(0);
        }

        Check("Drawing 10,000 items", drawn, server: 100, wasm: 200);

        await ShowAsync("tsl-10k", "10000 items");
        Assert.IsTrue(await Options("tsl-10k", 0).CountAsync() < 40, "only the items in view are drawn.");

        var toggled = new List<double>();
        for (var i = 1; i <= 6; i++)
        {
            var option = Option("tsl-10k", 0, i);
            toggled.Add(await TimeAsync("click", "#tsl-10k-host", "root => root.querySelector('[aria-posinset=\"" + i + "\"]').getAttribute('aria-selected') === 'true'", () => option.ClickAsync()));
            await NextFramesAsync();
        }

        Check("Toggling one of 10,000 items", toggled, server: 100, wasm: 200);

        var moved = new List<double>();
        for (var i = 7; i <= 26; i++)
        {
            moved.Add(await TimeAsync("keydown", "#tsl-10k-host", "root => root.querySelector('[aria-posinset=\"" + i + "\"]')?.classList.contains('bit-lbx-cur')", () => Page.Keyboard.PressAsync("ArrowDown")));
        }

        Check("An arrow key among 10,000 items", moved, server: 100, wasm: 200);
    }

    [TestMethod]
    public async Task AllOfTenThousandItems_MoveInTime_AndBack()
    {
        await OpenAsync(Route);
        await ShowAsync("tsl-10k", "10000 items");

        var times = new List<double>();
        for (var i = 0; i < 3; i++)
        {
            times.Add(await TimeAsync("click", "#tsl-10k-host", "root => root.querySelectorAll('.bit-tsl-cnt')[1].textContent === '10000 items'", () => Button("tsl-10k", "Move all to Chosen").ClickAsync()));
            await Expect(Options("tsl-10k", 0)).ToHaveCountAsync(0);
            await Expect(Option("tsl-10k", 1, 1)).ToHaveTextAsync("Item 1");
            times.Add(await TimeAsync("click", "#tsl-10k-host", "root => root.querySelectorAll('.bit-tsl-cnt')[0].textContent === '10000 items'", () => Button("tsl-10k", "Move all to Available").ClickAsync()));
            await Expect(Options("tsl-10k", 1)).ToHaveCountAsync(0);
            await Expect(Option("tsl-10k", 0, 1)).ToHaveTextAsync("Item 1");
        }

        Check("Moving 10,000 items", times, server: 200, wasm: 1_000);
    }

    [TestMethod]
    public async Task ItemsThatAreNotDrawn_MoveAndAreOrderedLikeAnyOther()
    {
        await OpenAsync(Route);
        await ShowAsync("tsl-10k", "10000 items");
        var value = Page.Locator("#tsl-10k-value");

        // Everything from the last ones on, by the keyboard, whose list keeps the focus.
        await List("tsl-10k", 0).FocusAsync();
        await Page.Keyboard.PressAsync("End");
        await Expect(Option("tsl-10k", 0, 10_000)).ToHaveClassAsync(new System.Text.RegularExpressions.Regex("bit-lbx-cur"));
        await Page.Keyboard.PressAsync("Shift+ArrowUp");
        await Page.Keyboard.PressAsync("Shift+ArrowUp");
        await Expect(Count("tsl-10k", 0)).ToHaveTextAsync("3 of 10000 selected");
        await Page.Keyboard.PressAsync("Enter");
        await Expect(value).ToHaveTextAsync("3: 9998,9999,10000");
        await Expect(List("tsl-10k", 0)).ToBeFocusedAsync();
        await Expect(Option("tsl-10k", 0, 9_997)).ToHaveClassAsync(new System.Text.RegularExpressions.Regex("bit-lbx-cur"));

        // A search that finds an item far down the list.
        await Button("tsl-10k", "Search in Available").FillAsync("Item 5123");
        await Expect(Options("tsl-10k", 0)).ToHaveTextAsync(["Item 5123"]);
        await Options("tsl-10k", 0).First.ClickAsync();
        await Button("tsl-10k", "Move to Chosen").ClickAsync();
        await Expect(value).ToHaveTextAsync("4: 9998,9999,10000");

        // The rest of the first thousand after it, and one of them to the top: its list follows it there.
        await Button("tsl-10k", "Search in Available").FillAsync("Item 1");
        await Expect(Count("tsl-10k", 0)).ToHaveTextAsync("9996 items");
        await Expect(Option("tsl-10k", 0, 2)).ToHaveTextAsync("Item 10");
        await Button("tsl-10k", "Move all to Chosen").ClickAsync();
        await Expect(value).ToHaveTextAsync("1115: 9998,9999,10000");

        await List("tsl-10k", 1).FocusAsync();
        await Page.Keyboard.PressAsync("End");
        await Expect(Option("tsl-10k", 1, 1_115)).ToHaveTextAsync("Item 1999");
        await Page.Keyboard.PressAsync("Space");
        await Expect(Count("tsl-10k", 1)).ToHaveTextAsync("1 of 1115 selected");
        await Button("tsl-10k", "Move to top").ClickAsync();
        await Expect(value).ToHaveTextAsync("1115: 1999,9998,9999");
        await Expect(Option("tsl-10k", 1, 1)).ToHaveTextAsync("Item 1999");
        await Expect(Option("tsl-10k", 1, 1)).ToBeInViewportAsync();
    }
}
