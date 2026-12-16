namespace Bit.BlazorUI.Tests.E2E.Extras;

/// <summary>
/// BitCommandPaletteShortcutHint at /e2e/command-palette-parts: the key caps of a shortcut - chords, sequences and named
/// keys, the macOS symbols, the "then" of the strings in force - with their name in words for screen readers, laid out
/// left to right in every direction and styled by the stylesheet; where a palette shows them (on its rows, on its trigger,
/// for the first keys of a sequence) and where it does not (a phone's width, ShowShortcuts off, a command with none).
/// </summary>
[TestClass]
[E2ERetry]
public class BitCommandPaletteShortcutHintE2ETests : BitCommandPaletteE2ETestBase
{
    private const string PartsRoute = "/e2e/command-palette-parts";

    // A Mac, as the palette's script detects one.
    private const string Mac =
        """
        Object.defineProperty(Navigator.prototype, 'userAgentData', { get: () => undefined, configurable: true });
        Object.defineProperty(Navigator.prototype, 'platform', { get: () => 'MacIntel', configurable: true });
        """;

    private static ILocator Hint(ILocator scope) => scope.Locator("[data-bit-cpl='shortcut']");

    private static ILocator Caps(ILocator scope) => scope.Locator("[data-bit-cpl='shortcut'] kbd.bit-cpl-kbd");

    private static ILocator Words(ILocator scope) => scope.Locator("[data-bit-cpl='shortcut'] > .bit-cpl-vhd");

    private ILocator Fixture(string id) => Page.Locator($"#{id}");

    // ---------- on its own ----------

    [TestMethod]
    public async Task OnItsOwn_EveryKeyIsACap_InOrder_AndTheShortcutIsNamedInWords()
    {
        await OpenPageAsync(PartsRoute);

        var cases = new (string Id, string[] Caps, string Words)[]
        {
            ("sh-chord", ["Ctrl", "Shift", "C"], "Ctrl+Shift+C"),
            ("sh-mac", ["⌘", "⇧", "C"], "⌘⇧C"),
            ("sh-sequence", ["G", "S"], "G then S"),
            ("sh-strings", ["G", "S"], "G dann S"),
            ("sh-named", ["Alt", "Enter"], "Alt+Enter"),
            ("sh-named-mac", ["⌥", "↩"], "⌥↩"),
            ("sh-arrow", ["Ctrl", "↑"], "Ctrl+↑"),
            ("sh-class", ["F2"], "F2"),
        };

        foreach (var (id, caps, words) in cases)
        {
            var scope = Fixture(id);
            await Expect(Caps(scope)).ToHaveTextAsync(caps);
            await Expect(Words(scope)).ToHaveTextAsync(words);
            await Expect(Hint(scope)).ToHaveAttributeAsync("dir", "ltr");

            // The caps are for the eye; what is read is the words.
            await Expect(scope.Locator(".bit-cpl-shortcut-keys")).ToHaveAttributeAsync("aria-hidden", "true");
            var box = await Words(scope).BoundingBoxAsync();
            Assert.IsTrue(box is null || (box.Width <= 1 && box.Height <= 1), $"{id}: the words are visible");
        }

        // A sequence shows its "then" between its chords, in the words of the strings in force.
        await Expect(Fixture("sh-sequence").Locator(".bit-cpl-shortcut-then")).ToHaveTextAsync("then");
        await Expect(Fixture("sh-strings").Locator(".bit-cpl-shortcut-then")).ToHaveTextAsync("dann");
        await Expect(Fixture("sh-chord").Locator(".bit-cpl-shortcut-then")).ToHaveCountAsync(0);

        // The caps' own text is spaced, so a copy of it reads "Ctrl Shift C" rather than "CtrlShiftC".
        Assert.AreEqual("Ctrl Shift C", (await Fixture("sh-chord").Locator(".bit-cpl-shortcut-keys").EvaluateAsync<string>("e => e.textContent"))!.Trim());

        // No shortcut, no hint.
        await Expect(Hint(Fixture("sh-null"))).ToHaveCountAsync(0);
        await Expect(Fixture("sh-null")).ToHaveTextAsync("");

        // Its Class and Style land on its root.
        await Expect(Hint(Fixture("sh-class"))).ToHaveClassAsync(HasClass("sh-custom"));
        await Expect(Hint(Fixture("sh-class"))).ToHaveClassAsync(HasClass("bit-cpl-shortcut"));
        await Expect(Hint(Fixture("sh-class"))).ToHaveCSSAsync("color", "rgb(1, 2, 3)");
    }

    [TestMethod]
    public async Task OnItsOwn_TheCapsAreDrawnByTheStylesheet_LeftToRight_EvenInRightToLeftText()
    {
        await OpenPageAsync(PartsRoute);

        var caps = Caps(Fixture("sh-chord"));
        await Expect(caps).ToHaveCountAsync(3);
        var cap = caps.First;

        // The hint sits in a line of text; its caps and their row are items of the flex boxes around them, so their
        // inline-flex computes to flex.
        await Expect(Hint(Fixture("sh-chord"))).ToHaveCSSAsync("display", "inline-flex");
        await Expect(Fixture("sh-chord").Locator(".bit-cpl-shortcut-keys")).ToHaveCSSAsync("display", "flex");
        await Expect(Fixture("sh-chord").Locator(".bit-cpl-shortcut-keys")).ToHaveCSSAsync("column-gap", "3px");
        await Expect(cap).ToHaveCSSAsync("display", "flex");
        await Expect(cap).ToHaveCSSAsync("border-bottom-width", "2px");
        Assert.AreNotEqual("0px", await cap.EvaluateAsync<string>("e => getComputedStyle(e).borderTopLeftRadius"));
        Assert.AreNotEqual("rgba(0, 0, 0, 0)", await cap.EvaluateAsync<string>("e => getComputedStyle(e).backgroundColor"));

        // One line, left to right, 3px apart: the spaces between the caps take no room.
        await AssertLeftToRightAsync(Fixture("sh-chord"), 3);

        // In a right-to-left list the caps still read as on the keys: Ctrl, then K.
        await Expect(Fixture("sh-rtl")).ToHaveCSSAsync("direction", "rtl");
        await Expect(Hint(Fixture("sh-rtl"))).ToHaveCSSAsync("direction", "ltr");
        await Expect(Caps(Fixture("sh-rtl"))).ToHaveTextAsync(["Ctrl", "K"]);
        await AssertLeftToRightAsync(Fixture("sh-rtl"), 3);
    }

    // ---------- in the palette ----------

    [TestMethod]
    public async Task OnTheRows_EachCommandShowsItsShortcut_AndOneWithoutAShortcutShowsNone()
    {
        await OpenPageAsync(PartsRoute);
        await OpenPaletteAsync();
        await Expect(Items.First).ToBeVisibleAsync();

        await Expect(Caps(Item("open-settings"))).ToHaveTextAsync(["Ctrl", "Shift", "S"]);
        await Expect(Caps(Item("rename"))).ToHaveTextAsync(["F2"]);
        await Expect(Caps(Item("wrap"))).ToHaveTextAsync(["Alt", "Z"]);
        await Expect(Caps(Item("line-up"))).ToHaveTextAsync(["Alt", "↑"]);
        await Expect(Caps(Item("go-settings"))).ToHaveTextAsync(["G", "S"]);
        await Expect(Item("go-settings").Locator(".bit-cpl-shortcut-then")).ToHaveTextAsync("then");
        await Expect(Hint(Item("plain"))).ToHaveCountAsync(0);

        // Shown at the end of the row, and said in words as part of it.
        await Expect(Hint(Item("wrap"))).ToBeVisibleAsync();
        await Expect(Item("wrap").Locator(".bit-cpl-item-trailing [data-bit-cpl='shortcut']")).ToHaveCountAsync(1);
        await Expect(Words(Item("wrap"))).ToHaveTextAsync("Alt+Z");
        await Expect(Words(Item("go-settings"))).ToHaveTextAsync("G then S");
        var title = await Label("wrap").BoundingBoxAsync();
        var hint = await Hint(Item("wrap")).BoundingBoxAsync();
        Assert.IsTrue(hint!.X > title!.X + title.Width, "the shortcut is not after the title");

        // The hints follow the query: the rows a search leaves keep theirs.
        await TypeAsync("rename");
        await ExpectFirstItemAsync("rename");
        await Expect(Caps(Item("rename"))).ToHaveTextAsync(["F2"]);
    }

    [TestMethod]
    public async Task OnTheRows_AtAPhonesWidth_TheShortcutsAreHidden_AndComeBackOnAWideScreen()
    {
        await OpenPageAsync(PartsRoute);
        await OpenPaletteAsync();
        await Expect(Hint(Item("wrap"))).ToBeVisibleAsync();

        // A phone has no keyboard to press them with, and no room for them.
        await Page.SetViewportSizeAsync(390, 844);
        await Expect(Hint(Item("wrap"))).ToBeHiddenAsync();
        await Expect(Hint(Item("open-settings"))).ToHaveCSSAsync("display", "none");
        await Expect(Item("wrap")).ToBeVisibleAsync();

        await Page.SetViewportSizeAsync(1280, 900);
        await Expect(Hint(Item("wrap"))).ToBeVisibleAsync();
        // An item of the row's trailing flex box, so its inline-flex computes to flex.
        await Expect(Hint(Item("open-settings"))).ToHaveCSSAsync("display", "flex");
    }

    [TestMethod]
    public async Task ShowShortcutsOff_ThePaletteListsItsCommandsWithoutTheirShortcuts()
    {
        await OpenPageAsync(PartsRoute);

        var plain = Page.Locator("#cpl-plain");
        await Expect(plain.Locator("[data-bit-cpl='item']")).ToHaveCountAsync(2);
        await Expect(Hint(plain)).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task OnAMac_TheRowsAndTheTriggerShowTheMacSymbols()
    {
        // Elsewhere first: the names of the keys.
        await OpenPageAsync(PartsRoute);
        await Expect(Caps(Page.Locator("#cpl-trigger"))).ToHaveTextAsync(["Ctrl", "K"]);

        await Page.AddInitScriptAsync(Mac);
        await ReloadPageAsync();
        Assert.AreEqual("MacIntel", await Page.EvaluateAsync<string>("() => navigator.platform"));

        await Expect(Caps(Page.Locator("#cpl-trigger"))).ToHaveTextAsync(["⌘", "K"]);

        // On a Mac the palette opens with ⌘K, and every row speaks the Mac's keys.
        await Page.Keyboard.PressAsync("Meta+k");
        await ExpectOpenAsync();
        await Expect(Caps(Item("open-settings"))).ToHaveTextAsync(["⌘", "⇧", "S"]);
        await Expect(Words(Item("open-settings"))).ToHaveTextAsync("⌘⇧S");
        await Expect(Caps(Item("line-up"))).ToHaveTextAsync(["⌥", "↑"]);
        await Expect(Caps(Item("rename"))).ToHaveTextAsync(["F2"]);
        await Expect(Caps(Item("go-settings"))).ToHaveTextAsync(["G", "S"]);
    }

    [TestMethod]
    public async Task OnTheRowsOfARightToLeftPage_TheCapsStillReadLeftToRight()
    {
        await OpenPageAsync(PartsRoute);
        await Page.EvaluateAsync("() => document.documentElement.setAttribute('dir', 'rtl')");
        await OpenPaletteAsync();

        var row = Item("open-settings");
        await Expect(row).ToHaveCSSAsync("direction", "rtl");
        await Expect(Hint(row)).ToHaveCSSAsync("direction", "ltr");
        await Expect(Caps(row)).ToHaveTextAsync(["Ctrl", "Shift", "S"]);
        await AssertLeftToRightAsync(row, 3);

        // At the row's end, which right to left is its left side.
        var title = await Label("open-settings").BoundingBoxAsync();
        var hint = await Hint(row).BoundingBoxAsync();
        Assert.IsTrue(hint!.X + hint.Width < title!.X, "right to left, the shortcut is not on the left of the title");
    }

    [TestMethod]
    public async Task AfterTheFirstKeyOfASequence_TheKeyPressedIsShownAsACap_UntilTheSequenceEnds()
    {
        await OpenPageAsync();
        var sequence = Page.Locator("[data-bit-cpl='sequence']");
        await Expect(Hint(sequence)).ToHaveCountAsync(0);

        await Page.Keyboard.PressAsync("g");
        await Expect(sequence).ToHaveAttributeAsync("data-pending", "true");
        await Expect(Caps(sequence)).ToHaveTextAsync(["G"]);
        await Expect(Words(sequence)).ToHaveTextAsync("G");
        await Expect(Hint(sequence)).ToBeVisibleAsync();

        // Timed out, the cap goes with it.
        await Expect(Hint(sequence)).ToHaveCountAsync(0, new() { Timeout = 5_000 });
    }

    [TestMethod]
    public async Task Axe_TheShortcutHints_AndARowWithOne_HaveNoWcagAOrAAViolation()
    {
        await OpenPageAsync(PartsRoute);

        await AssertNoAxeViolationsAsync("#hint");

        await OpenPaletteAsync();
        await TypeAsync("wrap");
        await ExpectFirstItemAsync("wrap");
        await Expect(Caps(Item("wrap"))).ToHaveTextAsync(["Alt", "Z"]);
        await AssertNoAxeViolationsAsync("dialog[data-bit-cpl='dialog']");
    }

    private ILocator Label(string id) => Item(id).Locator("[data-bit-cpl='label']");

    /// <summary>The caps of the hint in <paramref name="scope"/> sit on one line, each to the right of the one before, <paramref name="gap"/> px apart.</summary>
    private static async Task AssertLeftToRightAsync(ILocator scope, double gap)
    {
        var boxes = await scope.EvaluateAsync<double[][]>(
            "e => [...e.querySelectorAll('[data-bit-cpl=\"shortcut\"] kbd')].map(k => { const r = k.getBoundingClientRect(); return [r.left, r.right, r.top]; })");

        for (var i = 1; i < boxes.Length; i++)
        {
            AssertInRange(boxes[i][0] - boxes[i - 1][1], gap - 0.5, gap + 0.5, $"the space between cap {i} and cap {i + 1}");
            AssertInRange(boxes[i][2] - boxes[i - 1][2], -0.5, 0.5, $"the line of cap {i + 1}");
        }
    }
}
