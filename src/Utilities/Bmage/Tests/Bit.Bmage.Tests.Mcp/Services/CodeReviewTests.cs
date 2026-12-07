namespace Bit.Bmage.Tests.Mcp.Services;

/// <summary>
/// Every review rule, in both directions: the mistake it exists for is reported on the right line,
/// and the correct version of the same code is not. A rule that fires on correct code teaches an
/// agent to stop reading the review, which costs more than the rule ever catches.
/// </summary>
[TestClass]
public class CodeReviewTests
{
    // -- browser-call-during-prerender -------------------------------------------------------

    [TestMethod]
    public void Prerender_AJsCallInOnInitializedAsync_IsAnError()
    {
        var review = Review("""
            @inject BmageImageExporter Exporter

            @code {
                protected override async Task OnInitializedAsync()
                {
                    _url = await Exporter.CreateObjectUrlAsync(_encoded);
                }
            }
            """);

        var finding = Single(review, "browser-call-during-prerender");

        Assert.AreEqual("Error", finding.Severity);
        Assert.AreEqual(6, finding.Line);
        StringAssert.Contains(finding.Fix, "OnAfterRenderAsync");
    }

    [TestMethod]
    public void Prerender_ACapabilityProbeInOnInitialized_IsAWarning_ThatExplainsTheManagedAnswer()
    {
        var review = Review("""
            protected override async Task OnInitializedAsync() => _caps = await Capabilities.GetAsync();
            """);

        var finding = Single(review, "browser-call-during-prerender");

        Assert.AreEqual("Warning", finding.Severity);
        StringAssert.Contains(finding.Message, "Prerendering");
    }

    [TestMethod]
    public void Prerender_AJsCallInOnParametersSetAsync_IsAWarning_UnlessItIsGuarded()
    {
        var unguarded = Review("""
            protected override async Task OnParametersSetAsync()
            {
                _url = await Exporter.CreateObjectUrlAsync(await Exporter.EncodeAsync(Image));
            }
            """);

        Assert.IsTrue(unguarded.Findings.Where(finding => finding.Rule == "browser-call-during-prerender").All(finding => finding.Severity == "Warning"));
        Assert.IsNotEmpty(unguarded.Findings.Where(finding => finding.Rule == "browser-call-during-prerender"));

        None(Review("""
            protected override async Task OnParametersSetAsync()
            {
                if (!RendererInfo.IsInteractive) return;
                _url = await Exporter.CreateObjectUrlAsync(await Exporter.EncodeAsync(Image));
            }
            """), "browser-call-during-prerender");
    }

    [TestMethod]
    public void Prerender_TheSameCallsInOnAfterRenderAsync_AreFine()
    {
        var review = Review("""
            @code {
                protected override async Task OnInitializedAsync()
                {
                    _items = await Http.GetFromJsonAsync<Item[]>("api/items");
                }

                protected override async Task OnAfterRenderAsync(bool firstRender)
                {
                    if (!firstRender || !RendererInfo.IsInteractive) return;
                    _caps = await Capabilities.GetAsync();
                    _paste = await Loader.ListenForPasteAsync(OnPaste);
                }
            }
            """);

        None(review, "browser-call-during-prerender");
    }

    // -- image-buffer-not-disposed ------------------------------------------------------------

    [TestMethod]
    public void Disposal_ABufferFromLoadAsyncNeverDisposed_IsReported()
    {
        var review = Review("""
            private async Task OnChange(InputFileChangeEventArgs e)
            {
                var image = await Loader.LoadAsync(e.File);
                var thumb = await Thumbnail.ExecuteAsync(image);
                _bytes = (await Exporter.EncodeAsync(thumb)).Length;
            }
            """);

        var findings = review.Findings.Where(finding => finding.Rule == "image-buffer-not-disposed").ToArray();

        Assert.HasCount(2, findings);
        Assert.AreEqual(3, findings[0].Line);
        Assert.AreEqual(4, findings[1].Line);
    }

    [TestMethod]
    public void Disposal_UsingDisposeReturnAndHandingItOver_AreAllFine()
    {
        var review = Review("""
            using var image = await Loader.LoadAsync(e.File);
            var thumb = await Thumbnail.ExecuteAsync(image);
            try { await Exporter.EncodeAsync(thumb); } finally { thumb.Dispose(); }

            var kept = await Loader.LoadAsync(e.File);
            _source = kept;

            var returned = await pipeline.ExecuteAsync(source);
            return returned;

            var loaded = await Loader.LoadAsync(file);
            await SetSourceAsync(loaded, file.Size);

            var canvas = BmageImageCanvas.Create(100, 100);
            using (canvas) { }
            """);

        None(review, "image-buffer-not-disposed");
    }

    [TestMethod]
    public void Disposal_AnUndisposedCanvas_IsReportedAsOne()
    {
        var finding = Single(Review("var canvas = BmageImageCanvas.Create(1200, 630, background);\ncanvas.FillCircle(center, 10, red);"), "image-buffer-not-disposed");

        StringAssert.Contains(finding.Message, "BmageImageCanvas");
    }

    // -- borrowed-buffer-disposed / editor-owns-loaded-buffer ----------------------------------

    [TestMethod]
    public void Ownership_DisposingTheSessionsPreview_IsAnError()
    {
        Assert.AreEqual("Error", Single(Review("_editor.Session!.Preview.Dispose();"), "borrowed-buffer-disposed").Severity);
        Single(Review("using var preview = _editor.Session.Preview;"), "borrowed-buffer-disposed");

        None(Review("using var copy = _editor.Session.Preview.Clone();"), "borrowed-buffer-disposed");
        // Rendered from the original, not the original: the result is the caller's to dispose.
        None(Review("using var rendered = new BmageDocumentRenderer().Render(project.Document, project.Original);"), "borrowed-buffer-disposed");
        Single(Review("using (session.Original) { }"), "borrowed-buffer-disposed");
    }

    [TestMethod]
    public void Ownership_DisposingABufferTheEditorTookOver_IsAnError()
    {
        var review = Review("""
            using var image = await Loader.LoadAsync(file);
            await _editor.LoadImageAsync(image);
            """);

        Assert.AreEqual(2, Single(review, "editor-owns-loaded-buffer").Line);

        None(Review("using var image = await Loader.LoadAsync(file);\nawait _editor.LoadImageAsync(image, takeOwnership: false);"), "editor-owns-loaded-buffer");
        None(Review("var image = await Loader.LoadAsync(file);\nawait _editor.LoadImageAsync(image);"), "editor-owns-loaded-buffer");
    }

    // -- stylesheet, script, height -----------------------------------------------------------

    [TestMethod]
    public void Stylesheet_AHeadWithTheEditorInUseButNoLink_IsReported()
    {
        var review = Review("""
            <!DOCTYPE html>
            <html>
            <head>
                <link rel="stylesheet" href="css/app.css" />
            </head>
            <body>
                <BmageEditor />
            </body>
            </html>
            """);

        Assert.AreEqual(3, Single(review, "editor-stylesheet-missing").Line);
    }

    [TestMethod]
    public void Stylesheet_AnEditorUsedOnlyFromCode_IsMissedToo()
    {
        var review = Review("""
            <head>
                <link rel="stylesheet" href="css/app.css" />
            </head>
            <DynamicComponent Type="typeof(BmageEditor)" />
            """);

        Assert.AreEqual(1, Single(review, "editor-stylesheet-missing").Line);
    }

    [TestMethod]
    public void Stylesheet_TheRightLink_IsFine_AndAWrongPathIsAnError()
    {
        None(Review("<head>\n<link rel=\"stylesheet\" href=\"_content/Bit.Bmage.Blazor/bit-bmage-editor.css\" />\n</head>\n<BmageEditor />"), "editor-stylesheet-missing");
        None(Review("<link rel=\"stylesheet\" href=\"/_content/Bit.Bmage.Blazor/bit-bmage-editor.css\" />"), "editor-stylesheet-wrong-path");

        // The demo's own stylesheets are not the editor's, and must not be mistaken for a wrong path to it.
        None(Review("<link rel=\"stylesheet\" href=\"css/bmage-samples.css\" />"), "editor-stylesheet-wrong-path");
        // Nor are those of an app project that happens to be called Bit.Bmage.Something, like the samples' shared pages.
        None(Review("<link rel=\"stylesheet\" href=\"_content/Bit.Bmage.Samples.Core/app.css\" />"), "editor-stylesheet-wrong-path");

        // The editor ships inside Bit.Bmage.Blazor: there is no Bit.Bmage.Editor package, so no _content folder of that name.
        Assert.AreEqual("Error", Single(Review("<link rel=\"stylesheet\" href=\"_content/Bit.Bmage.Editor/bit-bmage-editor.css\" />"), "editor-stylesheet-wrong-path").Severity);
        Single(Review("<link rel=\"stylesheet\" href=\"_content/Bit.Bmage.Blazor/bit-bmage.css\" />"), "editor-stylesheet-wrong-path");
        // Nor in Bit.Bmage, the engine's package, which has no static web assets: a link left from before the browser
        // integration moved to Bit.Bmage.Blazor.
        Single(Review("<link rel=\"stylesheet\" href=\"_content/Bit.Bmage/bit-bmage-editor.css\" />"), "editor-stylesheet-wrong-path");
        Single(Review("<link rel=\"stylesheet\" href=\"_content/Bit.Bmage.Editor/editor.css\" />"), "editor-stylesheet-wrong-path");
    }

    [TestMethod]
    public void Script_ATagForTheBridge_IsReported()
    {
        Single(Review("<script src=\"_content/Bit.Bmage.Blazor/bit-bmage.js\"></script>"), "bridge-script-tag");

        None(Review("<script src=\"_framework/blazor.web.js\"></script>"), "bridge-script-tag");
    }

    [TestMethod]
    public void Height_AnEditorWithNoHeightAnywhere_IsASuggestion()
    {
        Assert.AreEqual("Suggestion", Single(Review("<BmageEditor @ref=\"_editor\" />"), "editor-without-height").Severity);

        None(Review("<div style=\"height: 70vh\">\n    <BmageEditor />\n</div>"), "editor-without-height");
        None(Review("<BmageEditor Class=\"my-editor\" />"), "editor-without-height");
    }

    // -- registrations ------------------------------------------------------------------------

    [TestMethod]
    public void Registration_InjectingImageProcessorInAComponent_IsAnError()
    {
        var finding = Single(Review("@page \"/x\"\n@inject BmageImageProcessor Processor"), "processor-injected-in-browser");

        Assert.AreEqual(2, finding.Line);
        StringAssert.Contains(finding.Fix, "BmageImageProcessorFactory");

        None(Review("@inject BmageImageProcessorFactory Processors"), "processor-injected-in-browser");

        Single(Review("@inject Bit.Bmage.BmageImageProcessor Processor"), "processor-injected-in-browser");
        Single(Review("[Inject] public BmageImageProcessor Processor { get; set; } = default!;"), "processor-injected-in-browser");

        // On a server with the headless registration, the processor is exactly what is registered.
        None(Review("builder.Services.AddBitBmageHeadlessServices();\n[Inject] public BmageImageProcessor Processor { get; set; } = default!;"), "processor-injected-in-browser");
    }

    [TestMethod]
    public void Registration_BrowserServicesWithOnlyTheHeadlessRegistration_IsAnError()
    {
        var review = Review("""
            builder.Services.AddBitBmageHeadlessServices();
            // ...
            @inject BmageImageLoader Loader
            """);

        var finding = Single(review, "browser-services-with-headless-registration");

        Assert.AreEqual(3, finding.Line);
        StringAssert.Contains(finding.Message, "BmageImageLoader");

        None(Review("builder.Services.AddBitBmageHeadlessServices();\napp.MapPost(\"/x\", (BmageImageProcessor processor) => 1);"), "browser-services-with-headless-registration");
    }

    [TestMethod]
    public void Registration_TheHeadlessServicesInAWebAssemblyHost_IsAnError()
    {
        var review = Review("""
            var builder = WebAssemblyHostBuilder.CreateDefault(args);
            builder.Services.AddBitBmageHeadlessServices();
            await builder.Build().RunAsync();
            """);

        Assert.AreEqual(2, Single(review, "headless-services-in-browser").Line);
    }

    [TestMethod]
    public void Registration_AWebAppHostThatNeverRegistersBmage_IsAWarning()
    {
        var review = Review("""
            var builder = WebApplication.CreateBuilder(args);
            builder.Services.AddRazorComponents()
                .AddInteractiveWebAssemblyComponents();
            var app = builder.Build();
            app.MapRazorComponents<App>()
                .AddInteractiveWebAssemblyRenderMode()
                .AddAdditionalAssemblies(typeof(Client._Imports).Assembly);
            """);

        Assert.AreEqual(2, Single(review, "services-not-registered").Line);
    }

    [TestMethod]
    public void Registration_ASharedExtensionMethod_OrTheRegistrationItself_IsFine()
    {
        None(Review("builder.Services.AddRazorComponents().AddInteractiveWebAssemblyComponents();\nbuilder.Services.AddAppServices();"), "services-not-registered");
        None(Review("builder.Services.AddRazorComponents().AddInteractiveWebAssemblyComponents();\nbuilder.Services.AddBitBmageServices();"), "services-not-registered");
        None(Review("var builder = WebAssemblyHostBuilder.CreateDefault(args);\nbuilder.Services.AddBitBmageServices();"), "services-not-registered");

        // This demo's own host registers through AddDemoServices.
        None(BmageCodeReview.Review(BmageSourceCatalog.GetSourceFile("Demo/Server/Program.cs")), "services-not-registered");
    }

    [TestMethod]
    public void Package_ABrowserProjectWithTheEngineAlone_IsAnError()
    {
        var review = Review("""
            <Project Sdk="Microsoft.NET.Sdk.BlazorWebAssembly">
              <ItemGroup>
                <PackageReference Include="Bit.Bmage" />
              </ItemGroup>
            </Project>
            builder.Services.AddBitBmageServices();
            """);

        var finding = Single(review, "blazor-package-missing");
        Assert.AreEqual("Error", finding.Severity);
        Assert.AreEqual(3, finding.Line);
        StringAssert.Contains(finding.Fix, "Bit.Bmage.Blazor");

        // A project is a browser project by what it uses: the editor, or the browser registration.
        Single(Review("<Project Sdk=\"Microsoft.NET.Sdk.Razor\">\n<PackageReference Include=\"Bit.Bmage\" />\n</Project>\n<BmageEditor />"), "blazor-package-missing");
        Single(Review("<ProjectReference Include=\"..\\Bit.Bmage\\Bit.Bmage.csproj\" />\nbuilder.Services.AddBitBmageServices();"), "blazor-package-missing");

        // The Include does not have to come first.
        Single(Review("<PackageReference Condition=\"'$(TargetFramework)' == 'net10.0'\" Include=\"Bit.Bmage\" />\n<BmageEditor />"), "blazor-package-missing");
        None(Review("<PackageReference Include=\"Bit.Bmage\" />\n<PackageReference Version=\"10.0.0\" Include=\"Bit.Bmage.Blazor\" />\n<BmageEditor />"), "blazor-package-missing");
    }

    [TestMethod]
    public void Package_TheBlazorPackage_OrAHeadlessProject_IsFine()
    {
        None(Review("<Project Sdk=\"Microsoft.NET.Sdk.BlazorWebAssembly\">\n<PackageReference Include=\"Bit.Bmage.Blazor\" />"), "blazor-package-missing");
        None(Review("<Project Sdk=\"Microsoft.NET.Sdk.BlazorWebAssembly\">\n<PackageReference Include=\"Bit.Bmage\" />\n<PackageReference Include=\"Bit.Bmage.Blazor\" />"), "blazor-package-missing");
        None(Review("<ProjectReference Include=\"..\\Bit.Bmage.Blazor\\Bit.Bmage.Blazor.csproj\" />\n<BmageEditor />"), "blazor-package-missing");

        // The engine alone is what a server, a console app or a worker installs - and it runs in WebAssembly too, on the
        // managed codecs.
        None(Review("<Project Sdk=\"Microsoft.NET.Sdk.Web\">\n<PackageReference Include=\"Bit.Bmage\" />\n</Project>\nbuilder.Services.AddBitBmageHeadlessServices();"), "blazor-package-missing");
        None(Review("<Project Sdk=\"Microsoft.NET.Sdk.BlazorWebAssembly\">\n<PackageReference Include=\"Bit.Bmage\" />\n</Project>"), "blazor-package-missing");

        // A referenced project may bring Bit.Bmage.Blazor along.
        None(Review("<PackageReference Include=\"Bit.Bmage\" />\n<ProjectReference Include=\"..\\Shared\\Shared.csproj\" />\n<BmageEditor />"), "blazor-package-missing");

        // Naming the assembly is not installing it.
        None(Review("<Project Sdk=\"Microsoft.NET.Sdk.BlazorWebAssembly\">\n<TrimmerRootAssembly Include=\"Bit.Bmage\" />"), "blazor-package-missing");
    }

    // -- aot ----------------------------------------------------------------------------------

    [TestMethod]
    public void Aot_AWebAssemblyProjectWithBmageAndNoAot_IsAWarning()
    {
        var review = Review("""
            <Project Sdk="Microsoft.NET.Sdk.BlazorWebAssembly">
              <ItemGroup>
                <PackageReference Include="Bit.Bmage" Version="10.0.0" />
              </ItemGroup>
            </Project>
            """);

        Assert.AreEqual(1, Single(review, "aot-not-enabled").Line);

        Single(Review("<Project Sdk=\"Microsoft.NET.Sdk.BlazorWebAssembly\">\n<PackageReference Include=\"Bit.Bmage\" />\n<RunAOTCompilation>false</RunAOTCompilation>"), "aot-not-enabled");
        Single(Review("<Project Sdk=\"Microsoft.NET.Sdk.BlazorWebAssembly\">\n<PackageReference Include=\"Bit.Bmage.Blazor\" />"), "aot-not-enabled");
    }

    [TestMethod]
    public void Aot_OnForAPublishOnly_IsFine()
    {
        None(Review("""
            <Project Sdk="Microsoft.NET.Sdk.BlazorWebAssembly">
              <PropertyGroup Condition="'$(RunAOTCompilation)' == '' and '$(Configuration)' == 'Release' and ('$(_IsPublishing)' == 'true' or '$(WasmBuildingForNestedPublish)' == 'true')">
                <RunAOTCompilation>true</RunAOTCompilation>
              </PropertyGroup>
              <ItemGroup>
                <PackageReference Include="Bit.Bmage.Blazor" Version="10.0.0" />
              </ItemGroup>
            </Project>
            """), "aot-not-enabled");

        // A server project is not compiled to WebAssembly at all.
        None(Review("<Project Sdk=\"Microsoft.NET.Sdk.Web\">\n<PackageReference Include=\"Bit.Bmage\" />"), "aot-not-enabled");
    }

    // -- formats ------------------------------------------------------------------------------

    [TestMethod]
    public void Formats_AvifInTheBrowserWithNoCheck_IsAWarning()
    {
        var review = Review("""
            @inject BmageImageExporter Exporter
            var encoded = await Exporter.EncodeAsync(image, new BmageImageExportOptions { Format = BmageImageFormat.Avif });
            """);

        Assert.AreEqual(2, Single(review, "format-without-capability-check").Line);

        // WebP encodes everywhere: where the browser cannot, the managed encoder does.
        None(Review("@inject BmageImageExporter Exporter\nvar encoded = await Exporter.EncodeAsync(image, BmageImageExportOptions.WebP);"), "format-without-capability-check");
        None(Review("@inject BmageImageExporter Exporter\nawait Exporter.EncodeWithFallbackAsync(image, [BmageImageFormat.Avif, BmageImageFormat.WebP]);"), "format-without-capability-check");
        None(Review("@inject BmageImageExporter Exporter\nif (caps.CanEncode(BmageImageFormat.Avif)) await Exporter.EncodeAsync(image, BmageImageExportOptions.Avif);"), "format-without-capability-check");
        None(Review("@inject BmageImageExporter Exporter\ntry { await Exporter.EncodeAsync(image, BmageImageExportOptions.Avif); }\ncatch (BmageImageCapabilityException) { _fallback = true; }"), "format-without-capability-check");

        // The exporter's type marks browser code, whatever the field is called.
        Assert.AreEqual(2, Single(Review("[Inject] private BmageImageExporter Encoder { get; set; } = default!;\nawait Encoder.EncodeAsync(image, BmageImageExportOptions.Avif);"), "format-without-capability-check").Line);

        // A sentence about "@inject BmageImageProcessor" is prose, not a directive.
        None(Review("<p>Do not @inject BmageImageProcessor in a browser app.</p>"), "processor-injected-in-browser");
    }

    [TestMethod]
    public void Formats_AvifOnAServer_IsAnError()
    {
        var review = Review("""
            app.MapPost("/thumb", async (IFormFile file, BmageImageProcessor processor) =>
            {
                var result = await processor.ProcessAsync(bytes, pipeline, new BmageImageExportOptions { Format = BmageImageFormat.Avif });
            });
            """);

        var finding = Single(review, "browser-format-on-server");

        Assert.AreEqual("Error", finding.Severity);
        Assert.AreEqual(3, finding.Line);

        None(Review("app.MapPost(\"/thumb\", async (IFormFile file, BmageImageProcessor processor) => await processor.ProcessAsync(bytes, pipeline, BmageImageExportOptions.Jpeg));"), "browser-format-on-server");
        None(Review("app.MapPost(\"/thumb\", async (IFormFile file, BmageImageProcessor processor) => await processor.ProcessAsync(bytes, pipeline, BmageImageExportOptions.WebP));"), "browser-format-on-server");
    }

    // -- privacy ------------------------------------------------------------------------------

    [TestMethod]
    public void Privacy_Preserve_IsAWarning_UnlessTheLocationIsDroppedFirst()
    {
        Assert.AreEqual("Warning", Single(Review("var options = new BmageImageExportOptions { Metadata = BmageMetadataPolicy.Preserve };"), "metadata-preserve-keeps-location").Severity);

        None(Review("var options = new BmageImageExportOptions { Metadata = BmageMetadataPolicy.StripSensitive };"), "metadata-preserve-keeps-location");
        None(Review("image.Metadata = image.Metadata.WithExif(exif.WithoutLocation());\nvar options = new BmageImageExportOptions { Metadata = BmageMetadataPolicy.Preserve };"), "metadata-preserve-keeps-location");
    }

    [TestMethod]
    public void Privacy_AutoOrientOffWithNoRotationStep_IsAWarning()
    {
        Single(Review("var image = await Loader.LoadAsync(file, new BmageDecodeOptions { AutoOrient = false });"), "autoorient-off-without-rotation");

        None(Review("using var image = await Loader.LoadAsync(file, new BmageDecodeOptions { AutoOrient = false });\nusing var upright = await BmageImagePipeline.Create().AutoOrient().ExecuteAsync(image);"), "autoorient-off-without-rotation");
    }

    [TestMethod]
    public void Privacy_BlurredRedaction_IsASuggestion()
    {
        Assert.AreEqual("Suggestion", Single(Review("new BmageRedactionAnnotation { Rectangle = r, Mode = BmageRedactionMode.Pixelate }"), "redaction-not-solid").Severity);

        None(Review("new BmageRedactionAnnotation { Rectangle = r, Mode = BmageRedactionMode.Solid }"), "redaction-not-solid");
    }

    [TestMethod]
    public void Privacy_AcceptingSvg_IsAWarning()
    {
        Single(Review("<InputFile OnChange=\"OnChange\" accept=\"image/png, image/svg+xml\" />"), "svg-input");

        None(Review("<InputFile OnChange=\"OnChange\" accept=\"image/*\" />"), "svg-input");
    }

    // -- performance and robustness -----------------------------------------------------------

    [TestMethod]
    public void Pipeline_PerPixelWorkBeforeTheDownscale_IsASuggestion()
    {
        var review = Review("""
            var pipeline = BmageImagePipeline.Create()
                .AutoOrient()
                .Brightness(0.1f)
                .MaxSize(1920, 1920);
            """);

        var finding = Single(review, "resize-late-in-pipeline");

        Assert.AreEqual(3, finding.Line);
        StringAssert.Contains(finding.Message, "Brightness");

        None(Review("var pipeline = BmageImagePipeline.Create().AutoOrient().MaxSize(1920, 1920).Brightness(0.1f).Sharpen(0.3f);"), "resize-late-in-pipeline");
        None(Review("var pipeline = BmageImagePipeline.Create().SmartCrop(BmageAspectRatio.Square).Resize(256, 256);"), "resize-late-in-pipeline");
    }

    [TestMethod]
    public void Budget_MaxFileSizeWithNoHandling_IsASuggestion()
    {
        Single(Review("await Exporter.EncodeAsync(image, new BmageImageExportOptions { MaxFileSize = 100 * 1024 });"), "size-budget-unhandled");

        None(Review("try { await Exporter.EncodeAsync(image, new BmageImageExportOptions { MaxFileSize = 100 * 1024 }); }\ncatch (BmageImageEncodeException) { }"), "size-budget-unhandled");
        // The encode failure derives from the base exception, so catching that handles it too.
        None(Review("try { await Exporter.EncodeAsync(image, new BmageImageExportOptions { MaxFileSize = 100 * 1024 }); }\ncatch (BmageImageException) { }"), "size-budget-unhandled");
        None(Review("new BmageImageExportOptions { MaxFileSize = null }"), "size-budget-unhandled");
    }

    [TestMethod]
    public void Urls_ADataUrlAndAnUnreleasedObjectUrl_AreSuggestions()
    {
        Single(Review("_src = encoded.ToDataUrl();"), "data-url-preview");

        Single(Review("_src = await Exporter.CreateObjectUrlAsync(encoded);"), "object-url-not-released");
        None(Review("await Exporter.ReleaseObjectUrlAsync(_src);\n_src = await Exporter.CreateObjectUrlAsync(encoded);"), "object-url-not-released");
    }

    [TestMethod]
    public void Slider_OnChangeAndOnInputOnOneInput_IsAWarning()
    {
        var review = Review("""
            <p>Quality</p>
            <input type="range" min="0" max="1" step="0.01"
                   @oninput="OnInput"
                   @onchange="OnCommit" />
            """);

        Assert.AreEqual(2, Single(review, "slider-onchange-with-oninput").Line);

        None(Review("<input type=\"range\" @oninput=\"OnInput\" />"), "slider-onchange-with-oninput");
    }

    [TestMethod]
    public void BrowserFile_OpenReadStreamWithNoLimit_IsAWarning()
    {
        Single(Review("foreach (var file in e.GetMultipleFiles())\n{\n    await using var stream = file.OpenReadStream();\n}"), "browser-file-default-limit");

        None(Review("foreach (var file in e.GetMultipleFiles())\n{\n    await using var stream = file.OpenReadStream(maxAllowedSize: 32 * 1024 * 1024);\n}"), "browser-file-default-limit");

        // IFormFile.OpenReadStream takes no limit at all; this rule is about IBrowserFile.
        None(Review("app.MapPost(\"/x\", (IFormFile file) => file.OpenReadStream());"), "browser-file-default-limit");
    }

    [TestMethod]
    public void Batch_HighConcurrencyInTheBrowser_IsASuggestion()
    {
        Single(Review("@inject BmageImageProcessorFactory Processors\nnew BmageBatchOptions { MaxConcurrency = 8 }"), "batch-concurrency-high");

        None(Review("@inject BmageImageProcessorFactory Processors\nnew BmageBatchOptions { MaxConcurrency = 2 }"), "batch-concurrency-high");
        None(Review("var processor = new BmageImageProcessor();\nnew BmageBatchOptions { MaxConcurrency = 8 }"), "batch-concurrency-high");
    }

    [TestMethod]
    public void Server_DecodingAnUploadWithoutIdentify_IsASuggestion()
    {
        Single(Review("app.MapPost(\"/x\", async (IFormFile file, BmageImageProcessor processor) => await processor.ProcessAsync(bytes, pipeline));"), "identify-before-decode");

        None(Review("app.MapPost(\"/x\", async (IFormFile file, BmageImageProcessor processor) =>\n{\n    if (processor.Identify(bytes) is null) return;\n    await processor.ProcessAsync(bytes, pipeline);\n});"), "identify-before-decode");
    }

    // -- the review as a whole ----------------------------------------------------------------

    [TestMethod]
    public void Review_EmptyCode_Passes_AndSaysWhatItChecked()
    {
        var review = BmageCodeReview.Review("   ");

        Assert.IsTrue(review.Passed);
        Assert.IsEmpty(review.Findings);
        CollectionAssert.AreEqual(BmageCodeReview.Rules, review.RulesApplied);
    }

    [TestMethod]
    public void Review_FindingsAreOrderedBySeverityThenLine_AndOnlySuggestionsStillPass()
    {
        var review = Review("""
            _src = encoded.ToDataUrl();
            var options = new BmageImageExportOptions { Metadata = BmageMetadataPolicy.Preserve };
            @inject BmageImageProcessor Processor
            """);

        CollectionAssert.AreEqual(new[] { "Error", "Warning", "Suggestion" }, review.Findings.Select(finding => finding.Severity).ToArray());
        Assert.IsFalse(review.Passed);

        Assert.IsTrue(Review("_src = encoded.ToDataUrl();").Passed, "A suggestion alone failed the review.");
    }

    [TestMethod]
    public void Catalog_EveryRuleIsUnique_AndNamesAGuideThatExists()
    {
        CollectionAssert.AllItemsAreUnique(BmageCodeReview.Rules);

        foreach (var rule in BmageCodeReview.Catalog)
        {
            Assert.IsNotNull(BmageSourceCatalog.ResolveDocumentName(rule.Source), $"'{rule.Id}' cites a guide that does not exist: '{rule.Source}'.");
            CollectionAssert.Contains(new[] { "Error", "Warning", "Suggestion" }, rule.Severity);
        }
    }

    /// <summary>
    /// Every rule fires somewhere in this suite: a rule nothing exercises can rot without anyone
    /// noticing, and the catalog would go on listing it.
    /// </summary>
    [TestMethod]
    public void Catalog_EveryRuleIsExercisedByThisSuite()
    {
        var source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "Services", "CodeReviewTests.cs"));

        foreach (var rule in BmageCodeReview.Rules)
        {
            StringAssert.Contains(source, $"\"{rule}\"", $"No test exercises '{rule}'.");
        }
    }

    /// <summary>
    /// The demo pages are the worked examples the tools hand out. A rule that calls one of them an
    /// Error is either a false positive or a real bug in the example - both worth knowing first.
    /// </summary>
    [TestMethod]
    public void Review_TheDemosOwnSources_HaveNoErrors()
    {
        foreach (var file in BmageSourceCatalog.SourceFiles)
        {
            // The MCP page quotes broken code on purpose, as the sample its review panel starts with.
            if (file.Path.EndsWith("McpServerPage.razor", StringComparison.Ordinal)) continue;

            var errors = BmageCodeReview.Review(BmageSourceCatalog.GetSourceFile(file.Path)).Findings.Where(finding => finding.Severity == "Error").ToArray();

            Assert.IsEmpty(errors, $"{file.Path}: {string.Join(" | ", errors.Select(error => $"{error.Rule} at {error.Line}"))}");
        }
    }

    /// <summary>The recipes are handed out as correct code; the review must agree.</summary>
    [TestMethod]
    public void Review_EveryRecipe_PassesWithoutAnErrorOrAWarning()
    {
        foreach (var recipe in BmageRecipeCatalog.All)
        {
            var problems = BmageCodeReview.Review(recipe.Code).Findings.Where(finding => finding.Severity != "Suggestion").ToArray();

            Assert.IsEmpty(problems, $"{recipe.Id}: {string.Join(" | ", problems.Select(problem => $"{problem.Rule} at {problem.Line}"))}");
        }
    }

    private static BmageReviewDto Review(string code) => BmageCodeReview.Review(code);

    private static BmageReviewFindingDto Single(BmageReviewDto review, string rule)
    {
        var findings = review.Findings.Where(finding => finding.Rule == rule).ToArray();

        Assert.HasCount(1, findings, $"Expected one '{rule}' finding; got: {string.Join(" | ", review.Findings.Select(finding => $"{finding.Rule}@{finding.Line}"))}");

        return findings[0];
    }

    private static void None(BmageReviewDto review, string rule)
    {
        var findings = review.Findings.Where(finding => finding.Rule == rule).ToArray();

        Assert.IsEmpty(findings, $"'{rule}' fired on correct code: {string.Join(" | ", findings.Select(finding => finding.Message))}");
    }
}
