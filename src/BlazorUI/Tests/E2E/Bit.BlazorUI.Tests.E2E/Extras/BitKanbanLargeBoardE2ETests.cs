using System.Diagnostics;

namespace Bit.BlazorUI.Tests.E2E.Extras;

/// <summary>
/// A BitKanban of a thousand cards (BL-52 PR 6) on /e2e/kanban/large, in every engine: paged (ItemsPerColumn 25), the
/// board draws a page a column and Show more draws the next, focusing the first of them; and the measured targets, paged
/// and with every card drawn (?all=1) - each key of a keyboard move answered on the page (from the key to the cards moved
/// in the DOM, timed in the page), and a search narrowing the board to one card.
/// </summary>
/// <remarks>
/// The columns' lists are big-c0 to big-c4; Card 0001 to Card 1000 are dealt to them in turn, so Column 1 holds Card 0001,
/// Card 0006, Card 0011, ... The targets hold in Server mode, where every step crosses the circuit, and in WebAssembly.
/// </remarks>
[TestClass]
[E2ERetry]
[DoNotParallelize]
public class BitKanbanLargeBoardE2ETests : BitSortableE2ETestBase
{
    private const string Url = "/e2e/kanban/large";

    // The slowest key of a keyboard move, from the key to the cards it moved; and the time from typing a search, or
    // pressing Show more, to the board showing what it found.
    private const double StepTargetMs = 150;
    private const double SearchTargetMs = 500;

    private ILocator Cards(string listId) => Page.Locator($"#{listId} > [data-bit-srt-item]");

    // Times every key pressed on the board from its keydown to the first change of the board's children that follows it:
    // the render that moves the cards, which a .NET round trip comes before.
    private Task WatchKeysAsync() => Page.EvaluateAsync(
        """
        () => {
          const s = window.__kbnKeys = { pending: null, times: [] };
          document.addEventListener('keydown', () => { s.pending = performance.now(); }, true);
          new MutationObserver(() => {
            if (s.pending === null) return;
            s.times.push(performance.now() - s.pending);
            s.pending = null;
          }).observe(document.getElementById('big'), { subtree: true, childList: true });
        }
        """);

    private async Task<(double Average, double Slowest)> KeyboardMoveAsync()
    {
        await WatchKeysAsync();
        await Item("big-c0", "Card 0001").FocusAsync();
        await PressKeyAsync(" ");
        await PressKeyAsync("ArrowRight");
        await PressKeyAsync("ArrowDown");
        await PressKeyAsync("ArrowDown");
        await PressKeyAsync(" ");
        await Expect(Page.Locator("#big-moved")).ToHaveTextAsync("Card 0001:c2");

        var times = await Page.EvaluateAsync<double[]>("() => window.__kbnKeys.times");
        Assert.IsGreaterThanOrEqualTo(3, times.Length, "Every arrow moved the card.");
        return (times.Average(), times.Max());
    }

    private async Task<double> SearchAsync()
    {
        var watch = Stopwatch.StartNew();
        await Page.Locator("#big .bit-kbn-sch input").FillAsync("Card 0999");
        await Expect(Page.Locator("#big [data-bit-srt-item]")).ToHaveCountAsync(1);
        watch.Stop();
        await Expect(Cards("big-c3")).ToHaveTextAsync(["Card 0999"]);
        return watch.Elapsed.TotalMilliseconds;
    }

    private static void Report(string what, params (string Name, double Ms, double Target)[] measures)
    {
        var text = string.Join("; ", measures.Select(m => FormattableString.Invariant($"{m.Name} {m.Ms:0} ms (target {m.Target:0})")));
        if (Environment.GetEnvironmentVariable("KANBAN_PROBE") is "1") Assert.Inconclusive($"{what} [{BrowserName}]: {text}");
        foreach (var m in measures) Assert.IsTrue(m.Ms < m.Target, $"{what}: {text}");
    }

    [TestMethod]
    public async Task Paged_TheBoardDrawsAPageAColumn_AndShowMoreDrawsTheNext_FocusingTheFirst()
    {
        await OpenAsync(Url);

        await Expect(Page.Locator("#big [data-bit-srt-item]")).ToHaveCountAsync(125);
        await Expect(Page.Locator("#big [data-bit-kbn-column='c1'] .bit-kbn-cnt")).ToHaveTextAsync("200");
        var more = Page.Locator("#big [data-bit-kbn-column='c1'] .bit-kbn-mor");
        await Expect(more).ToHaveTextAsync("Show 25 more");

        var watch = Stopwatch.StartNew();
        await more.ClickAsync();
        await Expect(Cards("big-c0")).ToHaveCountAsync(50);
        watch.Stop();

        // The 26th card of Column 1 is Card 0126.
        await Expect(Page.Locator(":focus")).ToHaveTextAsync("Card 0126");
        Report("Show more", ("drawn", watch.Elapsed.TotalMilliseconds, SearchTargetMs));
    }

    [TestMethod]
    public async Task Paged_AKeyboardMove_AndASearch_MeetTheirTargets()
    {
        await OpenAsync(Url);

        var (average, slowest) = await KeyboardMoveAsync();
        var search = await SearchAsync();
        Report("Paged", ("step average", average, StepTargetMs), ("step slowest", slowest, StepTargetMs), ("search", search, SearchTargetMs));
    }

    [TestMethod]
    public async Task EveryCardDrawn_AKeyboardMove_AndASearch_MeetTheirTargets()
    {
        await OpenAsync(Url + "?all=1");
        await Expect(Page.Locator("#big [data-bit-srt-item]")).ToHaveCountAsync(1000);

        var (average, slowest) = await KeyboardMoveAsync();
        var search = await SearchAsync();
        Report("Every card drawn", ("step average", average, StepTargetMs), ("step slowest", slowest, StepTargetMs), ("search", search, SearchTargetMs));
    }

    [TestMethod]
    public async Task Axe_ALargeBoard_WithMoreToShow_HasNoWcagAOrAAViolation()
    {
        await OpenAsync(Url);
        await Expect(Page.Locator("#big .bit-kbn-mor")).ToHaveCountAsync(5);

        await AssertNoAxeViolationsAsync("#large");
    }
}
