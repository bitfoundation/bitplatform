using System.Text.RegularExpressions;

namespace Bit.BlazorUI.Tests.E2E.Extras;

/// <summary>
/// End-to-end tests of the editing of BitResourceTimeline in a real browser: a bar moved in time and to another row and
/// resized by either edge with the real mouse, the same with the keyboard (Alt and Alt+Shift with the arrows) and what the
/// live region says of each, a locked bar, an edit the page refuses and one AllowOverlap refuses, a bar drawn on empty
/// content, copy and paste, delete (accepted and refused), and the public methods that change the bars. Every edit is
/// checked where the page sees it: what OnAllocationChanging was asked, what OnAllocationChanged reported and the Config's
/// own allocation, which the timeline updates in place.
/// </summary>
[TestClass]
[E2ERetry]
public class BitResourceTimelineEditingE2ETests : BitResourceTimelineE2ETestBase
{
    private const string EditingPage = "/e2e/resource-timeline/editing";

    private ILocator Root => Page.Locator("#rte");

    private ILocator Viewport => Root.Locator(".bit-rtm-vpt");

    private ILocator LiveRegion => Root.Locator(".bit-rtm-lvr");

    private ILocator Bar(string id) => BarOf(Root, id);

    private ILocator Allocation(string id) => Page.Locator($"#alloc-{id}");

    private async Task OpenEditingAsync()
    {
        await OpenAsync(EditingPage);
        await Expect(Bar("e1")).ToBeAttachedAsync();
        await WaitForLoadedAsync(Root);
    }

    private Task<(float X, float Y)> PointAsync(double hours, int row) => ContentPointAsync(Root, hours, row);

    private async Task<(float X, float Y)> BarPointAsync(string id, double fromStart)
    {
        var box = await BoxAsync(Bar(id));
        return ((float)(box.X + fromStart), box.Y + box.Height / 2);
    }

    private Task<(float X, float Y)> BarCenterAsync(string id) => CenterAsync(Bar(id));

    // Puts the keyboard focus on the first bar of the given row: ArrowUp (from no focus, or as often as there are rows)
    // lands on the first row, Home on its first bar, and each ArrowDown on the nearest bar of the row below.
    private async Task FocusBarAsync(int row, string announced)
    {
        await Viewport.FocusAsync();
        for (var i = 0; i < 3; i++) await Page.Keyboard.PressAsync("ArrowUp");
        await Page.Keyboard.PressAsync("Home");
        for (var i = 0; i < row; i++) await Page.Keyboard.PressAsync("ArrowDown");
        await Expect(LiveRegion).ToHaveTextAsync(new Regex($"^{Regex.Escape(announced)}"));
    }

    // ---------------------------------------------------------------- pointer

    [TestMethod]
    public async Task Editing_AdvertisesItsShortcuts_AndShowsWhatAPressWouldDo()
    {
        await OpenEditingAsync();

        await Expect(Viewport).ToHaveAttributeAsync("aria-keyshortcuts",
            "ArrowLeft ArrowRight ArrowUp ArrowDown Home End PageUp PageDown Enter Escape"
            + " Alt+ArrowLeft Alt+ArrowRight Alt+ArrowUp Alt+ArrowDown Alt+Shift+ArrowLeft Alt+Shift+ArrowRight Alt+Shift+ArrowUp Alt+Shift+ArrowDown"
            + " Control+c Control+v Meta+c Meta+v Delete Backspace");

        // the cursor says move over the middle of a bar and resize over its edges; a locked bar is neither
        var surface = Root.Locator(".bit-rtm-srf");
        var middle = await BarCenterAsync("e1");
        await Page.Mouse.MoveAsync(middle.X, middle.Y);
        await Expect(surface).ToHaveCSSAsync("cursor", "move");

        var edge = await BarPointAsync("e1", 2 * PixelsPerHour - 2);
        await Page.Mouse.MoveAsync(edge.X, edge.Y);
        await Expect(surface).ToHaveCSSAsync("cursor", "ew-resize");

        var locked = await BarCenterAsync("e3");
        await Page.Mouse.MoveAsync(locked.X, locked.Y);
        await Expect(surface).Not.ToHaveCSSAsync("cursor", new Regex("^(move|ew-resize)$"));
    }

    [TestMethod]
    public async Task Move_DraggingABarAlongItsRow_MovesItBySnappedSteps_AndUpdatesTheAppsInstance()
    {
        await OpenEditingAsync();
        var before = await BoxAsync(Bar("e1"));

        // an hour and a few pixels later: snapped to the 15 minutes of EditSnapMinutes
        await DragAsync(await BarCenterAsync("e1"), (float)PixelsPerHour + 4, 0);

        await Expect(Page.Locator("#changing")).ToHaveTextAsync("Move|r1|10 01:00|10 03:00|e1|r1|10 02:00|10 04:00");
        await Expect(Page.Locator("#changed")).ToHaveTextAsync("e1|r1|10 02:00|10 04:00");
        await Expect(Page.Locator("#changed-count")).ToHaveTextAsync("1");
        await Expect(Allocation("e1")).ToHaveTextAsync("e1|r1|10 02:00|10 04:00");
        await WaitForCloseToAsync(async () => (await BoxAsync(Bar("e1"))).X - before.X, PixelsPerHour);
        // a drag is no click: it leaves the selection as it was
        await Expect(Page.Locator("#sel")).ToHaveTextAsync("");
    }

    [TestMethod]
    public async Task Move_DraggingABarToAnotherRow_ChangesItsResource()
    {
        await OpenEditingAsync();
        var before = await BoxAsync(Bar("e1"));

        // down past Bob's row into Carol's, where nothing overlaps it
        await DragAsync(await BarCenterAsync("e1"), 0, (float)(2 * RowHeight));

        await Expect(Page.Locator("#changed")).ToHaveTextAsync("e1|r3|10 01:00|10 03:00");
        await Expect(Page.Locator("#changing")).ToHaveTextAsync("Move|r1|10 01:00|10 03:00|e1|r3|10 01:00|10 03:00");
        await Expect(Allocation("e1")).ToHaveTextAsync("e1|r3|10 01:00|10 03:00");
        await WaitForCloseToAsync(async () => (await BoxAsync(Bar("e1"))).Y - before.Y, 2 * RowHeight);
    }

    [TestMethod]
    public async Task Resize_DraggingEitherEdge_ChangesThatEnd()
    {
        await OpenEditingAsync();

        // the end edge, half an hour later
        await DragAsync(await BarPointAsync("e1", 2 * PixelsPerHour - 2), (float)(PixelsPerHour / 2), 0);
        await Expect(Page.Locator("#changing")).ToHaveTextAsync("Resize|r1|10 01:00|10 03:00|e1|r1|10 01:00|10 03:30");
        await Expect(Page.Locator("#changed")).ToHaveTextAsync("e1|r1|10 01:00|10 03:30");
        await WaitForCloseToAsync(async () => (await BoxAsync(Bar("e1"))).Width, 2.5 * PixelsPerHour);

        // the start edge, an hour earlier
        await DragAsync(await BarPointAsync("e1", 2), (float)-PixelsPerHour, 0);
        await Expect(Page.Locator("#changed")).ToHaveTextAsync("e1|r1|10 00:00|10 03:30");
        await Expect(Allocation("e1")).ToHaveTextAsync("e1|r1|10 00:00|10 03:30");
        await Expect(Page.Locator("#changed-count")).ToHaveTextAsync("2");
    }

    [TestMethod]
    public async Task Move_AnEditThePageRefuses_PutsTheBarBack()
    {
        await OpenEditingAsync();
        await Page.Locator("#chk-refuse").CheckAsync();
        var before = await BoxAsync(Bar("e1"));

        await DragAsync(await BarCenterAsync("e1"), (float)PixelsPerHour, 0);

        await Expect(Page.Locator("#changing-count")).ToHaveTextAsync("1");
        await Expect(Page.Locator("#changing")).ToHaveTextAsync("Move|r1|10 01:00|10 03:00|e1|r1|10 02:00|10 04:00");
        await WaitForCloseToAsync(async () => (await BoxAsync(Bar("e1"))).X, before.X);
        await Expect(Page.Locator("#changed-count")).ToHaveTextAsync("0");
        // the app's instance, previewed for the handler, is put back as well
        await Page.Locator("#btn-render").ClickAsync();
        await Expect(Allocation("e1")).ToHaveTextAsync("e1|r1|10 01:00|10 03:00");
    }

    [TestMethod]
    public async Task Locked_ALockedBar_NeitherDragsNorMovesFromTheKeyboard()
    {
        await OpenEditingAsync();
        var before = await BoxAsync(Bar("e3"));

        await DragAsync(await BarCenterAsync("e3"), (float)PixelsPerHour, 0);
        await NextFramesAsync();
        await Expect(Page.Locator("#changing-count")).ToHaveTextAsync("0");
        Assert.AreEqual(before.X, (await BoxAsync(Bar("e3"))).X, 0.5);

        await FocusBarAsync(2, "Carol: Frozen");
        await Page.Keyboard.PressAsync("Alt+ArrowRight");
        await Expect(LiveRegion).ToHaveTextAsync(new Regex("^Bar is locked ?$"));
        await Expect(Page.Locator("#changing-count")).ToHaveTextAsync("0");
        await Expect(Allocation("e3")).ToHaveTextAsync("e3|r3|10 05:00|10 07:00");
    }

    // ---------------------------------------------------------------- keyboard

    [TestMethod]
    public async Task Keyboard_AltArrowsMoveAndResizeTheFocusedBar_AndTheLiveRegionSaysWhere()
    {
        await OpenEditingAsync();
        await FocusBarAsync(0, "Alice: Design");

        await Page.Keyboard.PressAsync("Alt+ArrowRight");
        await Expect(Page.Locator("#changed")).ToHaveTextAsync("e1|r1|10 01:15|10 03:15");
        await Expect(LiveRegion).ToHaveTextAsync(new Regex($"^Moved: {Clock("Mar 10, 01:15 AM")} to {Clock("Mar 10, 03:15 AM")} ?$"));

        await Page.Keyboard.PressAsync("Alt+Shift+ArrowRight");
        await Expect(Page.Locator("#changed")).ToHaveTextAsync("e1|r1|10 01:15|10 03:30");
        await Expect(Page.Locator("#changing")).ToHaveTextAsync(new Regex(@"^Resize\|"));
        await Expect(LiveRegion).ToHaveTextAsync(new Regex($"^Resized: {Clock("Mar 10, 01:15 AM")} to {Clock("Mar 10, 03:30 AM")} ?$"));

        await Page.Keyboard.PressAsync("Alt+Shift+ArrowUp");
        await Expect(Page.Locator("#changed")).ToHaveTextAsync("e1|r1|10 01:00|10 03:30");

        // to the next row, Bob's, whose 02:00-04:00 it overlaps: overlap is allowed here
        await Page.Keyboard.PressAsync("Alt+ArrowDown");
        await Expect(Page.Locator("#changed")).ToHaveTextAsync("e1|r2|10 01:00|10 03:30");
        await Expect(LiveRegion).ToHaveTextAsync(new Regex($"^Moved to Bob: {Clock("Mar 10, 01:00 AM")} to {Clock("Mar 10, 03:30 AM")} ?$"));
        await Expect(Allocation("e1")).ToHaveTextAsync("e1|r2|10 01:00|10 03:30");
        await Expect(Page.Locator("#changed-count")).ToHaveTextAsync("4");
        await Expect(Viewport).ToBeFocusedAsync();
    }

    [TestMethod]
    public async Task Keyboard_AnEditRefusedByThePageOrByAnOverlap_IsAnnounced_AndUndone()
    {
        await OpenEditingAsync();
        await Page.Locator("#chk-refuse").CheckAsync();
        await FocusBarAsync(0, "Alice: Design");

        await Page.Keyboard.PressAsync("Alt+ArrowRight");
        await Expect(LiveRegion).ToHaveTextAsync(new Regex("^Edit refused ?$"));
        await Expect(Page.Locator("#changing-count")).ToHaveTextAsync("1");
        await Page.Locator("#btn-render").ClickAsync();
        await Expect(Allocation("e1")).ToHaveTextAsync("e1|r1|10 01:00|10 03:00");

        await Page.Locator("#chk-refuse").UncheckAsync();
        await Page.Locator("#chk-no-overlap").CheckAsync();
        await Expect(Page.Locator("#overlap")).ToHaveTextAsync("refused");
        await FocusBarAsync(0, "Alice: Design");

        // Bob's row holds 02:00-04:00: the move never reaches the page
        await Page.Keyboard.PressAsync("Alt+ArrowDown");
        await Expect(LiveRegion).ToHaveTextAsync(new Regex("^Edit refused: overlaps another allocation ?$"));
        await Expect(Page.Locator("#changing-count")).ToHaveTextAsync("1");
        await Expect(Allocation("e1")).ToHaveTextAsync("e1|r1|10 01:00|10 03:00");
        await Expect(Page.Locator("#changed-count")).ToHaveTextAsync("0");
    }

    // ---------------------------------------------------------------- create, copy, paste, delete

    [TestMethod]
    public async Task Create_DraggingOverEmptyContent_DrawsABarThePageCreates()
    {
        await OpenEditingAsync();

        // Carol's row from 09:00 to 11:00
        await DragAsync(await PointAsync(9, 2), (float)(2 * PixelsPerHour), 0);

        await Expect(Page.Locator("#creating")).ToHaveTextAsync("r3|10 09:00|10 11:00");
        await Expect(Page.Locator("#creating-count")).ToHaveTextAsync("1");
        await Expect(Bar("new-1")).ToBeVisibleAsync();
        await WaitForCloseToAsync(async () => (await BoxAsync(Bar("new-1"))).Width, 2 * PixelsPerHour);
        await Expect(Page.Locator("#changed")).ToHaveTextAsync("new-1|r3|10 09:00|10 11:00");
        await Expect(Allocation("new-1")).ToHaveTextAsync("new-1|r3|10 09:00|10 11:00");
        // drawing selects nothing: a marquee is what EmptyDragAction Create replaces
        await Expect(Page.Locator("#sel")).ToHaveTextAsync("");
    }

    [TestMethod]
    public async Task CopyPaste_CtrlCAndCtrlV_AskThePageForCopies_AndDrawThem()
    {
        await OpenEditingAsync();
        await FocusBarAsync(1, "Bob: Build");
        await Page.Keyboard.PressAsync("Enter");
        await Expect(Page.Locator("#sel")).ToHaveTextAsync("e2");

        await Page.Keyboard.PressAsync("Control+c");
        await Expect(LiveRegion).ToHaveTextAsync(new Regex("^Copied 1 ?$"));

        await Page.Keyboard.PressAsync("Control+v");
        await Expect(Page.Locator("#copying")).ToHaveTextAsync("e2|15|r2");
        await Expect(LiveRegion).ToHaveTextAsync(new Regex("^Pasted 1 ?$"));
        await Expect(Bar("copy-1")).ToBeVisibleAsync();
        await Expect(Allocation("copy-1")).ToHaveTextAsync("copy-1|r2|10 02:15|10 04:15");
        var original = await BoxAsync(Bar("e2"));
        await WaitForCloseToAsync(async () => (await BoxAsync(Bar("copy-1"))).X - original.X, PixelsPerHour / 4);
    }

    [TestMethod]
    public async Task Delete_DeleteRemovesTheSelectedBars_UnlessThePageRefuses()
    {
        await OpenEditingAsync();

        await Page.Locator("#chk-refuse-delete").CheckAsync();
        await Page.Mouse.ClickAsync((await BarCenterAsync("e2")).X, (await BarCenterAsync("e2")).Y);
        await Expect(Page.Locator("#sel")).ToHaveTextAsync("e2");
        await Page.Keyboard.PressAsync("Delete");
        await Expect(Page.Locator("#deleting")).ToHaveTextAsync("e2");
        await Expect(LiveRegion).ToHaveTextAsync(new Regex("^Delete refused ?$"));
        await Expect(Bar("e2")).ToBeVisibleAsync();

        await Page.Locator("#chk-refuse-delete").UncheckAsync();
        await Viewport.FocusAsync();
        await Page.Keyboard.PressAsync("Backspace");
        await Expect(LiveRegion).ToHaveTextAsync(new Regex("^Deleted 1 ?$"));
        await Expect(Page.Locator("#deleting-count")).ToHaveTextAsync("2");
        await Expect(Bar("e2")).ToHaveCountAsync(0);
        await Expect(Allocation("e2")).ToHaveCountAsync(0);
        await Expect(Page.Locator("#sel")).ToHaveTextAsync("");
    }

    // ---------------------------------------------------------------- public methods

    [TestMethod]
    public async Task Api_UpsertRemoveAndReload_ChangeTheDrawnBars()
    {
        await OpenEditingAsync();

        await Page.Locator("#btn-upsert").ClickAsync();
        await Expect(Bar("e9")).ToBeVisibleAsync();
        var root = await BoxAsync(Root);
        await WaitForCloseToAsync(async () => (await BoxAsync(Bar("e2"))).X - root.X, AxisWidth + 8 * PixelsPerHour);
        await WaitForCloseToAsync(async () => (await BoxAsync(Bar("e9"))).Width, 2 * PixelsPerHour);

        await Page.Locator("#btn-remove").ClickAsync();
        await Expect(Bar("e1")).ToHaveCountAsync(0);
        // the others stay where they are
        await Expect(Root.Locator("[data-bar-id]")).ToHaveCountAsync(3);
        await Expect(Bar("e3")).ToBeVisibleAsync();
        await WaitForCloseToAsync(async () => (await BoxAsync(Bar("e2"))).X - root.X, AxisWidth + 8 * PixelsPerHour);
    }

    [TestMethod]
    public async Task Api_ReloadAfterAnInPlaceChange_DrawsTheChangedBar()
    {
        await OpenEditingAsync();
        var root = await BoxAsync(Root);

        await Page.Locator("#btn-reload").ClickAsync();

        await WaitForCloseToAsync(async () => (await BoxAsync(Bar("e1"))).X - root.X, AxisWidth + 9 * PixelsPerHour);
        await WaitForCloseToAsync(async () => (await BoxAsync(Bar("e1"))).Width, PixelsPerHour);
        await Expect(Bar("e2")).ToBeVisibleAsync();
    }

    // ---------------------------------------------------------------- accessibility

    [TestMethod]
    public async Task Axe_EachSection_HasNoWcagAOrAAViolation()
    {
        await OpenEditingAsync();
        await AssertNoAxeViolationsAsync("#editing");
    }
}
