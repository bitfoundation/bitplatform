namespace Bit.BlazorUI.Tests.E2E.Extras;

/// <summary>
/// The filter tree of BitDataGrid and its BitDataGridFilterBuilder (BL-57 PR 4) on /e2e/data-grid/advanced-filter, in every
/// engine: a filter built in the panel and applied by its button alone, the last text typed included; the focus in the panel
/// and back on the button; Escape and Cancel dropping what was built; a condition still to be finished keeping the panel open;
/// a preset; the column filters, the search, Clear filters and an export beside the filter; a server grid given it; the number
/// on the button and in its name; the panel at the end of the page, right to left too, and on a phone; and axe scans.
/// </summary>
[TestClass]
[E2ERetry]
public class BitDataGridAdvancedFilterE2ETests : BitDataGridE2ETestBase
{
    private const string Url = "/e2e/data-grid/advanced-filter";

    private ILocator OpenButton(string gridId) => Toolbar(gridId).Locator("button[aria-haspopup=dialog]");

    // One panel is open at a time, and those that closed are hidden.
    private ILocator Panel => Page.GetByRole(AriaRole.Dialog, new() { Name = "Filter builder" });

    private ILocator Conditions => Panel.Locator(".bit-flb-cnd");

    private ILocator PanelButton(string name) => Panel.GetByRole(AriaRole.Button, new() { Name = name, Exact = true });

    private async Task OpenPanelAsync(string gridId)
    {
        await OpenButton(gridId).ClickAsync();
        await Expect(Panel).ToBeVisibleAsync();
    }

    private async Task PickAsync(ILocator picker, string option)
    {
        await picker.ClickAsync();
        await Expect(picker).ToHaveAttributeAsync("aria-expanded", "true");
        await Page.GetByRole(AriaRole.Option, new() { Name = option, Exact = true }).And(Page.Locator(":visible")).ClickAsync();
        await Expect(picker).ToHaveAttributeAsync("aria-expanded", "false");
        await Expect(picker).ToContainTextAsync(option);
        await Expect(picker).ToBeFocusedAsync();
    }

    private static ILocator Picker(ILocator condition, string name) => condition.GetByRole(AriaRole.Combobox, new() { Name = name, Exact = true });

    [TestMethod]
    public async Task Prerender_TheServerHtml_AlreadyHoldsTheFilteredRowsAndTheButton()
    {
        var html = await (await Page.APIRequest.GetAsync($"{BaseUrl}{Url}")).TextAsync();

        StringAssert.Contains(html, "Conditions applied: 3");
        Assert.IsFalse(html.Contains("Cookbook</"), "a row the filter leaves out is in the server's HTML");
    }

    [TestMethod]
    public async Task AFilterBuiltInThePanel_IsAppliedByItsButtonAlone_AndTheFocusGoesBack()
    {
        await OpenAsync(Url);
        await ExpectColumnAsync("grid-adv", 2, "Laptop", "Drone", "Camera");
        await Expect(OpenButton("grid-adv")).ToHaveAccessibleNameAsync("Filter builder. Conditions applied: 3");

        await OpenPanelAsync("grid-adv");
        await Expect(Conditions).ToHaveCountAsync(3);
        await UntilAsync(() => Panel.EvaluateAsync<bool>("el => el.contains(document.activeElement)"), "The focus did not move into the panel.");

        // The group goes, and a condition on a property no column shows comes in.
        await Panel.GetByRole(AriaRole.Button, new() { Name = "Remove group" }).ClickAsync();
        await Expect(Conditions).ToHaveCountAsync(1);
        await Panel.GetByRole(AriaRole.Button, new() { Name = "Add condition" }).ClickAsync();
        await PickAsync(Picker(Conditions.Nth(1), "Field"), "Supplier");
        await ExpectColumnAsync("grid-adv", 2, "Laptop", "Drone", "Camera");
        await Expect(Text("adv-count")).ToHaveTextAsync("0");

        // Applied right after the last key, before the box has raised what was typed.
        await Conditions.Nth(1).GetByRole(AriaRole.Textbox, new() { Name = "Value" }).PressSequentiallyAsync("acme");
        await PanelButton("Apply").ClickAsync();

        await Expect(Panel).ToHaveCountAsync(0);
        await ExpectColumnAsync("grid-adv", 2, "Laptop", "Lamp");
        await Expect(Text("adv-count")).ToHaveTextAsync("1");
        await Expect(Text("adv-log")).ToContainTextAsync("acme");
        await Expect(LiveRegion("grid-adv")).ToContainTextAsync("Filter applied. Rows: 2");
        await ExpectFocusedAsync(OpenButton("grid-adv"));
        await Expect(OpenButton("grid-adv")).ToHaveAccessibleNameAsync("Filter builder. Conditions applied: 2");
    }

    [TestMethod]
    [DataRow("Escape")]
    [DataRow("Cancel")]
    public async Task LeavingThePanel_DropsWhatWasBuilt(string by)
    {
        await OpenAsync(Url);
        await OpenPanelAsync("grid-adv");
        await PanelButton("Clear").ClickAsync();
        await Expect(Conditions).ToHaveCountAsync(0);

        if (by is "Escape") await Page.Keyboard.PressAsync("Escape");
        else await PanelButton("Cancel").ClickAsync();
        await Expect(Panel).ToHaveCountAsync(0);
        await ExpectFocusedAsync(OpenButton("grid-adv"));
        await ExpectColumnAsync("grid-adv", 2, "Laptop", "Drone", "Camera");

        await OpenPanelAsync("grid-adv");
        await Expect(Conditions).ToHaveCountAsync(3);
        await Expect(Text("adv-count")).ToHaveTextAsync("0");
    }

    [TestMethod]
    public async Task TheKeyboardAlone_OpensThePanel_AndAppliesAnEmptyFilter()
    {
        await OpenAsync(Url);
        await OpenButton("grid-adv").FocusAsync();
        await Page.Keyboard.PressAsync("Enter");
        await Expect(Panel).ToBeVisibleAsync();

        await PanelButton("Clear").FocusAsync();
        await Page.Keyboard.PressAsync("Enter");
        await Expect(Conditions).ToHaveCountAsync(0);
        await PanelButton("Apply").FocusAsync();
        await Page.Keyboard.PressAsync("Enter");

        await Expect(DataRows("grid-adv")).ToHaveCountAsync(7);
        await Expect(LiveRegion("grid-adv")).ToContainTextAsync("Filter cleared. Rows: 7");
        await ExpectFocusedAsync(OpenButton("grid-adv"));
        await Expect(OpenButton("grid-adv")).ToHaveAccessibleNameAsync("Filter builder");
    }

    [TestMethod]
    public async Task AConditionStillToBeFinished_KeepsThePanelOpen_WithTheFocusOnIt()
    {
        await OpenAsync(Url);
        await OpenPanelAsync("grid-adv");
        await Panel.GetByRole(AriaRole.Button, new() { Name = "Add condition" }).First.ClickAsync();
        await PanelButton("Apply").ClickAsync();

        await Expect(Panel.Locator(".bit-flb-iss")).ToHaveTextAsync("Choose a field.");
        await Expect(Panel).ToBeVisibleAsync();
        await UntilAsync(() => Panel.EvaluateAsync<bool>("el => document.activeElement?.closest('.bit-flb-cnd') != null"), "The focus is not on the condition to finish.");
        await AssertNoAxeViolationsAsync(".adv-panel");
    }

    [TestMethod]
    public async Task APreset_TheColumnFilters_TheSearch_AndAnExport_WorkTogether_UntilClearFilters()
    {
        await OpenAsync(Url);
        await OpenPanelAsync("grid-adv");
        await Panel.GetByRole(AriaRole.Button, new() { Name = "Presets" }).ClickAsync();
        await Page.GetByRole(AriaRole.Menuitem, new() { Name = "From Acme" }).ClickAsync();
        await Expect(Conditions).ToHaveCountAsync(1);
        await PanelButton("Apply").ClickAsync();
        await ExpectColumnAsync("grid-adv", 2, "Laptop", "Lamp", "Cookbook");

        await FilterRow("grid-adv").GetByRole(AriaRole.Textbox, new() { Name = "Filter by Name" }).FillAsync("la");
        await ExpectColumnAsync("grid-adv", 2, "Laptop", "Lamp");
        await Toolbar("grid-adv").GetByRole(AriaRole.Searchbox).FillAsync("lamp");
        await ExpectColumnAsync("grid-adv", 2, "Lamp");

        var download = await Page.RunAndWaitForDownloadAsync(() => Toolbar("grid-adv").GetByRole(AriaRole.Button, new() { Name = "Export CSV" }).ClickAsync());
        var csv = await System.IO.File.ReadAllTextAsync(await download.PathAsync());
        StringAssert.Contains(csv, "Lamp");
        Assert.IsFalse(csv.Contains("Laptop"));

        await Toolbar("grid-adv").GetByRole(AriaRole.Searchbox).FillAsync("");
        await ExpectColumnAsync("grid-adv", 2, "Laptop", "Lamp");
        await Toolbar("grid-adv").GetByRole(AriaRole.Button, new() { Name = "Clear filters" }).ClickAsync();
        await Expect(DataRows("grid-adv")).ToHaveCountAsync(7);
        await Expect(Text("adv-count")).ToHaveTextAsync("2");
        await Expect(Text("adv-log")).ToHaveTextAsync("");
    }

    [TestMethod]
    public async Task AServerGrid_IsGivenTheFilter_AndGoesToTheFirstPage()
    {
        await OpenAsync(Url);
        await Pagers("grid-adv-server").GetByRole(AriaRole.Button, new() { Name = "Next page" }).ClickAsync();
        await ExpectColumnAsync("grid-adv-server", 2, "Lamp", "Drone", "Camera");

        await OpenPanelAsync("grid-adv-server");
        // A list of conditions, with no groups.
        await Expect(Panel.GetByRole(AriaRole.Button, new() { Name = "Add group" })).ToHaveCountAsync(0);
        await Panel.GetByRole(AriaRole.Button, new() { Name = "Add condition" }).ClickAsync();
        await PickAsync(Picker(Conditions.First, "Field"), "Stock");
        await PickAsync(Picker(Conditions.First, "Operator"), "is greater than");
        await Conditions.First.GetByRole(AriaRole.Spinbutton, new() { Name = "Value" }).FillAsync("50");
        await PanelButton("Apply").ClickAsync();

        await ExpectColumnAsync("grid-adv-server", 2, "Novel", "Cookbook");
        await Expect(Text("server-log")).ToHaveTextAsync("Stock is greater than 50");
        await Expect(OpenButton("grid-adv-server")).ToHaveAccessibleNameAsync("Filter builder. Conditions applied: 1");
    }

    [TestMethod]
    public async Task TheIconOnlyButton_DrawsItsGlyphAndItsNumber_InsideTheGrid()
    {
        await OpenAsync(Url);
        var button = OpenButton("grid-adv-icon");
        await Expect(button).ToHaveAccessibleNameAsync("Filter builder. Conditions applied: 1");
        await Expect(button.Locator(".bit-dtg-btn-cnt")).ToHaveTextAsync("1");

        // The glyph comes from the font the package ships, not from a fallback of the page's.
        await WaitForJsAsync("() => [...document.fonts].some(f => f.status === 'loaded' && f.family.includes('Extras'))");
        Assert.AreEqual("\"\uE71C\"", await button.Locator("i").EvaluateAsync<string>("el => getComputedStyle(el, '::before').content"));

        var (grid, box) = (await BoxAsync(Grid("grid-adv-icon")), await BoxAsync(button));
        Assert.IsTrue(box.X >= grid.X && box.X + box.Width <= grid.X + grid.Width, "The button sticks out of the grid.");
        await AssertNoAxeViolationsAsync("#icon");
    }

    [TestMethod]
    [DataRow("grid-adv", 1280, false)]
    [DataRow("grid-adv-rtl", 1280, true)]
    [DataRow("grid-adv", 360, false)]
    [DataRow("grid-adv-rtl", 360, true)]
    public async Task ThePanel_OpensAtTheEndOfThePage_AndFitsIt(string gridId, int width, bool rtl)
    {
        await Page.SetViewportSizeAsync(width, 740);
        await OpenAsync(Url);
        await OpenPanelAsync(gridId);

        // Wherever its opening slides from, it ends against the end edge, all of it on the page.
        await UntilAsync(async () =>
        {
            var box = await BoxAsync(Panel);
            return box.X >= -1 && box.X + box.Width <= width + 1 && (rtl ? Math.Abs(box.X) <= 1 : Math.Abs(box.X + box.Width - width) <= 1);
        }, "The panel is not at the end edge of the page.");

        Assert.IsTrue(await Panel.EvaluateAsync<bool>("el => [...el.querySelectorAll('.bit-flb-cnd, .bit-dtg-fba')].every(e => e.scrollWidth <= e.clientWidth + 1)"), "Something in the panel is cut off.");
        var apply = await BoxAsync(PanelButton("Apply"));
        Assert.IsTrue(apply.Y + apply.Height <= 740, "Apply is below the fold.");
        if (gridId is "grid-adv") await AssertNoAxeViolationsAsync(".adv-panel");
    }
}
