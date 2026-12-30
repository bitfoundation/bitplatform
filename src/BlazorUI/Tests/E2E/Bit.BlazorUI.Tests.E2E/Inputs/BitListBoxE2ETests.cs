using System.Text.RegularExpressions;

namespace Bit.BlazorUI.Tests.E2E.Inputs;

/// <summary>
/// End-to-end tests of BitListBox (/e2e/listbox) in a real browser: the list as one tab stop whose arrow keys, Home, End
/// and typeahead move the focus from item to item - with the selection in single select mode, without it in multi
/// select mode where Space chooses - and never scroll the page; ranges with Shift and everything with Ctrl+A, without the
/// browser selecting the text of the page; the focus following an item that is taken out of the list; a long list keeping
/// the item the keyboard is on in view; an EditForm validating it; axe; and forced colors.
/// </summary>
[TestClass]
[E2ERetry]
public class BitListBoxE2ETests : E2ETestBase
{
    private const string Url = "/e2e/listbox";

    private ILocator Options(string id) => Page.Locator($"#{id} [role=option]");

    private ILocator Text(string id) => Page.Locator($"#{id}");

    private Task<double> ScrollYAsync() => Page.EvaluateAsync<double>("() => window.scrollY");

    [TestMethod]
    public async Task TheList_IsOneTabStop_WhoseKeysMoveTheFocusAndTheSelection()
    {
        await OpenAsync(Url);

        await Page.Locator("#before-single").FocusAsync();
        await Page.Keyboard.PressAsync("Tab");
        await Expect(Options("lbx-single").Nth(0)).ToBeFocusedAsync();

        // The arrows move the focus and, with one to choose, the selection - over the disabled Banana.
        await Page.Keyboard.PressAsync("ArrowDown");
        await Expect(Options("lbx-single").Nth(1)).ToBeFocusedAsync();
        await Expect(Text("single-value")).ToHaveTextAsync("avocado");
        await Page.Keyboard.PressAsync("ArrowDown");
        await Expect(Options("lbx-single").Nth(3)).ToBeFocusedAsync();
        await Expect(Options("lbx-single").Nth(3)).ToHaveAttributeAsync("aria-selected", "true");
        await Expect(Text("single-value")).ToHaveTextAsync("blueberry");

        await Page.Keyboard.PressAsync("End");
        await Expect(Text("single-value")).ToHaveTextAsync("cherry");
        await Page.Keyboard.PressAsync("Home");
        await Expect(Text("single-value")).ToHaveTextAsync("apple");

        // Typing the start of a text goes to it.
        await Page.Keyboard.PressAsync("c");
        await Expect(Options("lbx-single").Nth(4)).ToBeFocusedAsync();
        await Expect(Text("single-value")).ToHaveTextAsync("cherry");

        // The list is one stop: Tab leaves it from any item, not only from the last, and Shift+Tab comes back to the
        // selected item.
        await Page.Keyboard.PressAsync("Home");
        await Expect(Options("lbx-single").Nth(0)).ToBeFocusedAsync();
        // The tab stop has moved along with the focus by the time a person presses Tab; WebKit can show the focus a
        // moment ahead of it when keys follow each other within milliseconds, so the test waits for it as a person would.
        await Expect(Options("lbx-single").Nth(0)).ToHaveAttributeAsync("tabindex", "0");
        await Page.Keyboard.PressAsync("Tab");
        await Expect(Page.Locator("#after-single")).ToBeFocusedAsync();
        await Page.Keyboard.PressAsync("Shift+Tab");
        await Expect(Options("lbx-single").Nth(0)).ToBeFocusedAsync();
        await Expect(Options("lbx-single").Nth(0)).ToHaveAttributeAsync("aria-selected", "true");
    }

    [TestMethod]
    public async Task TheKeysOfTheList_DoNotScrollThePage()
    {
        await OpenAsync(Url);

        await Options("lbx-multi").Nth(0).FocusAsync();
        var before = await ScrollYAsync();

        // Each of the keys that scroll a page down by default is checked on its own: Home, which scrolls it back up,
        // would hide a scroll the others did.
        async Task PressAndStayAsync(string key)
        {
            await Page.Keyboard.PressAsync(key);
            await NextFramesAsync();
            Assert.AreEqual(before, await ScrollYAsync(), 1, $"the page stayed where it was on {key}.");
        }

        await PressAndStayAsync("ArrowDown");
        await Expect(Options("lbx-multi").Nth(1)).ToBeFocusedAsync();
        await PressAndStayAsync("Space");
        await Expect(Text("multi-values")).ToHaveTextAsync("avocado");
        await PressAndStayAsync("End");
        await Expect(Options("lbx-multi").Nth(4)).ToBeFocusedAsync();
    }

    [TestMethod]
    public async Task AMultiSelectList_MovesWithTheArrows_AndChoosesWithSpaceOrAClick()
    {
        await OpenAsync(Url);

        await Expect(Page.Locator("#lbx-multi [role=listbox]")).ToHaveAttributeAsync("aria-multiselectable", "true");

        await Options("lbx-multi").Nth(0).ClickAsync();
        await Expect(Text("multi-values")).ToHaveTextAsync("apple");

        // Moving only moves.
        await Page.Keyboard.PressAsync("ArrowDown");
        await Expect(Options("lbx-multi").Nth(1)).ToBeFocusedAsync();
        await Expect(Text("multi-values")).ToHaveTextAsync("apple");

        await Page.Keyboard.PressAsync("Space");
        await Expect(Text("multi-values")).ToHaveTextAsync("apple,avocado");
        await Expect(Page.Locator("#lbx-multi .bit-lbx-sel .bit-lbx-chk i")).ToHaveCountAsync(2);

        await Options("lbx-multi").Nth(0).ClickAsync();
        await Expect(Text("multi-values")).ToHaveTextAsync("avocado");
    }

    [TestMethod]
    public async Task AMultiSelectList_SelectsRangesAndEverything_WithoutScrollingOrSelectingThePage()
    {
        await OpenAsync(Url);

        await Options("lbx-multi").Nth(0).FocusAsync();
        var before = await ScrollYAsync();

        async Task PressAsync(string key, int focused, string values)
        {
            await Page.Keyboard.PressAsync(key);
            await Expect(Text("multi-values")).ToHaveTextAsync(values);
            await Expect(Options("lbx-multi").Nth(focused)).ToBeFocusedAsync();
            await NextFramesAsync();
            Assert.AreEqual(before, await ScrollYAsync(), 1, $"the page stayed where it was on {key}.");
            Assert.AreEqual("", await Page.EvaluateAsync<string>("() => getSelection().toString()"), $"no text of the page is selected on {key}.");
        }

        await PressAsync("Shift+ArrowDown", 1, "apple,avocado");
        await PressAsync("Shift+ArrowDown", 3, "apple,avocado,blueberry"); // over the disabled Banana
        await PressAsync("Shift+ArrowUp", 1, "apple,avocado");
        await PressAsync("Control+Shift+End", 4, "apple,avocado,blueberry,cherry");
        await PressAsync("Control+Shift+Home", 0, "apple");
        await PressAsync("Control+a", 0, "apple,avocado,blueberry,cherry");
        await PressAsync("Control+a", 0, "");
        await PressAsync("Space", 0, "apple");
        await PressAsync("ArrowDown", 1, "apple");
        await PressAsync("Shift+Space", 1, "apple,avocado");
    }

    [TestMethod]
    public async Task AShiftClick_SelectsARange_AndNoText()
    {
        await OpenAsync(Url);

        await Options("lbx-multi").Nth(0).ClickAsync();
        await Expect(Text("multi-values")).ToHaveTextAsync("apple");

        await Options("lbx-multi").Nth(4).ClickAsync(new() { Modifiers = [KeyboardModifier.Shift] });
        await Expect(Text("multi-values")).ToHaveTextAsync("apple,avocado,blueberry,cherry");
        await Expect(Options("lbx-multi").Nth(4)).ToBeFocusedAsync();
        Assert.AreEqual("", await Page.EvaluateAsync<string>("() => getSelection().toString()"));

        await Options("lbx-multi").Nth(1).ClickAsync(new() { Modifiers = [KeyboardModifier.Shift] });
        await Expect(Text("multi-values")).ToHaveTextAsync("apple,avocado");
    }

    [TestMethod]
    public async Task TheFocus_FollowsAnItemThatIsTakenAway_DownToTheEmptyList()
    {
        await OpenAsync(Url);

        // A double click acts on Butter, which takes it out: the focus that was on it goes to the next item.
        await Options("lbx-act").Nth(1).DblClickAsync();
        await Expect(Options("lbx-act")).ToHaveTextAsync(["Bread", "Jam"]);
        await Expect(Options("lbx-act").Nth(1)).ToBeFocusedAsync();

        // Jam is the last one, so the focus goes back to Bread, and on to the list itself once that is gone too.
        await Page.Keyboard.PressAsync("Enter");
        await Expect(Options("lbx-act")).ToHaveTextAsync(["Bread"]);
        await Expect(Options("lbx-act").Nth(0)).ToBeFocusedAsync();

        await Page.Keyboard.PressAsync("Enter");
        await Expect(Options("lbx-act")).ToHaveCountAsync(0);
        await Expect(Page.Locator("#lbx-act .bit-lbx-emp")).ToHaveTextAsync("The basket is empty");
        await Expect(Page.Locator("#lbx-act [role=listbox]")).ToBeFocusedAsync();
    }

    [TestMethod]
    public async Task TheFocus_StaysWhereTheUserHasMovedIt_WhenAnItemIsTakenAway()
    {
        await OpenAsync(Url);

        await Options("lbx-act").Nth(0).ClickAsync();
        await Expect(Options("lbx-act").Nth(0)).ToHaveAttributeAsync("aria-selected", "true");

        // The item the keyboard was on goes, from a button that has the focus by then.
        await Page.Locator("#btn-remove-first").FocusAsync();
        await Page.Keyboard.PressAsync("Enter");
        await Expect(Options("lbx-act")).ToHaveTextAsync(["Butter", "Jam"]);
        await NextFramesAsync();
        await Expect(Page.Locator("#btn-remove-first")).ToBeFocusedAsync();

        // With the focus on nothing at all, it is not the list's to take either.
        await Options("lbx-act").Nth(0).FocusAsync();
        await Page.EvaluateAsync("() => document.activeElement.blur()");
        await NextFramesAsync();
        await Page.EvaluateAsync("() => document.querySelector('#btn-remove-first').click()");
        await Expect(Options("lbx-act")).ToHaveTextAsync(["Jam"]);
        await NextFramesAsync();
        Assert.IsTrue(await Page.EvaluateAsync<bool>("() => document.activeElement === document.body"), "the focus was not taken back.");
    }

    [TestMethod]
    public async Task AnEmptyList_IsATabStop_ThatSaysItIsEmpty()
    {
        await OpenAsync(Url);

        var list = Page.Locator("#lbx-empty [role=listbox]");

        await Page.Locator("#before-empty").FocusAsync();
        await Page.Keyboard.PressAsync("Tab");
        await Expect(list).ToBeFocusedAsync();

        if (IsFirefox is false) await Expect(list).ToHaveAccessibleDescriptionAsync("No items found");

        await Page.Keyboard.PressAsync("Tab");
        await Expect(Page.Locator("#after-empty")).ToBeFocusedAsync();
    }

    [TestMethod]
    public async Task ALongList_KeepsTheItemTheKeyboardIsOnInView()
    {
        await OpenAsync(Url);

        var list = Page.Locator("#lbx-long [role=listbox]");

        await Options("lbx-long").Nth(0).FocusAsync();
        await Page.Keyboard.PressAsync("End");

        await Expect(Text("long-value")).ToHaveTextAsync("30");
        await Expect(Options("lbx-long").Nth(29)).ToBeFocusedAsync();

        var listBox = (await list.BoundingBoxAsync())!;
        var last = (await Options("lbx-long").Nth(29).BoundingBoxAsync())!;

        Assert.IsTrue(listBox.Height < 8 * 16 + 4, $"the list is capped by MaxHeight ({listBox.Height}px).");
        Assert.IsTrue(last.Y >= listBox.Y - 1 && last.Y + last.Height <= listBox.Y + listBox.Height + 1, "the last item is scrolled into view.");
    }

    [TestMethod]
    public async Task TheArrows_KeepTheWholeItemInView()
    {
        await OpenAsync(Url);

        await Options("lbx-long").Nth(0).FocusAsync();

        // Each step on its own: a browser that scrolls to a focused item may leave part of it under the edge.
        async Task PressAndSeeAsync(string key, int item)
        {
            await Page.Keyboard.PressAsync(key);
            await Expect(Options("lbx-long").Nth(item)).ToBeFocusedAsync();
            await Page.WaitForFunctionAsync(@"() => {
                const l = document.querySelector('#lbx-long [role=listbox]').getBoundingClientRect();
                const o = document.activeElement.getBoundingClientRect();
                return o.top >= l.top - 1 && o.bottom <= l.bottom + 1;
            }", null, new() { Timeout = 5_000 });
        }

        for (var i = 1; i <= 10; i++) await PressAndSeeAsync("ArrowDown", i);
        for (var i = 9; i >= 0; i--) await PressAndSeeAsync("ArrowUp", i);
    }

    [TestMethod]
    public async Task AnEditForm_ValidatesTheList()
    {
        await OpenAsync(Url);

        await Page.Locator("#btn-submit").ClickAsync();

        await Expect(Page.Locator("#lbx-form .bit-lbx-err")).ToHaveTextAsync("Pick a fruit");
        await Expect(Page.Locator("#lbx-form [role=listbox]")).ToHaveAttributeAsync("aria-invalid", "true");
        await Expect(Page.Locator("#lbx-form [role=listbox]")).ToHaveAttributeAsync("aria-required", "true");
        await Expect(Text("form-submitted")).ToHaveTextAsync("False");

        await Options("lbx-form").Nth(3).ClickAsync();
        await Expect(Page.Locator("#lbx-form .bit-lbx-err")).ToHaveCountAsync(0);

        await Page.Locator("#btn-submit").ClickAsync();
        await Expect(Text("form-submitted")).ToHaveTextAsync("True");
    }

    [TestMethod]
    public async Task TheLists_HaveNoAxeViolations()
    {
        await OpenAsync(Url);

        await Options("lbx-single").Nth(1).ClickAsync();
        await Options("lbx-multi").Nth(0).ClickAsync();

        var list = Page.Locator("#lbx-single [role=listbox]");
        if (IsFirefox)
        {
            // In Firefox 159 a page where Playwright has computed this list's accessible name crashes once axe runs on
            // it, in either order, while each alone runs fine (#15521). So there the name is read off the label the list
            // points at, which has to be this list's own; axe's own rules still fail a list with no accessible name.
            var labelIds = (await list.GetAttributeAsync("aria-labelledby"))?.Split(' ', StringSplitOptions.RemoveEmptyEntries) ?? [];
            Assert.AreEqual(1, labelIds.Length, "The list is labelled by its label alone.");
            await Expect(Page.Locator("#lbx-single").Locator($"[id='{labelIds[0]}']")).ToHaveTextAsync("Fruit");
        }
        else
        {
            await Expect(list).ToHaveAccessibleNameAsync("Fruit");
        }

        await AssertNoAxeViolationsAsync("#lbx-single");
        await AssertNoAxeViolationsAsync("#lbx-multi");
        await AssertNoAxeViolationsAsync("#lbx-long");
        await AssertNoAxeViolationsAsync("#lbx-act");
        await AssertNoAxeViolationsAsync("#lbx-template");
        await AssertNoAxeViolationsAsync("#lbx-empty");
    }

    [TestMethod]
    public async Task ForcedColors_DrawTheSelectedItemInHighlight()
    {
        if (IsWebKit) Assert.Inconclusive("WebKit does not emulate forced colors.");

        await OpenAsync(Url);
        await Options("lbx-single").Nth(0).ClickAsync();
        await Page.EmulateMediaAsync(new() { ForcedColors = ForcedColors.Active });

        await Expect(Options("lbx-single").Nth(0)).ToHaveCSSAsync("background-color", await Page.ResolveColorAsync("Highlight"));
        await Expect(Options("lbx-single").Nth(2)).ToHaveCSSAsync("color", await Page.ResolveColorAsync("GrayText"));
    }
}
