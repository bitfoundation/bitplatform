using System.Text.RegularExpressions;

namespace Bit.BlazorUI.Tests.E2E.Surfaces;

/// <summary>
/// End-to-end tests of the distance every callout keeps from the edges of the screen by default
/// (/e2e/callout/screen-edge), at a phone's viewport: a menu, a confirm, a drop menu, the date pickers, a dropdown and a plain
/// callout opened from a trigger flush against either side edge, in both reading directions; a callout that asks for no padding;
/// the ones too wide or too tall for the padding, which give it up rather than being pushed off the screen or over
/// their anchor; and a menu opened at a point within the padding, which is slid rather than cut short.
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
        from trigger in new[] { "#mnb button", "#pcf-trigger", "#drm button", "#dtp input", "#dtrp input", "#ddl [role=combobox]", "#clo-trigger" }
        from edge in new[] { "left", "right" }
        from rtl in new[] { false, true }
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
    public async Task ACollisionPaddingOfZero_StillLeavesAGapAtTheRightEdge()
    {
        await OpenAsync($"{Url}?edge=right");

        var box = await OpenAndMeasureAsync("#flush-trigger");

        Assert.AreEqual(Width - 3, box[1], 0.5);
    }

    [TestMethod]
    public async Task PlacementParametersChangedWhileOpen_MoveTheOpenCallout()
    {
        await OpenAsync($"{Url}?edge=left");

        var before = await OpenAndMeasureAsync("#flush-trigger");
        await Page.Locator("#flush-change").ClickAsync();

        var callout = Page.Locator("[data-bit-callout-holder] > :last-child");
        await Expect(callout).ToHaveCSSAsync("left", "24px");
        var top = await callout.EvaluateAsync<double>("el => el.getBoundingClientRect().top");
        Assert.AreEqual(before[2] + 10, top, 0.5, "The gap.");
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
    [DataRow("left")]
    [DataRow("right")]
    public async Task ACalloutTooWideForTheScreen_StartsAtItsLeftEdge(string edge)
    {
        await OpenAsync($"{Url}?edge={edge}");

        var box = await OpenAndMeasureAsync("#over-trigger");

        Assert.IsGreaterThan(Width, box[1] - box[0], "It is not too wide for the screen, so this tests nothing.");
        Assert.AreEqual(0, box[0], 0.5, "It is pushed further off the far edge by the padding at the near one.");
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("all=true")]
    [DataRow("noflip=true")]
    public async Task ACalloutThatFitsBelowItsAnchorOnlyWithoutThePadding_StaysOffTheAnchor(string query)
    {
        await OpenAsync($"{Url}?{query}");

        var box = await OpenAndMeasureAsync("#snug-trigger");
        var anchor = (await Page.Locator("#snug-trigger").BoundingBoxAsync())!;

        Assert.IsGreaterThanOrEqualTo(anchor.Y + anchor.Height, box[2], "Over its anchor.");
        Assert.IsGreaterThan(Height - Padding, box[3], "It fits along with the padding, so this tests nothing.");
        Assert.IsLessThanOrEqualTo(Height, box[3], $"Past the bottom edge ({box[2]} to {box[3]}).");
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task ACalloutThatFitsBesideItsAnchorOnlyWithoutThePadding_StaysOffTheAnchor(bool noFlip)
    {
        await OpenAsync($"{Url}?edge=left&noflip={noFlip}");

        var box = await OpenAndMeasureAsync("#beside-trigger");
        var anchor = (await Page.Locator("#beside-trigger").BoundingBoxAsync())!;

        Assert.IsGreaterThanOrEqualTo(anchor.X + anchor.Width, box[0], "Over its anchor.");
        Assert.IsGreaterThan(Width - Padding, box[1], "It fits along with the padding, so this tests nothing.");
        Assert.IsLessThanOrEqualTo(Width, box[1], $"Past the right edge ({box[0]} to {box[1]}).");
    }

    [TestMethod]
    [DataRow("#point-top")]
    [DataRow("#point-bottom")]
    public async Task AMenuOpenedAtAPointWithinThePadding_IsSlidRatherThanCutShort(string trigger)
    {
        await OpenAsync($"{Url}?edge=left");
        var whole = await OpenAndMeasureAsync("#point-middle");

        await OpenAsync($"{Url}?edge=left");
        var box = await OpenAndMeasureAsync(trigger);

        Assert.AreEqual(whole[3] - whole[2], box[3] - box[2], 0.5, "It is cut short.");
        Assert.IsGreaterThanOrEqualTo(Padding, box[2], "Within the padding at the top.");
        Assert.IsLessThanOrEqualTo(Height - Padding, box[3], "Within the padding at the bottom.");
    }

    [TestMethod]
    [DataRow(786)]
    [DataRow(797)]
    [DataRow(798)]
    [DataRow(799)]
    [DataRow(800)]
    public async Task ACalloutTooTallForThePadding_StaysWholeOnTheScreen(int height)
    {
        await OpenAsync($"{Url}?edge=left&tall={height}");

        var box = await OpenAndMeasureAsync("#tall-trigger");

        Assert.IsGreaterThan(Height - 2 * Padding, box[3] - box[2], "It is not too tall for the padding, so this tests nothing.");
        Assert.IsGreaterThanOrEqualTo(0, box[2], $"Past the top edge ({box[2]} to {box[3]}).");
        Assert.IsLessThanOrEqualTo(Height, box[3], $"Past the bottom edge ({box[2]} to {box[3]}).");
    }

    [TestMethod]
    public async Task ACalloutTooTallForTheScreen_StartsAtItsTopEdge()
    {
        await OpenAsync($"{Url}?edge=left&tall=850");

        var box = await OpenAndMeasureAsync("#tall-trigger");

        Assert.IsGreaterThan(Height, box[3] - box[2], "It is not too tall for the screen, so this tests nothing.");
        Assert.AreEqual(2, box[2], 0.5, "Not where a callout taller than the screen starts.");
    }
}
