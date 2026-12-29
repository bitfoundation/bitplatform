using System.Collections.Frozen;

namespace Bit.Bmage.Demo.Server.Services;

/// <summary>
/// The complete wiring for adding Bit.Bmage to an app, one hosting model at a time.
/// <para>
/// Where Bmage runs decides three things an agent otherwise gets wrong: which DI containers have to
/// register the services (a Blazor Web App has two, and the prerender pass instantiates every
/// component in the server's), which registration to use (<c>AddBitBmageServices</c> in a browser,
/// <c>AddBitBmageHeadlessServices</c> without one - and the two register different services), and
/// which codecs exist at all (AVIF is encoded only by browsers). None of those mistakes fails to
/// compile. A missing registration throws at prerender; a headless registration in a browser app
/// leaves <c>BmageImageLoader</c> unresolvable; an AVIF export on a server throws at the first upload.
/// </para>
/// <para>
/// The guides are composed from plain (uninterpolated) raw string literals: every one of them is
/// mostly C# and Razor, and an interpolated literal would mean escaping every brace in every code
/// sample.
/// </para>
/// </summary>
public static class BmageSetupGuide
{
    /// <summary>The hosting models a guide exists for.</summary>
    public static readonly string[] HostingModels = ["wasm", "server", "auto", "standalone-wasm", "hybrid", "headless"];

    // Looked up with every space already turned into a hyphen, so "Blazor Server" is "blazor-server" here.
    private static readonly FrozenDictionary<string, string> _aliases = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["wasm"] = "wasm",
        ["webassembly"] = "wasm",
        ["interactivewebassembly"] = "wasm",
        ["web-app"] = "wasm",
        ["webapp"] = "wasm",
        ["blazor-web-app"] = "wasm",
        ["server"] = "server",
        ["blazor-server"] = "server",
        ["interactiveserver"] = "server",
        ["auto"] = "auto",
        ["interactiveauto"] = "auto",
        ["standalone-wasm"] = "standalone-wasm",
        ["standalone"] = "standalone-wasm",
        ["standalone-webassembly"] = "standalone-wasm",
        ["blazor-wasm"] = "standalone-wasm",
        ["blazorwasm"] = "standalone-wasm",
        ["blazor-webassembly"] = "standalone-wasm",
        ["hybrid"] = "hybrid",
        ["blazor-hybrid"] = "hybrid",
        ["blazorhybrid"] = "hybrid",
        ["maui"] = "hybrid",
        [".net-maui"] = "hybrid",
        ["maui-blazor"] = "hybrid",
        ["maui-hybrid"] = "hybrid",
        ["blazorwebview"] = "hybrid",
        ["webview"] = "hybrid",
        ["wpf"] = "hybrid",
        ["winforms"] = "hybrid",
        ["windows-forms"] = "hybrid",
        ["headless"] = "headless",
        ["console"] = "headless",
        ["aspnetcore"] = "headless",
        ["asp.net-core"] = "headless",
        ["api"] = "headless",
        ["minimal-api"] = "headless",
        ["worker"] = "headless",
        ["no-browser"] = "headless",
    }.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);

    /// <summary>The canonical name of a hosting model, or null when it is not one of <see cref="HostingModels"/>.</summary>
    public static string? Resolve(string? hostingModel)
        => _aliases.TryGetValue((hostingModel ?? string.Empty).Trim().Replace(' ', '-'), out var mode) ? mode : null;

    /// <summary>The guide for a hosting model, or null when it is not one of <see cref="HostingModels"/>.</summary>
    public static string? Get(string? hostingModel)
    {
        return Resolve(hostingModel) switch
        {
            "server" => Compose(ServerHeader, Install, ServerRegistration, Stylesheet, ServerWhen, FirstImageIn("InteractiveServer"), ServerCapabilities),
            "auto" => Compose(AutoHeader, Install, AutoRegistration, Stylesheet, Aot, PrerenderRule, FirstImageIn("InteractiveAuto"), AutoGuidance),
            "standalone-wasm" => Compose(StandaloneHeader, Install, StandaloneRegistration, StandaloneStylesheet, Aot, FirstImage, StandaloneCapabilities),
            "hybrid" => Compose(HybridHeader, Install, HybridRegistration, StandaloneStylesheet, HybridSaving, HybridPerformance, FirstImage, HybridCapabilities),
            "headless" => Compose(HeadlessHeader, HeadlessInstall, HeadlessRegistration, HeadlessEndpoint, HeadlessConsole, HeadlessCapabilities),
            "wasm" => Compose(WasmHeader, Install, WasmRegistration, Stylesheet, Aot, PrerenderRule, FirstImageIn("InteractiveWebAssembly"), WasmCapabilities),
            _ => null
        };
    }

    private static string Compose(params string[] parts) => string.Join("\n\n", parts.Select(part => part.Trim()));

    /// <summary>
    /// The first page for a Blazor Web App, whose template sets interactivity per page: without a render mode of its own
    /// the page is static HTML and picking a file does nothing, with no error.
    /// </summary>
    private static string FirstImageIn(string renderMode)
        => FirstImage.Trim().Replace("@page \"/upload\"", $"@page \"/upload\"\n@rendermode {renderMode}", StringComparison.Ordinal) +
           $"\n\nThe `@rendermode {renderMode}` line is what makes the page interactive. Without it, in an app that sets interactivity " +
           "per page (the template's default), the page renders as static HTML and `OnChange` never fires, with no error. An app " +
           "that sets the render mode on `Routes` in `App.razor` does not need it" +
           (renderMode == "InteractiveServer" ? "." : ". The page belongs in the **.Client** project, the only one the browser can run it from.");

    // -- Shared sections -------------------------------------------------------

    private const string Install = """
        ## 1. Install

        A browser app installs `Bit.Bmage.Blazor`, which brings the engine, `Bit.Bmage`, along:

        | What you need | Package | Namespace |
        |---|---|---|
        | The `BmageEditor` / `BmageDropZone` components | `Bit.Bmage.Blazor` | `Bit.Bmage` |
        | Browser codecs, loading and export, your own UI | `Bit.Bmage.Blazor` | `Bit.Bmage` |
        | The engine: pipelines, codecs, layers, masks, metadata | `Bit.Bmage` | `Bit.Bmage` |

        ```bash
        dotnet add package Bit.Bmage.Blazor
        ```

        Install it in the project whose components use Bmage: the **.Client** project of a Blazor Web App with
        WebAssembly or Auto interactivity, and the app's one project everywhere else, an Interactive Server app
        included. Targets .NET 10 and 11.

        Then add the namespace to `_Imports.razor` of that project. Every Bmage type, in either package, is in
        the one `Bit.Bmage` namespace:

        ```razor
        @using Bit.Bmage
        ```

        The browser bridge (`_content/Bit.Bmage.Blazor/bit-bmage.js`) is imported by the library on demand. Do not
        add a `<script>` tag for it: it is an ES module, and loaded as a classic script it fails with a syntax error.
        """;

    private const string Stylesheet = """
        ## 3. Link the editor's stylesheet

        Only when the page uses the editor components. In `Components/App.razor` of the server project:

        ```razor
        <head>
            ...
            <link rel="stylesheet" href="_content/Bit.Bmage.Blazor/bit-bmage-editor.css" />
        </head>
        ```

        Without it the editor renders unstyled - a toolbar of bare buttons and no canvas frame - with no error
        anywhere. The editor also fills its container, so give that container a height
        (`<div style="height: 70vh"><BmageEditor /></div>`): a container with no height collapses to nothing.
        """;

    private const string StandaloneStylesheet = """
        ## 3. Link the editor's stylesheet

        Only when the page uses the editor components. In `wwwroot/index.html`:

        ```html
        <head>
            ...
            <link rel="stylesheet" href="_content/Bit.Bmage.Blazor/bit-bmage-editor.css" />
        </head>
        ```

        Without it the editor renders unstyled, with no error anywhere. Give the editor's container a height:
        it fills its container, and one with no height collapses to nothing.
        """;

    private const string Aot = """
        ## 4. Compile the browser project ahead of time

        Every pixel loop in Bmage is C#. On Blazor's default IL interpreter it runs **4 to 12 times slower** than
        compiled code; with AOT it takes 1 to 2.4 times as long as on desktop .NET. In the project that runs in the
        browser (the .Client project of a Web App):

        ```xml
        <PropertyGroup>
          <RunAOTCompilation>true</RunAOTCompilation>
        </PropertyGroup>
        ```

        - It needs the `wasm-tools` workload: `dotnet workload install wasm-tools`.
        - It only applies to `dotnet publish`. `dotnet run` and the debugger always interpret, so a page that feels
          slow in development may be fine once published - judge performance on a published build.
        - The download grows (`dotnet.native.wasm` went from 2.9 MB to 13 MB uncompressed) and publishing takes
          minutes. To keep `dotnet build -c Release` working on a machine without the workload, condition it on
          publishing, as this demo's client project does (`GetBmageSourceFile(path: "Demo/Client/Bit.Bmage.Demo.Client.csproj")`).
        """;

    private const string PrerenderRule = """
        ## 5. Do browser work after the first render, never during prerendering

        The server prerenders every page before the WebAssembly runtime has arrived, and there is no browser
        during that pass. Anything that needs one has to run from an event handler or from
        `OnAfterRenderAsync` - never from `OnInitialized(Async)` or `OnParametersSet(Async)`, which the
        prerender also runs:

        ```razor
        @inject IBmageImageCapabilityProvider Capabilities

        @code {
            private BmageImageCapabilities? _capabilities;

            protected override async Task OnAfterRenderAsync(bool firstRender)
            {
                // OnAfterRenderAsync never runs during prerendering; RendererInfo says whether
                // this render is the interactive one.
                if (!firstRender || !RendererInfo.IsInteractive) return;

                _capabilities = await Capabilities.GetAsync();
                StateHasChanged();
            }
        }
        ```

        What goes wrong otherwise is quiet. `IBmageImageCapabilityProvider.GetAsync` does not throw during prerendering:
        it returns the **managed** capability set with `Environment = Prerendering` - so a page that decides its
        export format in `OnInitializedAsync` concludes that AVIF is unsupported on every browser. The calls that
        need the JavaScript bridge - downloads, object URLs, the clipboard, paste listeners, remote URLs - throw
        `BmageImageCapabilityException` ("Could not load the Bmage browser module") instead.
        """;

    private const string FirstImage = """
        ## 6. Check it works

        ```razor
        @page "/upload"
        @implements IAsyncDisposable
        @inject BmageImageLoader Loader
        @inject BmageImageExporter Exporter

        <InputFile OnChange="OnChange" accept="image/*" />

        @if (_preview is not null)
        {
            <img src="@_preview" alt="Processed preview" />
            <p>@_size bytes</p>
        }

        @code {
            private string? _preview;
            private long _size;

            private async Task OnChange(InputFileChangeEventArgs e)
            {
                // Decoded, upright (EXIF rotation applied), and yours to dispose.
                using var image = await Loader.LoadAsync(e.File);

                using var processed = await BmageImagePipeline.Create()
                    .MaxSize(800, 800)
                    .Sharpen(0.3f)
                    .ExecuteAsync(image);

                // WebP where it is offered, JPEG where it is not.
                var encoded = await Exporter.EncodeWithFallbackAsync(
                    processed, [BmageImageFormat.WebP, BmageImageFormat.Jpeg],
                    new BmageImageExportOptions { Quality = 0.85 });

                if (_preview is not null) await Exporter.ReleaseObjectUrlAsync(_preview);

                _size = encoded.Length;
                _preview = await Exporter.CreateObjectUrlAsync(encoded);
            }

            public async ValueTask DisposeAsync()
            {
                if (_preview is not null) await Exporter.ReleaseObjectUrlAsync(_preview);
            }
        }
        ```

        Two things in it are easy to miss: `using` on every `BmageImageBuffer` (a 4000 x 3000 image is 48 MB of pooled
        memory, and you own what `LoadAsync` and `ExecuteAsync` return), and an object URL rather than
        `ToDataUrl()` (base64 inflates the bytes by a third and pushes them through the DOM as a string).
        """;

    // -- InteractiveWebAssembly ------------------------------------------------

    private const string WasmHeader = """
        # Bit.Bmage in a Blazor Web App - InteractiveWebAssembly

        The intended home: the image work runs on the user's device, with no pixels crossing a network. Every
        feature works once the component is interactive. What needs care is the prerender pass, which runs every
        component on the server first - with no browser.
        """;

    private const string WasmRegistration = """
        ## 2. Register the services - in BOTH containers

        A Blazor Web App has two DI containers: the client's, in the browser, and the server's, which prerenders
        every page before the runtime has downloaded. Every component is instantiated in both, so anything it
        injects (`BmageImageLoader`, `BmageImageExporter`, `IBmageImageCapabilityProvider`, `BmageImageProcessorFactory`) has to
        resolve in both - or the prerender fails with a missing-service exception, not the build. Keep the
        registration in one method in the client project and call it from both `Program.cs` files:

        ```csharp
        // Client/Extensions/IServiceCollectionExtensions.cs
        using Bit.Bmage;

        namespace Microsoft.Extensions.DependencyInjection;

        public static class IServiceCollectionExtensions
        {
            public static IServiceCollection AddAppServices(this IServiceCollection services)
            {
                services.AddBitBmageServices(options =>
                {
                    // Refuse oversized uploads before anything is decoded.
                    options.Limits = BmageImageLimits.Default with { MaxPixels = 40_000_000 };
                    options.MaxSourceBytes = 32 * 1024 * 1024;
                });

                return services;
            }
        }
        ```

        ```csharp
        // Client/Program.cs
        var builder = WebAssemblyHostBuilder.CreateDefault(args);

        builder.Services.AddAppServices();

        await builder.Build().RunAsync();
        ```

        ```csharp
        // Server/Program.cs
        var builder = WebApplication.CreateBuilder(args);

        builder.Services.AddRazorComponents()
            .AddInteractiveWebAssemblyComponents();

        // The prerender pass instantiates the client's components in THIS container.
        builder.Services.AddAppServices();

        var app = builder.Build();

        app.UseAntiforgery();
        app.MapStaticAssets();

        app.MapRazorComponents<App>()
            .AddInteractiveWebAssemblyRenderMode()
            .AddAdditionalAssemblies(typeof(Client._Imports).Assembly);

        app.Run();
        ```

        `AddBitBmageServices` registers `BmageImageLoader`, `BmageImageExporter`, `IBmageImageCapabilityProvider` and
        `BmageImageProcessorFactory` - **not** `BmageImageProcessor`, because in a browser the processor can only be built
        once the browser's codecs have been probed, which is asynchronous. Inject the factory and call
        `await Factory.GetAsync()` in a handler. Do not use `AddBitBmageHeadlessServices` here: it registers none
        of the browser services.

        This demo is exactly this setup: `GetBmageSourceFile(path: "Demo/Server/Program.cs")` and
        `GetBmageSourceFile(path: "Demo/Client/Extensions/IServiceCollectionExtensions.cs")`.
        """;

    private const string WasmCapabilities = """
        ## What works in this mode

        | Feature | Status |
        |---|---|
        | Loading from files, drag and drop, clipboard, camera, URLs | Full, once interactive |
        | PNG, JPEG, WebP, AVIF, GIF decode | The browser's codecs, probed at runtime |
        | WebP encode | Everywhere - the browser's encoder, or Bmage's managed one where the browser has none, which runs on the UI thread, so the capabilities leave it out and `EncodeWithFallbackAsync` moves on |
        | AVIF encode | Rarely - always with a fallback |
        | Pipelines, drawing, annotations, editor | Full, in C# on the user's device |
        | During prerendering | Managed codecs only, `Environment = Prerendering`, no JS bridge |
        """;

    // -- InteractiveServer -----------------------------------------------------

    private const string ServerHeader = """
        # Bit.Bmage in a Blazor Web App - InteractiveServer

        Everything works, because JavaScript interop works over the circuit - but the work happens on the server. The
        original file is sent there whole, and the managed codecs decode it and encode the result, so for most images
        only files cross the circuit, never their pixels. Bmage itself shrinks nothing before the upload, but Blazor
        can, in the user's browser: where the full size is not needed, load the file that
        `await e.File.RequestImageFileAsync("image/jpeg", 1600, 1600)` returns instead of `e.File`. The browser re-encodes
        the photo, which drops its metadata and, as JPEG, its transparency.

        Pixels cross the circuit in these cases:

        - A photo whose colours need colour management (a colour profile other than sRGB, such as the Display P3 many
          phones shoot in, or a wide gamut or HDR AVIF), or a file the managed decoder rejects, such as one over
          `Limits.MaxPixels`. The browser decodes it and streams the pixels to the server: 48 MB for a 4000 x 3000 photo.
          An over-limit file arrives scaled down to `MaxPixels`, with no exception, so compare its size with the
          original's if you keep what you loaded; one the browser would decode at more than four times that is refused
          with `BmageImageLimitExceededException`.
        - An AVIF export, which only a browser can write: the pixels are sent to it to be encoded.
        - The editor's preview, sent to the browser each time it changes.
        - Text drawn with `BmageBrowserTextRasterizer`: the browser draws it, and the bitmap of each new text is sent to
          the server. `BmageFontTextRasterizer` draws on the server instead, with the TrueType fonts you register.

        On a local network that is unremarkable; over a poor mobile connection it is not. Every user's decoded images
        share the server's memory.
        """;

    private const string ServerRegistration = """
        ## 2. Register the services

        One container, because the components only ever run on the server:

        ```csharp
        using Bit.Bmage;

        var builder = WebApplication.CreateBuilder(args);

        builder.Services.AddRazorComponents()
            .AddInteractiveServerComponents();

        builder.Services.AddBitBmageServices(options =>
        {
            // Work small: the editor's preview crosses the circuit each time it changes.
            options.MaxInteractiveDimension = 1200;
            options.Limits = BmageImageLimits.Default with { MaxPixels = 30_000_000 };
            options.MaxSourceBytes = 20 * 1024 * 1024;
        });

        var app = builder.Build();

        app.UseAntiforgery();
        app.MapStaticAssets();

        app.MapRazorComponents<App>()
            .AddInteractiveServerRenderMode();

        app.Run();
        ```

        `AddBitBmageServices`, not `AddBitBmageHeadlessServices`: the components still talk to a browser, through
        the circuit. Services are scoped, so there is one set per circuit and no browser state is shared between
        users.
        """;

    private const string ServerWhen = """
        ## 4. Do browser work after the first render

        Interactive Server prerenders too. Call browser features from `OnAfterRenderAsync(firstRender)` or from an
        event handler, never from `OnInitialized(Async)`: during the prerender there is no circuit yet, so
        `IBmageImageCapabilityProvider.GetAsync` answers with the managed set (`Environment = Prerendering`) and the JS
        calls throw `BmageImageCapabilityException`.

        There is no WebAssembly here, so `RunAOTCompilation` does not apply - the pipelines run on the server's JIT.
        """;

    private const string ServerCapabilities = """
        ## Writing for this mode

        1. Pass a `MaxSize` to `Loader.LoadAsync`, and your limits with it:

           ```csharp
           // @inject BmageOptions Options - the options AddBitBmageServices was configured with
           using var image = await Loader.LoadAsync(e.File, new BmageDecodeOptions
           {
               MaxSize = new System.Drawing.Size(1600, 1600),
               Limits = Options.Limits,
           });
           ```

           A photo the browser has to decode is then scaled down before its pixels cross the circuit. **Do not leave
           `Limits` out**: decode options you pass replace the configured limits, with the 64 megapixel default unless
           they carry their own. It is a hint only the browser's decoders take: the original file is still sent whole,
           and what the server decodes comes out at full size, so cap the size in the pipeline too:
           `.MaxSize(1600, 1600)`.
        2. Keep `MaxInteractiveDimension` low (1200) - the editor's proxy is what crosses the circuit on every edit.
        3. Prefer the headless API in a controller or minimal API for bulk work (`GetBmageSetupGuide("headless")`),
           and use the browser only for what needs one.
        4. `IBmageImageCapabilityProvider` reports `BmageImageEnvironment.BrowserServer`, so code can adapt.
        5. If images are central to the app, consider rendering the image pages with `InteractiveWebAssembly`
           instead - `GetBmageSetupGuide("wasm")`.
        """;

    // -- InteractiveAuto -------------------------------------------------------

    private const string AutoHeader = """
        # Bit.Bmage in a Blazor Web App - InteractiveAuto

        The same component runs in both modes: on the server over a circuit on the first visit, and on WebAssembly
        once the runtime has been downloaded and cached. Bmage works in both, so nothing breaks - but the first
        visit has the Interactive Server cost (the original file is sent to the server and processed there, and the
        editor's previews cross the circuit) and the later ones have the WebAssembly one (the interpreter, unless the
        client is compiled ahead of time).
        """;

    private const string AutoRegistration = """
        ## 2. Register the services - in BOTH containers

        Identical to the WebAssembly guide, and doubly required here: in Auto the server container is not only
        prerendering, it runs the components interactively until the runtime arrives.

        ```csharp
        // Server/Program.cs
        builder.Services.AddRazorComponents()
            .AddInteractiveServerComponents()
            .AddInteractiveWebAssemblyComponents();

        builder.Services.AddAppServices();   // the shared method that calls AddBitBmageServices - see the wasm guide

        app.MapRazorComponents<App>()
            .AddInteractiveServerRenderMode()
            .AddInteractiveWebAssemblyRenderMode()
            .AddAdditionalAssemblies(typeof(Client._Imports).Assembly);
        ```

        ```csharp
        // Client/Program.cs
        builder.Services.AddAppServices();
        ```

        Set `MaxInteractiveDimension` with the Server path in mind (1200 to 1600): it is the one that pays for it.
        """;

    private const string AutoGuidance = """
        ## Writing for this mode

        - Never decide anything from capabilities read during prerendering; read them in `OnAfterRenderAsync`, and
          expect `Environment` to be `BrowserServer` on a first visit and `BrowserWebAssembly` afterwards.
        - Use `BmageDecodeOptions.MaxSize` when loading, so a photo the browser decodes on a first visit, such as one in
          Display P3, does not stream full-size pixels to the server. Set `Limits = Options.Limits` next to it, from an
          injected `BmageOptions Options`: decode options you pass replace the configured limits. The managed decoders
          ignore `MaxSize`, so cap the size in the pipeline too.
        - Use `EncodeWithFallbackAsync` for AVIF: the browser does the encoding in both modes, and few browsers can
          write it. WebP needs no fallback: what the browser cannot write, the managed encoder does.
        """;

    // -- Standalone WebAssembly ------------------------------------------------

    private const string StandaloneHeader = """
        # Bit.Bmage in a standalone Blazor WebAssembly app

        The simplest setup: one project, one DI container, no prerendering, and every feature available.
        """;

    private const string StandaloneRegistration = """
        ## 2. Register the services

        ```csharp
        using Bit.Bmage;
        using Microsoft.AspNetCore.Components.Web;
        using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

        var builder = WebAssemblyHostBuilder.CreateDefault(args);
        builder.RootComponents.Add<App>("#app");
        builder.RootComponents.Add<HeadOutlet>("head::after");

        builder.Services.AddBitBmageServices(options =>
        {
            options.Limits = BmageImageLimits.Default with { MaxPixels = 40_000_000 };
        });

        await builder.Build().RunAsync();
        ```

        There is no second container and no prerender pass, so the registration mistake that catches out Blazor
        Web Apps cannot happen here. `BmageImageProcessor` is still not registered directly - inject
        `BmageImageProcessorFactory` and `await Factory.GetAsync()` for the low-level API.
        """;

    private const string StandaloneCapabilities = """
        ## What works in this mode

        Everything: the browser's codecs (WebP and usually AVIF decode, WebP encode on most browsers, the managed
        encoder on the rest), the
        clipboard, the camera, downloads and the editor. Probe rather than assume - `IBmageImageCapabilityProvider`
        encodes a real pixel in each format, because browsers asked for a format they cannot write silently
        hand back a PNG.
        """;

    // -- Blazor Hybrid ---------------------------------------------------------

    private const string HybridHeader = """
        # Bit.Bmage in a Blazor Hybrid app - MAUI, WPF, Windows Forms

        The components run in compiled .NET inside the app's own process and render into a WebView, which Bmage reaches
        over JavaScript interop. That is the Interactive Server position without the network: `IBmageImageCapabilityProvider`
        reports `BmageImageEnvironment.BrowserServer`, images are decoded and encoded by the managed codecs in the app, and
        AVIF exports, photos whose colours need colour management and files the managed decoder rejects by the WebView -
        their pixels, and the editor's previews, copied through the WebView's message channel. There is one DI container, and the pages render straight
        into the WebView.

        A working MAUI app over the same pages as the Web App samples: `GetBmageSourceFile(path: "Samples/MAUI/MauiProgram.cs")`,
        `GetBmageSourceFile(path: "Samples/MAUI/MainPage.xaml")` and `GetBmageSourceFile(path: "Samples/MAUI/wwwroot/index.html")`.
        """;

    private const string HybridRegistration = """
        ## 2. Register the services - once

        ```csharp
        // MauiProgram.cs
        using Bit.Bmage;

        public static class MauiProgram
        {
            public static MauiApp CreateMauiApp()
            {
                var builder = MauiApp.CreateBuilder();
                builder.UseMauiApp<App>();

                builder.Services.AddMauiBlazorWebView();

                builder.Services.AddBitBmageServices(options =>
                {
                    options.Limits = BmageImageLimits.Default with { MaxPixels = 40_000_000 };
                    // The pixel loops run on the device's CPU, not in WebAssembly: give an image every core.
                    options.MaxDegreeOfParallelism = Environment.ProcessorCount;
                });

                return builder.Build();
            }
        }
        ```

        `AddBitBmageServices`, not `AddBitBmageHeadlessServices`: the components still talk to a browser - the WebView.
        Services are scoped, one set per BlazorWebView. In WPF or Windows Forms the same call goes next to
        `AddWpfBlazorWebView()` or `AddWindowsFormsBlazorWebView()`.

        The sample splits this the way an app that shares its pages with a Web App would: the pages and their
        registration in a Razor class library (`GetBmageSourceFile(path: "Samples/Core/Extensions/IServiceCollectionExtensions.cs")`),
        and the MAUI app adding its own options (`GetBmageSourceFile(path: "Samples/MAUI/Extensions/IServiceCollectionExtensions.cs")`).
        """;

    private const string HybridSaving = """
        ## 4. Save files through the platform on mobile

        `BmageImageExporter.DownloadAsync` and `BmageEditor.DownloadAsync` hand the file to the WebView as a browser download.
        WebView2 on Windows saves it as Edge would; Android's WebView and iOS's WKWebView leave downloads to the app, so
        there nothing happens. Encode instead, and save the bytes with the platform:

        ```csharp
        // Or: var encoded = await editor.ExportAsync(options);
        var encoded = await Exporter.EncodeWithFallbackAsync(image, [BmageImageFormat.WebP, BmageImageFormat.Jpeg]);

        var path = Path.Combine(FileSystem.CacheDirectory, "photo" + encoded.Extension);
        await File.WriteAllBytesAsync(path, encoded.Data);

        await Share.Default.RequestAsync(new ShareFileRequest { Title = "Save the image", File = new ShareFile(path) });
        ```

        When the pages live in a Razor class library without MAUI references, put that behind an interface of your own
        and register the MAUI implementation in `MauiProgram.cs`.
        """;

    private const string HybridPerformance = """
        ## 5. Judge performance on a Release build

        There is no WebAssembly, so `RunAOTCompilation` does not apply: .NET runs compiled on the device. But the MAUI
        template sets `<UseInterpreter Condition="'$(Configuration)' == 'Debug'">True</UseInterpreter>` for Hot Reload,
        which on Android, iOS and Mac Catalyst runs Bmage's pixel loops on the Mono interpreter - the one Blazor
        WebAssembly uses, which there is 4 to 12 times slower than compiled code. A Debug build there says nothing about speed.
        """;

    private const string HybridCapabilities = """
        ## Writing for this mode

        1. Probe, do not assume by platform: the WebView's engine decides AVIF - Chromium in WebView2 and the
           Android System WebView, Safari's in WKWebView on iOS and Mac Catalyst, with its tighter canvas limits. Use
           `EncodeWithFallbackAsync` or `ChooseEncodableFormat`.
        2. Prefer PNG, JPEG and WebP for work that stays in the app: the managed codecs code them, so their pixels
           cross the WebView's bridge only when a photo's colour profile is not sRGB or the managed decoder rejects the
           file. Load with `BmageDecodeOptions.MaxSize` when the full size is not needed, so a photo the WebView decodes for
           its colours, such as one in Display P3, is scaled down before its pixels cross. Set `Limits = Options.Limits`
           next to it, from an injected `BmageOptions Options`: decode options you pass replace the configured limits.
        3. The WebView is there from the first render, so the probe always answers for it. Components shared with a Web
           App still do their browser work in `OnAfterRenderAsync`, which works in both.
        4. The editor works unchanged; `MaxInteractiveDimension` caps the previews it copies to the WebView.
        """;

    // -- Headless --------------------------------------------------------------

    private const string HeadlessHeader = """
        # Bit.Bmage without a browser - ASP.NET Core, console, worker

        The same engine with no JavaScript at all. Only the managed codecs exist: PNG, JPEG, BMP, GIF (first
        frame), WebP, AVIF and ICO for decoding; PNG, JPEG, BMP, GIF, WebP and ICO for encoding, WebP lossy or, with
        `Lossless = true`, lossless.
        **AVIF is encoded only by browsers**: asking for it here throws `BmageImageCapabilityException` ("No encoder is
        registered for Avif in this environment").
        """;

    private const string HeadlessInstall = """
        ## 1. Install

        `Bit.Bmage` alone: the engine, with no dependency on Blazor. `Bit.Bmage.Blazor` is only for apps that run in a
        browser.

        ```bash
        dotnet add package Bit.Bmage   # register AddBitBmageHeadlessServices, or construct BmageImageProcessor yourself
        ```
        """;

    private const string HeadlessRegistration = """
        ## 2. Register the services

        ```csharp
        using Bit.Bmage;   // AddBitBmageHeadlessServices lives here

        builder.Services.AddBitBmageHeadlessServices(options =>
        {
            options.Limits = BmageImageLimits.Default with { MaxPixels = 30_000_000 };
        });
        ```

        This registers `BmageImageProcessor` directly (the managed codecs need no probing), a managed
        `IBmageImageCapabilityProvider` and a `BmageFontTextRasterizer` - and none of the browser services: no
        `BmageImageLoader`, no `BmageImageExporter`, no `BmageImageProcessorFactory`, and so no `BmageEditor`.
        """;

    private const string HeadlessEndpoint = """
        ## 3. Process an upload

        ```csharp
        using Bit.Bmage;

        app.MapPost("/thumbnail", async (IFormFile file, BmageImageProcessor processor) =>
        {
            if (file.Length > 20 * 1024 * 1024) return Results.BadRequest("Too large.");

            using var buffer = new MemoryStream();
            await file.CopyToAsync(buffer);
            var bytes = buffer.ToArray();

            // Reject before decoding anything: Identify reads the header only.
            var info = processor.Identify(bytes);
            if (info is null) return Results.BadRequest("Not a supported image.");
            if ((long)info.Width * info.Height > 30_000_000) return Results.BadRequest("Too large.");

            try
            {
                var thumbnail = await processor.ProcessAsync(
                    bytes,
                    BmageImagePipeline.Create().AutoOrient().MaxSize(400, 400),
                    new BmageImageExportOptions { Format = BmageImageFormat.Jpeg, Quality = 0.8 });

                return Results.File(thumbnail.Data, thumbnail.MimeType);
            }
            catch (BmageImageDecodeException)
            {
                return Results.BadRequest("That file could not be read as an image.");
            }
            catch (BmageImageLimitExceededException)
            {
                // Few enough pixels, but a side past MaxWidth or MaxHeight.
                return Results.BadRequest("Too large.");
            }
        }).DisableAntiforgery();
        ```

        An upload is attacker-chosen input to your decoder. Keep the limits tight, check `Identify` before decoding,
        run the work with a timeout, and treat `BmageImageDecodeException` and `BmageImageLimitExceededException` as
        expected outcomes.

        An endpoint that takes an `IFormFile` expects an antiforgery token, and most hosts answer with an error without one.
        `DisableAntiforgery()` is right for an API whose callers do not authenticate with cookies; where they do, leave
        it out, call `app.UseAntiforgery()` and have the client send the token.
        """;

    private const string HeadlessConsole = """
        ## A console app, with no DI at all

        ```csharp
        using Bit.Bmage;

        var processor = new BmageImageProcessor();   // the managed codecs

        var result = await processor.ProcessBatchAsync(
            Directory.GetFiles("photos", "*.jpg").Select(path => new BmageBatchItem(File.ReadAllBytes(path), Path.GetFileName(path))),
            BmageImagePipeline.Create().AutoOrient().MaxSize(1600, 1600).Sharpen(0.3f),
            new BmageBatchOptions
            {
                MaxConcurrency = Environment.ProcessorCount / 2,
                ExportOptions = new BmageImageExportOptions { Format = BmageImageFormat.Jpeg, Quality = 0.82 },
            });

        foreach (var item in result.Succeeded) File.WriteAllBytes(Path.Combine("out", item.FileName!), item.Output!.Data);
        foreach (var item in result.Failed) Console.Error.WriteLine($"{item.FileName}: {item.Error!.Message}");
        ```

        Each worker holds a decoded image, so size `MaxConcurrency` against memory, not cores alone.
        """;

    private const string HeadlessCapabilities = """
        ## What works here

        | Feature | Status |
        |---|---|
        | PNG, JPEG, BMP, GIF (first frame), WebP, ICO decode | Managed |
        | AVIF decode | Managed, without colour management: wide gamut and HDR files decode with muted colours |
        | PNG, JPEG, BMP, GIF, WebP, ICO encode | Managed; WebP lossy or lossless, GIF one frame of up to 256 colours |
        | AVIF encode | **Not available** - browser codecs only; throws `BmageImageCapabilityException` |
        | SVG | Refused everywhere with `BmageImageDecodeException` (untrusted SVG can run scripts) |
        | Pipelines, `BmageImageCanvas` drawing, annotations, `BmageDocumentRenderer`, metadata, analysis | Full |
        | Text | `BmageFontTextRasterizer` with a registered TrueType font (`glyf` outlines; CFF fonts throw) |

        `RunBmagePipeline` runs exactly this engine with these codecs, so its byte counts are what this host would
        produce.
        """;
}
