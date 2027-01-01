namespace Bit.BlazorUI.Tests.E2E.Extras;

/// <summary>
/// BitKanban (BL-52) on /e2e/kanban, in every engine: a card dragged into another column by the mouse (the browser's own
/// drag) and by a finger, and moved there from the keyboard, each changing the app's list and the card's column and
/// raising OnMove with the input that moved it; the column counts following; a disabled board moving nothing; and axe
/// scans of the board at rest and with a card picked up.
/// </summary>
/// <remarks>
/// The board's columns are the lists kbn-c0 (To do: A, C), kbn-c1 (Doing: B, D) and kbn-c2 (Done: empty). A card dropped
/// on another lands where that one was, and pushes it down.
/// </remarks>
[TestClass]
[E2ERetry]
[DoNotParallelize]
public class BitKanbanE2ETests : BitSortableE2ETestBase
{
    private const string Url = "/e2e/kanban";

    private ILocator Order => Page.Locator("#kbn-order");

    private ILocator LastMove => Page.Locator("#kbn-move");

    private ILocator Count(int column) => Page.Locator("#kbn .bit-kbn-cnt").Nth(column);

    [TestMethod]
    public async Task Mouse_DragsACardIntoAnotherColumn()
    {
        await OpenAsync(Url);

        await DragAsync(await CentreOfAsync("kbn-c0", "A"), await CentreOfAsync("kbn-c1", "D"));

        await AssertLabelsAsync("kbn-c1", ["B", "A", "D"]);
        await AssertLabelsAsync("kbn-c0", ["C"]);
        // A before D in the app's list, its column changed.
        await Expect(Order).ToHaveTextAsync("B:doing,C:todo,A:doing,D:doing");
        await Expect(LastMove).ToHaveTextAsync("A todo#0 doing#1 Mouse");
        await Expect(Count(0)).ToHaveTextAsync("1");
        await Expect(Count(1)).ToHaveTextAsync("3");
    }

    [TestMethod]
    public async Task Touch_DragsACardIntoAnEmptyColumn()
    {
        await OpenAsync(Url);

        var from = await CentreOfAsync("kbn-c0", "C");
        var to = (await ListBoxAsync("kbn-c2")).Centre;
        await PointerStepAsync("touch", "start", from);
        await Task.Delay(400); // longer than the long press a touch drag starts with
        await GlideAsync("touch", from, to);
        await PointerStepAsync("touch", "end", to);
        await WaitForQuietAsync();

        await AssertLabelsAsync("kbn-c2", ["C"]);
        await Expect(Order).ToHaveTextAsync("A:todo,B:doing,C:done,D:doing");
        await Expect(LastMove).ToHaveTextAsync("C todo#1 done#0 Touch");
        await Expect(Count(2)).ToHaveTextAsync("1");
    }

    [TestMethod]
    public async Task Keyboard_MovesACardIntoTheNextColumn_AndSaysWhichColumn()
    {
        await OpenAsync(Url);

        await Item("kbn-c0", "A").FocusAsync();
        await PressKeyAsync(" ");
        StringAssert.StartsWith(await AnnouncedAsync(), "Picked up A. It is at position 1 of 2 in To do");
        await PressKeyAsync("ArrowRight");
        await PressKeyAsync(" ");

        StringAssert.Contains(await AnnouncedAsync(), "in Doing");
        await Expect(Order).ToContainTextAsync("A:doing");
        await Expect(LastMove).ToContainTextAsync("A todo#0 doing#");
        await Expect(LastMove).ToContainTextAsync("Keyboard");
        await Expect(Count(1)).ToHaveTextAsync("3");
        Assert.AreEqual("A", await FocusedAsync(), "The focus follows the card.");
    }

    [TestMethod]
    public async Task ACardPickedUp_TakesTheChosenBackgroundOfTheSortable()
    {
        await OpenAsync(Url);

        // BitSortable's stylesheet is in the core bundle, ahead of the board's in the Extras one.
        var card = Item("kbn-c0", "A");
        var other = Item("kbn-c0", "C");
        var rest = await card.EvaluateAsync<string>("e => getComputedStyle(e).backgroundColor");
        await card.FocusAsync();
        await PressKeyAsync(" ");
        await Expect(card).ToHaveClassAsync(HasClass("bit-srt-chs"));

        await Expect(card).Not.ToHaveCSSAsync("background-color", rest);
        await Expect(other).ToHaveCSSAsync("background-color", rest);

        await Page.Locator("#kbn").EvaluateAsync("e => e.style.setProperty('--bit-Sortable-chosen-background', 'rgb(1, 2, 3)')");
        await Expect(card).ToHaveCSSAsync("background-color", "rgb(1, 2, 3)");
        await Expect(other).ToHaveCSSAsync("background-color", rest);

        // One class of the app's still outweighs it, as it does a card at rest.
        await Page.AddStyleTagAsync(new() { Content = ".bit-kbn-itm { background-color: rgb(4, 5, 6); }" });
        await Expect(card).ToHaveCSSAsync("background-color", "rgb(4, 5, 6)");
    }

    [TestMethod]
    [DataRow(".bit-kbn-itm")]
    [DataRow(".bit-kbn-ttl")]
    [DataRow(".bit-kbn-cnt")]
    public async Task ADisabledBoard_ShowsItsTextInTheDisabledColor_AndAReadOnlyOneDoesNot(string part)
    {
        await OpenAsync(Url);

        var disabled = await DisabledColorAsync();
        var enabled = await ComputedStyleAsync($"#kbn {part}", "color");
        Assert.AreNotEqual(disabled, enabled);
        Assert.AreEqual(disabled, await ComputedStyleAsync($"#kbn-off {part}", "color"));

        // The lists of a read-only board are disabled, but the board is not.
        await Expect(Page.Locator("#kbn-fixed .bit-kbn-lst").First).ToHaveClassAsync(HasClass("bit-dis"));
        Assert.AreEqual(enabled, await ComputedStyleAsync($"#kbn-fixed {part}", "color"));
    }

    [TestMethod]
    public async Task ADisabledBoard_MovesNoCard()
    {
        await OpenAsync(Url);

        await DragAsync(await CentreOfAsync("kbn-off-c0", "A"), await CentreOfAsync("kbn-off-c1", "D"));
        await Item("kbn-off-c0", "C").FocusAsync();
        await Page.Keyboard.PressAsync(" ");
        await Page.Keyboard.PressAsync("ArrowRight");
        await WaitForQuietAsync();

        await Expect(Page.Locator("#kbn-off-order")).ToHaveTextAsync("A:todo,B:doing,C:todo,D:doing");
        await AssertLabelsAsync("kbn-off-c0", ["A", "C"]);
    }

    [TestMethod]
    public async Task Axe_TheBoard_AtRestAndWithACardPickedUp_HasNoWcagAOrAAViolation()
    {
        await OpenAsync(Url);

        await AssertNoAxeViolationsAsync("#board");
        // WCAG 1.4.3 asks no contrast of the text of a disabled component, which axe only knows from disabled or aria-disabled.
        await AssertNoAxeViolationsAsync("#disabled",
            AxeSuppression.Fixture("color-contrast", "#kbn-off", "The text of a disabled component is in the disabled color."));

        await Item("kbn-c1", "B").FocusAsync();
        await PressKeyAsync(" ");
        await AssertNoAxeViolationsAsync("#board");
        await PressKeyAsync("Escape");
    }
}
