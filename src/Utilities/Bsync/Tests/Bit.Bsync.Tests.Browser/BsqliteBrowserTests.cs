using System.Text.Json;
using Microsoft.Playwright;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static Bit.Bsync.Tests.Browser.IndexedDbBrowserTests;

namespace Bit.Bsync.Tests.Browser;

/// <summary>
/// Port plan O8: the Bsqlite store (<c>Bit.Bsync.Storage.Bsqlite</c>) in real browser engines, on Bsqlite's OPFS and
/// IndexedDB backends, run by the WebAssembly harness on wa-sqlite in Bsqlite's worker.
/// </summary>
[TestClass]
// Every browser test class shares one host and one set of browsers, so they run one at a time.
[DoNotParallelize]
public sealed class BsqliteBrowserTests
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
    /// Playwright's WebKit build refuses the OPFS file Bsqlite opens (on Windows its probe fails with "an unknown transient
    /// reason"), so Bsqlite reports the OPFS backend unavailable there; that combination is inconclusive, and Safari itself
    /// is not covered. Anywhere else an unavailable backend fails the test.
    /// </summary>
    private static string Available(string result, string browser, string backend)
    {
        if (result.StartsWith("unavailable:", StringComparison.Ordinal))
        {
            if (browser == "webkit" && backend == "opfs")
            {
                Assert.Inconclusive($"Bsqlite's {backend} backend is not available in Playwright's {browser}: {result}");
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

        var json = Available(await page.CallAsync("RunBsqliteStoreConformance", backend, Unique("bsqlite"), null!), browser, backend);
        var results = JsonSerializer.Deserialize<List<CaseResult>>(json, Web)!;

        Assert.AreEqual(BsyncLocalStoreConformance.Cases.Count + BsyncLocalStoreIndexConformance.Cases.Count, results.Count);
        AssertEx.All(results, r => Assert.IsTrue(r.Passed, $"{r.Name}: {r.Error}"));
    }

    [TestMethod]
    [DynamicData(nameof(BrowsersAndBackends))]
    public async Task AccountStoreConformance(string browser, string backend)
    {
        var (context, page) = await NewDeviceAsync(browser);
        await using var _ = context;

        var json = Available(await page.CallAsync("RunBsqliteStoreConformance", backend, Unique("bsqlite-account"), "alice"), browser, backend);
        var results = JsonSerializer.Deserialize<List<CaseResult>>(json, Web)!;

        Assert.AreEqual(BsyncLocalStoreConformance.Cases.Count + BsyncLocalStoreIndexConformance.Cases.Count, results.Count);
        AssertEx.All(results, r => Assert.IsTrue(r.Passed, $"{r.Name}: {r.Error}"));
    }

    [TestMethod]
    [DynamicData(nameof(BrowsersAndBackends))]
    public async Task ReplicasPerAccountInTheAppsDatabase(string browser, string backend)
    {
        var (context, page) = await NewDeviceAsync(browser);
        await using var _ = context;

        Assert.AreEqual("ok", Available(await page.CallAsync("BsqliteReplicaChecks", backend, Unique("bsqlite-app")), browser, backend));
    }
}
