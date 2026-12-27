namespace Bit.BlazorUI.Tests.E2E.Inputs;

/// <summary>
/// What the E2E tests of the Inputs category share.
/// </summary>
internal static class InputsE2EHelpers
{
    // The characters of an element in the order they are drawn in, from left to right.
    private const string DrawnTextScript =
        """
        el => {
            const chars = [];
            const texts = document.createTreeWalker(el, NodeFilter.SHOW_TEXT);
            while (texts.nextNode()) {
                const text = texts.currentNode;
                for (let i = 0; i < text.length; i++) {
                    if (text.data[i].trim() === '') continue;
                    const range = document.createRange();
                    range.setStart(text, i);
                    range.setEnd(text, i + 1);
                    chars.push({ char: text.data[i], left: range.getBoundingClientRect().left });
                }
            }
            return chars.sort((a, b) => a.left - b.left).map(c => c.char).join('');
        }
        """;

    // How far the text of an element ends from the right end of the room inside it.
    private const string RightGapScript =
        """
        el => {
            const range = document.createRange();
            range.selectNodeContents(document.createTreeWalker(el, NodeFilter.SHOW_TEXT, n => n.data.trim() ? 1 : 2).nextNode());
            const style = getComputedStyle(el);
            const end = el.getBoundingClientRect().right - parseFloat(style.paddingRight) - parseFloat(style.borderRightWidth);
            return end - range.getBoundingClientRect().right;
        }
        """;

    /// <summary>
    /// The affixes of the fields <c>{id}-affix-rtl</c> and <c>{id}-affix-ltr</c> keep the punctuation at their ends where
    /// their own text puts it, each in a field of the other direction (#15963). In the right-to-left <c>{id}-affix-mix</c>,
    /// a suffix with letters of both directions reads in the direction of the field, and a prefix wider than its text keeps
    /// the text at the start of the field.
    /// </summary>
    public static async Task ExpectAffixesInTheirOwnDirectionAsync(IPage page, string id, string cssPrefix)
    {
        await ExpectDrawnAsync($"#{id}-affix-rtl .bit-{cssPrefix}-pre", "https://");
        // No letter in it: a dial code or a sign reads left to right too.
        await ExpectDrawnAsync($"#{id}-affix-rtl .bit-{cssPrefix}-suf", "+98");

        await ExpectDrawnAsync($"#{id}-affix-ltr .bit-{cssPrefix}-pre", ":ناموت");
        await ExpectDrawnAsync($"#{id}-affix-ltr .bit-{cssPrefix}-suf", ".ناموت");

        await ExpectDrawnAsync($"#{id}-affix-mix .bit-{cssPrefix}-suf", "یقابGB");
        await ExpectDrawnAsync($"#{id}-affix-mix .bit-{cssPrefix}-pre", "https://");
        var prefix = page.Locator($"#{id}-affix-mix .bit-{cssPrefix}-pre");
        Assert.IsGreaterThan(150, (await prefix.BoundingBoxAsync())!.Width, "The prefix is wider than its text.");
        Assert.AreEqual(0, await prefix.EvaluateAsync<double>(RightGapScript), 1.5, "The text of the prefix is at its start.");
        // The type an app gives the affix reaches its text.
        await Assertions.Expect(prefix.Locator($".bit-{cssPrefix}-afx")).ToHaveCSSAsync("font-size", "20px");

        async Task ExpectDrawnAsync(string selector, string expected)
        {
            Assert.AreEqual(expected, await page.Locator(selector).EvaluateAsync<string>(DrawnTextScript), $"{selector}, from left to right.");
        }
    }
}
