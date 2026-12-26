# Bit.BevTools

Developer tools for Blazor applications: a live component tree with the handlers and callbacks each component bound,
a render profiler that explains *why* a component rendered, a unified activity timeline, state inspection with diffs
(the authentication state included), routing, network, WebSocket/SignalR traffic and JS interop tracking, an error
center, a DI inspector, render-mode and prerendering diagnostics for Blazor Web Apps, circuit diagnostics for Blazor
Server, performance traces for Perfetto, and an evidence-based diagnostics engine. Built as developer infrastructure
with a public extension API, minimal runtime overhead and no changes to application source.

It runs in three places, all reading the same data through the same redaction: **in the app** as an overlay
(`<BevToolsPanel />`, every host including Blazor Hybrid), in a **companion window** that shows every BevTools runtime
of a page at once (a Server circuit and WebAssembly side by side) and opens exported sessions offline, and as a
**browser extension** that adds a *Blazor* panel to the browser's DevTools.

> Targets **.NET 10 and 11** · Blazor WebAssembly, Blazor Server, Interactive Auto and static SSR. The richest
> answers (UI-event render causes, handler durations, render-diff and lifecycle timings) come from the framework's own
> diagnostics.

---

## Table of Contents

- [Installation](#installation)
- [Panel, companion window, browser extension](#panel-companion-window-browser-extension)
- [What it answers](#what-it-answers)
- [Honest capability model](#honest-capability-model)
- [Security](#security)
- [Extending](#extending)
- [Project layout](#project-layout)
- [Status](#status)

---

## Installation

```bash
dotnet add package Bit.BevTools          # Blazor WebAssembly / any Blazor host
dotnet add package Bit.BevTools.Server   # adds circuit instrumentation for Blazor Server
dotnet add package Bit.BevTools.Blex     # optional: bit Blex stores in the State panel (services.AddBevToolsBlex())
dotnet add package Bit.BevTools.Belemetry  # optional: bit Belemetry's diagnostics in a Support panel (services.AddBitBevToolsBelemetry())
dotnet tool install --global Bit.BevTools.Cli   # optional: bevtools check / compare / mcp over exports
dotnet add package Bit.BevTools.Loader   # opens BevTools on demand, and lets WebAssembly lazy load it
```

Register the services in `Program.cs`:

```csharp
using Bit.BevTools;

builder.Services.AddBitBevToolsServerServices();   // or AddBitBevToolsServices() in WebAssembly / other hosts
```

In an **Interactive Auto** solution, call `AddBitBevToolsServerServices()` in the server project and
`AddBitBevToolsServices()` in the `.Client` project, so BevTools works whichever render mode the page ends up in.
In a WebAssembly client, pass the host environment explicitly so Development-only activation does not depend on
server process environment variables:

```csharp
builder.Services.AddBitBevToolsServices(o => o.Enabled = builder.HostEnvironment.IsDevelopment());
```

In **Blazor WebAssembly**, add `<MetricsSupport>true</MetricsSupport>` to the project if you want render-diff and
lifecycle timings: the WebAssembly SDK compiles `System.Diagnostics.Metrics` out by default. The About panel says so
when it is missing, and everything else still works without it.

Then place the panel once, inside an interactive component:

```razor
@* _Imports.razor *@
@using Bit.BevTools

@* MainLayout.razor (or any interactive component) *@
<BevToolsPanel />
```

That is the whole setup. BevTools is enabled only when the host environment is `Development` (override with
`options.Enabled`), renders nothing during prerendering, and stays dormant in production builds. The browser bridge
(`_content/Bit.BevTools/bit-bevtools.js`) and its stylesheet ship as static web assets of the package and are loaded by
the panel itself, so no `<script>` or `<link>` tag is needed.
Press **Ctrl+Shift+D** or click the badge to open it; **Ctrl+K** opens search and the command palette.

### Opening it on demand, and lazy loading

An app that wants BevTools in production too, without anyone downloading it until they ask for it, references
**`Bit.BevTools.Loader`** next to `Bit.BevTools` and lets Blazor WebAssembly lazy load the latter:

```xml
<PackageReference Include="Bit.BevTools" />
<PackageReference Include="Bit.BevTools.Loader" />

<!-- the Blazor WebAssembly project; leave it out where BevTools should register at startup -->
<BlazorWebAssemblyLazyLoad Include="Bit.BevTools.wasm" />
```

```csharp
builder.Services.AddBitBevToolsLoaderServices(o => o.RegisterAtStartup = builder.HostEnvironment.IsDevelopment());
```

```razor
@* MainLayout.razor, instead of <BevToolsPanel /> *@
<BevToolsLoaderPanel />

@* the app's own "Open dev tools" button *@
@inject BevToolsLoader BevToolsLoader
@if (BevToolsLoader.CanOpen)
{
    <button @onclick="BevToolsLoader.OpenAsync">Open dev tools</button>
}
```

The loader is small, trimmable and AOT compatible, and it is the only BevTools assembly the startup code touches: an
app that lazy loads BevTools must not name a `Bit.BevTools` type in code that runs before the load, which is why the
loader repeats the few options it forwards (`ShowBadge`, `ToggleShortcut`, `TrackHttp`, `UseFrameworkInstrumentation`,
`MinimumLogLevel`, `MaxLogs`).

**Everything else - the app's panels, extensions and every other option - goes through `ConfigureBevTools`**, once for
both ways BevTools runs: it is applied when BevTools registers at startup and to every session `OpenAsync` attaches
later. The callback gets the `BevToolsOptions` typed `object`, since the startup code cannot name the type; cast it
inside. Its body is compiled when it first runs, once `Bit.BevTools` is loaded, so keep it a lambda or a method of its
own and the code that registers it names no `Bit.BevTools` type. Integration packages it uses go in
`AdditionalAssemblies`, which the loader loads with `Bit.BevTools` before any callback runs - mark them lazy wherever
`Bit.BevTools` is - and BevTools registers at startup only when all of them are among the assemblies the app started
with. `BevToolsOptions.Enabled` set there is ignored: whether BevTools runs stays the loader's decision.

```csharp
builder.Services.AddBitBevToolsLoaderServices(o =>
{
    o.RegisterAtStartup = builder.HostEnvironment.IsDevelopment();
    o.AdditionalAssemblies.Add("Bit.BevTools.Belemetry"); // <BlazorWebAssemblyLazyLoad Include="Bit.BevTools.Belemetry.wasm" /> too
    o.ConfigureBevTools(static options => AppBevTools.Configure((BevToolsOptions)options));
});

public static class AppBevTools
{
    public static void Configure(BevToolsOptions options)
    {
        options.AddPanel<AppSupportPanel>("app-support", "Support");
        options.AddBelemetry();                       // Bit.BevTools.Belemetry; AddBlex() for Bit.BevTools.Blex
        options.SensitiveNamePatterns.Add("handle");
        options.CaptureHttpBodies = true;
    }
}
```

- **Where an app's panels and extensions may live.** The router lists the public types of the assemblies it routes
  (`AppAssembly`, `AdditionalAssemblies`) as the app starts, before `Bit.BevTools.wasm` is downloaded, and a public type
  whose base type or interface lives in `Bit.BevTools` fails to load there: the app does not start. So in such an
  assembly a panel that needs nothing of BevTools stays a plain component (`BevToolsTab` is optional: a panel gets no
  parameters and injects the app's services like any component), while a panel that reads the session
  (`: BevToolsTab`), an `IBevToolsExtension`, an `IBevToolsCommand` or a rule is an `internal` C# class (a `.razor`
  component is always public), or lives in an assembly of its own, listed in `AdditionalAssemblies` and marked lazy,
  that the router does not route. A public type that only *names* `Bit.BevTools` types in its members, like
  `AppBevTools` above, is safe. The [lazy loading sample](Samples/Lazy) has one of each, checked published, trimmed and
  AOT-compiled.
- **Opening a given panel.** `OpenAsync("errors")`, `OpenAsync("logs", "level:warning")` or `OpenAsync("app-support")`
  opens BevTools on that panel, a built-in one or one the app added, with the query in its filter: an error boundary's
  "diagnose" button, a hidden support gesture. A panel the session does not have leaves the panel as it was, and
  `Problem` lists the ones it has. The same works for a BevTools registered at startup.
- **When the download fails.** It fails exactly when someone troubleshoots: offline, on a flaky connection. `OpenAsync`
  returns false, `DownloadFailed` turns true, so the app can offer a fallback of its own, and `Problem` says what
  happened in plain words ("the browser is offline", "the server answered HTTP 503", "no answer from the server"). A
  browser that reports being offline is not asked to download anything, and the next `OpenAsync` once it is online
  downloads it; a download the runtime attempted and lost stays lost until the page is reloaded (the runtime keeps the
  failure), which `Problem` says too.
- **Prefetching.** `PrefetchAsync()` downloads and loads `Bit.BevTools` and `AdditionalAssemblies`, and the panel's
  script and stylesheet, without attaching anything - BevTools observes nothing until it is opened - so an `OpenAsync`
  later in the page needs no connection. Call it when the app is idle, for the people the app offers BevTools to
  (`IsAuthorizedAsync`); it asks no `Authorize` itself, since it shows nothing. Where `CanOpen` is false it downloads
  nothing.
- **PWAs.** What survives a reload is up to the browser's cache and the app's service worker. A service worker that
  downloads lazy assemblies only on first use never has `Bit.BevTools.wasm` cached when it is needed offline: list it,
  the integration packages' assemblies in `AdditionalAssemblies`, and `_content/Bit.BevTools/bit-bevtools.js` and
  `bit-bevtools.css` among the assets it caches up front - their fingerprinted names are in the publish output's
  service worker assets manifest (`service-worker-assets.js`) - or have the app call `PrefetchAsync` while it is online.

- **Registered at startup.** When `Bit.BevTools` is among the assemblies the app starts with and should run from the
  first render (`RegisterAtStartup`; Development by default), the loader registers it exactly as
  `AddBitBevToolsServices` does and `<BevToolsLoaderPanel />` renders the panel from the start; with `Authorize` set,
  once an `OpenAsync` it accepted. BevTools does not open the panel by itself while a page prerenders, so with
  `Authorize` set the *Prerendering* panel has a summary only when the app's own code called `OpenAsync` during
  prerendering and `Authorize` accepted it. Either way the summary is persisted only when `ValueAccess` is `Full`
  (see [Security](#security)).
- **Attached on demand.** Otherwise it installs hooks that cost next to nothing until BevTools is attached: a
  pass-through `IComponentActivator` (the renderer takes its activator when it is created, so this is the only way in
  without reflection), pass-through handlers in every `IHttpClientFactory` pipeline, the framework's ActivitySource and
  meters (.NET 10; a renderer reads them when it is created too), and the service collection for the Services panel.
  `BevToolsLoader.OpenAsync()` then loads `Bit.BevTools` (through `LazyAssemblyLoader` in Blazor WebAssembly), attaches
  it to the running app and opens the panel. It reads the components that already exist from the renderer and sees
  everything that happens from then on; what happened before stays unrecorded, except what the parts named in
  `AutoStart` collected. The session ends with the scope.
- **Parts that start with the app (`AutoStart`).** Logging is the part an app wants from the first line, so
  `AutoStart = BevToolsAutoStart.Logs` has the loader capture what the app's `ILogger`s write from the moment its logger
  factory is built, on its own: nothing of `Bit.BevTools` is loaded or downloaded, no component is instrumented and
  no render measured, so the app pays for that part alone (0.7 µs and 690 B per entry, against 9.5 µs and 6.8 KB for
  a session's full recording in the same run, for an entry with an integer and a string, see [performance](docs/performance.md#log-entries)). It keeps the newest `MaxLogs`
  entries at `MinimumLogLevel` or above (both forwarded to the session) and counts the rest; it holds texts and
  immutable scalars, never the objects the app logged. The session `OpenAsync` attaches takes them over into its Logs
  panel, ahead of what it records itself, reading them then at its value access and redacting them like any entry;
  they carry no sender, UI event, timeline row or Errors entry, which take a session that did not exist yet, and the
  panel and About say so. In a process that serves one user the first session attached takes them; on Blazor Server
  they are kept per circuit (what was logged on its dispatcher, once its first component was created) and only where
  an attach is allowed, all circuits within ten times `MaxLogs` (a circuit that holds more gives up its oldest entries
  to a newer one, so the circuit being opened keeps its share); outside Development, where such a session reads no
  values, they are kept as names, types and templates only, without running any of the values' code (no formatter,
  `ToString`, count or exception message). An entry written outside every circuit is nobody's, and so is one written
  where the loader allows no attach, even if the app attaches a session itself with `BevToolsOptions.Enabled`. Until
  a session takes them over, the entries stay in the process's memory as they were logged: the redactor is part of
  `Bit.BevTools`, which is not loaded yet, so they are redacted at the handover, before any panel, export or protocol
  answer can show them. A BevTools registered at startup runs
  whole from the first render and starts no part of its own.

```csharp
builder.Services.AddBitBevToolsLoaderServices(o =>
{
    o.RegisterAtStartup = builder.HostEnvironment.IsDevelopment();
    o.AutoStart = BevToolsAutoStart.Logs;
});
```

- **Hand-built `HttpClient`s** record through `BevToolsHttpHookHandler`, which passes requests through until BevTools
  runs. Put it closest to the transport handler so every retry attempt is recorded.
- **Blazor Server.** In a process that serves many users, `CanOpen` is false outside Development unless
  `AllowInMultiUserHost` is set **together with** `Authorize`, a callback that decides who may open it: the panel would
  otherwise show whoever opens it the server side objects of their circuit. `OpenAsync` asks `Authorize` before
  anything is loaded, on every open, and treats an exception as a refusal (`Problem` names the exception, the app's log
  holds its message); `IsAuthorizedAsync()` lets the app show its button only to those people, and treats an exception
  as a refusal too without logging it, since it runs on every render of the button, for every visitor. Such a session
  reads no application values (`ValueAccess` is `None`, see
  [Security](#security)) unless the app says otherwise, and every attach writes a warning to the app's own log
  (category `Bit.BevTools`). WebAssembly and Blazor Hybrid only ever show users their own process.

```csharp
builder.Services.AddBitBevToolsLoaderServices(o =>
{
    o.AllowInMultiUserHost = true;
    o.Authorize = async services =>
    {
        var state = await services.GetRequiredService<AuthenticationStateProvider>().GetAuthenticationStateAsync();
        return state.User.IsInRole("Developer");
    };
});
```

An app that trims keeps `Bit.BevTools` whole once it uses it, the loader's reference by name included (an
`ILLink.Descriptors.xml` embedded in the assembly), so a lazily loaded copy keeps everything it reflects over; an app
that references it but never uses it ships none of it. AOT builds cannot lazy load and start with it instead. Under
Native AOT (a Blazor Hybrid app's Android build), what needs IL or the methods on the stack - source locations, the
component that sent a request or logged, a lambda's target - is a gap the About panel names, and an object shows its
members only when it is a component or a type the app keeps for reflection. In Blazor
WebAssembly, render-diff and lifecycle timings still need `<MetricsSupport>true</MetricsSupport>`; consider it for
Development only.

Without the loader, `BitBevTools.Attach(serviceProvider)` attaches BevTools from a component rendered after the load
(then render `<BevToolsPanel />` from that scope). It falls back to reflection where the loader has hooks: it replaces
the renderer's activator and wraps the handler of the `HttpClient` registered in DI, and cannot see `IHttpClientFactory`
clients or the DI graph; in an app that called `AddBitBevToolsLoaderServices` it uses the loader's hooks instead. In a
server process outside Development it stays off unless `BevToolsOptions.Enabled` is true. Either way the session ends
with its scope, and a BevTools registered at startup but left off does not stand in the way of an attach. The About
panel lists exactly what an attached session can see.

The [lazy loading sample](Samples/Lazy) does all of this in a Blazor Web App - its project file leaves the mark out of
AOT builds, where the loader then finds `Bit.BevTools` among the assemblies the app started with - and the
[end-to-end suite](Tests/Bit.BevTools.Tests.E2E) runs its published copy in a browser, trimmed and AOT-compiled: the
app moves between its pages without downloading `Bit.BevTools.wasm`; its "Open dev tools" button downloads it once and
opens a panel that lists the components that existed before the attach and follows the app from then on, with the
app's own panels, extension and options from `ConfigureBevTools`; "Get support" opens it right on the app's panel;
opening offline says so and works once back online; a prefetched BevTools opens offline; and a deep link, prerendered
by a server that serves many users, offers the button only once the page runs in the browser.

---

## Panel, companion window, browser extension

BevTools is split the way the browser's own developer tools are: an **agent** in each .NET runtime (the session that
instruments the renderer), a **protocol** it answers (`BevToolsProtocol`), and **frontends** that read it.

```
 .NET runtime (circuit or WebAssembly)            page                         frontends
 ─────────────────────────────────────    ───────────────────────────    ──────────────────────────────
 BevToolsSession ── BevToolsJsBridge ─────────► page hub (bit-bevtools.js) ──► in-app panel (Razor)
   instrumentation   [JSInvokable]           window.__BIT_BEVTOOLS__  ──► companion window (opener)
   stores, rules     Protocol(...)           targets · traffic        ──► browser extension (DevTools)
```

| Frontend | Where | Strengths |
|---|---|---|
| **In-app panel** `<BevToolsPanel />` | Inside the app, every host (Server, WebAssembly, Auto, Blazor Hybrid) | Live object inspection, Razor panels contributed by extensions, nothing to install |
| **Companion window** `⧉` in the panel header, or `_content/Bit.BevTools/companion.html` | A window of its own, same origin | Every runtime of the page at once; renders nothing into the app, so on Blazor Server it does not add BevTools' own render batches to the circuit it measures; opens exported sessions offline (*Open file*, or drop the file) |
| **Browser extension** `Bit.BevTools.Extension` | A *Blazor* panel in Chromium or Firefox DevTools | The same frontend as the companion, where developers already look; asks for no permission and injects no content script ([README](Bit.BevTools.Extension/README.md)) |

**Several runtimes on one page.** A Blazor Web App can run a Server circuit and the WebAssembly runtime on the same
page. Each runtime that renders a `<BevToolsPanel />` attaches to the page hub as a *target*; page-level facts (JS
errors, failed resource loads, CSP violations, WebSocket traffic, enhanced navigation) reach every target, JS → .NET
calls go to the runtime that received them, and the panel header offers a switch to the other runtime's panel. The
companion window and the extension list every target. A runtime appears there once its panel has rendered; set
`Ui.ShowBadge = false` to keep that panel invisible on the page and use only the external frontends.

**Small screens and touch.** The panel follows its own size, not the window's: once it is narrower than 640 px (a
phone, or the panel docked right) its header buttons keep only their symbols, the tabs become one row that scrolls
sideways, and every list stacks above its details. A screen lower than 500 px (a phone on its side) gets the same
header. On a phone each size is taller (Small half the screen, Large all
of it), the panel stays clear of the notch and the home indicator, and on a touch screen buttons and rows grow to a
finger's size and text fields to 16 px, so iOS does not zoom the page in when one is focused. *Pick* works with a
tap, and the page still scrolls while picking: a swipe, a pinch, or the tap that stops a page still scrolling from a
flick picks nothing. The companion window stacks the same way.

**Performance traces.** *About → Export performance trace* (or `>trace` in the palette, or *⬇ Trace* in the companion)
downloads the timeline in the Chrome Trace Event format, which [ui.perfetto.dev](https://ui.perfetto.dev) and the
Chrome DevTools Performance panel open as they are: render batches with every component render nested inside, UI
events and navigations, HTTP requests and JS interop calls on tracks of their own, state changes, errors and findings
as markers, and arrows from each event to the batches and requests it caused. The palette's *Export performance trace
since the profiler baseline* exports only what happened after the last baseline reset.

---

## What it answers

| Question | Where |
|---|---|
| Which components exist, with what parameters, cascading values, state and services? | Components |
| Why did this component render, and how many times / how long? | Components → Rendering, Profiler |
| Did it *need* to render, or did the parent re-apply identical parameters? | Components → Rendering (*forced re-renders*), Diagnostics |
| What did this one click cost, across every component? | Profiler → *Reset*, click, read *since reset* |
| What do all 500 rows of my list cost together? | Profiler → *by type* |
| What did one render batch render, and where did its time go? | Profiler → a batch in *Recent render batches* → cost tree (self and with descendants), or *Time*: each render on a time axis |
| Which page costs the most rendering, and in which components? | Profiler → *Renders per page* |
| Which components allocate the most per render, and did my change make one allocate more? | Profiler → *Allocated* (per render in each row's title), the inspector's *Rendering*; *Compare…* and `bevtools compare` flag more bytes per render; Diagnostics (*render.allocations*) |
| Did my change make anything render more often or for longer? | Profiler → *Compare…* with the export from before the change; in CI, `bevtools compare before.json after.json` (`Bit.BevTools.Cli`), or `BevToolsProfileComparison.Compare` and `ToMarkdown()` in a test |
| Can CI fail a build on what BevTools found? | `bevtools check session.json` (`Bit.BevTools.Cli`), or `BevToolsSessionCheck.Check` in a test |
| What happened when I clicked, and what did it cause (renders, HTTP, JS, state)? | Timeline (select an event: *caused by* / *caused*) |
| What changed in my state container and which click did it? | State (history with before/after diffs, details, a filter) |
| Can I go back to the state before that change? | State → a change → *⟲ restore* puts back the state right *after* that change, so to undo a change restore the one just before it; for a provider that implements `IBevToolsStateRestorer` (Development and single-user hosts) |
| Which HTTP requests ran, how long, which failed, what triggered them, which component sent them? | Network (*Sent from* in a request's detail and per endpoint) |
| Which database queries did that click run, and is one of them running once per row? | Logs → *Database* (EF Core's commands by SQL, with times and senders), Diagnostics (*db.per-item*, *db.slow*) |
| What did the request send and what came back? | Network → a request → *Request body* / *Response body*, with `CaptureHttpBodies` (off by default; text, bounded, redacted) |
| Can an AI coding agent investigate what BevTools recorded? | `bevtools mcp session.json` (`Bit.BevTools.Cli`): a read-only MCP server over exports |
| Which trace did this request start on the server, and what did my app log in it? | Network → a request → *Trace* (the `traceparent` it carried) and *logs in it*; Logs → *requests in it* |
| Did a fire-and-forget task fail silently? | Errors (source *task*, WebAssembly and Hybrid) |
| How do I find this moment again in a long recording? | Timeline → *⚑ Mark*, or `>mark before the fix` in the palette |
| Is this the same error again, with another id in its message? | Errors → *Groups*, Diagnostics (*error.repeated* counts by group) |
| Which endpoints are slow at the 95th percentile, or called once per list row? | Network → *Endpoints* (ids in the path as `{id}`), Diagnostics (*http.per-item*) |
| Which JS interop calls are slow or excessive, and from which component? | JS Interop |
| Where did this exception come from and what preceded it? | Errors |
| What did my loggers write during this click, from which component, with which values and trace id? | Logs (filter `level:warning` - a minimum - or `level:debug,error` - exactly those -, `category:`, `event:`, `trace:`, text and a `/regular expression/`; *Categories*; *copy* puts an entry on the clipboard as text), Diagnostics (*log.flood*) |
| Did my app catch an exception and only log it? | Errors (source *log*: an application entry at Error or above), Logs |
| What is registered in DI, with which lifetimes, dependencies and mistakes? | Services |
| Is my circuit blocked, reconnecting, dying? | Circuit (Server), Browser |
| Which component rendered *this* part of the page? | ⌖ *Pick* (header, palette `>pick`, companion, extension), then click it; the browser extension also follows the Elements panel's selection |
| Where is this component in the page, and what re-renders as I use it? | Hover a tree row, *Show in page* in the inspector; *flash renders* in the Components toolbar outlines components as they render (blue once … red 10+ times) |
| Why does my form accept invalid input, or fail without saying why? | Forms (fields, each validation and its outcome, what validates and what displays), Diagnostics (*forms.validation*) |
| What can stop navigation away from this page, and is my app bouncing between two pages? | Routing → *Navigation guards*, *Navigation history* (with what each navigation rendered), Diagnostics (*navigation.loop*) |
| Which parts of my page can a keyboard or screen-reader user not use, and in which component? | Browser → *Accessibility* → *Check the page* (markup facts, each with its component and *Show*), Diagnostics (*a11y.page*) |
| Is memory growing, and when did the garbage collector pause? | Runtime → *Memory over time* (the heap, each full collection, WebAssembly memory), Timeline (a *gc* event per full collection), Diagnostics (*memory.growth*) |
| Is something keeping disposed components alive, and what? | Runtime → *Disposed components still alive* (*Collect garbage and check*), Diagnostics (*memory.retained-components*): the service event, lambda, object inside a service, `@ref` of a component still on the page, `DotNetObjectReference` or timer that holds them, one finding per type of retained page - two retained instances of one page are one finding, counting what both rendered |
| Where is this component, or this handler, written? | Components → *Type & source* and *Event handlers & callbacks*: `Counter.razor:53`, a link that opens your editor (`Ui.EditorUrlTemplate`), from the app's symbols |
| Which handlers does this component bind, and which callbacks does it pass to its children? | Components → *Event handlers & callbacks* (read from its latest render tree) |
| When was it created, initialized, first rendered; is a render queued? | Components → *Lifecycle* |
| Where does each render mode start, and what renders on which runtime? | Components (⚡ on each boundary), Runtime |
| What did prerendering do, and is my data loaded twice? | Runtime → *Prerendering*, Diagnostics (*Data fetched twice*) |
| Which route is this: page, template, route values, query; which routes exist and what do they require? | Routing |
| Who is signed in, with which roles and claims, and since when? | State → *Authentication*, Routing |
| How big are the render batches my circuit sends, and how long does the browser take to apply them? | Network → *WebSockets*, Diagnostics |
| What did my app's SignalR hubs send and receive? | Network → *WebSockets* (by message kind; never payloads) |
| Did a `_framework` file fail to load, or a Content Security Policy block something? | Errors (*resource*, *csp*) |
| Which clicks and key presses feel slow, and which part - input delay, my handler, rendering the frame? Is the main thread blocked? | Browser → *Responsiveness* (each interaction to the next paint, INP, long frames with the scripts in them; on WebAssembly the .NET handler that ran), Diagnostics (*browser.slow-interaction*, *browser.long-frame*) |
| How is the thread pool / heap / WebAssembly runtime doing? | Runtime (per platform: Server process, WebAssembly runtime, .NET runtime) |
| What is BevTools itself costing me? | About → overhead |
| How do I share what I found? | About → *Export session (JSON)* / *Copy report (Markdown)* / *Export performance trace*, or `>export`, `>trace` in the palette |

Diagnostics rules turn symptoms into causes with evidence, e.g. *"ProductList rendered 87 times in 2 s: 81 × parent
re-render (Products), 6 × UI event (oninput → FilterBar.OnQuery). Consider ShouldRender…"*, or *"GET /api/products?q:
6 requests in 2 s; triggered by oninput → FilterBar.OnQuery; 5 started while the previous one was still running"*
(debounce the input, cancel the superseded request).

**Pause** (header button or `>pause`) freezes every buffer so what you are reading is not evicted by a busy
application; errors are still collected, and the resume marker says how many renders were skipped meanwhile.

---

## Honest capability model

BevTools never fakes data. Every piece of information is classified in the About panel and in
[docs/capabilities.md](docs/capabilities.md) as *Available*, *Partially available*, *Requires instrumentation*,
*Requires application integration*, *Requires runtime support* (.NET 10 activities/metrics), *Not technically
reliable* or *Not available*, with the reason.

How the information is obtained, in short:

* **Component instances**: the public `IComponentActivator` hook. No reflection, no source changes.
* **Hierarchy, batches, render timing**: cached reflection accessors over `ComponentBase` / `Renderer` internals
  (public `ComponentState` since .NET 8). Every accessor is optional; when a member is missing the capability is reported
  as unavailable instead of crashing.
* **UI events, navigation, lifecycle and diff timings**: the framework's own `Microsoft.AspNetCore.Components`
  ActivitySource and meters (.NET 10). `AddBitBevToolsServices` registers them through the public
  `ComponentsMetricsServiceCollectionExtensions.AddComponentsTracing/AddComponentsMetrics`, because outside
  server-side rendering the framework does not register them itself — without that, WebAssembly could not answer
  *why did this render?* at all. Turn it off with `options.UseFrameworkInstrumentation = false`.
* **HTTP**: `IHttpMessageHandlerBuilderFilter` (all `IHttpClientFactory` clients). Bodies only with `CaptureHttpBodies`
  (off by default; text, bounded, redacted, never a stream, Development or single-user hosts at value access Full).
* **JS interop**: `IJSRuntime` injected into components is wrapped on the first render (calls made earlier, from
  `OnInitialized`, are not attributed); `IJSRuntime` is *not* decorated in DI because the framework casts it to its
  concrete type.
* **Errors**: render wrapper + Blazor's own logger categories + browser `error`/`unhandledrejection` + the
  application's own entries at Error or above.
* **Logs**: an `ILoggerProvider` (alias `BevTools`, so `Logging:BevTools:LogLevel` configures it alone) that records
  what is logged while a session's code runs, at `MinimumLogLevel` (Information) or above, after the host's own
  logging configuration. Work that left the renderer's dispatcher - a library awaiting with `ConfigureAwait(false)`,
  a task a handler started - is attributed through the `Activity` of the UI event or navigation it descends from; an
  entry written outside every session (the request pipeline of a server, a hosted service) is nobody's. Each entry's
  template values and scopes are read through the inspector, at the session's value access, and redacted; a value
  redacted by its name is redacted in the message too. `TrackLogs = false` turns it off; `CaptureLogCallers = false`
  skips the stack walk that names the sending component. A session attached on demand also shows what was logged
  before it, when the loader's `AutoStart` captured it.
* **Circuits**: `CircuitHandler` (lifecycle, connection state, inbound message processing time) +
  Blazor's `components-reconnect-state-changed` in the browser (dispatched on the app's own reconnect dialog).
* **Event handlers and callbacks**: the frames of the component's latest render, which the renderer keeps
  (`ComponentState.CurrentRenderTree`, through `BevToolsBlazorReflection`): attribute frames with event handlers, `@bind`'s
  change handlers, and `EventCallback` parameters on child component frames, each named by the method it runs.
* **Render modes**: what the renderer assigned to each component (`@rendermode`, `[RenderMode*]`), read once, on its
  first render.
* **Routing**: the `RouteView`'s `RouteData` and the `Router`'s assemblies - public parameters of components BevTools
  already tracks; the template that matched when `RouteData.Template` carries it (.NET 10), otherwise inferred only when a page
  has a single `@page`, and labeled so.
* **Authentication**: the scope's `AuthenticationStateProvider` and its `AuthenticationStateChanged` event, found by
  name (BevTools does not depend on the Authorization package); asking it for the current state is BevTools' own work,
  so a provider that calls an API meanwhile does not show up as application traffic.
* **Prerendering**: the prerendering panel persists a bounded summary through `PersistentComponentState`, the
  framework's own channel to the interactive render, which takes it back.
* **WebSocket traffic**: the browser bridge counts the page's WebSocket frames by direction and decodes the SignalR
  envelope only (message type and target, the render batch id and size, the ids that mark BevTools' own reports),
  for the JSON and MessagePack/blazorpack hub protocols; arguments are skipped, never kept.
* **Browser failures**: capture-phase `error` events for elements that failed to load, `securitypolicyviolation`,
  and Blazor's `enhancedload` for enhanced navigation.

The design behind it - how render causes are decided, how late diff measurements are matched to their batch, how
BevTools keeps from observing itself, session isolation per circuit - is in [docs/architecture.md](docs/architecture.md),
and its measured cost in [docs/performance.md](docs/performance.md). How BevTools got here - the audit against other
developer tools, the plan and what each improvement round changed and verified - is in [docs/audit.md](docs/audit.md),
[docs/roadmap.md](docs/roadmap.md) and [docs/progress.md](docs/progress.md).

---

## Security

An application never has to expose a secret to use BevTools, and production inspection is opt-in and restricted.

**Where it runs.** Development only by default. Outside Development it runs only where the app turns it on:
`BevToolsOptions.Enabled`, or opened on demand (Bit.BevTools.Loader, `BitBevTools.Attach`). In a process that serves
many users (Blazor Server, prerendering, static rendering) opening it on demand takes `AllowInMultiUserHost` *and* an
`Authorize` callback that decides who may look, asked on every open; each such attach is logged by the app
(`Bit.BevTools` category, Warning). A bare `BitBevTools.Attach` there needs `Enabled = true` from the app's own code.

**How much it reads: `BevToolsOptions.ValueAccess`.** Structure, counts, timings, causes, events, requests and errors
are recorded at every level; what differs is how much of the application's own values is read.

| Level | Parameters, fields, state, claims | Default |
|---|---|---|
| `Full` | Read and shown, expandable member by member, redacted | Development, and every single-user host (WebAssembly, Blazor Hybrid): people only ever see their own data there |
| `Shallow` | Scalars only (numbers, booleans, enums, dates, strings that do not look like credentials); objects show their type and size, never their members or `ToString` | — |
| `None` | Names and types only; header values and browser storage previews are not read either | Outside Development in a process that serves many users, where a circuit's objects can reach other users' data (a singleton cache) |

Forced re-render detection needs `Full` (it compares parameters member by member) and says *not compared* below it.
The prerendering summary travels in the page's HTML, so it is only persisted with `Full`.

**What is redacted, at every level.** Redaction happens where data is captured, so nothing downstream - panel, export,
trace, protocol, companion, extension - can show more:

* Names: members, dictionary keys, headers, query and fragment parameters, storage keys and claim types matching the
  sensitive patterns (`password`, `token`, `authorization`, `cookie`, `connectionstring`, `apikey`, `secret`, `otp`,
  `totp`, …; `BevToolsOptions.SensitiveNamePatterns`). A pattern matches anywhere in the name, case-insensitively
  (`accesstoken`, `newpwdconfirm`), except `otp` and `ssn`, which hide inside ordinary words and match only where they
  start or end a word of the name: `otp` catches `?otp=`, `UserOtp` and `otp_code` but not `NotPublished` or
  `Footprint`, and `ssn` not `ClassName`.
  `[BevToolsSensitive]` on fields, properties, auto-properties and a record's positional parameters; `[BevToolsIgnore]`
  hides members or whole components.
* Shapes, whatever they are called: JSON Web Tokens, bearer tokens, PEM private keys, connection strings and key/value
  text carrying a password or key, and the token formats of AWS, GitHub, Slack, Stripe, Google and OpenAI-style keys.
  Free text - exception and log messages, JavaScript errors, stack traces - keeps its readable part
  (`Server=db;Password=«redacted»`).
* Pairs: the value of a `KeyValuePair`, claim or cookie whose name is sensitive (`Authorization: …`, an `access_token`
  claim), including in the pair's `ToString`.
* Never read at all: `IConfiguration` and its providers and sources, `IOptions<T>`/`IOptionsMonitor<T>`/
  `IOptionsSnapshot<T>`, credentials and key material (`NetworkCredential`, `SecureString`, certificates, keys), request
  and response bodies (unless the app turns on `CaptureHttpBodies`), DI instance values, WebSocket payloads (only sizes and SignalR message kinds), and browser
  storage values that look sensitive (redacted in the browser, before they reach .NET).

Circuit ids are truncated; SignalR connection ids in socket URLs are redacted in the browser. Nothing is sent anywhere:
all data stays in the session's memory, bounded by ring buffers (`MaxEvents`, `MaxRendersPerComponent`, …). Exports,
traces and protocol answers contain exactly what the panels show, with the same redaction; exports omit browser
storage previews.

**External frontends.** The page hub (`window.__BIT_BEVTOOLS__`) appears when an enabled runtime first attaches to the
page and stays until the page is left; with no runtime attached it lists none and reaches none. It gives page script
nothing it could not already reach (the panel's own JS interop reference). The
companion window reads it from the page that opened it, same origin only. The browser extension asks for no
permission, has no content script, and reaches the page only through DevTools' `inspectedWindow.eval` while DevTools is
open on that tab; request data it sends is always a string literal, never code.

---

## Extending

```csharp
public sealed class MyLibraryBevTools : IBevToolsExtension
{
    public string Name => "MyLibrary";
    public void Configure(IBevToolsExtensionBuilder b) => b
        .AddPanel(new BevToolsPanelDescriptor("mylib", "MyLibrary", typeof(MyPanel)))
        .AddStateProvider(sp => new StoreAdapter(sp.GetRequiredService<MyStore>()))
        .AddDiagnosticRule(new MyRule())
        .AddCommand(new MyCommand())
        .AddValueFormatter(typeof(Money), v => ((Money)v).ToString("C"))
        .HideComponentsInNamespace("MyLibrary.Internal");
}

services.AddBitBevToolsServices(o => o.Extensions.Add(new MyLibraryBevTools()));
```

An application adds a panel of its own - a tab that calls its own APIs, resets a cache, switches a feature flag -
without writing an extension:

```csharp
services.AddBitBevToolsServices(o => o.AddPanel<MyApiPanel>("my-api", "My API"));
```

```razor
@* MyApiPanel.razor *@
@inherits BevToolsTab
@inject MyApiClient Api

<button class="bev-btn" @onclick="() => Api.ResetCacheAsync()">Reset the cache</button>
```

A panel is an ordinary component that receives no parameters: it injects the application's services and BevTools'
ones, and inheriting `BevToolsTab` - optional - gives it the session and a re-read whenever the panel refreshes (in an
app that lazy loads BevTools, mind [where such a panel may live](#opening-it-on-demand-and-lazy-loading)). It is BevTools' own
UI, so its renders and clicks don't show up as the application's, in BevTools or on Belemetry's timeline (what it
changes in the application, such as a state change, does). Give the panel a component of its own: an instance the
application renders on its pages stays the application's, and because the framework's events name only a component
type, the clicks of a type rendered in both places count as the application's in the panel too. `order` places the tab
among the extension panels, `requiredPlatform` limits it to one renderer (`"Server"`), and a built-in panel's id throws
an `ArgumentException`. Adding the same id again replaces the panel; when an extension contributes that id too, the one
later in `Extensions` wins and About reports the clash, as it does an extension panel that takes a built-in panel's id
(that panel alone is left out). Panels are rendered by the in-app panel
only; the companion window and the browser extension show what the protocol carries. A panel is a component, not a
`RenderFragment` passed to `<BevToolsPanel>`, because the panel is often rendered where no parameter can reach it (by
`BevToolsLoaderPanel`, as a WebAssembly root component, across a render mode boundary), and a fragment from the layout
would re-render all of BevTools with it. Where BevTools runs in production (see the loader's `Authorize`), the APIs a
panel calls check their callers on the server, as they would for any other page.

Integrations ship as packages of their own: `Bit.BevTools.Blex` shows bit Blex's stores and actions in the State panel
and restores through Blex's time travel (`services.AddBevToolsBlex()`). `Bit.BevTools.Belemetry` adds a Support panel
for bit Belemetry's production diagnostics - its timeline and exception groups, a jump from a failure to its component
in the tree, support bundle preview, export and import - and gives Belemetry's captures the component hierarchy and
render counts BevTools observes (`services.AddBitBevToolsBelemetry()`). A library that wants to expose itself to
BevTools references `Bit.BevTools`, which carries the extension contracts:

- `IBevToolsExtension` / `IBevToolsExtensionBuilder` - contribute panels, state providers, diagnostic rules, commands
  and value formatters, or hide internal components.
- `IBevToolsStateProvider` - expose a state container to the State panel, with snapshots, change history and diffs;
  `IBevToolsStateRestorer` alongside it, with a `RestoreToken` on each `BevToolsStateChangeInfo`, lets the panel restore an
  earlier state through the provider's own code. A change's `Arguments` (an action's payload) are read through the
  inspector at the session's value access; its `Detail` is shown as it is, so it carries no application value.
- `IBevToolsDiagnosticRule` - turn symptoms into findings with evidence.
- `IBevToolsCommand` - add commands to the command palette.
- `IBevToolsTimeline` / `BevToolsEvent` - write your own events into the activity timeline.
- `[BevToolsSensitive]` / `[BevToolsIgnore]` - redact members, or hide members and whole components.

Application code can also emit timeline events through `IBevToolsTimeline`, expose state with
`IBevToolsStateProvider` (or `services.AddBevToolsStateProvider<T>()`), attribute background work with
`session.UseAmbient()`, pause and resume capture (`session.PauseCapture()` / `ResumeCapture()`) and export everything
with `BevToolsSessionExporter` (session JSON, Markdown) or `BevToolsTraceExporter` (Chrome trace), and mark a moment in the
timeline (`session.AddMarker("before the fix")`). Whatever the app logs through `ILogger` is in the Logs panel already. Commands get `CopyTextAsync` /
`DownloadTextAsync` on their context to hand text to the browser. The `Bit.BevTools.Server` package is itself an
extension (Circuit panel, circuit rules, command).

A tool of your own can read a page the way the companion does: `window.__BIT_BEVTOOLS__.targets()` lists the runtimes,
and `request(targetId, method, params)` speaks `BevToolsProtocol` (`hello`, `snapshot`, `inspect`, `expand`, `command`,
`export`, `locate`, `resolve`; documented on the class). A snapshot is the `bit-bevtools/1` export, optionally limited to sections and to
the timeline events after a given id.

---

## Project layout

```
Bit.BevTools                  instrumentation, session stores, diagnostics, inspection, export, BevTools UI (Razor
                              class library), the page hub (Scripts/bit-bevtools.ts -> wwwroot/bit-bevtools.js) and the
                              companion (Scripts/bit-bevtools-companion.ts, wwwroot/companion.html)
  Abstractions/               public integration API (events, state providers, rules, commands, panels, capabilities)
  Protocol/                   BevToolsProtocol: what the companion window and the browser extension ask
  Routing/ Auth/ WebApp/      route data and route table, authentication state, prerendering handoff
  Runtime/                    per-platform runtime facts (Server process, WebAssembly runtime, .NET runtime)
Bit.BevTools.Server           circuit handler, circuit registry, Circuit panel (reference extension)
Bit.BevTools.Loader           trimmable startup half for opening BevTools on demand: hooks, BevToolsLoader, the panel host
Bit.BevTools.Extension        the browser extension (Manifest V3, Chromium and Firefox): the companion in a DevTools panel
Bit.BevTools.Cli              the bevtools .NET tool: an export's findings (check), two recordings (compare), for CI in
                              Markdown, JSON, SARIF or GitHub annotations; a read-only MCP server over exports (mcp)
Bit.BevTools.Blex             bit Blex in the State panel, restoring through Blex's time travel (an integration package)
Bit.BevTools.Belemetry        bit Belemetry's production diagnostics in a Support panel, and the component tree in its
                              support bundles (an integration package)
Demo                          Blazor Web App (Interactive Auto, Server + Client) with a "Problems to diagnose" index
Samples                       the same pages (Core) in every host, each with its own BevTools setup in Program.cs:
                              Server, Wasm (+ Client), Auto (+ Client) and MAUI (Blazor Hybrid); and Lazy (+ Client),
                              an app of its own that opens BevTools on demand and lazy loads it on WebAssembly
Tests/Bit.BevTools.Tests      MSTest + bUnit on net10.0/net11.0: instrumentation, tree, rendering, timeline,
                              state, network, interop, diagnostics, DI graph, concurrency, overhead, memory bounds,
                              scale, panel interaction, framework-diagnostics attribution, extensibility, forced-render
                              detection, capture control, profiler baseline/grouping, export, value safety, routing,
                              authentication, wiring, prerendering, traces, protocol, traffic
Tests/bit-bevtools-js         vitest suite: the bridge (isolation, pre-.NET redaction, downloads, shortcuts), the hub
                              (several runtimes, traffic decoding, browser failures), the companion (DOM, happy-dom)
                              and the extension source
Tests/Bit.BevTools.Tests.E2E  Playwright: the published lazy loading sample in a browser, trimmed and AOT-compiled
Tests/Bit.BevTools.Benchmarks reproducible overhead measurement (dotnet run -c Release)
docs/                         capability matrix, architecture, performance; audit, roadmap, progress
```

Run the demo with `dotnet run --project src/Utilities/BevTools/Demo/Server`, then open `/problems`. To see BevTools in
one hosting model, run its sample: `dotnet run --project src/Utilities/BevTools/Samples/Server` (or
`Samples/Wasm/Bit.BevTools.Samples.Wasm`, `Samples/Auto/Bit.BevTools.Samples.Auto`), and `Samples/MAUI` from Visual
Studio or with `dotnet build -t:Run -f <target framework>`. `Samples/Lazy/Bit.BevTools.Samples.Lazy` lazy loads
BevTools once published (in Development it registers it wherever it can, as the setup above says). The tests:

```bash
cd src/Utilities/BevTools/Tests/Bit.BevTools.Tests && dotnet test     # run from inside src, so global.json's test runner applies
cd src/Utilities/BevTools/Tests/bit-bevtools-js && npm ci && npm test # after a build of Bit.BevTools, which produces the bundles
cd src/Utilities/BevTools/Bit.BevTools.Extension && node build.mjs    # the unpacked extension, in dist/
cd src/Utilities/BevTools/Tests/Bit.BevTools.Tests.E2E && dotnet test # after publishing Samples/Lazy, see its README
```

See [CLAUDE.md](CLAUDE.md) for the principles every change has to respect.

---

## Status

The component tree and inspector (parameters, cascading values, state, services, event handlers and callbacks,
lifecycle, render modes, source locations), components in the page (picking, outlines, render flashing), render
tracking and profiler (batch cost trees, renders per page, comparison of two recordings), event timeline, error
inspection and groups (resource and CSP failures included), state inspection (authentication included), forms and
validation, routing and navigation guards, network with endpoints, senders and WebSocket/SignalR traffic, JS interop,
search/commands, DI inspection, circuit, runtime, prerendering and retained-component diagnostics, accessibility checks
of the page, the rules engine, session and trace export, the CI tool, the companion window and the browser extension.
The demo shows each of them. See [docs/architecture.md](docs/architecture.md) for the design and the list of deliberate
non-goals (request bodies by default, SignalR payloads, BevTools writing application state - a provider restores itself through
`IBevToolsStateRestorer` - editing component state).
