using Bit.Butil.Tests.E2E.Infrastructure;
using Microsoft.Playwright;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Butil.Tests.E2E;

/// <summary>Passkeys against DevTools' virtual authenticator, which answers without a prompt.</summary>
[TestClass]
public class WebAuthnTests : ButilPageTest
{
    [TestMethod]
    public async Task Prf_Secret_Is_Stable_Per_Salt_And_Matches_The_Extension_Results()
    {
        await UseVirtualAuthenticatorAsync();

        // Enabled at creation / 32 bytes / the same again for the same salt / not the same for another salt /
        // then GetCredential's base64url results equal it: eval.first, eval.second, evalByCredential.first.
        await ClickAndExpectAsync("webauthn-prf", "webauthn:prf:True/32/True/False/True/True/True");
    }

    [TestMethod]
    public async Task Prf_Secret_Of_An_Unknown_Passkey_Throws_Rather_Than_Returning_Null()
    {
        await UseVirtualAuthenticatorAsync();

        // Null means "PRF isn't supported"; a refused or cancelled request has to be told apart from it.
        await ClickAndExpectAsync("webauthn-prf-missing", "webauthn:prf-missing:threw");
    }

    private async Task UseVirtualAuthenticatorAsync()
    {
        if (Host is HarnessHostKinds.Hybrid)
            Assert.Inconclusive("BlazorWebView serves the page from an address WebAuthn doesn't accept as a domain.");

        // WebAuthn refuses an IP address as the relying party, and the hosts are reached by theirs.
        await Page.GotoAsync(Page.Url.Replace("127.0.0.1", "localhost"), new() { Timeout = 90_000 });
        await Assertions.Expect(Page.Locator("#status")).ToHaveTextAsync("ready", new() { Timeout = 90_000 });

        var cdp = await Page.Context.NewCDPSessionAsync(Page);
        await cdp.SendAsync("WebAuthn.enable");
        await cdp.SendAsync("WebAuthn.addVirtualAuthenticator", new Dictionary<string, object>
        {
            ["options"] = new Dictionary<string, object>
            {
                ["protocol"] = "ctap2",
                ["ctap2Version"] = "ctap2_1",
                ["transport"] = "internal",
                ["hasResidentKey"] = true,
                ["hasUserVerification"] = true,
                ["hasPrf"] = true,
                ["isUserVerified"] = true,
                ["automaticPresenceSimulation"] = true,
            },
        });
    }
}
