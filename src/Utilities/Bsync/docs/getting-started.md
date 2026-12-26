# Getting started

Each host needs about twenty lines: a document type with a source-generated JSON context, one `AddBitBsyncServices` call in the
client and one `AddBitBsyncServerServices` plus `MapBitBsync` in the server (D2, D3). The sections after the quick starts show the
same pieces without the builders, for custom hosts and tests.

## The document and its JSON

```csharp
public sealed class Note : IBsyncEntity
{
    public string Id { get; set; } = Guid.CreateVersion7().ToString();
    public BsyncHlcTimestamp UpdatedAt { get; set; }
    public bool Deleted { get; set; }

    public string Title { get; set; } = string.Empty;
}

// The document and the four protocol messages, source-generated (trim and AOT safe).
[JsonSerializable(typeof(Note))]
[JsonSerializable(typeof(BsyncPullRequest))]
[JsonSerializable(typeof(BsyncPullResult<Note>))]
[JsonSerializable(typeof(BsyncPushRequest<Note>))]
[JsonSerializable(typeof(BsyncPushResult<Note>))]
public sealed partial class NotesJson : JsonSerializerContext;
```

### Or let the generator write the plumbing

The `Bit.Bsync` package includes a source generator (D4). Mark a `partial` class with `[BsyncDocument]`, derive it from
`BsyncEntity` (or declare `Id`, `UpdatedAt` and `Deleted` yourself), and keep the one JSON context above:

```csharp
[BsyncDocument("notes")]
public partial class Note : BsyncEntity
{
    [BsyncIndexed] public string Title { get; set; } = string.Empty;   // a local index: Note.SyncIndexes.Title
    [BsyncMergeAsSet] public List<string> Tags { get; set; } = [];      // merged as a set: Note.SyncMergeOptions
}
```

The generator adds `Note.SyncClone` (a copy without reflection or JSON), `Note.SyncIndexes.All`,
`Note.SyncMergeOptions` and the registrations `bsync.AddNote()` (client, with the context, indexes and cloner) and
`bsync.AddNote()` (server). It cannot write the JSON context: one generator's output is invisible to another, so
System.Text.Json's generator would not see it. It warns (`BSYNC001`) when no context serializes the class, and
explains why it skipped the cloner (`BSYNC003`) when a member has a type it does not know how to copy.

Always name the collection, as `[BsyncDocument("notes")]` does. Without a name the collection is the class name in camel
case (`note`), and the replicas, pending writes and server feeds are kept under that name, so renaming the class would
leave them behind. The generator warns about it (`BSYNC006`); keep the name it reports when you pin it, so data already
stored under it stays found.

## Server (ASP.NET Core)

```csharp
var builder = WebApplication.CreateBuilder(args);
builder.Services.AddBitBsyncServerServices(bsync => bsync
    .UsePostgreSql(NpgsqlDataSource.Create(builder.Configuration["Bsync:PostgreSql"]!))   // or .UseSqlServer(connectionString)
    .AddCollection<Note>("notes", NotesJson.Default));
builder.Services.AddAuthentication().AddJwtBearer();
builder.Services.AddAuthorization();

var app = builder.Build();
app.UseAuthentication();
app.UseAuthorization();
app.MapBitBsync(http => http.User.FindFirst("tenant")?.Value);   // the caller's scope; anonymous callers get 401
app.Run();
```

`AddCollection` takes the application hooks (`CanWrite`, `Validator`, `Readers`, `WriteHandler`, …) in its
`configure` callback. `UseInMemory()` keeps everything in memory for demos.

## Blazor WebAssembly

```csharp
builder.Services.AddBitBsyncServices(bsync => bsync
    .UseHttp(new Uri(builder.HostEnvironment.BaseAddress))
    .UseIndexedDb()
    .AddCollection<Note>("notes", NotesJson.Default));
```

Components inject `IBsyncCollection<Note>` to read and write and `BsyncSession<Note>` for the status. One tab replicates
for all tabs of the browser profile; the others follow and hand over when shown.

Files attached to documents (`BsyncBrowserAttachments.OpenAsync(js, account, http)`, see
[device setup](guide.md#device-setup-d7)) need `Bit.Bsync.Attachments.Browser`, which brings `Bit.Bsync.Attachments`;
`Bit.Bsync.Storage.IndexedDb` carries no attachment code, so an app without files leaves both out.

An app that already keeps its local data in [Bit.Bsqlite](https://github.com/bitfoundation/bitplatform/tree/develop/src/Utilities/Bsqlite/)
uses `UseBsqlite()` instead, and keeps its replicas in that database: see
[Durable storage on Bit.Bsqlite](#durable-storage-on-bitbsqlite-one-database-with-the-app).

## .NET MAUI (Blazor Hybrid) and WPF, WinForms, Avalonia, console

```csharp
builder.Services.AddBitBsyncServices(bsync => bsync
    .UseHttp(new Uri("https://example.com/"), _ => authenticatedHttpClient)
    .UseSqlite(FileSystem.AppDataDirectory)          // WPF: Environment.GetFolderPath(SpecialFolder.LocalApplicationData)
    .UseAccount((services, _) => Task.FromResult(signedInUserId))
    .AddCollection<Note>("notes", NotesJson.Default));
```

Add `SQLitePCLRaw.bundle_e_sqlite3` (or `bundle_e_sqlcipher` for encrypted replicas) to the app. MAUI apps add the
lifecycle and background recipes from the [guide](guide.md#maui-and-native-background).

## Blazor Server and the Auto render mode

The server project registers a server-connected collection that reads and writes the authority as the signed-in user;
the WebAssembly project registers the local one with `AddBitBsyncServices` as above. Components are the same in every render
mode:

```csharp
builder.Services.AddBitBsyncServerServices(bsync => bsync.UsePostgreSql(dataSource).AddCollection<Note>("notes", NotesJson.Default));
builder.Services.AddServerSyncCollection<Note>(
    sp => sp.GetRequiredService<IBsyncAuthority<Note>>(),
    BsyncDocumentCloner.Json(NotesJson.Default.Note),
    user => user.FindFirst("tenant")?.Value);
```

Like the sync routes, it fails closed: a user who is not signed in is refused (`BsyncErrorCodes.Unauthorized`) unless you
pass `allowAnonymous: true`, and there is no default scope. For public data every user may write, pass
`BitBsyncBlazor.SharedScope()` (it logs a warning) with `allowAnonymous: true`, as the samples do.

## Next steps

- [Concepts](concepts.md): local writes, push, pull, conflicts, groups and what is guaranteed.
- [Guide](guide.md): attachments, recovery, observability, upgrades, benchmarks and the support matrix.
- [Extending Bsync](extending.md): your own local store, transport, server storage, blob store, conflict policy, background
  scheduler or key provider.
- [Protocol](protocol.md), [architecture](engineering/architecture.md) and the [implementation plan](engineering/implementation-plan.md).

The rest of this page shows the same pieces one by one.

## Without dependency injection

```csharp
using Bit.Bsync;
using Bit.Bsync;
using Bit.Bsync;
using Bit.Bsync;
using Bit.Bsync;
// 1. A clock with a stable, persisted, per-replica node id ([A-Za-z0-9._~-], up to 64 chars).
var clock = new BsyncHybridLogicalClock(node: "device-a");

// 2. Local store + a transport to the server (in-memory reference implementations).
var store = new BsyncInMemoryLocalStore<Note>();
var server = new BsyncInMemorySyncServer<Note>();
var transport = new BsyncInProcessTransport<Note>(server);

// 3. The engine.
var engine = new BsyncEngine<Note>(store, transport, clock,
    conflictHandler: new BsyncLastWriteWinsConflictHandler<Note>());

// 4. Local-first writes (committed locally, queued for upload).
BsyncLocalWriteReceipt receipt = await engine.WriteAsync(new Note { Title = "Hello", Body = "world" });

// 5. Sync when connectivity allows, and check whether everything was done.
BsyncResult result = await engine.SyncAsync();
if (!result.IsComplete) { /* work remains: deferred, rejected or over budget */ }

// 6. Read what the app sees.
IReadOnlyList<Note> notes = await engine.QueryAsync();
```

```csharp
public sealed class Note : IBsyncEntity
{
    public string Id { get; set; } = Guid.CreateVersion7().ToString();
    public BsyncHlcTimestamp UpdatedAt { get; set; }
    public bool Deleted { get; set; }

    public string Title { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
}
```

## Trimming and AOT (Blazor WebAssembly)

The library is marked `IsAotCompatible`. Constructors that fall back to reflection-based JSON
(`BsyncEngine` without a cloner, `new BsyncInMemoryLocalStore<T>()`, `new BsyncInMemorySyncServer<T>()`) are annotated
with `[RequiresUnreferencedCode]`, so the trimming analyzer flags them. In trimmed or AOT builds use the
overloads that take delegates, for example with source-generated JSON:

```csharp
[JsonSerializable(typeof(Note))]
partial class AppJsonContext : JsonSerializerContext;

var clone = BsyncDocumentCloner.Json(AppJsonContext.Default.Note);   // or a hand-written n => n.Clone()
var store = new BsyncInMemoryLocalStore<Note>(clone);
var engine = new BsyncEngine<Note>(store, transport, clock, clone);

var server = new BsyncInMemorySyncServer<Note>(new BsyncInMemorySyncServerOptions<Note>
{
    Cloner = clone,
    Fingerprint = BsyncDocumentCloner.JsonFingerprint(AppJsonContext.Default.Note),
});
```

## Durable storage on native hosts (SQLite)

`Bit.Bsync.Storage.Sqlite` does not bring a native SQLite library, so plain and encrypted replicas share one package.
Add `SQLitePCLRaw.bundle_e_sqlite3` to the application (apps that use EF Core SQLite or `Microsoft.Data.Sqlite`
already have it), or `SQLitePCLRaw.bundle_e_sqlcipher` for [encryption at rest](#encryption-at-rest); never both.
Without either, opening a store throws an `InvalidOperationException` that names them.

```csharp
var store = await BsyncSqliteLocalStore<Note>.OpenAsync(
    new BsyncSqliteLocalStoreOptions { DataSource = Path.Combine(appData, "replica.db"), Collection = "notes" },
    AppJsonContext.Default.Note);

var identity = await store.GetReplicaIdentityAsync();          // stable replica id + incarnation
var clock = BsyncHybridLogicalClock.ForInstance(identity.Incarnation); // a copied database gets a new incarnation
var engine = new BsyncEngine<Note>(store, transport, clock, BsyncDocumentCloner.Json(AppJsonContext.Default.Note));
```

`ForInstance` gives the clock a node of its own, the incarnation plus a random suffix, so engines writing to the same store
at once (processes sharing a file) never stamp the same timestamp, while the replica's identity sent to the server stays the
incarnation. Such a timestamp identifies one write, which the engine needs to recognize its own write in a conflict after a
lost answer. An incarnation longer than 55 characters leaves no room for the suffix: two engines may then issue the same
timestamp, and the engine recognizes its own write only by comparing contents, which a cloner made by
`BsyncDocumentCloner.Json` lets it do.

Every store update is one SQLite transaction (WAL, `synchronous=FULL` by default). Acknowledged local
writes survive process termination (tested by killing a writer process); power loss is not tested. Call
`BeginNewIncarnationAsync` when a database file may have been copied or restored from a device backup.
Not for Blazor WebAssembly; use the IndexedDB store there. Store schemas are versioned and upgrade in place on
first open (pending work is kept); a database written by a newer version of the app is refused, not
modified.

## Blazor: one component, every render mode

Components inject `IBsyncCollection<T>` and never depend on the render mode:

```razor
@inject IBsyncCollection<Note> Notes
...
var result = await Notes.SaveAsync(note);   // SavedLocally (WebAssembly/native) or AcceptedByServer (server)
using var subscription = Notes.Subscribe(() => InvokeAsync(ReloadAsync));
```

Each runtime registers the implementation that fits it:

```csharp
// Server project (Interactive Server, prerendering, static SSR): calls the authority in-process as the user.
builder.Services.AddServerSyncCollection<Note>(_ => authority, BsyncDocumentCloner.Json(AppJson.Default.Note),
    user => user.FindFirst("tenant")?.Value);

// WebAssembly client project: an IndexedDB replica per account, synced over HTTP by one tab.
builder.Services.AddBrowserSyncCollection<Note>("notes", AppJson.Default.Note,
    (sp, account) => new BsyncHttpSyncTransport<Note>(http, transportOptions, BsyncJsonTypes<Note>.From(AppJson.Default)),
    resolveAccount: (sp, ct) => /* signed-in user id */);
```

`Capabilities` says what the host can do (offline writes, server-confirmed writes, live updates),
`Status` reports `Synced`, `Syncing`, `Offline`, `Follower`, `Paused`, `Locked`, `AttentionRequired` and so on, and
`GetItemStatusAsync(id)` tells whether one document is still pending, rejected or conflicted.
`GetConflictsAsync`, `ResolveConflictAsync` and `DiscardConflictAsync` expose kept conflicts to components
(the samples' `NotesPanel` offers "Keep mine" / "Keep theirs"). See `Samples/Auto` for all
four render modes side by side.

Apps with many collections give each session a `Coordination` on one `BsyncCoordinator`: it limits how many sync at
once, syncs parents before children (`DependsOn`, best effort: a parent change that cannot upload now, for example one
held back by `ReadyToPush`, does not hold the child, so a server that needs the parent answers the child with
`BsyncWriteDecision.RetryLater(BsyncPushErrorCodes.DependencyMissing)`), shares one hint stream (`BsyncHttpSyncHints.Multiplexed`, served by
`MapBitBsyncCollections`), and reports one aggregate `Status`. To wait for sync, call `SyncAsync` with a goal:

```csharp
var result = await notes.SyncAsync(BsyncGoal.Complete, TimeSpan.FromSeconds(10));    // everything uploaded and pulled
var receipt = await engine.WriteAsync(order);
await coordinator.SyncAsync(BsyncGoal.Accepted(order.Id, receipt.LocalRevision), TimeSpan.FromSeconds(5), ["orders"]);
await coordinator.SyncAsync(BsyncGoal.Accepted("orders", order.Id, receipt.LocalRevision)
    .And(BsyncGoal.Accepted("lines", line.Id, lineReceipt.LocalRevision)), TimeSpan.FromSeconds(5));  // several collections
hub.On<string>("changed", coordinator.Hint);                                        // your own real-time hub as hints
```

A coordinator wait gives each collection only the revisions that name it, so the same id in two collections never
counts the other's acceptance; a revision without a collection name is allowed only when the wait covers one collection.

Editors that keep a document open while sync runs save conditionally, on every host: pass the `UpdatedAt` the document
had when it was read, and chain the next save on the result's `UpdatedAt` ([guide](guide.md#editors-and-conditional-saves)):

```csharp
var result = await Notes.SaveAsync(draft, expected: readAt);   // Conflict if it changed since; nothing is written
if (result.Succeeded) readAt = result.UpdatedAt!.Value;
```

`BsyncHlcTimestamp.MinValue` as the expected revision creates the document only while `GetAsync` returns `null` for its id
(never stored, deleted, or hidden after a reset). A conflict UI decides the same way:
`ResolveConflictAsync(id, resolved, conflict.Server.UpdatedAt)` returns `Conflict` once a newer server state arrived, and
`BsyncIssueItem.ResolveAsync` passes the server timestamp the issue was listed with. A local write's result also carries its
`LocalRevision`, for `BsyncGoal.Accepted(id, result.LocalRevision!.Value)`.

Browser sessions sync after each local write, when the browser comes back online or the tab becomes visible,
when the server announces a change over its Server-Sent Events hint stream, and on an interval as a safety
net. Hints only make things faster: losing them never loses data. If your app has a service worker, do not
let it proxy `/sync/` requests; a proxied hint stream blocks service-worker updates.

## Durable storage in the browser (IndexedDB)

```csharp
var store = await BsyncIndexedDbLocalStore<Note>.OpenAsync(jsRuntime,
    new BsyncIndexedDbStoreOptions { DatabaseName = $"bsync-{userId}", Collection = "notes" },
    AppJsonContext.Default.Note);

// Only one tab should run the sync loop; others read and write locally.
await using var lease = await BsyncBrowserReplicaLease.TryAcquireAsync(jsRuntime, $"bsync-{userId}");
```

Open it only once the WebAssembly runtime is interactive (never during prerendering). Writes from several
tabs are safe: every update commits in one IndexedDB transaction and only if no other tab changed the same
records first. Failures (IndexedDB missing, quota, an upgrade from another tab) surface as
`BsyncLocalStoreUnavailableException`. See `Samples/Wasm` for a complete offline PWA.

The browser recipe asks for persistent storage when it opens a replica and reports the answer in
`BsyncStatus.PersistentStorage`; without it, a browser may delete the replica under storage pressure.

### Signing out on a shared device

```csharp
if (session.Account != account || session.Status.Pending > 0) { /* warn: unsynced changes will be lost, or may be */ }
await coordinator.DeleteReplicasAsync(account);   // or session.DeleteReplicaAsync(account) for one collection
```

Replication of the account stops, its replicas are closed, and `BsyncSessionOptions.DeleteReplica` removes the files
(the browser recipe deletes the account's IndexedDB database; native apps call `BsyncSqliteStorePool.DeleteDatabaseAsync`
and delete their own blob files). Nothing is deleted on the server.

`Status.Pending` counts the open replica (`session.Account`). While the replica is not open, because its key is locked, say,
it is 0 whatever was left in it, so ask the user then too.

### Encryption at rest

Native apps reference `SQLitePCLRaw.bundle_e_sqlcipher` instead of `SQLitePCLRaw.bundle_e_sqlite3` (never both) next
to `Bit.Bsync.Storage.Sqlite` and pass a 32-byte key kept in the platform's protected store; browser apps pass a key to `BsyncIndexedDbStoreOptions.EncryptionKey`:

```csharp
var store = await BsyncSqliteLocalStore<Note>.OpenAsync(new BsyncSqliteLocalStoreOptions
{
    DataSource = path, Collection = "notes", EncryptionKey = keyFromSecureStorage,   // BsyncSqliteEncryption.NewKey() once
}, AppJson.Default.Note);
```

A wrong or missing key fails explicitly; it never opens an empty replica. See
[ADR-016](engineering/architecture.md#adr-016-encryption-at-rest-and-replica-wipe) for the threat model and what stays readable.

## Durable storage on Bit.Bsqlite (one database with the app)

An app that keeps its local data in [Bit.Bsqlite](https://github.com/bitfoundation/bitplatform/tree/develop/src/Utilities/Bsqlite/)
(EF Core on SQLite in the browser, and in a file on the device in Blazor Hybrid) references `Bit.Bsync.Storage.Bsqlite`
and keeps its replicas in the same database, so it has one local database, one engine download and one wipe path:

```csharp
builder.Services.AddBitBsqliteServices(sqlite => sqlite
    .AddStorageProvider<BsqliteOpfsStorageProvider>()
    .AddStorageProvider<BsqliteIndexedDbStorageProvider>()
    .UseStorage(s => s.Prefer(BsqliteOpfsStorageProvider.ProviderName).Fallback(BsqliteIndexedDbStorageProvider.ProviderName))
    .AddDatabase("app.db"));
builder.Services.AddBitBsqliteDbContext<AppDbContext>();

builder.Services.AddBitBsyncServices(bsync => bsync
    .UseHttp(new Uri(builder.HostEnvironment.BaseAddress))
    .UseBsqlite()                                   // UseBsqlite("app.db") when AddBitBsqliteServices adds several
    .UseAccount((services, _) => Task.FromResult(signedInUserId))
    .AddCollection<Note>("notes", NotesJson.Default));
```

- **Which database.** The one `AddDatabase` adds, on whichever backend Bsqlite chose for it (OPFS, IndexedDB, Cache
  Storage, memory), or its file in Blazor Hybrid. With several databases, name one: `UseBsqlite("app.db")`.
- **Tables.** Bsync keeps the SQLite store's tables (`bs_meta`, `bs_records`, `bs_index`; `bs_orchestration_*` for
  `BsyncBsqliteOrchestrationStore`) and its schema version in a row of `bs_meta`. The app's own tables must not be named
  `bs_*`; `PRAGMA user_version` stays the app's (EF Core's migrations keep their history in `__EFMigrationsHistory`).
  Bsync reads it only once, from a database an earlier Bsync wrote, which kept its version there: it moves the version
  into `bs_meta` the first time it opens and sets `user_version` back to 0, and otherwise never touches it. EF Core's
  `EnsureCreatedAsync` creates nothing in a database that already has tables, so use migrations (Bsqlite's default,
  `BsqliteSchemaStrategy.Migrate`), or let EF create its tables before Bsync opens a replica.
- **Accounts.** Each account's replica of each collection is kept apart in the same tables, with its own replica identity.
  `session.DeleteReplicaAsync(account)` deletes that account's rows of the collection, not the database.
- **Sessions.** Bsync opens the database in a service scope of its own, so it has a session of its own on it (in the browser
  a Bsqlite worker of its own, as a second tab has), and closes it whenever no replica is open. Every tab replicates (there
  is no lease between tabs); each update is one `BEGIN IMMEDIATE` transaction, so they never interleave. A transaction the
  app holds (an EF Core `SaveChangesAsync`) makes Bsync's writes wait for it; do not call Bsync while the same code holds a
  Bsqlite transaction.
- **Signing out.** Stop Bsync first (`DeleteReplicaAsync` or `StopAsync` for each collection, or
  `coordinator.DeleteReplicasAsync`), then wipe the app's data with `BsqliteDatabase.DeleteAsync()` if it should go too:
  OPFS and a Blazor Hybrid file refuse to delete a database another session still has open.
- **Hybrid.** The app brings the native engine as for any Bsqlite app (`SQLitePCLRaw.bundle_e_sqlite3`). The file uses a
  rollback journal, not WAL (Bsqlite's rule everywhere), and has the SQLite store's format: a store opened without an
  account (`BsyncBsqliteLocalStoreOptions.Account` left null) reads a SQLite store's file, and the SQLite store reads its
  file (`UseBsqlite` keeps an account in each row's collection scope, so its replicas are not the SQLite store's). Encryption
  at rest is not offered on Bsqlite.

Without dependency injection, open the store on any open `BsqliteConnection`:

```csharp
var session = await database.OpenAsync();   // a BsqliteDatabase
var store = await BsyncBsqliteLocalStore<Note>.OpenAsync(
    new BsyncBsqliteLocalStoreOptions { Connection = async ct => (await database.OpenAsync(ct)).Connection, Collection = "notes", Account = userId },
    AppJsonContext.Default.Note);
await BitBsyncStorageBsqlite.DeleteReplicaAsync(session.Connection, "notes", userId);   // once the store is closed
```

## Durable storage on Bit.BlazeDb

`Bit.Bsync.Storage.BlazeDb` keeps the replicas in [Bit.BlazeDb](https://github.com/bitfoundation/bitplatform/tree/develop/src/Utilities/BlazeDb/),
a memory-first database: the whole replica lives in managed memory (reads are method calls, no interop) and every write
is journaled to OPFS or IndexedDB in the browser, or to files in Blazor Hybrid, MAUI, WPF, WinForms and console hosts:

```csharp
// Blazor WebAssembly: OPFS, or IndexedDB where OPFS cannot be written (BlazeDb decides).
builder.Services.AddBitBsyncServices(bsync => bsync
    .UseHttp(new Uri(builder.HostEnvironment.BaseAddress))
    .UseBlazeDb()
    .UseAccount((services, _) => Task.FromResult(signedInUserId))
    .AddCollection<Note>("notes", NotesJson.Default));

// Blazor Hybrid and desktop: files in the app's data folder, encrypted with a key from secure storage.
builder.Services.AddBitBsyncServices(bsync => bsync
    .UseHttp(serverUri)
    .UseBlazeDb(o =>
    {
        o.Directory = Path.Combine(FileSystem.AppDataDirectory, "replicas");
        o.EncryptionKey = (services, account, ct) => LoadKeyAsync(account, ct);   // 32 bytes, or null for none
    })
    .AddCollection<Note>("notes", NotesJson.Default));
```

- **A database per account.** Each account has its own BlazeDb database (`BitBsyncStorageBlazeDb.DatabaseName(account)`:
  an OPFS folder, an IndexedDB database or a folder under `Directory`), holding every collection of that account in
  Bsync's tables (`bsync_records`, `bsync_index`, `bsync_meta`). Only an open account's replicas are in memory.
  `session.DeleteReplicaAsync(account)` deletes that account's rows of the collection, and the database itself once
  nothing is left in it.
- **Durable when acknowledged.** BlazeDb commits in memory and flushes its log in the background; the store waits for the
  flush before a write returns, so an acknowledged write survives a crash, a killed process or a closed tab. If the
  flush fails (the quota, a broken disk) the write is taken back and throws `BsyncLocalStoreUnavailableException`
  (`quota` or `error`). `o.Durability = BsyncBlazeDbDurability.Background` acknowledges at the in-memory commit instead:
  faster, but the writes of the last `FlushInterval` (100 ms) are lost in a crash or a reload.
- **One tab at a time.** BlazeDb lets one writer hold a database (a Web Lock in the browser, a lock file elsewhere), and a
  replica writes, so one tab or process holds an account's replica: it opens the database with the first of the
  account's collections and closes it, releasing the lock, with the last. That tab replicates; there is no lease between
  tabs because no other tab has the replica open. Another tab waits up to `o.LockTimeout` (5 seconds, enough for a
  reload) and then gets `BsyncLocalStoreUnavailableException` (`blocked`); its next call tries again, and succeeds once
  the first tab is closed. Show such a tab a notice ("open in another tab") rather than an empty list.
- **Several tabs at once (`o.MultiTab = true`).** Every tab opens the account's replica. The tab holding BlazeDb's writer
  lock replicates and writes the database; the others read a read-only replica of it, reloaded when the writer changes
  it, and send their writes to the writer, which applies one only if the rows it read are unchanged (a write that lost
  such a race runs again), so writes stay atomic and isolated across tabs. A write sent to a busy or frozen writer tab
  lands exactly once: if the writer does not take it up within 5 seconds it never will, and the write runs again.
  When the writer tab closes, another takes the lock over within `FollowerRefresh`; a write that finds no writer takes
  it over first. A follower runs its write on its
  replica in a speculative BlazeDb transaction that is always rolled back, and catches up by replaying only the log
  records the writer appended (it reads the whole database again only after the writer checkpoints), so neither costs a
  copy of the database. Every tab still holds its own copy of the replica in memory, so it suits one user's replicas;
  for very large ones prefer `UseIndexedDb`. Deleting a replica needs the writer: a follower takes it over, or gets `blocked` while another
  tab holds it. While a deployment rolls out, tabs of two app versions can share the database: the writer compares rows
  by what it reads from them, so a field one version lacks and the other leaves null is the same row; a write carrying a
  value in a field the writer does not know fails at once with `blocked` and says why (reload every tab).
- **Encryption at rest.** `EncryptionKey` wraps the database in BlazeDb's AES-GCM storage (WebCrypto in the browser). A
  plain database opened with a key is encrypted in place first; from then on it opens only with that key. Another key, or
  none, fails with `BsyncLocalStoreUnavailableException` (`key`), a damaged database with `error`, and neither changes
  anything. See [encrypting with a passkey](#encrypting-with-a-passkey).
- **Tests.** `o.Backend = BsyncBlazeDbBackend.InMemory` keeps the databases in memory for the life of the service provider.

### Encrypting with a passkey

A passkey can derive a secret (the WebAuthn PRF extension) that never leaves the authenticator unasked, works offline, and
is the same each time for the same passkey and salt. That makes it a key for the replica the device does not store.
`Samples/Passkey` is a complete PWA that does this; the parts are:

```csharp
builder.Services.AddBitButilServices();          // Bit.Butil: WebAuthn.GetPrfSecret
builder.Services.AddSingleton<ReplicaKey>();     // your class: holds the key while the app is unlocked
builder.Services.AddBitBsyncServices(bsync => bsync
    .UseHttp(new Uri(builder.HostEnvironment.BaseAddress))
    .UseBlazeDb(o =>
    {
        o.MultiTab = true;
        o.ShareEncryptionKey = true;             // one prompt for all tabs
        o.EncryptionKey = (services, _, _) => Task.FromResult<byte[]?>(services.GetRequiredService<ReplicaKey>().Get());
        o.EncryptionKeyReceived = (services, _, key) => services.GetRequiredService<ReplicaKey>().Set(key);
    })
    .AddCollection<Note>("notes", NotesJson.Default));

// ReplicaKey.Get: the key, or
throw new BsyncReplicaKeyUnavailableException(locked: true);

// The Unlock button:
if (await webAuthn.GetPrfSecret(salt, passkeyId) is { } secret)   // null: this passkey has no PRF
{
    replicaKey.Set(secret);
    await notes.QueryAsync(new BsyncQuery<Note> { Limit = 1 });   // opens the replica
}
```

- **Never prompt in `EncryptionKey`.** Any operation on a collection may open the database, the first render included, and
  browsers refuse a passkey prompt without a user gesture. Throw `BsyncReplicaKeyUnavailableException(locked: true)`
  instead: the session reports `BsyncState.Locked`, the page shows a button, and the next operation after it asks again.
- **A cancelled prompt** throws a `JSException` (`NotAllowedError`), and so does a passkey the device does not have:
  browsers do not tell the two apart. The replica stays `Locked` and nothing is lost.
- **Keep the salt and the passkey's id.** The salt is no secret, but another one gives another key. The id says which
  passkey to ask; another passkey fails with `BsyncLocalStoreUnavailableException` (`key`).
- **The passkey is gone.** `coordinator.DeleteReplicasAsync(account)` deletes an encrypted database without its key when every
  collection it holds is coordinated, and the next open downloads the data again. Bsync keeps their names unencrypted beside
  the database (`bsync-collections.blz`), so it also stays when it holds a collection the app no longer registers: its
  changes may not have reached the server. Without a coordinator call
  `session.DeleteReplicaAsync(account)` for each collection: the last call deletes the database, and those before it throw
  `BsyncReplicaKeyUnavailableException`. Changes that never reached the server are lost, and nobody can count them, so ask
  first. (`coordinator.DeleteAccountAsync` counts them, so it needs the key.)
- **Another passkey.** Close the account's replicas in every tab, then
  `services.RotateBlazeDbKeyAsync(account, currentKey, newKey)` encrypts them again in place and keeps unsynced changes. It
  fails with `blocked` while a tab has them open. If it is interrupted, one of the two keys opens the database: keep both
  until it returned, and call it again. Once it returned, and before anything opens the replicas again, make `EncryptionKey`
  return the new key (here `replicaKey.Set(newKey)`, and store the new passkey's id): the old one fails with `key`.
- **One prompt for all tabs.** With `ShareEncryptionKey` a new tab gets the key from a tab that is unlocked, over the
  tabs' `BroadcastChannel`, and `EncryptionKeyReceived` hands it to your class too. Any script of the origin can listen to the
  channel, but such a script could read the open database too. Locking one tab does not lock the account while another is
  unlocked.
- **Locking.** `coordinator.LockAsync(replicaKey.Clear)` closes every collection and then forgets the key, and lets none open
  in between. A list on the page reloads when its collection closes, and would otherwise open the database again while
  another collection still has it. Without a coordinator, forget the key first, remove the components that read the
  collections, then call `session.StopAsync()` for each.
- **Files.** Give the same key to [`BsyncBrowserAttachments.OpenEncryptedAsync`](guide.md#device-setup-d7); it derives a
  separate one from it.

Without dependency injection, or to keep the replicas in a BlazeDb database the app already opens, register Bsync's
tables there and open the store on it:

```csharp
var database = await BlazeDbDatabase.OpenAsync(new BlazeDbDatabaseOptions { Storage = storage }
    .AddTable(TodoItem.Table)
    .AddBsyncReplicaTables());
var store = await BsyncBlazeDbLocalStore<Note>.OpenAsync(
    new BsyncBlazeDbLocalStoreOptions { Database = database, Collection = "notes" },
    AppJsonContext.Default.Note);
await BitBsyncStorageBlazeDb.DeleteReplicaAsync(database, "notes");   // once the store is closed
```

Bsync's operations on a database take turns, reads included; on a multi-threaded host nothing else may use that database
on another thread meanwhile (BlazeDb's threading model).

Attachments, offline packages, workflows, read models and the account catalog keep their metadata in an orchestration
store. `BsyncBlazeDbOrchestrationStore` keeps it in a BlazeDb database too, so a BlazeDb app needs neither SQLite nor
IndexedDB for it. Register its table where the database is opened (one database may hold several accounts, the replicas
and the app's own tables):

```csharp
var metadata = await BlazeDbDatabase.OpenAsync(new BlazeDbDatabaseOptions { Storage = storage }
    .AddBsyncOrchestrationTables());
await using var orchestration = await BsyncBlazeDbOrchestrationStore.OpenAsync(metadata, account);  // a BsyncAccountScope
```

Every acknowledged write is flushed to storage first; the store does not own the database, so dispose the database after
it.

## A durable server: PostgreSQL

```csharp
var dataSource = NpgsqlDataSource.Create(connectionString);
var authority = await BsyncPostgreSqlSyncAuthority<Note>.CreateAsync(new()
{
    DataSource = dataSource, DocumentType = AppJson.Default.Note, Collection = "notes",
});
app.MapBitBsyncCollection("notes", authority, json, endpointOptions).RequireAuthorization();
```

- One instance serves every tenant: the caller's scope selects its feed.
- Any number of server processes may share the database; commit hints reach clients of every process through
  `LISTEN`/`NOTIFY` on the `bsync_commits` channel. Give deployments sharing a database their own `NotifyChannel`, or
  turn it off with `CrossInstanceHints = false` where another bus carries the hints or `NOTIFY` is unavailable (a pooler
  in transaction mode); clients of other processes then sync on their interval. The listening connection asks the server
  for an answer when it heard nothing for 10 seconds, so one a NAT dropped without closing is replaced (with a warning in
  the log); hints sent meanwhile are lost, and clients catch up on their interval.
- With the builder, `configure` changes a collection's options: they are a record, so return a copy with what differs.
  Its `Logger` is already the container's.

  ```csharp
  bsync.UsePostgreSql(dataSource, options => options is BsyncPostgreSqlSyncAuthorityOptions<Note> notes
      ? notes with { NotifyChannel = "notes_commits" }
      : options);
  ```

- After restoring a backup, call `BeginNewEpochAsync(versionFloor)`. For retention, use `PurgeTombstonesAsync`
  and `PurgeReceiptsAsync`.
- Tests: `BSYNC_POSTGRES="Host=...;Username=...;Password=..." dotnet test src/Utilities/Bsync/Tests/Bit.Bsync.Tests.PostgreSql`.

## A durable server on your SQL Server database

The authority keeps its tables in a `bsync` schema of the application's own database, so the application's tables
and the replication feed commit together (ADR-014):

```csharp
var authority = await BsyncSqlServerSyncAuthority<Note>.CreateAsync(new()
{
    ConnectionString = connectionString, DocumentType = AppJson.Default.Note, Collection = "notes",
    WriteHandler = new NoteRules(),            // optional: runs in the authority's transaction
});
app.MapBitBsyncCollection("notes", authority, json, endpointOptions).RequireAuthorization();
```

Instead of `ConnectionString`, `CreateConnection` returns each connection unopened: for a Microsoft Entra ID access token
callback, a `SqlCredential` or a retry provider (`UseSqlServer(sp => new SqlConnection(...) { AccessTokenCallback = ... })`
with the builder). The replica audit, the outboxes and the change-tracking capture take such a factory too.

A write handler sees each replicated write that would be accepted, with the open connection and transaction. It
can write the application's tables, return a canonical document (for example with a server-computed field), or
answer conflict, reject (a stable error code the replica keeps) or retry later:

```csharp
sealed class NoteRules : IBsyncWriteHandler<Note>
{
    public async ValueTask<BsyncWriteDecision<Note>> HandleAsync(BsyncWriteContext<Note> write, CancellationToken ct)
    {
        if (write.Submitted.Title.Length > 200) return BsyncWriteDecision<Note>.Reject("title-too-long");
        await SaveToDomainTableAsync((SqlConnection)write.Connection!, (SqlTransaction)write.Transaction!, write.Submitted, ct);
        write.Submitted.WordCount = Count(write.Submitted.Body);   // reaches every replica
        return BsyncWriteDecision<Note>.Accept(write.Submitted);
    }
}
```

The canonical document is stored as returned, `UpdatedAt` included: keep the submitted one, which is how the replica
recognizes its own write after a lost answer. A handler may also publish other documents of the same scope through the
authority's publisher with `write.Transaction`; they commit with the write. Publishing a document of the same push is
refused (`InvalidOperationException`, the operation is rejected with `server-error`): return it instead.

Server-originated changes go through the publisher, optionally in the application's transaction (EF Core shown):

```csharp
await using var transaction = await db.Database.BeginTransactionAsync();
db.Prices.Add(price);
await db.SaveChangesAsync();
await authority.UpsertAsync(tenant, new PriceDocument { Id = price.Id, Amount = price.Amount }, transaction.GetDbTransaction());
await transaction.CommitAsync();
authority.NotifyCommitted(new BsyncAuthorityCommit(tenant, [price.Id]));   // optional: prompt hint
```

With the EF Core authority, `SaveChangesAndPublishAsync` and `BsyncPublishingInterceptor` announce the commit themselves,
unless they save in a transaction you commit: then call `NotifyCommitted` after it, as here.

`ReplaceScopeAsync(scope, documents)` rebuilds a projection: unchanged documents keep their version (a rebuild of
10,000 unchanged documents adds no feed entry) and documents no longer listed become tombstones. Commits by other
server processes are announced by polling the feed heads (`CommitPollInterval`, default 5 s) or by calling
`NotifyCommitted` from your own message bus, with `IsRemote = true` on the commit. (The EF Core authority on
PostgreSQL has `UsePostgreSqlCommitHints`, see [the README](../README.md#entity-framework-core).) After a restore call `BeginNewEpochAsync(versionFloor)`.
A complete example with EF Core, bearer tokens and two kinds of clients: `Samples/Tasks`.
Actions that must run exactly once (complete, approve, send) are modeled as immutable intents executed by a write
handler; see [the intents pattern](guide.md#intents-and-recoverable-work), which the Tasks sample implements. Files attached to
documents are uploaded before the document and transferred resumably; see [the attachments pattern](guide.md#attachments-and-managed-content).
Sets of files that must switch version together are [bundles](guide.md#attachments-and-managed-content).
Tests: `BSYNC_SQLSERVER="Server=(localdb)\MSSQLLocalDB;Integrated Security=true" dotnet test src/Utilities/Bsync/Tests/Bit.Bsync.Tests.SqlServer`.

## Native apps (WPF, .NET MAUI)

`Samples/Wpf` and `Samples/Maui` host the same `NotesPanel` in a
`BlazorWebView`, with a SQLite replica registered through `AddLocalSyncCollection`. Sync pauses while the window
is minimized or the app is in the background. Both have a `--smoke` mode that the tests use to drive the real UI.

MAUI apps can copy the `MauiSync` recipe from the MAUI sample
([`MauiSync.cs`](../Samples/Maui/MauiSync.cs), see [guide.md#maui-and-native-background](guide.md#maui-and-native-background));
it uses only public `Bsync` API:

```csharp
builder.Services.AddLocalSyncCollection<Note>(_ => new BsyncSessionOptions<Note> { /* ... */ }.UseMauiLifecycle());
var key = await SecureReplicaKeys.GetOrCreateAsync(account);          // for an encrypted SQLite replica
var result = await MauiSync.RunInBackgroundAsync(session, account, TimeSpan.FromSeconds(25));   // inside a background run
```

`UseMauiLifecycle` syncs when internet access returns and pauses and resumes with the app's window. Background sync
(WorkManager on Android, BGTaskScheduler on iOS and Mac Catalyst) comes from `Bit.Bsync.Maui`; the MAUI sample wires it
into its own startup (`NotesBackgroundSync`, `MainApplication.OnCreate`, `AppDelegate.FinishedLaunching`), following
[Background sync in an existing MAUI app](guide.md#background-sync-in-an-existing-maui-app). It is qualified on the
Android emulator; devices, iOS and Mac Catalyst are not.

## Serving and calling over HTTP

Server (ASP.NET Core):

```csharp
var json = BsyncJsonTypes<Note>.From(AppJsonContext.Default);   // context declares the 4 protocol types
var authority = new BsyncScopedAuthority<Note>(
    scope => new BsyncInMemorySyncServer<Note>(serverOptions),         // one isolated authority per tenant
    new BsyncAuthorityLimits(MaxOperationsPerPush: 1000, MaxPageSize: 1000));

app.MapBitBsyncCollection("notes", authority, json, new BsyncEndpointOptions
{
    SupportedSchemas = new HashSet<string> { "notes-v1" },
    ResolveScope = http => http.User.FindFirst("tenant")?.Value, // from authenticated claims only
}).RequireAuthorization();
```

Client (WebAssembly or native):

```csharp
var transport = new BsyncHttpSyncTransport<Note>(httpClient,
    new BsyncHttpSyncTransportOptions { Collection = "notes", SchemaId = "notes-v1" }, json);
```

Errors surface as `BsyncResetRequiredException` (handled by the engine), `BsyncProtocolException`, or
`BsyncTransportException` with `ErrorCode`, `IsTransient` and `RetryAfter`. Server-rendered code calls the
same authority in-process with `new BsyncInProcessTransport<Note>(authority, new BsyncCallContext(user, scope))`,
so authorization is identical. `CanRead`/`CanWrite` hooks on the reference authority filter and authorize
per document. For a durable authority see [A durable server: PostgreSQL](#a-durable-server-postgresql).

## When something goes wrong

- A rejected change stays parked: list it with `GetRejectedAsync`, fix the cause, then `RetryRejectedAsync`
  (a new operation), or `RevertAsync` to go back to the server state. Components use
  `IBsyncCollection.RetryAsync`/`RevertAsync`.
- `ExportLocalChangesAsync`/`ImportLocalChangesAsync` move unsynchronized work, with its operation ids, to
  another store.
- A damaged SQLite file: `BsyncSqliteStoreRecovery.CheckAsync(path)`, then `RebuildAsync(path)`. The rebuild keeps
  every readable record with local work in a new database, resyncs the rest, and only then moves the file aside (never
  deletes it); a rebuild that fails or is cancelled before that leaves the file in place, so run it again.

See [guide.md#disaster-recovery-and-stuck-replicas](guide.md#disaster-recovery-and-stuck-replicas) for server restores,
retention, schema roll-outs and the full runbook.

## Observability

Traces and metrics use the .NET built-ins: `ActivitySource`/`Meter` named `Bsync` (client engine) and the
`Bsync.Server` meter (endpoints). The session and endpoints log through `ILogger`. Nothing records document
contents or ids.

```csharp
builder.Services.AddOpenTelemetry()
    .WithTracing(t => t.AddSource(BsyncDiagnostics.SourceName))
    .WithMetrics(m => m.AddMeter(BsyncDiagnostics.SourceName, BsyncEndpoints.MeterName));
```

Instruments, tags and alert suggestions: [guide.md#observability](guide.md#observability).
Benchmark results: [guide.md#benchmarks](guide.md#benchmarks).

## Testing your own store or authority

The `Bit.Bsync.Testing` package carries the conformance suites that every provider in this repository passes. They have
no test-framework dependency; wrap each case in your framework's test:

```csharp
// An authority: implement IBsyncAuthorityConformanceDriver (create an empty authority from BsyncAuthorityConformanceOptions,
// and optionally purge/new-epoch operations), then run every case its capabilities allow.
foreach (var conformanceCase in BsyncAuthorityConformance.CasesFor(driver.Capabilities))
    await conformanceCase.RunAsync(driver);

// The same cases over HTTP: serve each authority with MapBitBsyncCollection and let the driver connect to it.
var overHttp = new BsyncHttpAuthorityDriver(driver, (authority, ct) => StartMyServerAsync(authority, ct));

// A local store.
foreach (var conformanceCase in BsyncLocalStoreConformance.Cases)
    await conformanceCase.RunAsync(() => OpenEmptyStoreAsync());
```

[Extending Bsync](extending.md) describes each extension point, the suite that proves it and its pitfalls.
`BsyncInMemoryAuthorityDriver` is the reference driver. Provider-specific drills (delayed commits, several processes,
crashes, restores from a real backup) are not part of the public suites; see `Tests/Bit.Bsync.Tests.PostgreSql` for
the PostgreSQL ones.

## The demo

The demo website, [bsync.bitplatform.dev](https://bsync.bitplatform.dev), is `Demo/Server` (a Blazor Web App) with
`Demo/Client` (its WebAssembly half). Besides these guides it has:

- **Playground** (`/playground`): several simulated devices in one browser tab, each with its own engine and clock,
  talking to one in-process server; create, edit and delete notes per device and toggle devices offline.
- **Conflict lab** (`/conflicts`): force concurrent edits and compare conflict strategies.
- **Clock explorer** (`/clock`): visualize HLC timestamp generation.
- **Live** (`/live`): a real IndexedDB replica in the browser, replicating over HTTP to the demo server's EF Core
  authority on SQLite (`App_Data/bsync-demo.db`). Its data is public and may be reset.
- **MCP server** (`/mcp`): the docs, the public API, setup guides and the demo's source for AI agents.

```bash
dotnet run --project src/Utilities/Bsync/Demo/Server
```

## Building and testing

Paths are relative to `src/Utilities/Bsync`. The tests run on Microsoft.Testing.Platform, which `src/global.json`
selects for everything under `src`.

```bash
dotnet build Bit.Bsync.slnx                                         # -p:BsyncMauiPlatforms=false without the MAUI workloads
dotnet test --project Tests/Bit.Bsync.Tests                      # unit, conformance, HTTP, Blazor, recovery (net10.0 and net11.0)
dotnet test --project Tests/Bit.Bsync.Tests.SqliteEncrypted      # encrypted SQLite
dotnet test --project Tests/Bit.Bsync.Tests.Mcp                  # the demo's MCP server, hosted in-memory
npm test --prefix Tests/bit-bsync-js                             # Web Locks release
BSYNC_POSTGRES="Host=localhost;Username=postgres;Password=..." dotnet test --project Tests/Bit.Bsync.Tests.PostgreSql
BSYNC_SQLSERVER="Server=(localdb)\MSSQLLocalDB;Integrated Security=true" dotnet test --project Tests/Bit.Bsync.Tests.SqlServer
dotnet publish Demo/Server -c Release                                    # optional: the demo website
```

Browser and desktop tests (download Playwright's Chromium, Firefox and WebKit on first run, about 500 MB). They also run
the WPF sample on Windows, the MAUI sample with `-p:BuildMauiSample=true`, and the multi-process PostgreSQL test when
`BSYNC_POSTGRES` is set:

```bash
dotnet test --project Tests/Bit.Bsync.Tests.Browser -c Release
dotnet test --project Tests/Bit.Bsync.Tests.Browser -c Release -p:BrowserHostAot=true   # same tests, WebAssembly AOT build
```

The size budget (port plan O13) publishes the four WebAssembly apps of `Tests/SizeProbes` one at a time and fails when
the bytes Bsync adds grow past `Tests/SizeProbes/size-budget.json` (it needs the `wasm-tools` workload; the numbers are in
the README's [Trimming and AOT](https://github.com/bitfoundation/bitplatform/blob/develop/src/Utilities/Bsync/README.md#trimming-and-aot)):

```bash
dotnet test --project Tests/Bit.Bsync.Tests.SizeBudget -c Release                              # trimmed publish
BSYNC_SIZE_VARIANT=aot dotnet test --project Tests/Bit.Bsync.Tests.SizeBudget -c Release       # AOT + WasmStripILAfterAOT (slow)
BSYNC_SIZE_BUDGET_WRITE=true dotnet test --project Tests/Bit.Bsync.Tests.SizeBudget -c Release # record an intended change
```

A change to a package's public API, nullable annotations and contract attributes (`Obsolete`, `RequiresUnreferencedCode`,
...) included, fails `PublicApiTests` until the baseline in `Tests/api` is regenerated on purpose
(`BSYNC_UPDATE_API=1 dotnet test --project Tests/Bit.Bsync.Tests --filter "FullyQualifiedName~PublicApiTests"`) and
reviewed. `dotnet pack` runs NuGet package validation on every package.

CI: [CI Bsync](https://github.com/bitfoundation/bitplatform/blob/develop/.github/workflows/ci.bsync.yml) builds, runs
the unit and encrypted-SQLite tests and packs every package on each pull request;
[CI Bsync E2E](https://github.com/bitfoundation/bitplatform/blob/develop/.github/workflows/ci.bsync.e2e.yml) runs the
browser, PostgreSQL, SQL Server, package-consumer and size-budget suites on demand. The packages are published with the rest of
bitplatform's packages.

Consume the packages exactly as a NuGet user would (no project references; `Tests/PackageConsumers/nuget.config` takes
`Bit.Bsync*` only from `artifacts/packages`):

```bash
for p in Bit.Bsync Bit.Bsync.Testing Bit.Bsync.Attachments Bit.Bsync.Offline Bit.Bsync.Blazor Bit.Bsync.Storage.IndexedDb Bit.Bsync.Attachments.Browser Bit.Bsync.Storage.Sqlite \
         Bit.Bsync.Storage.Bsqlite Bit.Bsync.Storage.BlazeDb Bit.Bsync.Server.AspNetCore Bit.Bsync.Server.EntityFrameworkCore Bit.Bsync.Server.PostgreSql Bit.Bsync.Server.SqlServer; do
  dotnet build $p -c Release -p:GeneratePackageOnBuild=false
  dotnet pack $p -c Release -o artifacts/packages; done
version=$(ls artifacts/packages/Bit.Bsync.Storage.Sqlite.*.nupkg | sed -E 's|.*/Bit\.Bsync\.Storage\.Sqlite\.(.*)\.nupkg|\1|')
dotnet test --project Tests/PackageConsumers/Bit.Bsync.PackageConsumer.Tests -c Release -p:BsyncPackageVersion=$version
```

Run the notes sample: `dotnet run --project Samples/Wasm/Bit.Bsync.Samples.Wasm` (the offline service worker is
active only in a published build). `Samples/Passkey/Bit.Bsync.Samples.Passkey` is the same with the notes encrypted by a
passkey; open it on `localhost`, since a passkey cannot belong to an IP address.

Test display names carry invariant (`I04`) and catalogue (`T11`) ids, for example:

```bash
dotnet test --project Tests/Bit.Bsync.Tests --filter "DisplayName~I04"
```

## Project layout

```
Bit.Bsync.slnx                          Solution
Bit.Bsync/                              Core: engine, clock, conflicts, storage and transport contracts, the in-memory
                                        reference store and authority, the HTTP client transport, the client session
                                        and IBsyncCollection for Blazor WebAssembly/Hybrid, MAUI, WPF, WinForms,
                                        Avalonia and console hosts; packs the source generator
Bit.Bsync.Generators/                   Source generator for [BsyncDocument] classes (BSYNC001-BSYNC006)
Bit.Bsync.Attachments/                  Blob caches, transfers, encryption, pins and offline packages
Bit.Bsync.Offline/                      Workflows, read models, background dispatch, diagnostics
Bit.Bsync.Blazor/                       Storage-independent Blazor integration: browser wake-ups, tab coordination and
                                        persistence (UseBrowserLifecycle, UseBrowserTabCoordination,
                                        UseBrowserPersistence), components, the
                                        server-connected collection (AddServerSyncCollection); TypeScript in Scripts/
Bit.Bsync.Storage.IndexedDb/            IndexedDB store (UseIndexedDb, AddBrowserSyncCollection); TypeScript in Scripts/
Bit.Bsync.Attachments.Browser/          The browser's attachment storage (BsyncBrowserAttachments, BsyncBrowserBlobStore,
                                        Web Locks and Web Crypto); TypeScript in Scripts/
Bit.Bsync.Storage.Sqlite/               Durable SQLite store for native hosts, plain or encrypted (SQLCipher); Shared/ holds
                                        its schema and statements, compiled into Bit.Bsync.Storage.Bsqlite too
Bit.Bsync.Storage.Bsqlite/              The same store on Bit.Bsqlite: the app's own database, in the browser and in Blazor Hybrid
Bit.Bsync.Storage.BlazeDb/              The store on Bit.BlazeDb: a database per account, in memory with a log on OPFS,
                                        IndexedDB or files
Bit.Bsync.Maui/                         Background sync on Android, iOS and Mac Catalyst
Bit.Bsync.Server.AspNetCore/            ASP.NET Core endpoints over any IBsyncAuthority, workers and operator API
Bit.Bsync.Server.PostgreSql/            Durable PostgreSQL authority (Npgsql)
Bit.Bsync.Server.SqlServer/             Durable SQL Server authority on the application's database
Bit.Bsync.Server.EntityFrameworkCore/   EF Core entity sets as collections, write handler and publisher
Bit.Bsync.Testing/                      Public conformance suites for stores and authorities, with in-memory and HTTP
                                        authority drivers (framework-free; store cases also run in browsers)
Samples/Core/                           Razor class library: the Note model and the NotesPanel component every notes
                                        host renders
Samples/Wasm/                           Offline-capable notes PWA: ASP.NET Core server (Bit.Bsync.Samples.Wasm) and
                                        WebAssembly client (Bit.Bsync.Samples.Wasm.Client)
Samples/Passkey/                        Notes PWA on Bit.BlazeDb, encrypted with a key from the user's passkey
                                        (WebAuthn PRF): unlocks offline, locks, starts again when the passkey is gone
Samples/Auto/                           Blazor Web App: one component in static SSR, Server, WebAssembly and Auto
Samples/Server/                         Interactive Server app on the server-connected collection
Samples/Wpf/                            WPF Blazor Hybrid app: SQLite replica, same NotesPanel
Samples/Maui/                           .NET MAUI Blazor Hybrid app for Android, iOS, Mac Catalyst and Windows with
                                        background sync wired into its startup (needs the MAUI workloads;
                                        not in Bit.Bsync.slnx)
Samples/Tasks/                          Relational system of record: EF Core on SQL Server, write handler, publisher,
                                        bearer tokens; console (SQLite) and WebAssembly (IndexedDB) clients
Samples/Background/                     Native background sync: the headless runtime (Background.Native) and its
                                        Android and Apple hosts (built by the native-background qualification job)
Samples/Attachments/                    Blob routes over FluentStorage (local folder, S3, Azure Blob): the
                                        FluentStorageBlobStore adapter
Demo/Server/                            The demo website (bsync.bitplatform.dev) and its MCP server
Demo/Client/                            The demo website's WebAssembly pages, including the multi-device playground
Tests/Bit.Bsync.Tests/                  MSTest tests: unit, regression, provider conformance, wire fixtures, fault
                                        injection, process kill, seeded randomized convergence
Tests/Bit.Bsync.Tests.SqliteEncrypted/  Encrypted SQLite tests (SQLCipher bundle)
Tests/Bit.Bsync.Tests.Mcp/              The demo's MCP server, booted in-memory
Tests/Bit.Bsync.Tests.PostgreSql/       Authority conformance and PostgreSQL-specific tests (needs BSYNC_POSTGRES)
Tests/Bit.Bsync.Tests.SqlServer/        Authority conformance and SQL Server-specific tests (needs BSYNC_SQLSERVER)
Tests/Bit.Bsync.Tests.Browser/          Playwright tests (Chromium, Firefox, WebKit) and the WPF/MAUI desktop tests
Tests/Bit.Bsync.Tests.BrowserHost/      The WebAssembly harness the browser tests drive
Tests/Bit.Bsync.Tests.*CrashHost/       Helper processes the tests kill mid-write
Tests/Bit.Bsync.Tests.SizeBudget/       The size budget: publishes Tests/SizeProbes and checks size-budget.json
Tests/SizeProbes/                       Minimal WebAssembly apps with and without Bsync, and the recorded budgets
                                        (not in Bit.Bsync.slnx)
Tests/Bit.Bsync.Benchmarks/             BenchmarkDotNet workloads (guide.md#benchmarks)
Tests/Fixtures/                         Projects built against published 0.x packages to capture compatibility fixtures
Tests/Tools/                            Qualification and fixture-capture tools
Tests/api/                              Public API baselines checked by PublicApiTests
Tests/PackageConsumers/                 Projects that use only the packed packages
Tests/bit-bsync-js/                     Node tests of the browser modules
docs/                                   Getting started, concepts, guide, protocol; docs/engineering holds the
                                        architecture decisions, plans and history
```
