namespace Bit.BlazorUI.Tests.E2E.Extras;

/// <summary>
/// A BitTileLayout of a hundred tiles (BL-53 PR 3) on /e2e/tilelayout/large, in every engine: the measured targets - each
/// key of a keyboard move answered on the page (from the key to the tiles moved in the DOM), and each key of a keyboard
/// resize (from the key to the size said in the layout's live region), timed in the page; and an axe scan of the layout.
/// </summary>
/// <remarks>
/// The tiles are the list big-list, in six columns: Tile 001 to Tile 100, of one to three columns and one or two rows.
/// The targets hold in Server mode, where every key crosses the circuit, and in WebAssembly.
/// </remarks>
[TestClass]
[E2ERetry]
[DoNotParallelize]
public class BitTileLayoutLargeE2ETests : BitSortableE2ETestBase
{
    private const string Url = "/e2e/tilelayout/large";

    // The slowest key of a keyboard move or resize, from the key to what it changed.
    private const double StepTargetMs = 150;

    private ILocator Tile(string title) => Page.Locator("#big-list > [data-bit-srt-item]")
        .Filter(new() { Has = Page.Locator(".bit-tly-ttl", new() { HasTextString = title }) });

    // Times every key pressed in the layout from its keydown to the first change, under the given element, of the kind
    // watched, that follows it.
    private Task WatchKeysAsync(string selector, bool text) => Page.EvaluateAsync(
        """
        ([selector, text]) => {
          const s = window.__tlyKeys = { pending: null, times: [] };
          document.addEventListener('keydown', () => { s.pending = performance.now(); }, true);
          new MutationObserver(() => {
            if (s.pending === null) return;
            s.times.push(performance.now() - s.pending);
            s.pending = null;
          }).observe(document.querySelector(selector), text ? { subtree: true, childList: true, characterData: true } : { subtree: false, childList: true });
        }
        """, new object[] { selector, text });

    private async Task<(double Average, double Slowest)> TimesAsync(int keys)
    {
        var times = await Page.EvaluateAsync<double[]>("() => window.__tlyKeys.times");
        Assert.IsGreaterThanOrEqualTo(keys, times.Length, $"Each of the {keys} keys changed the layout.");
        return (times.Average(), times.Max());
    }

    private static void Report(string what, params (string Name, double Ms, double Target)[] measures)
    {
        var text = string.Join("; ", measures.Select(m => FormattableString.Invariant($"{m.Name} {m.Ms:0} ms (target {m.Target:0})")));
        if (Environment.GetEnvironmentVariable("TILES_PROBE") is "1") Assert.Inconclusive($"{what} [{BrowserName}]: {text}");
        foreach (var m in measures) Assert.IsTrue(m.Ms < m.Target, $"{what}: {text}");
    }

    [TestMethod]
    public async Task AKeyboardMove_MeetsItsTarget()
    {
        await OpenAsync(Url);
        await Expect(Page.Locator("#big-list > [data-bit-srt-item]")).ToHaveCountAsync(100);

        await WatchKeysAsync("#big-list", text: false);
        await Tile("Tile 001").FocusAsync();
        await PressKeyAsync(" ");
        await PressKeyAsync("ArrowRight");
        await PressKeyAsync("ArrowRight");
        await PressKeyAsync("ArrowDown");
        await PressKeyAsync(" ");
        await Expect(Page.Locator("#big-first")).Not.ToHaveTextAsync("Tile 001,Tile 002,Tile 003");

        var (average, slowest) = await TimesAsync(3);
        Report("Move", ("step average", average, StepTargetMs), ("step slowest", slowest, StepTargetMs));
    }

    [TestMethod]
    public async Task AKeyboardResize_MeetsItsTarget()
    {
        await OpenAsync(Url);
        await Expect(Page.Locator("#big-list > [data-bit-srt-item]")).ToHaveCountAsync(100);

        await WatchKeysAsync("#large .bit-tly-liv", text: true);
        await Tile("Tile 050").Locator(".bit-tly-rsz").FocusAsync();
        // The page's render of OnResize reaches the browser before the announcement's, so each key waits for both.
        await Page.Keyboard.PressAsync("ArrowRight");
        await Expect(Page.Locator("#big-resized")).ToHaveTextAsync("Tile 050 2x2");
        await Expect(Page.Locator("#large .bit-tly-liv")).ToContainTextAsync("Tile 050: 2 columns by 2 rows.");
        await Page.Keyboard.PressAsync("ArrowRight");
        await Expect(Page.Locator("#big-resized")).ToHaveTextAsync("Tile 050 3x2");
        await Expect(Page.Locator("#large .bit-tly-liv")).ToContainTextAsync("Tile 050: 3 columns by 2 rows.");
        await Page.Keyboard.PressAsync("ArrowUp");
        await Expect(Page.Locator("#big-resized")).ToHaveTextAsync("Tile 050 3x1");
        await Expect(Page.Locator("#large .bit-tly-liv")).ToContainTextAsync("Tile 050: 3 columns by 1 row.");

        var (average, slowest) = await TimesAsync(3);
        Report("Resize", ("step average", average, StepTargetMs), ("step slowest", slowest, StepTargetMs));
    }

    [TestMethod]
    public async Task Axe_ALayoutOfAHundredTiles_HasNoWcagAOrAAViolation()
    {
        await OpenAsync(Url);
        await Expect(Page.Locator("#big-list > [data-bit-srt-item]")).ToHaveCountAsync(100);

        await AssertNoAxeViolationsAsync("#large");
    }
}