using System.Text.RegularExpressions;

namespace Bit.BlazorUI.Tests.E2E.Extras;

/// <summary>
/// BitTileLayout (BL-53 PR 1) on /e2e/tilelayout, in every engine: the tiles placed in the grid by their order and spans;
/// a tile dragged by its header with the mouse and with a finger, among tiles of different sizes; one moved from the
/// keyboard, told where it is in the grid; the content's own controls keeping their clicks; a right-to-left layout; a
/// disabled one; and axe scans at rest and with a tile picked up.
/// </summary>
/// <remarks>
/// The tiles are the list tly-list. In four columns: A (2 columns) B C (2 rows) / D . . C / E (4 columns) / F.
/// </remarks>
[TestClass]
[E2ERetry]
[DoNotParallelize]
public class BitTileLayoutE2ETests : BitSortableE2ETestBase
{
    private const string Url = "/e2e/tilelayout";

    private ILocator Tile(string list, string title) => Page.Locator($"#{list} > [data-bit-srt-item]")
        .Filter(new() { Has = Page.Locator(".bit-tly-ttl", new() { HasTextRegex = new Regex("^" + Regex.Escape(title) + "$") }) });

    private ILocator Header(string list, string title) => Tile(list, title).Locator(".bit-tly-hdr");

    private ILocator Order => Page.Locator("#tly-order");

    [TestMethod]
    public async Task TheTiles_AreLaidOutByTheirOrderAndSpans()
    {
        await OpenAsync(Url);

        var a = await BoxAsync(Tile("tly-list", "A"));
        var b = await BoxAsync(Tile("tly-list", "B"));
        var c = await BoxAsync(Tile("tly-list", "C"));
        var d = await BoxAsync(Tile("tly-list", "D"));
        var e = await BoxAsync(Tile("tly-list", "E"));

        // A is two columns and a gap wide; C two rows and a gap tall.
        Assert.IsTrue(a.Width > b.Width * 2, $"A is {a.Width}px wide, B {b.Width}px.");
        Assert.IsTrue(c.Height > b.Height * 2, $"C is {c.Height}px tall, B {b.Height}px.");
        // B beside A, C beside B; D under A, at the start of the second row; E under them, the whole row.
        Assert.AreEqual(a.Y, b.Y, 1);
        Assert.IsTrue(b.X > a.X + a.Width && c.X > b.X + b.Width);
        Assert.AreEqual(a.X, d.X, 1);
        Assert.IsTrue(d.Y > a.Y + a.Height);
        Assert.IsTrue(e.Y > c.Y + c.Height && e.Width > a.Width * 1.9);
    }

    [TestMethod]
    public async Task Mouse_DragsATileByItsHeader()
    {
        await OpenAsync(Url);

        await DragAsync((await BoxAsync(Header("tly-list", "B"))).Centre, (await BoxAsync(Header("tly-list", "D"))).Centre);

        await Expect(Order).ToHaveTextAsync("A,C,D,B,E,F");
        await Expect(Page.Locator("#tly-move")).ToHaveTextAsync("B 1>3 Mouse");
    }

    [TestMethod]
    public async Task Mouse_DragsASmallTileOntoAWideOne()
    {
        await OpenAsync(Url);

        // F onto A, the two-column tile at the start: F takes its place.
        await DragAsync((await BoxAsync(Header("tly-list", "F"))).Centre, (await BoxAsync(Header("tly-list", "A"))).Centre);

        await Expect(Order).ToHaveTextAsync("F,A,B,C,D,E");
        await Expect(Page.Locator("#tly-move")).ToHaveTextAsync("F 5>0 Mouse");
    }

    [TestMethod]
    public async Task Mouse_DragsAWideTileOntoASmallOne()
    {
        await OpenAsync(Url);

        // E, the whole-row tile, onto B: it goes before B, and the first row keeps the hole it cannot fill.
        await DragAsync((await BoxAsync(Header("tly-list", "E"))).Centre, (await BoxAsync(Header("tly-list", "B"))).Centre);

        await Expect(Order).ToHaveTextAsync("A,E,B,C,D,F");
        await Expect(Page.Locator("#tly-move")).ToHaveTextAsync("E 4>1 Mouse");
    }
    [TestMethod]
    public async Task Touch_DragsATileByItsHeader()
    {
        await OpenAsync(Url);

        var from = (await BoxAsync(Header("tly-list", "D"))).Centre;
        var to = (await BoxAsync(Header("tly-list", "B"))).Centre;
        await PointerStepAsync("touch", "start", from);
        await Task.Delay(400); // longer than the long press a touch drag starts with
        await GlideAsync("touch", from, to);
        await PointerStepAsync("touch", "end", to);
        await WaitForQuietAsync();

        await Expect(Order).ToHaveTextAsync("A,D,B,C,E,F");
        await Expect(Page.Locator("#tly-move")).ToHaveTextAsync("D 3>1 Touch");
    }

    [TestMethod]
    public async Task Keyboard_MovesATile_AndSaysWhereItIsInTheGrid()
    {
        await OpenAsync(Url);

        await Tile("tly-list", "B").FocusAsync();
        await PressKeyAsync(" ");
        StringAssert.EndsWith(await AnnouncedAsync(), "Row 1, column 3.");
        // Right, past C: B takes the last column of the first row.
        await PressKeyAsync("ArrowRight");
        StringAssert.EndsWith(await AnnouncedAsync(), "Row 1, column 4.");
        await PressKeyAsync(" ");

        await Expect(Order).ToHaveTextAsync("A,C,B,D,E,F");
        await Expect(Page.Locator("#tly-move")).ToHaveTextAsync("B 1>2 Keyboard");
    }

    [TestMethod]
    public async Task TheContentsControls_KeepTheirClicks()
    {
        await OpenAsync(Url);

        await Tile("tly-list", "C").Locator(".tile-button").ClickAsync();

        await Expect(Page.Locator("#tly-clicked")).ToHaveTextAsync("C");
        await Expect(Order).ToHaveTextAsync("A,B,C,D,E,F");
    }

    [TestMethod]
    public async Task RightToLeft_TheTilesFlowFromTheRight_AndTheArrowsFollowTheLayout()
    {
        await OpenAsync(Url);

        var first = await BoxAsync(Tile("tly-rtl-list", "R1"));
        var second = await BoxAsync(Tile("tly-rtl-list", "R2"));
        Assert.IsTrue(second.X < first.X, "The second tile is left of the first.");

        // Left is forward in right to left.
        await Tile("tly-rtl-list", "R1").FocusAsync();
        await PressKeyAsync(" ");
        await PressKeyAsync("ArrowLeft");
        await PressKeyAsync(" ");
        await Expect(Page.Locator("#tly-rtl-order")).ToHaveTextAsync("R2,R1,R3");
    }

    [TestMethod]
    [DataRow(".bit-tly-til")]
    [DataRow(".bit-tly-ttl")]
    public async Task ADisabledLayout_ShowsItsTextInTheDisabledColor_AndAFixedOneDoesNot(string part)
    {
        await OpenAsync(Url);

        var disabled = await DisabledColorAsync();
        var enabled = await ComputedStyleAsync($"#tly {part}", "color");
        Assert.AreNotEqual(disabled, enabled);
        Assert.AreEqual(disabled, await ComputedStyleAsync($"#tly-off {part}", "color"));

        // The list of a layout whose tiles cannot be moved is disabled, but the layout is not.
        await Expect(Page.Locator("#tly-fixed-list")).ToHaveClassAsync(HasClass("bit-dis"));
        Assert.AreEqual(enabled, await ComputedStyleAsync($"#tly-fixed {part}", "color"));
    }

    [TestMethod]
    public async Task ADisabledLayout_MovesNoTile()
    {
        await OpenAsync(Url);

        await DragAsync((await BoxAsync(Header("tly-off-list", "X"))).Centre, (await BoxAsync(Header("tly-off-list", "Y"))).Centre);

        var titles = await Page.Locator("#tly-off-list .bit-tly-ttl").AllTextContentsAsync();
        CollectionAssert.AreEqual(new[] { "X", "Y" }, titles.ToArray());
    }

    [TestMethod]
    public async Task Axe_ALayout_AtRestAndWithATilePickedUp_HasNoWcagAOrAAViolation()
    {
        await OpenAsync(Url);

        await AssertNoAxeViolationsAsync("#layout");

        await Tile("tly-list", "A").FocusAsync();
        await PressKeyAsync(" ");
        await AssertNoAxeViolationsAsync("#layout");
        await PressKeyAsync("Escape");

        await AssertNoAxeViolationsAsync("#rtl");
        await AssertNoAxeViolationsAsync("#disabled");
    }
}