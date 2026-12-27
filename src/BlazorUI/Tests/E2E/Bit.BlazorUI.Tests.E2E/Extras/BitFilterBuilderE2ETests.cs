namespace Bit.BlazorUI.Tests.E2E.Extras;

/// <summary>
/// BitFilterBuilder (BL-57 PR 2 and 3) on /e2e/filterbuilder, in every engine: a filter put together with the mouse and with the
/// keyboard alone; the text being typed never taken back by the filter it changes; the editors following the field and the
/// operator (text, a range of numbers, a calendar, a list of options); the focus after a part is added or removed; what is
/// wrong with a condition shown once the focus leaves it, never while its own lists are open; a filter set by the page;
/// an editor of the app's own; a preset picked with the mouse and with the keyboard, a group negated and the sentence under
/// the builder following both; a read-only builder that can be read and not changed; the controls in a row or one under another by the width they have, right to left too; a
/// disabled builder; and axe scans of each of them.
/// </summary>
[TestClass]
[E2ERetry]
public class BitFilterBuilderE2ETests : E2ETestBase
{
    private const string Url = "/e2e/filterbuilder";

    private ILocator Builder(string id = "flb") => Page.Locator($"#{id}");

    private ILocator Conditions(string id = "flb") => Builder(id).Locator(".bit-flb-cnd");

    private ILocator Said => Page.Locator("#flb-said");

    private ILocator Issues => Builder().Locator(".bit-flb-iss");

    private static ILocator Field(ILocator condition) => condition.GetByRole(AriaRole.Combobox, new() { Name = "Field", Exact = true });

    private static ILocator Operator(ILocator condition) => condition.GetByRole(AriaRole.Combobox, new() { Name = "Operator", Exact = true });

    // The list of an open picker is moved to the body, and one is open at a time.
    private async Task PickAsync(ILocator picker, string option)
    {
        await picker.ClickAsync();
        await Expect(picker).ToHaveAttributeAsync("aria-expanded", "true");
        await Page.GetByRole(AriaRole.Option, new() { Name = option, Exact = true }).And(Page.Locator(":visible")).ClickAsync();
        await Expect(picker).ToHaveAttributeAsync("aria-expanded", "false");
        await Expect(picker).ToContainTextAsync(option);
        // The picker takes the focus back as its list closes, a round trip later: text typed elsewhere before that is lost.
        await Expect(picker).ToBeFocusedAsync();
    }

    private static async Task<LocatorBoundingBoxResult> BoxAsync(ILocator locator) => (await locator.BoundingBoxAsync())!;

    [TestMethod]
    public async Task Prerender_TheServerHtml_AlreadyHoldsTheFilter()
    {
        var html = await (await Page.APIRequest.GetAsync($"{BaseUrl}{Url}")).TextAsync();

        StringAssert.Contains(html, "id=\"flb\"");
        StringAssert.Contains(html, "bit-flb-cnd");
        StringAssert.Contains(html, "All of the following conditions");
    }

    [TestMethod]
    public async Task TheMouse_PutsAFilterTogether()
    {
        await OpenAsync(Url);
        var builder = Builder("flb-empty");
        var said = Page.Locator("#flb-empty-said");
        await Expect(builder.Locator(".bit-flb-emp")).ToHaveTextAsync("Everything is shown.");

        await builder.GetByRole(AriaRole.Button, new() { Name = "Add condition" }).ClickAsync();
        var first = Conditions("flb-empty").First;
        await Expect(Field(first)).ToBeFocusedAsync();
        await Expect(builder.Locator(".bit-flb-emp")).ToHaveCountAsync(0);

        await PickAsync(Field(first), "Quantity");
        await PickAsync(Operator(first), "is between");
        await first.GetByRole(AriaRole.Spinbutton, new() { Name = "From" }).FillAsync("3");
        await first.GetByRole(AriaRole.Spinbutton, new() { Name = "To" }).FillAsync("8");
        await Expect(said).ToContainTextAsync("Quantity is between 3 and 8");

        await builder.GetByRole(AriaRole.Button, new() { Name = "Add group" }).ClickAsync();
        var nested = builder.Locator(".bit-flb-nst .bit-flb-cnd");
        await Expect(nested).ToHaveCountAsync(1);
        await Expect(Field(nested)).ToBeFocusedAsync();
        await Expect(builder.Locator(".bit-flb-liv")).ToContainTextAsync("Group added");

        await PickAsync(Field(nested), "State");
        await PickAsync(Operator(nested), "is any of");
        var values = nested.GetByRole(AriaRole.Combobox, new() { Name = "Value", Exact = true });
        await values.ClickAsync();
        await Page.GetByRole(AriaRole.Option, new() { Name = "Open", Exact = true }).And(Page.Locator(":visible")).ClickAsync();
        await Page.GetByRole(AriaRole.Option, new() { Name = "Waiting", Exact = true }).And(Page.Locator(":visible")).ClickAsync();
        await Page.Keyboard.PressAsync("Escape");
        await Expect(said).ToContainTextAsync("Open");
        await Expect(said).ToContainTextAsync("Waiting");
        await Expect(said).ToContainTextAsync("Quantity is between 3 and 8");
    }

    [TestMethod]
    public async Task TheKeyboardAlone_PutsAConditionTogether()
    {
        await OpenAsync(Url);

        await Builder("flb-empty").GetByRole(AriaRole.Button, new() { Name = "Add condition" }).FocusAsync();
        await Page.Keyboard.PressAsync("Enter");
        var condition = Conditions("flb-empty").First;
        var field = Field(condition);
        await Expect(field).ToBeFocusedAsync();

        await Page.Keyboard.PressAsync("Enter");
        await Expect(field).ToHaveAttributeAsync("aria-expanded", "true");
        await Expect(Page.GetByRole(AriaRole.Option, new() { Name = "Name", Exact = true }).And(Page.Locator(":visible"))).ToBeFocusedAsync();
        await Page.Keyboard.PressAsync("Enter");
        await Expect(field).ToHaveAttributeAsync("aria-expanded", "false");
        await Expect(field).ToBeFocusedAsync();
        await Expect(Operator(condition)).ToContainTextAsync("contains");

        await Page.Keyboard.PressAsync("Tab");
        await Expect(Operator(condition)).ToBeFocusedAsync();
        await Page.Keyboard.PressAsync("Tab");
        var value = condition.GetByRole(AriaRole.Textbox, new() { Name = "Value" });
        await Expect(value).ToBeFocusedAsync();
        await Page.Keyboard.TypeAsync("desk");
        await Expect(Page.Locator("#flb-empty-said")).ToContainTextAsync("desk");

        await Page.Keyboard.PressAsync("Tab");
        await Expect(condition.GetByRole(AriaRole.Button, new() { Name = "Remove condition" })).ToBeFocusedAsync();
        await Page.Keyboard.PressAsync("Enter");
        await Expect(Conditions("flb-empty")).ToHaveCountAsync(0);
        await Expect(Builder("flb-empty").GetByRole(AriaRole.Button, new() { Name = "Add condition" })).ToBeFocusedAsync();
    }

    [TestMethod]
    public async Task TypingAValue_KeepsWhatIsTyped_AndChangesTheFilterOnceItPauses()
    {
        await OpenAsync(Url);
        var value = Conditions().First.GetByRole(AriaRole.Textbox, new() { Name = "Value" });

        await value.FocusAsync();
        await value.PressAsync("End");
        await Page.Keyboard.TypeAsync(" of the hall");
        await Expect(Said).ToContainTextAsync("lamp of the hall");
        // In the middle of the text, across the changes of the filter: the caret stays where it is.
        await value.PressAsync("Home");
        await Page.Keyboard.TypeAsync("big ", new() { Delay = 120 });
        await Expect(Said).ToContainTextAsync("big lamp of the hall");
        await Page.WaitForTimeoutAsync(500);
        await Page.Keyboard.TypeAsync("old ");
        await Expect(Said).ToContainTextAsync("big old lamp of the hall");
        await Expect(value).ToHaveValueAsync("big old lamp of the hall");
        await Expect(value).ToBeFocusedAsync();
    }

    [TestMethod]
    public async Task ADate_IsPickedFromTheCalendar()
    {
        await OpenAsync(Url);
        var condition = Conditions().First;
        await PickAsync(Field(condition), "Created");
        await PickAsync(Operator(condition), "is after");

        await condition.Locator(".bit-flb-val input").First.ClickAsync();
        // The calendar is moved to the body and its days are named by their dates: the fifteenth of the month shown.
        await Page.Locator("[id*='-day-'][id$='-15']:visible").First.ClickAsync();

        await Expect(Said).ToContainTextAsync("Created is after");
        await Expect(Said).ToContainTextAsync("15");
    }

    [TestMethod]
    public async Task RemovingAPart_MovesTheFocusToTheOneThatTakesItsPlace()
    {
        await OpenAsync(Url);

        await Conditions().First.GetByRole(AriaRole.Button, new() { Name = "Remove condition" }).ClickAsync();
        await Expect(Conditions()).ToHaveCountAsync(2);
        await Expect(Said).Not.ToContainTextAsync("lamp");
        await Expect(Field(Conditions().First)).ToBeFocusedAsync();
        await Expect(Builder().Locator(".bit-flb-liv")).ToContainTextAsync("Condition removed");

        await Builder().GetByRole(AriaRole.Button, new() { Name = "Remove group" }).ClickAsync();
        await Expect(Builder().Locator(".bit-flb-nst")).ToHaveCountAsync(0);
        await Expect(Conditions()).ToHaveCountAsync(1);
        // A group gone, the focus goes to how its parent matches.
        await Expect(Builder().GetByRole(AriaRole.Combobox, new() { Name = "Match", Exact = true })).ToBeFocusedAsync();
    }

    [TestMethod]
    public async Task WhatIsWrong_IsShownOnceTheFocusLeavesTheCondition_NotWhileItsListIsOpen()
    {
        await OpenAsync(Url);
        await Builder().GetByRole(AriaRole.Button, new() { Name = "Add condition" }).First.ClickAsync();
        var added = Builder().Locator(".bit-flb-otm > .bit-flb-chd > .bit-flb-cnd").Last;
        await Expect(Field(added)).ToBeFocusedAsync();

        await Field(added).ClickAsync();
        await Expect(Field(added)).ToHaveAttributeAsync("aria-expanded", "true");
        await Page.WaitForTimeoutAsync(500);
        await Expect(Issues).ToHaveCountAsync(0);
        await Page.GetByRole(AriaRole.Option, new() { Name = "Name", Exact = true }).And(Page.Locator(":visible")).ClickAsync();

        await Page.Keyboard.PressAsync("Tab");
        await Page.Keyboard.PressAsync("Tab");
        await Page.WaitForTimeoutAsync(500);
        await Expect(Issues).ToHaveCountAsync(0);

        await Page.Locator("#flb-validate").FocusAsync();
        await Expect(Issues).ToHaveTextAsync("Enter a value.");
        var value = added.GetByRole(AriaRole.Textbox, new() { Name = "Value" });
        await Expect(value).ToHaveAttributeAsync("aria-invalid", "true");

        await value.FillAsync("x");
        await Expect(Issues).ToHaveCountAsync(0);
        await Expect(Said).ToContainTextAsync("x");
    }

    [TestMethod]
    public async Task Validate_ShowsEveryProblem_AndFocusesTheFirst()
    {
        await OpenAsync(Url);
        await Page.Locator("#flb-validate").ClickAsync();
        await Expect(Page.Locator("#flb-valid")).ToHaveTextAsync("True");

        await Conditions().First.GetByRole(AriaRole.Textbox, new() { Name = "Value" }).FillAsync("");
        await Builder().GetByRole(AriaRole.Button, new() { Name = "Add condition" }).First.ClickAsync();
        await Page.Locator("#flb-validate").ClickAsync();

        await Expect(Page.Locator("#flb-valid")).ToHaveTextAsync("False");
        await Expect(Issues).ToHaveTextAsync(["Enter a value.", "Choose a field."]);
        await Expect(Conditions().First.GetByRole(AriaRole.Textbox, new() { Name = "Value" })).ToBeFocusedAsync();
        await Expect(Builder().Locator(".bit-flb-liv")).ToContainTextAsync("2 problems");
        await AssertNoAxeViolationsAsync("#bound");
    }

    [TestMethod]
    public async Task ThePage_SetsAndClearsTheFilter_AndFocusesIt()
    {
        await OpenAsync(Url);

        await Page.Locator("#flb-set").ClickAsync();
        await Expect(Conditions()).ToHaveCountAsync(1);
        await Expect(Conditions().GetByRole(AriaRole.Spinbutton, new() { Name = "Value" })).ToHaveValueAsync("7");
        await Expect(Page.Locator("#flb-changes")).ToHaveTextAsync("0");

        await Page.Locator("#flb-focus").ClickAsync();
        await Expect(Field(Conditions().First)).ToBeFocusedAsync();

        await Page.Locator("#flb-clear").ClickAsync();
        await Expect(Conditions()).ToHaveCountAsync(0);
        await Expect(Page.Locator("#flb-changes")).ToHaveTextAsync("1");
    }

    [TestMethod]
    public async Task AnEditorOfTheApps_SetsTheValue()
    {
        await OpenAsync(Url);
        var slider = Builder("flb-editor").GetByRole(AriaRole.Slider, new() { Name = "Value" });
        await Expect(slider).ToHaveValueAsync("2");

        await slider.FocusAsync();
        await Page.Keyboard.PressAsync("ArrowRight");

        await Expect(Page.Locator("#flb-editor-said")).ToContainTextAsync("Rating is 3");
    }

    [TestMethod]
    public async Task APreset_ReplacesTheFilter_AndTheFocusStaysOnItsMenu()
    {
        await OpenAsync(Url);
        var builder = Builder("flb-presets");
        var summary = builder.Locator(".bit-flb-sum");
        var menu = builder.GetByRole(AriaRole.Button, new() { Name = "Presets", Exact = true });
        await Expect(summary).ToContainTextAsync("Name contains");

        await menu.ClickAsync();
        await Expect(menu).ToHaveAttributeAsync("aria-expanded", "true");
        await Page.GetByRole(AriaRole.Menuitem, new() { Name = "Lamps", Exact = true }).ClickAsync();
        await Expect(Conditions("flb-presets")).ToHaveCountAsync(3);
        await Expect(summary).ToContainTextAsync("Price is less than 100");
        await Expect(builder.Locator(".bit-flb-liv")).ToContainTextAsync("Lamps applied");
        await Expect(menu).ToHaveAttributeAsync("aria-expanded", "false");
        await Expect(menu).ToBeFocusedAsync();

        // With the keyboard alone: the menu opened, its first item chosen, which leaves nothing in the filter.
        await Page.Keyboard.PressAsync("Enter");
        await Expect(Page.GetByRole(AriaRole.Menuitem, new() { Name = "Everything", Exact = true })).ToBeFocusedAsync();
        await AssertNoAxeViolationsAsync("#presets");
        await Page.Keyboard.PressAsync("Enter");
        await Expect(Conditions("flb-presets")).ToHaveCountAsync(0);
        await Expect(summary).ToHaveCountAsync(0);
        await Expect(menu).ToBeFocusedAsync();
    }

    [TestMethod]
    public async Task AGroup_IsNegated_AndTheSummarySaysSo()
    {
        await OpenAsync(Url);
        var builder = Builder("flb-presets");
        var match = builder.GetByRole(AriaRole.Combobox, new() { Name = "Match", Exact = true });

        await PickAsync(match, "None");
        await Expect(builder.Locator(".bit-flb-sum")).ToContainTextAsync("not (Name contains");
        await Expect(builder.GetByRole(AriaRole.Group, new() { Name = "None of the following conditions" })).ToHaveCountAsync(1);
        // The sentence is seen, and is what describes the group to a screen reader too.
        await Expect(builder.Locator(".bit-flb-otm")).ToHaveAccessibleDescriptionAsync(new System.Text.RegularExpressions.Regex("^not \\(Name contains"));
    }

    [TestMethod]
    public async Task AReadOnlyBuilder_IsReadWithTheKeyboard_AndNotChanged()
    {
        await OpenAsync(Url);
        var builder = Builder("flb-readonly");
        await Expect(builder.GetByRole(AriaRole.Button, new() { NameRegex = new("Add|Remove|Presets") })).ToHaveCountAsync(0);

        var first = Conditions("flb-readonly").First;
        var value = first.GetByRole(AriaRole.Textbox, new() { Name = "Value" });
        await value.FocusAsync();
        await Expect(value).ToBeFocusedAsync();
        await Page.Keyboard.TypeAsync("x");
        await Page.WaitForTimeoutAsync(500);
        await Expect(value).ToHaveValueAsync("lamp");
        await Expect(value).ToHaveAttributeAsync("readonly", "");

        // The list of a picker can be opened to be read; choosing in it changes nothing.
        await Field(first).ClickAsync();
        var option = Page.GetByRole(AriaRole.Option, new() { Name = "Quantity", Exact = true }).And(Page.Locator(":visible"));
        await Expect(Field(first)).ToHaveAttributeAsync("aria-expanded", "true");
        await option.ClickAsync(new() { Force = true });
        await Page.WaitForTimeoutAsync(300);
        await Expect(Field(first)).ToContainTextAsync("Name");
        await Expect(Field(first)).ToHaveAttributeAsync("aria-readonly", "true");
        await Expect(Conditions("flb-readonly")).ToHaveCountAsync(3);
    }

    [TestMethod]
    public async Task TheControls_StandInARow_AndOneUnderAnotherWhereThereIsNoRoom()
    {
        await OpenAsync(Url);
        var condition = Conditions().First;

        var field = await BoxAsync(condition.Locator(".bit-flb-fld"));
        var op = await BoxAsync(condition.Locator(".bit-flb-opr"));
        var value = await BoxAsync(condition.Locator(".bit-flb-val"));
        Assert.AreEqual(field.Y, op.Y, 1.0);
        Assert.AreEqual(field.Y, value.Y, 1.0);
        Assert.IsTrue(field.X < op.X && op.X < value.X);

        await Page.SetViewportSizeAsync(320, 900);
        await NextFramesAsync();
        field = await BoxAsync(condition.Locator(".bit-flb-fld"));
        op = await BoxAsync(condition.Locator(".bit-flb-opr"));
        value = await BoxAsync(condition.Locator(".bit-flb-val"));
        Assert.IsTrue(field.Y + field.Height <= op.Y && op.Y + op.Height <= value.Y, "The controls are not one under another at 320 pixels.");
        Assert.AreEqual(0, await Builder().EvaluateAsync<int>("""
            el => {
                const end = el.getBoundingClientRect().right + 0.5;
                return [...el.querySelectorAll('*')].filter(e => !e.closest('.bit-flb-dsc, .bit-flb-liv') && e.getClientRects().length && getComputedStyle(e).position !== 'fixed'
                    && !e.closest('.bit-input-hidden') && e.getBoundingClientRect().right > end).length;
            }
            """), "Something sticks out of the builder at 320 pixels.");
        await AssertNoAxeViolationsAsync("#bound");
    }

    [TestMethod]
    public async Task RightToLeft_MirrorsTheRowsAndTheGuideOfAGroup()
    {
        await OpenAsync(Url);
        var condition = Conditions("flb-rtl").First;

        var field = await BoxAsync(condition.Locator(".bit-flb-fld"));
        var value = await BoxAsync(condition.Locator(".bit-flb-val"));
        var remove = await BoxAsync(condition.Locator(".bit-flb-rem"));
        Assert.IsTrue(field.X > value.X && value.X > remove.X);
        Assert.AreNotEqual(await ComputedStyleAsync("#flb-rtl .bit-flb-nst", "border-left-width"), await ComputedStyleAsync("#flb-rtl .bit-flb-nst", "border-right-width"));
        Assert.AreEqual(await ComputedStyleAsync("#flb .bit-flb-nst", "border-left-width"), await ComputedStyleAsync("#flb-rtl .bit-flb-nst", "border-right-width"));
    }

    [TestMethod]
    public async Task ADisabledBuilder_TakesNoClicks()
    {
        await OpenAsync(Url);

        await Conditions("flb-disabled").First.Locator(".bit-flb-rem").ClickAsync(new() { Force = true });
        await Field(Conditions("flb-disabled").First).ClickAsync(new() { Force = true });
        await Page.WaitForTimeoutAsync(300);

        await Expect(Conditions("flb-disabled")).ToHaveCountAsync(3);
        await Expect(Field(Conditions("flb-disabled").First)).ToHaveAttributeAsync("aria-expanded", "false");
    }

    [TestMethod]
    public async Task Axe_EveryBuilder_AndAnOpenListAndCalendar_HasNoWcagAOrAAViolation()
    {
        await OpenAsync(Url);

        foreach (var section in new[] { "#bound", "#empty", "#editor", "#presets", "#rtl", "#readonly", "#disabled" })
        {
            await AssertNoAxeViolationsAsync(section);
        }

        await PickAsync(Field(Conditions().First), "State");
        await PickAsync(Operator(Conditions().First), "is any of");
        var values = Conditions().First.GetByRole(AriaRole.Combobox, new() { Name = "Value", Exact = true });
        await values.ClickAsync();
        await Expect(values).ToHaveAttributeAsync("aria-expanded", "true");
        await AssertPopupHasNoAxeViolationsAsync(values, Page.GetByRole(AriaRole.Option, new() { Name = "Waiting", Exact = true }));
        await Page.Keyboard.PressAsync("Escape");
        await Expect(values).ToHaveAttributeAsync("aria-expanded", "false");
        await Expect(values).ToBeFocusedAsync();

        await PickAsync(Field(Conditions().First), "Created");
        await Conditions().First.Locator(".bit-flb-val input").First.ClickAsync();
        await AssertPopupHasNoAxeViolationsAsync(Conditions().First.Locator(".bit-dtp-wrp"), Page.Locator("[id*='-day-'][id$='-15']"));
    }

    // The popup of a picker is moved to the body while it is open, out of the section the builder is in, so it is scanned by
    // its own root, named after the element that opens it, besides the section.
    private async Task AssertPopupHasNoAxeViolationsAsync(ILocator opener, ILocator part)
    {
        var popup = $"[id='{await opener.GetAttributeAsync("id")}-callout']";
        await Expect(Page.Locator(popup)).ToBeVisibleAsync();
        await Expect(Page.Locator(popup).Locator(part).First).ToBeVisibleAsync();
        await AssertNoAxeViolationsAsync(popup);
        await AssertNoAxeViolationsAsync("#bound");
    }
}
