namespace Bit.BlazorUI.Tests.E2E.Inputs;

/// <summary>
/// The message of the inputs that write what is wrong with their value under a part of their own (<c>/e2e/input-errors</c>): where
/// it is laid out, that it names the same text for a screen reader, and that a form's messages take its place.
/// </summary>
[TestClass]
[E2ERetry]
public class InputErrorsE2ETests : E2ETestBase
{
    private const string Red = "rgb(1, 2, 3)";

    // The message of each input, and the part it stands under.
    private static readonly (string Message, string Under)[] Inputs =
    [
        ("#ie-calendar .bit-cal-erm", "#ie-calendar .bit-cal-cnt"),
        ("#ie-time .bit-ctp-erm", "#ie-time .bit-ctp-inp"),
        ("#ie-dial .bit-ctp-erm", "#ie-dial .bit-ctp-cac"),
        ("#ie-upload .bit-upl-erm", "#ie-upload .bit-upl-lbl"),
        ("#ie-code .bit-otp-erm", "#ie-code .bit-otp-inp"),
        ("#ie-tags .bit-tgi-erm", "#ie-tags .bit-tgi-inp"),
        ("#ie-document .bit-bke-erm", "#ie-document .bit-bke-doc"),
        ("#ie-script .bit-cde-erm", "#ie-script .bit-cde-bdy"),
        ("#ie-markdown .bit-mde-erm", "#ie-markdown .bit-mde-bdy")
    ];

    private async Task<LocatorBoundingBoxResult> BoxAsync(string selector) => (await Page.Locator(selector).First.BoundingBoxAsync())!;

    // The text a message holds is the description of some element of the page.
    private Task<bool> DescribesAsync(string selector) => Page.Locator(selector).EvaluateAsync<bool>(
        "message => [...document.querySelectorAll('[aria-describedby]')].some(e => e.getAttribute('aria-describedby').split(' ').includes(message.id))");

    [TestMethod]
    public async Task ALongMessage_StandsUnderItsPart_WithoutWideningIt()
    {
        await OpenAsync("/e2e/input-errors");

        var before = new List<float>();
        foreach (var (message, under) in Inputs)
        {
            await Expect(Page.Locator(message)).ToHaveCountAsync(0);
            before.Add((await BoxAsync(under)).Width);
        }

        await Page.Locator("#ie-refuse").ClickAsync();

        for (var i = 0; i < Inputs.Length; i++)
        {
            var (message, under) = Inputs[i];
            await Expect(Page.Locator(message)).ToHaveTextAsync(new System.Text.RegularExpressions.Regex("The server refused this"));

            var line = await BoxAsync(message);
            var part = await BoxAsync(under);

            Assert.IsGreaterThanOrEqualTo(part.Y + part.Height - 1, line.Y, $"{message} is not under {under}.");
            Assert.AreEqual(before[i], part.Width, 1, $"{message} widens {under}.");
            Assert.IsTrue(await DescribesAsync(message), $"{message} describes nothing.");
        }

        // A calendar is as wide as its pickers, and so is what is written under them.
        Assert.AreEqual((await BoxAsync("#ie-calendar .bit-cal-cnt")).Width, (await BoxAsync("#ie-calendar .bit-cal-erm")).Width, 1);

        // Of the calendar its message alone: the names of its days write "01 December" over a cell that shows "1", which is
        // not about the message.
        foreach (var part in new[] { "#ie-calendar .bit-cal-erm", "#ie-time", "#ie-dial", "#ie-upload", "#ie-code", "#ie-tags", "#ie-document", "#ie-script", "#ie-markdown" })
        {
            await AssertNoAxeViolationsAsync(part);
        }

        await Page.Locator("#ie-accept").ClickAsync();
        foreach (var (message, _) in Inputs) await Expect(Page.Locator(message)).ToHaveCountAsync(0);
        await Expect(Page.Locator("[aria-invalid=true]")).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task TheMessagesOfAForm_TakeThePlace_AndGoAsTheFieldIsFilled()
    {
        await OpenAsync("/e2e/input-errors");

        await Page.Locator("#ie-submit").ClickAsync();
        foreach (var (message, _) in Inputs) await Expect(Page.Locator(message)).ToHaveTextAsync("This is missing.");

        // A submit is not read out field by field.
        await Expect(Page.Locator("[role=status]").Filter(new() { HasText = "This is missing." })).ToHaveCountAsync(0);

        await Page.Locator("#ie-script textarea").FillAsync("let x = 1;");
        await Expect(Page.Locator("#ie-script .bit-cde-erm")).ToHaveCountAsync(0);

        await Page.Locator("#ie-markdown .bit-mde-txa").FillAsync("Hello");
        await Expect(Page.Locator("#ie-markdown .bit-mde-erm")).ToHaveCountAsync(0);

        await Page.Locator("#ie-document .bit-bke-txt").First.ClickAsync();
        await Page.Keyboard.TypeAsync("Hello");
        await Expect(Page.Locator("#ie-document .bit-bke-erm")).ToHaveCountAsync(0);
        await Expect(Page.Locator("#ie-document [aria-invalid]")).ToHaveCountAsync(0);

        // What was typed as the frame changed its look is all there.
        await Expect(Page.Locator("#ie-document .bit-bke-txt").First).ToHaveTextAsync("Hello");
    }

    [TestMethod]
    public async Task TheInvalidColor_PaintsTheFrame_AndTheMessage()
    {
        await OpenAsync("/e2e/input-errors");
        await Page.Locator("#ie-refuse").ClickAsync();

        await Expect(Page.Locator("#ie-calendar .bit-cal-cnt")).ToHaveCSSAsync("outline-color", Red);
        await Expect(Page.Locator("#ie-script .bit-cde-bdy")).ToHaveCSSAsync("border-top-color", Red);
        await Expect(Page.Locator("#ie-document .bit-bke-doc")).ToHaveCSSAsync("border-top-color", Red);

        foreach (var message in new[] { "#ie-calendar .bit-cal-erm", "#ie-script .bit-cde-erm", "#ie-document .bit-bke-erm" })
        {
            await Expect(Page.Locator(message)).ToHaveCSSAsync("color", Red);
        }
    }
}
