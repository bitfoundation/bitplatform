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

    [TestMethod(DisplayName = "O19: the orchestration store keeps fenced, paged, per-account metadata in a BlazeDb database across a reopen")]
    [DynamicData(nameof(BrowsersAndBackends))]
    public async Task OrchestrationStore(string browser, string backend)
    {
        var (context, page) = await NewDeviceAsync(browser);
        await using var _ = context;

        Assert.AreEqual("ok", Available(await page.CallAsync("BlazeDbOrchestrationChecks", backend, Unique("blazedb-orchestration")), browser, backend));
    }

    [TestMethod]
    [DynamicData(nameof(BrowsersAndBackends))]
    public async Task ReplicasPerAccount(string browser, string backend)
    {
        var (context, page) = await NewDeviceAsync(browser);
        await using var _ = context;

        Assert.AreEqual("ok", Available(await page.CallAsync("BlazeDbReplicaChecks", backend, Unique("blazedb-app")), browser, backend));
    }

    [TestMethod(DisplayName = "O19 E1: in multi-tab mode every tab uses the account's replica; another tab takes over when the writer closes")]
    [DynamicData(nameof(BrowsersAndBackends))]
    public async Task TabsShareAnAccountsReplica(string browser, string backend)
    {
        var context = await (await _fixture.BrowserAsync(browser)).NewContextAsync();
        await using var _ = context;
        var first = await HarnessPage.OpenAsync(context, _fixture.BaseAddress);
        var second = await HarnessPage.OpenAsync(context, _fixture.BaseAddress);
        var account = Unique("shared");
        async Task Eventually(HarnessPage page, string id, string title)
        {
            var read = "";
            for (var attempt = 0; attempt < 100 && read != title; attempt++)
            {
                read = await page.CallAsync("BlazeDbShareRead", id);
                if (read != title)
                {
                    await Task.Delay(100);
                }
            }

            Assert.AreEqual(title, read, $"{id} as the tab reads it");
        }

        Assert.AreEqual("ok", Available(await first.CallAsync("BlazeDbShareOpen", backend, account), browser, backend));
        Assert.AreEqual("ok", await second.CallAsync("BlazeDbShareOpen", backend, account));

        // The follower's write goes through the writer; each tab reads the other's.
        Assert.AreEqual("ok", await second.CallAsync("BlazeDbShareWrite", "f", "from the follower"));
        Assert.AreEqual("ok", await first.CallAsync("BlazeDbShareWrite", "w", "from the writer"));
        await Eventually(first, "f", "from the follower");
        await Eventually(second, "f", "from the follower");
        await Eventually(second, "w", "from the writer");

        // The writer tab closes: the follower's next write takes its lock over and keeps every acknowledged write.
        await first.Page.CloseAsync();
        Assert.AreEqual("ok", await second.CallAsync("BlazeDbShareWrite", "t", "after the takeover"));
        await Eventually(second, "w", "from the writer");
        await Eventually(second, "t", "after the takeover");

        // A new tab follows the new writer.
        var third = await HarnessPage.OpenAsync(context, _fixture.BaseAddress);
        Assert.AreEqual("ok", await third.CallAsync("BlazeDbShareOpen", backend, account));
        await Eventually(third, "t", "after the takeover");
        Assert.AreEqual("ok", await third.CallAsync("BlazeDbShareWrite", "n", "from the new follower"));
        await Eventually(second, "n", "from the new follower");
        Assert.AreEqual("ok", await third.CallAsync("BlazeDbShareClose"));
        Assert.AreEqual("ok", await second.CallAsync("BlazeDbShareClose"));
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
