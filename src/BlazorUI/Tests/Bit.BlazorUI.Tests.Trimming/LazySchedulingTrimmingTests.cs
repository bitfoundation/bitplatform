using System.Collections.Concurrent;
using Bit.BlazorUI.Tests.Trimming.Infrastructure;
using Microsoft.Playwright;

namespace Bit.BlazorUI.Tests.Trimming;

/// <summary>
/// The Scheduling package lazy-loaded (BlazorWebAssemblyLazyLoad), as the Trimming page's "Lazy-loading the Scheduling
/// package" section sets it up: Bit.BlazorUI.Tests.Trimming.LazyScheduling, a trimmed WebAssembly app with the lazy
/// scripts whose schedule page, the Bit.BlazorUI.Extras.Scheduling assembly and the library holding that page are
/// downloaded when the schedule opens - nothing of the package registered, since it has nothing to register. What it costs
/// is recorded by <see cref="TrimmedSizeReportTests"/> (<see cref="MeasureSchedulingPackage"/>).
/// </summary>
[TestClass]
public sealed class LazySchedulingTrimmingTests
{
    private const string Core = "Bit.BlazorUI";
    private const string Scheduling = "Bit.BlazorUI.Extras.Scheduling";

    private static readonly string[] LazyAssemblies = [Scheduling, "Bit.BlazorUI.Tests.Trimming.LazyScheduling.Pages"];

    public static PublishResult Published => Publisher.Publish(Publisher.LazyScheduling);

    [TestMethod]
    public void TheSchedulingAssemblyShouldBeLoadedOnlyWhenTheScheduleOpens()
    {
        Published.AssertSucceeded();

        // Listed as the assemblies LazyAssemblyLoader loads, and not as the ones the app starts with.
        var lazy = Published.BootResources("lazyAssembly");
        var eager = Published.BootResources("assembly");
        foreach (var assembly in LazyAssemblies)
        {
            CollectionAssert.Contains(lazy, assembly + ".wasm", $"{assembly} is not a lazy assembly of the publish: {string.Join(", ", lazy)}");
            CollectionAssert.DoesNotContain(eager, assembly + ".wasm", $"{assembly} is loaded as the app starts.");
            LazyPackageParts.RequireFrameworkAssembly(Published, assembly);
        }

        // The core is what the app starts with, and Extras is nowhere: the Scheduling package does not reference it.
        CollectionAssert.Contains(eager, "Bit.BlazorUI.wasm");
        Assert.IsNull(Published.FindFrameworkAssembly("Bit.BlazorUI.Extras"), "The publish carries Bit.BlazorUI.Extras, which nothing of the app references.");
    }

    [TestMethod]
    public void ALazySchedulingAssemblyShouldStillBringItsStylesAndScripts()
    {
        Published.AssertSucceeded();

        // The trimming reads the lazy assemblies as it reads the others: the components' stylesheets and scripts are kept.
        CollectionAssert.AreEquivalent(new[] { "BitFullCalendar", "BitResourceTimeline" }, Published.KeptStyles(Scheduling),
                                       $"The Scheduling stylesheet keeps {string.Join(", ", Published.KeptStyles(Scheduling))}.");

        var modules = Published.PublishedModules(Scheduling);
        foreach (var expected in new[] { "BitFullCalendar", "BitResourceTimeline", "BitResourceTimelineEngine" })
        {
            CollectionAssert.Contains(modules, expected, $"The lazy scripts left out {expected}: {string.Join(", ", modules)}");
        }

        // No bundle in lazy mode, and no boot module or initializer: no script of the package runs as it loads.
        Assert.IsFalse(Published.HasAsset(Scheduling, "scripts/bit.blazorui.extras.scheduling.js"), "The Scheduling bundle was published in lazy mode.");
        Assert.IsFalse(Published.BootInitializers().Any(i => i.Contains("/Bit.BlazorUI.Extras.Scheduling/", StringComparison.Ordinal)),
                       $"Blazor is told to import an initializer of the Scheduling package: {string.Join(", ", Published.BootInitializers())}");
    }

    [TestMethod]
    [DynamicData(nameof(BrowserSession.Engines), typeof(BrowserSession))]
    public async Task TheScheduleShouldDownloadTheSchedulingPackageWhenItOpensAndWork(string engine)
    {
        await using var session = await BrowserSession.OpenAsync(engine);
        Published.AssertSucceeded();

        var requested = new ConcurrentQueue<string>();
        session.Page.Request += (_, request) => requested.Enqueue(request.Url);

        await using var server = await AppServer.StartStaticAsync(Published.WebRoot);
        var page = session.Page;

        await page.GotoAsync(server.Url);
        await page.WaitForSelectorAsync("#home-ready .bit-tfl", new() { Timeout = 90_000 });

        // Started: neither the assembly nor a script module of the package.
        Assert.IsFalse(requested.Any(r => r.Contains("/_framework/Bit.BlazorUI.Extras.Scheduling", StringComparison.Ordinal)), "The Scheduling assembly was downloaded before the schedule opened.");
        Assert.IsFalse(requested.Any(r => r.Contains("/_content/Bit.BlazorUI.Extras.Scheduling/scripts/", StringComparison.Ordinal)),
                       $"A Scheduling script was imported before the schedule opened: {string.Join(", ", requested.Where(r => r.Contains("/scripts/", StringComparison.Ordinal)))}");

        await page.GetByRole(AriaRole.Link, new() { Name = "Open the schedule" }).ClickAsync();
        await session.WaitForAsync("() => !!document.querySelector('#schedule-ready .bit-bfc')", "The schedule did not open");

        // The params object the app's BitParams lists by its name alone is made once the calendar asks for it.
        Assert.AreEqual(1, await page.Locator("#schedule-ready .bit-bfc.app-calendar").CountAsync(), "The calendar did not take the params object the app's BitParams makes for it.");

        var file = "/_framework/" + Path.GetFileName(LazyPackageParts.RequireFrameworkAssembly(Published, Scheduling));
        Assert.IsTrue(requested.Any(r => r.Contains(file, StringComparison.Ordinal)), "The Scheduling assembly was not downloaded when the schedule opened.");

        // The timeline (its scripts, imported on first use) selects the shift from the keyboard and hands it back - once its
        // data has loaded: the rows of its ResourceTemplate are there and its root is no longer busy.
        await session.WaitForAsync("() => { const root = document.querySelector('.bit-rtm'); " +
                                   "return !!root && root.getAttribute('aria-busy') !== 'true' && " +
                                   "[...root.querySelectorAll('.bit-rtm-rrw')].some(r => r.textContent.includes('Ada')); }",
                                   "BitResourceTimeline did not load the app's rows and bars");

        var timeline = page.Locator(".bit-rtm-vpt").First;
        await timeline.FocusAsync();
        await timeline.PressAsync("ArrowDown");
        await timeline.PressAsync("ArrowDown");
        await timeline.PressAsync("Enter");
        await session.WaitForAsync("() => document.getElementById('timeline-selection')?.textContent.trim() === '1 selected'",
                                   "BitResourceTimeline did not select the shift, or did not hand the selection back");
        Assert.IsTrue(requested.Any(r => r.Contains("/_content/Bit.BlazorUI.Extras.Scheduling/scripts/modules/BitResourceTimeline.js", StringComparison.Ordinal)), "The timeline's module was not imported.");

        await session.AssertEveryComponentIsStyledAsync(Published, Core, Scheduling);

        session.AssertNoErrors($"The lazy-loaded Scheduling app in {engine}");
    }

    [TestMethod]
    [DynamicData(nameof(BrowserSession.Engines), typeof(BrowserSession))]
    public async Task ADeepLinkToTheScheduleShouldLoadTheSchedulingPackage(string engine)
    {
        Published.AssertSucceeded();

        await using var server = await AppServer.StartStaticAsync(Published.WebRoot);

        // The router's OnNavigateAsync is handed the path with its query and fragment: a link with either still loads the
        // lazy assemblies before routing. Each link is opened by a browser of its own, as a link followed from outside the
        // app is.
        foreach (var path in new[] { "schedule?week=1", "Schedule#today" })
        {
            await using var session = await BrowserSession.OpenAsync(engine);

            await session.Page.GotoAsync(server.Url.TrimEnd('/') + "/" + path);
            await session.WaitForAsync("() => !!document.querySelector('#schedule-ready .bit-bfc')", $"The schedule did not open at /{path}");

            session.AssertNoErrors($"The lazy Scheduling app deep-linked at /{path} in {engine}");
        }
    }

    /// <summary>
    /// What the Scheduling package costs the trimmed app, part by part: each file's bytes and those of the Brotli copy the
    /// publish wrote of it, and whether the app downloads it as it starts or once the schedule opens - the scripts on first
    /// use.
    /// </summary>
    public static List<LazyPackagePart> MeasureSchedulingPackage(PublishResult publish)
        => LazyPackageParts.Measure(publish, Scheduling, "styles/bit.blazorui.extras.scheduling.css", "schedule");
}
