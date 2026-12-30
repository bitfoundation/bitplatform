using System.Collections.Frozen;

namespace Bit.Bmotion.Demo.Server.Services;

/// <summary>
/// The complete wiring for adding Bit.Bmotion to a Blazor app, one hosting model at a time.
/// <para>
/// Render mode is the question an agent gets wrong most expensively here, and it fails silently
/// twice over. In a Blazor Web App the services have to be registered in <b>both</b> DI containers,
/// because the prerender pass instantiates the client's components on the server - miss one and the
/// app throws at prerender or in the browser, not at compile time. (Only a WebAssembly app that lazy
/// loads Bit.Bmotion leaves the client's out on purpose, and creates the services with
/// ConfigureBmotionServices instead.) And on Blazor Server the few
/// animations only the C# frame loop can play degrade to instant state changes by design, so an
/// animation an agent tested on WebAssembly can arrive working-but-motionless with nothing in the
/// build output to say why.
/// </para>
/// <para>
/// Each guide therefore states the container list, the capability matrix for that mode, and the
/// smallest working file set - so the answer is the same shape as the work.
/// </para>
/// <para>
/// The guides are composed from plain (uninterpolated) raw string literals: every one of them is
/// mostly C# and Razor, and an interpolated literal would mean escaping every brace in every code
/// sample - which is how a sample ends up shipped with a doubled brace in it.
/// </para>
/// </summary>
public static class BmotionSetupGuide
{
    /// <summary>The hosting models a guide exists for.</summary>
    public static readonly string[] HostingModels = ["wasm", "server", "auto", "standalone-wasm", "hybrid"];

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
        ["hosted-wasm"] = "standalone-wasm",
        ["hybrid"] = "hybrid",
        ["blazor-hybrid"] = "hybrid",
        ["maui"] = "hybrid",
        ["wpf"] = "hybrid",
        ["winforms"] = "hybrid",
    }.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);

    /// <summary>The guide for a hosting model, or null when the mode is not one of <see cref="HostingModels"/>.</summary>
    public static string? Get(string hostingModel)
    {
        var name = (hostingModel ?? string.Empty).Trim().Replace(' ', '-');

        if (_aliases.TryGetValue(name, out var mode) is false) return null;

        return mode switch
        {
            "server" => Compose(ServerHeader, Install, ServerRegistration, Imports, FirstAnimation, ServerCapabilities),
            "auto" => Compose(AutoHeader, Install, AutoRegistration, Imports, FirstAnimation, AutoGuidance),
            "standalone-wasm" => Compose(StandaloneHeader, Install, StandaloneRegistration, Imports, FirstAnimation, StandaloneCapabilities),
            "hybrid" => Compose(HybridHeader, Install, HybridRegistration, Imports, FirstAnimation, HybridCapabilities),
            _ => Compose(WasmHeader, Install, WasmRegistration, Imports, FirstAnimation, WasmCapabilities)
        };
    }

    private static string Compose(params string[] parts) => string.Join("\n\n", parts.Select(part => part.Trim()));

    // -- Shared sections -------------------------------------------------------

    private const string Install = """
        ## 1. Install

        ```bash
        dotnet add package Bit.Bmotion
        ```

        The browser bridge (`bit-bmotion.js`) ships as a static web asset of the package and is imported
        automatically the first time an animation runs. There is no `<script>` tag to add, and no
        JavaScript to write.

        Targets .NET 10 and 11.
        """;

    private const string Imports = """
        ## 3. Make the components reachable

        Add one line to `_Imports.razor` in every project that renders animations:

        ```razor
        @using Bit.Bmotion
        ```

        Without it `<Bmotion>` is not a known component and the build fails with RZ10012 - which is the
        friendly failure, unlike the DI mistake above, because the compiler catches this one.
        """;

    private const string FirstAnimation = """
        ## 4. Check it works

        ```razor
        <Bmotion Initial="Bm.To(opacity: 0, y: 20)"
                 Animate="Bm.To(opacity: 1, y: 0)"
                 Transition="Bm.Spring(bounce: 0.3, duration: 0.5)">
            <div>Hello, Bmotion!</div>
        </Bmotion>
        ```

        The element fades in and slides up on first render. If it appears without moving, the page is
        still prerendered markup: by default Bmotion renders the Initial state during prerendering and
        starts once the runtime is interactive. To play enter animations straight from the served HTML
        instead, set `o.Prerender = BmotionPrerenderMode.Animate` in `AddBitBmotionServices` (both
        containers) and link `_content/Bit.Bmotion/bit-bmotion.css` in the page head;
        `BmotionPrerenderMode.Final` serves elements at rest with no animation.
        """;

    // -- InteractiveWebAssembly ------------------------------------------------

    private const string WasmHeader = """
        # Bit.Bmotion in a Blazor Web App - InteractiveWebAssembly

        The fully supported configuration: every feature works, because the browser runs .NET and the
        engine can use the synchronous per-frame loop.
        """;

    private const string WasmRegistration = """
        ## 2. Register the services - in BOTH containers

        A Blazor Web App has two DI containers. The client's components are instantiated **twice**: once
        on the server for the prerender pass, and once in the browser. Anything they inject has to
        resolve in both places, so both `Program.cs` files call the same method.

        Put the registration in one place so it cannot drift:

        ```csharp
        // Client/Extensions/IServiceCollectionExtensions.cs
        using Bit.Bmotion;

        namespace Microsoft.Extensions.DependencyInjection;

        public static class IServiceCollectionExtensions
        {
            public static IServiceCollection AddDemoServices(this IServiceCollection services)
            {
                services.AddBitBmotionServices();

                return services;
            }
        }
        ```

        ```csharp
        // Client/Program.cs (WebAssembly)
        var builder = WebAssemblyHostBuilder.CreateDefault(args);

        builder.Services.AddDemoServices();

        await builder.Build().RunAsync();
        ```

        ```csharp
        // Server/Program.cs (the host)
        var builder = WebApplication.CreateBuilder(args);

        builder.Services.AddRazorComponents()
            .AddInteractiveWebAssemblyComponents();

        // The prerender pass instantiates the client's components in THIS container, so it has to
        // register the very same services the WebAssembly container does.
        builder.Services.AddDemoServices();

        var app = builder.Build();

        app.MapStaticAssets();

        app.MapRazorComponents<App>()
            .AddInteractiveWebAssemblyRenderMode()
            .AddAdditionalAssemblies(typeof(Client._Imports).Assembly);

        app.Run();
        ```

        > Registering in only one container is the single most common Bmotion setup bug. It fails with
        > "Bit.Bmotion's services are not registered" - at prerender when the server's is missing, in
        > the browser when the client's is - not at compile time.

        A client that lazy loads Bit.Bmotion is the one exception: it leaves the call out of the client's
        `Program.cs` only, creates the services with `Services.ConfigureBmotionServices(...)` in every
        layout that animates - with the options the server gives `AddBitBmotionServices` - and gives
        `Routes` the InteractiveWebAssembly render mode - see
        `GetBmotionGuideSection(heading: "Lazy loading on WebAssembly")`.
        """;

    private const string WasmCapabilities = """
        ## What works in this mode

        | Feature | Status |
        |---|---|
        | Tweens and springs on transforms, opacity, colours, lengths, filters, shadows | Full - played by the browser as a two-keyframe Web Animation |
        | Keyframe arrays, per-property transitions, mirrored repeats, repeat delays, arcs, inertia | Full - recorded by the engine and played by the browser |
        | `Transition.OnUpdate`, a component's `OnUpdate`, SVG `d` morphs | Full - C# per-frame loop |
        | Drag, motion values, gestures | Full |
        | Layout (FLIP) and shared-element transitions | Full |
        | Scroll timelines | Full |

        Nothing degrades. A Server app plays almost all of this too, but not quite all of it: call
        `GetBmotionSetupGuide("server")` before assuming the same of one.
        """;

    // -- InteractiveServer -----------------------------------------------------

    private const string ServerHeader = """
        # Bit.Bmotion in a Blazor Web App - InteractiveServer

        **Read the capability table at the bottom before writing any animation for this mode.** Blazor
        Server has no synchronous JS interop, so the per-frame engine cannot run. The engine hands the
        browser almost every animation instead - as a two-keyframe timeline, or as a recording of the
        frames the frame loop would have drawn - and those play normally. The few it cannot hand over
        become an instant state change - visibly, silently, and only at runtime.
        """;

    private const string ServerRegistration = """
        ## 2. Register the services

        One container, because the components only ever run on the server:

        ```csharp
        var builder = WebApplication.CreateBuilder(args);

        builder.Services.AddRazorComponents()
            .AddInteractiveServerComponents();

        builder.Services.AddBitBmotionServices();

        var app = builder.Build();

        app.MapStaticAssets();

        app.MapRazorComponents<App>()
            .AddInteractiveServerRenderMode();

        app.Run();
        ```
        """;

    private const string ServerCapabilities = """
        ## What works in this mode

        | Feature | Status on Blazor Server |
        |---|---|
        | Tweens and zero-velocity springs on transforms, opacity, colours, same-unit lengths, filters, shadows, clip paths | **Full.** A two-keyframe Web Animation with the curve as its easing, handed over in one async call |
        | Keyframe arrays, per-property transitions, mirrored repeats, repeat delays, arc paths, springs with velocity, inertia, gradients, custom properties | **Full.** Recorded by the engine at 60 Hz and played by the browser - more keyframes than a timeline, but no frame loop |
        | Enter, exit, hover, tap and variant animations | **Full** |
        | Drag | **Full.** The browser keeps the element under the pointer (the CSS `translate` property covers the round trip); one position, and one `OnDrag`, reach .NET per frame. A throw's momentum plays in the browser as a recording |
        | `Transition.OnUpdate` | **Not available** - a per-frame callback needs the frame loop, so the animation lands at once |
        | A component's `OnUpdate` | The animation plays in the browser, but `OnUpdate` is not called frame by frame |
        | SVG `d`/`points` morphs | **Jumps to the target** - Web Animations cannot animate attributes |
        | An endless `BmotionRepeat.Reverse`, per-property transitions with an endless repeat, a recording longer than 10 s | **Jumps to the target** |
        | Motion values bound to elements | **Each change is written** through async interop - no per-frame smoothing |
        | Animating a motion value itself (`AnimateAsync` on a `BmotionValue`, a `Spring` follower) | **Settles at once** - it needs the per-frame loop |
        | Layout (FLIP) and shared-element transitions | **Full.** The bridge plays them as Web Animations |

        ## Writing for this mode

        1. Animate what the design needs: colours, lengths, filters and keyframes all play here. Prefer
           `x`, `y`, `scale`, `rotate` and `opacity` where they do the same job - the browser runs them
           on its compositor, off the main thread, where a `width` or a `top` runs layout every frame.
        2. Prefer a timeline to a recording when either would do. A recording is computed on the server
           when the animation starts and sends more keyframes over the circuit (a few KB for a long
           spring); a timeline is two keyframes whatever its length.
        3. Keep out of what only the frame loop plays: `Transition.OnUpdate`, `d` morphs, an endless
           `BmotionRepeat.Reverse` (use `BmotionRepeat.Mirror`), recordings longer than 10 seconds.
        4. Check any animation you are unsure about with `AnalyzeBmotionAnimation` - it runs the real
           engine and reports which path it took, rather than guessing from this table.
        5. Make the degradation visible to the reader rather than mysterious, by injecting the
           capability flags:

        ```razor
        @inject BmotionCapabilities Caps

        @if (Caps.SupportsFrameLoop is false)
        {
            <p>The icon changes shape instantly here: this page is served over Blazor Server.</p>
        }
        ```
        """;

    // -- InteractiveAuto -------------------------------------------------------

    private const string AutoHeader = """
        # Bit.Bmotion in a Blazor Web App - InteractiveAuto

        Auto is the hardest mode to write animations for, because **the same component runs in both
        modes**: Server on the first visit, WebAssembly once the runtime has been downloaded and cached.
        An animation that needs the per-frame loop therefore works on the second visit and not on the
        first - which is the worst possible way to find out about it.
        """;

    private const string AutoRegistration = """
        ## 2. Register the services - in BOTH containers

        Identical to the WebAssembly guide, and doubly required here: in Auto the server container is not
        only prerendering, it is running the components interactively until the runtime arrives.

        ```csharp
        // Server/Program.cs
        builder.Services.AddRazorComponents()
            .AddInteractiveServerComponents()
            .AddInteractiveWebAssemblyComponents();

        builder.Services.AddDemoServices();   // the shared method - see the wasm guide

        app.MapRazorComponents<App>()
            .AddInteractiveServerRenderMode()
            .AddInteractiveWebAssemblyRenderMode()
            .AddAdditionalAssemblies(typeof(Client._Imports).Assembly);
        ```

        ```csharp
        // Client/Program.cs
        builder.Services.AddDemoServices();
        ```

        A client that lazy loads Bit.Bmotion leaves the call out of the client's `Program.cs` only; the
        server keeps it, since the first visit runs the components there - see
        `GetBmotionGuideSection(heading: "Lazy loading on WebAssembly")`.
        """;

    private const string AutoGuidance = """
        ## Writing for this mode

        Design for the Server capability set, and treat everything beyond it as an enhancement:

        1. Almost every animation plays in both modes - the browser plays it, as a timeline or as a
           recording, either way - so the first visit and the second look the same. Prefer `x`, `y`,
           `scale`, `rotate` and `opacity` where they do the job: they run on the compositor.
        2. Gate what only the frame loop plays - `Transition.OnUpdate`, SVG `d` morphs, an endless
           `BmotionRepeat.Reverse` - and any `OnDrag` handler whose result must track the pointer frame by frame (it
           runs a round trip behind on Server), on the capability flag, and give the Server path a static
           equivalent:

        ```razor
        @inject BmotionCapabilities Caps

        @if (Caps.SupportsFrameLoop)
        {
            <Bmotion Drag="BmotionDrag.Both">...</Bmotion>
        }
        else
        {
            <div>...</div>   @* the same content, without the gesture *@
        }
        ```

        3. Verify with `AnalyzeBmotionAnimation` before shipping: an animation it reports as "Frame loop
           only" is one that behaves differently on the user's first visit.
        """;

    // -- Standalone WebAssembly ------------------------------------------------

    private const string StandaloneHeader = """
        # Bit.Bmotion in a standalone Blazor WebAssembly app

        The simplest setup: one project, one DI container, and every feature available.
        """;

    private const string StandaloneRegistration = """
        ## 2. Register the services

        ```csharp
        using Bit.Bmotion;

        var builder = WebAssemblyHostBuilder.CreateDefault(args);

        builder.RootComponents.Add<App>("#app");
        builder.RootComponents.Add<HeadOutlet>("head::after");

        builder.Services.AddBitBmotionServices();

        await builder.Build().RunAsync();
        ```

        There is no second container and no prerender pass, so the registration mistake that catches out
        Blazor Web Apps cannot happen here. This is the setup for an app that loads Bit.Bmotion at
        startup; one that lazy loads it registers nothing - see
        `GetBmotionGuideSection(heading: "Lazy loading on WebAssembly")`.
        """;

    private const string StandaloneCapabilities = """
        ## What works in this mode

        Everything. The engine hands the browser what it can play - as a two-keyframe timeline or as a
        recording - and runs the rest (per-frame `OnUpdate` callbacks, `d` morphs) on the C# per-frame
        loop over synchronous interop, which a standalone WebAssembly app always has.

        ## Worth setting while you are here

        ```csharp
        builder.Services.AddBitBmotionServices(o => o.ReducedMotion = BmotionReducedMotionMode.User);
        ```

        The default is `IgnoreUnlessConfigured`, which is back-compatible rather than correct: it
        consults the operating system's reduced-motion preference only inside a `<BmotionConfig>`.
        `User` respects it everywhere, which is the web-platform default and what a new app should do.
        """;

    // -- Blazor Hybrid ---------------------------------------------------------

    private const string HybridHeader = """
        # Bit.Bmotion in a Blazor Hybrid app (MAUI, WPF, Windows Forms)

        One app, one DI container, and no prerendering: a `BlazorWebView` renders every component in the app's own
        process. .NET reaches the WebView through asynchronous interop, as it does on Blazor Server, so the per-frame
        loop does not run here either - only without a network in between. The browser plays almost every animation;
        the table at the bottom has the few it cannot.
        """;

    private const string HybridRegistration = """
        ## 2. Register the services

        In a MAUI app, in `MauiProgram.cs`:

        ```csharp
        using Bit.Bmotion;

        public static class MauiProgram
        {
            public static MauiApp CreateMauiApp()
            {
                var builder = MauiApp.CreateBuilder();
                builder.UseMauiApp<App>();

                builder.Services.AddMauiBlazorWebView();

                builder.Services.AddBitBmotionServices(o => o.ReducedMotion = BmotionReducedMotionMode.User);

                return builder.Build();
            }
        }
        ```

        A WPF or Windows Forms app makes the same `AddBitBmotionServices` call on the service collection it hands its
        `BlazorWebView`.

        `wwwroot/index.html` needs nothing added: the script imports itself, and `bit-bmotion.css` only plays enter
        animations out of prerendered HTML, which a `BlazorWebView` never has. For the same reason `o.Prerender` has no
        effect here.
        """;

    private const string HybridCapabilities = """
        ## What works in this mode

        | Feature | Status in a Blazor Hybrid app |
        |---|---|
        | Tweens, springs, keyframe arrays, per-property transitions, inertia, arcs | **Full** - played by the browser, as a two-keyframe timeline or a recording |
        | Enter, exit, hover, tap and variant animations, drag | **Full** |
        | Layout (FLIP) and shared-element transitions | **Full** |
        | `Transition.OnUpdate` | **Not available** - a per-frame callback needs the frame loop, so the animation lands at once |
        | SVG `d`/`points` morphs, an endless `BmotionRepeat.Reverse` (use `BmotionRepeat.Mirror`), a recording longer than 10 s | **Jumps to the target** |

        `BmotionCapabilities.SupportsFrameLoop` is false here, and what `AnalyzeBmotionAnimation` reports for Blazor
        Server holds for this app too: check an animation you are unsure about with it. `GetBmotionSetupGuide("server")`
        has the whole table.
        """;
}
