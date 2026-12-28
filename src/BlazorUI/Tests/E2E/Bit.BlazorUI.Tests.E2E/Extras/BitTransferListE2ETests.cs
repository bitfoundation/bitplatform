namespace Bit.BlazorUI.Tests.E2E.Extras;

/// <summary>
/// End-to-end tests of BitTransferList (/e2e/transferlist) in a real browser: moving items with the buttons, a double click,
/// Enter and Delete; where the focus is after each; what is said of a move; a page that is asked first; an EditForm that is
/// validated and never submitted by the buttons in it; the read-only and disabled looks; the lists side by side, stacked and
/// mirrored, with the arrows of the buttons pointing where the items go; axe; and forced colors.
/// </summary>
[TestClass]
[E2ERetry]
public class BitTransferListE2ETests : E2ETestBase
{
    private const string Url = "/e2e/transferlist";

    private ILocator List(string id, int panel) => Page.Locator($"#{id} [role=listbox]").Nth(panel);

    private ILocator Options(string id, int panel) => List(id, panel).Locator("[role=option]");

    private ILocator Option(string id, int panel, string text) => Options(id, panel).Filter(new() { HasText = text });

    private ILocator Button(string id, string name) => Page.Locator($"#{id} .bit-tsl-btn[aria-label='{name}']");

    private ILocator Text(string id) => Page.Locator($"#{id}");

    private ILocator Said(string id) => Page.Locator($"#{id} .bit-tsl-liv");

    [TestMethod]
    public async Task TheButtons_MoveTheMarkedItems_AndKeepTheFocus()
    {
        await OpenAsync(Url);

        await Expect(Options("tsl-basic", 0)).ToHaveTextAsync(["Ada", "Barbara", "Dennis", "Grace", "Linus"]);
        await Expect(Button("tsl-basic", "Move to Chosen")).ToHaveAttributeAsync("aria-disabled", "true");

        await Option("tsl-basic", 0, "Grace").ClickAsync();
        await Option("tsl-basic", 0, "Ada").ClickAsync();
        await Expect(Page.Locator("#tsl-basic .bit-tsl-cnt").First).ToHaveTextAsync("2 of 5 selected");

        await Button("tsl-basic", "Move to Chosen").FocusAsync();
        await Page.Keyboard.PressAsync("Enter");

        await Expect(Text("basic-value")).ToHaveTextAsync("alan,ada,grace");
        await Expect(Options("tsl-basic", 0)).ToHaveTextAsync(["Barbara", "Dennis", "Linus"]);
        await Expect(Options("tsl-basic", 1)).ToHaveTextAsync(["Alan", "Ada", "Grace"]);
        await Expect(Said("tsl-basic")).ToContainTextAsync("2 items moved to Chosen. 3 chosen.");
        await Expect(Text("basic-moves")).ToHaveTextAsync("1");

        // There is nothing left to move with it, and it still has the focus.
        await Expect(Button("tsl-basic", "Move to Chosen")).ToHaveAttributeAsync("aria-disabled", "true");
        await Expect(Button("tsl-basic", "Move to Chosen")).ToBeFocusedAsync();

        await Button("tsl-basic", "Move all to Chosen").ClickAsync();
        await Expect(Options("tsl-basic", 0)).ToHaveTextAsync(["Dennis"]);

        await Button("tsl-basic", "Move all to Available").ClickAsync();
        await Expect(Options("tsl-basic", 0)).ToHaveCountAsync(6);
        await Expect(Text("basic-value")).ToHaveTextAsync("");
    }

    [TestMethod]
    public async Task TheKeyboard_MovesItemsBothWays_WithTheFocusStayingInItsList()
    {
        await OpenAsync(Url);

        // Select all and the list are the stops of the first panel.
        await Page.Locator("#before-basic").FocusAsync();
        await Page.Keyboard.PressAsync("Tab");
        await Expect(Page.Locator("#tsl-basic .bit-tsl-all input").First).ToBeFocusedAsync();
        await Page.Keyboard.PressAsync("Tab");
        await Expect(Option("tsl-basic", 0, "Ada")).ToBeFocusedAsync();

        await Page.Keyboard.PressAsync("Enter");
        await Expect(Text("basic-value")).ToHaveTextAsync("alan,ada");
        await Expect(Option("tsl-basic", 0, "Barbara")).ToBeFocusedAsync();

        // Everything that can move, with Dennis left behind.
        await Page.Keyboard.PressAsync("Control+a");
        await Expect(Page.Locator("#tsl-basic .bit-tsl-cnt").First).ToHaveTextAsync("3 of 4 selected");
        await Page.Keyboard.PressAsync("Enter");
        await Expect(Text("basic-value")).ToHaveTextAsync("alan,ada,barbara,grace,linus");
        await Expect(Options("tsl-basic", 0)).ToHaveTextAsync(["Dennis"]);

        await Option("tsl-basic", 1, "Alan").FocusAsync();
        await Page.Keyboard.PressAsync("Delete");
        await Expect(Text("basic-value")).ToHaveTextAsync("ada,barbara,grace,linus");
        await Expect(Option("tsl-basic", 1, "Ada")).ToBeFocusedAsync();
        await Expect(Said("tsl-basic")).ToContainTextAsync("Alan moved to Available. 4 chosen.");

        await Page.Keyboard.PressAsync("Control+a");
        await Expect(Page.Locator("#tsl-basic .bit-tsl-cnt").Nth(1)).ToHaveTextAsync("4 of 4 selected");
        await Page.Keyboard.PressAsync("Delete");
        await Expect(Options("tsl-basic", 1)).ToHaveCountAsync(0);
        await Expect(List("tsl-basic", 1)).ToBeFocusedAsync();
    }

    [TestMethod]
    public async Task ADoubleClick_MovesTheItem_AndLeavesNothingMarked()
    {
        await OpenAsync(Url);

        await Option("tsl-basic", 0, "Barbara").DblClickAsync();
        await Expect(Text("basic-value")).ToHaveTextAsync("alan,barbara");
        await Expect(Page.Locator("#tsl-basic [aria-selected=true]")).ToHaveCountAsync(0);

        await Option("tsl-basic", 1, "Alan").DblClickAsync();
        await Expect(Text("basic-value")).ToHaveTextAsync("barbara");
        await Expect(Options("tsl-basic", 0)).ToHaveTextAsync(["Ada", "Alan", "Dennis", "Grace", "Linus"]);
    }

    [TestMethod]
    public async Task APageThatIsAskedFirst_CanLeaveTheItemsWhereTheyAre()
    {
        await OpenAsync(Url);

        await Option("tsl-ask", 0, "Ada").FocusAsync();
        await Page.Keyboard.PressAsync("Enter");
        await Expect(Text("ask-value")).ToHaveTextAsync("ada");
        await Expect(Option("tsl-ask", 0, "Alan")).ToBeFocusedAsync();

        await Button("tsl-ask", "Move all to Chosen").ClickAsync();
        await Page.WaitForTimeoutAsync(500);
        await Expect(Text("ask-value")).ToHaveTextAsync("ada");
        await Expect(Options("tsl-ask", 0)).ToHaveCountAsync(5);
    }

    [TestMethod]
    public async Task AnEditForm_ValidatesTheValue_AndIsNotSubmittedByTheButtons()
    {
        await OpenAsync(Url);

        await Text("btn-submit").ClickAsync();
        await Expect(Page.Locator("#tsl-form .bit-tsl-err")).ToHaveTextAsync("Choose a reviewer");
        await Expect(List("tsl-form", 1)).ToHaveAttributeAsync("aria-invalid", "true");

        // Only the list that holds the value is drawn invalid.
        var valid = await List("tsl-form", 0).EvaluateAsync<string>("e => getComputedStyle(e).borderTopColor");
        var invalid = await List("tsl-form", 1).EvaluateAsync<string>("e => getComputedStyle(e).borderTopColor");
        Assert.AreNotEqual(valid, invalid);

        await Option("tsl-form", 0, "Ada").ClickAsync();
        await Button("tsl-form", "Move to Chosen").ClickAsync();
        await Expect(Page.Locator("#tsl-form .bit-tsl-err")).ToHaveCountAsync(0);
        await Expect(Page.Locator("#tsl-form input[type=hidden][name=people]")).ToHaveValueAsync("ada");
        await Expect(Text("form-submitted")).ToHaveTextAsync("0");

        // Nor by the Enter that moves an item.
        await Option("tsl-form", 0, "Alan").FocusAsync();
        await Page.Keyboard.PressAsync("Enter");
        await Expect(Options("tsl-form", 1)).ToHaveTextAsync(["Ada", "Alan"]);
        await Expect(Text("form-submitted")).ToHaveTextAsync("0");

        await Text("btn-submit").ClickAsync();
        await Expect(Text("form-submitted")).ToHaveTextAsync("1");
    }

    [TestMethod]
    public async Task ReadOnlyLists_CanBeReadWithTheKeyboard_AndDisabledOnesAreLeftOut()
    {
        await OpenAsync(Url);

        await Expect(Page.Locator("#tsl-readonly .bit-tsl-btn, #tsl-readonly input")).ToHaveCountAsync(0);

        await Options("tsl-readonly", 1).First.FocusAsync();
        await Page.Keyboard.PressAsync("ArrowDown");
        await Expect(Options("tsl-readonly", 1).Nth(1)).ToBeFocusedAsync();
        await Page.Keyboard.PressAsync("Delete");
        await Page.Keyboard.PressAsync("Enter");
        await NextFramesAsync();
        await Expect(Options("tsl-readonly", 1)).ToHaveTextAsync(["Grace", "Ada"]);

        await Page.Keyboard.PressAsync("Tab");
        Assert.IsFalse(await Page.EvaluateAsync<bool>("() => !!document.activeElement.closest('#tsl-disabled')"), "nothing of a disabled transfer list takes the focus.");
    }

    [TestMethod]
    public async Task TheLists_StandSideBySide_OrOneOverTheOther_WithTheArrowsPointingAlong()
    {
        await OpenAsync(Url);

        var (left, right) = await BoxesAsync("tsl-basic");
        Assert.AreEqual(left.Y, right.Y, 1);
        Assert.AreEqual(left.Width, right.Width, 1);
        Assert.AreEqual(left.Height, right.Height, 1);
        Assert.IsTrue(right.X > left.X + left.Width);
        await AssertArrowsAsync("tsl-basic", 0, 180, 90, 270);

        var (last, first) = await BoxesAsync("tsl-rtl");
        Assert.AreEqual(last.Y, first.Y, 1);
        Assert.IsTrue(last.X > first.X + first.Width);
        await AssertArrowsAsync("tsl-rtl", 180, 0, 270, 90);

        var (top, bottom) = await BoxesAsync("tsl-narrow");
        Assert.AreEqual(top.X, bottom.X, 1);
        Assert.IsTrue(bottom.Y > top.Y + top.Height);
        Assert.AreEqual(8 * 16, top.Height, 1);
        await AssertArrowsAsync("tsl-narrow", 90, 270, 180, 0);

        // In a parent that asks for the width of its content, they still stand side by side.
        (left, right) = await BoxesAsync("tsl-fit");
        Assert.AreEqual(left.Y, right.Y, 1);
    }

    [TestMethod]
    public async Task TheTransferLists_HaveNoAxeViolations()
    {
        await OpenAsync(Url);

        await Option("tsl-basic", 0, "Ada").ClickAsync();
        await Button("tsl-ask", "Move all to Chosen").FocusAsync();
        await Text("btn-submit").ClickAsync();
        await Expect(Page.Locator("#tsl-form .bit-tsl-err")).ToBeVisibleAsync();

        foreach (var id in new[] { "basic", "ask", "form", "readonly", "disabled", "narrow", "rtl" })
        {
            await AssertNoAxeViolationsAsync($"#tsl-{id}");
        }
    }

    [TestMethod]
    public async Task ForcedColors_DrawADisabledTransferListInGrayText()
    {
        if (IsWebKit) Assert.Inconclusive("WebKit does not emulate forced colors.");

        await OpenAsync(Url);
        await Page.EmulateMediaAsync(new() { ForcedColors = ForcedColors.Active });

        await Expect(Page.Locator("#tsl-disabled .bit-tsl-ttl").First).ToHaveCSSAsync("color", await Page.ResolveColorAsync("GrayText"));
        await Expect(Page.Locator("#tsl-basic .bit-tsl-ttl").First).ToHaveCSSAsync("color", await Page.ResolveColorAsync("CanvasText"));
    }

    private async Task<(LocatorBoundingBoxResult Source, LocatorBoundingBoxResult Target)> BoxesAsync(string id)
        => ((await List(id, 0).BoundingBoxAsync())!, (await List(id, 1).BoundingBoxAsync())!);

    // The angles the arrows are turned by: move and move back, then move all and move all back.
    private async Task AssertArrowsAsync(string id, params int[] angles)
    {
        var turned = await Page.EvaluateAsync<int[]>("""
            id => ['itg', 'isg', 'ita', 'isa'].map(name => {
                const transform = getComputedStyle(document.querySelector(`#${id} .bit-tsl-${name}`)).transform;
                if (transform === 'none') return 0;
                const matrix = new DOMMatrix(transform);
                return (Math.round(Math.atan2(matrix.b, matrix.a) * 180 / Math.PI) + 360) % 360;
            })
            """, id);

        CollectionAssert.AreEqual(angles, turned, $"{id}: {string.Join(", ", turned)}");
    }
}
