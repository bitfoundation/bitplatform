using System.Text.RegularExpressions;

namespace Bit.BlazorUI.Tests.E2E.Surfaces;

/// <summary>
/// End-to-end tests of the distance every callout keeps from the edges of the screen by default
/// (/e2e/callout/screen-edge), at a phone's viewport: a menu, a confirm, a drop menu, a date picker and a plain callout
/// opened from a trigger flush against either side edge, in both reading directions; a callout that asks for no padding;
/// and the ones too wide or too tall for the padding, which give it up rather than being pushed off the screen.
/// The distance an explicit CollisionPadding keeps is covered by BitCalloutE2ETests.
/// </summary>
[TestClass]
[E2ERetry]
public class BitCalloutScreenEdgeE2ETests : E2ETestBase
{
    private const string Url = "/e2e/callout/screen-edge";
    private const int Width = 402;
    private const int Height = 800;
    private const double Padding = 8;

    private static readonly Regex Identity = new(@"^(none|matrix\(1, 0, 0, 1, 0, 0\))$");

    protected override BrowserNewContextOptions? ContextOptions => new() { ViewportSize = new() { Width = Width, Height = Height } };

    // The edges of the one open callout: the last of the parts in the holder it is relocated into.
    private async Task<double[]> OpenAndMeasureAsync(string trigger)
    {
        await Page.Locator(trigger).ClickAsync();

        var callout = Page.Locator("[data-bit-callout-holder] > :last-child");
        await Expect(callout).ToBeVisibleAsync();
        await Expect(callout).ToHaveCSSAsync("transform", Identity);

        return await callout.EvaluateAsync<double[]>("el => { const r = el.getBoundingClientRect(); return [r.left, r.right, r.top, r.bottom]; }");
    }

    private static IEnumerable<object[]> TriggersAtTheEdges =>
        from trigger in new[] { "#mnb button", "#pcf-trigger", "#drm button", "#dtp input", "#clo-trigger" }
        from edge in new[] { "left", "right" }
        from rtl in new[] { false, true }
        // A date picker is placed before its month pane has collapsed for a screen this narrow, as a callout wider
        // than the screen, so on the right it is not placed against that edge at all.
        where trigger != "#dtp input" || edge == "left"
        select new object[] { trigger, edge, rtl };

    [TestMethod]
    [DynamicData(nameof(TriggersAtTheEdges))]
    public async Task ByDefault_ACalloutKeepsTheSameDistanceFromEitherSideOfTheScreen(string trigger, string edge, bool rtl)
    {
        await OpenAsync($"{Url}?edge={edge}&rtl={rtl}");

        var box = await OpenAndMeasureAsync(trigger);

        Assert.AreEqual(Padding, edge == "left" ? box[0] : Width - box[1], 0.5, $"From the {edge} edge ({box[0]} to {box[1]} of {Width}).");
    }

    [TestMethod]
    public async Task ACollisionPaddingOfZero_LetsTheCalloutGoUpToTheEdge()
    {
        await OpenAsync($"{Url}?edge=left");

        var box = await OpenAndMeasureAsync("#flush-trigger");

        Assert.AreEqual(0, box[0], 0.5, "On the edge its anchor is on.");
    }

    [TestMethod]
    [DataRow("left")]
    [DataRow("right")]
    public async Task ACalloutTooWideForThePadding_StaysWholeOnTheScreen(string edge)
    {
        await OpenAsync($"{Url}?edge={edge}");

        var box = await OpenAndMeasureAsync("#wide-trigger");

        Assert.IsGreaterThan(Width - 2 * Padding, box[1] - box[0], "It is not too wide for the padding, so this tests nothing.");
        Assert.IsGreaterThanOrEqualTo(0, box[0], $"Past the left edge ({box[0]} to {box[1]}).");
        Assert.IsLessThanOrEqualTo(Width, box[1], $"Past the right edge ({box[0]} to {box[1]}).");
    }

    [TestMethod]
    public async Task ACalloutTooTallForThePadding_StaysWholeOnTheScreen()
    {
        await OpenAsync($"{Url}?edge=left");

        var box = await OpenAndMeasureAsync("#tall-trigger");

        Assert.IsGreaterThan(Height - 2 * Padding, box[3] - box[2], "It is not too tall for the padding, so this tests nothing.");
        Assert.IsGreaterThanOrEqualTo(0, box[2], $"Past the top edge ({box[2]} to {box[3]}).");
        Assert.IsLessThanOrEqualTo(Height, box[3], $"Past the bottom edge ({box[2]} to {box[3]}).");
    }
}
