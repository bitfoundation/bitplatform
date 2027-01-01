using System.Collections.Concurrent;
using System.IO.Compression;
using Bit.BlazorUI.Tests.Trimming.Infrastructure;
using Microsoft.Playwright;

namespace Bit.BlazorUI.Tests.Trimming;

/// <summary>
/// The Chart, DataGrid and FileManager packages lazy-loaded (BlazorWebAssemblyLazyLoad) through BitLazyLoad, as the Trimming
/// page's "Lazy-loading a package" section sets them up: Bit.BlazorUI.Tests.Trimming.LazyPackages, a trimmed WebAssembly app
/// with the lazy scripts and a page per package. The pages are in the app's one assembly, so this is also what proves that an
/// assembly naming a lazy package's types - in the fields of a component, in a generic one - starts without it. What each
/// package costs is recorded by <see cref="TrimmedSizeReportTests"/>.
/// </summary>
[TestClass]
public sealed class LazyPackagesTrimmingTests
{
    private const string Core = "Bit.BlazorUI";

    /// <summary>What the grid writes an Excel file with: marked, and named beside the package, since nothing else uses it.</summary>
    private const string Compression = "System.IO.Compression";

    /// <summary>The packages, with the page showing each: its route, the link to it, its component's root and what it shows.</summary>
    public static readonly LazyPackagePage[] Pages =
    [
        new("Bit.BlazorUI.Extras.Chart", "chart", "Open the chart", ".bit-cht", "Lazy sales", ["BitChart"]),
        new("Bit.BlazorUI.Extras.DataGrid", "grid", "Open the grid", ".bit-dtg", "Ada", ["BitDataGrid"]) { Alongside = [Compression] },
        new("Bit.BlazorUI.Extras.FileManager", "files", "Open the files", ".bit-flm", "notes.txt", ["BitFileManager"]),
    ];

    public static IEnumerable<object[]> EnginesAndPackages
        => BrowserSession.Engines.SelectMany(engine => Pages.Select(page => new object[] { engine[0], page.Package }));

    public static PublishResult Published => Publisher.Publish(Publisher.LazyPackages);

    [TestMethod]
    public void EachAssemblyShouldBeLoadedOnlyWhenItsPageOpens()
    {
        Published.AssertSucceeded();

        var lazy = Published.BootResources("lazyAssembly");
        var eager = Published.BootResources("assembly");
        foreach (var assembly in Pages.SelectMany(p => p.Assemblies))
        {
            CollectionAssert.Contains(lazy, assembly + ".wasm", $"{assembly} is not a lazy assembly of the publish: {string.Join(", ", lazy)}");
            CollectionAssert.DoesNotContain(eager, assembly + ".wasm", $"{assembly} is loaded as the app starts.");
            LazyPackageParts.RequireFrameworkAssembly(Published, assembly);
        }

        CollectionAssert.Contains(eager, "Bit.BlazorUI.wasm");
        Assert.IsNull(Published.FindFrameworkAssembly("Bit.BlazorUI.Extras"), "The publish carries Bit.BlazorUI.Extras, which nothing of the app references.");
    }

    [TestMethod]
    public void EachLazyAssemblyShouldStillBringItsStylesAndScripts()
    {
        Published.AssertSucceeded();

        foreach (var page in Pages)
        {
            foreach (var component in page.Components)
            {
                CollectionAssert.Contains(Published.KeptStyles(page.Package), component, $"The {page.Package} stylesheet keeps {string.Join(", ", Published.KeptStyles(page.Package))}.");
                CollectionAssert.Contains(Published.PublishedModules(page.Package), component, $"The lazy scripts of {page.Package} are {string.Join(", ", Published.PublishedModules(page.Package))}.");
            }

            // No bundle in lazy mode, and no boot module or initializer: no script of the package runs as it loads.
            Assert.IsFalse(Published.HasAsset(page.Package, $"scripts/{page.Package.ToLowerInvariant()}.js"), $"The {page.Package} bundle was published in lazy mode.");
            Assert.IsFalse(Published.BootInitializers().Any(i => i.Contains($"/{page.Package}/", StringComparison.Ordinal)),
                           $"Blazor is told to import an initializer of {page.Package}: {string.Join(", ", Published.BootInitializers())}");
        }
    }

    [TestMethod]
    [DynamicData(nameof(EnginesAndPackages))]
    public async Task ThePageShouldDownloadItsPackageWhenItOpensAndWork(string engine, string package)
    {
        var opened = Pages.Single(p => p.Package == package);

        await using var session = await BrowserSession.OpenAsync(engine);
        Published.AssertSucceeded();

        var requested = new ConcurrentQueue<string>();
        session.Page.Request += (_, request) => requested.Enqueue(request.Url);

        await using var server = await AppServer.StartStaticAsync(Published.WebRoot);
        var page = session.Page;

        await page.GotoAsync(server.Url);
        await page.WaitForSelectorAsync("#home-ready .bit-tfl", new() { Timeout = 90_000 });

        foreach (var name in Pages.SelectMany(p => p.Assemblies))
        {
            Assert.IsFalse(requested.Any(r => r.Contains($"/_framework/{name}", StringComparison.Ordinal)), $"{name} was downloaded before its page opened.");
            Assert.IsFalse(requested.Any(r => r.Contains($"/_content/{name}/scripts/", StringComparison.Ordinal)), $"A script of {name} was imported before its page opened.");
        }

        await page.GetByRole(AriaRole.Link, new() { Name = opened.Link }).ClickAsync();
        await AssertShownAsync(session, opened);

        foreach (var assembly in opened.Assemblies)
        {
            var file = "/_framework/" + Path.GetFileName(LazyPackageParts.RequireFrameworkAssembly(Published, assembly));
            Assert.AreEqual(1, requested.Count(r => r.Contains(file, StringComparison.Ordinal)), $"{assembly} was not downloaded once when the page of {package} opened.");
        }

        foreach (var other in Pages.Where(p => p.Package != package).SelectMany(p => p.Assemblies))
        {
            Assert.IsFalse(requested.Any(r => r.Contains($"/_framework/{other}", StringComparison.Ordinal)), $"{other} was downloaded by the page of {package}.");
        }

        await session.AssertEveryComponentIsStyledAsync(Published, Core, package);

        session.AssertNoErrors($"The lazy-loaded {package} app in {engine}");
    }

    /// <summary>The first code of the app to use the assembly downloaded beside the grid's, long after the page opened.</summary>
    [TestMethod]
    [DynamicData(nameof(BrowserSession.Engines), typeof(BrowserSession))]
    public async Task TheGridShouldWriteAnExcelFileWithTheAssemblyDownloadedBesideIt(string engine)
    {
        Published.AssertSucceeded();

        await using var server = await AppServer.StartStaticAsync(Published.WebRoot);
        await using var session = await BrowserSession.OpenAsync(engine);
        var page = session.Page;

        await page.GotoAsync(server.Url.TrimEnd('/') + "/grid");
        await AssertShownAsync(session, Pages[1]);

        var download = await page.RunAndWaitForDownloadAsync(() => page.GetByRole(AriaRole.Button, new() { Name = "Export Excel" }).ClickAsync());
        await using var file = await download.CreateReadStreamAsync();
        using var content = new MemoryStream();
        await file.CopyToAsync(content);

        using var workbook = new ZipArchive(content, ZipArchiveMode.Read);
        var text = string.Concat(workbook.Entries.Where(e => e.FullName.EndsWith(".xml", StringComparison.Ordinal)).Select(e =>
        {
            using var reader = new StreamReader(e.Open());
            return reader.ReadToEnd();
        }));
        StringAssert.Contains(text, "Ada", "The workbook does not hold the grid's rows.");

        session.AssertNoErrors($"The lazy grid's Excel export in {engine}");
    }

    [TestMethod]
    [DynamicData(nameof(BrowserSession.Engines), typeof(BrowserSession))]
    public async Task ADeepLinkShouldLoadThePackage(string engine)
    {
        Published.AssertSucceeded();

        await using var server = await AppServer.StartStaticAsync(Published.WebRoot);
        await using var session = await BrowserSession.OpenAsync(engine);

        await session.Page.GotoAsync(server.Url.TrimEnd('/') + "/chart?year=2026#top");
        await AssertShownAsync(session, Pages[0]);

        session.AssertNoErrors($"The lazy app deep-linked in {engine}");
    }

    [TestMethod]
    [DynamicData(nameof(BrowserSession.Engines), typeof(BrowserSession))]
    public async Task AFailedDownloadShouldBeRetried(string engine)
    {
        Published.AssertSucceeded();

        await using var server = await AppServer.StartStaticAsync(Published.WebRoot);
        await using var session = await BrowserSession.OpenAsync(engine);
        var page = session.Page;

        await page.GotoAsync(server.Url);
        await page.WaitForSelectorAsync("#home-ready .bit-tfl", new() { Timeout = 90_000 });

        // Offline as the page opens, and back by the time the user tries again.
        await page.RouteAsync("**/_framework/Bit.BlazorUI.Extras.Chart*", route => route.AbortAsync());
        await page.GetByRole(AriaRole.Link, new() { Name = Pages[0].Link }).ClickAsync();
        await page.WaitForSelectorAsync("#retry", new() { Timeout = 60_000 });

        await page.UnrouteAsync("**/_framework/Bit.BlazorUI.Extras.Chart*");
        await page.ClickAsync("#retry");
        await AssertShownAsync(session, Pages[0]);
    }

    /// <summary>
    /// An app that marks nothing, as an AOT build does: the assemblies came with it, though none is in use as its page opens,
    /// so the content is rendered right away and the loading template never is.
    /// </summary>
    [TestMethod]
    [DynamicData(nameof(BrowserSession.Engines), typeof(BrowserSession))]
    public async Task AnAssemblyThatIsNotMarkedShouldRenderWithoutTheLoadingTemplate(string engine)
    {
        await using var session = await BrowserSession.OpenAsync(engine);

        var published = Publisher.Publish(Publisher.LazyPackages, "MarkLazyPackages=false");
        published.AssertSucceeded();

        await using var server = await AppServer.StartStaticAsync(published.WebRoot);
        var page = session.Page;

        await page.AddInitScriptAsync("""
            window.loadingShown = 0;
            new MutationObserver(records => records.forEach(r => r.addedNodes.forEach(n => {
                if (n.nodeType === 1 && (n.id === 'loading' || n.querySelector('#loading'))) window.loadingShown++;
            }))).observe(document, { childList: true, subtree: true });
            """);
        await page.GotoAsync(server.Url);
        await page.WaitForSelectorAsync("#home-ready .bit-tfl", new() { Timeout = 90_000 });

        foreach (var opened in Pages)
        {
            await page.GetByRole(AriaRole.Link, new() { Name = opened.Link }).ClickAsync();
            await AssertShownAsync(session, opened);
            Assert.AreEqual(0, await page.EvaluateAsync<int>("() => window.loadingShown"), $"The loading template was shown for {opened.Package}, which came with the app.");
            await page.GoBackAsync();
            await page.WaitForSelectorAsync("#home-ready .bit-tfl");
        }

        session.AssertNoErrors($"The app with no lazy assembly in {engine}");
    }

    private static Task AssertShownAsync(BrowserSession session, LazyPackagePage page)
        => session.WaitForAsync($"() => (document.querySelector('#{page.Route}-ready {page.Root}')?.textContent ?? '').includes('{page.Shows}')",
                                $"The component of {page.Package} did not render");

    /// <summary>What each package costs the trimmed app, part by part (<see cref="LazyPackageParts"/>).</summary>
    public static List<LazyPackagePart> MeasurePackage(PublishResult publish, LazyPackagePage page)
        => LazyPackageParts.Measure(publish, page.Package, $"styles/{page.Package.ToLowerInvariant()}.css", page.Route, page.Alongside);

    /// <summary>
    /// What each package adds to what the app starts with (<see cref="LazyPackageParts.MeasureStartup"/>): the app with that
    /// package's page alone against the app with none, each a publish of its own.
    /// </summary>
    public static LazyPackageStartup MeasureStartup(LazyPackagePage page)
    {
        var without = Publisher.Publish(Publisher.LazyPackages, "OnlyPackage=None");
        without.AssertSucceeded();

        var with = Publisher.Publish(Publisher.LazyPackages, $"OnlyPackage={page.Package.Split('.')[^1]}");
        with.AssertSucceeded();

        // A name the project file does not know would publish the app with no package, and measure nothing.
        LazyPackageParts.RequireFrameworkAssembly(with, page.Package);
        Assert.IsNull(without.FindFrameworkAssembly(page.Package), $"The app measured against carries {page.Package}.");

        return LazyPackageParts.MeasureStartup(with, without);
    }
}

/// <summary>A lazy-loaded package and the page of the app that shows its component.</summary>
public sealed record LazyPackagePage(string Package, string Route, string Link, string Root, string Shows, string[] Components)
{
    /// <summary>The assemblies of .NET the page downloads with the package, which the package alone needs.</summary>
    public string[] Alongside { get; init; } = [];

    /// <summary>Every assembly the page downloads.</summary>
    public IEnumerable<string> Assemblies => [Package, .. Alongside];
}
