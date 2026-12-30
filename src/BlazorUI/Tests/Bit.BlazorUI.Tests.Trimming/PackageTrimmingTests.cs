using System.Text.RegularExpressions;
using Bit.BlazorUI.Tests.Trimming.Infrastructure;

namespace Bit.BlazorUI.Tests.Trimming;

/// <summary>
/// The trimming as an app gets it from nuget.org: the packages packed from this source tree into a feed of their own, and
/// apps outside the repository referencing them - a Blazor WebAssembly app with a service worker (a standalone PWA), a Blazor
/// Web App's server, and a Blazor Web App whose server hosts a WebAssembly client with a service worker - published with
/// the .NET 10 SDK. This is what checks the package layout (buildTransitive\bit-assets, tasks\Bit.BlazorUI.Build.dll),
/// the task loading from the package, and the SDK paths a ProjectReference never takes.
/// </summary>
/// <remarks>
/// Opt-in (RUN_PACKAGE_TESTS=1): it packs twelve packages, most multi-targeted, and publishes four apps, which restores the
/// WebAssembly toolchain of the SDK from nuget.org. The packages go into the machine's NuGet cache under a version of
/// their own (99.0.0-trimming.*), which <c>dotnet nuget locals global-packages --clear</c> takes back out.
/// </remarks>
[TestClass]
public sealed partial class PackageTrimmingTests
{
    private static readonly Lazy<(string Feed, string Version)> Packed = new(Pack);

    [TestMethod]
    [DataRow(10, "wasm")]
    [DataRow(10, "web")]
    [DataRow(10, "web-lazy")]
    [DataRow(10, "web-hosted")]
    public void AnAppReferencingThePackagesShouldPublishTrimmedBundles(int sdkMajor, string shape)
    {
        if (Environment.GetEnvironmentVariable("RUN_PACKAGE_TESTS") != "1") Assert.Inconclusive("Set RUN_PACKAGE_TESTS=1 to pack the packages and publish apps referencing them.");

        var sdk = InstalledSdks().Where(v => v.Major == sdkMajor).OrderByDescending(v => v).FirstOrDefault();
        if (sdk is null) Assert.Inconclusive($"No .NET {sdkMajor} SDK is installed.");

        var (feed, version) = Packed.Value;
        var app = WriteApp(sdk, shape, feed, version);

        var result = Publisher.Run("dotnet", ["publish", "-c", "Release", "-nologo", "-nodeReuse:false", "-o", Path.Combine(app, "publish")], app, TimeSpan.FromMinutes(20));
        Assert.AreEqual(0, result.ExitCode, $"The publish failed:\n{Tail(result.Output)}");

        var published = new PublishResult(Path.Combine(app, "publish"), result.ExitCode, result.Output);

        // The app renders BitButton and BitDropdown, and nothing of the Extras or the AI package: only their stylesheets,
        // and the scripts they reach, are in the bundles the package's pieces are put back together into.
        if (shape == "web-lazy")
        {
            // The lazy scripts: the modules the app can reach and the initializers Blazor imports, no script bundle.
            CollectionAssert.Contains(published.PublishedModules("Bit.BlazorUI"), "Callouts");
            CollectionAssert.DoesNotContain(published.PublishedModules("Bit.BlazorUI"), "BitScrollablePane");
            Assert.IsFalse(published.HasAsset("Bit.BlazorUI", "scripts/bit.blazorui.js"), "A lazy app published the script bundle.");
            Assert.IsTrue(published.ListedInitializers().Any(i => i.StartsWith("_content/Bit.BlazorUI/scripts/Bit.BlazorUI.", StringComparison.Ordinal)),
                          $"A lazy app does not list the core's initializer: {string.Join(", ", published.ListedInitializers())}");
            CollectionAssert.IsSubsetOf(new[] { "BitButton", "BitDropdown" }, published.KeptStyles("Bit.BlazorUI"));
            Assert.AreEqual(0, published.PublishedModules("Bit.BlazorUI.AI").Count, $"A lazy app published AI modules it never calls: {string.Join(", ", published.PublishedModules("Bit.BlazorUI.AI"))}");
            return;
        }

        // A bundle-mode app has Blazor import none of the lazy scripts' initializers, on any SDK.
        Assert.IsFalse(published.ListedInitializers().Any(i => i.Contains("Bit.BlazorUI", StringComparison.Ordinal)),
                       $"A bundle-mode app lists an initializer of the lazy scripts: {string.Join(", ", published.ListedInitializers())}");
        Assert.AreEqual(0, published.PublishedModules("Bit.BlazorUI").Count, "A bundle-mode app published the modules of the lazy scripts.");

        var styles = published.KeptStyles("Bit.BlazorUI");
        CollectionAssert.IsSubsetOf(new[] { "BitButton", "BitDropdown" }, styles, string.Join(", ", styles));
        CollectionAssert.DoesNotContain(styles, "BitCard");
        CollectionAssert.Contains(published.KeptScripts("Bit.BlazorUI"), "Callouts");
        CollectionAssert.DoesNotContain(published.KeptScripts("Bit.BlazorUI"), "BitScrollablePane");
        Assert.AreEqual(0, published.KeptStyles("Bit.BlazorUI.Extras").Count(s => s != "BitErrorBoundary"));
        // The packages split out of Extras, installed and rendered nothing of: their pieces are read off their own packages.
        foreach (var split in new[] { "Bit.BlazorUI.Extras.Chart", "Bit.BlazorUI.Extras.DataGrid", "Bit.BlazorUI.Extras.Editors", "Bit.BlazorUI.Extras.FileManager", "Bit.BlazorUI.Extras.Pdf", "Bit.BlazorUI.Extras.Scheduling" })
        {
            Assert.AreEqual(0, published.KeptStyles(split).Count, $"The {split} stylesheet keeps {string.Join(", ", published.KeptStyles(split))}");
            Assert.AreEqual(0, published.KeptScripts(split).Count, $"The {split} script keeps {string.Join(", ", published.KeptScripts(split))}");
        }
        Assert.AreEqual(0, published.KeptStyles("Bit.BlazorUI.AI").Count, $"The AI stylesheet keeps {string.Join(", ", published.KeptStyles("Bit.BlazorUI.AI"))}");
        Assert.AreEqual(0, published.KeptScripts("Bit.BlazorUI.AI").Count, $"The AI script keeps {string.Join(", ", published.KeptScripts("Bit.BlazorUI.AI"))}");

        published.AssertScriptsAreThePiecesInOrder("Bit.BlazorUI");
        published.AssertStylesAreThePiecesInOrder("Bit.BlazorUI");

        StringAssert.Contains(result.Output, "Bit.BlazorUI: Bit.BlazorUI/styles/bit.blazorui.css -> ");

        if (shape == "web")
        {
            // The icon stylesheet and its font, cut down to the glyphs kept: the font on Node.js, installed from the
            // package-lock.json the package ships beside its task (tasks/fonttools) - which, not found, would have the .NET cut
            // stand in for it, and say why.
            StringAssert.Contains(result.Output, "Bit.BlazorUI: Bit.BlazorUI.Icons/styles/bit.blazorui.icons.css -> ");
            StringAssert.Contains(result.Output, "Bit.BlazorUI: Bit.BlazorUI.Icons/fonts/FabMDL2.4.66.woff2 -> ");
            StringAssert.Contains(result.Output, "Bit.BlazorUI: Bit.BlazorUI.Icons/styles/bit.blazorui.icons.fluent.css -> ");
            StringAssert.Matches(result.Output, new Regex(@"Bit\.BlazorUI: Bit\.BlazorUI\.Icons/fonts/FluentSystemIcons-Resizable\.[\da-f.]+\.woff2 -> "));
            Assert.IsFalse(result.Output.Contains("since Node.js"), $"The Node.js cut of the icon font failed:\n{Tail(result.Output)}");
        }

        // The icon stylesheets the app links (Fabric MDL2's, and the Fluent set's - the Material set's in the WebAssembly
        // app) are published with their fonts; the others, which nothing of the app links, with neither.
        if (shape is "web" or "wasm")
        {
            var linked = shape == "wasm" ? "material" : "fluent";
            foreach (var set in new[] { "fluent", "material", "phosphor", "fontawesome", "bootstrap" })
            {
                var stylesheet = $"styles/bit.blazorui.icons.{set}.css";
                Assert.AreEqual(set == linked, published.HasAsset("Bit.BlazorUI.Icons", stylesheet), $"{stylesheet}: {(set == linked ? "left out, which the app links" : "published, which the app does not link")}.");
                if (set != linked) StringAssert.Contains(result.Output, $"Bit.BlazorUI: Bit.BlazorUI.Icons/{stylesheet} -> left out with fonts/");
            }
            Assert.IsTrue(published.HasAsset("Bit.BlazorUI.Icons", "styles/bit.blazorui.icons.css") && published.HasAsset("Bit.BlazorUI.Icons", "fonts/FabMDL2.4.66.woff2"),
                          "Fabric MDL2's stylesheet or its font was left out, which the app links.");

            var fonts = Directory.EnumerateFiles(published.GetAssetPath("Bit.BlazorUI.Icons", "fonts")).Select(Path.GetFileName).Where(f => f!.EndsWith(".woff2", StringComparison.Ordinal)).ToList();
            Assert.AreEqual(2, fonts.Count, $"The publish serves icon fonts the app loads none of: {string.Join(", ", fonts)}");
        }

        if (shape == "wasm")
        {
            // A standalone PWA's manifest is its own, which the SDK writes after the trimming, from the trimmed files.
            // Nothing to rewrite, then, and nothing to warn about.
            Assert.IsNull(published.ServiceWorkerRewrite, $"A standalone app's own manifest was rewritten:\n{Tail(result.Output)}");
            Assert.IsFalse(Regex.IsMatch(result.Output, "BITBLAZORUI00[45]"), $"A standalone app warned about its own service worker:\n{Tail(result.Output)}");
            published.AssertServiceWorkerListsWhatIsServed();

            // A fully offline PWA installs every file its manifest lists: the icon sets the app does not link are not among them.
            var (_, assets) = published.ReadServiceWorkerManifest();
            var icons = assets.Keys.Where(url => url.StartsWith("_content/Bit.BlazorUI.Icons/", StringComparison.Ordinal)).ToList();
            Assert.IsFalse(icons.Any(url => Regex.IsMatch(url, @"(fluent|phosphor|fontawesome|bootstrap)\.css|FluentSystemIcons|Phosphor-|FAFree|bootstrap-icons")),
                           $"The service worker is told to install icon sets the app does not link: {string.Join(", ", icons)}");
            CollectionAssert.IsSubsetOf(new[] { "_content/Bit.BlazorUI.Icons/styles/bit.blazorui.icons.css", "_content/Bit.BlazorUI.Icons/styles/bit.blazorui.icons.material.css" }, icons);
        }

        if (shape == "web-hosted")
        {
            // The server prerenders BitButton and its WebAssembly client renders BitDropdown (both asserted above): the
            // server trims the app once, off the scan of its own assemblies with the client's among them, while the client -
            // asked for its publish assets by the server - stands down rather than trim a copy nobody publishes.
            Assert.AreEqual(1, Regex.Count(result.Output, @"Bit\.BlazorUI: Bit\.BlazorUI/styles/bit\.blazorui\.css -> "),
                            $"The bundle was trimmed more than once - by the client as well as the server:\n{Tail(result.Output)}");

            // The client's service worker manifest, written from the full bundles and the Extras' vendored files before the
            // server trimmed, rewritten to what the server serves.
            Assert.IsTrue(published.ServiceWorkerRewrite is { Dropped: > 0, Rehashed: > 0 },
                          $"The client's service worker manifest was not rewritten to what the server serves:\n{Tail(result.Output)}");
            published.AssertServiceWorkerListsWhatIsServed();
        }
    }

    private static (string Feed, string Version) Pack()
    {
        var version = $"99.0.0-trimming.{DateTime.UtcNow:yyyyMMddHHmmss}";
        var feed = Path.Combine(Path.GetTempPath(), "bit-blazorui-trimming", "feed");
        if (Directory.Exists(feed)) Directory.Delete(feed, recursive: true);
        Directory.CreateDirectory(feed);

        // Built, then packed without building, the way a release is: a pack that builds a multi-targeted package on its own
        // can reach for an inner build's output before it is written.
        foreach (var package in new[] { "Bit.BlazorUI", "Bit.BlazorUI.Extras", "Bit.BlazorUI.Extras.Chart", "Bit.BlazorUI.Extras.DataGrid", "Bit.BlazorUI.Extras.Editors", "Bit.BlazorUI.Extras.FileManager", "Bit.BlazorUI.Extras.Pdf", "Bit.BlazorUI.Extras.Scheduling", "Bit.BlazorUI.AI.Core", "Bit.BlazorUI.AI", "Bit.BlazorUI.Legacy", "Bit.BlazorUI.Icons" })
        {
            var project = Path.Combine(Publisher.PackageFolder(package), $"{package}.csproj");

            var build = Publisher.Run("dotnet", ["build", project, "-c", "Release", "-nologo", "-nodeReuse:false", $"-p:PackageVersion={version}", "-p:GeneratePackageOnBuild=false"], Publisher.Root, TimeSpan.FromMinutes(20));
            Assert.AreEqual(0, build.ExitCode, $"Building {package} failed:\n{Tail(build.Output)}");

            var pack = Publisher.Run("dotnet", ["pack", project, "-c", "Release", "-nologo", "-nodeReuse:false", "--no-build", "-o", feed, $"-p:PackageVersion={version}", "-p:EnablePackageValidation=false"], Publisher.Root, TimeSpan.FromMinutes(20));
            Assert.AreEqual(0, pack.ExitCode, $"Packing {package} failed:\n{Tail(pack.Output)}");
        }

        return (feed, version);
    }

    // An app outside the repository, so neither the repository's global.json nor its Directory.Build files reach it. Returns
    // the folder of the project to publish: the app's own, or - for a server hosting a WebAssembly client - the server's,
    // beside the client's.
    private static string WriteApp(Version sdk, string shape, string feed, string version)
    {
        var tfm = $"net{sdk.Major}.0";
        var root = Path.Combine(Path.GetTempPath(), "bit-blazorui-trimming", $"app-{shape}-{sdk.Major}");
        if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        Directory.CreateDirectory(root);

        var app = shape == "web-hosted" ? Path.Combine(root, "Server") : root;
        Directory.CreateDirectory(app);

        File.WriteAllText(Path.Combine(root, "global.json"), $$"""{ "sdk": { "version": "{{sdk}}", "rollForward": "disable" } }""");
        File.WriteAllText(Path.Combine(root, "nuget.config"), $$"""
            <?xml version="1.0" encoding="utf-8"?>
            <configuration>
              <!-- A key of its own: a source of the same name disabled in the machine's own NuGet.Config would stay disabled. -->
              <packageSources>
                <clear />
                <add key="bit-blazorui-trimming-feed" value="{{feed}}" />
                <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
              </packageSources>
            </configuration>
            """);

        var packages = $"""
                <PackageReference Include="Bit.BlazorUI" Version="{version}" />
                <PackageReference Include="Bit.BlazorUI.Extras" Version="{version}" />
                <PackageReference Include="Bit.BlazorUI.Extras.Chart" Version="{version}" />
                <PackageReference Include="Bit.BlazorUI.Extras.DataGrid" Version="{version}" />
                <PackageReference Include="Bit.BlazorUI.Extras.Editors" Version="{version}" />
                <PackageReference Include="Bit.BlazorUI.Extras.FileManager" Version="{version}" />
                <PackageReference Include="Bit.BlazorUI.Extras.Pdf" Version="{version}" />
                <PackageReference Include="Bit.BlazorUI.Extras.Scheduling" Version="{version}" />
                <PackageReference Include="Bit.BlazorUI.AI" Version="{version}" />
                <PackageReference Include="Bit.BlazorUI.Icons" Version="{version}" />
            """;

        if (shape == "wasm")
        {
            // A PWA: a service worker precaching from the manifest the SDK writes.
            File.WriteAllText(Path.Combine(app, "App.csproj"), $$"""
                <Project Sdk="Microsoft.NET.Sdk.BlazorWebAssembly">
                  <PropertyGroup>
                    <TargetFramework>{{tfm}}</TargetFramework>
                    <Nullable>enable</Nullable>
                    <ImplicitUsings>enable</ImplicitUsings>
                    <ServiceWorkerAssetsManifest>service-worker-assets.js</ServiceWorkerAssetsManifest>
                  </PropertyGroup>
                  <ItemGroup>
                    <ServiceWorker Include="wwwroot\service-worker.js" PublishedContent="wwwroot\service-worker.published.js" />
                  </ItemGroup>
                  <ItemGroup>
                    <PackageReference Include="Microsoft.AspNetCore.Components.WebAssembly" Version="{{sdk.Major}}.0.*" />
                {{packages}}
                  </ItemGroup>
                </Project>
                """);
            File.WriteAllText(Path.Combine(app, "Program.cs"), """
                using Bit.BlazorUI;
                using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

                var builder = WebAssemblyHostBuilder.CreateDefault(args);
                builder.RootComponents.Add<App.Main>("#app");
                builder.Services.AddBitBlazorUIServices();
                await builder.Build().RunAsync();
                """);
            Directory.CreateDirectory(Path.Combine(app, "wwwroot"));
            File.WriteAllText(Path.Combine(app, "wwwroot", "index.html"), """
                <!DOCTYPE html>
                <html bit-icons="material"><head><base href="/" /><link rel="stylesheet" href="_content/Bit.BlazorUI/styles/bit.blazorui.css" />
                <link rel="stylesheet" href="_content/Bit.BlazorUI.Icons/styles/bit.blazorui.icons.css" />
                <link rel="stylesheet" href="_content/Bit.BlazorUI.Icons/styles/bit.blazorui.icons.material.css" /></head>
                <body><div id="app"></div><script src="_framework/blazor.webassembly.js"></script><script src="_content/Bit.BlazorUI/scripts/bit.blazorui.js"></script></body></html>
                """);
            WriteServiceWorker(app);
        }
        else if (shape == "web-hosted")
        {
            // The two projects of the Blazor Web App template: the server, publishing the app and referencing the client,
            // and the client, whose components run in WebAssembly - each referencing the packages, as the template's do. The
            // client has a service worker, as a PWA's does, whose manifest it writes before the server trims.
            File.WriteAllText(Path.Combine(app, "App.csproj"), $$"""
                <Project Sdk="Microsoft.NET.Sdk.Web">
                  <PropertyGroup>
                    <TargetFramework>{{tfm}}</TargetFramework>
                    <Nullable>enable</Nullable>
                    <ImplicitUsings>enable</ImplicitUsings>
                    <BitBlazorUITrimAssets>true</BitBlazorUITrimAssets>
                  </PropertyGroup>
                  <ItemGroup>
                    <ProjectReference Include="..\Client\Client.csproj" />
                    <PackageReference Include="Microsoft.AspNetCore.Components.WebAssembly.Server" Version="{{sdk.Major}}.0.*" />
                {{packages}}
                  </ItemGroup>
                </Project>
                """);
            File.WriteAllText(Path.Combine(app, "Program.cs"), """
                using Bit.BlazorUI;

                var builder = WebApplication.CreateBuilder(args);
                builder.Services.AddRazorComponents().AddInteractiveWebAssemblyComponents();
                builder.Services.AddBitBlazorUIServices();
                var app = builder.Build();
                app.UseStaticFiles();
                app.UseAntiforgery();
                app.MapRazorComponents<App.Main>().AddInteractiveWebAssemblyRenderMode().AddAdditionalAssemblies(typeof(Client.Picker).Assembly);
                app.Run();
                """);

            var client = Path.Combine(root, "Client");
            Directory.CreateDirectory(client);
            File.WriteAllText(Path.Combine(client, "Client.csproj"), $$"""
                <Project Sdk="Microsoft.NET.Sdk.BlazorWebAssembly">
                  <PropertyGroup>
                    <TargetFramework>{{tfm}}</TargetFramework>
                    <Nullable>enable</Nullable>
                    <ImplicitUsings>enable</ImplicitUsings>
                    <NoDefaultLaunchSettingsFile>true</NoDefaultLaunchSettingsFile>
                    <StaticWebAssetProjectMode>Default</StaticWebAssetProjectMode>
                    <ServiceWorkerAssetsManifest>service-worker-assets.js</ServiceWorkerAssetsManifest>
                  </PropertyGroup>
                  <ItemGroup>
                    <ServiceWorker Include="wwwroot\service-worker.js" PublishedContent="wwwroot\service-worker.published.js" />
                  </ItemGroup>
                  <ItemGroup>
                    <PackageReference Include="Microsoft.AspNetCore.Components.WebAssembly" Version="{{sdk.Major}}.0.*" />
                {{packages}}
                  </ItemGroup>
                </Project>
                """);
            WriteServiceWorker(client);
            File.WriteAllText(Path.Combine(client, "Program.cs"), """
                using Bit.BlazorUI;
                using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

                var builder = WebAssemblyHostBuilder.CreateDefault(args);
                builder.Services.AddBitBlazorUIServices();
                await builder.Build().RunAsync();
                """);
            File.WriteAllText(Path.Combine(client, "_Imports.razor"), "@using Microsoft.AspNetCore.Components.Web\n@using Bit.BlazorUI\n");
            File.WriteAllText(Path.Combine(client, "Picker.razor"), """
                <BitDropdown TItem="BitDropdownItem<string>" TValue="string" Items="_items" />

                @code {
                    private readonly List<BitDropdownItem<string>> _items = [new() { Text = "One", Value = "1" }];
                }
                """);
        }
        else
        {
            File.WriteAllText(Path.Combine(app, "App.csproj"), $$"""
                <Project Sdk="Microsoft.NET.Sdk.Web">
                  <PropertyGroup>
                    <TargetFramework>{{tfm}}</TargetFramework>
                    <Nullable>enable</Nullable>
                    <ImplicitUsings>enable</ImplicitUsings>
                    <BitBlazorUITrimAssets>true</BitBlazorUITrimAssets>
                    <BitBlazorUITrimIcons>{{(shape == "web" ? "true" : "false")}}</BitBlazorUITrimIcons>
                    <BitBlazorUILazyScripts>{{(shape == "web-lazy" ? "true" : "false")}}</BitBlazorUILazyScripts>
                  </PropertyGroup>
                  <ItemGroup>
                {{packages}}
                  </ItemGroup>
                </Project>
                """);
            File.WriteAllText(Path.Combine(app, "Program.cs"), """
                using Bit.BlazorUI;

                var builder = WebApplication.CreateBuilder(args);
                builder.Services.AddRazorComponents();
                builder.Services.AddBitBlazorUIServices();
                var app = builder.Build();
                app.UseStaticFiles();
                app.UseAntiforgery();
                app.MapRazorComponents<App.Main>();
                app.Run();
                """);
        }

        File.WriteAllText(Path.Combine(app, "_Imports.razor"), "@using Microsoft.AspNetCore.Components.Web\n@using Bit.BlazorUI\n");
        File.WriteAllText(Path.Combine(app, "Main.razor"), shape == "web-hosted"
            ? """
              <BitButton>Save</BitButton>
              <Client.Picker @rendermode="RenderMode.InteractiveWebAssembly" />
              """
            : (shape == "wasm" ? "" : """
              <link rel="stylesheet" href="_content/Bit.BlazorUI.Icons/styles/bit.blazorui.icons.css" />
              <link rel="stylesheet" href="_content/Bit.BlazorUI.Icons/styles/bit.blazorui.icons.fluent.css" />

              """) + """
              <BitButton>Save</BitButton>
              <BitIcon IconName="@BitIconName.Add" />
              <BitDropdown TItem="BitDropdownItem<string>" TValue="string" Items="_items" />

              @code {
                  private readonly List<BitDropdownItem<string>> _items = [new() { Text = "One", Value = "1" }];
              }
              """);

        return app;
    }

    // The development and the published service worker of a <ServiceWorker> item, the published one precaching from the
    // manifest - all the SDK needs to write the manifest and the version line.
    private static void WriteServiceWorker(string project)
    {
        Directory.CreateDirectory(Path.Combine(project, "wwwroot"));
        File.WriteAllText(Path.Combine(project, "wwwroot", "service-worker.js"), "self.addEventListener('fetch', () => { });\n");
        File.WriteAllText(Path.Combine(project, "wwwroot", "service-worker.published.js"), "self.importScripts('./service-worker-assets.js');\nself.addEventListener('fetch', () => { });\n");
    }

    private static List<Version> InstalledSdks()
    {
        var result = Publisher.Run("dotnet", ["--list-sdks"], Path.GetTempPath(), TimeSpan.FromMinutes(1));
        return SdkLine().Matches(result.Output).Select(m => Version.Parse(m.Groups["version"].Value)).ToList();
    }

    [GeneratedRegex(@"^(?<version>\d+\.\d+\.\d+)\s", RegexOptions.Multiline)]
    private static partial Regex SdkLine();

    private static string Tail(string text) => text.Length <= 6000 ? text : "..." + text[^6000..];
}
