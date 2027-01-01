using System.Collections.Concurrent;
using Bit.BlazorUI.Tests.Trimming.Infrastructure;
using Microsoft.Playwright;

namespace Bit.BlazorUI.Tests.Trimming;

/// <summary>
/// The Pdf package lazy-loaded (BlazorWebAssemblyLazyLoad), as the Trimming page's "Lazy-loading the Pdf package" section
/// sets it up: Bit.BlazorUI.Tests.Trimming.LazyPdf, a trimmed WebAssembly app with the lazy scripts whose document page, the
/// Bit.BlazorUI.Extras.Pdf assembly and the library holding that page are downloaded when the document opens - nothing of
/// the package registered, since it has nothing to register. What it costs is recorded by
/// <see cref="TrimmedSizeReportTests"/> (<see cref="MeasurePdfPackage"/>).
/// </summary>
[TestClass]
public sealed class LazyPdfTrimmingTests
{
    private const string Core = "Bit.BlazorUI";
    private const string Pdf = "Bit.BlazorUI.Extras.Pdf";

    /// <summary>What the engine reads a document's compressed streams with, which nothing else of the app uses.</summary>
    private const string Compression = "System.IO.Compression";

    private static readonly string[] LazyAssemblies = [Pdf, Compression, "Bit.BlazorUI.Tests.Trimming.LazyPdf.Pages"];

    public static PublishResult Published => Publisher.Publish(Publisher.LazyPdf);

    [TestMethod]
    public void ThePdfAssemblyShouldBeLoadedOnlyWhenTheDocumentOpens()
    {
        Published.AssertSucceeded();

        var lazy = Published.BootResources("lazyAssembly");
        var eager = Published.BootResources("assembly");
        foreach (var assembly in LazyAssemblies)
        {
            CollectionAssert.Contains(lazy, assembly + ".wasm", $"{assembly} is not a lazy assembly of the publish: {string.Join(", ", lazy)}");
            CollectionAssert.DoesNotContain(eager, assembly + ".wasm", $"{assembly} is loaded as the app starts.");
            LazyPackageParts.RequireFrameworkAssembly(Published, assembly);
        }

        // The core is what the app starts with, and Extras is nowhere: the Pdf package does not reference it.
        CollectionAssert.Contains(eager, "Bit.BlazorUI.wasm");
        Assert.IsNull(Published.FindFrameworkAssembly("Bit.BlazorUI.Extras"), "The publish carries Bit.BlazorUI.Extras, which nothing of the app references.");
    }

    [TestMethod]
    public void ALazyPdfAssemblyShouldStillBringItsStylesAndScripts()
    {
        Published.AssertSucceeded();

        CollectionAssert.AreEquivalent(new[] { "BitPdfViewer" }, Published.KeptStyles(Pdf),
                                       $"The Pdf stylesheet keeps {string.Join(", ", Published.KeptStyles(Pdf))}.");

        var modules = Published.PublishedModules(Pdf);
        CollectionAssert.Contains(modules, "BitPdfViewer", $"The lazy scripts left out BitPdfViewer: {string.Join(", ", modules)}");

        // No bundle in lazy mode, and no boot module or initializer: no script of the package runs as it loads.
        Assert.IsFalse(Published.HasAsset(Pdf, "scripts/bit.blazorui.extras.pdf.js"), "The Pdf bundle was published in lazy mode.");
        Assert.IsFalse(Published.BootInitializers().Any(i => i.Contains("/Bit.BlazorUI.Extras.Pdf/", StringComparison.Ordinal)),
                       $"Blazor is told to import an initializer of the Pdf package: {string.Join(", ", Published.BootInitializers())}");
    }

    [TestMethod]
    [DynamicData(nameof(BrowserSession.Engines), typeof(BrowserSession))]
    public async Task TheDocumentShouldDownloadThePdfPackageWhenItOpensAndWork(string engine)
    {
        await using var session = await BrowserSession.OpenAsync(engine);
        Published.AssertSucceeded();

        var requested = new ConcurrentQueue<string>();
        session.Page.Request += (_, request) => requested.Enqueue(request.Url);

        await using var server = await AppServer.StartStaticAsync(Published.WebRoot);
        var page = session.Page;

        await page.GotoAsync(server.Url);
        await page.WaitForSelectorAsync("#home-ready .bit-tfl", new() { Timeout = 90_000 });

        Assert.IsFalse(requested.Any(r => r.Contains("/_framework/Bit.BlazorUI.Extras.Pdf", StringComparison.Ordinal)), "The Pdf assembly was downloaded before the document opened.");
        Assert.IsFalse(requested.Any(r => r.Contains($"/_framework/{Compression}", StringComparison.Ordinal)), $"{Compression} was downloaded before the document opened.");
        Assert.IsFalse(requested.Any(r => r.Contains("/_content/Bit.BlazorUI.Extras.Pdf/scripts/", StringComparison.Ordinal)),
                       $"A Pdf script was imported before the document opened: {string.Join(", ", requested.Where(r => r.Contains("/scripts/", StringComparison.Ordinal)))}");

        await page.GetByRole(AriaRole.Link, new() { Name = "Open the document" }).ClickAsync();
        await session.WaitForAsync("() => !!document.querySelector('#pdf-ready .bit-pdv')", "The document did not open");

        // The params object the app's BitParams lists by its name alone is made once the viewer asks for it.
        Assert.AreEqual(1, await page.Locator("#pdf-ready .bit-pdv.app-viewer").CountAsync(), "The viewer did not take the params object the app's BitParams makes for it.");

        var file = "/_framework/" + Path.GetFileName(LazyPackageParts.RequireFrameworkAssembly(Published, Pdf));
        Assert.IsTrue(requested.Any(r => r.Contains(file, StringComparison.Ordinal)), "The Pdf assembly was not downloaded when the document opened.");

        // The engine parsed the document in .NET, its compressed content included, and the viewer drew its page: its text is in
        // the page's markup.
        await session.WaitForAsync("() => (document.querySelector('#pdf-ready .bit-pdv')?.textContent ?? '').includes('Lazy PDF')",
                                   "BitPdfViewer did not render the document's page");
        Assert.IsTrue(await RequestedAsync(requested, "/_content/Bit.BlazorUI.Extras.Pdf/scripts/modules/BitPdfViewer.js"), "The viewer's module was not imported.");

        await session.AssertEveryComponentIsStyledAsync(Published, Core, Pdf);

        session.AssertNoErrors($"The lazy-loaded Pdf app in {engine}");
    }

    [TestMethod]
    [DynamicData(nameof(BrowserSession.Engines), typeof(BrowserSession))]
    public async Task ADeepLinkToTheDocumentShouldLoadThePdfPackage(string engine)
    {
        Published.AssertSucceeded();

        await using var server = await AppServer.StartStaticAsync(Published.WebRoot);

        // The router's OnNavigateAsync is handed the path with its query and fragment: a link with either still loads the
        // lazy assemblies before routing. Each link is opened by a browser of its own, as a link followed from outside the
        // app is.
        foreach (var path in new[] { "pdf?page=1", "Pdf#top" })
        {
            await using var session = await BrowserSession.OpenAsync(engine);

            await session.Page.GotoAsync(server.Url.TrimEnd('/') + "/" + path);
            await session.WaitForAsync("() => (document.querySelector('#pdf-ready .bit-pdv')?.textContent ?? '').includes('Lazy PDF')",
                                       $"The document did not open at /{path}");

            session.AssertNoErrors($"The lazy Pdf app deep-linked at /{path} in {engine}");
        }
    }

    // Until a request matching it was made: a script is imported on the first call into it, after the render the page was
    // waited for.
    private static async Task<bool> RequestedAsync(ConcurrentQueue<string> requested, string url)
    {
        for (var waited = 0; waited < 30_000; waited += 100)
        {
            if (requested.Any(r => r.Contains(url, StringComparison.Ordinal))) return true;
            await Task.Delay(100);
        }

        return false;
    }

    /// <summary>
    /// What the Pdf package costs the trimmed app, part by part: each file's bytes and those of the Brotli copy the publish
    /// wrote of it, and whether the app downloads it as it starts or once the document opens - the script on first use.
    /// </summary>
    public static List<LazyPackagePart> MeasurePdfPackage(PublishResult publish)
        => LazyPackageParts.Measure(publish, Pdf, "styles/bit.blazorui.extras.pdf.css", "document", Compression);
}
