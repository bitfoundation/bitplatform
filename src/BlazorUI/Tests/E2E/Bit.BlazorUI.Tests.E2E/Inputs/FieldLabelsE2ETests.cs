namespace Bit.BlazorUI.Tests.E2E.Inputs;

/// <summary>
/// Measures the labels of the inputs a form puts side by side (/e2e/field-labels) against BitTextField's: the same
/// height and text size, whatever font draws the text, so the boxes under them start at one height.
/// </summary>
[TestClass]
[E2ERetry]
public class FieldLabelsE2ETests : E2ETestBase
{
    private const string Url = "/e2e/field-labels";

    [TestMethod]
    [DataRow("latin")]
    [DataRow("persian")]
    [DataRow("small")]
    [DataRow("medium")]
    [DataRow("large")]
    [DataRow("large-font")]
    public async Task Labels_AreAsTallAsTheOneOfATextField(string section)
    {
        await OpenAsync(Url);

        var fields = Page.Locator($"#{section} [data-field]");
        await Expect(fields).ToHaveCountAsync(13);

        var labels = await fields.EvaluateAllAsync<string[]>(
            """
            fields => fields.map(f => {
                const label = f.querySelector('label');
                return `${f.dataset.field}: ${label.getBoundingClientRect().height}px, text of ${getComputedStyle(label).fontSize}`;
            })
            """);

        var expected = labels.Single(l => l.StartsWith("TextField: "))["TextField: ".Length..];
        var others = labels.Where(l => l.EndsWith($": {expected}") is false).ToArray();

        Assert.IsEmpty(others, $"BitTextField's label is {expected}, but {string.Join("; ", others)}");
    }

    [TestMethod]
    public async Task Labels_GrowTheirLinesWithALargerFont()
    {
        await OpenAsync(Url);

        var lines = await Page.Locator("#large-font [data-field]").EvaluateAllAsync<string[]>(
            """
            fields => fields.map(f => {
                const style = getComputedStyle(f.querySelector('label'));
                return `${f.dataset.field}: ${style.lineHeight} for ${style.fontSize}`;
            })
            """);

        Assert.HasCount(13, lines);

        var others = lines.Where(l => l.EndsWith(": 35px for 28px") is false).ToArray();

        Assert.IsEmpty(others, string.Join("; ", others));
    }

    [TestMethod]
    public async Task OtpInputLabel_KeepsItsSizeUnderALargerCode()
    {
        await OpenAsync(Url);

        await Expect(Page.Locator("#otp-large-code input").First).ToHaveCSSAsync("font-size", "32px");
        await Expect(Page.Locator("#otp-large-code label")).ToHaveCSSAsync("font-size", "14px");
        await Expect(Page.Locator("#otp-label-size label")).ToHaveCSSAsync("font-size", "18px");
    }
}
