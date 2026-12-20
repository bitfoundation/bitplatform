namespace Bit.BlazorUI.Tests.E2E.Extras;

/// <summary>
/// BitTileLayout's resizing (BL-53 PR 2) on /e2e/tilelayout, in every engine: a tile's handle dragged by the mouse and by
/// a finger, the tile snapping to the cells under the pointer and the app given its spans; Escape putting a tile being
/// resized back; the arrow keys on a handle, the size said and the limits kept; the arrows the way a right-to-left layout
/// reads; and axe scans with a handle focused and a tile being resized.
/// </summary>
/// <remarks>
/// The tiles are the list tly-list, in four columns: A (2 columns) B C (2 rows) / D . . C / E (4 columns) / F; a tile is
/// three columns and two rows at most.
/// </remarks>
[TestClass]
[E2ERetry]
[DoNotParallelize]
public class BitTileLayoutResizeE2ETests : BitSortableE2ETestBase
{
    private const string Url = "/e2e/tilelayout";

    private ILocator Tile(string list, string title) => Page.Locator($"#{list} > [data-bit-srt-item]")
        .Filter(new() { Has = Page.Locator(".bit-tly-ttl", new() { HasTextRegex = new System.Text.RegularExpressions.Regex("^" + System.Text.RegularExpressions.Regex.Escape(title) + "$") }) });

    private ILocator Handle(string list, string title) => Tile(list, title).Locator(".bit-tly-rsz");

    private ILocator Said(string root) => Page.Locator($"#{root} .bit-tly-liv");

    // One cell further, across and down: a cell's width and height, and the gap after it.
    private async Task<(double Across, double Down)> CellStepAsync()
    {
        var b = await BoxAsync(Tile("tly-list", "B"));
        var c = await BoxAsync(Tile("tly-list", "C"));
        var d = await BoxAsync(Tile("tly-list", "D"));
        var a = await BoxAsync(Tile("tly-list", "A"));
        return (c.X - b.X, d.Y - a.Y);
    }

    [TestMethod]
    public async Task Mouse_DragsAHandle_TheTileSnapsToTheCells_AndTheAppHasItsSpans()
    {
        await OpenAsync(Url);
        var (across, down) = await CellStepAsync();
        var before = await BoxAsync(Tile("tly-list", "B"));

        var from = (await BoxAsync(Handle("tly-list", "B"))).Centre;
        await Page.Mouse.MoveAsync((float)from.X, (float)from.Y);
        await Page.Mouse.DownAsync();
        await Page.Mouse.MoveAsync((float)(from.X + across), (float)(from.Y + down), new() { Steps = 12 });
        // Snapped while it goes, before the pointer lets go.
        await Expect(Tile("tly-list", "B")).ToHaveClassAsync(HasClass("bit-tly-rsg"));
        await Page.Mouse.UpAsync();

        await Expect(Page.Locator("#tly-size")).ToHaveTextAsync("B 1x1>2x2 Mouse");
        await Expect(Tile("tly-list", "B")).Not.ToHaveClassAsync(HasClass("bit-tly-rsg"));
        var after = await BoxAsync(Tile("tly-list", "B"));
        Assert.AreEqual(before.Width + across, after.Width, 2, "B is two columns wide.");
        Assert.AreEqual(before.Height + down, after.Height, 2, "B is two rows tall.");
        // A resize is no move.
        await Expect(Page.Locator("#tly-order")).ToHaveTextAsync("A,B,C,D,E,F");
        await Expect(Page.Locator("#tly-move")).ToHaveTextAsync("");
        await Expect(Said("layout")).ToContainTextAsync("B: 2 columns by 2 rows.");
    }

    [TestMethod]
    public async Task Mouse_PastTheLimits_TheTileStopsAtThem()
    {
        await OpenAsync(Url);
        var (across, down) = await CellStepAsync();

        var from = (await BoxAsync(Handle("tly-list", "D"))).Centre;
        await Page.Mouse.MoveAsync((float)from.X, (float)from.Y);
        await Page.Mouse.DownAsync();
        await Page.Mouse.MoveAsync((float)(from.X + across * 3), (float)(from.Y + down * 2), new() { Steps = 12 });
        await Page.Mouse.UpAsync();

        await Expect(Page.Locator("#tly-size")).ToHaveTextAsync("D 1x1>3x2 Mouse");
    }

    [TestMethod]
    public async Task Escape_PutsATileBeingResizedBack()
    {
        await OpenAsync(Url);
        var (across, _) = await CellStepAsync();
        var before = await BoxAsync(Tile("tly-list", "B"));

        var from = (await BoxAsync(Handle("tly-list", "B"))).Centre;
        await Page.Mouse.MoveAsync((float)from.X, (float)from.Y);
        await Page.Mouse.DownAsync();
        await Page.Mouse.MoveAsync((float)(from.X + across), (float)from.Y, new() { Steps = 8 });
        await Expect(Tile("tly-list", "B")).ToHaveClassAsync(HasClass("bit-tly-rsg"));
        await Page.Keyboard.PressAsync("Escape");
        await Page.Mouse.UpAsync();

        await Expect(Tile("tly-list", "B")).Not.ToHaveClassAsync(HasClass("bit-tly-rsg"));
        var after = await BoxAsync(Tile("tly-list", "B"));
        Assert.AreEqual(before.Width, after.Width, 1);
        await Expect(Page.Locator("#tly-size")).ToHaveTextAsync("");
    }

    [TestMethod]
    public async Task Touch_DragsAHandle()
    {
        await OpenAsync(Url);
        var (across, _) = await CellStepAsync();

        var from = (await BoxAsync(Handle("tly-list", "B"))).Centre;
        var to = new Point(from.X + across, from.Y);
        await PointerStepAsync("touch", "start", from);
        await GlideAsync("touch", from, to);
        await PointerStepAsync("touch", "end", to);

        await Expect(Page.Locator("#tly-size")).ToHaveTextAsync("B 1x1>2x1 Touch");
    }

    [TestMethod]
    public async Task Keyboard_ResizesATile_SaysTheSize_AndKeepsTheLimits()
    {
        await OpenAsync(Url);

        await Handle("tly-list", "B").FocusAsync();
        await Page.Keyboard.PressAsync("ArrowRight");
        await Expect(Page.Locator("#tly-size")).ToHaveTextAsync("B 1x1>2x1 Keyboard");
        await Expect(Said("layout")).ToContainTextAsync("B: 2 columns by 1 row.");
        await Page.Keyboard.PressAsync("ArrowDown");
        await Expect(Said("layout")).ToContainTextAsync("B: 2 columns by 2 rows.");

        // Three columns and two rows at most: past them the tile keeps its size, and says it.
        await Page.Keyboard.PressAsync("ArrowRight");
        await Expect(Said("layout")).ToContainTextAsync("B: 3 columns by 2 rows.");
        await Page.Keyboard.PressAsync("ArrowDown");
        await Expect(Page.Locator("#tly-size")).ToHaveTextAsync("B 2x2>3x2 Keyboard");
        await Expect(Said("layout")).ToContainTextAsync("B: 3 columns by 2 rows.");

        // Back down; the handle keeps the focus, and the arrows did not scroll the page.
        await Page.Keyboard.PressAsync("ArrowLeft");
        await Page.Keyboard.PressAsync("ArrowUp");
        await Expect(Said("layout")).ToContainTextAsync("B: 2 columns by 1 row.");
        await Expect(Handle("tly-list", "B")).ToBeFocusedAsync();
        Assert.AreEqual(0, await Page.EvaluateAsync<double>("() => scrollY"));
    }

    [TestMethod]
    public async Task RightToLeft_LeftAddsAColumn()
    {
        await OpenAsync(Url);

        await Handle("tly-rtl-list", "R1").FocusAsync();
        await Page.Keyboard.PressAsync("ArrowLeft");

        await Expect(Said("rtl")).ToContainTextAsync("R1: 2 columns by 1 row.");
        var r1 = await BoxAsync(Tile("tly-rtl-list", "R1"));
        var r2 = await BoxAsync(Tile("tly-rtl-list", "R2"));
        Assert.IsTrue(r1.Width > r2.Width * 1.9, $"R1 is {r1.Width}px wide, R2 {r2.Width}px.");
    }

    [TestMethod]
    public async Task Axe_AHandleFocused_AndATileBeingResized_HasNoWcagAOrAAViolation()
    {
        await OpenAsync(Url);

        await Handle("tly-list", "B").FocusAsync();
        await AssertNoAxeViolationsAsync("#layout");

        var (across, _) = await CellStepAsync();
        var from = (await BoxAsync(Handle("tly-list", "C"))).Centre;
        await Page.Mouse.MoveAsync((float)from.X, (float)from.Y);
        await Page.Mouse.DownAsync();
        await Page.Mouse.MoveAsync((float)(from.X - across), (float)from.Y, new() { Steps = 4 });
        await AssertNoAxeViolationsAsync("#layout");
        await Page.Keyboard.PressAsync("Escape");
        await Page.Mouse.UpAsync();
    }
}