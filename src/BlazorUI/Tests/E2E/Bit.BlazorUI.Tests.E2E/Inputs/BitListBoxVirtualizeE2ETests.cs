namespace Bit.BlazorUI.Tests.E2E.Inputs;

/// <summary>
/// End-to-end tests of BitListBox with Virtualize (/e2e/listbox-virtualize) in a real browser: only the items in view are in
/// the page, and each says its place among all of them; the list holds the focus and names the item the keyboard is on, which
/// every key brings into view however far away it is, also after the user has scrolled it out of the page; a click leaves the
/// list where it is; a range reaches items that were never drawn; the focus stays as items are taken out; items of several
/// heights; the focus ring; and axe.
/// </summary>
[TestClass]
[E2ERetry]
public class BitListBoxVirtualizeE2ETests : E2ETestBase
{
    private const string Url = "/e2e/listbox-virtualize";

    private ILocator List(string id) => Page.Locator($"#{id} [role=listbox]");

    private ILocator Options(string id) => Page.Locator($"#{id} [role=option]");

    private ILocator Option(string id, int number) => Page.Locator($"#{id} [role=option][aria-posinset='{number}']");

    private ILocator Text(string id) => Page.Locator($"#{id}");

    private Task<double> ScrollYAsync() => Page.EvaluateAsync<double>("() => window.scrollY");

    private Task<double> ListScrollAsync(string id) => List(id).EvaluateAsync<double>("l => l.scrollTop");

    // The item the keyboard is on: the one the list names, drawn, the whole of it in view, and with the focus ring.
    private async Task ExpectActiveAsync(string id, int number)
    {
        await Expect(List(id)).ToBeFocusedAsync();

        var option = Option(id, number);
        await Expect(option).ToHaveClassAsync(new System.Text.RegularExpressions.Regex("bit-lbx-cur"));
        await Expect(List(id)).ToHaveAttributeAsync("aria-activedescendant", (await option.GetAttributeAsync("id"))!);

        await Page.WaitForFunctionAsync(@"([list, number]) => {
            const l = document.querySelector('#' + list + ' [role=listbox]').getBoundingClientRect();
            const o = document.querySelector('#' + list + ' [aria-posinset=""' + number + '""]')?.getBoundingClientRect();
            return !!o && o.top >= l.top - 1 && o.bottom <= l.bottom + 1;
        }", new object[] { id, number.ToString(System.Globalization.CultureInfo.InvariantCulture) });
    }

    [TestMethod]
    public async Task OnlyTheItemsInView_AreInThePage_EachWithItsPlace()
    {
        await OpenAsync(Url);

        await Expect(Option("lbx-v-multi", 1)).ToHaveTextAsync("Item-1");
        await Expect(Option("lbx-v-multi", 1)).ToHaveAttributeAsync("aria-setsize", "10000");
        await Expect(Options("lbx-v-multi").Nth(25)).ToHaveCountAsync(0);

        await List("lbx-v-multi").EvaluateAsync("l => { l.scrollTop = l.scrollHeight / 2; }");
        await Expect(Option("lbx-v-multi", 1)).ToHaveCountAsync(0);
        await Expect(Options("lbx-v-multi").First).ToContainTextAsync("Item-");
        var place = int.Parse((await Options("lbx-v-multi").First.GetAttributeAsync("aria-posinset"))!, System.Globalization.CultureInfo.InvariantCulture);
        Assert.IsTrue(place is > 4_500 and < 5_500, $"the middle of the list is drawn, from item {place}.");
        await Expect(Option("lbx-v-multi", place)).ToHaveTextAsync($"Item-{place}");
        Assert.IsTrue(await Options("lbx-v-multi").CountAsync() < 25);
    }

    [TestMethod]
    public async Task TheList_HoldsTheFocus_AndTheKeysReachEveryItem_WithoutScrollingThePage()
    {
        await OpenAsync(Url);

        await Page.Locator("#before-multi").FocusAsync();
        await Page.Keyboard.PressAsync("Tab");
        await ExpectActiveAsync("lbx-v-multi", 1);
        var before = await ScrollYAsync();

        await Page.Keyboard.PressAsync("ArrowDown");
        await ExpectActiveAsync("lbx-v-multi", 2);
        await Page.Keyboard.PressAsync("End");
        await ExpectActiveAsync("lbx-v-multi", 10_000);
        await Page.Keyboard.PressAsync("ArrowUp");
        await ExpectActiveAsync("lbx-v-multi", 9_999);
        await Page.Keyboard.PressAsync("Space");
        await Expect(Text("multi-values")).ToHaveTextAsync("1: 9999");
        await Page.Keyboard.PressAsync("Home");
        await ExpectActiveAsync("lbx-v-multi", 1);

        await Page.Keyboard.TypeAsync("item-7123");
        await ExpectActiveAsync("lbx-v-multi", 7_123);
        Assert.AreEqual(before, await ScrollYAsync(), 1, "the page stayed where it was.");

        // The list is one stop, from either side, and the keyboard comes back to the item it was on.
        await Page.Keyboard.PressAsync("Tab");
        await Expect(Page.Locator("#after-multi")).ToBeFocusedAsync();
        await Page.Keyboard.PressAsync("Shift+Tab");
        await ExpectActiveAsync("lbx-v-multi", 7_123);
        await Page.Keyboard.PressAsync("Shift+Tab");
        await Expect(Page.Locator("#before-multi")).ToBeFocusedAsync();
    }

    [TestMethod]
    public async Task AnArrowKeyHeldDown_KeepsItsItemInView()
    {
        await OpenAsync(Url);

        await Page.Locator("#before-multi").FocusAsync();
        await Page.Keyboard.PressAsync("Tab");
        await ExpectActiveAsync("lbx-v-multi", 1);

        for (var i = 0; i < 60; i++) await Page.Keyboard.DownAsync("ArrowDown");
        await Page.Keyboard.UpAsync("ArrowDown");

        await ExpectActiveAsync("lbx-v-multi", 61);
    }

    [TestMethod]
    public async Task AnItemScrolledOutOfThePage_IsStillTheOneTheKeyboardIsOn()
    {
        await OpenAsync(Url);

        await Page.Locator("#before-multi").FocusAsync();
        await Page.Keyboard.PressAsync("Tab");
        await Page.Keyboard.PressAsync("ArrowDown");
        await ExpectActiveAsync("lbx-v-multi", 2);

        // The key has the item brought into view once it is drawn as the active one, which would take a scroll made before
        // that back. What the circuit renders for a later click comes after it: a list turning virtual draws fewer items.
        await Expect(Options("lbx-v-toggled").Nth(199)).ToHaveCountAsync(1);
        await Page.Locator("#toggle-virtualize").DispatchEventAsync("click");
        await Expect(Options("lbx-v-toggled").Nth(199)).ToHaveCountAsync(0);

        await List("lbx-v-multi").EvaluateAsync("l => { l.scrollTop = 100000; }");
        await Expect(Option("lbx-v-multi", 2)).ToHaveCountAsync(0);
        await Expect(List("lbx-v-multi")).ToBeFocusedAsync();
        // An item that is not in the page is not named either.
        await Expect(List("lbx-v-multi")).Not.ToHaveAttributeAsync("aria-activedescendant", new System.Text.RegularExpressions.Regex(".*"));
        // With no item to draw the ring on, the list draws it.
        await Expect(List("lbx-v-multi")).ToHaveCSSAsync("outline-style", "solid");

        await Page.Keyboard.PressAsync("ArrowDown");
        await ExpectActiveAsync("lbx-v-multi", 3);
        await Expect(List("lbx-v-multi")).ToHaveCSSAsync("outline-style", "none");
        await Expect(Option("lbx-v-multi", 3)).ToHaveCSSAsync("outline-style", "solid");
    }

    [TestMethod]
    public async Task TheKeyboard_ComesInOnTheSelectedItem_HoweverFarDownItIs()
    {
        await OpenAsync(Url);
        await Expect(Option("lbx-v-single", 1)).ToBeVisibleAsync();

        await Page.Locator("#before-single").FocusAsync();
        await Page.Keyboard.PressAsync("Tab");
        await ExpectActiveAsync("lbx-v-single", 5_000);
        await Expect(Option("lbx-v-single", 5_000)).ToHaveAttributeAsync("aria-selected", "true");

        await Page.Keyboard.PressAsync("ArrowDown");
        await Expect(Text("single-value")).ToHaveTextAsync("5001");
        await ExpectActiveAsync("lbx-v-single", 5_001);
    }

    [TestMethod]
    public async Task AClick_LeavesTheListWhereItIs_AndARangeReachesItemsThatWereNeverDrawn()
    {
        await OpenAsync(Url);

        // The keyboard would start on the first item, which is far away from the one clicked.
        await List("lbx-v-multi").EvaluateAsync("l => { l.scrollTop = 100000; }");
        await Expect(Option("lbx-v-multi", 1)).ToHaveCountAsync(0);
        await NextFramesAsync();
        var clicked = Options("lbx-v-multi").Nth(8);
        var number = int.Parse((await clicked.GetAttributeAsync("aria-posinset"))!, System.Globalization.CultureInfo.InvariantCulture);
        var scroll = await ListScrollAsync("lbx-v-multi");

        await Option("lbx-v-multi", number).ClickAsync();
        await Expect(Text("multi-values")).ToHaveTextAsync($"1: {number}");
        await NextFramesAsync();
        Assert.AreEqual(scroll, await ListScrollAsync("lbx-v-multi"), 1, "the list did not move under the pointer.");
        await Expect(List("lbx-v-multi")).ToBeFocusedAsync();

        await Page.Keyboard.PressAsync("ArrowDown");
        await ExpectActiveAsync("lbx-v-multi", number + 1);
        await Expect(Option("lbx-v-multi", number + 1)).ToHaveCSSAsync("outline-style", "solid");
        await Page.Keyboard.PressAsync("ArrowUp");
        await ExpectActiveAsync("lbx-v-multi", number);

        await Page.Keyboard.PressAsync("Control+Shift+End");
        await Expect(Text("multi-values")).ToHaveTextAsync($"{10_000 - number + 1}: {number},{number + 1},{number + 2}");
        await ExpectActiveAsync("lbx-v-multi", 10_000);

        await Page.Keyboard.PressAsync("Control+a");
        await Expect(Text("multi-values")).ToContainTextAsync("10000: ");
    }

    [TestMethod]
    public async Task TheFocus_StaysOnTheList_AsItsItemsAreTakenOut()
    {
        await OpenAsync(Url);

        await Page.Locator("#before-multi").FocusAsync();
        await Page.Keyboard.PressAsync("Tab");
        await Page.Keyboard.PressAsync("End");
        await ExpectActiveAsync("lbx-v-multi", 10_000);

        await Page.Keyboard.PressAsync("Enter");
        await ExpectActiveAsync("lbx-v-multi", 9_999);
        await Expect(Option("lbx-v-multi", 9_999)).ToHaveTextAsync("Item-9999");

        await Page.Keyboard.PressAsync("Home");
        await ExpectActiveAsync("lbx-v-multi", 1);
        await Page.Keyboard.PressAsync("Enter");
        await Expect(Option("lbx-v-multi", 1)).ToHaveTextAsync("Item-2");
        await ExpectActiveAsync("lbx-v-multi", 1);
    }

    [TestMethod]
    public async Task ItemsOfSeveralHeights_AreReachedAllTheSame()
    {
        await OpenAsync(Url);

        await List("lbx-v-tall").FocusAsync();
        foreach (var (typed, number) in new[] { ("row-1200", 1_200), ("row-70", 70), ("row-1993", 1_993) })
        {
            await Page.Keyboard.TypeAsync(typed);
            await ExpectActiveAsync("lbx-v-tall", number);
            // What was typed is forgotten after a pause, and the next text is looked for.
            await Page.WaitForTimeoutAsync(1_200);
            await ExpectActiveAsync("lbx-v-tall", number);
        }

        await Page.Keyboard.PressAsync("End");
        await ExpectActiveAsync("lbx-v-tall", 2_000);
        await Page.Keyboard.PressAsync("Home");
        await ExpectActiveAsync("lbx-v-tall", 1);
    }

    // Clicked by script, which leaves the focus where it is.
    private Task ToggleVirtualizeAsync() => Page.Locator("#toggle-virtualize").EvaluateAsync("b => b.click()");

    [TestMethod]
    public async Task TurningVirtualizeOn_HandsTheFocusOfAnItemToTheList()
    {
        await OpenAsync(Url);

        // Only moved into, with no key pressed on it yet.
        await Page.Locator("#toggle-virtualize").FocusAsync();
        await Page.Keyboard.PressAsync("Tab");
        // Firefox makes a stop of everything that scrolls, so of the list its items are in as well.
        if (IsFirefox) await Page.Keyboard.PressAsync("Tab");
        await Expect(Options("lbx-v-toggled").First).ToBeFocusedAsync();
        await ToggleVirtualizeAsync();
        await ExpectActiveAsync("lbx-v-toggled", 1);

        await Page.Keyboard.PressAsync("End");
        await ExpectActiveAsync("lbx-v-toggled", 200);
    }

    [TestMethod]
    public async Task TurningVirtualizeOn_KeepsTheItemTheKeyboardWasOnInView()
    {
        await OpenAsync(Url);

        await Options("lbx-v-toggled").First.FocusAsync();
        await Page.Keyboard.PressAsync("End");
        await Expect(Options("lbx-v-toggled").Last).ToBeFocusedAsync();
        await ToggleVirtualizeAsync();
        await ExpectActiveAsync("lbx-v-toggled", 200);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task TurningVirtualizeOn_LeavesAFocusThatIsNotInTheListAlone(bool used)
    {
        await OpenAsync(Url);

        if (used)
        {
            await Options("lbx-v-toggled").First.FocusAsync();
            await Page.Keyboard.PressAsync("ArrowDown");
            await Expect(Options("lbx-v-toggled").Nth(1)).ToBeFocusedAsync();
            await Page.Locator("#before-single").FocusAsync();
        }

        await ToggleVirtualizeAsync();
        await Expect(Page.Locator("#lbx-v-toggled")).ToHaveClassAsync(new System.Text.RegularExpressions.Regex("bit-lbx-vir"));
        await Expect(Option("lbx-v-toggled", 1)).ToHaveCountAsync(1);
        await NextFramesAsync();

        if (used) await Expect(Page.Locator("#before-single")).ToBeFocusedAsync();
        else Assert.IsTrue(await Page.EvaluateAsync<bool>("() => document.activeElement === document.body"));
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task AnItemLookedForOnlyWhileTheListHasTheFocus_IsGivenUpAsTheFocusLeaves(bool onlyFocused)
    {
        await OpenAsync(Url);

        // An item that is never drawn is looked for until it times out, and the list scrolled to its place on every frame.
        var scroll = await List("lbx-v-multi").EvaluateAsync<double[]>(@"async (l, onlyFocused) => {
            const frames = async () => { for (let i = 0; i < 5; i++) await new Promise(requestAnimationFrame); };
            l.focus({ preventScroll: true });
            BitBlazorUI.Utils.showOption(l, 'no-such-item', 5000, 33, onlyFocused);
            await frames();
            const followed = l.scrollTop;
            document.querySelector('#before-multi').focus({ preventScroll: true });
            l.scrollTop = 0;
            await frames();
            return [followed, l.scrollTop];
        }", onlyFocused);

        Assert.IsTrue(scroll[0] > 1_000, $"the list was scrolled to the item: {scroll[0]}.");
        if (onlyFocused) Assert.AreEqual(0, scroll[1], "the list stays where it is once the focus has left it.");
        else Assert.IsTrue(scroll[1] > 1_000, $"the item is looked for wherever the focus is: {scroll[1]}.");
    }

    [TestMethod]
    public async Task TheLists_HaveNoAxeViolations()
    {
        await OpenAsync(Url);

        await List("lbx-v-multi").EvaluateAsync("l => { l.scrollTop = 100000; }");
        await Expect(Option("lbx-v-multi", 1)).ToHaveCountAsync(0);
        await Page.Locator("#before-single").FocusAsync();
        await Page.Keyboard.PressAsync("Tab");
        await ExpectActiveAsync("lbx-v-single", 5_000);

        await AssertNoAxeViolationsAsync("#lbx-v-multi");
        await AssertNoAxeViolationsAsync("#lbx-v-single");
        await AssertNoAxeViolationsAsync("#lbx-v-tall");
    }
}
