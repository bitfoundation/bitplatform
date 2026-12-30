# Bit.Bsync

Local-first document replication for .NET and Blazor. Writes commit to a replica on the device and never wait for the
network; one tab or process replicates in the background, pushes are retry-safe, pulls resume from a checkpoint, and a
conflict is kept for a decision instead of being silently overwritten. Replicas live in IndexedDB in the browser, in
SQLite (optionally encrypted) on native hosts, in the application's own Bit.Bsqlite database, or in Bit.BlazeDb (in
memory, journaled to OPFS, IndexedDB or files); the server keeps the feed in the application's own database: PostgreSQL
or SQL Server through their optimized authorities, or any relational database through EF Core. Every one of those is
an extension point you can implement for another database (see [Documentation](#documentation)).

```csharp
// Server
builder.Services.AddBitBsyncServerServices(bsync => bsync
    .UsePostgreSql(dataSource)
    .AddCollection<Note>("notes", NotesJson.Default));
app.MapBitBsync(http => http.User.FindFirst("tenant")?.Value);

// Blazor WebAssembly client
builder.Services.AddBitBsyncServices(bsync => bsync
    .UseHttp(new Uri(builder.HostEnvironment.BaseAddress))
    .UseIndexedDb()
    .AddCollection<Note>("notes", NotesJson.Default));

// Any component
@inject IBsyncCollection<Note> Notes
await Notes.SaveAsync(new Note { Title = "Works offline" });
```

Every type is in the `Bit.Bsync` namespace: add `using Bit.Bsync;` (or `@using Bit.Bsync`) and nothing more.

Every piece is pluggable: the transport (`UseHttp` or `UseTransport`), the replica storage (`UseIndexedDb`, `UseSqlite`,
`UseBsqlite`, `UseBlazeDb`, or `UseStorage` with your own), and session features that work with any storage
(`AddSessionFeature`; `UseBrowserLifecycle`, `UseBrowserTabCoordination` and `UseBrowserPersistence` in the browser). An
app on Bit.BlazeDb, for example, references `Bit.Bsync.Storage.BlazeDb` (and `Bit.Bsync.Blazor` for the browser's wake-ups), never the IndexedDB
store:

```csharp
builder.Services.AddBitBsyncServices(bsync => bsync
    .UseHttp(new Uri(builder.HostEnvironment.BaseAddress))
    .UseBlazeDb()
    .UseBrowserLifecycle()
    .AddCollection<Note>("notes", NotesJson.Default));
```

Bsync's documentation website lives in [`Demo`](https://github.com/bitfoundation/bitplatform/tree/develop/src/Utilities/Bsync/Demo/) - run the
`Demo/Server` project, or visit [bsync.bitplatform.dev](https://bsync.bitplatform.dev). Its playground, conflict lab and
clock explorer run the engine in the browser's memory; its live page keeps a real IndexedDB replica that replicates to
the demo server's EF Core authority on SQLite.

## Table of Contents

- [Why Bsync](#why-bsync)
- [Packages](#packages)
- [Installation](#installation)
- [Collections, scopes and JSON](#collections-scopes-and-json)
- [Entity Framework Core](#entity-framework-core)
- [Conflicts](#conflicts)
- [Accounts on a shared device](#accounts-on-a-shared-device)
- [Inside an application's HTTP pipeline](#inside-an-applications-http-pipeline)
- [Where it runs](#where-it-runs)
- [Trimming and AOT](#trimming-and-aot)
- [Upgrading](#upgrading)
- [What this release does not claim](#what-this-release-does-not-claim)
- [MCP server (for AI agents)](#mcp-server-for-ai-agents)
- [Tests](#tests)
- [Documentation](#documentation)
- [License](#license)

## Why Bsync

- **Offline is the normal case.** A save is a local transaction plus a pending operation; replication happens later and
  repeats safely. Nothing waits for a round trip.
- **No silent data loss.** Every operation is immutable and acknowledged by a receipt; a concurrent edit becomes a kept
  conflict the app resolves (or a policy you choose resolves).
- **One API in every render mode.** `IBsyncCollection<T>` is the same in Blazor WebAssembly, Server, Auto, MAUI, WPF,
  WinForms and console apps.
- **Your database, your server.** The feed lives next to your tables in PostgreSQL or SQL Server and the endpoints are
  ordinary ASP.NET Core routes under your authorization policies.

## Packages

| Package | What it adds |
|---|---|
| `Bit.Bsync` | The protocol, replication engine, client session and collection API, the HTTP transport and the source generator |
| `Bit.Bsync.Blazor` | Storage-independent Blazor integration: the browser's wake-ups, tab coordination and persistent storage (`UseBrowserLifecycle`, `UseBrowserTabCoordination`, `UseBrowserPersistence`) for any replica storage, components, and the server-connected collection for Interactive Server and prerendering |
| `Bit.Bsync.Storage.IndexedDb` | The IndexedDB replica for Blazor WebAssembly and PWAs (`UseIndexedDb`, with the tab lease and wake-ups on by default) |
| `Bit.Bsync.Storage.Sqlite` | The SQLite replica for native hosts, plain or encrypted (SQLCipher); the app brings the native library |
| `Bit.Bsync.Storage.Bsqlite` | The replica in the app's own Bit.Bsqlite database (browser and Blazor Hybrid), next to its EF Core tables |
| `Bit.Bsync.Storage.BlazeDb` | The replica in Bit.BlazeDb: in memory, journaled to OPFS or IndexedDB in the browser and to files on native hosts, optionally encrypted at rest; one tab at a time, or every tab with `MultiTab`; and an orchestration store (`BsyncBlazeDbOrchestrationStore`) |
| `Bit.Bsync.Attachments` | Content-addressed blob caches (plain, encrypted, chunked), resumable transfers, pins and the offline content packages that pin them |
| `Bit.Bsync.Attachments.Browser` | The browser's attachment storage for Blazor WebAssembly and PWAs: verified blob bytes, cache metadata and locks in IndexedDB (`BsyncBrowserAttachments`, `BsyncBrowserBlobStore`); an IndexedDB app without attachments leaves it out |
| `Bit.Bsync.Offline` | Recoverable workflows, read-model generations, background work dispatch and diagnostics; it does not need `Bit.Bsync.Attachments` |
| `Bit.Bsync.Maui` | Background sync on Android (WorkManager) and iOS/Mac Catalyst (BGTaskScheduler, background downloads) |
| `Bit.Bsync.Server.AspNetCore` | The sync, blob, multipart and operator endpoints, retention and workflow workers; blob stores on disk or, through `BsyncStagedBlobStore`, on any object store (a FluentStorage adapter is in the samples). It does not need `Bit.Bsync.Attachments` |
| `Bit.Bsync.Server.PostgreSql` | The PostgreSQL authority |
| `Bit.Bsync.Server.SqlServer` | The SQL Server authority, Change Tracking capture and workflow helpers |
| `Bit.Bsync.Server.EntityFrameworkCore` | An authority on the app's own `DbContext` (any relational EF Core provider), EF entity sets as collections, and publishing of the app's own EF changes |
| `Bit.Bsync.Testing` | The public authority and local-store conformance suites |

Every package targets `net11.0` and `net10.0`.

## Installation

Step-by-step setups for every host (Blazor WebAssembly, Server and Auto, MAUI, WPF and console, ASP.NET Core with
PostgreSQL or SQL Server) are in [docs/getting-started.md](https://github.com/bitfoundation/bitplatform/blob/develop/src/Utilities/Bsync/docs/getting-started.md).
In short:

- a document type that implements `IBsyncEntity` (or derives from `BsyncEntity` with `[BsyncDocument]`) and a
  source-generated JSON context that declares it and the four protocol types;
- on the server, `AddBitBsyncServerServices` with a storage (`UsePostgreSql`, `UseSqlServer`) and `MapBitBsync`;
- on the client, `AddBitBsyncServices` with `UseHttp`, a replica storage (`UseIndexedDb`, `UseSqlite`, `UseBlazeDb`, or
  `UseBsqlite` for an app on Bit.Bsqlite) and the same collections.

Native hosts reference `SQLitePCLRaw.bundle_e_sqlite3` (or `SQLitePCLRaw.bundle_e_sqlcipher` for encrypted replicas;
never both, and not next to EF Core SQLite's bundle).

## Collections, scopes and JSON

- **JSON metadata** comes from a `JsonSerializerContext`, or from the application's single `JsonSerializerOptions` whose
  resolver chain combines several contexts: `AddCollection<Todo>("todos", appJsonOptions)`. Either way it must provide
  the document and `BsyncPullRequest`, `BsyncPullResult<T>`, `BsyncPushRequest<T>` and `BsyncPushResult<T>`; nothing
  falls back to reflection.
- **Scopes** isolate data. Map collections with different scopes in their own route groups and give the client each
  group's prefix:

  ```csharp
  app.MapBitBsyncCollections(new BsyncEndpointOptions { SupportedSchemas = schemas, ResolveScope = http => "user:" + UserId(http) },
      group => group.Add<TodoItemDto>("todos"), "api/v1/sync/user").RequireAuthorization("todos");
  app.MapBitBsyncCollections(new BsyncEndpointOptions { SupportedSchemas = schemas, ResolveScope = http => "tenant:" + TenantId(http) },
      group => group.Add<ProductDto>("products"), "api/v1/sync/tenant").RequireAuthorization("tenant-selected");

  bsync.AddCollection<TodoItemDto>("todos", json, routePrefix: "api/v1/sync/user")
       .AddCollection<ProductDto>("products", json, routePrefix: "api/v1/sync/tenant");
  ```

- **Ids** are strings chosen by the client, so documents created offline never collide. `BsyncIds.NewGuid()` creates a
  time-ordered (version 7) Guid in `"N"` or `"D"` form.

## Entity Framework Core

`Bit.Bsync.Server.EntityFrameworkCore` does three things for an application that already keeps its data in EF Core.

**The feed in the application's own `DbContext`.** The EF Core authority keeps feeds, receipts and read membership in
`bs_*` tables of the application's model, so it runs on any relational provider (SQLite, SQL Server, PostgreSQL; MySQL is
untested). The application's migrations create the tables; the authority never runs DDL and refuses to start without
them:

```csharp
protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder.AddBitBsync();

builder.Services.AddDbContextFactory<AppDbContext>(o => o.UseSqlite(connectionString));
builder.Services.AddBitBsyncServerServices(bsync => bsync
    .UseEntityFrameworkCore<AppDbContext>()
    .AddCollection<TodoItemDto>("todos", AppJsonContext.Default));
```

Commits of other server processes are found by polling (`CommitPollInterval`, 5 seconds). On PostgreSQL
`UsePostgreSqlCommitHints` of `Bit.Bsync.Server.PostgreSql` announces them at once with `LISTEN`/`NOTIFY`, and the poll
stays beside it for a notification that is lost. It needs no table, only a connection that is not behind a
transaction-mode pooler. PostgreSQL has no permission for `LISTEN`: every role that can connect to the database can read the
notifications, which name the collection and scope of each commit (never a document), whatever the channel is called. And a
notification wakes all of the scope's clients on the other servers, so with `Readers` or `Rules` a user may learn that
something they cannot read changed, and when. Rely on the poll alone where either matters:

```csharp
builder.Services.AddBitBsyncServerServices(bsync => bsync
    .UseEntityFrameworkCore<AppDbContext>()
    .UsePostgreSqlCommitHints(NpgsqlDataSource.Create(connectionString))
    .AddCollection<TodoItemDto>("todos", AppJsonContext.Default));
```

Its tables have their own layout: never point it at a database schema the PostgreSQL or SQL Server authority uses. It
finds collections, scopes, document ids, operation ids and principal keys by their UTF-16 bytes (the binary
`collection_key`, `scope_key`, `id_key`, `operation_key` and `principal_key` columns), so they stay ordinal on a case-insensitive collation such as SQL Server's or MySQL's default; the text columns
beside them are for reading. On SQLite all feeds share one writer. The PostgreSQL and SQL Server authorities stay the faster choice on those databases;
when the application's migrations own their schema too, apply `BitBsyncServerPostgreSql.GetSchemaScript()` or
`BitBsyncServerSqlServer.GetSchemaScript()` with `migrationBuilder.Sql(...)` and register them with `createSchema: false`.

**Entity sets as collections.** An entity set maps to a collection on any of these authorities, in the authority's
transaction:

```csharp
var todos = new BsyncEntitySet<TodoItemDto, TodoItem>
{
    ScopeOf = t => "user:" + t.UserId,
    AssignScope = (t, scope) => t.UserId = Guid.Parse(scope["user:".Length..]),
    GuidFormat = "D",                                      // the key's string form; choose once per collection
    IgnoredMembers = new HashSet<string> { "TenantId" },   // values the app's DbContext maintains itself
};
```

Concurrency tokens (`rowversion`, `xmin`, an app-incremented `Version`) and values the database generates on updates are
read but never written from a document, and the document's `UpdatedAt` (a hybrid logical clock) is never copied onto an
entity. A value generated only on insert (a default, a sequence) is generated when the document leaves it at its default.
Replicas get the values the row was saved with. A replica's id must be in the collection's `GuidFormat` and, letter case
included, the key of the row the database finds for it; another one is rejected, so a row never appears under two ids.

The write handler only touches rows of the caller's scope. `ScopeOf` must return exactly the string `ResolveScope` gives,
and a navigation it reads must be auto-included or lazily loaded. A document cannot choose the scope: `AssignScope` runs
for new rows, and again when a document changed the scope (so it should set the scope and nothing else), and a write that
would still leave the row in another scope is `forbidden`. One whose scope comes from a row that has not arrived yet is
retried (`dependency-missing`). The handler creates its `DbContext` with your factory: keep that context's query filters on
the tenant, and leave out those that hide archived or soft-deleted rows, or a replica's delete of such a row is accepted
while the row stays.

**The application's own writes.** Replicas receive the application's changes to a mapped entity set when they are saved
with `SaveChangesAndPublishAsync`, or with a plain `SaveChangesAsync` on a context that has the interceptor:

```csharp
options.AddInterceptors(new BsyncPublishingInterceptor(BsyncProjection.For(todos, publisher)));
```

Changes are published in the save's transaction; replicated writes and explicit publishing are never published twice,
and a synchronous `SaveChanges` of a published row throws.

## Conflicts

Conflicts are kept by default. To resolve them by policy, configure the collection on the client:

```csharp
bsync.AddCollection<TodoItemDto>("todos", json, configure: o => o with { ConflictHandler = new BsyncLastWriteWinsConflictHandler<TodoItemDto>() });
```

`BsyncLastWriteWinsConflictHandler` compares authoring times (hybrid logical clocks), `BsyncClientWinsConflictHandler`
keeps the local change, `BsyncServerWinsConflictHandler` the server's, and `BsyncThreeWayMergeConflictHandler` merges
members.

## Accounts on a shared device

Each account has its own replica: `UseAccount((services, cancellationToken) => ...)` resolves the signed-in user. On
sign-out, finish the upload first, while `UseAccount` still resolves the account that signs out
(`session.SyncAsync(account, BsyncGoal.Complete, budget)`; in a browser tab that does not hold the replication lease,
the tab that does uploads and reports back), and only then change the app's authentication state; then keep the
account's replica (it stays invisible to other accounts) or remove it with `session.DeleteReplicaAsync(account)`. The
order matters: once `UseAccount` resolves another account (or none), every request of the previous one is refused
before it is sent, so an upload started after that only waits out its budget. Switching accounts abandons the
previous account's in-flight sync, so its work never lands in the new account's replica. A collection nobody used since
the switch sends nothing more for the previous account: the signed-in account is resolved again before every request,
and a stale session closes its replica, keeping its pending work and its sync-rule subscriptions for that account's next
sign-in (the refusal is `account-switched`, not `forbidden`, so nothing is evicted). A resolver that throws is a
transient failure: the session retries with backoff. Every request names
its account (`BsyncHttpSyncTransportOptions.AccountOption` in `HttpRequestMessage.Options`), so a shared credential
handler can attach that account's token; or pass `UseHttp(server, (services, account) => client)` to get a client per
account.

## Inside an application's HTTP pipeline

- `MapBitBsync` and `MapBitBsyncCollections` return the route group: put the app's authorization policies, CORS (for a
  standalone API host) and rate limiting on it, under any prefix such as `api/v1/sync`.
- `UseHttp(server, sp => httpClient)` takes the app's own `HttpClient`, so its handler chain (token refresh after a 401,
  retries, online-state tracking, telemetry) applies; such handlers can send Bsync's requests again.
- With cookie authentication the routes require the custom `Bsync-Protocol` header and JSON bodies, so browsers always
  preflight cross-origin requests.

## Where it runs

| Host | Replica | Notes |
|---|---|---|
| Blazor WebAssembly, PWA | IndexedDB | one tab replicates (Web Locks), the others follow |
| Blazor Server, prerendering, static SSR | none: a server-connected collection | each circuit reads and writes as its own authenticated user |
| Blazor Auto | server-connected, then IndexedDB after activation | |
| MAUI, WPF, WinForms, console | SQLite, plain or SQLCipher | background sync with `Bit.Bsync.Maui` |
| An app on Bit.Bsqlite: Blazor WebAssembly, Interactive WebAssembly/Auto once in the browser, Blazor Hybrid | the app's Bsqlite database (`UseBsqlite`): OPFS, IndexedDB, Cache Storage or memory in the browser, a SQLite file in Hybrid | Bsync's `bs_*` tables next to the app's; every tab replicates; no encryption at rest |
| Blazor WebAssembly, Blazor Hybrid, MAUI, WPF, WinForms, console with `UseBlazeDb` | a BlazeDb database per account: OPFS (IndexedDB where OPFS cannot be written) in the browser, files elsewhere | the whole replica in memory; each write flushed before it is acknowledged; optional AES-GCM at rest; one tab or process holds an account's replica at a time |

Bsync registers no service worker. In a PWA, cache `_content/Bit.Bsync.Blazor/bit-bsync-*.js` and `_content/Bit.Bsync.Storage.IndexedDb/bit-bsync-*.js` (with
browser attachments, `_content/Bit.Bsync.Attachments.Browser/bit-bsync-*.js` too) with the rest of the app
(Bswup's `FullOffline` mode does), with `UseBsqlite` Bsqlite's `_content/Bit.Bsqlite/` assets (its worker, engine and
VFS modules), and with `UseBlazeDb` `_content/Bit.BlazeDb/bit-blazedb-*.js` and
`_content/Bit.Bsync.Storage.BlazeDb/bit-bsync-*.js`.

The Bsqlite store is tested against the store conformance suite on Bsqlite's OPFS and IndexedDB backends in Chromium and
Firefox, on IndexedDB in WebKit (Playwright's WebKit cannot open Bsqlite's OPFS backend), and on its file-system backend
(Blazor Hybrid's) on Windows, where a writer process killed at an arbitrary point loses no acknowledged write. The BlazeDb
store is tested the same way: the conformance suites on BlazeDb's OPFS and IndexedDB backends in Chromium and Firefox and
on IndexedDB in WebKit (Playwright's WebKit cannot write OPFS), including a second tab refused while the first holds the
replica, and on its in-memory and file backends on Windows with the process-kill tests.

## Trimming and AOT

The client packages are AOT-compatible and trim-safe: all JSON goes through source-generated metadata and the browser
modules are plain ES modules. `Bit.Bsync.Storage.Bsqlite` is too, as is Bit.Bsqlite under it (both `IsAotCompatible`);
it brings EF Core's SQLite provider with Bit.Bsqlite, which an app on Bsqlite already has. `Bit.Bsync.Storage.BlazeDb` is
too: its tables are compiled by BlazeDb's source generator into the package, and documents go through the collection's
source-generated JSON metadata.
`Bit.Bsync.Server.EntityFrameworkCore` maps entities by reflection and is for servers only.

What Bsync adds to a published Blazor WebAssembly app, measured on four minimal `net11.0` apps in
[`Tests/SizeProbes`](https://github.com/bitfoundation/bitplatform/tree/develop/src/Utilities/Bsync/Tests/SizeProbes),
identical except for what they reference: an empty app (Baseline); one `IBsyncCollection<T>` over
`UseHttp().UseIndexedDb()` (IndexedDb); an app on Bit.Bsqlite with one EF Core `DbContext` (Bsqlite baseline); and that
app plus one `IBsyncCollection<T>` over `UseHttp().UseBsqlite()` (Bsqlite). Each is published in Release with the Blazor
WebAssembly defaults (`PublishTrimmed`, `TrimMode` partial) and `InvariantGlobalization`, with the `wasm-tools` workload
installed; the AOT columns add `RunAOTCompilation` and `WasmStripILAfterAOT`. The bytes are every file under
`wwwroot/_framework` and `wwwroot/_content` except the `.br`/`.gz` siblings, source maps and symbols; Brotli counts each
file's `.br` sibling as the publish wrote it. KB is 1,024 bytes. Measured on 2026-12-25 with SDK 11.0.101 on Windows.

| | Trimmed, raw | Trimmed, Brotli | AOT, raw | AOT, Brotli |
|---|---:|---:|---:|---:|
| Baseline (absolute) | 5,539 KB | 1,719 KB | 17,805 KB | 3,925 KB |
| IndexedDb - Baseline: Bsync on IndexedDB | 1,077 KB | 362 KB | 5,125 KB | 1,088 KB |
| Bsqlite - Bsqlite baseline: Bsync in an app already on Bsqlite | 685 KB | 221 KB | 3,161 KB | 679 KB |
| Bsqlite baseline - Baseline: Bit.Bsqlite and EF Core, no Bsync | 13,234 KB | 3,874 KB | 47,550 KB | 9,450 KB |
| Bsqlite - Baseline: Bsync with Bit.Bsqlite and EF Core | 13,918 KB | 4,095 KB | 50,711 KB | 10,129 KB |
| IndexedDb (absolute) | 6,616 KB | 2,081 KB | 22,930 KB | 5,013 KB |
| Bsqlite (absolute) | 19,457 KB | 5,814 KB | 68,516 KB | 14,054 KB |

Of the IndexedDB delta, 26 KB raw (8 KB Brotli) is the browser modules under `_content/Bit.Bsync.Blazor` and
`_content/Bit.Bsync.Storage.IndexedDb`; the rest is `Bit.Bsync`,
`Bit.Bsync.Blazor`, `Bit.Bsync.Storage.IndexedDb` and the framework assemblies they keep from trimming (`System.Net.Http` above all). In
an app on Bsqlite, Bsync adds no static assets. `_content/Bit.Bsqlite` holds every wa-sqlite engine build and VFS
(2,986 KB, 987 KB Brotli), of which a browser downloads only what its backend needs, so the published bytes overstate
what Bsqlite costs at run time.

Boilerplate's offline Todo app, which already ships Bit.Bsqlite and EF Core, has a 9.9 MB budget: Bsync over
`UseBsqlite` adds 221 KB Brotli (685 KB raw) to its trimmed publish and 679 KB Brotli (3,161 KB raw) to its AOT one,
and the AOT probes publish with no trim or AOT warning.

[`Tests/Bit.Bsync.Tests.SizeBudget`](https://github.com/bitfoundation/bitplatform/tree/develop/src/Utilities/Bsync/Tests/Bit.Bsync.Tests.SizeBudget)
publishes the probes and fails when a delta (per file group, raw and Brotli) or an absolute Brotli total grows more than
10% past [`Tests/SizeProbes/size-budget.json`](https://github.com/bitfoundation/bitplatform/blob/develop/src/Utilities/Bsync/Tests/SizeProbes/size-budget.json).
[CI Bsync E2E](https://github.com/bitfoundation/bitplatform/blob/develop/.github/workflows/ci.bsync.e2e.yml) runs it on
the trimmed publish, and its `size-aot` qualification on the AOT one. When an increase is intended, rerun it with
`BSYNC_SIZE_BUDGET_WRITE=true` (with `BSYNC_SIZE_VARIANT=aot` for the AOT budgets) and update this table.

## Upgrading

Bit.Bsync continues the `Bsync` 0.x packages.

- **Every type is in `Bit.Bsync` and starts with `Bsync`**: `SyncSession` is `BsyncSession`, `ISyncCollection<T>` is
  `IBsyncCollection<T>`, `Checkpoint` is `BsyncCheckpoint`, and so on; the complete table is in
  [docs/engineering/bitplatform-rename-map.md](https://github.com/bitfoundation/bitplatform/blob/develop/src/Utilities/Bsync/docs/engineering/bitplatform-rename-map.md).
- **Registration:** `AddBsync` is `AddBitBsyncServices`, `AddBsyncServer` is `AddBitBsyncServerServices`, `MapBsync` is
  `MapBitBsync`, and `MapSyncCollection(s)`, `MapSyncBlobs`, `MapSyncMultipartUploads`, `MapBsyncAdmin` and
  `AddBsyncWorkflowWorker` are `MapBitBsyncCollection(s)`, `MapBitBsyncBlobs`, `MapBitBsyncMultipartUploads`,
  `MapBitBsyncAdmin` and `AddBitBsyncWorkflowWorker`.
- **Attributes:** `[BsyncDocument]`, `[BsyncIndexed]`, `[BsyncMergeAsSet]`, `[BsyncMergeAsCounter]`; the members the
  generator adds keep their names.
- **Packages:** `Bsync.*` is `Bit.Bsync.*`; the conformance suites moved to `Bit.Bsync.Testing`; the browser modules are
  `_content/Bit.Bsync.Blazor/bit-bsync-*.js`, `_content/Bit.Bsync.Storage.IndexedDb/bit-bsync-*.js` and
  `_content/Bit.Bsync.Attachments.Browser/bit-bsync-*.js`; the IndexedDB replica is in `Bit.Bsync.Storage.IndexedDb`, the
  browser's attachment storage in `Bit.Bsync.Attachments.Browser`, and `Bit.Bsync.Blazor` holds no storage.
- **Stores upgrade in place.** Existing replicas and server databases are upgraded on first open or start, keeping
  pending work: SQLite and Bsqlite stores to schema 7, IndexedDB to document schema 6, PostgreSQL to schema 4 and SQL
  Server to schema 5 (an EF Core authority needs a migration). Older binaries then refuse the upgraded stores, and new
  receipts use a new fingerprint format, so upgrade every device, tab and server sharing a store together. Wire-protocol
  additions stay optional, so older clients keep working against a newer server. Read the
  [upgrade notes](docs/guide.md#050--060-unreleased) before deploying. The history of the 0.x releases is in
  [docs/engineering/history.md](https://github.com/bitfoundation/bitplatform/blob/develop/src/Utilities/Bsync/docs/engineering/history.md).

## What this release does not claim

- The EF Core authority is tested on SQLite, SQL Server and PostgreSQL, not on MySQL.
- Native background sync (`Bit.Bsync.Maui`) is qualified on the Android emulator only (API 36: WorkManager runs with the
  app in the background, after a process kill and a force-stop, offline and with backoff, account deletion, the
  foreground-service path, with the MAUI sample's plain SQLite replica; [guide](docs/guide.md#qualifying-on-devices)).
  Physical Android devices, iOS and Mac Catalyst (BGTaskScheduler, background URLSession), locked-device key access and
  SQLCipher on mobile have been compiled, not run; native Safari and mobile browsers are not yet qualified.
- The blob envelope and IndexedDB record encryption have not had an independent cryptography review.
- The Bsqlite store (`UseBsqlite`) has no encryption at rest and no lease between tabs (every tab replicates); its
  Cache Storage and in-memory backends and Bsqlite's OPFS backend in WebKit are not covered by its tests.
- The BlazeDb store (`UseBlazeDb`) keeps the whole replica in memory and lets one tab or process hold an account's replica
  at a time: another tab gets `BsyncLocalStoreUnavailableException` (`blocked`) until the first one closes it. BlazeDb's
  OPFS backend in WebKit is not covered by its tests, and its encrypted storage has not had an independent review.

The open work is tracked in [docs/engineering/bitplatform-port-plan.md](https://github.com/bitfoundation/bitplatform/blob/develop/src/Utilities/Bsync/docs/engineering/bitplatform-port-plan.md)
and [docs/engineering/implementation-plan.md](https://github.com/bitfoundation/bitplatform/blob/develop/src/Utilities/Bsync/docs/engineering/implementation-plan.md).

## MCP server (for AI agents)

The demo website hosts a [Model Context Protocol](https://modelcontextprotocol.io) server at
`https://bsync.bitplatform.dev/mcp` (`http://localhost:5590/mcp` locally). Point your coding agent at it to let it read
the library itself instead of guessing: `SearchBsync` searches this README, the guides, every public type and member,
the setup guides and the demo's sources at once; `GetBsyncDocument` returns this README or a guide, whole or one
section; `GetBsyncSetupGuide` the wiring for one hosting model (a Blazor Web App, standalone WebAssembly, Server,
Hybrid, or a server on PostgreSQL, SQL Server or EF Core); `GetBsyncApi` one public type with its members and documentation; and
`GetBsyncSourceFile` one of the demo's files. Each returns its index when called without a key, every tool is
read-only, and every one is also a plain HTTP GET under `/api/mcp/...`. See the MCP server page of the demo website for
the resources and prompts.

## Tests

```shell
cd src/Utilities/Bsync/Tests/Bit.Bsync.Tests && dotnet test                     # unit, conformance, wire fixtures, process kill
cd src/Utilities/Bsync/Tests/Bit.Bsync.Tests.SqliteEncrypted && dotnet test     # encrypted SQLite
cd src/Utilities/Bsync/Tests/Bit.Bsync.Tests.Mcp && dotnet test                 # the demo's MCP server, hosted in-memory
cd src/Utilities/Bsync/Tests/bit-bsync-js && npm test                           # Web Locks release
```

The browser suite (`Tests/Bit.Bsync.Tests.Browser`), the PostgreSQL and SQL Server suites (set `BSYNC_POSTGRES` or
`BSYNC_SQLSERVER` to a server where the user may create databases), the package consumers and the size budget
(`Tests/Bit.Bsync.Tests.SizeBudget`, see [Trimming and AOT](#trimming-and-aot)) run in
[CI Bsync E2E](https://github.com/bitfoundation/bitplatform/blob/develop/.github/workflows/ci.bsync.e2e.yml); the
build, unit tests and packs run in [CI Bsync](https://github.com/bitfoundation/bitplatform/blob/develop/.github/workflows/ci.bsync.yml).
Building `Bit.Bsync.Maui`'s platform targets needs the .NET MAUI workloads (`dotnet workload restore`); pass
`-p:BsyncMauiPlatforms=false` to build without them.

## Documentation

- [Getting started](https://github.com/bitfoundation/bitplatform/blob/develop/src/Utilities/Bsync/docs/getting-started.md) for each host
- [Concepts](https://github.com/bitfoundation/bitplatform/blob/develop/src/Utilities/Bsync/docs/concepts.md): what is guaranteed and how replication works
- [Guide](https://github.com/bitfoundation/bitplatform/blob/develop/src/Utilities/Bsync/docs/guide.md): attachments, recovery, observability, upgrades and the support matrix
- [Extending Bsync](https://github.com/bitfoundation/bitplatform/blob/develop/src/Utilities/Bsync/docs/extending.md): your own local store, transport, server storage, blob store, conflict policy, scheduler or key provider
- [Protocol](https://github.com/bitfoundation/bitplatform/blob/develop/src/Utilities/Bsync/docs/protocol.md)
- [Migrating from CommunityToolkit.Datasync](https://github.com/bitfoundation/bitplatform/blob/develop/src/Utilities/Bsync/docs/migrating-from-datasync.md)
- Engineering records: [architecture decisions](https://github.com/bitfoundation/bitplatform/blob/develop/src/Utilities/Bsync/docs/engineering/architecture.md), [port plan](https://github.com/bitfoundation/bitplatform/blob/develop/src/Utilities/Bsync/docs/engineering/bitplatform-port-plan.md), [shared internals](https://github.com/bitfoundation/bitplatform/blob/develop/src/Utilities/Bsync/docs/engineering/internals-visible-to.md)

## License

MIT, see the repository's [LICENSE](https://github.com/bitfoundation/bitplatform/blob/develop/LICENSE).
