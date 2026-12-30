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
    public async Task OtpInput_LeavesTheFocusWhereTheUserIsTypingAsItSpreadsItsCode()
    {
        var input = Page.Locator("#text input").First;

        await StartAfterAsync(async () =>
        {
            await Page.Locator("#otp .bit-otp-inp").First.ClickAsync();
            await Page.Keyboard.TypeAsync("1234");
            await input.ClickAsync();
            await Page.Keyboard.TypeAsync("me@");
        });

        await Expect(Page.Locator("#otp-value")).ToHaveTextAsync("[1234]");
        await Expect(input).ToBeFocusedAsync();
        await Page.Keyboard.TypeAsync("mail.com");
        await Expect(input).ToHaveValueAsync("me@mail.com");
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
    public async Task ATextNobodyTyped_IsNotHandedOver()
    {
        // Its Windows line endings read otherwise in the element than in its markup.
        await StartAfterAsync(async () => await Page.Locator("#seeded textarea").ClickAsync());

        await Page.Locator("#btn-submit").FocusAsync();
        await Page.WaitForTimeoutAsync(500);
        await Expect(Page.Locator("#lines-changes")).ToHaveTextAsync("0");
    }

    [TestMethod]
    public async Task ATextTheBrowserPutBack_IsNotHandedOver()
    {
        var seeded = Page.Locator("#seeded input").First;

        await OpenAsync("/e2e/prerendered-inputs");
        await seeded.FillAsync("abandoned");
        await seeded.BlurAsync();
        await OpenAsync("/e2e/text-field");

        await StartAfterAsync(async () =>
        {
            // Firefox puts nothing back into a page served with no-store, as this one is; Chromium does it once loaded.
            if (IsFirefox is false) await Expect(seeded).ToHaveValueAsync("abandoned");

            await Page.Locator("#text input").First.FillAsync("me@mail.com");
            await Page.Locator("#text input").First.BlurAsync();
        }, () => OpenPreviousAsync());

        await Expect(Page.Locator("#text-value")).ToHaveTextAsync("[me@mail.com]");
        await Expect(seeded).ToHaveValueAsync("from the app");
        await Expect(Page.Locator("#seeded-value")).ToHaveTextAsync("[from the app]");
    }

    [TestMethod]
    public async Task TheCaret_StaysWhereItWasPlacedInATextNotTypedIn()
    {
        var price = Page.Locator("#number input").Nth(1);

        await StartAfterAsync(async () =>
        {
            await price.ClickAsync();
            await Page.Keyboard.PressAsync("End");
        });

        await Expect(price).ToBeFocusedAsync();
        await Page.Keyboard.TypeAsync("5");
        await Expect(price).ToHaveValueAsync("12345");
    }

    [TestMethod]
    public async Task ATextWithNoInputLeft_IsNotPutIntoOneShownLater()
    {
        await StartAfterAsync(async () => await Page.Locator("#rows input").Nth(1).FillAsync("abc"));

        await Page.Locator("#btn-add-row").ClickAsync();
        await Expect(Page.Locator("#rows input")).ToHaveCountAsync(2);
        await Page.WaitForTimeoutAsync(500);
        await Expect(Page.Locator("#rows-value")).ToHaveTextAsync("[|]");
        await Expect(Page.Locator("#rows input").Nth(1)).ToHaveValueAsync("");
    }

    [TestMethod]
    public async Task ATextWithNoInputLeft_IsForgottenOnceThePageIsLeft()
    {
        await StartAfterAsync(async () => await Page.Locator("#rows input").Nth(1).FillAsync("abc"));

        // Nothing is pressed on the way, and the page in between has no text input of its own.
        await Page.EvaluateAsync("() => Blazor.navigateTo('/e2e/separator')");
        await Expect(Page.Locator("#rows")).ToHaveCountAsync(0);
        await Expect(Page.Locator("#status")).ToHaveTextAsync("Ready");
        await Expect(Page.Locator("input, textarea")).ToHaveCountAsync(0);

        await Page.EvaluateAsync("() => Blazor.navigateTo('/e2e/prerendered-inputs#rows')");
        await Expect(Page.Locator("#rows input")).ToHaveCountAsync(2);
        await Expect(Page.Locator("#status")).ToHaveTextAsync("Ready");
        await Page.WaitForTimeoutAsync(500);
        await Expect(Page.Locator("#rows-value")).ToHaveTextAsync("[|]");
        await Expect(Page.Locator("#rows input").Nth(1)).ToHaveValueAsync("");
    }

    [TestMethod]
    public async Task InputsWithAnId_GetTheirOwnTextHoweverManyThereAre()
    {
        await StartAfterAsync(async () => await Page.Locator("#named-second input").FillAsync("second"));

        await Expect(Page.Locator("#named-new input")).ToHaveValueAsync("");
        await Page.Locator("#named-second input").BlurAsync();
        await Expect(Page.Locator("#named-value")).ToHaveTextAsync("[|second]");
    }

    [TestMethod]
    public async Task AnInputNotEditableYet_GetsItsTextOnceItIs()
    {
        await StartAfterAsync(async () =>
        {
            await Page.Locator("#loading input").First.FillAsync("one");
            await Page.Locator("#loading input").Nth(1).FillAsync("two");
            await Page.Locator("#loading input").Nth(1).BlurAsync();
        });

        await Expect(Page.Locator("#disabled-value")).ToHaveTextAsync("[one]");
        await Expect(Page.Locator("#readonly-value")).ToHaveTextAsync("[two]");
    }

    [TestMethod]
    public async Task AnInputAlikeArrivingAfterTheTyping_DoesNotLoseTheText()
    {
        await StartAfterAsync(async () =>
        {
            await Page.Locator(".no-section input").FillAsync("abc");
            await Page.Locator(".no-section input").BlurAsync();
            await Page.EvaluateAsync("() => document.body.append(document.querySelector('.no-section input').cloneNode())");
        });

        await Expect(Page.Locator(".no-section-value")).ToHaveTextAsync("[abc]");
    }

    [TestMethod]
    public async Task AnotherInputUsedWhileTheHandOverIsOnItsWay_DoesNotLoseTheText()
    {
        await StartAfterAsync(async () =>
        {
            await Page.Locator("#text input").First.FillAsync("me@mail.com");
            await Page.Locator("#text input").First.BlurAsync();
            await BeforeTheHandOverAsync("""
                root => {
                    if (window.used) return;
                    window.used = document.createElement('input');
                    used.setAttribute('data-bit-prerendered', '');
                    document.body.append(used);
                    used.focus();
                }
                """);
        });

        await Expect(Page.Locator("#text-value")).ToHaveTextAsync("[me@mail.com]");
    }

    [TestMethod]
    public async Task ATextTypedAgainWhileTheHandOverIsOnItsWay_Stands()
    {
        var phone = Page.Locator("#phone input[type=tel]");

        await StartAfterAsync(async () =>
        {
            await phone.FillAsync("555");
            await phone.BlurAsync();
            await BeforeTheHandOverAsync("""
                root => {
                    const input = root.querySelector('input[type=tel]');
                    if (!input) return;
                    input.value = '5550100';
                    input.dispatchEvent(new Event('input', { bubbles: true }));
                    input.dispatchEvent(new Event('change', { bubbles: true }));
                }
                """);
        });

        await Page.WaitForTimeoutAsync(500);
        await Expect(phone).ToHaveValueAsync("5550100");
        await Expect(Page.Locator("#phone-value")).ToHaveTextAsync(new Regex("5550100"));
    }

    [TestMethod]
    public async Task TheScriptsLoadedTwice_StillHandOver()
    {
        await StartAfterAsync(async () =>
        {
            await Page.Locator("#text input").First.FillAsync("me@mail.com");
            await Page.Locator("#text input").First.BlurAsync();
            await Page.AddScriptTagAsync(new() { Url = "/_content/Bit.BlazorUI/scripts/bit.blazorui.js?again" });
        });

        await Expect(Page.Locator("#text-value")).ToHaveTextAsync("[me@mail.com]");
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

        await input.BlurAsync();
        await Page.WaitForTimeoutAsync(500);
        await Expect(Page.Locator("#form-changes")).ToHaveTextAsync("1");
    }

    // Runs a script on the root of each component right before what was typed into it is handed over, the way something
    // the user does in that time - a round trip on Blazor Server - gets there first.
    private Task BeforeTheHandOverAsync(string script) => Page.EvaluateAsync($$"""
        () => {
            const takeOver = BitBlazorUI.Utils.takeOverPrerendered;
            BitBlazorUI.Utils.takeOverPrerendered = root => {
                ({{script}})(root);
                return takeOver(root);
            };
        }
        """);

    // Opens the page with the start of the app held back - the connection of a circuit, the runtime of WebAssembly -
    // until what the user does with the prerendered page is done.
    private async Task StartAfterAsync(Func<Task> act, Func<Task>? navigate = null)
    {
        var start = new TaskCompletionSource();
        var startup = new Regex(@"_blazor/negotiate|/dotnet\.[^/]*js");

        await Page.RouteAsync(startup, async route =>
        {
            await start.Task;
            await route.ContinueAsync();
        });

        var open = navigate?.Invoke() ?? OpenAsync("/e2e/prerendered-inputs", waitForLoad: false);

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
