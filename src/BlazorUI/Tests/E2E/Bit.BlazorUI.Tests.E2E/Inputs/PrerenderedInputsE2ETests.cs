using System.Text.RegularExpressions;

namespace Bit.BlazorUI.Tests.E2E.Inputs;

/// <summary>
/// What is typed into the text inputs of a prerendered page before the app starts, which the first interactive render
/// replaces the elements of (#16201).
/// </summary>
[TestClass]
[E2ERetry]
public class PrerenderedInputsE2ETests : E2ETestBase
{
    [TestMethod]
    public async Task TextField_TakesOverWhatWasTypedWithItsCaretAndFocus()
    {
        var input = Page.Locator("#text input").First;

        await StartAfterAsync(async () =>
        {
            await input.ClickAsync();
            await Page.Keyboard.TypeAsync("me@mailcom");
            for (var i = 0; i < 3; i++) await Page.Keyboard.PressAsync("ArrowLeft");
        });

        await Expect(input).ToBeFocusedAsync();
        await Expect(input).ToHaveValueAsync("me@mailcom");

        // Still being typed in, so it is not committed yet, and the typing goes on where the caret was.
        await Expect(Page.Locator("#text-value")).ToHaveTextAsync("[]");
        await Page.Keyboard.TypeAsync(".");
        await Expect(input).ToHaveValueAsync("me@mail.com");

        await input.BlurAsync();
        await Expect(Page.Locator("#text-value")).ToHaveTextAsync("[me@mail.com]");
        await Expect(Page.Locator("#text-changes")).ToHaveTextAsync("1");
    }

    [TestMethod]
    public async Task TextField_CommitsWhatWasTypedOnBlurWithNothingTypedSince()
    {
        var input = Page.Locator("#text input").First;

        await StartAfterAsync(async () =>
        {
            await input.ClickAsync();
            await Page.Keyboard.TypeAsync("me@mail.com");
        });

        await input.BlurAsync();
        await Expect(Page.Locator("#text-value")).ToHaveTextAsync("[me@mail.com]");
        await Expect(Page.Locator("#text-changes")).ToHaveTextAsync("1");
    }

    [TestMethod]
    public async Task EveryInput_TakesOverWhatWasTypedIntoIt()
    {
        await StartAfterAsync(async () =>
        {
            await Page.Locator("#text input").First.FillAsync("me@mail.com");
            await Page.Locator("#text textarea").FillAsync("one\ntwo");
            await Page.Locator("#text input").Nth(1).FillAsync("123456");
            await Page.Locator("#search input").First.FillAsync("shoes");
            await Page.Locator("#number input").First.FillAsync("1234");
            await Page.Locator("#phone input[type=tel]").FillAsync("5550100");

            for (var i = 0; i < 4; i++) await Page.Locator("#otp .bit-otp-inp").Nth(i).FillAsync($"{i + 1}");

            await Page.Locator("#otp .bit-otp-inp").Nth(3).BlurAsync();
        });

        await Expect(Page.Locator("#text-value")).ToHaveTextAsync("[me@mail.com]");
        await Expect(Page.Locator("#notes-value")).ToHaveTextAsync(new Regex(@"^\[one\s+two\]$"));
        await Expect(Page.Locator("#masked-value")).ToHaveTextAsync("[(123) 456]");
        await Expect(Page.Locator("#search-value")).ToHaveTextAsync("[shoes]");
        await Expect(Page.Locator("#number-value")).ToHaveTextAsync("[1234]");
        await Expect(Page.Locator("#number input").First).ToHaveValueAsync("1,234");
        await Expect(Page.Locator("#phone-value")).ToHaveTextAsync(new Regex("5550100"));
        await Expect(Page.Locator("#otp-value")).ToHaveTextAsync("[1234]");
        await Expect(Page.Locator("#otp-fills")).ToHaveTextAsync("1");

        await AssertNoServerErrorsAsync();
    }

    [TestMethod]
    public async Task OtpInput_SpreadsACodeTypedIntoItsFirstBoxAndGoesOnFromThere()
    {
        await StartAfterAsync(async () =>
        {
            await Page.Locator("#otp .bit-otp-inp").First.ClickAsync();
            await Page.Keyboard.TypeAsync("12");
        });

        await Expect(Page.Locator("#otp-value")).ToHaveTextAsync("[12]");
        await Expect(Page.Locator("#otp .bit-otp-inp").Nth(2)).ToBeFocusedAsync();
        await Page.Keyboard.TypeAsync("34");
        await Expect(Page.Locator("#otp-value")).ToHaveTextAsync("[1234]");
    }

    [TestMethod]
    public async Task ImmediateTextField_ReportsWhatWasTypedOnceDebounced()
    {
        await StartAfterAsync(async () =>
        {
            await Page.Locator("#immediate input").ClickAsync();
            await Page.Keyboard.TypeAsync("abc");
        });

        await Expect(Page.Locator("#immediate-value")).ToHaveTextAsync("[abc]");
        await Expect(Page.Locator("#immediate-changes")).ToHaveTextAsync("1");
    }

    [TestMethod]
    public async Task TwoInputsAlike_EachGetTheirOwnText()
    {
        await StartAfterAsync(async () =>
        {
            await Page.Locator("#twins input").Nth(1).FillAsync("second");
            await Page.Locator("#twins input").Nth(1).BlurAsync();
        });

        await Expect(Page.Locator("#twins-value")).ToHaveTextAsync("[|second]");
    }

    [TestMethod]
    public async Task AValueOfTheApp_StandsOverAnEmptyInputOnly()
    {
        var seeded = Page.Locator("#seeded input").First;
        var late = Page.Locator("#seeded input").Nth(1);

        await StartAfterAsync(async () => await seeded.FillAsync(""));

        await Expect(seeded).ToHaveValueAsync("from the app");
        await Expect(Page.Locator("#seeded-value")).ToHaveTextAsync("[from the app]");
        await Expect(late).ToHaveValueAsync("from storage");

        await StartAfterAsync(async () =>
        {
            await seeded.FillAsync("typed");
            await late.FillAsync("typed too");
            await late.BlurAsync();
        });

        await Expect(Page.Locator("#seeded-value")).ToHaveTextAsync("[typed]");
        await Expect(Page.Locator("#late-value")).ToHaveTextAsync("[typed too]");
    }

    [TestMethod]
    public async Task AutoFocus_LeavesTheFocusWhereTheUserIsTyping()
    {
        var input = Page.Locator("#search input").First;

        await StartAfterAsync(async () =>
        {
            await input.ClickAsync();
            await Page.Keyboard.TypeAsync("sho");
        });

        await Expect(input).ToBeFocusedAsync();
        await Page.Keyboard.TypeAsync("es");
        await Expect(input).ToHaveValueAsync("shoes");
    }

    [TestMethod]
    public async Task Form_ValidatesAndSubmitsWhatWasTyped()
    {
        var input = Page.Locator("#form .bit-tfl-inp");

        await StartAfterAsync(async () =>
        {
            await input.FillAsync("not an address");
            await input.BlurAsync();
        });

        await Expect(Page.Locator("#form .validation-message")).ToHaveTextAsync("Not an email address.");

        await StartAfterAsync(async () =>
        {
            await input.ClickAsync();
            await Page.Keyboard.TypeAsync("me@mail.com");
        });

        await Page.Keyboard.PressAsync("Enter");
        await Expect(Page.Locator("#form-submitted")).ToHaveTextAsync("[me@mail.com]");
    }

    // Opens the page with the start of the app held back - the connection of a circuit, the runtime of WebAssembly -
    // until what the user does with the prerendered page is done.
    private async Task StartAfterAsync(Func<Task> act)
    {
        var start = new TaskCompletionSource();
        var startup = new Regex(@"_blazor/negotiate|/dotnet\.[^/]*js");

        await Page.RouteAsync(startup, async route =>
        {
            await start.Task;
            await route.ContinueAsync();
        });

        var open = OpenAsync("/e2e/prerendered-inputs", waitForLoad: false);

        try
        {
            await Expect(Page.Locator("#status")).ToHaveTextAsync("Loading");
            await Expect(Page.Locator("script[src*='bit.blazorui.ai']")).ToBeAttachedAsync();
            await Page.WaitForFunctionAsync("() => document.readyState !== 'loading'");

            await act();
        }
        finally
        {
            start.SetResult();
        }

        await open;
        await Page.UnrouteAsync(startup);
    }
}
