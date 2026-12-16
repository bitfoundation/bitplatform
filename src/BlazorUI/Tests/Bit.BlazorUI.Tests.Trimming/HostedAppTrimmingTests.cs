using System.Globalization;
using System.IO.Compression;
using System.Text.RegularExpressions;
using Bit.BlazorUI.Build;
using Bit.BlazorUI.Tests.Trimming.Infrastructure;

namespace Bit.BlazorUI.Tests.Trimming;

/// <summary>
/// The trimming of a Blazor Web App whose WebAssembly client has a service worker: Bit.BlazorUI.Tests.Trimming.Hosted. The
/// client writes service-worker-assets.js during its own publish, from the packages' full bundles and every vendored file,
/// and the server trims afterwards - so what a service worker is told to install is right only where the server's publish
/// rewrote the list to match what it serves (#13907) - the client served at the root, or under a base path of its own. And
/// the same client published on its own, a standalone PWA, whose manifest the SDK writes after the trimming, with nothing to
/// rewrite.
/// </summary>
/// <remarks>
/// Whether a publish rewrote the manifest is read off the task's own line in the build output, and asserted either way.
/// Positively, so that a fixture that stopped producing the mismatch - a client trimming like its server - fails rather
/// than pass over a manifest nobody had to touch; negatively, so that a manifest with nothing wrong in it is not rewritten
/// into a new version that makes every installed app download its precache again.
/// </remarks>
[TestClass]
public sealed class HostedAppTrimmingTests
{
    private const string ScriptBundle = "_content/Bit.BlazorUI/scripts/bit.blazorui.js";
    private const string StyleBundle = "_content/Bit.BlazorUI/styles/bit.blazorui.css";
    private const string Leaflet = "_content/Bit.BlazorUI.Extras/leaflet/";
    private const string Modules = "_content/Bit.BlazorUI/scripts/modules/";

    private static PublishResult Bundles => Publisher.Publish(Publisher.Hosted, "BitBlazorUITrimAssets=true");

    private static PublishResult Lazy => Publisher.Publish(Publisher.Hosted, "BitBlazorUITrimAssets=true", "BitBlazorUILazyScripts=true");

    private static PublishResult Standalone => Publisher.Publish(Publisher.HostedClient);

    // The client served under a base path of its own (its StaticWebAssetBasePath), which the SDK writes every URL of its
    // manifest under. Only the client reads the property.
    private const string ClientBasePath = "app";

    private static PublishResult UnderABasePath => Publisher.Publish(Publisher.Hosted, "BitBlazorUITrimAssets=true", $"BitTrimmingClientBasePath={ClientBasePath}");

    [TestMethod]
    public void TheServiceWorkerShouldListTheBundlesTheServerTrimmedAndNotTheFilesItLeftOut()
    {
        var publish = Bundles;
        publish.AssertSucceeded();

        // The client listed the full bundles and the Extras' vendored files; the server serves trimmed bundles and none of
        // those files - so both halves of the rewrite have something to do.
        var rewrite = publish.ServiceWorkerRewrite;
        Assert.IsTrue(rewrite is { Dropped: > 0, Rehashed: > 0 }, $"The manifest should have lost entries and taken trimmed hashes, but {Describe(rewrite)}");

        publish.AssertServiceWorkerListsWhatIsServed();

        var (_, assets) = publish.ReadServiceWorkerManifest();
        Assert.IsTrue(assets.ContainsKey(ScriptBundle), "The manifest no longer lists the trimmed script bundle.");
        Assert.IsTrue(assets.ContainsKey(StyleBundle), "The manifest no longer lists the trimmed style bundle.");
        Assert.IsFalse(assets.Keys.Any(url => url.StartsWith(Leaflet, StringComparison.Ordinal)), "The manifest lists Leaflet, which the app does not use.");
    }

    [TestMethod]
    public void ALazyScriptsServiceWorkerShouldListExactlyTheModulesTheServerPublishes()
    {
        var publish = Lazy;
        publish.AssertSucceeded();

        // The client listed every module of the lazy scripts; the server publishes the ones the app can import.
        var rewrite = publish.ServiceWorkerRewrite;
        Assert.IsTrue(rewrite is { Dropped: > 0 }, $"The manifest should have lost the modules the server left out, but {Describe(rewrite)}");

        publish.AssertServiceWorkerListsWhatIsServed();

        var (_, assets) = publish.ReadServiceWorkerManifest();
        Assert.IsFalse(assets.ContainsKey(ScriptBundle), "A lazy app's manifest lists the script bundle.");

        var listed = assets.Keys.Where(url => url.StartsWith(Modules, StringComparison.Ordinal) && url.EndsWith(".js", StringComparison.Ordinal))
                           .Select(url => url[Modules.Length..^".js".Length]).Order(StringComparer.Ordinal).ToList();
        CollectionAssert.AreEqual(publish.PublishedModules("Bit.BlazorUI"), listed, $"The manifest lists the modules {string.Join(", ", listed)}.");
    }

    /// <summary>
    /// A client under a base path of its own has the SDK write every URL of its manifest beneath it - the packages' files
    /// too, <c>app/_content/Bit.BlazorUI/...</c> - while the trimming names those files by the packages' base paths alone.
    /// Matched as the trimming names them, nothing in such a manifest would be found, and it would be published as the
    /// client wrote it, without a warning.
    /// </summary>
    [TestMethod]
    public void AClientUnderABasePathOfItsOwnShouldHaveItsManifestRewrittenAllTheSame()
    {
        var publish = UnderABasePath;
        publish.AssertSucceeded();

        var rewrite = publish.ServiceWorkerRewrite;
        Assert.IsTrue(rewrite is { Dropped: > 0, Rehashed: > 0 }, $"The manifest should have lost entries and taken trimmed hashes, but {Describe(rewrite)}");

        publish.AssertServiceWorkerListsWhatIsServed(ClientBasePath);

        var (_, assets) = publish.ReadServiceWorkerManifest(ClientBasePath);
        Assert.IsTrue(assets.ContainsKey($"{ClientBasePath}/{ScriptBundle}"), "The manifest no longer lists the trimmed script bundle.");
        Assert.IsFalse(assets.Keys.Any(url => url.StartsWith($"{ClientBasePath}/{Leaflet}", StringComparison.Ordinal)), "The manifest lists Leaflet, which the app does not use.");
    }

    [TestMethod]
    public void AStandalonePwaShouldListItsOwnTrimmedFilesWithNothingToRewrite()
    {
        var publish = Standalone;
        publish.AssertSucceeded();

        // The SDK writes this manifest after the trimming, from the trimmed files: here so that an SDK moving the manifest
        // ahead of the trimming - or a change moving the trimming after it - shows up as a manifest that is wrong again.
        Assert.IsNull(publish.ServiceWorkerRewrite, $"A standalone app's manifest was rewritten, where the SDK wrote it from the trimmed files: {Describe(publish.ServiceWorkerRewrite)}");

        publish.AssertServiceWorkerListsWhatIsServed();

        var (_, assets) = publish.ReadServiceWorkerManifest();
        Assert.IsTrue(assets.ContainsKey(ScriptBundle), "The manifest does not list the trimmed script bundle.");
        Assert.IsFalse(assets.Keys.Any(url => url.StartsWith(Leaflet, StringComparison.Ordinal)), "The manifest lists Leaflet, which the app does not use.");
    }

    // The icon stylesheets of Bit.BlazorUI.Icons the client's host page links (Fabric MDL2's and the Material set's), and the
    // four it does not, each with the font it loads.
    private static readonly (string Stylesheet, string Font)[] LinkedIconSets =
    [
        ("styles/bit.blazorui.icons.css", "fonts/FabMDL2."),
        ("styles/bit.blazorui.icons.material.css", "fonts/MaterialSymbolsOutlined."),
    ];

    private static readonly (string Stylesheet, string Font)[] UnlinkedIconSets =
    [
        ("styles/bit.blazorui.icons.fluent.css", "fonts/FluentSystemIcons-Resizable."),
        ("styles/bit.blazorui.icons.phosphor.css", "fonts/Phosphor-Regular."),
        ("styles/bit.blazorui.icons.fontawesome.css", "fonts/FAFree."),
        ("styles/bit.blazorui.icons.bootstrap.css", "fonts/bootstrap-icons."),
    ];

    private const string Icons = "_content/Bit.BlazorUI.Icons/";

    [TestMethod]
    [DataRow("bundles")]
    [DataRow("lazy")]
    [DataRow("standalone")]
    [DataRow("base-path")]
    public void AnIconSetTheAppDoesNotLinkShouldNeitherBePublishedNorListedForTheServiceWorker(string scenario)
    {
        // A fully offline PWA downloads every file its manifest lists as it installs: an icon stylesheet the app links none of,
        // and the font it loads, would be bytes every installation pays for and no page ever uses.
        var publish = Of(scenario);
        publish.AssertSucceeded();
        publish.AssertServiceWorkerListsWhatIsServed(scenario == "base-path" ? ClientBasePath : "");

        var published = PublishedIconFiles(publish);
        var (_, assets) = publish.ReadServiceWorkerManifest(scenario == "base-path" ? ClientBasePath : "");
        var listed = assets.Keys.Where(url => url.Contains(Icons, StringComparison.Ordinal)).Select(url => url[(url.IndexOf(Icons, StringComparison.Ordinal) + Icons.Length)..]).ToList();

        foreach (var (stylesheet, font) in UnlinkedIconSets)
        {
            Assert.IsFalse(published.Any(f => f.StartsWith(stylesheet, StringComparison.Ordinal) || f.StartsWith(font, StringComparison.Ordinal)),
                           $"The publish serves {stylesheet} or its font, which the app links none of: {string.Join(", ", published)}");
            Assert.IsFalse(listed.Any(f => f.StartsWith(stylesheet, StringComparison.Ordinal) || f.StartsWith(font, StringComparison.Ordinal)),
                           $"The service worker is told to install {stylesheet} or its font, which the app links none of: {string.Join(", ", listed)}");
        }

        foreach (var (stylesheet, font) in LinkedIconSets)
        {
            Assert.IsTrue(published.Contains(stylesheet) && published.Any(f => f.StartsWith(font, StringComparison.Ordinal) && f.EndsWith(".woff2", StringComparison.Ordinal)),
                          $"The publish left out {stylesheet} or its font, which the app links: {string.Join(", ", published)}");
            Assert.IsTrue(listed.Contains(stylesheet) && listed.Any(f => f.StartsWith(font, StringComparison.Ordinal)),
                          $"The service worker is not told to install {stylesheet} or its font, which the app links: {string.Join(", ", listed)}");
        }

        // Said where the publish says what it did, once per stylesheet left out - by the server, not by the client it publishes.
        foreach (var (stylesheet, _) in UnlinkedIconSets)
        {
            Assert.AreEqual(1, Regex.Count(publish.Output, $@"Bit\.BlazorUI: Bit\.BlazorUI\.Icons/{Regex.Escape(stylesheet)} -> left out with fonts/"),
                            $"The publish does not say once that it left {stylesheet} out:\n{publish.Output[^Math.Min(publish.Output.Length, 4000)..]}");
        }
    }

    [TestMethod]
    public void AnIconSetABitBlazorUIAssetItemNamesShouldBeKeptWhereTheAppLinksItByNoNameItsCodeHolds()
    {
        // An app putting the link together at run time (a choice of icon set read from a setting) names the stylesheet in an
        // item, as it names a script or a component stylesheet its code does not show.
        var publish = Publisher.Publish(Publisher.Hosted, "BitBlazorUITrimAssets=true", "HostedAssets=bit.blazorui.icons.phosphor.css");
        publish.AssertSucceeded();
        publish.AssertServiceWorkerListsWhatIsServed();

        var published = PublishedIconFiles(publish);
        Assert.IsTrue(published.Contains("styles/bit.blazorui.icons.phosphor.css") && published.Any(f => f.StartsWith("fonts/Phosphor-Regular.", StringComparison.Ordinal)),
                      $"The item did not keep the Phosphor set: {string.Join(", ", published)}");
        Assert.IsFalse(published.Any(f => f.StartsWith("styles/bit.blazorui.icons.fluent.css", StringComparison.Ordinal)), "The item kept a set it does not name.");

        var (_, assets) = publish.ReadServiceWorkerManifest();
        Assert.IsTrue(assets.ContainsKey(Icons + "styles/bit.blazorui.icons.phosphor.css"), "The service worker is not told to install the set the item keeps.");
    }

    [TestMethod]
    public void AnIconSetShouldBePublishedWholeWhereTheTrimmingOfFilesNothingLoadsIsOff()
    {
        // BitBlazorUITrimVendorAssets is the switch for the files nothing the app can run loads: off, every icon set stays.
        var publish = Publisher.Publish(Publisher.Hosted, "BitBlazorUITrimAssets=true", "BitBlazorUITrimVendorAssets=false");
        publish.AssertSucceeded();
        publish.AssertServiceWorkerListsWhatIsServed();

        var published = PublishedIconFiles(publish);
        foreach (var (stylesheet, font) in UnlinkedIconSets.Concat(LinkedIconSets))
        {
            Assert.IsTrue(published.Contains(stylesheet) && published.Any(f => f.StartsWith(font, StringComparison.Ordinal)), $"{stylesheet} or its font was left out with the switch off.");
        }
        Assert.IsFalse(publish.Output.Contains("-> left out with fonts/", StringComparison.Ordinal), "An icon stylesheet was left out with the switch off.");
    }

    [TestMethod]
    public void EveryIconSetShouldBePublishedWhereNoAssemblyOfTheAppIsRead()
    {
        // The scan off and the components named: the App.razor that links an icon stylesheet is compiled into the app's
        // assembly, which nothing reads, so no icon stylesheet can be told unlinked.
        var publish = Publisher.Publish(Publisher.Hosted, "BitBlazorUITrimAssets=true", "BitBlazorUIScan=None", "HostedComponents=BitButton");
        publish.AssertSucceeded();
        publish.AssertServiceWorkerListsWhatIsServed();

        var published = PublishedIconFiles(publish);
        foreach (var (stylesheet, font) in UnlinkedIconSets.Concat(LinkedIconSets))
        {
            Assert.IsTrue(published.Contains(stylesheet) && published.Any(f => f.StartsWith(font, StringComparison.Ordinal)),
                          $"{stylesheet} or its font was left out, though nothing of the app's assemblies was read: {string.Join(", ", published)}");
        }
        Assert.IsFalse(publish.Output.Contains("-> left out with fonts/", StringComparison.Ordinal), "An icon stylesheet was left out where the app's assemblies were not read.");
    }

    [TestMethod]
    public void AnIconFontAStylesheetOfTheAppLoadsShouldBeKept()
    {
        // A stylesheet of the app's own drawing glyphs by codepoint loads the font in an @font-face of its own, and links no
        // icon stylesheet: the font's name keeps the font, whole, and the stylesheet nothing links is still left out.
        var fonts = Path.Combine(Publisher.PackageFolder("Bit.BlazorUI.Icons"), "wwwroot", "fonts");
        var fluentFont = Path.GetFileName(Directory.EnumerateFiles(fonts, "FluentSystemIcons-Resizable.*.woff2").Single());
        var css = Path.Combine(Path.GetTempPath(), "bit-blazorui-trimming", "hosted-app-font", "app-font.css");
        Directory.CreateDirectory(Path.GetDirectoryName(css)!);
        File.WriteAllText(css, $"@font-face {{ font-family: app-icons; src: url('_content/Bit.BlazorUI.Icons/fonts/{fluentFont}') format('woff2'); }}\n.app-add::before {{ font-family: app-icons; content: \"\\F109\"; }}\n");

        var publish = Publisher.Publish(Publisher.Hosted, "BitBlazorUITrimAssets=true", $"HostedScanFiles={css}");
        publish.AssertSucceeded();

        var published = PublishedIconFiles(publish);
        Assert.IsTrue(published.Contains("fonts/" + fluentFont), $"The Fluent font, which a stylesheet of the app loads, was left out: {string.Join(", ", published)}");
        CollectionAssert.AreEqual(File.ReadAllBytes(Path.Combine(fonts, fluentFont)), File.ReadAllBytes(publish.GetAssetPath("Bit.BlazorUI.Icons", "fonts/" + fluentFont)), "The Fluent font the app loads itself was not published whole.");
        Assert.IsFalse(published.Any(f => f.StartsWith("styles/bit.blazorui.icons.fluent.css", StringComparison.Ordinal)), "The Fluent stylesheet, which nothing links, was kept for its font.");
        StringAssert.Contains(publish.Output, $"Bit.BlazorUI: Bit.BlazorUI.Icons/styles/bit.blazorui.icons.fluent.css -> left out, keeping fonts/{fluentFont}, which the app loads itself");
        Assert.IsFalse(published.Any(f => f.StartsWith("styles/bit.blazorui.icons.phosphor.css", StringComparison.Ordinal)), "A set nothing names was kept.");
    }

    [TestMethod]
    public void AnExplicitIconOfASetLeftOutShouldStillNameAnIcon()
    {
        // A codepoint only the Fluent set draws, which the app does not link: the item names an icon of the package all the
        // same, and keeps its name in the sets the app links.
        var assets = PackageAssets.Load(Path.Combine(Publisher.PackageFolder("Bit.BlazorUI.Icons"), "obj", "bit-assets"));
        List<KeyValuePair<string, string>> RulesOf(string stylesheet) => AssetComposer.ReadGlyphs(assets, assets.IconSets.Single(s => s.Bundle == stylesheet)).Rules;

        var linked = LinkedIconSets.SelectMany(s => RulesOf(s.Stylesheet)).SelectMany(r => IconFontSubsetter.Codepoints(r.Value)).ToHashSet();
        var (name, codepoint) = RulesOf("styles/bit.blazorui.icons.fluent.css")
            .SelectMany(r => IconFontSubsetter.Codepoints(r.Value).Select(c => (r.Key, Codepoint: c)))
            .First(g => linked.Contains(g.Codepoint) is false);

        var publish = Publisher.Publish(Publisher.Hosted, "BitBlazorUITrimAssets=true", "BitBlazorUITrimIcons=Explicit", $"HostedIcons=U+{codepoint:X4}");
        publish.AssertSucceeded();

        Assert.IsFalse(publish.Output.Contains("names no icon", StringComparison.Ordinal), $"U+{codepoint:X4}, a glyph of the Fluent set, named no icon.");
        StringAssert.Contains(publish.ReadAsset("Bit.BlazorUI.Icons", "styles/bit.blazorui.icons.css"), $".bit-icon--{name}:", $"{name}, which U+{codepoint:X4} names, was not kept in the Fabric MDL2 set.");
    }

    // The files of Bit.BlazorUI.Icons the publish serves, compressed copies included, relative to the package's folder.
    private static List<string> PublishedIconFiles(PublishResult publish)
    {
        var folder = publish.GetAssetPath("Bit.BlazorUI.Icons", "");
        return Directory.Exists(folder)
            ? [.. Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(folder, f).Replace('\\', '/'))]
            : [];
    }

    [TestMethod]
    [DataRow("bundles")]
    [DataRow("lazy")]
    [DataRow("standalone")]
    [DataRow("base-path")]
    public void TheCompressedCopiesShouldBeTheFilesTheyAreCopiesOf(string scenario)
    {
        var publish = Of(scenario);
        publish.AssertSucceeded();

        // The server picks a copy by the request's Accept-Encoding, so a copy left over from a file the publish replaced is
        // the old file served to every browser. The service worker script's own copies only where the publish rewrote it:
        // the ones the SDK publishes of an untouched one are not this feature's to check.
        var basePath = scenario == "base-path" ? ClientBasePath : "";
        var (_, assets) = publish.ReadServiceWorkerManifest(basePath);
        var files = new List<string> { Path.Combine(basePath, "service-worker-assets.js") };
        if (publish.ServiceWorkerRewrite is not null) files.Add(Path.Combine(basePath, "service-worker.js"));
        files.AddRange(assets.Keys);

        var wrong = new List<string>();
        foreach (var file in files.Select(f => Path.Combine(publish.WebRoot, f.Replace('/', Path.DirectorySeparatorChar))).Where(File.Exists))
        {
            // Read once, and only for a file that has a copy: the list holds every wasm file of the framework.
            byte[]? identity = null;

            foreach (var (extension, decompress) in new (string, Func<Stream, Stream>)[]
            {
                (".gz", stream => new GZipStream(stream, CompressionMode.Decompress)),
                (".br", stream => new BrotliStream(stream, CompressionMode.Decompress)),
            })
            {
                var copy = file + extension;
                if (File.Exists(copy) is false) continue;

                using var content = new MemoryStream();
                using (var stream = decompress(File.OpenRead(copy))) stream.CopyTo(content);

                identity ??= File.ReadAllBytes(file);
                if (content.ToArray().AsSpan().SequenceEqual(identity) is false) wrong.Add($"{Path.GetRelativePath(publish.WebRoot, copy).Replace('\\', '/')} is not {Path.GetFileName(file)} compressed");
            }
        }

        Assert.AreEqual(0, wrong.Count, Summarize(wrong));
    }

    /// <summary>
    /// Every endpoint the server answers with names a file that was published, and describes that file: its length, its
    /// ETag, its integrity. MapStaticAssets answers straight off the endpoints manifest - those headers are written into it
    /// at publish time, not read off the file - so a file swapped without its endpoints is a response with another file's
    /// Content-Length (a truncated or padded download) or integrity (a script the browser refuses to run).
    /// </summary>
    /// <remarks>
    /// A compressed response describes two files, and each value is checked against the right one: Content-Length and the
    /// strong ETag are the compressed file's, while the integrity and a weak ETag are those of the file it decompresses to.
    /// </remarks>
    [TestMethod]
    [DataRow("bundles")]
    [DataRow("lazy")]
    [DataRow("base-path")]
    public void EveryEndpointShouldDescribeTheFileItServes(string scenario)
    {
        var publish = Of(scenario);
        publish.AssertSucceeded();

        var wrong = new List<string>();
        foreach (var endpoint in publish.ReadEndpoints())
        {
            var route = endpoint.GetProperty("Route").GetString();
            var assetFile = endpoint.GetProperty("AssetFile").GetString()!;
            var path = Path.Combine(publish.WebRoot, assetFile.Replace('/', Path.DirectorySeparatorChar));

            if (File.Exists(path) is false)
            {
                wrong.Add($"{route} is served from {assetFile}, which was not published");
                continue;
            }

            var encoded = endpoint.TryGetProperty("Selectors", out var selectors)
                && selectors.EnumerateArray().Any(selector => selector.GetProperty("Name").GetString() == "Content-Encoding");
            var identity = encoded ? path[..^Path.GetExtension(path).Length] : path;

            if (File.Exists(identity) is false)
            {
                wrong.Add($"{route} serves {assetFile} compressed, and the file it decompresses to was not published");
                continue;
            }

            foreach (var header in endpoint.GetProperty("ResponseHeaders").EnumerateArray())
            {
                var name = header.GetProperty("Name").GetString();
                var value = header.GetProperty("Value").GetString()!;

                if (name == "Content-Length" && value != new FileInfo(path).Length.ToString(CultureInfo.InvariantCulture))
                {
                    wrong.Add($"{route} ({assetFile}) answers with Content-Length {value} for a {new FileInfo(path).Length:N0}-byte file");
                }
                else if (name == "ETag")
                {
                    var weak = value.StartsWith("W/", StringComparison.Ordinal);
                    if ((weak ? value[2..] : value) != $"\"{PublishResult.Sha256(weak ? identity : path)}\"") wrong.Add($"{route} ({assetFile}) answers with another file's {(weak ? "weak " : "")}ETag");
                }
            }

            if (endpoint.TryGetProperty("EndpointProperties", out var properties))
            {
                foreach (var property in properties.EnumerateArray())
                {
                    if (property.GetProperty("Name").GetString() == "integrity" && property.GetProperty("Value").GetString() != $"sha256-{PublishResult.Sha256(identity)}")
                    {
                        wrong.Add($"{route} ({assetFile}) carries another file's integrity");
                    }
                }
            }
        }

        Assert.AreEqual(0, wrong.Count, Summarize(wrong));
    }

    private static PublishResult Of(string scenario) => scenario switch
    {
        "bundles" => Bundles,
        "lazy" => Lazy,
        "standalone" => Standalone,
        "base-path" => UnderABasePath,
        _ => throw new ArgumentOutOfRangeException(nameof(scenario), scenario, null),
    };

    private static string Describe((string Line, int Dropped, int Rehashed)? rewrite) => rewrite is { } r
        ? $"the rewrite was: {r.Line}"
        : "the manifest was never rewritten - either the rewrite did not run, or the client now lists what the server serves and the fixture no longer tests a mismatch";

    /// <summary>The first few of a list of problems, which is enough to act on, and how many there were.</summary>
    private static string Summarize(List<string> wrong) => string.Join("; ", wrong.Take(5)) + (wrong.Count > 5 ? $"; and {wrong.Count - 5} more" : "");
}
