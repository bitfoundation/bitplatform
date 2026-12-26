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

    /// <summary>
    /// The affixes of the fields <c>{id}-affix-rtl</c> and <c>{id}-affix-ltr</c> keep the punctuation at their ends where
    /// their own text puts it, each in a field of the other direction (#15963).
    /// </summary>
    public static async Task ExpectAffixesInTheirOwnDirectionAsync(IPage page, string id, string cssPrefix)
    {
        await ExpectDrawnAsync($"#{id}-affix-rtl .bit-{cssPrefix}-pre", "https://");
        // No letter in it: a dial code or a sign reads left to right too.
        await ExpectDrawnAsync($"#{id}-affix-rtl .bit-{cssPrefix}-suf", "+98");

        await ExpectDrawnAsync($"#{id}-affix-ltr .bit-{cssPrefix}-pre", ":ناموت");
        await ExpectDrawnAsync($"#{id}-affix-ltr .bit-{cssPrefix}-suf", ".ناموت");

        async Task ExpectDrawnAsync(string selector, string expected)
        {
            Assert.AreEqual(expected, await page.Locator(selector).EvaluateAsync<string>(DrawnTextScript), $"{selector}, from left to right.");
        }
    }
}
