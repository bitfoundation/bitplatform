namespace Bit.BlazorUI.Tests.E2E.Extras;

/// <summary>
/// A BitDashboard of fifty widgets (BL-54 PR 4) on /e2e/dashboard/large, in every engine: the measured targets - the
/// switch to customizing (from the click on the edit toggle to the actions and the resize handle of every widget on the
/// page), each key of a keyboard move (from the key to the widgets moved in the DOM), each key of a keyboard resize (from
/// the key to the size said in the layout's live region) and a widget hidden from the keyboard (from the key to the widget
/// gone from the DOM), timed in the page; and axe scans of the dashboard still and customized.
/// </summary>
/// <remarks>
/// The widgets are the list big-layout-list, in six columns: Widget 01 to Widget 50 (w01 to w50) of five kinds, of one to
/// three columns and one or two rows, each with a button of its own. The targets hold in Server mode, where every click and
/// key crosses the circuit, and in WebAssembly.
/// </remarks>
[TestClass]
[E2ERetry]
[DoNotParallelize]
public class BitDashboardLargeE2ETests : BitSortableE2ETestBase
{
    private const string Url = "/e2e/dashboard/large";

    private const string List = "#big-layout-list > [data-bit-srt-item]";

    // The switch to customizing, which renders the actions and the resize handle of every widget.
    private const double CustomizeTargetMs = 300;

    // The slowest key of a keyboard move, resize or hide, from the key to what it changed.
    private const double StepTargetMs = 150;

    private ILocator Widget(string title) => Page.Locator(List)
        .Filter(new() { Has = Page.Locator(".bit-dsb-ttl", new() { HasTextString = title }) });

    private async Task OpenLargeAsync()
    {
        await OpenAsync(Url);
        await Expect(Page.Locator(List)).ToHaveCountAsync(50);
    }

    // Times every key pressed in the dashboard from its keydown to the first change, under the given element, of the kind
    // watched, that follows it: a sample per key, numbered as the keys are pressed and naming its key, so a key that
    // changed nothing is never timed by the change of another.
    private Task WatchKeysAsync(string selector, bool text) => Page.EvaluateAsync(
        """
        ([selector, text]) => {
          const s = window.__dsbKeys = { pressed: 0, pending: null, samples: {} };
          document.addEventListener('keydown', e => { s.pending = { n: ++s.pressed, key: e.key, start: performance.now() }; }, true);
          new MutationObserver(() => {
            const p = s.pending;
            if (p === null) return;
            s.samples[p.n] = { key: p.key, ms: performance.now() - p.start };
            s.pending = null;
          }).observe(document.querySelector(selector), text ? { subtree: true, childList: true, characterData: true } : { subtree: false, childList: true });
        }
        """, new object[] { selector, text });

    // Presses a key and waits for the change it is timed by, returning that time: one key at a time, each sample its own.
    private async Task<double> TimedPressAsync(string key)
    {
        var n = await Page.EvaluateAsync<int>("() => window.__dsbKeys.pressed") + 1;
        await Page.Keyboard.PressAsync(key);
        await Page.WaitForFunctionAsync("n => window.__dsbKeys.samples[n] !== undefined", n);
        Assert.AreEqual(key, await Page.EvaluateAsync<string>("n => window.__dsbKeys.samples[n].key", n), $"Key {n} was timed by its own change.");
        return await Page.EvaluateAsync<double>("n => window.__dsbKeys.samples[n].ms", n);
    }

    // The place of a widget among the items of the list.
    private Task<int> PlaceOfAsync(string title) => Widget(title).EvaluateAsync<int>(
        "item => [...item.parentElement.children].filter(c => c.matches('[data-bit-srt-item]')).indexOf(item)");

    private async Task CustomizeAsync()
    {
        await Page.Locator("#big .bit-dsb-edt").ClickAsync();
        await Expect(Page.Locator("#big .bit-tly-rsz")).ToHaveCountAsync(50);
        // The layout's sortable, enabled by that render, is set up on the page after it (see BitDashboardE2ETests).
        await WaitForQuietAsync();
    }

    private static void Report(string what, params (string Name, double Ms, double Target)[] measures)
    {
        var text = string.Join("; ", measures.Select(m => FormattableString.Invariant($"{m.Name} {m.Ms:0} ms (target {m.Target:0})")));
        if (Environment.GetEnvironmentVariable("DASHBOARD_PROBE") is "1") Assert.Inconclusive($"{what} [{BrowserName}]: {text}");
        if (measures.Any(m => m.Ms >= m.Target)) Assert.Fail($"{what} [{BrowserName}]: {text}");
    }

    [TestMethod]
    public async Task TheSwitchToCustomizing_MeetsItsTarget()
    {
        await OpenLargeAsync();

        // From the click to the render that gives the fiftieth widget its hide button and its resize handle.
        await Page.EvaluateAsync(
            """
            () => {
              const s = window.__dsbSwitch = { start: null, took: null };
              document.querySelector('#big .bit-dsb-edt').addEventListener('click', () => { s.start = performance.now(); }, true);
              const root = document.querySelector('#big');
              new MutationObserver(() => {
                if (s.start === null || s.took !== null) return;
                if (root.querySelectorAll('.bit-dsb-hdb').length === 50 && root.querySelectorAll('.bit-tly-rsz').length === 50) {
                  s.took = performance.now() - s.start;
                }
              }).observe(root, { subtree: true, childList: true });
            }
            """);
        await CustomizeAsync();
        await Expect(Page.Locator("#big .bit-dsb-hdb")).ToHaveCountAsync(50);

        var took = await Page.EvaluateAsync<double?>("() => window.__dsbSwitch.took");
        Assert.IsNotNull(took, "The switch was timed.");
        Report("Customize", ("switch", took.Value, CustomizeTargetMs));
    }

    [TestMethod]
    public async Task AKeyboardMove_MeetsItsTarget()
    {
        await OpenLargeAsync();
        await CustomizeAsync();

        await WatchKeysAsync("#big-layout-list", text: false);
        await Widget("Widget 01").FocusAsync();
        // Picked up: the drag runs once .NET has answered the pick, and only its steps are timed.
        await PressKeyAsync(" ");
        await Expect(Page.Locator("html")).ToHaveAttributeAsync("data-bit-srt-dragging", "keyboard");

        var times = new List<double>();
        foreach (var key in new[] { "ArrowRight", "ArrowRight", "ArrowDown" })
        {
            var place = await PlaceOfAsync("Widget 01");
            times.Add(await TimedPressAsync(key));
            await WaitForQuietAsync();
            Assert.AreNotEqual(place, await PlaceOfAsync("Widget 01"), $"{key} moved the widget.");
        }
        await PressKeyAsync(" ");
        await Expect(Page.Locator("#big-first")).Not.ToHaveTextAsync("w01,w02,w03");

        Report("Move", ("step average", times.Average(), StepTargetMs), ("step slowest", times.Max(), StepTargetMs));
    }

    [TestMethod]
    public async Task AKeyboardResize_MeetsItsTarget()
    {
        await OpenLargeAsync();
        await CustomizeAsync();

        await WatchKeysAsync("#big .bit-tly-liv", text: true);
        // Widget 25 is one column by two rows.
        await Widget("Widget 25").Locator(".bit-tly-rsz").FocusAsync();
        // The page's render of OnWidgetResize reaches the browser before the announcement's, so each key waits for both.
        var times = new List<double>();
        foreach (var (key, size, said) in new[]
        {
            ("ArrowRight", "2x2", "2 columns by 2 rows."),
            ("ArrowRight", "3x2", "3 columns by 2 rows."),
            ("ArrowUp", "3x1", "3 columns by 1 row."),
        })
        {
            times.Add(await TimedPressAsync(key));
            await Expect(Page.Locator("#big-resized")).ToHaveTextAsync($"w25 {size}");
            await Expect(Page.Locator("#big .bit-tly-liv")).ToContainTextAsync($"Widget 25: {said}");
        }

        Report("Resize", ("step average", times.Average(), StepTargetMs), ("step slowest", times.Max(), StepTargetMs));
    }

    [TestMethod]
    public async Task AWidgetHiddenFromTheKeyboard_MeetsItsTarget()
    {
        await OpenLargeAsync();
        await CustomizeAsync();

        await WatchKeysAsync("#big-layout-list", text: false);
        await Page.GetByRole(AriaRole.Button, new() { Name = "Hide Widget 25" }).FocusAsync();
        var times = new List<double> { await TimedPressAsync("Enter") };
        await Expect(Page.Locator("#big-hidden")).ToHaveTextAsync("w25");
        await Expect(Page.Locator(List)).ToHaveCountAsync(49);
        await Expect(Page.GetByRole(AriaRole.Button, new() { Name = "Hide Widget 26" })).ToBeFocusedAsync();
        times.Add(await TimedPressAsync("Enter"));
        await Expect(Page.Locator("#big-hidden")).ToHaveTextAsync("w25,w26");
        await Expect(Page.Locator(List)).ToHaveCountAsync(48);
        await Expect(Page.GetByRole(AriaRole.Button, new() { Name = "Hide Widget 27" })).ToBeFocusedAsync();

        Report("Hide", ("step average", times.Average(), StepTargetMs), ("step slowest", times.Max(), StepTargetMs));
    }

    [TestMethod]
    public async Task Axe_ADashboardOfFiftyWidgets_StillAndCustomized_HasNoWcagAOrAAViolation()
    {
        await OpenLargeAsync();
        await AssertNoAxeViolationsAsync("#large");

        await CustomizeAsync();
        await AssertNoAxeViolationsAsync("#large");
    }
}