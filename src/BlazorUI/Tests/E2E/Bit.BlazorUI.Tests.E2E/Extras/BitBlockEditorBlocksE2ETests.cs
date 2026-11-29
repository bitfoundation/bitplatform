using System.Text.RegularExpressions;

namespace Bit.BlazorUI.Tests.E2E.Extras;

/// <summary>
/// End-to-end tests of whole blocks in BitBlockEditor on <c>/e2e/block-editor</c> (BL-49 §6, §8, §11), by keyboard and
/// pointer: Escape, Shift and the arrows and Ctrl+A selecting blocks, a drag across blocks, Delete, Enter back to the text,
/// Tab and Shift+Tab nesting, Alt+Shift and the arrows moving with the announcement, the block menu from its grip and from
/// Ctrl+/, cut and paste of blocks, commands run from outside, undo, and an axe scan of a selection and of the menu.
/// </summary>
[TestClass]
[E2ERetry]
public class BitBlockEditorBlocksE2ETests : E2ETestBase
{
    private const string Route = "/e2e/block-editor";
    private const string Initial = "# Title\n\n- one\n- two\n- three\n\nlast";

    private ILocator Hosts => Page.Locator("#bke-blk .bit-bke-txt");

    private ILocator Blocks => Page.Locator("#bke-blk .bit-bke-blk");

    private ILocator Selected => Page.Locator("#bke-blk .bit-bke-blk[aria-selected='true']");

    private ILocator Document => Page.Locator("#bke-blk .bit-bke-doc");

    private ILocator Markdown => Page.Locator("#bke-blk-md");

    private ILocator Announcement => Page.Locator("#bke-blk .bit-bke-ann");

    private ILocator Menu => Page.Locator("#bke-blk .bit-bke-mnu");

    private static string Mod => OperatingSystem.IsMacOS() ? "Meta" : "Control";

    // Puts the caret at an offset of a host.
    private static Task CaretAsync(ILocator host, int offset) => host.EvaluateAsync(@"(h, offset) => {
        h.focus();
        const w = document.createTreeWalker(h, NodeFilter.SHOW_TEXT);
        let seen = 0, n, node = h, at = h.childNodes.length;
        while ((n = w.nextNode())) {
            if (offset <= seen + n.length) { node = n; at = offset - seen; break; }
            seen += n.length;
        }
        const r = document.createRange();
        r.setStart(node, at);
        getSelection().removeAllRanges();
        getSelection().addRange(r);
    }", offset);

    [TestMethod]
    public async Task Escape_SelectsTheBlock_AndEscapeAgainClearsIt()
    {
        await OpenAsync(Route);

        await CaretAsync(Hosts.Nth(1), 1);
        await Page.Keyboard.PressAsync("Escape");

        await Expect(Selected).ToHaveCountAsync(1);
        await Expect(Blocks.Nth(1)).ToHaveAttributeAsync("aria-selected", "true");
        await Expect(Document).ToHaveAttributeAsync("role", "listbox");
        await Expect(Document).ToBeFocusedAsync();
        await Expect(Announcement).ToHaveTextAsync(new Regex("^Bulleted list item selected"));

        await Page.Keyboard.PressAsync("Escape");

        await Expect(Selected).ToHaveCountAsync(0);
        await Expect(Document).Not.ToHaveAttributeAsync("role", "listbox");
        await Expect(Document).ToBeFocusedAsync();

        // Enter on the document goes back into the text it came from.
        await Page.Keyboard.PressAsync("Enter");
        await Expect(Hosts.Nth(1)).ToBeFocusedAsync();
    }

    [TestMethod]
    public async Task ShiftAndTheArrows_ExtendTheSelection_AndDeleteRemovesIt()
    {
        await OpenAsync(Route);

        await CaretAsync(Hosts.Nth(1), 0);
        await Page.Keyboard.PressAsync("Escape");
        await Page.Keyboard.PressAsync("Shift+ArrowDown");

        await Expect(Selected).ToHaveCountAsync(2);
        await Expect(Announcement).ToHaveTextAsync(new Regex("^2 blocks selected"));

        await Page.Keyboard.PressAsync("Delete");

        await Expect(Markdown).ToHaveTextAsync("# Title\n\n- three\n\nlast");
        await Expect(Hosts.First).ToBeFocusedAsync();
        await Page.Keyboard.TypeAsync("!");
        await Expect(Markdown).ToHaveTextAsync("# Title!\n\n- three\n\nlast");
    }

    [TestMethod]
    public async Task ShiftAndAnArrowAtTheEdgeOfAText_GoOnIntoBlocks()
    {
        await OpenAsync(Route);

        await CaretAsync(Hosts.Nth(2), 0);
        await Page.Keyboard.PressAsync("Shift+ArrowUp");

        await Expect(Selected).ToHaveCountAsync(2);
        await Expect(Blocks.Nth(1)).ToHaveAttributeAsync("aria-selected", "true");
        await Expect(Blocks.Nth(2)).ToHaveAttributeAsync("aria-selected", "true");
    }

    [TestMethod]
    public async Task EnterOnASelection_GoesBackToEditingItsText()
    {
        await OpenAsync(Route);

        await CaretAsync(Hosts.Nth(1), 1);
        await Page.Keyboard.PressAsync("Escape");
        await Page.Keyboard.PressAsync("ArrowDown");
        await Expect(Blocks.Nth(2)).ToHaveAttributeAsync("aria-selected", "true");

        await Page.Keyboard.PressAsync("Enter");

        await Expect(Selected).ToHaveCountAsync(0);
        await Expect(Hosts.Nth(2)).ToBeFocusedAsync();
        await Page.Keyboard.TypeAsync("X");
        await Expect(Markdown).ToHaveTextAsync("# Title\n\n- one\n- twoX\n- three\n\nlast");
    }

    [TestMethod]
    public async Task CtrlA_SelectsTheText_ThenEveryBlock()
    {
        await OpenAsync(Route);

        await CaretAsync(Hosts.Nth(1), 1);
        await Page.Keyboard.PressAsync($"{Mod}+a");
        await Expect(Selected).ToHaveCountAsync(0);

        await Page.Keyboard.PressAsync($"{Mod}+a");
        await Expect(Selected).ToHaveCountAsync(5);
    }

    [TestMethod]
    public async Task Tab_NestsAListItem_AndShiftTabBringsItOut()
    {
        await OpenAsync(Route);

        await CaretAsync(Hosts.Nth(2), 3);
        await Page.Keyboard.PressAsync("Tab");

        await Expect(Markdown).ToHaveTextAsync("# Title\n\n- one\n  - two\n- three\n\nlast");
        await Expect(Announcement).ToHaveTextAsync(new Regex("^Indented Bulleted list item"));
        await Expect(Hosts.Nth(2)).ToBeFocusedAsync();
        await Page.Keyboard.TypeAsync("!");
        await Expect(Markdown).ToHaveTextAsync("# Title\n\n- one\n  - two!\n- three\n\nlast");

        await Page.Keyboard.PressAsync("Shift+Tab");
        await Expect(Markdown).ToHaveTextAsync("# Title\n\n- one\n- two!\n- three\n\nlast");
        await Expect(Hosts.Nth(2)).ToBeFocusedAsync();
    }

    [TestMethod]
    public async Task Tab_LeavesTheDocument_WhereThereIsNothingToNestUnder()
    {
        await OpenAsync(Route);

        await CaretAsync(Hosts.First, 2);
        await Page.Keyboard.PressAsync("Tab");

        await Expect(Hosts.First).Not.ToBeFocusedAsync();
        await Expect(Markdown).ToHaveTextAsync(Initial);
    }

    [TestMethod]
    public async Task AltShiftAndTheArrows_MoveTheBlock_AndSayWhereTo()
    {
        await OpenAsync(Route);

        await CaretAsync(Hosts.Nth(3), 2);
        await Page.Keyboard.PressAsync("Alt+Shift+ArrowUp");

        await Expect(Markdown).ToHaveTextAsync("# Title\n\n- one\n- three\n- two\n\nlast");
        await Expect(Announcement).ToHaveTextAsync(new Regex("^Moved Bulleted list item to position 3 of 5"));
        await Expect(Hosts.Nth(2)).ToBeFocusedAsync();
        await Page.Keyboard.TypeAsync("Z");
        await Expect(Markdown).ToHaveTextAsync("# Title\n\n- one\n- thZree\n- two\n\nlast");

        await Page.Keyboard.PressAsync($"{Mod}+z");
        await Page.Keyboard.PressAsync($"{Mod}+z");
        await Expect(Markdown).ToHaveTextAsync(Initial);
    }

    [TestMethod]
    public async Task AltShiftAndTheArrows_MoveASelection()
    {
        await OpenAsync(Route);

        await CaretAsync(Hosts.Nth(1), 0);
        await Page.Keyboard.PressAsync("Escape");
        await Page.Keyboard.PressAsync("Shift+ArrowDown");
        await Page.Keyboard.PressAsync("Alt+Shift+ArrowDown");

        await Expect(Markdown).ToHaveTextAsync("# Title\n\n- three\n- one\n- two\n\nlast");
        await Expect(Selected).ToHaveCountAsync(2);
        await Expect(Document).ToBeFocusedAsync();
    }

    [TestMethod]
    public async Task TheGrip_OpensTheBlockMenu_AndAnItemTurnsTheBlock()
    {
        await OpenAsync(Route);

        await Blocks.Nth(1).HoverAsync();
        var grip = Blocks.Nth(1).Locator("> .bit-bke-hdl");
        await Expect(grip).ToHaveCSSAsync("opacity", "1");
        await grip.ClickAsync();

        await Expect(Menu).ToBeVisibleAsync();
        await Expect(Menu.GetByRole(AriaRole.Menuitem).First).ToBeFocusedAsync();
        await Expect(Blocks.Nth(1)).ToHaveAttributeAsync("aria-selected", "true");

        await Page.Keyboard.PressAsync("ArrowDown");
        await Page.Keyboard.PressAsync("ArrowDown");
        await Expect(Menu.GetByRole(AriaRole.Menuitem, new() { Name = "Heading 2" })).ToBeFocusedAsync();
        await Page.Keyboard.PressAsync("Enter");

        await Expect(Markdown).ToHaveTextAsync("# Title\n\n## one\n\n- two\n- three\n\nlast");
        await Expect(Menu).ToHaveCountAsync(0);
        await Expect(Document).ToBeFocusedAsync();
        await Expect(Announcement).ToHaveTextAsync(new Regex("^Turned into Heading 2"));
    }

    [TestMethod]
    public async Task CtrlSlash_OpensTheMenuFromAText_AndEscapeGoesBackToIt()
    {
        await OpenAsync(Route);

        await CaretAsync(Hosts.Nth(2), 1);
        await Page.Keyboard.PressAsync($"{Mod}+/");
        await Expect(Menu).ToBeVisibleAsync();

        await Page.Keyboard.PressAsync("Escape");

        await Expect(Menu).ToHaveCountAsync(0);
        await Expect(Selected).ToHaveCountAsync(0);
        await Expect(Hosts.Nth(2)).ToBeFocusedAsync();
        await Page.Keyboard.TypeAsync("Q");
        await Expect(Markdown).ToHaveTextAsync("# Title\n\n- one\n- tQwo\n- three\n\nlast");
    }

    [TestMethod]
    public async Task TheMenu_DuplicatesFromAText_AndGoesBackToIt()
    {
        await OpenAsync(Route);

        await CaretAsync(Hosts.Nth(1), 3);
        await Page.Keyboard.PressAsync($"{Mod}+/");
        await Menu.GetByRole(AriaRole.Menuitem, new() { Name = "Duplicate" }).ClickAsync();

        await Expect(Markdown).ToHaveTextAsync("# Title\n\n- one\n- one\n- two\n- three\n\nlast");
        await Expect(Hosts.Nth(1)).ToBeFocusedAsync();
    }

    [TestMethod]
    public async Task ADrag_AcrossBlocks_SelectsThem()
    {
        await OpenAsync(Route);

        // The mouse goes to page coordinates, which only hit the blocks while they are in view.
        await Page.Locator("#blocks").ScrollIntoViewIfNeededAsync();
        var from = await Hosts.Nth(1).BoundingBoxAsync();
        var to = await Hosts.Nth(3).BoundingBoxAsync();
        Assert.IsNotNull(from);
        Assert.IsNotNull(to);

        await Page.Mouse.MoveAsync(from.X + 4, from.Y + from.Height / 2);
        await Page.Mouse.DownAsync();
        await Page.Mouse.MoveAsync(from.X + 8, from.Y + from.Height / 2, new() { Steps = 2 });
        await Page.Mouse.MoveAsync(to.X + 8, to.Y + to.Height / 2, new() { Steps = 8 });
        await Page.Mouse.UpAsync();

        await Expect(Selected).ToHaveCountAsync(3);
        await Expect(Blocks.Nth(1)).ToHaveAttributeAsync("aria-selected", "true");
        await Expect(Blocks.Nth(3)).ToHaveAttributeAsync("aria-selected", "true");
        await Expect(Document).ToBeFocusedAsync();

        // A press in a text goes back to editing it.
        await Hosts.Last.ClickAsync();
        await Expect(Selected).ToHaveCountAsync(0);
        await Expect(Hosts.Last).ToBeFocusedAsync();
    }

    [TestMethod]
    public async Task CutAndPaste_MoveBlocks()
    {
        if (IsWebKit && OperatingSystem.IsWindows()) Assert.Inconclusive("Playwright's WebKit on Windows keeps nothing a copy event writes on the clipboard: the paste reads it back empty.");

        await OpenAsync(Route);

        await CaretAsync(Hosts.Nth(1), 0);
        await Page.Keyboard.PressAsync("Escape");
        // A cut deletes only what it could copy, which the selection has once it is shown.
        await Expect(Selected).ToHaveCountAsync(1);
        await Page.Keyboard.PressAsync($"{Mod}+x");

        await Expect(Markdown).ToHaveTextAsync("# Title\n\n- two\n- three\n\nlast");

        // A paste right after Escape, before the selection is shown, still goes after it.
        await CaretAsync(Hosts.Last, 0);
        await Page.Keyboard.PressAsync("Escape");
        await Page.Keyboard.PressAsync($"{Mod}+v");

        await Expect(Markdown).ToHaveTextAsync("# Title\n\n- two\n- three\n\nlast\n\n- one");
        await Expect(Selected).ToHaveCountAsync(1);
    }

    [TestMethod]
    public async Task ACommandFromOutside_ActsOnTheSelection()
    {
        await OpenAsync(Route);

        await CaretAsync(Hosts.Nth(2), 0);
        await Page.Keyboard.PressAsync("Escape");
        await Page.Locator("#bke-blk-down").ClickAsync();

        await Expect(Markdown).ToHaveTextAsync("# Title\n\n- one\n- three\n- two\n\nlast");
        await Expect(Blocks.Nth(3)).ToHaveAttributeAsync("aria-selected", "true");

        await Page.Locator("#bke-blk-indent").ClickAsync();
        await Expect(Markdown).ToHaveTextAsync("# Title\n\n- one\n- three\n  - two\n\nlast");
    }

    [TestMethod]
    public async Task Axe_ASelectionAndTheBlockMenuHaveNoWcagAOrAAViolation()
    {
        await OpenAsync(Route);

        await AssertNoAxeViolationsAsync("#blocks");

        await CaretAsync(Hosts.Nth(1), 0);
        await Page.Keyboard.PressAsync("Escape");
        await Page.Keyboard.PressAsync("Shift+ArrowDown");
        await Expect(Selected).ToHaveCountAsync(2);
        await AssertNoAxeViolationsAsync("#blocks");

        await Page.Keyboard.PressAsync($"{Mod}+/");
        await Expect(Menu).ToBeVisibleAsync();
        await AssertNoAxeViolationsAsync("#blocks");
    }
}
