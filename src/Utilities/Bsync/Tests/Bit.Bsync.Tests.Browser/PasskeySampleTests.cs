using Microsoft.Playwright;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.Browser;

/// <summary>
/// #16054: the published passkey sample, whose replica is encrypted with a passkey's PRF secret, against DevTools' virtual
/// authenticator. Only Chromium has one, so the other engines and real authenticators are not covered.
/// </summary>
[TestClass]
// Every browser test class shares one host and one set of browsers, so they run one at a time.
[DoNotParallelize]
public sealed class PasskeySampleTests
{
    private const string Text = "unmistakable private note";

    private readonly BrowserFixture _fixture = BrowserFixture.Shared;
    private readonly SampleServer _server = new("passkey-sample", "Bit.Bsync.Samples.Passkey.dll");

    // A passkey belongs to a domain name; an IP address cannot have one.
    private string Address => $"http://localhost:{_server.Address.Port}/";

    [ClassInitialize]
    public static Task StartBrowsersAsync(TestContext context) => BrowserFixture.StartAsync();

    [TestInitialize]
    public Task InitializeAsync() => _server.StartAsync();

    [TestCleanup]
    public async Task DisposeAsync() => await _server.DisposeAsync();

    [TestMethod(DisplayName = "#16054: a passkey encrypts the notes, opens them offline and for every tab, locks them, and can be replaced when it is gone")]
    public async Task NotesAreEncryptedWithAPasskey()
    {
        await using var context = await (await _fixture.BrowserAsync("chromium")).NewContextAsync();
        var page = await context.NewPageAsync();
        var session = await context.NewCDPSessionAsync(page);
        var authenticator = await AddAuthenticatorAsync(session);

        // Loaded before there is a passkey, so it offers to create one for as long as it is open.
        var early = await context.NewPageAsync();
        await early.GotoAsync(Address);
        await Expect(early.GetByTestId("create-passkey")).ToBeEnabledAsync(new() { Timeout = 60_000 });

        await page.BringToFrontAsync();
        await page.GotoAsync(Address);
        await page.GetByTestId("create-passkey").ClickAsync(new() { Timeout = 60_000 });
        await page.GetByTestId("new-text").FillAsync(Text);
        await page.GetByTestId("add").ClickAsync();
        await Expect(page.GetByTestId("note-text")).ToHaveTextAsync(Text);
        await Expect(page.GetByTestId("pending")).ToHaveTextAsync("0", new() { Timeout = 20_000 });
        var (files, plain) = await SearchStorageAsync(page, Text);
        Assert.IsGreaterThan(0, files, "The replica is in the browser's file system.");
        Assert.AreEqual(0, plain, "The note is readable in the browser's storage.");

        // The early tab uses the passkey there is now, instead of one of its own that did not encrypt the notes.
        await early.GetByTestId("create-passkey").ClickAsync();
        await Expect(early.GetByTestId("note-text")).ToHaveTextAsync(Text, new() { Timeout = 20_000 });
        await early.CloseAsync();

        // Another tab opens without a prompt: it has no authenticator that could answer one.
        var second = await context.NewPageAsync();
        await second.GotoAsync(Address);
        await Expect(second.GetByTestId("note-text")).ToHaveTextAsync(Text, new() { Timeout = 60_000 });
        await second.CloseAsync();

        // Offline, after a restart of the page: locked until the passkey answers.
        await page.EvaluateAsync("() => navigator.serviceWorker.ready");
        await page.ReloadAsync();
        await page.WaitForFunctionAsync("() => navigator.serviceWorker.controller !== null", null, new() { Timeout = 30_000 });
        await context.SetOfflineAsync(true);
        await page.ReloadAsync();
        await Expect(page.GetByTestId("state")).ToHaveTextAsync("Locked", new() { Timeout = 60_000 });
        await Expect(page.GetByTestId("note-text")).ToHaveCountAsync(0);
        await page.GetByTestId("unlock").ClickAsync();
        await Expect(page.GetByTestId("note-text")).ToHaveTextAsync(Text);
        await context.SetOfflineAsync(false);

        // The user cancels the prompt: still locked, and nothing is lost. The virtual authenticator cannot cancel (one that
        // fails to verify the user is blocked from then on), so the page is told what browsers tell it.
        await page.GetByTestId("lock").ClickAsync();
        await Expect(page.GetByTestId("state")).ToHaveTextAsync("Locked");
        await page.EvaluateAsync("""
            () => {
              const get = navigator.credentials.get;
              navigator.credentials.get = () => {
                navigator.credentials.get = get;
                return Promise.reject(new DOMException('The operation either timed out or was not allowed.', 'NotAllowedError'));
              };
            }
            """);
        await page.GetByTestId("unlock").ClickAsync();
        await Expect(page.GetByTestId("message")).ToContainTextAsync("No passkey was used");
        await Expect(page.GetByTestId("state")).ToHaveTextAsync("Locked");
        await page.GetByTestId("unlock").ClickAsync();
        await Expect(page.GetByTestId("note-text")).ToHaveTextAsync(Text);
        await page.GetByTestId("lock").ClickAsync();
        await Expect(page.GetByTestId("state")).ToHaveTextAsync("Locked");

        // The passkey is gone: this device starts again, and the note comes back from the server.
        await session.SendAsync("WebAuthn.clearCredentials", new() { ["authenticatorId"] = authenticator });
        await page.GetByTestId("passkey-gone").ClickAsync();
        await page.GetByTestId("start-again").ClickAsync();
        await Expect(page.GetByTestId("note-text")).ToHaveTextAsync(Text, new() { Timeout = 20_000 });
        await Expect(page.GetByTestId("pending")).ToHaveTextAsync("0");
    }

    private static ILocatorAssertions Expect(ILocator locator) => Assertions.Expect(locator);

    private static async Task<string> AddAuthenticatorAsync(ICDPSession session)
    {
        await session.SendAsync("WebAuthn.enable");
        var added = await session.SendAsync("WebAuthn.addVirtualAuthenticator", new()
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
        return added!.Value.GetProperty("authenticatorId").GetString()!;
    }

    /// <summary>How many files the origin's private file system has, and in how many <paramref name="text"/> can be read.</summary>
    private static async Task<(int Files, int Plain)> SearchStorageAsync(IPage page, string text)
    {
        var counts = await page.EvaluateAsync<int[]>("""
            async text => {
              const counts = [0, 0];
              const search = async directory => {
                for await (const entry of directory.values()) {
                  if (entry.kind === 'directory') { await search(entry); continue; }
                  counts[0]++;
                  const bytes = await (await entry.getFile()).arrayBuffer();
                  if (new TextDecoder('latin1').decode(bytes).includes(text)) counts[1]++;
                }
              };
              await search(await navigator.storage.getDirectory());
              return counts;
            }
            """, text);
        return (counts[0], counts[1]);
    }
}
