namespace Bit.Bmage.Tests.Mcp.Services;

/// <summary>
/// The setup guides state the facts that differ per hosting model - which registration, which
/// containers, which codecs - and those are the facts asserted here, one model at a time.
/// </summary>
[TestClass]
public class SetupGuideTests
{
    [TestMethod]
    public void EveryMode_HasAGuide_WithATitleAndCode()
    {
        foreach (var mode in BmageSetupGuide.HostingModels)
        {
            var guide = BmageSetupGuide.Get(mode);

            Assert.IsNotNull(guide, mode);
            StringAssert.StartsWith(guide, "# Bit.Bmage");
            StringAssert.Contains(guide, "```csharp");
        }
    }

    [TestMethod]
    [DataRow("Blazor Web App", "wasm")]
    [DataRow("web-app", "wasm")]
    [DataRow("Blazor Server", "server")]
    [DataRow("blazor-wasm", "standalone-wasm")]
    [DataRow("Blazor WebAssembly", "standalone-wasm")]
    [DataRow("standalone wasm", "standalone-wasm")]
    [DataRow(".NET MAUI", "hybrid")]
    [DataRow("blazor-hybrid", "hybrid")]
    [DataRow("Windows Forms", "hybrid")]
    [DataRow("ASP.NET Core", "headless")]
    [DataRow("no browser", "headless")]
    public void AMode_IsReadUnderTheNamesPeopleCallIt(string alias, string mode)
    {
        Assert.AreEqual(mode, BmageSetupGuide.Resolve(alias));
    }

    [TestMethod]
    public void TheBrowserModes_UseTheBrowserRegistration_AndWarnAboutPrerendering()
    {
        foreach (var mode in new[] { "wasm", "server", "auto", "standalone-wasm", "hybrid" })
        {
            var guide = BmageSetupGuide.Get(mode)!;

            StringAssert.Contains(guide, "AddBitBmageServices", mode);
            StringAssert.Contains(guide, "bit-bmage-editor.css", mode);
        }

        foreach (var mode in new[] { "wasm", "server", "auto" })
        {
            StringAssert.Contains(BmageSetupGuide.Get(mode), "OnAfterRenderAsync", mode);
        }
    }

    [TestMethod]
    public void TheWebAppModes_RegisterInBothContainers()
    {
        foreach (var mode in new[] { "wasm", "auto" })
        {
            var guide = BmageSetupGuide.Get(mode)!;

            StringAssert.Contains(guide, "BOTH containers", mode);
            StringAssert.Contains(guide, "Client/Program.cs", mode);
            StringAssert.Contains(guide, "Server/Program.cs", mode);
        }
    }

    [TestMethod]
    public void TheWebAssemblyModes_EnableAot()
    {
        foreach (var mode in new[] { "wasm", "auto", "standalone-wasm" })
        {
            StringAssert.Contains(BmageSetupGuide.Get(mode), "<RunAOTCompilation>true</RunAOTCompilation>", mode);
        }

        StringAssert.Contains(BmageSetupGuide.Get("server"), "RunAOTCompilation` does not apply");
    }

    [TestMethod]
    public void TheHeadlessMode_UsesTheHeadlessRegistration_AndRulesOutTheBrowserCodecs()
    {
        var guide = BmageSetupGuide.Get("headless")!;

        StringAssert.Contains(guide, "AddBitBmageHeadlessServices");
        StringAssert.Contains(guide, "processor.Identify(bytes)");
        StringAssert.Contains(guide, "BmageImageCapabilityException");
        Assert.IsFalse(guide.Contains("bit-bmage-editor.css", StringComparison.Ordinal), "The headless guide tells a server to link a stylesheet.");
        Assert.IsFalse(guide.Contains("BmageImageFormat.Avif", StringComparison.Ordinal), "The headless guide encodes AVIF, which it cannot.");
        StringAssert.Contains(guide, "Lossless = true");
    }

    [TestMethod]
    public void TheHybridMode_RegistersOnce_AndSavesThroughThePlatform()
    {
        var guide = BmageSetupGuide.Get("hybrid")!;

        StringAssert.Contains(guide, "AddMauiBlazorWebView()");
        StringAssert.Contains(guide, "BmageImageEnvironment.BrowserServer");
        StringAssert.Contains(guide, "wwwroot/index.html");
        StringAssert.Contains(guide, "Share.Default.RequestAsync");
        StringAssert.Contains(guide, "UseInterpreter");
        Assert.IsFalse(guide.Contains("BOTH containers", StringComparison.Ordinal), "The hybrid guide asks for a second container a hybrid app does not have.");
        Assert.IsFalse(guide.Contains("<RunAOTCompilation>true", StringComparison.Ordinal), "The hybrid guide turns on WebAssembly AOT, which does not apply.");
    }

    /// <summary>
    /// Over a circuit the server's codecs go first, as BmageImageProcessorFactory registers them, and the guide has to
    /// say what the formats and browser support documents say.
    /// </summary>
    [TestMethod]
    public void TheServerMode_DecodesAndEncodesOnTheServer_AsTheDocumentsSay()
    {
        var guide = BmageSetupGuide.Get("server")!;

        StringAssert.Contains(guide, "the managed codecs decode it and encode the result");
        StringAssert.Contains(guide, "only files cross the circuit");
        StringAssert.Contains(guide, "It is a hint only the browser's");
        StringAssert.Contains(BmageSourceCatalog.GetDocument("formats"), "the managed codecs handle every format they can on the server");
        StringAssert.Contains(BmageSourceCatalog.GetDocument("browser-support"), "decoded and encoded on the server by the managed codecs");

        foreach (var mode in new[] { "server", "auto" })
        {
            var text = BmageSetupGuide.Get(mode)!;

            Assert.IsFalse(text.Contains("Decoded by the browser", StringComparison.Ordinal), $"The {mode} guide's sample has the browser decode every image.");
            Assert.IsFalse(text.Contains("in each direction", StringComparison.Ordinal), $"The {mode} guide sends every image's pixels both ways.");
            Assert.IsFalse(text.Contains("decoded pixels crossing the circuit", StringComparison.Ordinal), $"The {mode} guide sends every image's pixels over the circuit.");
            Assert.IsFalse(text.Contains("never cross the circuit.", StringComparison.Ordinal), $"The {mode} guide has MaxSize keep every image's pixels off the circuit.");
        }
    }

    /// <summary>
    /// Decode options replace the configured limits, so a guide that suggests passing some has to carry the limits over:
    /// without them, the tip for sending fewer pixels raises the pixel limit to the default.
    /// </summary>
    [TestMethod]
    public void TheGuidesThatSuggestMaxSize_CarryTheConfiguredLimitsOver()
    {
        foreach (var mode in new[] { "server", "auto", "hybrid" })
        {
            StringAssert.Contains(BmageSetupGuide.Get(mode), "Limits = Options.Limits", mode);
        }

        StringAssert.Contains(BmageRecipeCatalog.Find("upload-optimise")!.Code, "Limits = Options.Limits");
    }

    /// <summary>
    /// A page without a render mode is static HTML in an app that sets interactivity per page, and a HeadOutlet with one
    /// the server does not map fails every request.
    /// </summary>
    [TestMethod]
    [DataRow("server", "InteractiveServer")]
    [DataRow("auto", "InteractiveAuto")]
    [DataRow("wasm", "InteractiveWebAssembly")]
    public void TheWebAppModes_GiveTheFirstPageTheirRenderMode_AndLeaveHeadOutletAlone(string mode, string renderMode)
    {
        var guide = BmageSetupGuide.Get(mode)!;

        StringAssert.Contains(guide, $"@page \"/upload\"\n@rendermode {renderMode}");
        Assert.IsFalse(guide.Contains("<HeadOutlet", StringComparison.Ordinal), $"The {mode} guide sets the render mode of the app's HeadOutlet.");
    }

    [TestMethod]
    public void TheUploadEndpoints_HandleAntiforgeryAndTheLimits()
    {
        foreach (var (name, text) in new[]
                 {
                     ("headless setup guide", BmageSetupGuide.Get("headless")!),
                     ("headless-upload-endpoint recipe", BmageRecipeCatalog.Find("headless-upload-endpoint")!.Code!),
                     ("getting-started", BmageSourceCatalog.GetDocument("getting-started")!),
                     ("headless", BmageSourceCatalog.GetDocument("headless")!),
                 })
        {
            StringAssert.Contains(text, ".DisableAntiforgery()", name);
            StringAssert.Contains(text, "BmageImageLimitExceededException", name);
        }
    }

    /// <summary>The managed encoder writes WebP on a server: no recipe may say otherwise.</summary>
    [TestMethod]
    public void NoRecipe_SaysAServerCannotWriteWebP()
    {
        foreach (var recipe in BmageRecipeCatalog.All)
        {
            var text = System.Text.RegularExpressions.Regex.Replace(recipe.Notes + " " + recipe.Code, @"[\s/]+", " ");

            foreach (var claim in new[] { "WebP is browser-only", "WebP and AVIF encode in the browser only", "neither WebP nor AVIF", "On a server neither exists", "browser without WebP encoding" })
            {
                Assert.IsFalse(text.Contains(claim, StringComparison.OrdinalIgnoreCase), $"The {recipe.Id} recipe says '{claim}'.");
            }
        }
    }

    /// <summary>What a host without a browser reads and writes is what the registry holds, in each text that lists it in full.</summary>
    [TestMethod]
    public void TheManagedCodecs_AreListedAsTheRegistryHasThem()
    {
        var registry = BmageImageCodecRegistry.CreateDefault();
        BmageImageFormat[] encoded = [BmageImageFormat.Png, BmageImageFormat.Jpeg, BmageImageFormat.Bmp, BmageImageFormat.Gif, BmageImageFormat.WebP, BmageImageFormat.Ico];

        foreach (var format in Enum.GetValues<BmageImageFormat>())
        {
            Assert.AreEqual(encoded.Contains(format), registry.CanEncode(format), $"Encoding {format}: update the lists below, and the guides.");
            Assert.AreEqual(encoded.Contains(format) || format == BmageImageFormat.Avif, registry.CanDecode(format), $"Decoding {format}: update the lists below, and the guides.");
        }

        foreach (var (name, text) in new[]
                 {
                     ("headless setup guide", BmageSetupGuide.Get("headless")!),
                     ("getting-started", BmageSourceCatalog.GetDocument("getting-started")!),
                     ("headless", BmageSourceCatalog.GetDocument("headless")!),
                 })
        {
            var flat = System.Text.RegularExpressions.Regex.Replace(text, @"\s+", " ");

            StringAssert.Contains(flat, "WebP, AVIF and ICO for decoding", name);
            StringAssert.Contains(flat, "PNG, JPEG, BMP, GIF, WebP and ICO for encoding", name);
        }

        StringAssert.Contains(BmageRecipeCatalog.Find("headless-upload-endpoint")!.Notes, "JPEG, BMP, GIF, WebP and ICO encode");
    }

    [TestMethod]
    [DataRow("InteractiveWebAssembly", "wasm")]
    [DataRow("WebAssembly", "wasm")]
    [DataRow("interactiveserver", "server")]
    [DataRow("InteractiveAuto", "auto")]
    [DataRow("standalone", "standalone-wasm")]
    [DataRow("MAUI", "hybrid")]
    [DataRow("Blazor Hybrid", "hybrid")]
    [DataRow("wpf", "hybrid")]
    [DataRow("Windows Forms", "hybrid")]
    [DataRow("console", "headless")]
    [DataRow(" ASP.NET Core ", "headless")]
    [DataRow("worker", "headless")]
    public void Aliases_ResolveToTheirMode(string alias, string mode)
    {
        Assert.AreEqual(mode, BmageSetupGuide.Resolve(alias));
        Assert.AreEqual(BmageSetupGuide.Get(mode), BmageSetupGuide.Get(alias));
    }

    [TestMethod]
    public void AnUnknownMode_IsNull()
    {
        Assert.IsNull(BmageSetupGuide.Get("electron"));
        Assert.IsNull(BmageSetupGuide.Get(null));
    }

    /// <summary>Every source file a guide points at has to be one the server can hand out.</summary>
    [TestMethod]
    public void EverySourceFileAGuideNames_Exists()
    {
        foreach (var mode in BmageSetupGuide.HostingModels)
        {
            foreach (System.Text.RegularExpressions.Match match in System.Text.RegularExpressions.Regex.Matches(BmageSetupGuide.Get(mode)!, "path: \"(?<path>[^\"]+)\""))
            {
                Assert.IsNotNull(BmageSourceCatalog.GetSourceFile(match.Groups["path"].Value), $"The {mode} guide points at '{match.Groups["path"].Value}'.");
            }
        }
    }
}
