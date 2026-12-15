using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Bit.BlazorUI.Build;
using Bit.BlazorUI.Tests.Trimming.Infrastructure;

namespace Bit.BlazorUI.Tests.Trimming;

/// <summary>
/// The trimming of a publish ILLink does not touch - a Blazor Web App's server, rendering Fixture's Main.razor
/// interactively - which reads the app's assemblies for the library types they reference (BitBlazorUIScan) and the
/// untrimmed library assemblies for everything those reach.
/// </summary>
[TestClass]
public sealed class ServerAppTrimmingTests
{
    private const string Core = "Bit.BlazorUI";
    private const string Extras = "Bit.BlazorUI.Extras";
    private const string AI = "Bit.BlazorUI.AI";
    private const string Legacy = "Bit.BlazorUI.Legacy";
    private const string Icons = "Bit.BlazorUI.Icons";
    private const string FluentIcons = "Bit.BlazorUI.Icons.Fluent";
    private const string MaterialIcons = "Bit.BlazorUI.Icons.Material";
    private const string PhosphorIcons = "Bit.BlazorUI.Icons.Phosphor";
    private const string FontAwesomeIcons = "Bit.BlazorUI.Icons.FontAwesome";
    private const string BootstrapIcons = "Bit.BlazorUI.Icons.Bootstrap";

    private static PublishResult Trimmed => Publisher.Publish(Publisher.Fixture, "BitBlazorUITrimAssets=true", "BitBlazorUITrimIcons=true");

    [TestMethod]
    public void AServerAppShouldPublishTheFullBundlesUnlessItAsksForTheTrimming()
    {
        var publish = Publisher.Publish(Publisher.Fixture);
        publish.AssertSucceeded();

        // The trimming only ever runs where its switch is on, which a server app turns on itself.
        foreach (var (package, bundle) in new[] { (Core, "scripts/bit.blazorui.js"), (Core, "styles/bit.blazorui.css"), (Extras, "styles/bit.blazorui.extras.css"), (AI, "styles/bit.blazorui.ai.css"), (Icons, "styles/bit.blazorui.icons.css"), (FluentIcons, FluentStylesheet), (MaterialIcons, MaterialStylesheet), (PhosphorIcons, PhosphorStylesheet), (FontAwesomeIcons, FontAwesomeStylesheet), (BootstrapIcons, BootstrapStylesheet) })
        {
            CollectionAssert.AreEqual(File.ReadAllBytes(Path.Combine(Publisher.PackageFolder(package), "wwwroot", bundle.Replace('/', Path.DirectorySeparatorChar))),
                                      File.ReadAllBytes(publish.GetAssetPath(package, bundle)),
                                      $"{package}/{bundle} was changed by a publish that did not ask for the trimming.");
        }

        Assert.IsTrue(Directory.Exists(publish.GetAssetPath(Legacy, "pdf.js")), "A vendor folder was left out of a publish that did not ask for the trimming.");
    }

    [TestMethod]
    public void TheStylesheetsShouldBeThoseOfTheRenderedComponentsAlone()
    {
        Trimmed.AssertSucceeded();

        CollectionAssert.AreEqual(new[] { "BitButton", "BitDropdown", "BitTextField", "BitTooltip", "BitIcon", "BitText" }, Trimmed.KeptStyles(Core));
        CollectionAssert.AreEqual(new[] { "BitErrorBoundary" }, Trimmed.KeptStyles(Extras));
        CollectionAssert.AreEqual(new[] { "BitAiCopyButton" }, Trimmed.KeptStyles(AI));
        CollectionAssert.AreEqual(Array.Empty<string>(), Trimmed.KeptStyles(Legacy));

        // Every variant of the core bundle keeps the same components: they differ in their theme, never in their parts.
        foreach (var bundle in new[] { "styles/bit.blazorui.fluent.css", "styles/bit.blazorui.fluent-dark.css", "styles/bit.blazorui.fluent-light.css" })
        {
            CollectionAssert.AreEqual(Trimmed.KeptStyles(Core), Trimmed.KeptStyles(Core, bundle), bundle);
        }
    }

    [TestMethod]
    public void TheScriptsShouldBeThoseTheRenderedComponentsCanReach()
    {
        Trimmed.AssertSucceeded();
        var scripts = Trimmed.KeptScripts(Core);

        // What the components call into, what those scripts use, what every bundle has - and what the app's own script
        // (wwwroot/scripts/fixture.js) calls through window.BitBlazorUI, which nothing of its .NET code names.
        foreach (var expected in new[] { "general", "Utils.Keys", "BitTextField", "Utils.Escape", "Callouts", "Callouts.Registry", "Utils.Tooltips", "Utils.Focus", "PageVisibility" })
        {
            CollectionAssert.Contains(scripts, expected, $"The trimmed core script is missing {expected}.");
        }

        // What no component of the app reaches - nor the services AddBitBlazorUIServices registers, which the app never
        // asks for: the modal's and the snack bars' scripts, the theme's (no bit-theme attribute is written anywhere).
        foreach (var unexpected in new[] { "BitScrollablePane", "BitSwiper", "BitSplitter", "BitFileUpload", "SnackBars", "BitTheme", "BitPivot", "Stickies" })
        {
            CollectionAssert.DoesNotContain(scripts, unexpected, $"The trimmed core script keeps {unexpected}, which nothing the app renders uses.");
        }

        CollectionAssert.AreEqual(Array.Empty<string>(), Trimmed.KeptScripts(Legacy));

        // The copy button's script, named by its interop identifier, and none of the AI scripts of the components the app
        // does not render.
        CollectionAssert.AreEqual(new[] { "BitAiCopyButton" }, Trimmed.KeptScripts(AI));
    }

    [TestMethod]
    public void EveryTrimmedBundleShouldBeItsPiecesInTheFullBundlesOrder()
    {
        Trimmed.AssertSucceeded();

        foreach (var package in new[] { Core, Extras, AI, Legacy })
        {
            Trimmed.AssertScriptsAreThePiecesInOrder(package);
            Trimmed.AssertStylesAreThePiecesInOrder(package);
        }
    }

    [TestMethod]
    public void TheIconsShouldBeTheOnesTheCodeNames()
    {
        Trimmed.AssertSucceeded();
        var css = Trimmed.ReadAsset(Icons, "styles/bit.blazorui.icons.css");

        // BitIconName.Add is a const, so the name is a literal of the app's own code; nothing names Airplane. (Not Delete,
        // which the string table of the AI package - BitAiStrings, reached from every AI component - names as a word.)
        StringAssert.Contains(css, ".bit-icon--Add::before");
        Assert.IsFalse(css.Contains(".bit-icon--Airplane::before"), "A glyph nothing names was kept.");
        StringAssert.Contains(css, "@font-face");

        // A name the code does not carry - read out of data - is kept by naming it in the csproj.
        var named = Publisher.Publish(Publisher.Fixture, "BitBlazorUITrimAssets=true", "BitBlazorUITrimIcons=true", "FixtureIcons=Airplane");
        named.AssertSucceeded();
        StringAssert.Contains(named.ReadAsset(Icons, "styles/bit.blazorui.icons.css"), ".bit-icon--Airplane::before");
    }

    [TestMethod]
    public void TheIconFontShouldHoldTheGlyphsOfTheIconsKeptAndNothingElse()
    {
        // The default (BitBlazorUITrimIconFont Auto) cuts it on Node.js, which this machine has.
        Trimmed.AssertSucceeded();
        StringAssert.Contains(Trimmed.Output, "Bit.BlazorUI: Bit.BlazorUI.Icons/fonts/FabMDL2.4.66.woff2 -> ");
        AssertTheFontDrawsTheStylesheetsGlyphs(Trimmed);
    }

    [TestMethod]
    public void TheFluentGlyphsShouldBeThoseOfTheIconsKeptAndTheirFontCutDownToThem()
    {
        // The same BitIconName names, read off the same code: BitIconName.Add, and the ones the rendered components draw
        // themselves (BitDropdown's ChevronRight) - each that Bit.BlazorUI.Icons.Fluent re-draws, and nothing else.
        Trimmed.AssertSucceeded();

        var kept = KeptGlyphs(Trimmed).Select(g => g.Name).ToHashSet();
        var fluent = KeptGlyphs(Trimmed, Fluent).Select(g => g.Name).Distinct().ToList();
        CollectionAssert.AreEquivalent(FluentRules.Keys.Where(kept.Contains).ToList(), fluent);
        CollectionAssert.IsSubsetOf(new[] { "Add", "ChevronRight" }, fluent);
        CollectionAssert.DoesNotContain(fluent, "Airplane");

        StringAssert.Contains(Trimmed.ReadAsset(FluentIcons, FluentStylesheet), "@font-face");
        StringAssert.Contains(Trimmed.Output, $"Bit.BlazorUI: {FluentIcons}/{FluentStylesheet} -> {fluent.Count} of {FluentRules.Count} ");
        StringAssert.Contains(Trimmed.Output, $"Bit.BlazorUI: {FluentIcons}/{FluentFont} -> {fluent.Count} of {FluentRules.Count} ");
        AssertTheFontDrawsTheStylesheetsGlyphs(Trimmed, Fluent);
    }

    [TestMethod]
    public void AnExplicitListShouldKeepTheFluentGlyphsOfTheIconsItNames()
    {
        // The publish of AnExplicitListShouldBeTheWholeOfTheIconsKept: Delete by its name and Accept by its FabMDL2 codepoint,
        // both re-drawn by Bit.BlazorUI.Icons.Fluent, regular and filled, on .NET.
        var publish = Publisher.Publish(Publisher.Fixture, "BitBlazorUITrimIcons=Explicit", "BitBlazorUITrimIconFont=DotNet", "FixtureIcons=Delete|U+E8FB");
        publish.AssertSucceeded();

        var fluent = KeptGlyphs(publish, Fluent);
        CollectionAssert.AreEquivalent(new[] { "Accept", "Delete" }, fluent.Select(g => g.Name).Distinct().ToList());
        CollectionAssert.AreEquivalent(FluentRules["Accept"].Concat(FluentRules["Delete"]).ToList(), fluent.Select(g => g.Codepoint).ToList());
        StringAssert.Contains(publish.Output, $"Bit.BlazorUI: {FluentIcons}/{FluentFont} -> 2 of ");
        AssertTheFontDrawsTheStylesheetsGlyphs(publish, Fluent);
    }

    [TestMethod]
    public void TheMaterialGlyphsShouldBeThoseOfTheIconsKeptAndTheirFontCutDownToThem()
    {
        // BitIconName.Add and Home, and the dropdown's own ChevronRight: each that Bit.BlazorUI.Icons.Material re-draws.
        Trimmed.AssertSucceeded();

        var kept = KeptGlyphs(Trimmed).Select(g => g.Name).ToHashSet();
        var material = KeptGlyphs(Trimmed, Material).Select(g => g.Name).Distinct().ToList();
        CollectionAssert.AreEquivalent(MaterialRules.Keys.Where(kept.Contains).ToList(), material);
        CollectionAssert.IsSubsetOf(new[] { "Add", "Home", "ChevronRight" }, material);
        CollectionAssert.DoesNotContain(material, "Airplane");

        StringAssert.Contains(Trimmed.ReadAsset(MaterialIcons, MaterialStylesheet), "@font-face");
        StringAssert.Contains(Trimmed.Output, $"Bit.BlazorUI: {MaterialIcons}/{MaterialStylesheet} -> {material.Count} of {MaterialRules.Count} ");
        StringAssert.Contains(Trimmed.Output, $"Bit.BlazorUI: {MaterialIcons}/{MaterialFont} -> {material.Count} of {MaterialRules.Count} ");
        AssertTheFontDrawsTheStylesheetsGlyphs(Trimmed, Material);
    }

    [TestMethod]
    public void AnExplicitListShouldKeepTheMaterialGlyphsOfTheIconsItNames()
    {
        // Delete's filled glyph sits in plane 16, which the .NET cut writes to a format 12 cmap.
        var publish = Publisher.Publish(Publisher.Fixture, "BitBlazorUITrimIcons=Explicit", "BitBlazorUITrimIconFont=DotNet", "FixtureIcons=Delete|U+E8FB");
        publish.AssertSucceeded();

        var material = KeptGlyphs(publish, Material);
        CollectionAssert.AreEquivalent(new[] { "Accept", "Delete" }, material.Select(g => g.Name).Distinct().ToList());
        CollectionAssert.AreEquivalent(MaterialRules["Accept"].Concat(MaterialRules["Delete"]).ToList(), material.Select(g => g.Codepoint).ToList());
        Assert.IsTrue(material.Any(g => g.Codepoint > 0xFFFF), "Delete's filled glyph was not kept.");
        StringAssert.Contains(publish.Output, $"Bit.BlazorUI: {MaterialIcons}/{MaterialFont} -> 2 of ");
        AssertTheFontDrawsTheStylesheetsGlyphs(publish, Material);
    }

    [TestMethod]
    public void ThePhosphorGlyphsShouldBeThoseOfTheIconsKeptAndTheirFontCutDownToThem()
    {
        // BitIconName.Add and Home, and the dropdown's own ChevronRight: each that Bit.BlazorUI.Icons.Phosphor re-draws.
        Trimmed.AssertSucceeded();

        var kept = KeptGlyphs(Trimmed).Select(g => g.Name).ToHashSet();
        var phosphor = KeptGlyphs(Trimmed, Phosphor).Select(g => g.Name).Distinct().ToList();
        CollectionAssert.AreEquivalent(PhosphorRules.Keys.Where(kept.Contains).ToList(), phosphor);
        CollectionAssert.IsSubsetOf(new[] { "Add", "Home", "ChevronRight" }, phosphor);
        CollectionAssert.DoesNotContain(phosphor, "Airplane");

        StringAssert.Contains(Trimmed.ReadAsset(PhosphorIcons, PhosphorStylesheet), "@font-face");
        StringAssert.Contains(Trimmed.Output, $"Bit.BlazorUI: {PhosphorIcons}/{PhosphorStylesheet} -> {phosphor.Count} of {PhosphorRules.Count} ");
        StringAssert.Contains(Trimmed.Output, $"Bit.BlazorUI: {PhosphorIcons}/{PhosphorFont} -> {phosphor.Count} of {PhosphorRules.Count} ");
        AssertTheFontDrawsTheStylesheetsGlyphs(Trimmed, Phosphor);
    }

    [TestMethod]
    public void AnExplicitListShouldKeepThePhosphorGlyphsOfTheIconsItNames()
    {
        // Accept, a line icon, has no filled glyph; Delete's sits in plane 16, which the .NET cut writes to a format 12 cmap.
        var publish = Publisher.Publish(Publisher.Fixture, "BitBlazorUITrimIcons=Explicit", "BitBlazorUITrimIconFont=DotNet", "FixtureIcons=Delete|U+E8FB");
        publish.AssertSucceeded();

        var phosphor = KeptGlyphs(publish, Phosphor);
        CollectionAssert.AreEquivalent(new[] { "Accept", "Delete" }, phosphor.Select(g => g.Name).Distinct().ToList());
        CollectionAssert.AreEquivalent(PhosphorRules["Accept"].Concat(PhosphorRules["Delete"]).ToList(), phosphor.Select(g => g.Codepoint).ToList());
        Assert.IsTrue(phosphor.Any(g => g.Codepoint > 0xFFFF), "Delete's filled glyph was not kept.");
        StringAssert.Contains(publish.Output, $"Bit.BlazorUI: {PhosphorIcons}/{PhosphorFont} -> 2 of ");
        AssertTheFontDrawsTheStylesheetsGlyphs(publish, Phosphor);
    }

    [TestMethod]
    public void TheFontAwesomeGlyphsShouldBeThoseOfTheIconsKeptAndTheirFontCutDownToThem()
    {
        // BitIconName.Add and FavoriteStar, and the dropdown's own ChevronRight: each that Bit.BlazorUI.Icons.FontAwesome re-draws.
        Trimmed.AssertSucceeded();

        var kept = KeptGlyphs(Trimmed).Select(g => g.Name).ToHashSet();
        var fontAwesome = KeptGlyphs(Trimmed, FontAwesome).Select(g => g.Name).Distinct().ToList();
        CollectionAssert.AreEquivalent(FontAwesomeRules.Keys.Where(kept.Contains).ToList(), fontAwesome);
        CollectionAssert.IsSubsetOf(new[] { "Add", "FavoriteStar", "ChevronRight" }, fontAwesome);
        CollectionAssert.DoesNotContain(fontAwesome, "Airplane");

        var css = Trimmed.ReadAsset(FontAwesomeIcons, FontAwesomeStylesheet);
        StringAssert.Contains(css, "@font-face");
        StringAssert.StartsWith(css.TrimStart('\uFEFF'), "/*! Font Awesome Free ", "The trimmed stylesheet lost Font Awesome Free's attribution.");
        StringAssert.Contains(Trimmed.Output, $"Bit.BlazorUI: {FontAwesomeIcons}/{FontAwesomeStylesheet} -> {fontAwesome.Count} of {FontAwesomeRules.Count} ");
        StringAssert.Contains(Trimmed.Output, $"Bit.BlazorUI: {FontAwesomeIcons}/{FontAwesomeFont} -> {fontAwesome.Count} of {FontAwesomeRules.Count} ");
        AssertTheFontDrawsTheStylesheetsGlyphs(Trimmed, FontAwesome);
    }

    [TestMethod]
    public void AnExplicitListShouldKeepTheFontAwesomeGlyphsOfTheIconsItNames()
    {
        // Accept has its Solid glyph alone; FavoriteStar's Regular one sits in plane 16, which the .NET cut writes to a format 12 cmap.
        var publish = Publisher.Publish(Publisher.Fixture, "BitBlazorUITrimIcons=Explicit", "BitBlazorUITrimIconFont=DotNet", "FixtureIcons=FavoriteStar|U+E8FB");
        publish.AssertSucceeded();

        var fontAwesome = KeptGlyphs(publish, FontAwesome);
        CollectionAssert.AreEquivalent(new[] { "Accept", "FavoriteStar" }, fontAwesome.Select(g => g.Name).Distinct().ToList());
        CollectionAssert.AreEquivalent(FontAwesomeRules["Accept"].Concat(FontAwesomeRules["FavoriteStar"]).ToList(), fontAwesome.Select(g => g.Codepoint).ToList());
        Assert.IsTrue(fontAwesome.Any(g => g.Codepoint > 0xFFFF), "FavoriteStar's Regular glyph was not kept.");
        StringAssert.Contains(publish.Output, $"Bit.BlazorUI: {FontAwesomeIcons}/{FontAwesomeFont} -> 2 of ");
        AssertTheFontDrawsTheStylesheetsGlyphs(publish, FontAwesome);
    }

    [TestMethod]
    public void TheBootstrapGlyphsShouldBeThoseOfTheIconsKeptAndTheirFontCutDownToThem()
    {
        // BitIconName.Add, Suitcase and Home, and the dropdown's own ChevronRight: each that Bit.BlazorUI.Icons.Bootstrap re-draws.
        Trimmed.AssertSucceeded();

        var kept = KeptGlyphs(Trimmed).Select(g => g.Name).ToHashSet();
        var bootstrap = KeptGlyphs(Trimmed, Bootstrap).Select(g => g.Name).Distinct().ToList();
        CollectionAssert.AreEquivalent(BootstrapRules.Keys.Where(kept.Contains).ToList(), bootstrap);
        CollectionAssert.IsSubsetOf(new[] { "Add", "Suitcase", "Home", "ChevronRight" }, bootstrap);
        CollectionAssert.DoesNotContain(bootstrap, "Airplane");

        var css = Trimmed.ReadAsset(BootstrapIcons, BootstrapStylesheet);
        StringAssert.Contains(css, "@font-face");
        StringAssert.StartsWith(css.TrimStart('\uFEFF'), "/*! Bootstrap Icons v", "The trimmed stylesheet lost Bootstrap Icons' license notice.");
        StringAssert.Contains(Trimmed.Output, $"Bit.BlazorUI: {BootstrapIcons}/{BootstrapStylesheet} -> {bootstrap.Count} of {BootstrapRules.Count} ");
        StringAssert.Contains(Trimmed.Output, $"Bit.BlazorUI: {BootstrapIcons}/{BootstrapFont} -> {bootstrap.Count} of {BootstrapRules.Count} ");
        AssertTheFontDrawsTheStylesheetsGlyphs(Trimmed, Bootstrap);
    }

    [TestMethod]
    public void AnExplicitListShouldKeepTheBootstrapGlyphsOfTheIconsItNames()
    {
        // Accept has its outline alone; Home's -fill glyph sits in plane 16, which the .NET cut writes to a format 12 cmap.
        var publish = Publisher.Publish(Publisher.Fixture, "BitBlazorUITrimIcons=Explicit", "BitBlazorUITrimIconFont=DotNet", "FixtureIcons=Home|U+E8FB");
        publish.AssertSucceeded();

        var bootstrap = KeptGlyphs(publish, Bootstrap);
        CollectionAssert.AreEquivalent(new[] { "Accept", "Home" }, bootstrap.Select(g => g.Name).Distinct().ToList());
        CollectionAssert.AreEquivalent(BootstrapRules["Accept"].Concat(BootstrapRules["Home"]).ToList(), bootstrap.Select(g => g.Codepoint).ToList());
        Assert.IsTrue(bootstrap.Any(g => g.Codepoint > 0xFFFF), "Home's filled glyph was not kept.");
        StringAssert.Contains(publish.Output, $"Bit.BlazorUI: {BootstrapIcons}/{BootstrapFont} -> 2 of ");
        AssertTheFontDrawsTheStylesheetsGlyphs(publish, Bootstrap);
    }

    [TestMethod]
    public void WhereNodeJsFailsTheDotNetCutShouldStandIn()
    {
        var publish = Publisher.Publish(Publisher.Fixture, "BitBlazorUITrimAssets=true", "BitBlazorUITrimIcons=true", $"BitBlazorUINodePath={NoNode}");
        publish.AssertSucceeded();

        StringAssert.Contains(publish.Output, "FabMDL2.4.66.woff2 cut down by .NET, since Node.js: ");
        Assert.IsFalse(publish.Output.Contains("BITBLAZORUI006"), "The font was cut, yet the publish warns it was not.");
        AssertTheFontDrawsTheStylesheetsGlyphs(publish);
    }

    [TestMethod]
    public void WhereNoEngineCanCutTheFontItShouldBePublishedWholeAndSaySo()
    {
        var publish = Publisher.Publish(Publisher.Fixture, "BitBlazorUITrimAssets=true", "BitBlazorUITrimIcons=true", "BitBlazorUITrimIconFont=Node", $"BitBlazorUINodePath={NoNode}");
        publish.AssertSucceeded();

        StringAssert.Contains(publish.Output, "BITBLAZORUI006");
        CollectionAssert.AreEqual(File.ReadAllBytes(FullFont), File.ReadAllBytes(publish.GetAssetPath(Icons, Font)), "A font no engine could cut was not published whole.");
        Assert.IsFalse(publish.ReadAsset(Icons, "styles/bit.blazorui.icons.css").Contains(".bit-icon--Airplane::before"), "The stylesheet was published whole along with the font.");
    }

    [TestMethod]
    public void AnExplicitListShouldBeTheWholeOfTheIconsKept()
    {
        // No other trimming and no scan: the list is all Explicit goes on. Delete by its name, Accept by its codepoint - and
        // not Add, which the code names.
        var publish = Publisher.Publish(Publisher.Fixture, "BitBlazorUITrimIcons=Explicit", "BitBlazorUITrimIconFont=DotNet", "FixtureIcons=Delete|U+E8FB");
        publish.AssertSucceeded();

        CollectionAssert.AreEquivalent(new[] { "Delete", "Accept" }, KeptGlyphs(publish).Select(g => g.Name).ToList());
        StringAssert.Contains(publish.Output, "Bit.BlazorUI: Bit.BlazorUI.Icons/fonts/FabMDL2.4.66.woff2 -> 2 of ");
        Assert.IsFalse(publish.Output.Contains("since Node.js"), "BitBlazorUITrimIconFont=DotNet tried Node.js.");
        AssertTheFontDrawsTheStylesheetsGlyphs(publish);

        // Nothing else is trimmed by it.
        CollectionAssert.AreEqual(File.ReadAllBytes(Path.Combine(Publisher.Root, Core, "wwwroot", "styles", "bit.blazorui.css")), File.ReadAllBytes(publish.GetAssetPath(Core, "styles/bit.blazorui.css")));
    }

    [TestMethod]
    public void AnExplicitListShouldTrimTheIconsWhereNothingOfTheAppCanBeRead()
    {
        // The scan reads no assembly of the app (BITBLAZORUI002), so the scripts and stylesheets are published whole - but
        // the list needs nothing read.
        var publish = Publisher.Publish(Publisher.Fixture, "BitBlazorUITrimAssets=true", "BitBlazorUITrimIcons=Explicit", "BitBlazorUITrimIconFont=DotNet", "FixtureIcons=Delete",
                                        $"FixtureScanAssemblies={typeof(PackageAssets).Assembly.Location}");
        publish.AssertSucceeded();

        StringAssert.Contains(publish.Output, "BITBLAZORUI002");
        CollectionAssert.AreEqual(File.ReadAllBytes(Path.Combine(Publisher.Root, Core, "wwwroot", "styles", "bit.blazorui.css")), File.ReadAllBytes(publish.GetAssetPath(Core, "styles/bit.blazorui.css")));
        CollectionAssert.AreEqual(new[] { "Delete" }, KeptGlyphs(publish).Select(g => g.Name).ToList());
        AssertTheFontDrawsTheStylesheetsGlyphs(publish);
    }

    [TestMethod]
    public void AnExplicitModeListingNothingShouldKeepNoIconAndSaySo()
    {
        var publish = Publisher.Publish(Publisher.Fixture, "BitBlazorUITrimIcons=Explicit", "BitBlazorUITrimIconFont=DotNet");
        publish.AssertSucceeded();

        StringAssert.Contains(publish.Output, "BITBLAZORUI007");
        Assert.AreEqual(0, KeptGlyphs(publish).Count);
    }

    [TestMethod]
    public void TheVendorFoldersNothingLoadsShouldBeLeftOut()
    {
        Trimmed.AssertSucceeded();

        foreach (var (package, folder) in new[] { (Legacy, "pdf.js"), (Legacy, "quilljs"), (Legacy, "chart.js"), (Legacy, "marked"), (Extras, "flags"), (Extras, "leaflet"), (Extras, "openlayers") })
        {
            Assert.IsFalse(Directory.Exists(Trimmed.GetAssetPath(package, folder)), $"{package}/{folder} was published though nothing the app runs loads it.");
            Assert.IsFalse(Trimmed.ReadEndpoints().Any(e => e.GetProperty("Route").GetString()!.StartsWith($"_content/{package}/{folder}/", StringComparison.Ordinal)),
                           $"{package}/{folder} still has endpoints.");
        }

        // The packages' own fonts are what their stylesheets load, and stay.
        Assert.IsTrue(Directory.Exists(Trimmed.GetAssetPath(Icons, "fonts")));
        Assert.IsTrue(Directory.Exists(Trimmed.GetAssetPath(FluentIcons, "fonts")));
        Assert.IsTrue(Directory.Exists(Trimmed.GetAssetPath(MaterialIcons, "fonts")));
        Assert.IsTrue(Directory.Exists(Trimmed.GetAssetPath(PhosphorIcons, "fonts")));
        Assert.IsTrue(Directory.Exists(Trimmed.GetAssetPath(FontAwesomeIcons, "fonts")));
        Assert.IsTrue(Directory.Exists(Trimmed.GetAssetPath(BootstrapIcons, "fonts")));
        Assert.IsTrue(Directory.Exists(Trimmed.GetAssetPath(AI, "fonts")), "The glyph font the AI package's stylesheet loads was left out.");
    }

    [TestMethod]
    public void ATrimmedBundleShouldBeServedAtItsOwnUrlWithItsLabel()
    {
        Trimmed.AssertSucceeded();
        var endpoints = Trimmed.ReadEndpoints();
        var length = new FileInfo(Trimmed.GetAssetPath(Core, "styles/bit.blazorui.css")).Length.ToString();

        // The plain route serves the trimmed file - its length is the trimmed one's.
        var plain = endpoints.Single(e => e.GetProperty("Route").GetString() == "_content/Bit.BlazorUI/styles/bit.blazorui.css" && e.GetProperty("Selectors").GetArrayLength() == 0);
        Assert.AreEqual(length, plain.GetProperty("ResponseHeaders").EnumerateArray().Single(h => h.GetProperty("Name").GetString() == "Content-Length").GetProperty("Value").GetString());

        // The fingerprinted one is found through its label, which is what @Assets["_content/Bit.BlazorUI/..."] reads.
        var labelled = endpoints.Where(e => e.GetProperty("EndpointProperties").EnumerateArray()
                                             .Any(p => p.GetProperty("Name").GetString() == "label" && p.GetProperty("Value").GetString() == "_content/Bit.BlazorUI/styles/bit.blazorui.css"))
                                .ToList();
        Assert.IsTrue(labelled.Count > 0, "No endpoint carries the label of the trimmed core stylesheet.");
        Assert.IsTrue(labelled.All(e => e.GetProperty("Route").GetString()!.StartsWith("_content/Bit.BlazorUI/styles/bit.blazorui.", StringComparison.Ordinal)));
    }

    [TestMethod]
    public void WhatTheCsprojNamesShouldBeKeptWhateverTheSignalsSay()
    {
        var publish = Publisher.Publish(Publisher.Fixture, "BitBlazorUITrimAssets=true", "FixtureComponents=BitCard", "FixtureAssets=BitScrollablePane|BitSwiper");
        publish.AssertSucceeded();

        // A component is kept with everything it reaches; a script or a stylesheet by its own name.
        CollectionAssert.Contains(publish.KeptStyles(Core), "BitCard");
        CollectionAssert.Contains(publish.KeptStyles(Core), "BitSwiper");
        CollectionAssert.Contains(publish.KeptScripts(Core), "BitScrollablePane");
        CollectionAssert.Contains(publish.KeptScripts(Core), "BitSwiper");
    }

    [TestMethod]
    public void ANameThatIsNothingOfThePackagesShouldFailThePublish()
    {
        var component = Publisher.Publish(Publisher.Fixture, "BitBlazorUITrimAssets=true", "FixtureComponents=BitNoSuchComponent");
        Assert.AreNotEqual(0, component.ExitCode, "A <BitBlazorUIComponent> naming no type was let through.");
        StringAssert.Contains(component.Output, "<BitBlazorUIComponent Include=\"BitNoSuchComponent\" /> names no type");

        var asset = Publisher.Publish(Publisher.Fixture, "BitBlazorUITrimAssets=true", "FixtureAssets=NoSuchScript");
        Assert.AreNotEqual(0, asset.ExitCode, "A <BitBlazorUIAsset> naming no piece was let through.");
        StringAssert.Contains(asset.Output, "<BitBlazorUIAsset Include=\"NoSuchScript\" /> names no script or component stylesheet");

        var icon = Publisher.Publish(Publisher.Fixture, "BitBlazorUITrimIcons=Explicit", "FixtureIcons=U+0041");
        Assert.AreNotEqual(0, icon.ExitCode, "A <BitBlazorUIIcon> naming no glyph was let through.");
        StringAssert.Contains(icon.Output, "<BitBlazorUIIcon Include=\"U+0041\" /> names no icon of Bit.BlazorUI.Icons, Bit.BlazorUI.Icons.Fluent, Bit.BlazorUI.Icons.Material, Bit.BlazorUI.Icons.Phosphor, Bit.BlazorUI.Icons.FontAwesome, Bit.BlazorUI.Icons.Bootstrap:");
    }

    [TestMethod]
    public void WithNothingToGoOnTheFullBundlesShouldBePublished()
    {
        // The switch on, but the scan off and nothing named: no signal, so nothing is trimmed - never to nothing.
        var publish = Publisher.Publish(Publisher.Fixture, "BitBlazorUITrimAssets=true", "BitBlazorUIScan=None");
        publish.AssertSucceeded();

        CollectionAssert.AreEqual(File.ReadAllBytes(Path.Combine(Publisher.Root, Core, "wwwroot", "styles", "bit.blazorui.css")),
                                  File.ReadAllBytes(publish.GetAssetPath(Core, "styles/bit.blazorui.css")));
    }

    [TestMethod]
    public void NamesOfScriptsOrIconsAloneShouldNotTrimAnything()
    {
        // A list of glyphs or scripts says nothing of the components an app renders: with the scan off and no component
        // named, the names add to nothing, and every bundle is published whole - never trimmed down to the names alone.
        var publish = Publisher.Publish(Publisher.Fixture, "BitBlazorUITrimAssets=true", "BitBlazorUITrimIcons=true", "BitBlazorUIScan=None", "FixtureIcons=Add", "FixtureAssets=BitButton");
        publish.AssertSucceeded();

        foreach (var (package, bundle) in new[] { (Core, "scripts/bit.blazorui.js"), (Core, "styles/bit.blazorui.css"), (Icons, "styles/bit.blazorui.icons.css"), (FluentIcons, FluentStylesheet), (MaterialIcons, MaterialStylesheet), (PhosphorIcons, PhosphorStylesheet), (FontAwesomeIcons, FontAwesomeStylesheet), (BootstrapIcons, BootstrapStylesheet) })
        {
            CollectionAssert.AreEqual(File.ReadAllBytes(Path.Combine(Publisher.PackageFolder(package), "wwwroot", bundle.Replace('/', Path.DirectorySeparatorChar))),
                                      File.ReadAllBytes(publish.GetAssetPath(package, bundle)),
                                      $"{package}/{bundle} was trimmed off names that say nothing of the app's components.");
        }
    }

    [TestMethod]
    [DynamicData(nameof(BrowserSession.Engines), typeof(BrowserSession))]
    public async Task TheTrimmedAppShouldRunInEveryEngine(string engine)
    {
        await using var session = await BrowserSession.OpenAsync(engine);
        Trimmed.AssertSucceeded();

        await using var server = await AppServer.StartPublishedAsync(Trimmed.Directory, "Bit.BlazorUI.Tests.Trimming.Fixture");
        var page = session.Page;

        await page.GotoAsync(server.Url);
        await session.WaitForAsync("() => document.getElementById('fixture-ready')?.hidden === false", "The circuit never rendered the components");

        await session.AssertEveryComponentIsStyledAsync(Trimmed, Core, Extras, AI);

        // Kept for what the app renders, and the rest left out of the very bundle the page loaded.
        Assert.IsTrue(await page.EvaluateAsync<bool>("() => typeof BitBlazorUI.Callouts.toggle === 'function' && typeof BitBlazorUI.Utils.setupTooltip === 'function'"));
        Assert.IsTrue(await page.EvaluateAsync<bool>("() => typeof BitBlazorUI.Swiper === 'undefined' && typeof BitBlazorUI.SnackBars === 'undefined'"));
        Assert.IsTrue(await page.EvaluateAsync<bool>("() => typeof BitBlazorUI.AiCopyButton?.copy === 'function' && typeof BitBlazorUI.AiPromptInput === 'undefined'"));

        // The dropdown's callout opens and closes on Escape.
        await session.OpenAndEscapeCalloutAsync(page.Locator(".bit-drp").First, "BitDropdown");

        // The tooltip shows on the pointer and goes on Escape (Utils.Tooltips, kept for BitTooltip's interop calls).
        await page.Locator(".bit-ttp .bit-ico").First.HoverAsync();
        await session.WaitForAsync("() => { const tip = document.querySelector('.bit-ttp [role=tooltip]'); return !!tip && getComputedStyle(tip).visibility !== 'hidden' && tip.getBoundingClientRect().width > 0; }", "BitTooltip did not show on the pointer");
        await page.Keyboard.PressAsync("Escape");
        await session.WaitForAsync("() => { const tip = document.querySelector('.bit-ttp [role=tooltip]'); return !tip || getComputedStyle(tip).visibility === 'hidden' || tip.getBoundingClientRect().width === 0; }", "Escape did not dismiss the BitTooltip");

        // Typed into the text field, which stays what was typed.
        await page.Locator(".bit-tfl input").First.FillAsync("Ada");
        Assert.AreEqual("Ada", await page.Locator(".bit-tfl input").First.InputValueAsync());

        // The app's own script reaches the script it calls through the global.
        await page.EvaluateAsync("() => window.fixtureDisposeVisibility('nothing-registered')");

        // The icon stylesheet the page loaded has the glyph the code names, and not the one it does not (read off its rules:
        // the core stylesheet draws a few common glyphs of its own).
        var glyphs = await page.EvaluateAsync<bool[]>(@"() => {
            const sheet = [...document.styleSheets].find(s => (s.href || '').includes('bit.blazorui.icons.css'));
            const selectors = [...sheet.cssRules].map(r => r.selectorText || '');
            return ['Add', 'Airplane'].map(name => selectors.some(s => s.includes('.bit-icon--' + name + '::')));
        }");
        Assert.IsTrue(glyphs[0], "The icon stylesheet the page loaded has no rule for the Add glyph the code names.");
        Assert.IsFalse(glyphs[1], "The icon stylesheet the page loaded still has a rule for the Airplane glyph nothing names.");

        // And the glyph is drawn with it.
        var add = await page.EvaluateAsync<string>(@"() => {
            const probe = document.createElement('i');
            probe.className = 'bit-icon bit-icon--Add';
            document.body.appendChild(probe);
            const content = getComputedStyle(probe, '::before').content;
            probe.remove();
            return content;
        }");
        Assert.IsFalse(add is "none" or "normal" or "" or "\"\"", $"The Add glyph the code names is not drawn: {add}");

        // From the font cut down to the icons kept, which loads.
        var fontStatus = await page.EvaluateAsync<string[]>(@"async glyph => {
            try { await document.fonts.load('16px ""Fabric MDL2""', glyph); } catch { }
            return [...document.fonts].filter(f => f.family.replace(/""/g, '') === 'Fabric MDL2').map(f => f.status);
        }", JsonSerializer.Deserialize<string>(add));
        CollectionAssert.Contains(fontStatus, "loaded", $"The icon font did not load in {engine}: {string.Join(", ", fontStatus)}");
        CollectionAssert.DoesNotContain(fontStatus, "error", $"The icon font failed to load in {engine}.");

        // Inside bit-icons="fluent", the same icons are drawn by their Fluent glyphs, from the Fluent font cut down to them:
        // Add, Add under bit-icon-filled, and the dropdown's own ChevronRight.
        var fluent = await page.EvaluateAsync<string[][]>(@"async () => {
            const region = document.querySelector('[bit-icons=fluent]');
            const drawn = [...region.querySelectorAll('.bit-icon--Add'), region.querySelector('.bit-drp .bit-icon--ChevronRight')]
                .map(icon => getComputedStyle(icon, '::before')).map(style => [style.fontFamily, style.content]);
            try { await document.fonts.load('20px ""Fluent System Icons""', drawn.map(d => JSON.parse(d[1])).join('')); } catch { }
            return [...drawn, [...document.fonts].filter(f => f.family.replace(/""/g, '') === 'Fluent System Icons').map(f => f.status)];
        }");
        var expected = new[] { FluentRules["Add"][0], FluentRules["Add"][1], FluentRules["ChevronRight"][0] };
        for (var i = 0; i < expected.Length; i++)
        {
            StringAssert.Contains(fluent[i][0], "Fluent System Icons", $"Icon {i} inside bit-icons=fluent is not drawn from the Fluent font in {engine}: {fluent[i][0]}");
            Assert.AreEqual(char.ConvertFromUtf32(expected[i]), JsonSerializer.Deserialize<string>(fluent[i][1]), $"Icon {i} inside bit-icons=fluent is not its Fluent glyph in {engine}.");
        }
        CollectionAssert.Contains(fluent[^1], "loaded", $"The Fluent icon font did not load in {engine}: {string.Join(", ", fluent[^1])}");

        // Inside bit-icons="material", by their Material Symbols glyphs: Add, Home, and Home's filled glyph from plane 16.
        var material = await page.EvaluateAsync<string[][]>(@"async () => {
            const region = document.querySelector('[bit-icons=material]');
            const drawn = [...region.querySelectorAll('.bit-icon--Add, .bit-icon--Home')]
                .map(icon => getComputedStyle(icon, '::before')).map(style => [style.fontFamily, style.content]);
            try { await document.fonts.load('20px ""bit Material Symbols""', drawn.map(d => JSON.parse(d[1])).join('')); } catch { }
            return [...drawn, [...document.fonts].filter(f => f.family.replace(/""/g, '') === 'bit Material Symbols').map(f => f.status)];
        }");
        var expectedMaterial = new[] { MaterialRules["Add"][0], MaterialRules["Home"][0], MaterialRules["Home"][1] };
        Assert.AreEqual(expectedMaterial.Length + 1, material.Length);
        for (var i = 0; i < expectedMaterial.Length; i++)
        {
            StringAssert.Contains(material[i][0], "bit Material Symbols", $"Icon {i} inside bit-icons=material is not drawn from the Material font in {engine}: {material[i][0]}");
            Assert.AreEqual(char.ConvertFromUtf32(expectedMaterial[i]), JsonSerializer.Deserialize<string>(material[i][1]), $"Icon {i} inside bit-icons=material is not its Material glyph in {engine}.");
        }
        CollectionAssert.Contains(material[^1], "loaded", $"The Material icon font did not load in {engine}: {string.Join(", ", material[^1])}");

        // Inside bit-icons="phosphor", by their Phosphor glyphs: Add, Home, and Home's filled glyph from plane 16.
        var phosphor = await page.EvaluateAsync<string[][]>(@"async () => {
            const region = document.querySelector('[bit-icons=phosphor]');
            const drawn = [...region.querySelectorAll('.bit-icon--Add, .bit-icon--Home')]
                .map(icon => getComputedStyle(icon, '::before')).map(style => [style.fontFamily, style.content]);
            try { await document.fonts.load('20px ""bit Phosphor""', drawn.map(d => JSON.parse(d[1])).join('')); } catch { }
            return [...drawn, [...document.fonts].filter(f => f.family.replace(/""/g, '') === 'bit Phosphor').map(f => f.status)];
        }");
        var expectedPhosphor = new[] { PhosphorRules["Add"][0], PhosphorRules["Home"][0], PhosphorRules["Home"][1] };
        Assert.AreEqual(expectedPhosphor.Length + 1, phosphor.Length);
        for (var i = 0; i < expectedPhosphor.Length; i++)
        {
            StringAssert.Contains(phosphor[i][0], "bit Phosphor", $"Icon {i} inside bit-icons=phosphor is not drawn from the Phosphor font in {engine}: {phosphor[i][0]}");
            Assert.AreEqual(char.ConvertFromUtf32(expectedPhosphor[i]), JsonSerializer.Deserialize<string>(phosphor[i][1]), $"Icon {i} inside bit-icons=phosphor is not its Phosphor glyph in {engine}.");
        }
        CollectionAssert.Contains(phosphor[^1], "loaded", $"The Phosphor icon font did not load in {engine}: {string.Join(", ", phosphor[^1])}");

        // Inside bit-icons="fontawesome", by their Font Awesome glyphs: Add, the outlined FavoriteStar from plane 16 and its Solid one.
        var fontAwesome = await page.EvaluateAsync<string[][]>(@"async () => {
            const region = document.querySelector('[bit-icons=fontawesome]');
            const drawn = [...region.querySelectorAll('.bit-icon--Add, .bit-icon--FavoriteStar')]
                .map(icon => getComputedStyle(icon, '::before')).map(style => [style.fontFamily, style.content]);
            try { await document.fonts.load('20px ""bit FA Free""', drawn.map(d => JSON.parse(d[1])).join('')); } catch { }
            return [...drawn, [...document.fonts].filter(f => f.family.replace(/""/g, '') === 'bit FA Free').map(f => f.status)];
        }");
        var expectedFontAwesome = new[] { FontAwesomeRules["Add"][0], FontAwesomeRules["FavoriteStar"][0], FontAwesomeRules["FavoriteStar"][1] };
        Assert.AreEqual(expectedFontAwesome.Length + 1, fontAwesome.Length);
        for (var i = 0; i < expectedFontAwesome.Length; i++)
        {
            StringAssert.Contains(fontAwesome[i][0], "bit FA Free", $"Icon {i} inside bit-icons=fontawesome is not drawn from the Font Awesome font in {engine}: {fontAwesome[i][0]}");
            Assert.AreEqual(char.ConvertFromUtf32(expectedFontAwesome[i]), JsonSerializer.Deserialize<string>(fontAwesome[i][1]), $"Icon {i} inside bit-icons=fontawesome is not its Font Awesome glyph in {engine}.");
        }
        CollectionAssert.Contains(fontAwesome[^1], "loaded", $"The Font Awesome icon font did not load in {engine}: {string.Join(", ", fontAwesome[^1])}");

        // Inside bit-icons="bootstrap", by their Bootstrap Icons glyphs: Add, Suitcase moved into the private use area, Home and its -fill glyph from plane 16.
        var bootstrap = await page.EvaluateAsync<string[][]>(@"async () => {
            const region = document.querySelector('[bit-icons=bootstrap]');
            const drawn = [...region.querySelectorAll('.bit-icon--Add, .bit-icon--Suitcase, .bit-icon--Home')]
                .map(icon => getComputedStyle(icon, '::before')).map(style => [style.fontFamily, style.content]);
            try { await document.fonts.load('20px ""bit Bootstrap Icons""', drawn.map(d => JSON.parse(d[1])).join('')); } catch { }
            return [...drawn, [...document.fonts].filter(f => f.family.replace(/""/g, '') === 'bit Bootstrap Icons').map(f => f.status)];
        }");
        var expectedBootstrap = new[] { BootstrapRules["Add"][0], BootstrapRules["Suitcase"][0], BootstrapRules["Home"][0], BootstrapRules["Home"][1] };
        Assert.AreEqual(expectedBootstrap.Length + 1, bootstrap.Length);
        for (var i = 0; i < expectedBootstrap.Length; i++)
        {
            StringAssert.Contains(bootstrap[i][0], "bit Bootstrap Icons", $"Icon {i} inside bit-icons=bootstrap is not drawn from the Bootstrap font in {engine}: {bootstrap[i][0]}");
            Assert.AreEqual(char.ConvertFromUtf32(expectedBootstrap[i]), JsonSerializer.Deserialize<string>(bootstrap[i][1]), $"Icon {i} inside bit-icons=bootstrap is not its Bootstrap glyph in {engine}.");
        }
        CollectionAssert.Contains(bootstrap[^1], "loaded", $"The Bootstrap icon font did not load in {engine}: {string.Join(", ", bootstrap[^1])}");

        // The AI package's copy button: its glyph drawn from the package's own font, its script reached on a press.
        await session.AssertAiCopyButtonWorksAsync();

        session.AssertNoErrors($"The trimmed server app in {engine}");
    }

    [TestMethod]
    public void TheTypeNamesScanShouldKeepAtLeastWhatTheTypeReferencesKeep()
    {
        // The coarser mode matches names rather than references: it may keep more, never less.
        var publish = Publisher.Publish(Publisher.Fixture, "BitBlazorUITrimAssets=true", "BitBlazorUIScan=TypeNames");
        publish.AssertSucceeded();
        Trimmed.AssertSucceeded();

        CollectionAssert.IsSubsetOf(Trimmed.KeptStyles(Core), publish.KeptStyles(Core));
        CollectionAssert.IsSubsetOf(Trimmed.KeptScripts(Core), publish.KeptScripts(Core));
        CollectionAssert.DoesNotContain(publish.KeptStyles(Core), "BitSwiper");
        publish.AssertScriptsAreThePiecesInOrder(Core);
        publish.AssertStylesAreThePiecesInOrder(Core);
    }

    [TestMethod]
    public void AScanReadingNothingOfTheAppShouldKeepEverythingAndSaySo()
    {
        // Assemblies none of which references the packages are not the app's: trimming on what they say would leave out
        // every script and stylesheet the app uses.
        var publish = Publisher.Publish(Publisher.Fixture, "BitBlazorUITrimAssets=true", $"FixtureScanAssemblies={typeof(Bit.BlazorUI.Build.PackageAssets).Assembly.Location}");
        publish.AssertSucceeded();

        StringAssert.Contains(publish.Output, "BITBLAZORUI002");
        CollectionAssert.AreEqual(File.ReadAllBytes(Path.Combine(Publisher.Root, Core, "wwwroot", "styles", "bit.blazorui.css")),
                                  File.ReadAllBytes(publish.GetAssetPath(Core, "styles/bit.blazorui.css")));
    }

    [TestMethod]
    public void APublishTrimmedByDotNetShouldTrimTheAssetsWithoutBeingAsked()
    {
        // No BitBlazorUITrimAssets: the .NET trimmer running is what turns it on, as in a WebAssembly project. (ILLink also
        // trims away the pages Blazor finds by reflection here, which is the app's own business - only the switch is
        // checked.)
        var publish = Publisher.Publish(Publisher.Fixture, "FixturePublishTrimmed=true");
        publish.AssertSucceeded();

        StringAssert.Contains(publish.Output, "Bit.BlazorUI: Bit.BlazorUI/styles/bit.blazorui.css -> ");
        Assert.AreNotEqual(new FileInfo(Path.Combine(Publisher.Root, Core, "wwwroot", "styles", "bit.blazorui.css")).Length,
                           new FileInfo(publish.GetAssetPath(Core, "styles/bit.blazorui.css")).Length);
    }

    [TestMethod]
    public void TheMarkupOfTheAppShouldKeepTheScriptsItNeeds()
    {
        // The theme's script reads the bit-theme attributes off the page, which an app may write in a host page the build
        // does not compile; a file the csproj names is read for them like the app's own .html is.
        var page = Path.Combine(Path.GetTempPath(), "bit-blazorui-trimming", "host-page.html");
        Directory.CreateDirectory(Path.GetDirectoryName(page)!);
        File.WriteAllText(page, "<html bit-theme-system bit-theme-persist><body></body></html>");

        var publish = Publisher.Publish(Publisher.Fixture, "BitBlazorUITrimAssets=true", $"FixtureScanFiles={page}");
        publish.AssertSucceeded();

        CollectionAssert.Contains(publish.KeptScripts(Core), "BitTheme");
        CollectionAssert.DoesNotContain(Trimmed.KeptScripts(Core), "BitTheme");
    }

    private const string Font = "fonts/FabMDL2.4.66.woff2";

    private const string FluentStylesheet = "styles/bit.blazorui.icons.fluent.css";

    private static PackageAssets FluentAssets => PackageAssets.Load(Path.Combine(Publisher.PackageFolder(FluentIcons), "obj", "bit-assets"));

    private static string FluentFont => FluentAssets.IconSets.Single().Font!;

    // Each BitIconName Bit.BlazorUI.Icons.Fluent re-draws, with the codepoints of its regular and filled glyphs.
    private static Dictionary<string, List<int>> FluentRules =>
        AssetComposer.ReadGlyphs(FluentAssets, FluentAssets.IconSets.Single()).Rules.ToDictionary(r => r.Key, r => IconFontSubsetter.Codepoints(r.Value));

    private const string MaterialStylesheet = "styles/bit.blazorui.icons.material.css";

    private static PackageAssets MaterialAssets => PackageAssets.Load(Path.Combine(Publisher.PackageFolder(MaterialIcons), "obj", "bit-assets"));

    private static string MaterialFont => MaterialAssets.IconSets.Single().Font!;

    private static Dictionary<string, List<int>> MaterialRules =>
        AssetComposer.ReadGlyphs(MaterialAssets, MaterialAssets.IconSets.Single()).Rules.ToDictionary(r => r.Key, r => IconFontSubsetter.Codepoints(r.Value));

    private const string PhosphorStylesheet = "styles/bit.blazorui.icons.phosphor.css";

    private static PackageAssets PhosphorAssets => PackageAssets.Load(Path.Combine(Publisher.PackageFolder(PhosphorIcons), "obj", "bit-assets"));

    private static string PhosphorFont => PhosphorAssets.IconSets.Single().Font!;

    private static Dictionary<string, List<int>> PhosphorRules =>
        AssetComposer.ReadGlyphs(PhosphorAssets, PhosphorAssets.IconSets.Single()).Rules.ToDictionary(r => r.Key, r => IconFontSubsetter.Codepoints(r.Value));

    private const string FontAwesomeStylesheet = "styles/bit.blazorui.icons.fontawesome.css";

    private static PackageAssets FontAwesomeAssets => PackageAssets.Load(Path.Combine(Publisher.PackageFolder(FontAwesomeIcons), "obj", "bit-assets"));

    private static string FontAwesomeFont => FontAwesomeAssets.IconSets.Single().Font!;

    private static Dictionary<string, List<int>> FontAwesomeRules =>
        AssetComposer.ReadGlyphs(FontAwesomeAssets, FontAwesomeAssets.IconSets.Single()).Rules.ToDictionary(r => r.Key, r => IconFontSubsetter.Codepoints(r.Value));

    private const string BootstrapStylesheet = "styles/bit.blazorui.icons.bootstrap.css";

    private static PackageAssets BootstrapAssets => PackageAssets.Load(Path.Combine(Publisher.PackageFolder(BootstrapIcons), "obj", "bit-assets"));

    private static string BootstrapFont => BootstrapAssets.IconSets.Single().Font!;

    private static Dictionary<string, List<int>> BootstrapRules =>
        AssetComposer.ReadGlyphs(BootstrapAssets, BootstrapAssets.IconSets.Single()).Rules.ToDictionary(r => r.Key, r => IconFontSubsetter.Codepoints(r.Value));

    private static string FullFont => Path.Combine(Publisher.Root, Icons, "wwwroot", Font.Replace('/', Path.DirectorySeparatorChar));

    // An icon package's stylesheet, the class its glyph rules start with and the font it loads.
    private sealed record IconPackage(string Package, string Stylesheet, string ClassPrefix, string Font);

    private static readonly IconPackage Fabric = new(Icons, "styles/bit.blazorui.icons.css", "bit-icon--", Font);

    private static IconPackage Fluent => new(FluentIcons, FluentStylesheet, "bit-icon--", FluentFont);

    private static IconPackage Material => new(MaterialIcons, MaterialStylesheet, "bit-icon--", MaterialFont);

    private static IconPackage Phosphor => new(PhosphorIcons, PhosphorStylesheet, "bit-icon--", PhosphorFont);

    private static IconPackage FontAwesome => new(FontAwesomeIcons, FontAwesomeStylesheet, "bit-icon--", FontAwesomeFont);

    private static IconPackage Bootstrap => new(BootstrapIcons, BootstrapStylesheet, "bit-icon--", BootstrapFont);

    // A node executable no machine has, for the Node.js cut to fail on at once.
    private static string NoNode => Path.Combine(Path.GetTempPath(), "bit-blazorui-trimming", "no-node", "node");

    // The glyphs the published icon stylesheet keeps, each with the codepoint its rule draws: one rule a glyph of FabMDL2,
    // a regular and a filled one of the Fluent set.
    private static List<(string Name, int Codepoint)> KeptGlyphs(PublishResult publish) => KeptGlyphs(publish, Fabric);

    private static List<(string Name, int Codepoint)> KeptGlyphs(PublishResult publish, IconPackage icons)
    {
        var css = publish.ReadAsset(icons.Package, icons.Stylesheet);
        var glyphClass = new Regex($@"\.{Regex.Escape(icons.ClassPrefix)}(?<name>[A-Za-z0-9_-]+)::?before");
        return [.. Regex.Matches(css, @"(?<selectors>[^{}]+)\{[^{}]*\}")
                        .Select(m => (Name: glyphClass.Match(m.Groups["selectors"].Value).Groups["name"].Value, Rule: m.Value))
                        .Where(r => r.Name.Length > 0)
                        .Select(r => (r.Name, IconFontSubsetter.Codepoints(r.Rule) is [var codepoint] ? codepoint : throw new AssertFailedException($"{r.Rule} draws no codepoint, or more than one.")))];
    }

    private static void AssertTheFontDrawsTheStylesheetsGlyphs(PublishResult publish) => AssertTheFontDrawsTheStylesheetsGlyphs(publish, Fabric);

    // The published font is a WOFF2 holding .notdef and exactly the glyphs the published stylesheet draws - each the full
    // font's own (by outline: the full font's transformed glyf read back, against whichever engine wrote the cut).
    private static void AssertTheFontDrawsTheStylesheetsGlyphs(PublishResult publish, IconPackage icons)
    {
        var bytes = File.ReadAllBytes(publish.GetAssetPath(icons.Package, icons.Font));
        Assert.AreEqual("wOF2", Encoding.ASCII.GetString(bytes, 0, 4), "The published icon font is not a WOFF2.");

        var full = Woff2.Read(File.ReadAllBytes(Path.Combine(Publisher.PackageFolder(icons.Package), "wwwroot", icons.Font.Replace('/', Path.DirectorySeparatorChar))));
        var cut = Woff2.Read(bytes);
        var fullCmap = TrueTypeSubsetter.ReadCmap(full.Tables["cmap"]);
        var cutCmap = TrueTypeSubsetter.ReadCmap(cut.Tables["cmap"]);

        // The font has no glyph for some of the stylesheet's icons (ContactInfoMirrored), cut or not.
        var drawn = KeptGlyphs(publish, icons).Select(g => g.Codepoint).Where(fullCmap.ContainsKey).Distinct().ToList();
        CollectionAssert.AreEquivalent(drawn, cutCmap.Keys.ToList(), "The published font does not hold exactly the glyphs of the published stylesheet.");
        Assert.AreEqual(drawn.Count + 1, cut.Glyphs.Count, "The published font holds glyphs beside .notdef and those of the published stylesheet.");

        foreach (var codepoint in drawn)
        {
            var expected = full.Glyphs[fullCmap[codepoint]];
            var actual = cut.Glyphs[cutCmap[codepoint]];

            // A glyph read out of glyf and loca carries the padding that aligns the next one.
            Assert.IsTrue(actual.Length - expected.Length is >= 0 and < 4 && actual.Take(expected.Length).SequenceEqual(expected) && actual.Skip(expected.Length).All(b => b == 0),
                          $"U+{codepoint:X4} is not drawn with the full font's glyph.");
        }
    }
}
