using System.Collections.Concurrent;
using System.Text;
using System.Text.RegularExpressions;

// The two viewports are two tests that run side by side; each audits its pages a few at a time (PagesAtOnce).
[assembly: Parallelize(Workers = 2, Scope = ExecutionScope.MethodLevel)]

namespace Bit.BlazorUI.Tests.E2E.Demo;

/// <summary>
/// Every page of the demo site passes axe-core (<see cref="DemoAxe"/>: WCAG 2.2 A and AA, target-size included) at a
/// desktop and at a phone viewport, in its initial interactive state. The pages are the ones the site's own sitemap
/// lists - every component page and every topic of one, every guide - so a page added to the demo is audited without
/// touching this suite. The Legacy package's pages are left out: that package is on its way out and out of scope for
/// accessibility work (src/BlazorUI/CLAUDE.md).
/// </summary>
/// <remarks>
/// Where the component E2E suite (Bit.BlazorUI.Tests.E2E) scans one component in one test page, this audits what the
/// demo site and its apps actually ship: the chrome around every page and every sample as the site renders it. A page
/// that cannot be opened at all (it never turns interactive, or shows Blazor's error UI) fails as well, since an empty
/// page has nothing for axe to find.
/// </remarks>
[TestClass]
public sealed class DemoAccessibilityTests
{
    /// <summary>How many pages one viewport audits at once, each in a browser context of its own.</summary>
    private const int PagesAtOnce = 4;

    private static readonly TimeSpan PageTimeout = TimeSpan.FromSeconds(60);

    private static DemoHost? _host;
    private static IPlaywright? _playwright;
    private static IBrowser? _browser;
    private static string? _unavailable;

    public TestContext TestContext { get; set; } = default!;

    [ClassInitialize]
    public static async Task InitializeAsync(TestContext context)
    {
        try
        {
            _playwright = await Playwright.CreateAsync();
            _browser = await _playwright.Chromium.LaunchAsync(new() { Headless = DemoEnvironment.Headed is false });
            _host = await DemoHost.StartAsync();
        }
        catch (Exception ex)
        {
            // Reported by the tests themselves, so the reason is in the results rather than in a class-level crash.
            _unavailable = $"The demo or the browser could not be started: {ex.Message}";
        }
    }

    [ClassCleanup]
    public static async Task CleanupAsync()
    {
        if (_browser is not null) await _browser.CloseAsync();
        _playwright?.Dispose();
        if (_host is not null) await _host.DisposeAsync();
    }

    [TestMethod]
    [DataRow("desktop")]
    [DataRow("phone")]
    public async Task EveryPage_HasNoWcagAOrAAViolation(string viewport)
    {
        if (_unavailable is not null) Assert.Fail(_unavailable);

        var options = viewport switch
        {
            "desktop" => new BrowserNewContextOptions { ViewportSize = new() { Width = 1280, Height = 800 } },
            // A common Android phone: its size, its pixel ratio and a touch screen, which is how the app stores' pre-launch
            // reports see the apps that wrap the site.
            "phone" => new BrowserNewContextOptions { ViewportSize = new() { Width = 412, Height = 915 }, DeviceScaleFactor = 2.625f, IsMobile = true, HasTouch = true },
            _ => throw new ArgumentOutOfRangeException(nameof(viewport), viewport, null),
        };

        var pages = await GetPagesAsync();
        Assert.IsNotEmpty(pages, "The demo's sitemap lists no page to audit.");

        var failures = new ConcurrentDictionary<string, string>();
        using var gate = new SemaphoreSlim(PagesAtOnce);

        await Task.WhenAll(pages.Select(async path =>
        {
            await gate.WaitAsync();
            try
            {
                if (await AuditAsync(path, options) is { } failure) failures[path] = failure;
            }
            finally
            {
                gate.Release();
            }
        }));

        TestContext.WriteLine($"Audited {pages.Length} pages at the {viewport} viewport; {failures.Count} failed.");

        if (failures.IsEmpty) return;

        var report = new StringBuilder($"{failures.Count} of {pages.Length} demo pages fail at the {viewport} viewport:");
        foreach (var (path, failure) in failures.OrderBy(f => f.Key, StringComparer.Ordinal))
        {
            report.Append($"\n\n{_host!.BaseUrl}{path}\n{failure}");
        }

        Assert.Fail(report.ToString());
    }

    /// <summary>The path of every page the demo's sitemap lists, the Legacy package's aside, filtered by <see cref="DemoEnvironment.Pages"/>.</summary>
    private static async Task<string[]> GetPagesAsync()
    {
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        var sitemap = await client.GetStringAsync(_host!.BaseUrl + "/sitemap.xml");
        var filter = DemoEnvironment.Pages is { } pattern ? new Regex(pattern, RegexOptions.IgnoreCase) : null;

        return [.. Regex.Matches(sitemap, "<loc>([^<]+)</loc>")
                        .Select(m => new Uri(m.Groups[1].Value).AbsolutePath)
                        .Where(path => path.StartsWith("/components/legacy", StringComparison.OrdinalIgnoreCase) is false)
                        .Where(path => filter?.IsMatch(path) ?? true)
                        .Distinct(StringComparer.Ordinal)];
    }

    /// <summary>
    /// What is wrong with one page, or null when nothing is. A page that could not be opened or scanned is tried once
    /// more, in a context of its own, before it counts: a cold server or a slow runner times out now and then, and a
    /// page that navigates while axe runs destroys its execution context, but a broken page fails both times. Either
    /// way it ends as this page's failure, never as an exception that would take every other page's report with it.
    /// </summary>
    private static async Task<string?> AuditAsync(string path, BrowserNewContextOptions options)
    {
        for (var attempt = 1; ; attempt++)
        {
            await using var context = await _browser!.NewContextAsync(options);
            var page = await context.NewPageAsync();
            page.SetDefaultTimeout((float)PageTimeout.TotalMilliseconds);

            try
            {
                await OpenAsync(page, path);
            }
            catch (Exception ex) when (ex is PlaywrightException or TimeoutException)
            {
                if (attempt < 2) continue;
                return $"The page could not be opened: {ex.Message.Split('\n')[0]}";
            }

            try
            {
                if (await page.Locator("#blazor-error-ui").IsVisibleAsync())
                {
                    return "The page shows Blazor's error UI.";
                }

                var violations = await DemoAxe.ViolationsAsync(page);
                return violations.Length > 0
                    ? $"axe-core found {violations.Length} violation(s):\n{string.Join("\n", violations)}"
                    : null;
            }
            catch (Exception ex) when (ex is PlaywrightException or TimeoutException)
            {
                if (attempt < 2) continue;
                return $"The page could not be scanned: {ex.Message.Split('\n')[0]}";
            }
        }
    }

    /// <summary>
    /// Opens the page and waits until it is the page a visitor gets: interactive (the layout marks its content once it
    /// has rendered interactively rather than prerendered), its requests settled, and every example's live preview
    /// mounted - a preview is held back only until it nears the viewport after the first page of a visit - and anything
    /// the page marks <c>data-demo-pending</c> while it fills itself done.
    /// </summary>
    private static async Task OpenAsync(IPage page, string path)
    {
        await page.GotoAsync(_host!.BaseUrl + path, new() { WaitUntil = WaitUntilState.Load });
        await page.WaitForSelectorAsync(".site-content[data-interactive]", new() { State = WaitForSelectorState.Attached });

        try
        {
            // A page that keeps a request open (a map's tiles, a long poll) never goes idle, and need not.
            await page.WaitForLoadStateAsync(LoadState.NetworkIdle, new() { Timeout = 15_000 });
        }
        catch (TimeoutException) { }

        try
        {
            await page.WaitForFunctionAsync("() => document.querySelector('.example-container.pending') === null");
        }
        catch (TimeoutException)
        {
            var pending = await page.Locator(".example-container.pending").CountAsync();
            throw new TimeoutException($"{pending} example preview(s) were still held back after {PageTimeout.TotalSeconds}s, so a reader who never scrolls to them never gets them.");
        }

        try
        {
            // A page that fills itself with round trips of its own as it opens (the MCP server page) says so with
            // data-demo-pending until they are done. Under Blazor Server those calls are the server's, so the
            // browser has no request to go idle on, and a scan taken meanwhile catches the page half-filled, its
            // controls changing color between disabled and enabled.
            await page.WaitForFunctionAsync("() => document.querySelector('[data-demo-pending]') === null");
        }
        catch (TimeoutException)
        {
            throw new TimeoutException($"The page was still filling itself (data-demo-pending) after {PageTimeout.TotalSeconds}s.");
        }
    }
}
