using System.Text.RegularExpressions;

namespace Bit.BlazorUI.Tests.E2E.Inputs;

/// <summary>
/// What a plain HTML form posts for the inputs with no native control of their own (<c>/e2e/form-fields</c>): a list box, a
/// calendar and a block editor each post their value under their Name, as the browser gathers it (FormData).
/// </summary>
[TestClass]
[E2ERetry]
public class FormFieldsE2ETests : E2ETestBase
{
    private async Task ExpectFieldsAsync(string name, params string[] values) =>
        await Page.WaitForFunctionAsync(
            "({ name, values }) => JSON.stringify(new FormData(document.getElementById('form')).getAll(name)) === JSON.stringify(values)",
            new { name, values });

    [TestMethod]
    public async Task AListBox_PostsWhatIsSelected()
    {
        await OpenAsync("/e2e/form-fields");

        await ExpectFieldsAsync("one");
        await ExpectFieldsAsync("many");
        await ExpectFieldsAsync("off");

        await Page.Locator("#ff-one [role=option]").Nth(1).ClickAsync();
        await ExpectFieldsAsync("one", "2.5");

        await Page.Locator("#ff-many [role=option]").Nth(2).ClickAsync();
        await Page.Locator("#ff-many [role=option]").Nth(0).ClickAsync();
        await ExpectFieldsAsync("many", "3.5", "1.5");

        await Page.Locator("#ff-many [role=option]").Nth(2).ClickAsync();
        await ExpectFieldsAsync("many", "1.5");
    }

    [TestMethod]
    public async Task ACalendar_PostsTheWholeDate()
    {
        await OpenAsync("/e2e/form-fields");

        await ExpectFieldsAsync("day", "");

        await Page.Locator("#ff-day .bit-cal-dbt").Filter(new() { HasTextRegex = new Regex("^\\s*15\\s*$") }).First.ClickAsync();

        await Page.WaitForFunctionAsync("() => /^2026-12-15T\\d\\d:\\d\\d:\\d\\d[.\\d]*\\+00:00$/.test(new FormData(document.getElementById('form')).get('day'))");
    }

    [TestMethod]
    public async Task ABlockEditor_PostsItsDocument_WithWhatIsTyped()
    {
        await OpenAsync("/e2e/form-fields");

        await Page.Locator("#ff-doc .bit-bke-txt").First.ClickAsync();
        await Page.Keyboard.TypeAsync("Hello");

        await Page.WaitForFunctionAsync(
            """
            () => {
                const json = new FormData(document.getElementById('form')).get('doc');
                return !!json && JSON.parse(json).blocks[0].text === 'Hello';
            }
            """);
    }
}
