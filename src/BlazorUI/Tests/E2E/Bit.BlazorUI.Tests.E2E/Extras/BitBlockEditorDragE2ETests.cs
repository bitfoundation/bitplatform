using System.Text.RegularExpressions;

namespace Bit.BlazorUI.Tests.E2E.Extras;

/// <summary>
/// End-to-end tests of dragging blocks with the pointer in BitBlockEditor on <c>/e2e/block-editor</c> (BL-49 §11), on
/// BitSortable's browser layer: a block picked up by its grip moves in the document as the pointer goes, along its list,
/// into a list of children and out of one; the drop is one step Ctrl+Z takes back and selects the block; Escape and a
/// release outside the document put it back; and a click on the grip still opens the block menu, and a press in a text
/// dragged across blocks still selects them, once the lists are registered with the layer.
/// </summary>
[TestClass]
[E2ERetry]
public class BitBlockEditorDragE2ETests : E2ETestBase
{
    private const string Route = "/e2e/block-editor";
    private const string Initial = "# Title\n\n- one\n  - one.a\n- two\n\nlast";

    private ILocator Editor => Page.Locator("#bke-drg");

    private ILocator Hosts => Page.Locator("#bke-drg .bit-bke-txt");

    private ILocator Selected => Page.Locator("#bke-drg .bit-bke-blk[aria-selected='true']");

    private ILocator Markdown => Page.Locator("#bke-drg-md");

    private ILocator Changes => Page.Locator("#bke-drg-changes");

    private ILocator Announcement => Page.Locator("#bke-drg .bit-bke-ann");

    private static string Mod => OperatingSystem.IsMacOS() ? "Meta" : "Control";

    // The block whose own text is the given one.
    private ILocator Block(string text)
        => Page.Locator("#bke-drg .bit-bke-blk").Filter(new() { Has = Page.Locator("> .bit-bke-row > .bit-bke-txt", new() { HasTextRegex = new Regex($"^{Regex.Escape(text)}$") }) });

    private ILocator Host(string text) => Block(text).Locator("> .bit-bke-row > .bit-bke-txt");

    // The texts of the document's blocks in order, each behind a dash per level it is nested at.
    private Task<string> OutlineAsync() => Page.EvaluateAsync<string>(@"() => Array.from(document.querySelectorAll('#bke-drg .bit-bke-txt'))
        .map(h => '-'.repeat(Math.max(0, h.closest('.bit-bke-blk').parentElement.closest('.bit-bke-blk') ? 1 : 0)) + h.textContent).join(' | ')");

    private async Task ExpectOutlineAsync(string outline)
    {
        await Expect(Editor).ToBeVisibleAsync();
        for (var i = 0; i < 50 && await OutlineAsync() != outline; i++) await Page.WaitForTimeoutAsync(100);
        Assert.AreEqual(outline, await OutlineAsync());
    }

    // Waits for the blocks to slide into their places: the drop and a move leave them sliding for a moment, and a box measured
    // meanwhile is not where the block is laid out.
    private Task SettledAsync() => Page.WaitForFunctionAsync(@"() => Array.from(document.querySelectorAll('#bke-drg .bit-bke-blk'))
        .every(b => { const t = getComputedStyle(b).translate; return !t || t === 'none' || /^0px( 0px)?$/.test(t); })");

    // Scrolls the editor to the middle of the viewport, so every block of it is on screen. The pointer goes from block to
    // block by where they are on screen, and the editor finds the block under it the same way (elementFromPoint): a block
    // measured below the bottom of the viewport has nothing under the pointer that reaches it. Where the page stands
    // otherwise depends on how the hover or the click before scrolled to its block, which leaves the editor's lower blocks
    // past the bottom of the viewport in some runs.
    private Task CenterEditorAsync() => Editor.EvaluateAsync("e => e.scrollIntoView({ block: 'center' })");

    // Presses the grip of a block and moves the pointer a little, which picks the block up.
    private async Task PickUpAsync(string text)
    {
        await SettledAsync();
        await CenterEditorAsync();
        await Block(text).HoverAsync(new() { Position = new() { X = 20, Y = 4 } });
        var grip = Block(text).Locator("> .bit-bke-hdl");
        var box = (await grip.BoundingBoxAsync())!;
        var x = box.X + box.Width / 2;
        var y = box.Y + box.Height / 2;

        await Page.Mouse.MoveAsync(x, y);
        await Page.Mouse.DownAsync();
        await Page.Mouse.MoveAsync(x + 2, y + 6, new() { Steps = 3 });

        await Expect(Block(text)).ToHaveClassAsync(new Regex(@"\bbit-bke-drg\b"));
        await Expect(Announcement).ToHaveTextAsync(new Regex("^Picked up "));
    }

    // Moves the pointer over a block's text, its upper part (before it) or its lower one (after it), until the document shows
    // the outline: the blocks move under the pointer as the dragged one passes them, so it aims again where the block now is.
    private async Task DragOverAsync(string text, bool after, string outline)
    {
        for (var attempt = 0; attempt < 6; attempt++)
        {
            var box = (await Host(text).BoundingBoxAsync())!;
            await Page.Mouse.MoveAsync(box.X + 24, box.Y + box.Height * (after ? 0.8f : 0.2f), new() { Steps = 6 });
            for (var i = 0; i < 10 && await OutlineAsync() != outline; i++) await Page.WaitForTimeoutAsync(100);
            if (await OutlineAsync() == outline) return;
        }

        Assert.AreEqual(outline, await OutlineAsync());
    }

    [TestMethod]
    public async Task DraggingABlockByItsGrip_MovesIt_AndOneUndoTakesItBack()
    {
        await OpenAsync(Route);
        await ExpectOutlineAsync("Title | one | -one.a | two | last");

        await PickUpAsync("last");
        await DragOverAsync("Title", after: false, "last | Title | one | -one.a | two");
        await Expect(Changes).ToHaveTextAsync("0");

        await Page.Mouse.UpAsync();

        await Expect(Markdown).ToHaveTextAsync("last\n\n# Title\n\n- one\n  - one.a\n- two");
        await Expect(Changes).ToHaveTextAsync("1");
        await Expect(Announcement).ToHaveTextAsync(new Regex("^Moved Paragraph to position 1 of 5"));
        await Expect(Selected).ToHaveCountAsync(1);
        await Expect(Block("last")).ToHaveAttributeAsync("aria-selected", "true");
        await Expect(Page.Locator("#bke-drg .bit-bke-doc")).ToBeFocusedAsync();
        await Expect(Page.Locator("#bke-drg .bit-bke-drg")).ToHaveCountAsync(0);
        await Expect(Page.Locator("#bke-drg .bit-bke-mnu")).ToHaveCountAsync(0, new() { Timeout = 1000 });

        await Page.Keyboard.PressAsync($"{Mod}+z");

        await Expect(Markdown).ToHaveTextAsync(Initial);
        await ExpectOutlineAsync("Title | one | -one.a | two | last");
    }

    [TestMethod]
    public async Task ABlockDraggedIntoAListOfChildren_GoesIn_AndOneDraggedOut_ComesOut()
    {
        await OpenAsync(Route);

        await PickUpAsync("two");
        await DragOverAsync("one.a", after: true, "Title | one | -one.a | -two | last");
        await Page.Mouse.UpAsync();

        await Expect(Markdown).ToHaveTextAsync("# Title\n\n- one\n  - one.a\n  - two\n\nlast");

        await PickUpAsync("one.a");
        await DragOverAsync("last", after: true, "Title | one | -two | last | one.a");
        await Page.Mouse.UpAsync();

        await Expect(Markdown).ToHaveTextAsync("# Title\n\n- one\n  - two\n\nlast\n\n- one.a\n\n");
    }

    [TestMethod]
    public async Task Escape_PutsTheBlockBack()
    {
        await OpenAsync(Route);

        await PickUpAsync("Title");
        await DragOverAsync("two", after: true, "one | -one.a | two | Title | last");

        await Page.Keyboard.PressAsync("Escape");

        await ExpectOutlineAsync("Title | one | -one.a | two | last");
        await Expect(Announcement).ToHaveTextAsync(new Regex("^Heading 1 put back"));
        await Page.Mouse.UpAsync();

        await Expect(Markdown).ToHaveTextAsync(Initial);
        await Expect(Changes).ToHaveTextAsync("0");
        await Expect(Page.Locator("#bke-drg .bit-bke-drg")).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task AReleaseOutsideTheDocument_PutsTheBlockBack()
    {
        await OpenAsync(Route);

        await PickUpAsync("one");
        await DragOverAsync("last", after: true, "Title | two | last | one | -one.a");

        var outside = (await Markdown.BoundingBoxAsync())!;
        await Page.Mouse.MoveAsync(outside.X + 10, outside.Y + outside.Height + 40, new() { Steps = 6 });
        await Page.Mouse.UpAsync();

        await ExpectOutlineAsync("Title | one | -one.a | two | last");
        await Expect(Markdown).ToHaveTextAsync(Initial);
        await Expect(Changes).ToHaveTextAsync("0");
    }

    [TestMethod]
    public async Task AfterADrag_APressInATextDraggedIntoAnotherBlock_StillSelectsTheBlocks()
    {
        await OpenAsync(Route);

        await PickUpAsync("last");
        await DragOverAsync("Title", after: false, "last | Title | one | -one.a | two");
        await Page.Mouse.UpAsync();
        await Expect(Changes).ToHaveTextAsync("1");

        // A press in a text ends the selection the drop left.
        await Host("Title").ClickAsync();
        await Expect(Selected).ToHaveCountAsync(0);
        await SettledAsync();
        await CenterEditorAsync();

        var from = (await Host("Title").BoundingBoxAsync())!;
        var to = (await Host("two").BoundingBoxAsync())!;
        await Page.Mouse.MoveAsync(from.X + 4, from.Y + from.Height / 2);
        await Page.Mouse.DownAsync();
        await Page.Mouse.MoveAsync(from.X + 8, from.Y + from.Height / 2, new() { Steps = 2 });
        await Page.Mouse.MoveAsync(to.X + 8, to.Y + to.Height / 2, new() { Steps = 8 });
        await Page.Mouse.UpAsync();

        await Expect(Selected).ToHaveCountAsync(4);
        await Expect(Changes).ToHaveTextAsync("1");
    }

    [TestMethod]
    public async Task AClickOnTheGrip_StillOpensTheBlockMenu_AndTheTextStillTakesTyping()
    {
        await OpenAsync(Route);

        await Block("two").HoverAsync(new() { Position = new() { X = 20, Y = 4 } });
        await Block("two").Locator("> .bit-bke-hdl").ClickAsync();

        await Expect(Page.Locator("#bke-drg .bit-bke-mnu")).ToBeVisibleAsync();
        await Expect(Block("two")).ToHaveAttributeAsync("aria-selected", "true");

        await Page.Keyboard.PressAsync("Escape");
        await Page.Keyboard.PressAsync("Escape");
        await Host("last").ClickAsync();
        await Page.Keyboard.PressAsync("End");
        await Page.Keyboard.TypeAsync("!");

        await Expect(Markdown).ToHaveTextAsync("# Title\n\n- one\n  - one.a\n- two\n\nlast!");
    }
}
