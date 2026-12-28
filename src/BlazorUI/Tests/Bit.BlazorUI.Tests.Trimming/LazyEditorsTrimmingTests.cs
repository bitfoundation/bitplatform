using System.Collections.Concurrent;
using Bit.BlazorUI.Tests.Trimming.Infrastructure;
using Microsoft.Playwright;

namespace Bit.BlazorUI.Tests.Trimming;

/// <summary>
/// The Editors package lazy-loaded (BlazorWebAssemblyLazyLoad), as the Trimming page's "Lazy-loading the Editors package"
/// section sets it up: Bit.BlazorUI.Tests.Trimming.LazyEditors, a trimmed WebAssembly app with the lazy scripts whose
/// editor page, the Bit.BlazorUI.Extras.Editors assembly and the library holding that page are downloaded when the editor
/// opens - nothing of the package registered, since it has nothing to register. What it costs is recorded by
/// <see cref="TrimmedSizeReportTests"/> (<see cref="MeasureEditorsPackage"/>).
/// </summary>
[TestClass]
public sealed class LazyEditorsTrimmingTests
{
    private const string Core = "Bit.BlazorUI";
    private const string Editors = "Bit.BlazorUI.Extras.Editors";

    private static readonly string[] LazyAssemblies = [Editors, "Bit.BlazorUI.Tests.Trimming.LazyEditors.Pages"];

    public static PublishResult Published => Publisher.Publish(Publisher.LazyEditors);

    [TestMethod]
    public void TheEditorsAssemblyShouldBeLoadedOnlyWhenTheEditorOpens()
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

        // The core is what the app starts with - BitSortable, which BitBlockEditor drags its blocks on, included - and
        // Extras is nowhere: the Editors package does not reference it.
        CollectionAssert.Contains(eager, "Bit.BlazorUI.wasm");
        Assert.IsNull(Published.FindFrameworkAssembly("Bit.BlazorUI.Extras"), "The publish carries Bit.BlazorUI.Extras, which nothing of the app references.");
    }

    [TestMethod]
    public void ALazyEditorsAssemblyShouldStillBringItsStylesAndScripts()
    {
        Published.AssertSucceeded();

        CollectionAssert.AreEquivalent(new[] { "BitBlockEditor", "BitMarkdownEditor", "BitMarkdownViewer", "BitRichTextEditor" }, Published.KeptStyles(Editors),
                                       $"The Editors stylesheet keeps {string.Join(", ", Published.KeptStyles(Editors))}.");

        var modules = Published.PublishedModules(Editors);
        foreach (var expected in new[] { "BitRichTextEditor", "BitBlockEditor", "BitMarkdownEditor" })
        {
            CollectionAssert.Contains(modules, expected, $"The lazy scripts left out {expected}: {string.Join(", ", modules)}");
        }

        // BitBlockEditor's script registers its lists with BitSortable's browser layer, a script of the core: the core's
        // lazy scripts keep it, though the app renders no BitSortable.
        CollectionAssert.Contains(Published.PublishedModules(Core), "BitSortable", "The core's lazy scripts left out BitSortable, which BitBlockEditor's script calls.");

        Assert.IsFalse(Published.HasAsset(Editors, "scripts/bit.blazorui.extras.editors.js"), "The Editors bundle was published in lazy mode.");
        Assert.IsFalse(Published.BootInitializers().Any(i => i.Contains("/Bit.BlazorUI.Extras.Editors/", StringComparison.Ordinal)),
                       $"Blazor is told to import an initializer of the Editors package: {string.Join(", ", Published.BootInitializers())}");
    }

    [TestMethod]
    [DynamicData(nameof(BrowserSession.Engines), typeof(BrowserSession))]
    public async Task TheEditorShouldDownloadTheEditorsPackageWhenItOpensAndWork(string engine)
    {
        await using var session = await BrowserSession.OpenAsync(engine);
        Published.AssertSucceeded();

        var requested = new ConcurrentQueue<string>();
        session.Page.Request += (_, request) => requested.Enqueue(request.Url);

        await using var server = await AppServer.StartStaticAsync(Published.WebRoot);
        var page = session.Page;

        await page.GotoAsync(server.Url);
        await page.WaitForSelectorAsync("#home-ready .bit-tfl", new() { Timeout = 90_000 });

        Assert.IsFalse(requested.Any(r => r.Contains("/_framework/Bit.BlazorUI.Extras.Editors", StringComparison.Ordinal)), "The Editors assembly was downloaded before the editor opened.");
        Assert.IsFalse(requested.Any(r => r.Contains("/_content/Bit.BlazorUI.Extras.Editors/scripts/", StringComparison.Ordinal)),
                       $"An Editors script was imported before the editor opened: {string.Join(", ", requested.Where(r => r.Contains("/scripts/", StringComparison.Ordinal)))}");

        await page.GetByRole(AriaRole.Link, new() { Name = "Open the editor" }).ClickAsync();
        await session.WaitForAsync("() => !!document.querySelector('#edit-ready .bit-mdv')", "The editor did not open");

        // The params object the app's BitParams lists by its name alone is made once the viewer asks for it.
        Assert.AreEqual(1, await page.Locator("#edit-ready > .bit-mdv.app-viewer").CountAsync(), "The Markdown viewer did not take the params object the app's BitParams makes for it.");

        var file = "/_framework/" + Path.GetFileName(LazyPackageParts.RequireFrameworkAssembly(Published, Editors));
        Assert.IsTrue(requested.Any(r => r.Contains(file, StringComparison.Ordinal)), "The Editors assembly was not downloaded when the editor opened.");

        // Each of the four is there - the page's own, as the Markdown editor renders a viewer of its own for its preview - the
        // viewer showing the Markdown it was given, and the rich text editor's script set up its editable area.
        foreach (var root in new[] { ".bit-rte", ".bit-bke", ".bit-mde", ".bit-mdv" })
        {
            Assert.AreEqual(1, await page.Locator($"#edit-ready > {root}").CountAsync(), $"No {root} on the page.");
        }
        Assert.AreEqual("Lazy Markdown", (await page.Locator("#edit-ready > .bit-mdv h1").TextContentAsync())?.Trim());
        await session.WaitForAsync("() => !!document.querySelector('#edit-ready .bit-rte [contenteditable=\"true\"]')",
                                   "BitRichTextEditor did not set up its editable area");
        Assert.IsTrue(await RequestedAsync(requested, "/_content/Bit.BlazorUI.Extras.Editors/scripts/modules/BitRichTextEditor.js"), "The rich text editor's module was not imported.");

        // The block editor's script is set up as it first renders, and it uses BitSortable's browser layer, a script of
        // the core no BitSortable on the page imports: the loader imports it with the block editor's.
        Assert.IsTrue(await RequestedAsync(requested, "/_content/Bit.BlazorUI.Extras.Editors/scripts/modules/BitBlockEditor.js"), "The block editor's module was not imported.");
        Assert.IsTrue(await RequestedAsync(requested, "/_content/Bit.BlazorUI/scripts/modules/BitSortable.js"), "BitSortable's module, which the block editor's script uses, was not imported.");

        await session.AssertEveryComponentIsStyledAsync(Published, Core, Editors);

        session.AssertNoErrors($"The lazy-loaded Editors app in {engine}");
    }

    [TestMethod]
    [DynamicData(nameof(BrowserSession.Engines), typeof(BrowserSession))]
    public async Task ADeepLinkToTheEditorShouldLoadTheEditorsPackage(string engine)
    {
        Published.AssertSucceeded();

        await using var server = await AppServer.StartStaticAsync(Published.WebRoot);

        // The router's OnNavigateAsync is handed the path with its query and fragment: a link with either still loads the
        // lazy assemblies before routing. Each link is opened by a browser of its own, as a link followed from outside the
        // app is.
        foreach (var path in new[] { "edit?draft=1", "Edit#top" })
        {
            await using var session = await BrowserSession.OpenAsync(engine);

            await session.Page.GotoAsync(server.Url.TrimEnd('/') + "/" + path);
            await session.WaitForAsync("() => (document.querySelector('#edit-ready > .bit-mdv h1')?.textContent ?? '').includes('Lazy Markdown')",
                                       $"The editor did not open at /{path}");

            session.AssertNoErrors($"The lazy Editors app deep-linked at /{path} in {engine}");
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
    /// What the Editors package costs the trimmed app, part by part: each file's bytes and those of the Brotli copy the
    /// publish wrote of it, and whether the app downloads it as it starts or once the editor opens - the scripts on first use.
    /// </summary>
    public static List<LazyPackagePart> MeasureEditorsPackage(PublishResult publish)
        => LazyPackageParts.Measure(publish, Editors, "styles/bit.blazorui.extras.editors.css", "editor");
}
