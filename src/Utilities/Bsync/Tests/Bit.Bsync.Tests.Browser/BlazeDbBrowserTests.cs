using System.Text.Json;
using Microsoft.Playwright;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static Bit.Bsync.Tests.Browser.IndexedDbBrowserTests;

namespace Bit.Bsync.Tests.Browser;

/// <summary>
/// Port plan O19: the BlazeDb store (<c>Bit.Bsync.Storage.BlazeDb</c>) in real browser engines, on BlazeDb's OPFS and
/// IndexedDB backends, run by the WebAssembly harness: the conformance suites, <c>UseBlazeDb</c>, and one writer tab per
/// account's database.
/// </summary>
[TestClass]
// Every browser test class shares one host and one set of browsers, so they run one at a time.
[DoNotParallelize]
public sealed class BlazeDbBrowserTests
{
    private readonly BrowserFixture _fixture = BrowserFixture.Shared;

    [ClassInitialize]
    public static Task StartBrowsersAsync(TestContext context) => BrowserFixture.StartAsync();

    public static TestRows<string, string> BrowsersAndBackends() => new()
    {
        { "chromium", "opfs" },
        { "chromium", "indexeddb" },
        { "firefox", "opfs" },
        { "firefox", "indexeddb" },
        { "webkit", "opfs" },
        { "webkit", "indexeddb" },
    };

    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private async Task<(IBrowserContext Context, HarnessPage Page)> NewDeviceAsync(string browser)
    {
        var context = await (await _fixture.BrowserAsync(browser)).NewContextAsync();
        return (context, await HarnessPage.OpenAsync(context, _fixture.BaseAddress));
    }

    private static string Unique(string prefix) => $"{prefix}-{Guid.NewGuid():N}";

    /// <summary>
    /// A backend BlazeDb reports it cannot write in Playwright's WebKit (OPFS, whose writable streams it lacks) is
    /// inconclusive there, as for the Bsqlite store; Safari itself is not covered. Anywhere else it fails the test.
    /// </summary>
    private static string Available(string result, string browser, string backend)
    {
        if (result.StartsWith("unavailable:", StringComparison.Ordinal))
        {
            if (browser == "webkit" && backend == "opfs")
            {
                Assert.Inconclusive($"BlazeDb's {backend} backend is not available in Playwright's {browser}: {result}");
            }

            Assert.Fail(result);
        }

        return result;
    }

    [TestMethod]
    [DynamicData(nameof(BrowsersAndBackends))]
    public async Task StoreConformance(string browser, string backend)
    {
        var (context, page) = await NewDeviceAsync(browser);
        await using var _ = context;

        var json = Available(await page.CallAsync("RunBlazeDbStoreConformance", backend, Unique("blazedb"), "Flushed"), browser, backend);
        var results = JsonSerializer.Deserialize<List<CaseResult>>(json, Web)!;

        Assert.AreEqual(BsyncLocalStoreConformance.Cases.Count + BsyncLocalStoreIndexConformance.Cases.Count, results.Count);
        AssertEx.All(results, r => Assert.IsTrue(r.Passed, $"{r.Name}: {r.Error}"));
    }

    [TestMethod]
    [DynamicData(nameof(BrowsersAndBackends))]
    public async Task ReplicasPerAccount(string browser, string backend)
    {
        var (context, page) = await NewDeviceAsync(browser);
        await using var _ = context;

        Assert.AreEqual("ok", Available(await page.CallAsync("BlazeDbReplicaChecks", backend, Unique("blazedb-app")), browser, backend));
    }

    [TestMethod]
    [DynamicData(nameof(BrowsersAndBackends))]
    public async Task OneTabHoldsAnAccountsReplica(string browser, string backend)
    {
        var context = await (await _fixture.BrowserAsync(browser)).NewContextAsync();
        await using var _ = context;
        var first = await HarnessPage.OpenAsync(context, _fixture.BaseAddress);
        var second = await HarnessPage.OpenAsync(context, _fixture.BaseAddress);
        var account = Unique("tabs");

        Assert.AreEqual("ok", Available(await first.CallAsync("BlazeDbHold", backend, account, "from the first tab"), browser, backend));

        // The other tab is refused while the first holds the database...
        Assert.AreEqual("error:store:blocked", await second.CallAsync("BlazeDbRead", backend, account, false));

        // ...and opens it, with the first tab's acknowledged write, once that tab is closed (a closed document's Web Locks go
        // with it; nothing was disposed there).
        await first.Page.CloseAsync();
        Assert.AreEqual("from the first tab", await second.CallAsync("BlazeDbRead", backend, account, true));

        // A tab that lets go explicitly (its last replica closed) frees the database the same way.
        var third = await HarnessPage.OpenAsync(context, _fixture.BaseAddress);
        Assert.AreEqual("ok", await third.CallAsync("BlazeDbHold", backend, account, "from the third tab"));
        Assert.AreEqual("error:store:blocked", await second.CallAsync("BlazeDbRead", backend, account, false));
        Assert.AreEqual("ok", await third.CallAsync("BlazeDbRelease"));
        Assert.AreEqual("from the third tab", await second.CallAsync("BlazeDbRead", backend, account, true));
    }
}
