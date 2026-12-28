# Bit.Belemetry

One lightweight telemetry SDK for Blazor (WebAssembly, Server, Auto, static SSR, Hybrid/MAUI; net10.0/11.0).
It covers both sides of the app:

- **Browser:** page views, interactions, web vitals, JS errors, and fetch/XHR dependencies.
- **.NET:** `ILogger` logs, `Activity` traces and `Meter` metrics.

It does this **without the OpenTelemetry NuGet packages**. It follows the OpenTelemetry data model and semantic
conventions, and exports through:

- OTLP, over HTTP as protobuf or JSON, or over gRPC (hand-framed HTTP/2, .NET side only): OTel Collector, Aspire
  dashboard, Grafana, Jaeger, Honeycomb, ...
- The native Azure Monitor ingestion endpoint (`/v2.1/track`).
- Sentry's envelope endpoint (`/api/{project}/envelope/`): errors only, as Sentry events (Issues).
- The console.
- Any custom `IBelemetryExporter`.

Every feature is gated by runtime consent (GDPR), per feature.

`README.md` in this folder is the reference guide, and the MCP server serves it too, so keep it accurate.

## Layout

| Path | What it is |
| --- | --- |
| `Bit.Belemetry/` | The package: Razor class library plus `Scripts/*.ts`, bundled by esbuild into `wwwroot/bit-belemetry.js` (generated, git-ignored) |
| `Bit.Belemetry/buildTransitive/` | `Bit.Belemetry.props`, packed as the package's `build`, `buildMultiTargeting` and `buildTransitive` props: it defaults `MetricsSupport` to `true` (WebAssembly turns it off) and imports the static web assets props the Razor SDK's own file would. Projects here that reference the library as a project and run .NET in WebAssembly or MAUI import it themselves |
| `Bit.Belemetry/Options/` | `BelemetryOptions` and its sub-option classes |
| `Bit.Belemetry/Consent/` | `BelemetryFeatures`, `IBelemetryConsent`, the consent state machine |
| `Bit.Belemetry/Model/` | Public, OTel-shaped data model: spans, log records, metrics, resource, scope, attributes |
| `Bit.Belemetry/Pipeline/` | Collectors (ActivityListener, MeterListener, ILoggerProvider), processors, batching, sampling |
| `Bit.Belemetry/Exporters/` | OTLP (protobuf + JSON serializers), Azure Monitor (envelopes, live metrics), Sentry (DSN, events, stack frames, PE debug images), console, in-memory, HTTP sender + retry + persistence |
| `Bit.Belemetry/Interop/` | The JS bridge (module import, config, relay, unload drain, context sync) |
| `Bit.Belemetry/Components/` | `<BelemetryScript />` (static `<head>` tag), `<BelemetryInitializer />` (interactive bridge) and `<BelemetryCapturePreview />` (the unstyled support-bundle preview) |
| `Bit.Belemetry/Diagnostics/` | Production diagnostics: the diagnostic timeline (`BelemetryDiagnosticRecorder`, one per process on client hosts, one per circuit on a server, routed by `BelemetryDiagnosticHub`), the event model, the sanitizer, exception fingerprints, captures, issue reports and the support bundle format. See "Production diagnostics" below |
| `Bit.Belemetry.EntityFrameworkCore/` | Separate package: a `DbCommandInterceptor` that starts a client span per EF Core command on the `Bit.Belemetry.EntityFrameworkCore` source (`UseBitBelemetry()` on the context options). Depends on the core and `Microsoft.EntityFrameworkCore.Relational` only |
| `Bit.Belemetry.Hangfire/` | Separate package: a client + server job filter that carries the W3C trace context in the job's parameters and starts a consumer span per execution on the `Bit.Belemetry.Hangfire` source, plus execution metrics (not sampled) and storage gauges (one cached `GetStatistics()` per collection) on the `Bit.Belemetry.Hangfire` meter (`UseBitBelemetry()` on the global configuration). Depends on the core and `Hangfire.Core` only |
| `Demo/` | Documentation site (Client) and its host (Server). The host also runs the MCP server at `/mcp` and an in-process OTLP receiver that the demo exports to |
| `Samples/` | Minimal hosting samples: `Core` (shared pages), `Server`, `Wasm`, `Auto`, `Maui`, `WinForms` |
| `Tests/` | `Bit.Belemetry.Tests` (MSTest + bunit), `Tests.EntityFrameworkCore`, `Tests.Hangfire`, `Tests.Hosting`, `Tests.E2E` (Playwright) with `Tests.Harness.*`, `Tests.Mcp`, `bit-belemetry-js` (vitest) |

The core stays small on purpose: anything that needs a dependency most Blazor apps do not have (a database provider,
a job server, a cloud SDK) goes in a package of its own that starts plain `Activity` instances (and records on a plain
`Meter`) on a `Bit.Belemetry.*` source (meter), which the core collects by default. gRPC, resource detection and the appsettings binding shape are in the
core because every host may need them and they add no dependency.

## Coding style

- Follow the `.editorconfig` at the root of `src`. Every file is **UTF-8 with BOM**, except `*.sh`.
- Use file-scoped namespaces, one top-level type per file named after the type, and primary constructors where they read well.
- Comments explain *why* (trimming, WASM single-threadedness, browser quirks, spec references), not *what*.
- Every public type and member carries XML documentation. The MCP server reflects it.
- **No reflection-based serialization.**
  - OTLP and Azure payloads are written by hand with `Utf8JsonWriter` or `BelemetryProtobufWriter`.
  - Interop DTOs go through the source-generated `BelemetryJsonContext`.
  - The package is `IsTrimmable` and `IsAotCompatible`.
- **No threads.** Browser WebAssembly is single-threaded, so the pipeline runs on async loops with timers only.
  `new Thread`, blocking waits and `.Result` are forbidden. A process ending on an unhandled exception runs nothing
  async to completion, so `BelemetryPipeline.PersistForExit` saves the queue synchronously (`BelemetryFileRequestStore.SaveNow`,
  without the store's lock; in WebAssembly the script gets it, as from the unload drain) - still without waiting on anything,
  the network included: a crash never takes longer because of telemetry. The exports take nothing off the queue from
  before the crash record is queued until it is saved (`BeginExitHold`), and the saved requests are bounded by
  `Batch.MaxBatchSize` and saved newest first, so a full store drops the oldest records, never the crash. Platforms that
  report a crash elsewhere (.NET for Android, WinUI, WinForms' UI thread) reach the same path through
  `Belemetry.TrackBitBelemetryUnhandledException`; the core cannot subscribe to their events itself (no platform target
  frameworks).
- **`BelemetryOptions` stays bindable** by the configuration binder's source generator, which runs in the consuming
  app (`Tests/Bit.Belemetry.Tests/BelemetryOptionsBindingTests.cs` binds every option): collections are get-only
  `List<T>` or `Dictionary<,>`, nested options are get-only instances, an array default is empty (a binder appends
  to an array, it never replaces it), and anything code-only (delegates, exporters, processors) is left out of the
  JSON on purpose.
- **The exporter must not instrument itself.** Every export runs inside `BelemetrySuppression.Begin()`, so the
  `System.Net.Http` activities it creates are not sampled. The JS fetch/XHR instrumentation ignores exporter URLs
  and any request that already carries a `traceparent` header (in WASM, .NET's HttpClient has already traced it - when
  the app turns `HttpActivityPropagationSupport` on; the WebAssembly SDK turns it off, and then HttpClient's requests
  carry no `traceparent` and the script records them as its own fetch spans).
  In WASM the .NET sender also sets the fetch option `bitBelemetryExport: true` (`BelemetryHttpSender.MarkAsExport`,
  through the `WebAssemblyFetchOptions` the runtime copies into fetch's init object); the fetch instrumentation skips
  such a request whatever its URL, so a script a server started (Auto) does not trace the WebAssembly pipeline's exports.

## Contracts shared by C# and TypeScript

These are the wire contracts between `Bit.Belemetry/**/*.cs` and `Bit.Belemetry/Scripts/*.ts`. Change both sides
together, plus the tests on both sides.

### Feature bits (`BelemetryFeatures` in C#, `Features` in TS)

| Name | Bit | Covers |
| --- | --- | --- |
| `Errors` | 1 | JS errors and unhandled rejections; .NET logs at Error/Critical or carrying an exception; `TrackException`; unhandled .NET exceptions and unobserved task exceptions (`BelemetryUnhandledExceptions`); the exceptions recorded on spans (`Activity.AddException`, taken off the span without it) |
| `PageViews` | 2 | Page views (history/enhanced navigation, `TrackPageView`) |
| `Interactions` | 4 | Clicks and other user interactions |
| `Performance` | 8 | Web vitals (LCP, INP, CLS, FCP, TTFB), document-load span, resource timing, long tasks |
| `Dependencies` | 16 | Browser fetch/XHR client spans |
| `Sessions` | 32 | A session id that survives reloads (in `sessionStorage`). Without it, the session id lives in memory only |
| `UserTracking` | 64 | `enduser.pseudo.id` (random id persisted in `localStorage`) and `user.id` (authenticated id from `SetUser`) |
| `Logs` | 128 | .NET logs below Error; browser console capture below error |
| `Traces` | 256 | .NET `Activity` spans |
| `Metrics` | 512 | .NET `Meter` metrics |
| `Persistence` | 1024 | Keeping unsent telemetry on the device (`localStorage` / files) for retry after going offline or reloading |
| `Events` | 2048 | Custom events (`TrackEvent`) |

Groups:
- `Diagnostics` = Errors, Logs, Traces, Dependencies
- `Analytics` = PageViews, Interactions, Sessions, UserTracking, Events
- `Monitoring` = Performance, Metrics
- `All` = 4095

Effective features = configured features (the options) AND granted consent. The grant is narrowed to the
configured features on both sides (`IBelemetryConsent.Granted`, `getConsent()`, the persisted choice): a grant of a
feature switched off in configuration is not recorded, so a feature enabled later needs fresh consent.

How consent works:
- **Before a decision** (no persisted choice, and the app hasn't called `SetConsent` yet), only `Consent.Default`
  is granted (default `None`).
- Records for other features are **held in memory** (bounded by `Consent.PendingLimit`, default 500), not sent.
- **After the decision**, held records the user granted are sent and the rest are dropped.
- **Revoking a feature** purges its queued records. Revoking any feature also clears stored requests (a stored request
  can hold that feature's records), revoking `Sessions` clears the stored session, and revoking `UserTracking` clears
  the pseudo id and the user id, and takes them off the records still queued.
- **A batch that left the queue before a revoke of one of its features** goes no further, on both sides: no request
  of it is sent (not even a first attempt), retried or stored, and in .NET no exporter that has not had it yet gets it.
  Each side counts the revokes per feature (`BelemetryRevocations`, `ConsentManager.revocations(features)`), and a
  batch carries a mark (`BelemetryConsentMark`, `ConsentMark`) of its records' features - with `UserTracking`, as the
  records may carry the user ids (.NET always, the script while it adds them) - taken as it leaves the queue
  (`ExportQueuedAsync` under the lock, `Pipeline.flush`); it is withdrawn once their count moves on. A revoke of other
  features leaves it alone, so revoking `Persistence` or `Sessions`, which no record belongs to, withdraws nothing in
  flight. A withdrawn request is counted as `withdrawn` (the exported outcome, `getStats().requests`), not as failed.
  The .NET sender's wait for a retry ends at such a revoke. A resend pass marks `All` and stops at any revoke, and in
  .NET first waits for the store clearing of a revoke its mark counts (`BelemetryPipeline.StoreCleared`); a request
  saved as a revoke lands is deleted again.
- **.NET requests the script sends** (`sendRequests`, the unload drain) carry the `features` of their records: a
  revoke made in the page reaches .NET only later (`ContextChanged`), so the script gives up a request holding a feature
  it no longer grants, and marks the rest when it receives them.
- **Other tabs** adopt a decision through the `storage` event of `bit-belemetry-consent` (`ConsentManager.adopt`), as if
  it had been made there (released, purged, reported to .NET); a removed or unreadable entry changes nothing.
- **.NET reads the grant back** after every `setConsent` (`BelemetryConsentService.SetAsync`), on every host: the
  script reports a change only when its own grant changed, so a grant it refused (Global Privacy Control) would
  otherwise stay granted in the WebAssembly or Hybrid pipeline.

### Storage keys (browser)

| Key | Storage | Gated by | Content |
| --- | --- | --- | --- |
| `bit-belemetry-consent` | localStorage | always (strictly necessary: records the choice itself) | `{"v":1,"features":<int>,"time":<ms>}` |
| `bit-belemetry-session` | sessionStorage | `Sessions` | `{"id":"<32 hex>","start":<ms>,"last":<ms>}` |
| `bit-belemetry-pseudo-id` | localStorage | `UserTracking` | 32 hex chars |
| `bit-belemetry-user-id` | sessionStorage | `UserTracking` | authenticated id from `setUser` |
| `bit-belemetry-queue` | localStorage | `Persistence` | `[{"id","exporter","url","contentType","body"(base64),"time"}]`, oldest first, capped by `persistence.maxBytes` |
| `bit-belemetry-diagnostics` | sessionStorage | `Persistence` and `diagnostics.persist` | `{"v":1,"events":[<diagnostic event>]}`: the last 100 browser timeline events (at most 256 K characters), written on hide, read back once (and removed) by the next load of the tab |

Persisted requests never carry headers (API keys), in the browser queue or in the .NET file store
(`{LocalApplicationData}/bit-belemetry/{service.name}/*.blmreq`, `BelemetryHttpRequest` JSON without `headers`). The
headers are applied from the exporter's current options when a stored request is sent: in .NET from the exporter
named by `exporter`, in the browser from the browser exporter whose URL prefix matches `url`.

### Browser config (C# `BelemetryBrowserConfig`, serialized camelCase; TS `BelemetryConfig`)

`<BelemetryScript />` writes this into `<script type="application/json" id="bit-belemetry-config">`. The module
auto-starts from it on load. `<BelemetryInitializer />` passes the same object to `start(config)`. `start` is
idempotent: a second call only updates the consent defaults and the bridge, and appends the `ignoreUrls` and
`pageViews.routes` the first lacks.

```jsonc
{
  "service": { "name": "MyApp", "version": "1.0.0", "namespace": null, "instanceId": null, "environment": "Production" },
  "resource": { "any.attribute": "value" },             // extra resource attributes
  "sdkVersion": "10.6.2",
  "transport": "direct",                                 // "direct" (JS exports itself) | "relay" (JS hands records to .NET)
  "exporters": [
    { "type": "otlp", "endpoint": "http://localhost:4318", "tracesEndpoint": null, "logsEndpoint": null,
      "protocol": "http/protobuf", "headers": { "x-api-key": "..." }, "compression": "none", "signals": 3 },   // protocol: http/protobuf | http/json ; compression: none | gzip
    { "type": "azureMonitor", "connectionString": "InstrumentationKey=...;IngestionEndpoint=https://...", "maskIp": true,
      "compression": "none", "signals": 3 },
    { "type": "sentry", "dsn": "https://<public key>@<host>/<project>", "release": "shop@2.0.0", "minimumSeverity": 17,
      "maskIp": true, "compression": "none" },                                   // release: absent unless configured
    { "type": "console" }
  ],
  "features": 4095,                                      // instrumentations switched on by configuration
  "consent": { "default": 0, "persist": true, "honorGlobalPrivacyControl": true, "pendingLimit": 500 },
  "pageViews": { "trackHashChanges": false, "trackVisitTime": false, "routes": [[], ["orders", "{id:int}"]] },  // routes: each as its segments ("/" and "/orders/{id:int}"); absent when none; only the configured ones when .NET starts a script already started
  "interactions": { "events": ["click"], "captureText": false, "maxTextLength": 64, "rageClicks": true },
  "performance": { "webVitals": true, "documentLoad": true, "resources": false, "longTasks": false },
  "dependencies": { "fetch": true, "xhr": true, "propagateTraceContextTo": ["same-origin"], "ignoreUrls": ["/_framework/", "/_blazor", "/_content/"] },
  "errors": { "ignoreMessages": ["ResizeObserver loop", "^Script error\\.?$"], "duplicateWindowMs": 5000, "maxPerMinute": 100 },
  "logs": { "captureConsole": false, "consoleLevels": ["error", "warn"] },
  "privacy": { "redactQueryParameters": ["token","code","password","pwd","secret","key","apikey","api_key","auth","authorization","session","sid","sig","signature","email","access_token","id_token","refresh_token",
                                         "x-amz-signature","x-amz-credential","x-amz-security-token","x-goog-signature","x-goog-credential"],
               "stripQueryString": false, "stripFragment": true, "scrubPatterns": true, "collectUserAgent": true, "blockedAttributes": [],
               "redactedAttributes": ["password","passwd","pwd","secret","client_secret","token","access_token","refresh_token","id_token","apikey","api_key","x-api-key","authorization","proxy-authorization","cookie","set-cookie"] },
  "session": { "inactivityTimeoutMinutes": 30, "maxDurationMinutes": 1440 },
  "sampling": { "sessionRatio": 1.0, "recordRatio": 1.0, "slowSpanMs": 3000 },   // recordRatio: Browser.RecordSampleRatio; slowSpanMs: SlowSpanThreshold (0: off)
  "batch": { "maxQueueSize": 1024, "maxBatchSize": 100, "flushIntervalMs": 5000 },
  "persistence": { "enabled": true, "maxBytes": 1048576, "maxAgeHours": 48, "retryIntervalMs": 60000 },
  "maxValueLength": 32768,                               // BelemetryOptions.MaxValueLength; 0 keeps strings whole
  "debug": false,
  // Only with BelemetryOptions.Diagnostics.Enabled; absent otherwise (the script then keeps no timeline).
  "diagnostics": { "enabled": true, "maxEvents": 200, "categories": 1023, "includeSuccessfulActivity": true, "includeLogMessages": false,
                   "persist": false, "triggerBrowserErrors": false, "allowedQueryParameters": [] }
}
```

Browser record sampling (`Scripts/sampling.ts`, applied in `Pipeline.emit` after privacy; `isAlwaysKept` is read
before privacy, which may block the attributes it reads) keeps a record of a kept session whole when `isAlwaysKept`: an `Errors` record, a log at ERROR or above, a span with error status or an
exception event, a span lasting `slowSpanMs` or more (above 0), a `browser.web_vital` rated `poor`. Otherwise it decides
on the trace id (`shouldSample` at `recordRatio`), else on the session id (`isSessionSampled` at `recordRatio`). The
ratio exported is `sessionRatio * recordRatio` for a trace-id decision (independent ids), `min(sessionRatio,
recordRatio)` for a session-id one (the same bits: nested), `sessionRatio` for a record kept whole. The app's
`setSampler` may override it (`exportRatio`; an answer equal to the built-in ratio is no override); a dropped record
counts as `sampled_out` and still reaches the diagnostic timeline, as a session sampled out does. The decision is made
at `emit`, after the call, so `traceparent` is always sent sampled (`ids.ts`): a server keeps its side of what the keep
rules keep, and samples on the trace id at `RecordSampleRatio` to keep only what the page keeps.

Two rule sets are implemented on both sides and must stay in step (`Pipeline/BelemetryErrorLimiter.cs` +
`BelemetryRateLimiter.cs` + `BelemetryValueLimit.cs`, and `Scripts/limits.ts`): the error limits (a signature of scope,
`exception.type`, `exception.message` or the body, and the first two stack lines; a duplicate window from the last
recorded occurrence; a token bucket of `maxPerMinute` per minute; 128 remembered signatures) and the value length cut
(after privacy, never inside a surrogate pair). The .NET pipeline applies the error limits to its own records on
WebAssembly and Hybrid only, never to relayed records (the script limited them) or on a server.

Notes on the fields:
- `propagateTraceContextTo` entries are `"same-origin"`, `"*"`, or a regex source matched against the absolute URL.
- `ignoreUrls` and `ignoreMessages` are regex sources.
- An exporter `endpoint` may be relative (`BrowserEndpoint = "/otlp"`); the script resolves it against the page URL,
  both to post and to recognize its own export requests.
- `ignoreUrls` holds the .NET exporters' URLs only when the .NET pipeline runs in the page (WebAssembly; Hybrid too,
  harmlessly): their exports go through fetch. A server lists none - its exports never touch the page, and it must not
  publish internal collector addresses; a WebAssembly client's exports are recognized by their fetch option anyway
  (see "The exporter must not instrument itself"). A repeated `start` appends its `ignoreUrls` (a WebAssembly client
  starting the script a server rendered), and the HTTP tracer recompiles the list when it grows.
- `signals` is the exporter's `BelemetrySignals` restricted to what the browser produces: traces 1, logs 2 (web vitals
  are log records). Absent or null means both. An exporter with neither is left out of the config.
- `protocol` is never `grpc`: a page cannot speak it, so an OTLP exporter with `BelemetryOtlpProtocol.Grpc` is handed
  to the browser only when it has a `BrowserEndpoint`, as `http/protobuf` to that endpoint, and left out otherwise.
- `headers` of an OTLP exporter are `BrowserHeaders` alone when a server renders the config (its `Headers` are server
  configuration and must never be published in a page); in WebAssembly and Hybrid they are `Headers` with
  `BrowserHeaders` on top (`BelemetryBrowserConfigFactory.BrowserHeaders`).
- `endpoint`, `tracesEndpoint`, `logsEndpoint` and the `ignoreUrls` entries never carry user info, on any host
  (`BelemetryUserInfo`): a server would publish the credential in every page, and fetch refuses a URL with credentials
  anyway (.NET's `HttpClient` does not send it either). A server warns at startup about an exporter whose page
  endpoints had some. `Browser.IgnoreUrls` patterns lose it as text (`BelemetryUserInfo.RemoveFromText`: parsing would
  rewrite a regex). Belemetry's own messages - the startup warnings, `BelemetryHttpSender`'s warnings and
  diagnostics - name every URL without it too, a URL no `Uri` parses included (removed as text).
- `blockedAttributes` are exact, case-sensitive attribute keys removed from every record, span event, span link and
  metric point. A blocked id
  (`session.id`, ...) is not added by the enrichment step either, and is removed from relayed records that carry it.
- Privacy is one rule set on both sides (`BelemetryPrivacy.cs`, `privacy.ts`), applied per attribute in this order:
  blocked keys are removed, an id included (the operator's explicit choice); the ids (`session.id`,
  `enduser.pseudo.id`, `user.id`) are left alone by every other rule (consent governs them); a key in
  `redactedAttributes` (whole key or last dot segment, case-insensitive; `prefix*`) gets
  `REDACTED`; `server.address` and `user_agent.original` are not pattern-scrubbed; the URL attributes (`Uri` of
  HttpClient's logs included), `url.query` and `QueryString` (ASP.NET Core's request logs) get parameter redaction, and
  so do the URLs in a log body, a span's status message, `exception.message` and `exception.stacktrace` (an array of them
  too) - absolute ones and relative paths with a query (`/callback?code=...`), a
  comma before another absolute URL ending one and an apostrophe only when one opened it (`cleanBody`, `CleanBody`: one pass, the same
  regex, a relative path kept as given, a URL scrubbed after its host as a URL
  attribute is, the text around it scrubbed; the URL of a JavaScript frame - after a V8 frame's start, `at f (` or `at `,
  or right after an `@` - keeps the `:line:column` that ends it, any other URL's trailing digits are its last parameter's; a bearer
  token that a URL's end parted from its word, `?note=Bearer abc`, is replaced too, on the next line unless that is a stack's; parameter redaction, wherever it
  applies, reaches the URLs that other parameters or the path hold, as given or percent-encoded, `returnUrl=%2Fcb%3Fcode%3D...`,
  `/login/%2Fcb%3Fcode%3D...`; the attributes that hold a path alone - `url.path`, `url.template`, and `Path` and
  `RequestPath` of ASP.NET Core's logs - get that too; a redacted value ends at the next `&` of its URL, a `?` or `#` in it
  included; the credentials of a held URL go first, each character of it encoded or not, `https:%2F%2Fjane:pw%40host`, up to
  what ends its authority encoded as often as the URL or less, white space included; a .NET span's name is redacted as a URL
  when it has a `://` or a `?`, and a `#` alone cuts nothing off it, `Process order #42`); every other string (and string array) is pattern-scrubbed in the order bearer, JWT,
  e-mail, card, IPv4 - except IPv4 for a key named like a version (last segment `version`, or ending `_version` or
  PascalCase `Version`). A card is Luhn-valid and neither starts with 0 nor repeats one digit (`IsCardNumber`,
  `isCardNumber`: an all-zero W3C parent id is no card). The card and IPv4 regexes only run with 13+ digits / 3+ dots (exact pre-checks), and a URL
  without `?`, `#`, `@` or any pattern candidate is returned as is.
- Retries differ per backend, on both sides (`IBelemetryHttpExporter.IsRetryable`, `transport.ts isRetryableFor`):
  OTLP 429/502/503/504 only (the specification forbids the rest); Azure Monitor 408/429/439/500/502/503/504. A request
  is Azure's when its exporter is `azureMonitor` (script) or `azuremonitor`, `azuremonitor1`, ... (.NET). Sentry's
  (`sentry`; .NET `sentry`, `sentry1`, ...) retry as OTLP's.
- A Sentry exporter's `dsn` is the public DSN (`BelemetrySentryDsn.PublicDsn`): a legacy secret key is never handed over, on any
  host. The public key is public by design (Sentry's browser SDK publishes it in every page), so a server renders it.
  `minimumSeverity` is always a number (0 for all, from `LogLevel.Trace`): the script reads an absent one as 17 (ERROR),
  the C# default. An invalid DSN is left out as `BelemetrySettings` resolves the options (with a startup warning; no
  exporter on the .NET side either). The DSN is parsed there once (`BelemetrySentryExporterSettings`).
- `retryIntervalMs` is `Persistence.RetryInterval` (non-positive falls back to 60000, floor 1000): how often the page
  resends its stored requests, besides on start and on the `online` event.
- A resend pass is the same on both sides (`transport.ts resendPersisted`, `BelemetryExporterSet.RetryStoredAsync`):
  oldest first, one attempt each; a request that fails holds back the rest of its URL's backlog for that pass, not
  other URLs'; a partial success stores only what is left and does not hold anything back (the backend answered). The
  script takes each stored request out of `localStorage` only while sending it, and puts it back when the page is
  hidden if it is being sent without `keepalive` (`Transport.pageHidden`).
- Once the page is unloading for good (a `pagehide` outside the back/forward cache), a `keepalive` request whose fetch
  fails is not stored: Chromium fails the fetch of every keepalive request as its page unloads and sends them all the
  same, so storing them would deliver each twice on the next visit. Offline, it is stored as before.
- `service.instanceId` is null from `<BelemetryScript />`: a browser tab is its own instance, so the script
  generates a random `service.instance.id` per page load.
- `pageViews.routes` are `Browser.PageRoutes` then the `@page` templates `BelemetryPageRoutes` discovers, once each, and
  only when page views are configured: those of `Browser.PageRouteAssemblies` exactly, or without any, from the entry
  assembly (or, with none - .NET for Android - the loaded assemblies that use components) through the referenced
  assemblies that use `Microsoft.AspNetCore.Components`, transitively; an assembly whose references cannot be read
  (NativeAOT) still gives its own, but marks the discovery incomplete. Finding none, or an incomplete discovery, logs one
  warning naming `Browser.PageRouteAssemblies` (`BelemetryPipeline.WarnIfNoPageRoutes`). Framework
  assemblies are told by their Microsoft public key token (`BelemetryPageRoutes.IsFramework`), not their name. The bridge
  asks `isStarted()` first and, for a started script, lists only the configured routes
  (`BelemetrySettings.ConfiguredPageRoutes`: `Browser.PageRoutes` and the `PageRouteAssemblies`' routes, no scan): its
  page has the routes its server discovered, and a repeated `start` appends the ones it lacks (case-insensitively) as a
  new list, so the compiled routes are rebuilt.
- .NET writes each of `pageViews.routes` as its segments (`BelemetryRouteSegmentsJsonConverter`), which `resolveConfig`
  joins back: a path in the page's JSON is a link to a search engine, which requests `/orders/{id:int}` as it is and
  indexes whatever answers.
- Page route matching is one rule set on both sides (`routes.ts`, `Pipeline/BelemetryPageRouteMatcher.cs`, the same test
  cases in `routes.test.js` and `BelemetryPageRouteMatcherTests`): a path below the base path (`<base href>`,
  `NavigationManager.BaseUri`) against the routes in the Blazor router's order (ASP.NET Core's inbound precedence
  digits: literal 1, constrained parameter or several parts 2, parameter 3, constrained catch-all 4, catch-all 5, then
  the lower-cased template), a segment of several parts matched from the right (`RoutePatternMatcher`), falling back to
  `templatePath` (C# `BelemetryUrlTemplate.TemplatePath`). C# checks the constraints with the framework's parsers, the
  script approximates them (`decimal` within its range, a `datetime` with a month name checked against its month); a
  constraint one side cannot check (the app's own; in the script, a `regex` that may backtrack catastrophically,
  `mayBacktrack`, as a browser has no match timeout - C# gives it 1 s) passes. .NET's own `TrackPageView` (WebAssembly,
  Hybrid, a server without a page) uses it, on the URL given, else `NavigationManager.Uri`.

### Browser record model (TS internal, and the relay payload C# `BelemetryRelayBatch`)

Times are **milliseconds since the Unix epoch** (fractional, `performance.timeOrigin + performance.now()`).
Attributes are a flat JSON object: string, number, boolean, or an array of one of those.

```jsonc
{
  "resource": { "browser.language": "en-US", "user_agent.original": "...", "telemetry.sdk.language": "webjs", ... },
  "spans": [ { "traceId": "<32 hex>", "spanId": "<16 hex>", "parentSpanId": "<16 hex>|null", "name": "GET",
               "kind": 3, "startTime": 1.0, "endTime": 2.0, "attributes": {}, "status": { "code": 2, "message": "..." },
               "events": [ { "name": "...", "time": 1.5, "attributes": {}, "limited": true } ], "scope": "bit.belemetry.http", "feature": 16,
               "samplingRatio": 0.05 } ],
  "logs":  [ { "time": 1.0, "severityNumber": 17, "severityText": "ERROR", "body": "message", "eventName": "browser.page_view|null",
               "attributes": {}, "traceId": null, "spanId": null, "scope": "bit.belemetry.errors", "feature": 1 } ],
  "sessionRatio": 0.25   // relay payload only: the ratio the page sampled its sessions at (relayBatch)
}
```

- `kind` uses the OTLP `SpanKind` numbers (1 internal, 2 server, 3 client, 4 producer, 5 consumer).
- `status.code` uses the OTLP numbers (0 unset, 1 ok, 2 error).
- `severityNumber` uses the OTLP `SeverityNumber`.
- `samplingRatio` (absent at 1) is the ratio the page kept the record at, its session's and its record sampling's
  (`Pipeline.sample`, `sampling.ts`; C# `BelemetryRelaySpan.SamplingRatio`, `BelemetryRelayLog.SamplingRatio`, read by
  `BelemetryRelayConverter` into `SamplingRatio`, the batch's `sessionRatio` when absent or outside (0, 1]). The exporters
  of the page and of .NET send it as each record's `sampleRate` / `belemetry.sampling.ratio`.
- An event may carry `"limited": true`: an exception the page's error limits dropped as a record of its own (it stays
  on the span; .NET reads it into `BelemetrySpanEvent.Limited`).
- The exceptions on a span (an `exception` event with `exception.type`, `exception.message` or `exception.stacktrace`)
  are `Errors` data on both sides: the script records none, but after the app's processors (which may add one) it takes
  them off without `Errors`, applies the error limits to the rest, and marks their batch with `Errors`. .NET takes them
  off a relayed span when the configuration switches `Errors` off.

### JS module API (`_content/Bit.Belemetry/bit-belemetry.js`, ES module; also on `window.BitBelemetry`)

| Export | Purpose |
| --- | --- |
| `start(config)` | Idempotent start. Reads persisted consent, sets up the session, and installs the instrumentations the config and consent allow |
| `isStarted()` | Whether `start` ran: the bridge asks before building a config, and lists only the configured `pageViews.routes` to a started script (a repeated `start` appends those it lacks) |
| `setConsent(features)` / `getConsent()` / `isConsentDecided()` | Runtime consent. `setConsent` persists the choice (if `consent.persist`), purges revoked data and (un)installs instrumentations. The grant is narrowed to `config.features` (and by Global Privacy Control) |
| `setUser(id or null)` | Authenticated user id. Only kept and sent with `UserTracking` |
| `trackEvent(name, attributes?)` | Custom event. A log record with `eventName = name` and feature `Events` |
| `trackPageView(name?, url?, attributes?)` | Manual page view |
| `trackException(type, message, stack?, attributes?)` | Manual exception, feature `Errors`, scope `bit.belemetry.exceptions` (a caught exception; the errors instrumentation's are `bit.belemetry.errors`). A Blazor Server circuit's `IBelemetry.TrackException` comes through it, with a .NET stack |
| `setSampler(fn or null)` | `fn(record, ratio)` decides the records of a kept session at `emit`, after privacy, with the built-in decision's ratio (0: dropped): `true` keeps it whole, `false` or a number of 0 or less drops it, a number up to 1 keeps it at that ratio (independent of the session: multiplied), anything else, the ratio it was given or a throw leaves the built-in decision. Module-level: may be called before `start` |
| `shouldSample(traceId, ratio)` | C# `BelemetrySampler.ShouldSample`, in 32-bit halves (no BigInt literals in ES2019): the same cases in `sampling.test.js` and `BelemetrySamplerTests.ShouldSample_MatchesTheScript`; a NaN ratio keeps everything on both sides |
| `addProcessor(fn)` | `fn(record)` runs on every record at export (in `Pipeline.flush`, so one added after start still sees the first page view), after consent and privacy; `false` drops it, a throw skips it for that record. Returns the remover. Module-level: may be called before `start` |
| `setAttributes(attributes or null)` | Global attributes merged into every record at `emit`, before privacy; a record's own win; a null value removes a key, `null` clears all; `session.id`, `enduser.pseudo.id`, `user.id` are refused (consent governs them) |
| `flush()` | Returns a promise that resolves when the queued records have been handed to the transport |
| `getContext()` | `{ consent, decided, sessionId, pseudoId, userId }` |
| `getStats()` | `{ dropped: { <reason>: n }, requests: { delivered, rejected, kept, dropped, withdrawn }, queued, pending }` since load (`stats.ts`); reasons shared with the C# `belemetry.records.dropped` counter where both drop for the same cause |
| `attachDotNet(dotNetRef, { relay: bool, unloadDrain: bool, maxRelayBytes?: number })` | Registers the .NET bridge (`BelemetryJsCallbacks`) and returns its attachment id (0 when none was registered). `maxRelayBytes` (`Browser.MaxRelayMessageBytes`, a server with the Relay transport only) splits each relayed batch into calls of at most that many bytes of JSON, as a circuit's connection closes on a message over its size limit; a record larger alone is dropped (`size_limit`), and every record when the resource alone fills the limit (no part is sent). A batch that fits is measured once and sent whole |
| `detachDotNet(id)` | Takes off the bridge `attachDotNet` returned `id` for, unless another attached since (an Auto app's WebAssembly runtime after its circuit): `BelemetryJsBridge` calls it as it is disposed, or disposed while it started, so a page that outlives it stops calling released callbacks. Relayed records wait in the queue again, as before the first attach |
| `sendRequests(requests)` | Sends pre-serialized requests built by .NET in WASM (`[{exporter,url,contentType,contentEncoding,headers,body(base64),features}]`) using keepalive fetch, retry and persistence; one whose `features` the page no longer grants is given up |
| `getDiagnostics()` | The browser diagnostic timeline as the grant allows now (`{v:1,capacity,dropped,resource,events}`), after running the app's processors on the queued records; null when diagnostics are off |
| `getDiagnosticsStream()` | The same as a `Blob`, for a server circuit (.NET asks for an `IJSStreamReference`; Blazor wraps the Blob itself - returning a stream reference made in JS is refused). Trimmed under .NET's 4 MiB read limit (`BelemetryJsBridge.MaxDiagnosticsBytes`): oldest activity first, then oldest failures, counted as `size_limit`; a larger stream is missing evidence, never a failed capture |
| `clearDiagnostics()` | Forgets the browser timeline and its stored copy |
| `downloadFile(name, content)` | Saves a support bundle: `content` is bytes (WASM, Hybrid) or a .NET stream reference (Server); the name is reduced to `[A-Za-z0-9._-]` |

.NET `[JSInvokable]` callbacks (on the internal `BelemetryJsCallbacks` relay class):

- `"Belemetry.Relay"` (async). Receives a `BelemetryRelayBatch`. Ignored unless the transport is Relay. On a server
  the payload is untrusted: a per-bridge (per-circuit) token bucket caps it (`BelemetryRelaySource`), features off in
  the configuration are dropped, its `sessionRatio` is never taken below `Browser.SessionSampleRatio` (records of a
  session that ratio drops are dropped), a record's `samplingRatio` never below `SessionSampleRatio * RecordSampleRatio`
  (`RelayedRecordRatio`), and the resource keeps the server's service identity without the server's host and process
  attributes.
- `"Belemetry.ContextChanged"`. Receives a `BelemetryJsContext` whenever consent, session or user changes.
- `"Belemetry.DiagnosticTrigger"`. Receives `{type, message}` of a JS error the page recorded, when
  `diagnostics.triggerBrowserErrors` (at most every 10 s per page), on the next task and only once the app's processors
  kept the record (`Pipeline.keeps`; an error a processor drops triggers nothing and uses no interval). Untrusted on a
  server: only cut strings are read, as the key of an automatic capture whose own cooldown and in-progress limit bound
  what a page can cause.
- `"Belemetry.DrainForUnload"` (synchronous, WASM only). Called on `pagehide` / `visibilitychange:hidden`. Returns
  the pending .NET records serialized as requests, which JS sends with `fetch(..., { keepalive: true })` because
  async .NET work does not survive unload. Elsewhere it returns nothing: on a server any client of a circuit can call
  it, and the queue and the exporters' headers belong to every user.

### Semantic conventions emitted by the browser

| Record | Shape |
| --- | --- |
| Page view | Log record, `eventName = "browser.page_view"`, body = the name given to `trackPageView`, else `page.title`, else `url.template`. Attributes: `url.full`, `url.path`, `url.template` (a `url.template` the caller passes, else the first of `pageViews.routes` the path matches, after the base path, else `templatePath(url.path)`), `page.title`, `page.referrer` (redacted), `browser.navigation.type` (`initial`/`push`/`replace`/`pop`/`hash`/`manual`/`restore`; `restore` is a `pageshow` with `persisted`, which starts a new visit without counting the time spent in the back/forward cache) |
| Page visit time | Log record, `eventName = "browser.page_visit_time"`, only with `pageViews.trackVisitTime`. Emitted for the previous page when the next page view starts, and for the current page when it is hidden; the next visit starts when the page is shown again, so hidden time is counted nowhere and nothing twice. Body = its page view's body. Attributes: `url.full`, `url.path`, `url.template`, `page.title`, `page.visit.duration` (ms, integer) |
| Rage click | Log record, `eventName = "browser.rage_click"`, with `interactions.rageClicks`: once per burst of 3 clicks on one element within 1 s (from the burst's first click). The click's target attributes, `event.type = "rage_click"`, `interaction.click_count = 3` |
| Click | Log record, `eventName = "browser.user_interaction"`. Attributes: `event.type`, `target.element`, `target.id`, `target.name` (`data-bit-belemetry-name`, `aria-label`, then `name`), `target.text` (only with `captureText`), `target.xpath`. Elements under `[data-bit-belemetry-ignore]` are skipped (in a shadow root under one too), and their text is left out of `target.text` |
| Web vital | Log record, `eventName = "browser.web_vital"`. Attributes: `web_vital.name` (`LCP`/`INP`/`CLS`/`FCP`/`TTFB`), `web_vital.value`, `web_vital.delta`, `web_vital.rating` (`good`/`needs-improvement`/`poor`), `web_vital.id`, `web_vital.navigation_type` |
| Document load | Internal span `documentLoad`, with events `domInteractive`, `domContentLoadedEventEnd`, `loadEventEnd`, ... from `PerformanceNavigationTiming` |
| Resource timing | Internal span `resourceFetch` with `url.full`, `http.response.body.size`, `network.protocol.name` |
| Long task | Internal span `longtask`, feature `Performance` |
| fetch/XHR | Client span `{METHOD}` (`HTTP` for a method outside the conventions' list, with `http.request.method = _OTHER` and `http.request.method_original`). Attributes: `http.request.method`, `url.full`, `server.address`, `server.port`, `http.response.status_code`, `error.type` (`AbortError` keeps the status unset; `TimeoutError`, `NetworkError` and 4xx/5xx are errors). Adds `traceparent` only for targets matched by `propagateTraceContextTo` |
| JS error | Log record, severity 17 (ERROR), `eventName = "exception"`, scope `bit.belemetry.errors` (`trackException`: `bit.belemetry.exceptions`). Attributes: `exception.type`, `exception.message`, `exception.stacktrace` |
| Common (every record) | `session.id`. `enduser.pseudo.id` and `user.id` only with `UserTracking` |
| Resource | `service.name`, `service.version`, `service.namespace`, `service.instance.id`, `deployment.environment.name`, `telemetry.sdk.name = "bit-belemetry"`, `telemetry.sdk.language = "webjs"`, `telemetry.sdk.version`, `browser.language`, `browser.mobile`, `browser.platform`, `browser.brands`, `user_agent.original` (if `collectUserAgent`) |

### Azure Monitor mapping (identical in C# and TS)

- **Endpoint:** `{IngestionEndpoint}/v2.1/track`. The default is `https://dc.services.visualstudio.com`. Body is a
  JSON array of envelopes, `Content-Type: application/json`.
- **Envelope:** `{ "ver":1, "name":"Microsoft.ApplicationInsights.<Type>", "time":"<ISO 8601>", "sampleRate":<rate>,
  "iKey":"<ikey>", "tags":{...}, "data":{ "baseType":"<Type>Data", "baseData":{ "ver":2, ... } } }`
- **`sampleRate`** is `100 / N` for a record's sampling ratio above 0 and below 1, N being `1 / ratio` rounded half
  away from zero and capped at `int.MaxValue` (C# `ItemCount`, `SampleRate`; TS `sampleRate`), else 100. Application
  Insights counts an item only in whole numbers (`itemCount`). The TS exporter computes it once per exporter
  (`AzureContext.sampleRate`) from `sampling.sessionRatio`, which `resolveConfig` turns into a number (so a string
  ratio samples and reports the same), and per record from its `samplingRatio` when it has one (`ctxOf`; a span's
  event items take the span's). A relayed record takes its `samplingRatio`, else the `sessionRatio` the page sends with
  the batch (an Auto app's page keeps the first side's configuration). On a server (untrusted page) the session ratio
  is never below `Browser.SessionSampleRatio`, a record's never below `SessionSampleRatio * RecordSampleRatio`, and a
  record whose `session.id` fails `BelemetrySampler.IsSessionSampled` (the C# port of `isSessionSampled`) at the
  session ratio is dropped as `sampled_out`; one without `session.id` is taken. A .NET span's ratio is
  `BelemetrySpan.SamplingRatio`: the collector's `Sample` writes `belemetry=sr:<ratio>` first in the root's
  `tracestate` when `Traces.SamplingRatio` (below 1) keeps a new trace (`BelemetryTraceState`; `options = options with
  { TraceState = ... }`, the property is init-only). The entry then flows to children, explicit contexts, Hangfire
  job parameters and downstream services. At stop the span takes `max(entry, Traces.SamplingRatio)`. It is 1 when the
  process's ratio is not in (0, 1) or the span's state has no entry: a tracestate is untrusted, and no caller may
  make a span count for more than the process's own ratio. The propagated entry is not `ot=th:` (G-31: that is the
  consistent probability sampler's threshold, on other trace id bits); only the OTLP exporters write one, with its `rv`,
  on the copy they export (see "OTLP sampling ratio" below). A span's event items take the span's rate. .NET logs
  (`BelemetryLogRecord.SamplingRatio`, 1 unless a processor sets it) and metrics are not sampled. A tail sampler using
  `BelemetrySampler` sets `Math.Min(SamplingRatio, its ratio)` on a .NET record: the decisions nest. Not on a relayed
  browser record (it carries `session.id`): its session decided too, independently, so the README's `TailSampler`
  leaves those to `RecordSampleRatio`. Live Metrics (.NET only) counts a
  record as `ItemCount` in its rates, its average durations and its custom charts' sums and averages; min, max and
  the samples it streams are not weighted.
- **Tags:**

  | Tag | Value |
  | --- | --- |
  | `ai.cloud.role` | `[service.namespace]/service.name`, or `service.name` alone without a namespace (the Azure Monitor OpenTelemetry exporter's shape, so both land on one Application Map node) |
  | `ai.cloud.roleInstance` | `service.instance.id` |
  | `ai.application.ver` | `service.version` |
  | `ai.user.agent` | `user_agent.original` (browser resource) |
  | `ai.device.locale` | `browser.language` (browser resource) |
  | `ai.operation.id` | traceId |
  | `ai.operation.parentId` | parent span id (span) or span id (log, event of a span) |
  | `ai.operation.name` | Requests, and the events of a request span: the request name (`{http.request.method} {http.route}` when both are non-empty, else the span name). Page views: the page name (the body - the name given to `trackPageView`/`TrackPageView` - else `page.title`, else `url.template`, else `url.path`, else `url.full`). Not set on other records |
  | `ai.session.id` | `session.id` |
  | `ai.user.id` | `enduser.pseudo.id` |
  | `ai.user.authUserId` | `user.id` |
  | `ai.device.type` | `"Browser"` (JS) / `"PC"` / `"Phone"` |
  | `ai.location.ip` | `"0.0.0.0"` when `maskIp` |
  | `ai.internal.sdkVersion` | `"bitblm:<version>"` (.NET) or `"bitblmjs:<version>"` (JS) |

- **Record types:**

  | Source record | Envelope type | Notes |
  | --- | --- | --- |
  | Span, kind SERVER/CONSUMER | `Request` | `id`, `name` (as `ai.operation.name`), `duration` (`d.hh:mm:ss.fffffff`), `responseCode`, `success`, `url` |
  | Any other span | `RemoteDependency` | `id`, `name`, `resultCode`, `data`, `duration`, `success`, `type` (`Ajax` for browser HTTP, `HTTP` for .NET, `InProc` otherwise), `target` |
  | Span event `exception` with `exception.type` or `exception.message` (`Activity.AddException`) | `Exception` | One more envelope after its span's, as the Azure Monitor OpenTelemetry exporter writes it: the log shape (`typeName` cut to 1024, `message` and `stack` to 32768 characters, on both sides), at the event's time, `severityLevel` 3, the event's other attributes as properties, the ids from the span's attributes. Not sent when the error limits dropped it (`Limited`, `limited`), or (.NET only) when a log record this exporter sends carries the same exception - type, message and stack trace - under the same span (`LogError(ex)` plus `AddException(ex)` is one item; a log record dropped before the export stands for nothing). An `exception` event without a type or message is not sent |
  | Any other span event | `Message` | One more envelope after its span's, as the Azure Monitor OpenTelemetry exporter writes it: `message` = the event name, no `severityLevel`, at the event's time, the event's attributes as properties, the ids from the span's attributes. An event without a name is not sent |
  | Log with `exception.*` | `Exception` | `exceptions:[{id:1,outerId:0,typeName,message,hasFullStack,stack}]`, `severityLevel` |
  | `eventName == "browser.page_view"` | `PageView` | `name`, `url`, `id` |
  | `eventName == "browser.web_vital"` | `Metric` | `metrics:[{name:"<web_vital.name>",kind:0,value,count:1}]` |
  | `eventName == "browser.page_visit_time"` | `Event` | `name` = `PageVisitTime`, `measurements:{PageVisitTime:<ms>}`, properties `PageName` (the body, else `page.title`, else `url.template`, else `url.path`) and `PageUrl` - the Application Insights JS SDK's `autoTrackPageVisitTime` shape |
  | Any other `eventName` | `Event` | `name` = eventName |
  | Any other log | `Message` | `message`, `severityLevel` (0 Verbose, 1 Information, 2 Warning, 3 Error, 4 Critical) |
  | Metric point | `Metric` | Gauge: last value. Sum: delta. Histogram: delta sum/count/min/max |

- **Properties:** every attribute not consumed by a field becomes a property, stringified. Keys are truncated to
  150 characters and values to 8192.
- **Retries:** status codes 408, 429, 439, 500, 502, 503 and 504 are retried (no other 5xx). A 206 response retries
  only the items the response lists with those codes.
- **Compression:** `compression: "gzip"` sends `Content-Encoding: gzip`, from the browser too (the ingestion
  endpoint's CORS preflight allows that header). Unload batches go uncompressed (compression is async).

### OTLP sampling ratio (C# `Exporters/Otlp/BelemetryOtlpSampling.cs`, TS `exporters/otlp-common.ts`)

The ratio Azure Monitor sends as `sampleRate`, written by the OTLP serializers only for a ratio above 0 and below 1 (at 1
a request is unchanged), without touching the records (every exporter shares them):

- **A .NET span** (`BelemetrySpan.SamplingRatio`) gets OpenTelemetry's probability-sampling entry first in its exported
  trace state: `ot=rv:<14 hex>;th:<threshold>` (`BelemetryTraceState.WithOtelThreshold`), the other members and other
  `ot` values kept (32 members and 512 characters at most, members dropped from the end; an `ot` entry past 256
  characters is not written). `th` is
  `2^56 - ceil(ratio * 2^56)` in lowercase hex without trailing zeros (`Threshold`; 0.25 is `c`), rounded down so a kept
  span never falls below it. `rv` is `2^56 - 1 - (|first 8 bytes as a big-endian int64| >> 7)` (`Randomness`): the
  bytes `BelemetrySampler.ShouldSample` decides on, so whatever it keeps at a ratio - head or tail - satisfies
  `rv >= th`, and a consumer's consistency check holds. A bare `th` would be checked against the last 7 bytes and
  contradicted for most kept spans (the specification erases it then). A state whose `ot` entry already has another `rv`
  gets no threshold: that randomness is not what decided. Nor does a span whose trace id `ShouldSample` would not keep
  at its ratio (raised by a caller's `belemetry=sr:`, or a processor's random decision): its `rv` contradicts the `th`.
- **The attribute `belemetry.sampling.ratio`** (double) otherwise: every log record, a span of a batch whose resource is
  the browser's (`telemetry.sdk.language = webjs`: relayed, kept by its session, not its trace id), and a span refused a
  threshold as above. Not added when the record has it already (a processor's value wins), nor when `blockedAttributes`
  holds it (the serializers write it after privacy ran: `BelemetryOtlpExporter`'s `ratioAttribute`, and the script passes
  no `sessionRatio` to `createOtlpExporter`); a span's threshold is written either way.
- **The script** (`createOtlpExporter(..., sessionRatio)` from `sampling.sessionRatio`, a record's `samplingRatio` over
  it: `ratioOf`) writes the attribute on every span and log record, never a trace state: the session id decides too.

### Sentry mapping (C# `Exporters/Sentry/`, TS `exporters/sentry.ts`; identical for a browser record)

- **Endpoint:** `{scheme}://{host}{path}/api/{project}/envelope/?sentry_key={key}&sentry_version=7` from the DSN
  `{scheme}://{key}[:{secret}]@{host}{path}/{project}` (`BelemetrySentryDsn`, `parseDsn`). The key is in the URL, not a header:
  no header to keep out of storage, and a stored request needs none. `Content-Type: application/x-sentry-envelope`;
  `compression: gzip` sends `Content-Encoding: gzip` (not during unload).
- **Envelope:** one event each (Sentry takes one per envelope): `{"event_id","dsn":<public DSN>,"sdk":{"name","version"}}`
  `\n{"type":"event","length":<UTF-8 bytes>}\n<event>\n`. No `sent_at`: a stored request is sent later, and Relay would
  shift the event's time by the gap. The event id is made once, with the request, so a retry is deduplicated.
- **Which records:** at or above the minimum severity, (1) a log record with `exception.type` or `exception.message`
  (.NET: not under `Bit.Belemetry.UnhandledExceptions` without `IncludeUnhandledExceptions`), (2) a plain log record (no
  `eventName`) with a body, (3) an `exception` span event with a type or message, as ERROR, unless `Limited`/`limited` or
  (.NET) a log record this exporter sends is the same exception (`LoggedAs`, not dropped, at the minimum severity).
  When every .NET exporter is a Sentry exporter (`BelemetrySettings.ExportsSentryOnly`), the pipeline queues nothing
  else: no meter collector runs, a span without an exception event and a log record that is no candidate
  (`BelemetrySentryEnvelopeSerializer.IsCandidate` at `SentryMinimumSeverity`, the least severe level) are not enqueued for the
  export (the diagnostic timeline still sees them). The script is not narrowed (its `features` are consent's too).
- **Delivery (.NET):** `BelemetryExporterSet.ExportAsync` holds back the rest of a batch's requests to a URL once one
  failed (stored, as `RetryStoredAsync` holds back a failed URL's backlog): a Sentry exporter makes one per event, and
  each would otherwise wait out its own retries with the export lock held. A record whose event cannot be written is
  skipped alone (`Serialize` catches per envelope).
- **Event:** `event_id`, `timestamp` (seconds, millisecond precision: `floor(ms) / 1000`), `platform` (`javascript` when
  the resource's `telemetry.sdk.language` is `webjs`, else `csharp`), `level` (21+ fatal, 17+ error, 13+ warning, 9+ info,
  else debug), `logger` (the scope), `transaction` (span events: the span name), `release` (configured, else
  `{service.name}@{service.version}`, else `{service.version}`; none without a version), `environment`
  (`deployment.environment.name`), `server_name` (`host.name`), `message.formatted` (the body, unless it equals
  `exception.message`), `exception.values` (innermost first; the outermost carries `mechanism {type: generic, handled}`),
  `contexts` (`trace` {trace_id, span_id, parent_span_id for span events, type} when both ids are valid, non-zero hex; `runtime`
  from `process.runtime.*`; `os` {name: `os.type`, raw_description: `os.description`}; `culture` {locale:
  `browser.language`}; `otel` {resource: every resource attribute}), `tags` {`session.id`}, `user` {id: `user.id`, else
  `enduser.pseudo.id`}, `request.headers.User-Agent` (`user_agent.original`), `extra` (the record's attributes but
  `exception.*`, and - when they are the record's own - `session.id`, `user.id` when set, `enduser.pseudo.id` when it is
  the user), `sdk` {`bit.belemetry.javascript` | `bit.belemetry.dotnet`, `telemetry.sdk.version`, settings {infer_ip:
  `never` with `maskIp`, else `auto`}}, and (.NET) `debug_meta.images`.
- **handled:** false under `bit.belemetry.errors` (the script's `error`/`unhandledrejection`; its `trackException` is
  `bit.belemetry.exceptions`) and where `BelemetryDiagnosticEventFactory.OriginOf` says `unhandled`; true otherwise.
- **A .NET stack in a browser record** (a Blazor Server circuit's `TrackException`, forwarded to the script): a stack is
  .NET's when a line is a .NET frame (`IsDotnet`, `isDotnetStack`: `at` and a method with no whitespace before its `(`,
  which no JavaScript frame is) and no JavaScript frame with a line number follows it (a line starting `---` is not
  checked): a JS interop error whose message carries the .NET text, its JS frames after, stays a JavaScript stack, and
  the JavaScript parsers skip its .NET frame lines. A .NET stack is parsed as .NET text on both sides (`ParseDotnet`,
  `parseDotnetStack`), and the event's `platform` is `csharp`; `sdk.name` stays the recorder's. `IsDotnet` runs once per event.
- **Reading the text** (both sides, the same cases in the tests): a .NET frame is read by hand in one pass
  (`DotnetFrame`, `dotnetFrame`), never by a backtracking pattern - a relayed stack is anyone's text: `at {method}(`
  with no whitespace in the method, then the first `)` after which the rest is nothing, ` + 0x{hex}`, and/or
  ` in {file}:line {n}` (the file runs to the last `:line ` before the trailing digits). Numbers are ASCII digits only,
  and one past 2147483647 is no number (`ToInt`, `toInt`): no line, never a failure.
- **Frames** (oldest first, the newest 100 per exception, at most 16 exceptions): JavaScript (`BelemetrySentryStackTrace.ParseJavaScript`,
  `parseStack`; the same cases in `SentryStackTraceTests` and `sentry.test.js`): V8 `at fn (url:l:c)` / `at url:l:c` /
  `async` / `new` / `eval at fn (url:l:c), ...` (the inner location); SpiderMonkey and JavaScriptCore `fn@url:l:c`
  (the first `@`; `async*` dropped; `url line N > eval` is the url at line N; `[native code]`); a line with neither, or
  an `@` line without a line number, `://` or `[native code]`, is not a frame. `function` `?` when anonymous;
  `filename` = `abs_path` = the URL; `in_app` unless no `://`, a `wasm:` URL (the .NET runtime's module), a browser
  extension's scheme, `/_framework/` or `/_content/Bit.Belemetry/`. .NET from the exception object (`log.Exception`, only
  while `exception.stacktrace` is still `log.ExceptionStacktrace`, the text `SetException` made: a stack trace privacy or
  a processor changed, redacted or removed is all there is): the frames `StackTrace.ToString()` shows (the oldest
  always), `function`/`module` as the text names them (an async or iterator `MoveNext` is the method it was written as,
  on its declaring type - an async lambda's or local function's too, `<<Main>b__0>d` is `<Main>b__0`; `+` is `.`; no
  generic arguments), and with a debug image `instruction_addr` (IL offset), `function_id` (the MethodDef row: the
  metadata token without its table byte, as Sentry's .NET SDK sends it), `addr_mode` `rel:{index}` (an image is listed
  once, by the first frame that names it); the outer exception's type and message are the attributes', an inner one's
  message only when the stack text holds it as it is. Each exception of the chain on its own, against the text's
  exception at its index (`ParseDotnet`: the header's ` ---> ` parts against the frame sets the end-of-inner markers
  close, else the outermost only): its file and line come from the text's frames (`TryAddFileInfo`, when the frames
  line up; else from the PDB), and an exception whose object lacks a frame's method (NativeAOT, wholly or in part)
  takes the text's frames. Without the object the text alone is parsed. The frames start at the first frame line (a
  message line starting "at " is the header's; a one-word `at App!<BaseAddress>+0x..` starts them too); an
  `AggregateException`'s other inner exceptions (`---> (Inner Exception #n)`) are not the chain's.
- **Debug image** (`BelemetrySentryDebugImage`, read by hand from the PE file: System.Reflection.Metadata would weigh on every
  WebAssembly app, which has no file): `pe_dotnet`, `code_file` (the path), `code_id` (`{COFF stamp:X8}{SizeOfImage:x}`),
  `debug_id` (CodeView GUID + `-{entry stamp:x8}` for a portable PDB, `-{age:x}` otherwise), `debug_file`,
  `debug_checksum` (`{algorithm}:{hex}`) - Sentry's .NET SDK's values. None in WebAssembly or without a file.

### Production diagnostics

- **Category bits** (`BelemetryDiagnosticCategories`, `diagnostics.ts Category`, names as in `BelemetryDiagnosticJson`):
  navigation 1, component 2, exception 4, http 8, js-interop 16, browser 32, circuit 64, log 128, trace 256, custom 512,
  all 1023. `BelemetryDiagnosticContractTests` reads the TypeScript and fails on a mismatch.
- **Browser event** (`diagnostics.ts DiagnosticEvent`, read by `BelemetryBrowserEvidence`): `{seq, time (ms epoch),
  elapsed (performance.now), cat, name, sev (OTLP number), outcome?, traceId?, spanId?, parentSpanId?, route? (path
  template), dur?, feature, msg?, exc?: {type, message, stack?}, attrs?, prev?}`. The script keeps metadata only:
  HTTP method, status, `server.address`, `error.type` and `url.template` (origin + templated path + allowlisted query);
  click `event.type` and `target.element`; page view route (`templateRoute` of `url.template`, else of the path: a
  caller's template may hold ids or a query - cut at a `?` or `#` outside a parameter's braces, then `templatePath`) and
  navigation type; console messages only with `includeLogMessages`. .NET bounds (2 x `BrowserMaxEvents`, at most 1000),
  re-sanitizes, re-templates routes (`BelemetryUrlTemplate.TemplateRoute`), validates ids and fingerprints exceptions
  itself: the page is untrusted on a server.
- **The timeline taps the pipeline after privacy and processors** (`BelemetryPipeline.Enqueue`: `export` and `diagnose`
  are decided apart; the error limits apply to both). Relayed records are skipped - the browser timeline is the source
  of browser evidence on every host. The framework's `Navigate`/`HandleEvent`/`StartCircuit` activities come through
  the hub's own `ActivityListener` (sampling `AllData`, never `Recorded`, so it changes no export decision).
- **Server isolation**: every `BelemetryDiagnosticsService` of a circuit shares one recorder, acquired by the
  renderer's `SynchronizationContext` (`BelemetryDiagnosticHub.Acquire`, reference counted; the last release closes it).
  A record goes to a recorder only when produced on that context, or under an activity the hub tagged (weakly) while it
  started there *and that has not stopped* - a timer or loop started under a click handler outlives it and is nobody's.
  Never "the only circuit". Unattributed server failures (error logs, failed spans - never a successful request's span)
  go to the trace index, found only by trace ids from that page's own fetch spans, and renumbered when they join a capture.
- **A capture holds no scope**: its consent checks hold the hub (singleton) and the bridge's `BelemetryPageConsent`
  (the page's last grant), never the session, the bridge or the JS runtime - an app may keep a capture past its circuit.
  The report is cached per consent key (each feature, for the process's events and the page's apart).
- **Generations**: a revoke and `Clear` both bump the recorder's generation; an automatic capture built across either is
  discarded (counted `consent_revoked_capture` for a revoke only). A full review queue drops its oldest capture
  (`pending_capture_limit`); only `MaxPendingCaptures` captures in progress refuse a trigger.
- **Exception groups in a capture** export the occurrences of the events the capture exports only; a group known only from
  its history keeps its counts and template (the preview lists those), with no occurrence.
- **Unhandled**: only the framework's categories (`Microsoft.AspNetCore.Components.*Renderer`, the circuit host, the
  WebAssembly host) and Belemetry's own `Bit.Belemetry.UnhandledExceptions` scope mark an exception unhandled; an app's
  `PdfRenderer` logs a handled one.
- **Framework activities** (`BelemetryDiagnosticHub.CreatesActivity`): the hub's listener makes the framework create
  `Navigate`/`HandleEvent`/`StartCircuit` only when that changes nothing for the app's traces - Belemetry's export covers
  the source (its decision, `IgnoredActivityNames` respected), or `Diagnostics.CreateFrameworkActivities` (default: not
  on a server). An unsampled parent makes a parent-based sampler drop the spans under it. `Belemetry.cs` registers the
  component source (`AddComponentsTracing`) on every host, but on WebAssembly and Hybrid the export listens to it only
  with diagnostics on (`BelemetrySettings.ExportsTraceSource`): an app without diagnostics traces as before. A framework
  activity naming a component an `IBelemetryDiagnosticComponentFilter` excludes (BevTools' own UI) is not recorded.
- **The size limit is the whole bundle's** (`BelemetryDiagnosticCaptureBuilder.EnforceLimit`, run last): release, groups,
  components and snapshots measured as written (`BelemetrySupportBundle.MeasureParts`), the timeline in the room left;
  the subject is never cut. A capture given an exception finds the occurrence that logged that object
  (`BelemetryDiagnosticEvent.OccurrenceId`), by fingerprint only when it was never logged.
- **Exceptions of a log record** are read from its attributes (after privacy and processors); the exception object
  only gives the inner exceptions' types, and their messages when the record's stack text still holds them.
- **The bundle format** (`BelemetrySupportBundle`, schema 1): see the README. A format change bumps `SchemaVersion`; a
  fingerprint change bumps `BelemetryExceptionFingerprint.Version` (`TheFingerprint_IsStable_AcrossRunsAndVersions`).

## Tests

| Project | Covers | Run |
| --- | --- | --- |
| `Tests/Bit.Belemetry.Tests` | Model, collectors, aggregation, processors, consent state machine, privacy scrubbing, sampling, both OTLP serializers (protobuf bytes decoded by `Google.Protobuf` types generated from the vendored official `.proto` files in `Tests/Bit.Belemetry.Tests/Protos`), Azure envelopes, the sender's retry and persistence, components (bunit) | `dotnet test` from that folder |
| `Tests/Bit.Belemetry.Tests.EntityFrameworkCore` | The EF Core interceptor against SQLite in memory: span shape, parenting, failures, the filter, the no-listener path | `dotnet test` from that folder |
| `Tests/Bit.Belemetry.Tests.Hangfire` | The Hangfire filter against a real `BackgroundJobServer` on in-memory storage: the execution span, its parent from the enqueue, failures, the filter, the execution metrics and the storage gauges | `dotnet test` from that folder |
| `Tests/Bit.Belemetry.Tests.Hosting` | Every render mode prerenders `<BelemetryScript />` with the right config, the script is served, and a real export reaches an in-process OTLP receiver when the server pipeline is enabled | `dotnet test` from that folder |
| `Tests/Bit.Belemetry.Tests.E2E` | Real browser: page views, clicks, errors, web vitals, fetch + `traceparent`, consent gating, purge on revoke, and unload flush, against the harness hosts and a capturing OTLP/Azure receiver; a support bundle captured and downloaded in Server, WebAssembly and Auto (`/diagnostics` harness page), validated against the format without the library; Blazor Hybrid in the WinForms harness and the unchanged MAUI sample (Windows, WebView2). CI runs it, and the trimmed/AOT publish gate, on demand only (`ci.belemetry.e2e.yml`); `ci.belemetry.yml` builds the MAUI sample for Android, iOS and Mac Catalyst on pull requests | `dotnet test` from that folder (needs `playwright.ps1 install chromium`; the MAUI suite needs the MAUI workloads) |
| `Tests/Bit.Belemetry.Tests.Mcp` | The demo's MCP server | `dotnet test` from that folder |
| `Tests/bit-belemetry-js` | The TS units (protobuf writer, OTLP JSON, Azure mapping, consent, privacy, session, sampling, queue), run under vitest + happy-dom | `npm test` from that folder |
| `Tests/Bit.Belemetry.Benchmarks` | BenchmarkDotNet: the privacy rules, the synchronous recording paths (ILogger, Activity, Counter, Histogram) and the encoders. Not run by CI; see its README for the last numbers | `dotnet run -c Release -- --filter "*"` from that folder |
